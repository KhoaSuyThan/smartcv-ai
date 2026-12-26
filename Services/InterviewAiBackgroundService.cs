using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    public sealed record PlannedStarQuestion(
        string Topic,
        string Question,
        InterviewCodeEvidenceContext? CodeContext = null);

    public sealed record PrefetchedStarQuestions(
        List<PlannedStarQuestion> Questions,
        string Provider,
        DateTime GeneratedAtUtc);

    /// <summary>
    /// Dịch vụ nền (BackgroundService) xử lý hàng đợi tuần tự Local AI cho phòng Tự luận 1-1 STAR (SMARTCV-79):
    /// 1. Sinh sẵn trọn bộ câu hỏi Vòng 2 chạy ngầm ngay từ khi bắt đầu Vòng 1 (0s chờ khi mở Vòng 2).
    /// 2. Sinh sẵn các câu tiếp theo của phiên STAR lẻ ngay khi ứng viên đang trả lời câu 1.
    /// 3. Chấm điểm STAR + English Polishing chạy ngầm (áp dụng StarEvaluationCalibrator chống chấm ảo)
    ///    để SubmitChatAnswer trả câu tiếp theo tức thì (< 50ms) không làm đứng mạch hội thoại.
    /// </summary>
    public sealed class InterviewAiBackgroundService : BackgroundService
    {
        private abstract record BgJob;

        private sealed record PrefetchV2Job(
            int RunId,
            int UserId,
            string TargetRole,
            string CvText,
            string JdText,
            int StarCount,
            bool IsPro,
            bool AllowCloudFallback,
            byte TargetLevel) : BgJob;

        private sealed record PrefetchSessionJob(
            int SessionId,
            int UserId,
            string TargetRole,
            string CvText,
            string JdText,
            int StarCount,
            bool IsPro,
            bool AllowCloudFallback,
            byte TargetLevel,
            string FirstQuestionAlreadyAsked) : BgJob;

        private sealed record GradeStarJob(
            int SessionId,
            int CandidateMessageId,
            int UserId,
            string TargetRole,
            string JdContext,
            string Question,
            string CandidateAnswer,
            int MaxQuestions,
            bool IsPro,
            bool AllowCloudFallback,
            bool FinalizeAfterGrade,
            string? FocusTelemetryJson,
            string? CodeEvidenceContext = null) : BgJob;

        private sealed record FinalizeSessionJob(
            int SessionId,
            string TargetRole,
            string JdContext,
            int MaxQuestions,
            bool IsPro,
            bool AllowCloudFallback,
            string? FocusTelemetryJson) : BgJob;

        private readonly Channel<BgJob> _queue = Channel.CreateUnbounded<BgJob>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IMemoryCache _cache;
        private readonly ILogger<InterviewAiBackgroundService> _logger;

        public InterviewAiBackgroundService(
            IServiceScopeFactory scopeFactory,
            IMemoryCache cache,
            ILogger<InterviewAiBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _cache = cache;
            _logger = logger;
        }

        public static string PrefetchRunKey(int runId) => $"iv_v2_prefetched_qs:{runId}";
        public static string SessionPlanKey(int sessionId) => $"iv_session_planned_qs:{sessionId}";

        public bool TryGetPrefetchedRunQuestions(int runId, out PrefetchedStarQuestions? result)
        {
            if (_cache.TryGetValue(PrefetchRunKey(runId), out PrefetchedStarQuestions? cached)
                && cached != null
                && cached.Questions.Count > 0)
            {
                result = cached;
                return true;
            }
            result = null;
            return false;
        }

        public void SetSessionPlannedQuestions(int sessionId, List<PlannedStarQuestion> questions, string provider)
        {
            if (sessionId <= 0 || questions == null || questions.Count == 0) return;
            _cache.Set(
                SessionPlanKey(sessionId),
                new PrefetchedStarQuestions(questions, provider, DateTime.UtcNow),
                TimeSpan.FromHours(6));
        }

        public bool TryGetPlannedQuestionForIndex(int sessionId, int zeroBasedQuestionIndex, out PlannedStarQuestion? planned, out string provider)
        {
            if (_cache.TryGetValue(SessionPlanKey(sessionId), out PrefetchedStarQuestions? cached)
                && cached != null
                && zeroBasedQuestionIndex >= 0
                && zeroBasedQuestionIndex < cached.Questions.Count)
            {
                planned = cached.Questions[zeroBasedQuestionIndex];
                provider = cached.Provider;
                return true;
            }
            planned = null;
            provider = "smart_fallback";
            return false;
        }

        public void EnqueuePrefetchRound2Questions(
            int runId,
            int userId,
            string targetRole,
            string cvText,
            string? jdText,
            int starCount,
            bool isPro,
            bool allowCloudFallback,
            byte targetLevel = 1)
        {
            if (runId <= 0) return;
            if (TryGetPrefetchedRunQuestions(runId, out _)) return;

            string inflightKey = $"iv_v2_prefetch_inflight:{runId}";
            if (_cache.TryGetValue(inflightKey, out bool _)) return;
            _cache.Set(inflightKey, true, TimeSpan.FromMinutes(3));

            _queue.Writer.TryWrite(new PrefetchV2Job(
                runId,
                userId,
                targetRole,
                cvText ?? string.Empty,
                jdText ?? string.Empty,
                Math.Clamp(starCount, 1, 10),
                isPro,
                allowCloudFallback,
                Math.Clamp(targetLevel, (byte)1, (byte)3)));
        }

        public void EnqueuePrefetchSessionQuestions(
            int sessionId,
            int userId,
            string targetRole,
            string cvText,
            string? jdText,
            int starCount,
            bool isPro,
            bool allowCloudFallback,
            byte targetLevel,
            string firstQuestionAlreadyAsked)
        {
            if (sessionId <= 0 || starCount <= 1) return;
            string inflightKey = $"iv_sess_prefetch_inflight:{sessionId}";
            if (_cache.TryGetValue(inflightKey, out bool _)) return;
            _cache.Set(inflightKey, true, TimeSpan.FromMinutes(3));

            _queue.Writer.TryWrite(new PrefetchSessionJob(
                sessionId,
                userId,
                targetRole,
                cvText ?? string.Empty,
                jdText ?? string.Empty,
                Math.Clamp(starCount, 2, 10),
                isPro,
                allowCloudFallback,
                Math.Clamp(targetLevel, (byte)1, (byte)3),
                firstQuestionAlreadyAsked ?? string.Empty));
        }

        public void EnqueueGradeStarAnswer(
            int sessionId,
            int candidateMessageId,
            int userId,
            string targetRole,
            string? jdContext,
            string question,
            string candidateAnswer,
            int maxQuestions,
            bool isPro,
            bool allowCloudFallback,
            bool finalizeAfterGrade,
            string? focusTelemetryJson = null,
            string? codeEvidenceContext = null)
        {
            _queue.Writer.TryWrite(new GradeStarJob(
                sessionId,
                candidateMessageId,
                userId,
                targetRole,
                jdContext ?? string.Empty,
                question,
                candidateAnswer,
                Math.Clamp(maxQuestions, 1, 10),
                isPro,
                allowCloudFallback,
                finalizeAfterGrade,
                focusTelemetryJson,
                codeEvidenceContext));
        }

        /// <summary>
        /// Tìm đoạn mã thực thi tiêu biểu từ kho GitHub/GitLab của ứng viên (ưu tiên cache DB 7 ngày;
        /// khi chạy ngầm lúc thi Vòng 1 cho phép tự quét nhanh rule_basic 0-token nếu CV hoặc Kho cá nhân có link Git).
        /// </summary>
        public static async Task<InterviewCodeEvidenceContext?> ResolveStudentGitCodeSnippetAsync(
            AppDbContext db,
            IGitEvaluationService? gitEval,
            int userId,
            string cvText,
            bool allowBackgroundScan,
            CancellationToken ct)
        {
            try
            {
                var cutoff = DateTime.UtcNow.AddDays(-7);

                // 1. Ưu tiên đọc từ kết quả chấm Git gần nhất của chính user đã có sẵn bằng chứng AST
                if (userId > 0)
                {
                    var userRows = await db.GitEvaluations.AsNoTracking()
                        .Where(g => g.UserId == userId && g.EvaluatedAt >= cutoff && g.MetricsJson != null)
                        .OrderByDescending(g => g.EvaluatedAt)
                        .Take(4)
                        .ToListAsync(ct);

                    foreach (var r in userRows)
                    {
                        var found = GitCodeEvidenceHelper.ExtractBestSnippetFromMetricsJson(r.MetricsJson);
                        if (found != null) return found;
                    }
                }

                // 2. Bóc link GitHub/GitLab từ CV hoặc Kho cá nhân
                var gitUrls = GitEvaluationService.ExtractGitUrlsFromText(cvText ?? string.Empty);
                if (gitUrls.Count == 0 && userId > 0)
                {
                    string vaultGh = await ProfileContactLinksHelper.GetSavedGithubLinkFromVaultAsync(db, userId, ct);
                    if (!string.IsNullOrWhiteSpace(vaultGh))
                        gitUrls = GitEvaluationService.ExtractGitUrlsFromText(vaultGh);
                }

                string? targetUrl = gitUrls.FirstOrDefault();
                if (string.IsNullOrWhiteSpace(targetUrl)) return null;

                if (GitEvaluationService.TryParseGitTarget(targetUrl, out string host, out string owner, out string? repo))
                {
                    string prefix = host.Equals("gitlab.com", StringComparison.OrdinalIgnoreCase) ? "gitlab:" : "";
                    string normTarget = string.IsNullOrEmpty(repo)
                        ? $"{prefix}{owner.ToLowerInvariant()}"
                        : $"{prefix}{owner.ToLowerInvariant()}/{repo.ToLowerInvariant()}";
                    string normOwner = $"{prefix}{owner.ToLowerInvariant()}";

                    var byTarget = await db.GitEvaluations.AsNoTracking()
                        .Where(g => (g.NormalizedTarget == normTarget || g.NormalizedTarget == normOwner)
                                    && g.EvaluatedAt >= cutoff && g.MetricsJson != null)
                        .OrderByDescending(g => g.EvaluatedAt)
                        .Take(3)
                        .ToListAsync(ct);

                    foreach (var r in byTarget)
                    {
                        var found = GitCodeEvidenceHelper.ExtractBestSnippetFromMetricsJson(r.MetricsJson);
                        if (found != null) return found;
                    }
                }

                // 3. Nếu chưa có trong DB nhưng được phép quét ngầm (lúc đang thi Vòng 1) -> tự gọi rule_basic 0-token
                if (allowBackgroundScan && gitEval != null)
                {
                    await gitEval.EvaluateAsync(new GitEvaluateRequestDto
                    {
                        CompanyId = 0,
                        GithubUrl = targetUrl,
                        EvalMode = "rule_basic",
                        ForceRefresh = false,
                        RequestUserId = userId,
                        LiveCvText = cvText
                    }, null, ct);

                    var freshRow = await db.GitEvaluations.AsNoTracking()
                        .Where(g => g.UserId == userId && g.MetricsJson != null)
                        .OrderByDescending(g => g.EvaluatedAt)
                        .FirstOrDefaultAsync(ct);

                    if (freshRow != null)
                        return GitCodeEvidenceHelper.ExtractBestSnippetFromMetricsJson(freshRow.MetricsJson);
                }
            }
            catch
            {
                // Tuyệt đối không làm gián đoạn luồng tạo đề phỏng vấn STAR khi mạng Git chậm
            }
            return null;
        }

        public void EnqueueFinalizeSession(
            int sessionId,
            string targetRole,
            string? jdContext,
            int maxQuestions,
            bool isPro,
            bool allowCloudFallback,
            string? focusTelemetryJson = null)
        {
            if (sessionId <= 0) return;
            _queue.Writer.TryWrite(new FinalizeSessionJob(
                sessionId,
                targetRole,
                jdContext ?? string.Empty,
                Math.Clamp(maxQuestions, 1, 10),
                isPro,
                allowCloudFallback,
                focusTelemetryJson));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var job in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    switch (job)
                    {
                        case PrefetchV2Job p:
                            await HandlePrefetchRunAsync(p, stoppingToken);
                            break;
                        case PrefetchSessionJob ps:
                            await HandlePrefetchSessionAsync(ps, stoppingToken);
                            break;
                        case GradeStarJob g:
                            await HandleGradeStarAsync(g, stoppingToken);
                            break;
                        case FinalizeSessionJob f:
                            await HandleFinalizeSessionAsync(f, stoppingToken);
                            break;
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[InterviewAiBg] Lỗi xử lý tác vụ nền {JobType}", job.GetType().Name);
                }
            }
        }

        private async Task<(List<PlannedStarQuestion> Questions, string Provider, bool Ok, string? Error)> GenerateBatchInternalAsync(
            IAIService aiService,
            string targetRole,
            string cvText,
            string jdText,
            int starCount,
            bool isPro,
            bool allowCloudFallback,
            byte targetLevel)
        {
            var (sysPrompt, userPrompt) = StarEvaluationCalibrator.BuildQuestionBatchPrompt(
                targetRole, cvText, jdText, starCount, targetLevel);

            var res = await aiService.GenerateContentWithMetadataAsync(
                prompt: userPrompt,
                isPro: isPro,
                systemInstruction: sysPrompt,
                temperature: 0.45,
                responseJson: true,
                allowCloudFallbackOverride: allowCloudFallback);

            var parsed = new List<PlannedStarQuestion>();
            if (!res.IsError && !string.IsNullOrWhiteSpace(res.Content))
            {
                try
                {
                    string cleaned = StripJsonFence(res.Content);
                    using var doc = JsonDocument.Parse(cleaned);
                    if (doc.RootElement.TryGetProperty("questions", out var arr) && arr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in arr.EnumerateArray())
                        {
                            if (el.ValueKind != JsonValueKind.Object) continue;
                            string topic = el.TryGetProperty("topic", out var tp) ? (tp.GetString() ?? "Kỹ thuật & Dự án IT").Trim() : "Kỹ thuật & Dự án IT";
                            string q = el.TryGetProperty("question", out var qp) ? (qp.GetString() ?? string.Empty).Trim() : string.Empty;
                            if (!string.IsNullOrWhiteSpace(q))
                            {
                                parsed.Add(new PlannedStarQuestion(
                                    topic.Length > 100 ? topic[..100] : topic,
                                    q));
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[InterviewAiBg] Lỗi giải mã JSON sinh bộ câu hỏi STAR.");
                }
            }

            if (parsed.Count < starCount)
            {
                var fallbacks = StarEvaluationCalibrator.BuildFallbackInterviewQuestions(targetRole, starCount, targetLevel);
                foreach (var fb in fallbacks)
                {
                    if (parsed.Count >= starCount) break;
                    if (!parsed.Any(x => x.Question.Equals(fb.Question, StringComparison.OrdinalIgnoreCase)))
                    {
                        parsed.Add(new PlannedStarQuestion(fb.Topic, fb.Question));
                    }
                }
            }

            string provider = !res.IsError && !string.IsNullOrWhiteSpace(res.ProviderLabel)
                ? res.ProviderLabel
                : "smart_fallback";

            return (parsed.Take(starCount).ToList(), provider, !res.IsError, res.IsError ? res.Content : null);
        }

        private async Task HandlePrefetchRunAsync(PrefetchV2Job job, CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var aiService = scope.ServiceProvider.GetRequiredService<IAIService>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var gitEval = scope.ServiceProvider.GetService<IGitEvaluationService>();

            var sw = Stopwatch.StartNew();
            var (questions, provider, ok, err) = await GenerateBatchInternalAsync(
                aiService, job.TargetRole, job.CvText, job.JdText, job.StarCount,
                job.IsPro, job.AllowCloudFallback, job.TargetLevel);
            sw.Stop();

            // Cầu nối Vòng 2 xoáy dòng code thật từ GitHub/GitLab ứng viên (quét ngầm rule_basic 0-token nếu chưa có cache)
            var codeCtx = await ResolveStudentGitCodeSnippetAsync(db, gitEval, job.UserId, job.CvText, allowBackgroundScan: true, ct);
            if (codeCtx != null && questions.Count > 0)
            {
                var grounded = GitCodeEvidenceHelper.BuildCodeGroundedStarQuestion(codeCtx, job.TargetRole);
                int injectIdx = questions.Count >= 2 ? 1 : 0;
                questions[injectIdx] = new PlannedStarQuestion(grounded.Topic, grounded.Question, grounded.CodeContext);
            }

            await WriteAiLogAsync(db, job.UserId, "Interview_V2_Prefetch", provider, (int)sw.ElapsedMilliseconds, ok, err, ct);

            if (questions.Count > 0)
            {
                _cache.Set(
                    PrefetchRunKey(job.RunId),
                    new PrefetchedStarQuestions(questions, provider, DateTime.UtcNow),
                    TimeSpan.FromHours(24));
                _logger.LogInformation(
                    "[InterviewAiBg] Đã sinh ngầm {Count} câu STAR Vòng 2 cho Run #{RunId} qua {Provider} ({Ms}ms)",
                    questions.Count, job.RunId, provider, sw.ElapsedMilliseconds);
            }
        }

        private async Task HandlePrefetchSessionAsync(PrefetchSessionJob job, CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var aiService = scope.ServiceProvider.GetRequiredService<IAIService>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var gitEval = scope.ServiceProvider.GetService<IGitEvaluationService>();

            var sw = Stopwatch.StartNew();
            var (questions, provider, ok, err) = await GenerateBatchInternalAsync(
                aiService, job.TargetRole, job.CvText, job.JdText, job.StarCount,
                job.IsPro, job.AllowCloudFallback, job.TargetLevel);
            sw.Stop();

            await WriteAiLogAsync(db, job.UserId, "Interview_Star_Prefetch", provider, (int)sw.ElapsedMilliseconds, ok, err, ct);

            // Đặt câu 1 đã hỏi vào vị trí index 0, các câu sinh mới nối từ index 1..N-1
            var list = new List<PlannedStarQuestion>
            {
                new("Câu hỏi mở đầu", job.FirstQuestionAlreadyAsked)
            };
            foreach (var q in questions)
            {
                if (list.Count >= job.StarCount) break;
                if (!q.Question.Equals(job.FirstQuestionAlreadyAsked, StringComparison.OrdinalIgnoreCase))
                    list.Add(q);
            }

            // Nếu đã có cache GitHub 7 ngày (hoặc quét nhanh 0-token), đưa 1 câu xoáy dòng code vào câu 2
            var codeCtx = await ResolveStudentGitCodeSnippetAsync(db, gitEval, job.UserId, job.CvText, allowBackgroundScan: false, ct);
            if (codeCtx != null && list.Count >= 2)
            {
                var grounded = GitCodeEvidenceHelper.BuildCodeGroundedStarQuestion(codeCtx, job.TargetRole);
                list[1] = new PlannedStarQuestion(grounded.Topic, grounded.Question, grounded.CodeContext);
            }

            SetSessionPlannedQuestions(job.SessionId, list, provider);
        }

        private async Task HandleGradeStarAsync(GradeStarJob job, CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var aiService = scope.ServiceProvider.GetRequiredService<IAIService>();

            var msg = await db.InterviewMessages.FirstOrDefaultAsync(m => m.MessageID == job.CandidateMessageId, ct);
            if (msg == null) return;

            string evalPrompt = StarEvaluationCalibrator.BuildStarEvaluationPrompt(
                job.TargetRole, job.JdContext, job.Question, job.CandidateAnswer, job.CodeEvidenceContext);

            var sw = Stopwatch.StartNew();
            var evalRes = await aiService.GenerateContentWithMetadataAsync(
                prompt: evalPrompt,
                isPro: job.IsPro,
                systemInstruction: "Bạn là Giám khảo Phỏng vấn Kỹ thuật Cấp cao. Bắt buộc trả về đúng 1 đối tượng JSON hợp lệ theo schema STAR.",
                temperature: 0.2,
                responseJson: true,
                allowCloudFallbackOverride: job.AllowCloudFallback);
            sw.Stop();

            await WriteAiLogAsync(
                db,
                job.UserId,
                "Interview_Star_GradeBg",
                string.IsNullOrWhiteSpace(evalRes.ProviderLabel) ? "AI Gateway" : evalRes.ProviderLabel,
                (int)sw.ElapsedMilliseconds,
                !evalRes.IsError,
                evalRes.IsError ? evalRes.Content : null,
                ct);

            int s = 12, t = 12, a = 24, r = 10;
            string generalFeedback = "Đã ghi nhận câu trả lời kỹ thuật của bạn.";
            string strength = string.Empty;
            string improvement = string.Empty;
            string englishFeedbackJson = "{}";
            string providerLabel = string.IsNullOrWhiteSpace(evalRes.ProviderLabel) ? "AI Gateway" : evalRes.ProviderLabel;

            if (!evalRes.IsError && !string.IsNullOrWhiteSpace(evalRes.Content))
            {
                string cleaned = StripJsonFence(evalRes.Content);
                bool parsedOk = false;
                try
                {
                    using var doc = JsonDocument.Parse(cleaned);
                    var root = doc.RootElement;
                    s = ReadJsonInt(root, "situationScore", "star_s", s);
                    t = ReadJsonInt(root, "taskScore", "star_t", t);
                    a = ReadJsonInt(root, "actionScore", "star_a", a);
                    r = ReadJsonInt(root, "resultScore", "star_r", r);

                    if (root.TryGetProperty("generalFeedback", out var gf) && !string.IsNullOrWhiteSpace(gf.GetString()))
                        generalFeedback = gf.GetString()!.Trim();
                    else if (root.TryGetProperty("feedback", out var fb) && !string.IsNullOrWhiteSpace(fb.GetString()))
                        generalFeedback = fb.GetString()!.Trim();

                    if (root.TryGetProperty("strength", out var st) && st.ValueKind == JsonValueKind.String)
                        strength = st.GetString()!.Trim();
                    if (root.TryGetProperty("improvement", out var imp) && imp.ValueKind == JsonValueKind.String)
                        improvement = imp.GetString()!.Trim();

                    englishFeedbackJson = cleaned;
                    parsedOk = true;
                }
                catch
                {
                    // Trích xuất cứu hộ Regex khi JSON bị cắt cụt token
                    var sm = Regex.Match(cleaned, @"""(?:situationScore|star_s)""\s*:\s*(\d+)");
                    if (sm.Success) int.TryParse(sm.Groups[1].Value, out s);
                    var tm = Regex.Match(cleaned, @"""(?:taskScore|star_t)""\s*:\s*(\d+)");
                    if (tm.Success) int.TryParse(tm.Groups[1].Value, out t);
                    var am = Regex.Match(cleaned, @"""(?:actionScore|star_a)""\s*:\s*(\d+)");
                    if (am.Success) int.TryParse(am.Groups[1].Value, out a);
                    var rm = Regex.Match(cleaned, @"""(?:resultScore|star_r)""\s*:\s*(\d+)");
                    if (rm.Success) int.TryParse(rm.Groups[1].Value, out r);
                    var fbm = Regex.Match(cleaned, @"""(?:generalFeedback|feedback)""\s*:\s*""([^""]+)""");
                    if (fbm.Success) generalFeedback = fbm.Groups[1].Value;
                    englishFeedbackJson = cleaned;
                    parsedOk = sm.Success || am.Success;
                }

                if (!parsedOk)
                {
                    int wc = job.CandidateAnswer.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
                    int est = Math.Clamp(35 + Math.Min(40, wc / 2), 20, 75);
                    s = (int)Math.Round(est * 0.2);
                    t = (int)Math.Round(est * 0.2);
                    a = (int)Math.Round(est * 0.4);
                    r = Math.Max(0, est - s - t - a);
                }
            }
            else
            {
                // Fallback định lượng an toàn khi AI tạm bận để phiên không bao giờ treo vĩnh viễn
                int wc = job.CandidateAnswer.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
                int est = Math.Clamp(35 + Math.Min(40, wc / 2), 20, 75);
                s = (int)Math.Round(est * 0.2);
                t = (int)Math.Round(est * 0.2);
                a = (int)Math.Round(est * 0.4);
                r = Math.Max(0, est - s - t - a);
                generalFeedback = "AI tạm bận nên hệ thống ước lượng sơ bộ theo độ đầy đủ câu trả lời. Bạn nên bổ sung rõ bối cảnh, giải pháp kỹ thuật và số liệu kết quả theo chuẩn STAR.";
                providerLabel = "fallback_calibrator";
            }

            // Lớp hiệu chỉnh chống chấm ảo bắt buộc
            var cal = StarEvaluationCalibrator.Calibrate(
                job.Question, job.CandidateAnswer, s, t, a, r, generalFeedback, strength, improvement);

            msg.StarSituationScore = cal.S;
            msg.StarTaskScore = cal.T;
            msg.StarActionScore = cal.A;
            msg.StarResultScore = cal.R;
            msg.Score = cal.Total;
            msg.Feedback = cal.Feedback;
            msg.EnglishFeedback = englishFeedbackJson;
            msg.AiProvider = providerLabel;

            await db.SaveChangesAsync(ct);

            if (job.FinalizeAfterGrade)
            {
                await HandleFinalizeSessionAsync(new FinalizeSessionJob(
                    job.SessionId,
                    job.TargetRole,
                    job.JdContext,
                    job.MaxQuestions,
                    job.IsPro,
                    job.AllowCloudFallback,
                    job.FocusTelemetryJson), ct);
            }
        }

        private async Task HandleFinalizeSessionAsync(FinalizeSessionJob job, CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var aiService = scope.ServiceProvider.GetRequiredService<IAIService>();
            var emotionService = scope.ServiceProvider.GetRequiredService<IEmotionDeliveryService>();

            var session = await db.InterviewSessions
                .Include(s => s.Job)
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == job.SessionId, ct);

            if (session == null || session.Status == 1) return;

            var candidateMsgs = session.Messages
                .Where(m => m.Role == "candidate" && m.Score.HasValue)
                .OrderBy(m => m.CreatedAt)
                .ToList();

            double avgOverall = candidateMsgs.Any() ? candidateMsgs.Average(m => m.Score ?? 0) : 0;
            double avgS = candidateMsgs.Any() ? candidateMsgs.Average(m => m.StarSituationScore ?? 0) : 0;
            double avgT = candidateMsgs.Any() ? candidateMsgs.Average(m => m.StarTaskScore ?? 0) : 0;
            double avgA = candidateMsgs.Any() ? candidateMsgs.Average(m => m.StarActionScore ?? 0) : 0;
            double avgR = candidateMsgs.Any() ? candidateMsgs.Average(m => m.StarResultScore ?? 0) : 0;

            session.OverallScore = (int)Math.Round(avgOverall);
            session.Status = 1;
            session.CompletedAt = DateTime.Now;

            string summaryPrompt = $@"Bạn là Giám khảo Phỏng vấn Cấp cao. Hãy tổng kết toàn diện buổi phỏng vấn vị trí {job.TargetRole} của ứng viên{(!string.IsNullOrWhiteSpace(job.JdContext) ? $" đối chiếu với yêu cầu công việc (JD): {job.JdContext}" : "")}.
Dữ liệu điểm STAR trung bình đạt được:
- Situation (Bối cảnh): {avgS:F1}/20 điểm
- Task (Nhiệm vụ): {avgT:F1}/20 điểm
- Action (Hành động kỹ thuật): {avgA:F1}/40 điểm
- Result (Kết quả & Đo lường): {avgR:F1}/20 điểm
- Tổng điểm chung cuộc: {avgOverall:F1}/100 điểm

Nội dung các câu trả lời:
" + string.Join("\n", candidateMsgs.Select((m, i) => $"Câu {i + 1} (S:{m.StarSituationScore}, T:{m.StarTaskScore}, A:{m.StarActionScore}, R:{m.StarResultScore} | Tổng: {m.Score}đ): {m.Content}")) + @"

Yêu cầu nhận xét cô đọng 150–200 từ gồm: Thế mạnh kỹ thuật, Điểm yếu cần khắc phục, Độ thâm niên phù hợp (Fresher/Junior/Middle) và Lời khuyên cụ thể.";

            string finalEvaluation;
            try
            {
                var sumRes = await aiService.GenerateContentWithMetadataAsync(
                    prompt: summaryPrompt,
                    isPro: job.IsPro,
                    systemInstruction: "Bạn là Giám khảo Phỏng vấn Cấp cao. Viết nhận xét tổng kết bằng tiếng Việt súc tích 150-200 từ.",
                    temperature: 0.4,
                    responseJson: false,
                    allowCloudFallbackOverride: job.AllowCloudFallback);

                finalEvaluation = (!sumRes.IsError && !string.IsNullOrWhiteSpace(sumRes.Content))
                    ? sumRes.Content.Trim()
                    : $"Ứng viên hoàn thành {candidateMsgs.Count} câu hỏi phỏng vấn cho vị trí {job.TargetRole} với điểm trung bình {session.OverallScore}/100 (S: {avgS:F1}/20, T: {avgT:F1}/20, A: {avgA:F1}/40, R: {avgR:F1}/20).";
            }
            catch
            {
                finalEvaluation = $"Ứng viên hoàn thành {candidateMsgs.Count} câu hỏi phỏng vấn cho vị trí {job.TargetRole} với điểm trung bình {session.OverallScore}/100 (S: {avgS:F1}/20, T: {avgT:F1}/20, A: {avgA:F1}/40, R: {avgR:F1}/20).";
            }

            var timing = InterviewFocusHelper.ParseTimingMetadata(session.AiEvaluation, job.MaxQuestions * 240);
            var focusPayload = InterviewFocusHelper.TryDeserialize(job.FocusTelemetryJson);
            if (focusPayload == null)
            {
                var (_, existingFocus) = InterviewFocusHelper.ExtractTelemetry(session.AiEvaluation);
                focusPayload = existingFocus;
            }
            var sanitizedFocus = InterviewFocusHelper.SanitizeTelemetry(
                focusPayload,
                timing.StartedAt ?? session.CreatedAt,
                session.CompletedAt,
                timing.TimeLimitSeconds);

            session.AiEvaluation = InterviewFocusHelper.EmbedTelemetry(finalEvaluation, sanitizedFocus);
            await db.SaveChangesAsync(ct);

            if (session.RunId.HasValue)
            {
                await UpdateRunProgressFromBackgroundAsync(db, emotionService, scope.ServiceProvider, session.RunId.Value, ct);
            }
        }

        private static async Task UpdateRunProgressFromBackgroundAsync(
            AppDbContext db,
            IEmotionDeliveryService emotionService,
            IServiceProvider sp,
            int runId,
            CancellationToken ct)
        {
            var run = await db.InterviewRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
            if (run == null) return;

            var sessions = await db.InterviewSessions
                .Include(s => s.Messages)
                .Where(s => s.RunId == runId)
                .OrderByDescending(s => s.SessionID)
                .ToListAsync(ct);

            var latestCase = sessions.FirstOrDefault(s => s.RoundNumber == 2 && s.InterviewType == 4);
            var latestStar = sessions.FirstOrDefault(s => s.RoundNumber == 2 && s.InterviewType == 0);

            bool caseDone = latestCase == null || latestCase.Status == 1;
            bool starDone = latestStar == null || latestStar.Status == 1;
            if (!(caseDone && starDone && (latestCase != null || latestStar != null))) return;

            int csScore = latestCase?.OverallScore ?? 0;
            int stScore = latestStar?.OverallScore ?? 0;
            int r2Score = (latestCase != null && latestStar != null)
                ? (int)Math.Round(csScore * 0.40 + stScore * 0.60)
                : (latestStar?.OverallScore ?? latestCase?.OverallScore ?? 0);
            bool r2Eliminated = (latestCase != null && csScore < 40) || (latestStar != null && stScore < 40);
            bool r2Passed = r2Score >= run.PassThreshold && !r2Eliminated;

            run.Round2Score = r2Score;
            if (latestStar != null && latestStar.Status == 1)
            {
                var emSummary = emotionService.BuildSessionSummary(latestStar.Messages);
                if (emSummary != null && emSummary.TotalSamples > 0)
                {
                    run.EmotionSummaryJson = JsonSerializer.Serialize(emSummary);
                }
            }

            int finalScore = (int)Math.Round((run.Round1Score ?? r2Score) * 0.40 + r2Score * 0.60);
            if (r2Passed)
            {
                run.Status = InterviewRun.StatusPassed;
                run.FinalScore = finalScore;
                run.CompletedAt = DateTime.Now;
            }
            else if (run.RetriesUsed >= run.MaxRetries)
            {
                run.Status = InterviewRun.StatusFailed;
                run.FinalScore = finalScore;
                run.CompletedAt = DateTime.Now;
            }

            await db.SaveChangesAsync(ct);

            // Hook cập nhật bậc thích ứng 3 cấp nếu AdaptiveLevelService đã được đăng ký (SMARTCV-81)
            var adaptiveSvc = sp.GetService<IAdaptiveLevelService>();
            if (adaptiveSvc != null)
            {
                await adaptiveSvc.ApplyCompletedRunAsync(run, ct);
            }
        }

        private async Task WriteAiLogAsync(
            AppDbContext db,
            int userId,
            string actionType,
            string providerLabel,
            int latencyMs,
            bool isSuccess,
            string? errorMessage,
            CancellationToken ct)
        {
            try
            {
                var usage = LlmTelemetryContext.TakeLastUsage();
                db.AILogs.Add(new AILog
                {
                    UserID = userId > 0 ? userId : null,
                    RequestType = actionType,
                    InputText = string.Empty,
                    OutputText = string.Empty,
                    ApiProvider = usage?.Provider ?? (providerLabel.Length > 40 ? providerLabel[..40] : providerLabel),
                    ModelName = usage?.ModelName,
                    PromptTokens = usage?.PromptTokens ?? 0,
                    CompletionTokens = usage?.CompletionTokens ?? 0,
                    UsedTokens = usage?.TotalTokens ?? 0,
                    LatencyMs = latencyMs,
                    EstimatedCostUsd = usage?.EstimatedCostUsd ?? 0m,
                    IsSuccess = isSuccess,
                    ErrorMessage = string.IsNullOrWhiteSpace(errorMessage) ? null : (errorMessage.Length > 300 ? errorMessage[..300] : errorMessage),
                    CreatedAt = DateTime.Now
                });
                await db.SaveChangesAsync(ct);
            }
            catch { }
        }

        private static string StripJsonFence(string raw)
        {
            string s = (raw ?? string.Empty).Trim();
            if (s.StartsWith("```", StringComparison.Ordinal))
            {
                int nl = s.IndexOf('\n');
                if (nl >= 0) s = s[(nl + 1)..];
                int end = s.LastIndexOf("```", StringComparison.Ordinal);
                if (end >= 0) s = s[..end];
            }
            int firstBrace = s.IndexOf('{');
            int lastBrace = s.LastIndexOf('}');
            if (firstBrace >= 0 && lastBrace > firstBrace)
            {
                s = s[firstBrace..(lastBrace + 1)];
            }
            return s.Trim();
        }

        private static int ReadJsonInt(JsonElement root, string key1, string key2, int fallback)
        {
            foreach (var k in new[] { key1, key2 })
            {
                if (root.TryGetProperty(k, out var prop))
                {
                    if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out int v)) return v;
                    if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out double d)) return (int)Math.Round(d);
                    if (prop.ValueKind == JsonValueKind.String && double.TryParse(prop.GetString(), out double ds)) return (int)Math.Round(ds);
                }
            }
            return fallback;
        }
    }
}
