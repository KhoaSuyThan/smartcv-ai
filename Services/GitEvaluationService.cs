using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    public sealed class GitEvaluateRequestDto
    {
        public int CompanyId { get; set; }
        public int? ApplicationId { get; set; }
        public int? ResumeId { get; set; }
        public string? GithubUrl { get; set; }
        /// <summary>"auto", "rule_basic" (0 token) hoặc "ai_deep" (4 trụ cột · 12 tiêu chí + AI nhận xét &amp; 3 câu hỏi xoáy repo).</summary>
        public string EvalMode { get; set; } = "auto";
        public bool ForceRefresh { get; set; } = false;
        public int RequestUserId { get; set; }
        public string? LiveCvText { get; set; }
    }

    public sealed class GitEvaluationServiceResult
    {
        public int StatusCode { get; init; } = StatusCodes.Status200OK;
        public object Payload { get; init; } = new { success = false };
    }

    public sealed class GitSubCriterionScore
    {
        [JsonProperty("key")]
        public string Key { get; set; } = string.Empty;
        [JsonProperty("label")]
        public string Label { get; set; } = string.Empty;
        [JsonProperty("score")]
        public int Score { get; set; }
        [JsonProperty("maxScore")]
        public int MaxScore { get; set; }
        [JsonProperty("evidence")]
        public string Evidence { get; set; } = string.Empty;
    }

    public sealed class GitPillarRubric
    {
        [JsonProperty("key")]
        public string Key { get; set; } = string.Empty;
        [JsonProperty("title")]
        public string Title { get; set; } = string.Empty;
        [JsonProperty("weightPercent")]
        public int WeightPercent { get; set; }
        [JsonProperty("score")]
        public int Score { get; set; }
        [JsonProperty("maxScore")]
        public int MaxScore { get; set; }
        [JsonProperty("note")]
        public string Note { get; set; } = string.Empty;
        [JsonProperty("subCriteria")]
        public List<GitSubCriterionScore> SubCriteria { get; set; } = new();
    }

    public interface IGitEvaluationService
    {
        Task<GitEvaluationServiceResult> EvaluateAsync(
            GitEvaluateRequestDto req,
            ClaimsPrincipal? userPrincipal = null,
            CancellationToken ct = default);
    }

    /// <summary>
    /// Engine đánh giá kho mã nguồn GitHub &amp; GitLab 4 trụ cột · 12 tiêu chí (SMARTCV-77):
    /// - Đọc GitHub PAT mã hóa AES từ GeminiConfigs.GitHubApiKey (fallback appsettings GitHub:PersonalAccessToken).
    /// - Chọn Top 3–5 dự án tiêu biểu (ưu tiên repo ghi trong CV + Pinned GraphQL + hạ điểm bài tập môn học).
    /// - Chấm song song kiểm soát SemaphoreSlim(8) cho GitHub REST API &amp; hỗ trợ GitLab Public API v4.
    /// - Chế độ ai_deep kiểm tra IAiQuotaService, gọi IAIService theo /Admin/GeminiConfig và lưu AILogs.
    /// - Cache 24h trong SQL Server bảng GitEvaluations (hỗ trợ nâng cấp rule_basic -> ai_deep không gọi lại Git API).
    /// </summary>
    public sealed class GitEvaluationService : IGitEvaluationService
    {
        private readonly AppDbContext _db;
        private readonly IHttpClientFactory _httpFactory;
        private readonly IConfiguration _config;
        private readonly IEncryptionService _encryption;
        private readonly IAIService _aiService;
        private readonly IAiQuotaService _aiQuotaService;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<GitEvaluationService> _logger;

        // Nhận diện link GitHub & GitLab, có hoặc không có https://
        private static readonly Regex GitUrlRegex = new(
            @"(?<![A-Za-z0-9@._-])(?:https?://)?(?:www\.)?(github\.com|gitlab\.com)/([A-Za-z0-9](?:[A-Za-z0-9-]{0,37}[A-Za-z0-9])?)(?:/([A-Za-z0-9_.-]+))?",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex ConventionalCommitRegex = new(
            @"^(feat|fix|docs|style|refactor|perf|test|build|ci|chore|revert)(\([a-z0-9_./-]+\))?!?:\s+.+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex HomeworkOrStaticRepoRegex = new(
            @"(baitap|bai[-_]?tap|buoi\d+|thuchanh|thbmtt|^thweb|lab\d+|week\d+|chuong\d+|_c\d+$|homework|assignment|exercise|^test[a-z0-9]*$|^cvcanhan|portfolio|_demo$|-demo$)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly HashSet<string> TrivialCommitMessages = new(StringComparer.OrdinalIgnoreCase)
        {
            "first commit", "second commit", "initial commit", "update", "fix", "test", "commit",
            "wip", "done", "ok", "abc", "123", "final", "final fix", "update readme.md", "add files via upload"
        };

        private static readonly HashSet<string> ReservedGitPaths = new(StringComparer.OrdinalIgnoreCase)
        {
            "features", "explore", "topics", "collections", "events", "sponsors", "pricing",
            "login", "join", "settings", "notifications", "pulls", "issues", "marketplace", "orgs", "about", "users", "groups"
        };

        private const string GitDeepReviewSystemPrompt = @"Bạn là Tech Lead đánh giá GitHub/GitLab ứng viên IT theo 4 trụ cột (Tiến trình 25%, Đóng góp 25%, Kiến trúc/Tự động hóa 30%, Tài liệu 20%).
CHỈ bám sát số liệu bằng chứng thật được cung cấp (không bịa), trả lời ngắn gọn, súc tích bằng tiếng Việt.
CHỈ trả về đúng 1 JSON object hợp lệ (không markdown fence, không chữ giải thích bên ngoài):
{
  ""executiveSummary"": ""Nhận xét tổng quan 2 câu về chất lượng kỹ thuật và độ chuyên nghiệp Git."",
  ""cvConsistencyVerdict"": ""1 câu nhận định độ tin cậy so với vai trò/CV."",
  ""strengths"": [""Điểm mạnh 1"", ""Điểm mạnh 2"", ""Điểm mạnh 3""],
  ""risks"": [""Điểm cần cải thiện/xác minh 1"", ""Điểm cần cải thiện/xác minh 2""],
  ""interviewQuestions"": [
    {""question"": ""Câu hỏi xoáy repo 1"", ""reason"": ""Mục đích kiểm chứng ngắn""},
    {""question"": ""Câu hỏi xoáy repo 2"", ""reason"": ""Mục đích kiểm chứng ngắn""},
    {""question"": ""Câu hỏi xoáy repo 3"", ""reason"": ""Mục đích kiểm chứng ngắn""}
  ]
}";

        public GitEvaluationService(
            AppDbContext db,
            IHttpClientFactory httpFactory,
            IConfiguration config,
            IEncryptionService encryption,
            IAIService aiService,
            IAiQuotaService aiQuotaService,
            IWebHostEnvironment env,
            ILogger<GitEvaluationService> logger)
        {
            _db = db;
            _httpFactory = httpFactory;
            _config = config;
            _encryption = encryption;
            _aiService = aiService;
            _aiQuotaService = aiQuotaService;
            _env = env;
            _logger = logger;
        }

        public async Task<GitEvaluationServiceResult> EvaluateAsync(
            GitEvaluateRequestDto req,
            ClaimsPrincipal? userPrincipal = null,
            CancellationToken ct = default)
        {
            if (req == null)
                return OkResult(new { success = false, message = "Thiếu dữ liệu yêu cầu đánh giá Git." });

            string requestedMode = (req.EvalMode ?? "auto").Trim().ToLowerInvariant();
            if (requestedMode != "auto" && requestedMode != "ai_deep" && requestedMode != "rule_basic")
                requestedMode = "rule_basic";
            string effectiveEvalMode = requestedMode == "ai_deep" ? "ai_deep" : "rule_basic";

            Application? application = null;
            Resume? linkedResume = null;
            string cvHintText = string.Empty;
            string roleHint = string.Empty;
            var detectedUrls = new List<string>();

            if (req.ApplicationId.HasValue && req.ApplicationId.Value > 0)
            {
                application = await _db.Applications
                    .AsNoTracking()
                    .Include(a => a.Job)
                    .Include(a => a.Resume)
                        .ThenInclude(r => r.User)
                    .Include(a => a.Resume)
                        .ThenInclude(r => r.CanvasDocument)
                    .Include(a => a.Resume)
                        .ThenInclude(r => r.ResumeSections)
                    .FirstOrDefaultAsync(a => a.ApplicationID == req.ApplicationId.Value, ct);

                if (application == null)
                    return OkResult(new { success = false, message = "Không tìm thấy hồ sơ ứng tuyển." });

                linkedResume = application.Resume;
                roleHint = application.Job?.Title ?? linkedResume?.JobTitle ?? string.Empty;
                var extracted = await ExtractGitUrlsAndTextFromResumeAsync(linkedResume, null, ct);
                detectedUrls = extracted.Urls;
                cvHintText = extracted.Text;
            }
            else if (req.ResumeId.HasValue && req.ResumeId.Value > 0)
            {
                linkedResume = await _db.Resumes
                    .AsNoTracking()
                    .Include(r => r.User)
                    .Include(r => r.CanvasDocument)
                    .Include(r => r.ResumeSections)
                    .FirstOrDefaultAsync(r => r.ResumeID == req.ResumeId.Value, ct);

                roleHint = linkedResume?.JobTitle ?? linkedResume?.Title ?? string.Empty;
                var extracted = await ExtractGitUrlsAndTextFromResumeAsync(linkedResume, req.LiveCvText, ct);
                detectedUrls = extracted.Urls;
                cvHintText = extracted.Text;
            }
            else if (!string.IsNullOrWhiteSpace(req.LiveCvText))
            {
                cvHintText = req.LiveCvText.Trim();
                detectedUrls = ExtractGitUrlsFromText(cvHintText);
            }

            string rawUrl = (req.GithubUrl ?? string.Empty).Trim();
            bool cvHasGitLink = detectedUrls.Count > 0;

            // Khi chấm hồ sơ ứng tuyển đã có link Git trong CV -> ưu tiên bám đúng chủ tài khoản Git trong CV
            if (application != null && cvHasGitLink)
            {
                string? firstGh = detectedUrls.FirstOrDefault(u => u.Contains("github.com/", StringComparison.OrdinalIgnoreCase));
                string cvPrimaryUrl = (!string.IsNullOrWhiteSpace(firstGh) && TryParseGitTarget(firstGh, out _, out string cvOwner, out _))
                    ? $"https://github.com/{cvOwner}"
                    : detectedUrls[0];

                if (string.IsNullOrWhiteSpace(rawUrl))
                {
                    rawUrl = cvPrimaryUrl;
                }
                else if (TryParseGitTarget(rawUrl, out _, out string reqOwner, out _)
                         && TryParseGitTarget(cvPrimaryUrl, out _, out string trueCvOwner, out _)
                         && !reqOwner.Equals(trueCvOwner, StringComparison.OrdinalIgnoreCase))
                {
                    rawUrl = cvPrimaryUrl;
                }
            }
            else if (string.IsNullOrWhiteSpace(rawUrl))
            {
                string? firstGh = detectedUrls.FirstOrDefault(u => u.Contains("github.com/", StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrWhiteSpace(firstGh) && TryParseGitTarget(firstGh, out _, out string detOwner, out _))
                    rawUrl = $"https://github.com/{detOwner}";
                else
                    rawUrl = detectedUrls.FirstOrDefault() ?? string.Empty;
            }

            if (string.IsNullOrWhiteSpace(rawUrl))
            {
                return OkResult(new
                {
                    success = false,
                    needManualUrl = true,
                    detectedUrls,
                    message = "Không tìm thấy liên kết GitHub/GitLab trong CV. Vui lòng dán link (profile hoặc repo) để chấm."
                });
            }

            if (!TryParseGitTarget(rawUrl, out string host, out string owner, out string? repo))
            {
                return OkResult(new
                {
                    success = false,
                    needManualUrl = true,
                    message = "Liên kết Git không hợp lệ. Hỗ trợ dạng https://github.com/username, https://github.com/username/repo hoặc https://gitlab.com/username/repo."
                });
            }

            string hostPrefix = host.Equals("gitlab.com", StringComparison.OrdinalIgnoreCase) ? "gitlab:" : "";
            string normalizedTarget = string.IsNullOrEmpty(repo)
                ? $"{hostPrefix}{owner.ToLowerInvariant()}"
                : $"{hostPrefix}{owner.ToLowerInvariant()}/{repo.ToLowerInvariant()}";
            string canonicalUrl = string.IsNullOrEmpty(repo)
                ? $"https://{host}/{owner}"
                : $"https://{host}/{owner}/{repo}";

            // Kiểm tra cache 24h thông minh (tránh tốn lượt GitHub API & token LLM khi đóng/mở lại modal)
            if (!req.ForceRefresh)
            {
                var cutoff = DateTime.UtcNow.AddHours(-24);
                var recentRows = await _db.GitEvaluations
                    .AsNoTracking()
                    .Where(g => g.NormalizedTarget == normalizedTarget && g.EvaluatedAt >= cutoff)
                    .OrderByDescending(g => g.EvaluatedAt)
                    .Take(6)
                    .ToListAsync(ct);

                bool IsFreshFormat(GitEvaluation row) =>
                    host.Equals("gitlab.com", StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrWhiteSpace(row.MetricsJson) && row.MetricsJson.Contains("\"repoDetails\"", StringComparison.Ordinal));

                var latestRule = recentRows.FirstOrDefault(r => r.EvalMode == "rule_basic" && IsFreshFormat(r));
                var latestAi = recentRows.FirstOrDefault(r => r.EvalMode == "ai_deep" && IsFreshFormat(r));
                bool aiIsUpToDate = latestAi != null && (latestRule == null || latestAi.EvaluatedAt >= latestRule.EvaluatedAt);

                GitEvaluation? cached = requestedMode switch
                {
                    "auto" => aiIsUpToDate ? latestAi : latestRule,
                    "rule_basic" => aiIsUpToDate ? latestAi : latestRule,
                    "ai_deep" => aiIsUpToDate ? latestAi : null,
                    _ => latestRule
                };

                if (cached != null)
                {
                    if (application != null)
                        await SaveOrUpdateLinkForApplicationAsync(cached, application, req.CompanyId, ct);

                    return OkResult(BuildResponseObject(cached, fromCache: true, detectedUrls));
                }

                // Nâng cấp từ bản Rule 24h -> AI Deep: kiểm tra quota LLM và tái dùng MetricsJson (không gọi lại GitHub API)
                if (requestedMode == "ai_deep" && host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
                {
                    if (latestRule != null && !string.IsNullOrWhiteSpace(latestRule.MetricsJson))
                    {
                        var quotaCheck = await CheckDeepReviewQuotaAsync(req.RequestUserId, userPrincipal);
                        if (!quotaCheck.Allowed)
                        {
                            return new GitEvaluationServiceResult
                            {
                                StatusCode = StatusCodes.Status429TooManyRequests,
                                Payload = new { success = false, message = quotaCheck.Message }
                            };
                        }

                        return await UpgradeCachedRuleToAiDeepAsync(
                            latestRule, req, application, linkedResume, owner, repo, roleHint, cvHintText, detectedUrls, quotaCheck.IsPro, ct);
                    }
                }
            }

            // Kiểm tra quota ngày trước khi chạy ai_deep mới (rule_basic 0 token -> luôn miễn phí)
            bool isProForDeep = false;
            if (effectiveEvalMode == "ai_deep")
            {
                var quotaCheck = await CheckDeepReviewQuotaAsync(req.RequestUserId, userPrincipal);
                if (!quotaCheck.Allowed)
                {
                    return new GitEvaluationServiceResult
                    {
                        StatusCode = StatusCodes.Status429TooManyRequests,
                        Payload = new { success = false, message = quotaCheck.Message }
                    };
                }
                isProForDeep = quotaCheck.IsPro;
            }

            string githubToken = await ResolveGitHubPatAsync(ct);

            if (host.Equals("gitlab.com", StringComparison.OrdinalIgnoreCase))
            {
                return await EvaluateGitLabAsync(
                    req, application, linkedResume, owner, repo, effectiveEvalMode, isProForDeep, roleHint, cvHintText, detectedUrls, normalizedTarget, canonicalUrl, ct);
            }

            return await EvaluateGitHubAsync(
                req, application, linkedResume, owner, repo, githubToken, effectiveEvalMode, isProForDeep, roleHint, cvHintText, detectedUrls, normalizedTarget, canonicalUrl, ct);
        }

        /// <summary>
        /// Tính điểm độ tiêu biểu của 1 repository (0-100đ) để chọn Top 3–5 dự án xứng đáng chấm nhất:
        /// - Ưu tiên tuyệt đối repo ghi trong CV (100đ) và thưởng repo được ghim (Pinned trên GitHub).
        /// - Khớp kỹ năng CV/JD (25đ) + Độ mới (34đ) + Quy mô log(size) (25đ) + Hoàn chỉnh &amp; Pinned/Stars (16đ).
        /// - Tự động hạ điểm các repo bài tập thực hành / bài nộp môn học / trang tĩnh nhỏ.
        /// </summary>
        public static int ComputeRepoImportanceScore(
            string repoName,
            string? language,
            string? description,
            IEnumerable<string>? topics,
            int sizeKb,
            int stars,
            int forks,
            bool hasHomepage,
            bool hasLicense,
            DateTime? pushedAtUtc,
            string cvOrRoleHint,
            bool isListedInCv,
            bool isPinned = false)
        {
            if (isListedInCv) return 100;

            int score = 0;
            string nameLower = (repoName ?? string.Empty).ToLowerInvariant();
            string hintLower = (cvOrRoleHint ?? string.Empty).ToLowerInvariant();
            string langLower = (language ?? string.Empty).ToLowerInvariant();
            string descLower = (description ?? string.Empty).ToLowerInvariant();
            var topicList = (topics ?? Enumerable.Empty<string>()).Select(t => t.ToLowerInvariant()).ToList();

            // 1. Độ khớp kỹ năng CV/JD & tên dự án (tối đa 25đ)
            int matchPts = 0;
            if (!string.IsNullOrEmpty(hintLower))
            {
                if (!string.IsNullOrEmpty(langLower) && hintLower.Contains(langLower)) matchPts += 15;
                else if (langLower == "c#" && (hintLower.Contains(".net") || hintLower.Contains("csharp") || hintLower.Contains("dotnet"))) matchPts += 15;
                else if (langLower == "typescript" && (hintLower.Contains("javascript") || hintLower.Contains("react") || hintLower.Contains("node") || hintLower.Contains("web"))) matchPts += 14;
                else if (langLower == "dart" && (hintLower.Contains("flutter") || hintLower.Contains("mobile") || hintLower.Contains("dart"))) matchPts += 15;
                else if (langLower == "python" && (hintLower.Contains("ai") || hintLower.Contains("ml") || hintLower.Contains("data") || hintLower.Contains("fastapi"))) matchPts += 15;

                int topicHits = topicList.Count(t => t.Length >= 2 && hintLower.Contains(t));
                matchPts += Math.Min(10, topicHits * 4);

                if (matchPts < 25)
                {
                    var nameTokens = Regex.Split(nameLower, @"[^a-z0-9]+").Where(t => t.Length >= 3);
                    if (nameTokens.Any(tk => hintLower.Contains(tk)))
                        matchPts += 10;
                }
                if (matchPts == 0 && !string.IsNullOrEmpty(descLower))
                {
                    foreach (var kw in new[] { "api", "web", "ai", "ml", "backend", "frontend", "mobile", "docker", "sql", "react", "dotnet", "python", "flutter", "websocket" })
                    {
                        if (hintLower.Contains(kw) && descLower.Contains(kw)) { matchPts += 10; break; }
                    }
                }
            }
            else if (!string.IsNullOrEmpty(langLower))
            {
                matchPts = 12;
            }
            score += Math.Min(25, matchPts);

            // 2. Độ mới & hoạt động gần đây (tối đa 34đ)
            double daysAgo = pushedAtUtc.HasValue ? Math.Max(0, (DateTime.UtcNow - pushedAtUtc.Value).TotalDays) : 999;
            if (daysAgo <= 30) score += 34;
            else if (daysAgo <= 90) score += 28;
            else if (daysAgo <= 180) score += 16;
            else if (daysAgo <= 300) score += 6;
            else score += 1;

            // 3. Quy mô thực chất theo thang log10(sizeKb) (tối đa 25đ)
            if (sizeKb > 0)
            {
                int sizePts = (int)Math.Round(Math.Min(25.0, Math.Log10(sizeKb + 1) * 6.5));
                score += sizePts;
            }

            // 4. Độ hoàn chỉnh, Pinned suy giảm theo tuổi repo & tương tác (tối đa 16đ)
            int polishPts = 0;
            if (isPinned)
            {
                if (daysAgo <= 90) polishPts += 14;
                else if (daysAgo <= 180) polishPts += 8;
                else polishPts += 3;
            }
            if (!string.IsNullOrWhiteSpace(description) && description.Trim().Length >= 10) polishPts += 4;
            if (hasHomepage) polishPts += 3;
            if (hasLicense) polishPts += 2;
            polishPts += Math.Min(4, stars + forks);
            score += Math.Min(16, polishPts);

            // 5. Hạ điểm bài tập thực hành / bài nộp môn học / trang tĩnh nhỏ
            if (!isPinned)
            {
                if (HomeworkOrStaticRepoRegex.IsMatch(repoName ?? string.Empty))
                    score -= 28;
                if ((langLower == "css" || langLower == "html") && sizeKb < 10000)
                    score -= 10;
            }

            return Math.Clamp(score, 0, 99);
        }

        /// <summary>
        /// Tính điểm tổng toàn tài khoản có trọng số từ Top 3–5 dự án (40% / 25% / 20% / 8% / 7%).
        /// </summary>
        public static int ComputeWeightedProfileScore(IReadOnlyList<int> orderedRepoScores)
        {
            if (orderedRepoScores == null || orderedRepoScores.Count == 0) return 0;
            if (orderedRepoScores.Count == 1) return Math.Clamp(orderedRepoScores[0], 0, 100);

            double[] baseWeights = { 0.40, 0.25, 0.20, 0.08, 0.07 };
            int take = Math.Min(orderedRepoScores.Count, baseWeights.Length);
            double weightSum = 0;
            double weightedVal = 0;
            for (int i = 0; i < take; i++)
            {
                weightSum += baseWeights[i];
                weightedVal += orderedRepoScores[i] * baseWeights[i];
            }
            return (int)Math.Round(Math.Clamp(weightedVal / Math.Max(0.01, weightSum), 0, 100));
        }

        public static List<string> ExtractGitUrlsFromText(string? text)
        {
            var repoLinks = new List<string>();
            var profileLinks = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (Match m in GitUrlRegex.Matches(text ?? string.Empty))
            {
                string host = m.Groups[1].Value.Trim().ToLowerInvariant();
                string owner = m.Groups[2].Value.Trim();
                string repo = m.Groups[3].Success ? m.Groups[3].Value.Trim().TrimEnd('.', ',', ';', ')', ']') : string.Empty;
                if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) repo = repo[..^4];
                if (string.IsNullOrWhiteSpace(owner) || ReservedGitPaths.Contains(owner)) continue;

                string clean = string.IsNullOrWhiteSpace(repo)
                    ? $"https://{host}/{owner}"
                    : $"https://{host}/{owner}/{repo}";

                if (!seen.Add(clean)) continue;
                if (!string.IsNullOrWhiteSpace(repo)) repoLinks.Add(clean);
                else profileLinks.Add(clean);
            }

            repoLinks.AddRange(profileLinks);
            return repoLinks;
        }

        public static bool TryParseGitTarget(string? rawUrl, out string host, out string owner, out string? repo)
        {
            host = "github.com";
            owner = string.Empty;
            repo = null;
            string input = (rawUrl ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(input)) return false;

            if (!input.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                && !input.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (input.StartsWith("github.com/", StringComparison.OrdinalIgnoreCase)
                    || input.StartsWith("gitlab.com/", StringComparison.OrdinalIgnoreCase)
                    || input.StartsWith("www.github.com/", StringComparison.OrdinalIgnoreCase)
                    || input.StartsWith("www.gitlab.com/", StringComparison.OrdinalIgnoreCase))
                    input = "https://" + input;
                else
                    return false;
            }

            var match = GitUrlRegex.Match(input);
            if (!match.Success) return false;

            host = match.Groups[1].Value.Trim().ToLowerInvariant();
            owner = match.Groups[2].Value.Trim();
            if (string.IsNullOrWhiteSpace(owner) || ReservedGitPaths.Contains(owner))
                return false;

            if (match.Groups[3].Success)
            {
                string r = match.Groups[3].Value.Trim().TrimEnd('.', ',', ';', ')', ']');
                if (r.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) r = r[..^4];
                if (!string.IsNullOrWhiteSpace(r)) repo = r;
            }
            return true;
        }

        // ========================================================
        // NHÁNH CHẤM GITHUB & GITLAB
        // ========================================================
        private sealed class EvaluatedRepoBundle
        {
            public string Owner { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string FullName => $"{Owner}/{Name}";
            public string HtmlUrl { get; set; } = string.Empty;
            public string DefaultBranch { get; set; } = "main";
            public string Language { get; set; } = "Khác";
            public int Stars { get; set; }
            public int SizeKb { get; set; }
            public int ImportanceScore { get; set; }
            public bool InCv { get; set; }
            public bool IsPinned { get; set; }
            public bool HasLicense { get; set; }
            public string UpdatedAt { get; set; } = string.Empty;
            public bool RateLimited { get; set; }
            public string? ErrorMessage { get; set; }
            public RubricComputationResult? Rubric { get; set; }
        }

        private async Task<GitEvaluationServiceResult> EvaluateGitHubAsync(
            GitEvaluateRequestDto req,
            Application? application,
            Resume? linkedResume,
            string owner,
            string? repo,
            string githubToken,
            string evalMode,
            bool isProForDeep,
            string roleHint,
            string cvHintText,
            List<string> detectedUrls,
            string normalizedTarget,
            string canonicalUrl,
            CancellationToken ct)
        {
            using var client = _httpFactory.CreateClient("github");
            string evalOwner = owner;
            bool isProfileMode = string.IsNullOrEmpty(repo);
            string? profileNote = null;

            int publicRepoCount = 0;
            int originalRepoCount = 0;
            var topLanguages = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            var cvRepoNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var u in detectedUrls)
            {
                if (TryParseGitTarget(u, out _, out string uOwner, out string? uRepo)
                    && uOwner.Equals(owner, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrEmpty(uRepo))
                {
                    cvRepoNames.Add(uRepo);
                }
            }

            var userReposTask = FetchGithubJsonAsync(client, $"https://api.github.com/users/{Uri.EscapeDataString(owner)}/repos?sort=pushed&per_page=100", githubToken, ct);
            var pinnedTask = FetchPinnedRepoNamesAsync(client, owner, githubToken, ct);
            await Task.WhenAll(userReposTask, pinnedTask);

            var userReposRes = userReposTask.Result;
            var pinnedRepoNames = pinnedTask.Result;
            var rankedCandidates = new List<(JObject Repo, int Importance, bool InCv, bool IsPinned)>();
            var allRepoMap = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);

            if (userReposRes.Success && userReposRes.Json is JArray repoArr)
            {
                publicRepoCount = repoArr.Count;
                foreach (var rObj in repoArr.OfType<JObject>())
                {
                    bool isFork = (bool?)rObj["fork"] == true;
                    int sizeKb = (int?)rObj["size"] ?? 0;
                    string rName = rObj["name"]?.ToString() ?? string.Empty;
                    string? lang = rObj["language"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(rName)) allRepoMap[rName] = rObj;

                    if (!isFork) originalRepoCount++;
                    if (!string.IsNullOrWhiteSpace(lang))
                        topLanguages[lang] = topLanguages.GetValueOrDefault(lang, 0) + 1;

                    // Pre-filter: bỏ fork, repo rỗng < 5KB, và repo trang profile README (owner/owner)
                    if (isFork || sizeKb < 5 || rName.Equals(owner, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var topics = (rObj["topics"] as JArray)?.Select(t => t.ToString()).ToList() ?? new List<string>();
                    DateTime? pushedAt = DateTime.TryParse(rObj["pushed_at"]?.ToString(), out var dt) ? dt.ToUniversalTime() : null;
                    bool hasHomepage = !string.IsNullOrWhiteSpace(rObj["homepage"]?.ToString());
                    bool hasLic = rObj["license"] != null && rObj["license"]!.Type == JTokenType.Object;
                    int stars = (int?)rObj["stargazers_count"] ?? 0;
                    int forks = (int?)rObj["forks_count"] ?? 0;
                    bool inCv = cvRepoNames.Contains(rName);
                    bool isPinned = pinnedRepoNames.Contains(rName);

                    int imp = ComputeRepoImportanceScore(
                        rName, lang, rObj["description"]?.ToString(), topics,
                        sizeKb, stars, forks, hasHomepage, hasLic, pushedAt,
                        $"{roleHint} {cvHintText}", inCv, isPinned);

                    rankedCandidates.Add((rObj, imp, inCv, isPinned));
                }

                rankedCandidates = rankedCandidates
                    .OrderByDescending(x => x.Importance)
                    .ThenByDescending(x => x.IsPinned)
                    .ThenByDescending(x => (int?)x.Repo["size"] ?? 0)
                    .Take(5)
                    .ToList();
            }
            else if (userReposRes.RateLimited && isProfileMode)
            {
                return OkResult(new { success = false, rateLimited = true, message = userReposRes.ErrorMessage });
            }

            int maxParallelRepos = !string.IsNullOrWhiteSpace(githubToken) ? 5 : 3;
            var targetsToScore = new List<(JObject Repo, int Importance, bool InCv, bool IsPinned)>();
            var addedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!isProfileMode && !string.IsNullOrWhiteSpace(repo))
            {
                JObject? explicitObj = null;
                if (allRepoMap.TryGetValue(repo, out var foundInList))
                {
                    explicitObj = foundInList;
                }
                else
                {
                    var explicitRes = await FetchGithubJsonAsync(client, $"https://api.github.com/repos/{Uri.EscapeDataString(evalOwner)}/{Uri.EscapeDataString(repo)}", githubToken, ct);
                    if (explicitRes.RateLimited)
                        return OkResult(new { success = false, rateLimited = true, message = explicitRes.ErrorMessage });
                    if (explicitRes.Success && explicitRes.Json is JObject jo)
                        explicitObj = jo;
                    else
                    {
                        profileNote = $"Repo '{evalOwner}/{repo}' đang để Private hoặc không tồn tại — đã tự chuyển sang đánh giá tổng thể Top {rankedCandidates.Count} dự án công khai của '{evalOwner}'.";
                        isProfileMode = true;
                    }
                }

                if (explicitObj != null)
                {
                    string exName = explicitObj["name"]?.ToString() ?? repo;
                    targetsToScore.Add((explicitObj, 100, cvRepoNames.Contains(exName), pinnedRepoNames.Contains(exName)));
                    addedNames.Add(exName);
                }
            }

            foreach (var cand in rankedCandidates)
            {
                if (targetsToScore.Count >= maxParallelRepos) break;
                string cName = cand.Repo["name"]?.ToString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(cName) || !addedNames.Add(cName)) continue;
                targetsToScore.Add(cand);
            }

            // Quy tắc chuẩn 3–5 dự án công khai chính chủ khi đánh giá tổng thể hồ sơ
            if (isProfileMode && targetsToScore.Count < 3)
            {
                var availableRepos = targetsToScore.Select(t =>
                {
                    string rName = t.Repo["name"]?.ToString() ?? string.Empty;
                    return new
                    {
                        name = rName,
                        fullName = $"{evalOwner}/{rName}",
                        url = t.Repo["html_url"]?.ToString() ?? $"https://github.com/{evalOwner}/{rName}",
                        language = t.Repo["language"]?.ToString() ?? "Khác"
                    };
                }).ToList();

                string msg = targetsToScore.Count == 0
                    ? $"Hồ sơ GitHub '{owner}' chưa có dự án công khai chính chủ nào (không phải fork, ≥ 5KB) — chưa đủ điều kiện đánh giá tổng thể hồ sơ (yêu cầu tối thiểu 3–5 dự án)."
                    : $"Hồ sơ GitHub '{owner}' chỉ có {targetsToScore.Count}/3 dự án công khai chính chủ ({string.Join(", ", availableRepos.Select(r => r.name))}) — chưa đủ điều kiện đánh giá tổng thể hồ sơ (yêu cầu tối thiểu 3–5 dự án). Bạn có thể bấm chọn bên dưới để chấm riêng lẻ từng dự án.";

                return OkResult(new
                {
                    success = false,
                    insufficientRepos = true,
                    eligibleRepoCount = targetsToScore.Count,
                    minRequiredRepos = 3,
                    availableRepos,
                    message = msg
                });
            }

            if (targetsToScore.Count == 0)
            {
                return OkResult(new
                {
                    success = false,
                    needManualUrl = true,
                    message = $"Tài khoản GitHub '{owner}' chưa có dự án công khai chính chủ (không phải fork) đủ dữ liệu để đánh giá."
                });
            }

            // Chạy song song kiểm soát (tối đa 8 request đồng thời tránh GitHub secondary throttle)
            using var throttle = new SemaphoreSlim(8, 8);
            var evalTasks = targetsToScore
                .Select(t => EvaluateSingleGitHubRepoAsync(client, evalOwner, t.Repo, t.Importance, t.InCv, t.IsPinned, githubToken, throttle, ct))
                .ToArray();
            var allBundles = await Task.WhenAll(evalTasks);

            var rateHit = allBundles.FirstOrDefault(b => b.RateLimited);
            if (rateHit != null)
                return OkResult(new { success = false, rateLimited = true, message = rateHit.ErrorMessage });

            var evaluatedBundles = allBundles.Where(b => b.Rubric != null).ToList();
            if (evaluatedBundles.Count == 0)
                return OkResult(new { success = false, message = "Không thể đọc dữ liệu dự án từ GitHub API. Vui lòng thử lại." });

            var (profileOverallScore, profilePillars, profileHighlights, profileWarnings) = BuildProfileAggregateRubric(evalOwner, evaluatedBundles);
            var primaryBundle = evaluatedBundles[0];
            var primaryRubric = primaryBundle.Rubric!;

            if (string.IsNullOrWhiteSpace(profileNote))
            {
                profileNote = isProfileMode
                    ? $"Đánh giá tổng thể hồ sơ {evalOwner} trên {evaluatedBundles.Count} dự án tiêu biểu nhất (trọng số 40/25/20/8/7% trong {publicRepoCount} repo công khai)."
                    : $"Đang xem chi tiết dự án {primaryBundle.FullName} (đã chấm song song đủ {evaluatedBundles.Count} dự án tiêu biểu để chuyển đổi tức thì).";
            }

            // Chế độ AI Deep Review (gọi IAIService theo /Admin/GeminiConfig + lưu AILogs)
            JObject? aiReviewObj = null;
            string? aiProviderUsed = null;
            if (evalMode == "ai_deep")
            {
                string evidenceForAi = isProfileMode
                    ? BuildCompactMultiRepoEvidence(evalOwner, evaluatedBundles, profileOverallScore)
                    : primaryRubric.EvidenceTextForAi;

                string targetName = isProfileMode
                    ? $"Hồ sơ GitHub {evalOwner} (Top {evaluatedBundles.Count} repo)"
                    : primaryBundle.FullName;

                var (okAi, reviewJson, provider) = await CallLlmForGitDeepReviewAsync(
                    targetName,
                    $"{roleHint} {(cvHintText.Length > 180 ? cvHintText[..180] : cvHintText)}".Trim(),
                    evidenceForAi,
                    isProForDeep,
                    req.RequestUserId > 0 ? req.RequestUserId : (linkedResume?.UserID ?? 0));

                if (okAi && reviewJson != null)
                {
                    aiReviewObj = reviewJson;
                    aiProviderUsed = provider;
                }
                else
                {
                    aiReviewObj = BuildFallbackAiReview(evalOwner, primaryBundle.Name, primaryRubric);
                    aiProviderUsed = "Phân tích chuẩn";
                }
            }

            var activePillars = isProfileMode ? profilePillars : primaryRubric.Pillars;
            int overallScore = isProfileMode ? profileOverallScore : primaryRubric.OverallScore;
            int commitScore25 = activePillars[0].Score;
            int branchScore25 = activePillars[1].Score;
            int hygieneScore30 = activePillars[2].Score;
            int readmeScore20 = activePillars[3].Score;

            var repoDetails = evaluatedBundles.Select(b => new
            {
                fullName = b.FullName,
                name = b.Name,
                url = b.HtmlUrl,
                defaultBranch = b.DefaultBranch,
                language = b.Language,
                stars = b.Stars,
                sizeKb = b.SizeKb,
                importanceScore = b.ImportanceScore,
                inCv = b.InCv,
                isPinned = b.IsPinned,
                updatedAt = b.UpdatedAt,
                overallScore = b.Rubric!.OverallScore,
                grade = GradeOf(b.Rubric!.OverallScore),
                commitCount = b.Rubric!.CommitCount,
                meaningfulCommits = b.Rubric!.MeaningfulCommits,
                conventionalCommits = b.Rubric!.ConventionalCommits,
                activeDaysCount = b.Rubric!.ActiveDaysCount,
                branchCount = b.Rubric!.BranchCount,
                prCount = b.Rubric!.PrCount,
                contributorCount = b.Rubric!.ContributorCount,
                ownerCommitSharePct = b.Rubric!.OwnerCommitSharePct,
                hasReadme = b.Rubric!.HasReadme,
                readmeLength = b.Rubric!.ReadmeLength,
                hasGitignore = b.Rubric!.HasGitignore,
                hasDocker = b.Rubric!.HasDocker,
                hasGithubWorkflows = b.Rubric!.HasCi,
                hasTests = b.Rubric!.HasTests,
                highlights = b.Rubric!.Highlights,
                warnings = b.Rubric!.Warnings,
                pillars = b.Rubric!.Pillars
            }).ToList();

            var topRepos = repoDetails.Select(d => new
            {
                d.fullName,
                d.name,
                d.url,
                d.language,
                d.stars,
                d.sizeKb,
                d.importanceScore,
                d.overallScore,
                d.grade,
                d.inCv,
                d.isPinned,
                d.updatedAt
            }).ToList();

            string profileHtmlUrl = $"https://github.com/{evalOwner}";
            var metricsPayload = new
            {
                platform = "github",
                scope = isProfileMode ? "profile" : "repo",
                defaultView = isProfileMode ? "profile" : primaryBundle.FullName,
                profileOwner = evalOwner,
                profileHtmlUrl,
                evaluatedRepo = isProfileMode ? evalOwner : primaryBundle.FullName,
                repoHtmlUrl = isProfileMode ? profileHtmlUrl : primaryBundle.HtmlUrl,
                defaultBranch = primaryBundle.DefaultBranch,
                primaryLanguage = primaryBundle.Language,
                stars = evaluatedBundles.Sum(b => b.Stars),
                publicRepoCount,
                originalRepoCount,
                originalRatioPct = publicRepoCount > 0 ? (int)Math.Round(originalRepoCount * 100.0 / publicRepoCount) : 100,
                topLanguages = topLanguages.OrderByDescending(kv => kv.Value).Take(5).Select(kv => kv.Key).ToList(),
                profileWeightedScore = profileOverallScore,
                profileGrade = GradeOf(profileOverallScore),
                profilePillars,
                profileHighlights,
                profileWarnings,
                topRepos,
                repoDetails,
                hasGithubToken = !string.IsNullOrWhiteSpace(githubToken),
                profileNote,
                commitCount = primaryRubric.CommitCount,
                meaningfulCommits = primaryRubric.MeaningfulCommits,
                conventionalCommits = primaryRubric.ConventionalCommits,
                activeDaysCount = primaryRubric.ActiveDaysCount,
                branchCount = primaryRubric.BranchCount,
                branchNames = primaryRubric.BranchNames,
                prCount = primaryRubric.PrCount,
                contributorCount = primaryRubric.ContributorCount,
                ownerCommitSharePct = primaryRubric.OwnerCommitSharePct,
                hasReadme = primaryRubric.HasReadme,
                readmeLength = primaryRubric.ReadmeLength,
                hasGitignore = primaryRubric.HasGitignore,
                hasLicense = primaryBundle.HasLicense,
                hasDocker = primaryRubric.HasDocker,
                hasGithubWorkflows = primaryRubric.HasCi,
                hasTests = primaryRubric.HasTests,
                hasEnvExample = primaryRubric.HasEnvExample,
                junkFound = primaryRubric.JunkFound,
                highlights = isProfileMode ? profileHighlights : primaryRubric.Highlights,
                warnings = isProfileMode ? profileWarnings : primaryRubric.Warnings,
                pillars = activePillars
            };

            object? aiReviewPayload = BuildAiReviewPayload(aiReviewObj, aiProviderUsed, isProfileMode ? profileHighlights : primaryRubric.Highlights, isProfileMode ? profileWarnings : primaryRubric.Warnings);

            string savedGithubUrl = isProfileMode ? profileHtmlUrl : primaryBundle.HtmlUrl;
            string finalNormTarget = isProfileMode ? evalOwner.ToLowerInvariant() : normalizedTarget;
            var entity = new GitEvaluation
            {
                ApplicationId = application?.ApplicationID,
                ResumeId = linkedResume?.ResumeID ?? req.ResumeId,
                UserId = linkedResume?.UserID ?? (req.RequestUserId > 0 ? req.RequestUserId : null),
                CompanyId = req.CompanyId > 0 ? req.CompanyId : application?.Job?.CompanyID,
                GithubUrl = savedGithubUrl.Length > 500 ? savedGithubUrl[..500] : savedGithubUrl,
                NormalizedTarget = finalNormTarget.Length > 255 ? finalNormTarget[..255] : finalNormTarget,
                EvalMode = evalMode,
                OverallScore = (byte)overallScore,
                CommitScore = (byte)commitScore25,
                BranchScore = (byte)branchScore25,
                ReadmeScore = (byte)readmeScore20,
                HygieneScore = (byte)hygieneScore30,
                MetricsJson = JsonConvert.SerializeObject(metricsPayload),
                AiReviewJson = aiReviewPayload != null ? JsonConvert.SerializeObject(aiReviewPayload) : null,
                EvaluatedAt = DateTime.UtcNow
            };

            _db.GitEvaluations.Add(entity);
            await _db.SaveChangesAsync(ct);

            return OkResult(BuildResponseObject(entity, fromCache: false, detectedUrls));
        }

        private async Task<GitEvaluationServiceResult> EvaluateGitLabAsync(
            GitEvaluateRequestDto req,
            Application? application,
            Resume? linkedResume,
            string owner,
            string? repo,
            string evalMode,
            bool isProForDeep,
            string roleHint,
            string cvHintText,
            List<string> detectedUrls,
            string normalizedTarget,
            string canonicalUrl,
            CancellationToken ct)
        {
            using var client = _httpFactory.CreateClient("github");
            string evalOwner = owner;
            string? evalRepo = repo;
            string? profileNote = null;

            if (string.IsNullOrEmpty(evalRepo))
            {
                var projRes = await FetchGithubJsonAsync(client, $"https://gitlab.com/api/v4/users/{Uri.EscapeDataString(owner)}/projects?order_by=updated_at&per_page=10", null, ct);
                if (!projRes.Success || projRes.Json is not JArray pArr || pArr.Count == 0)
                    return OkResult(new { success = false, needManualUrl = true, message = $"Không tìm thấy dự án công khai nào trên GitLab cho '{owner}'." });

                var firstProj = pArr.OfType<JObject>().FirstOrDefault();
                evalRepo = firstProj?["path"]?.ToString();
                if (string.IsNullOrWhiteSpace(evalRepo))
                    return OkResult(new { success = false, message = "Không xác định được dự án GitLab tiêu biểu." });
                profileNote = $"Tự động chọn dự án GitLab gần nhất '{evalOwner}/{evalRepo}'.";
            }

            string encodedPath = Uri.EscapeDataString($"{evalOwner}/{evalRepo}");
            string glBase = $"https://gitlab.com/api/v4/projects/{encodedPath}";
            var projInfo = await FetchGithubJsonAsync(client, glBase, null, ct);
            if (!projInfo.Success || projInfo.Json is not JObject projObj)
                return OkResult(new { success = false, message = projInfo.ErrorMessage ?? "Không truy cập được dự án GitLab (có thể đang đặt Private)." });

            var commitsTask = FetchGithubJsonAsync(client, $"{glBase}/repository/commits?per_page=30", null, ct);
            var branchesTask = FetchGithubJsonAsync(client, $"{glBase}/repository/branches?per_page=30", null, ct);
            var mrsTask = FetchGithubJsonAsync(client, $"{glBase}/merge_requests?state=all&per_page=20", null, ct);
            var treeTask = FetchGithubJsonAsync(client, $"{glBase}/repository/tree?per_page=100", null, ct);
            await Task.WhenAll(commitsTask, branchesTask, mrsTask, treeTask);

            var ghLikeCommits = new JArray();
            foreach (var c in (commitsTask.Result.Json as JArray ?? new JArray()).OfType<JObject>())
            {
                ghLikeCommits.Add(new JObject
                {
                    ["commit"] = new JObject
                    {
                        ["message"] = c["title"]?.ToString() ?? c["message"]?.ToString() ?? string.Empty,
                        ["author"] = new JObject { ["date"] = c["committed_date"]?.ToString() ?? string.Empty, ["name"] = c["author_name"]?.ToString() ?? string.Empty }
                    }
                });
            }

            var ghLikeContents = new JArray();
            foreach (var f in (treeTask.Result.Json as JArray ?? new JArray()).OfType<JObject>())
                ghLikeContents.Add(new JObject { ["name"] = f["name"]?.ToString() ?? string.Empty, ["path"] = f["path"]?.ToString() ?? string.Empty });

            string defaultBranch = projObj["default_branch"]?.ToString() ?? "main";
            string repoHtmlUrl = projObj["web_url"]?.ToString() ?? canonicalUrl;
            bool hasReadme = !string.IsNullOrWhiteSpace(projObj["readme_url"]?.ToString());
            JObject? fakeReadme = hasReadme
                ? new JObject { ["content"] = Convert.ToBase64String(Encoding.UTF8.GetBytes($"# {projObj["name"]}\n{projObj["description"]}\nXem README tại {projObj["readme_url"]}")) }
                : null;

            var rubric = ComputeFourPillarRubric(
                evalOwner, evalRepo, defaultBranch,
                projObj["description"]?.ToString() ?? string.Empty, string.Empty, false,
                ghLikeCommits, branchesTask.Result.Json as JArray, mrsTask.Result.Json as JArray,
                fakeReadme, ghLikeContents, null, new JObject { ["tree"] = ghLikeContents });

            JObject? aiReviewObj = null;
            string? aiProvider = null;
            if (evalMode == "ai_deep")
            {
                var (okAi, reviewJson, provider) = await CallLlmForGitDeepReviewAsync(
                    $"{evalOwner}/{evalRepo} (GitLab)",
                    roleHint,
                    rubric.EvidenceTextForAi,
                    isProForDeep,
                    req.RequestUserId > 0 ? req.RequestUserId : (linkedResume?.UserID ?? 0));

                aiReviewObj = okAi && reviewJson != null ? reviewJson : BuildFallbackAiReview(evalOwner, evalRepo, rubric);
                aiProvider = okAi ? provider : "Phân tích chuẩn";
            }

            var metricsPayload = new
            {
                platform = "gitlab",
                evaluatedRepo = $"{evalOwner}/{evalRepo}",
                repoHtmlUrl,
                defaultBranch,
                primaryLanguage = "GitLab Project",
                stars = (int?)projObj["star_count"] ?? 0,
                profileNote,
                commitCount = rubric.CommitCount,
                meaningfulCommits = rubric.MeaningfulCommits,
                conventionalCommits = rubric.ConventionalCommits,
                activeDaysCount = rubric.ActiveDaysCount,
                branchCount = rubric.BranchCount,
                branchNames = rubric.BranchNames,
                prCount = rubric.PrCount,
                contributorCount = rubric.ContributorCount,
                ownerCommitSharePct = rubric.OwnerCommitSharePct,
                hasReadme = rubric.HasReadme,
                readmeLength = rubric.ReadmeLength,
                hasGitignore = rubric.HasGitignore,
                hasDocker = rubric.HasDocker,
                hasGithubWorkflows = rubric.HasCi,
                hasTests = rubric.HasTests,
                junkFound = rubric.JunkFound,
                highlights = rubric.Highlights,
                warnings = rubric.Warnings,
                pillars = rubric.Pillars
            };

            object? aiReviewPayload = BuildAiReviewPayload(aiReviewObj, aiProvider, rubric.Highlights, rubric.Warnings);

            var entity = new GitEvaluation
            {
                ApplicationId = application?.ApplicationID,
                ResumeId = linkedResume?.ResumeID ?? req.ResumeId,
                UserId = linkedResume?.UserID ?? (req.RequestUserId > 0 ? req.RequestUserId : null),
                CompanyId = req.CompanyId > 0 ? req.CompanyId : application?.Job?.CompanyID,
                GithubUrl = repoHtmlUrl.Length > 500 ? repoHtmlUrl[..500] : repoHtmlUrl,
                NormalizedTarget = normalizedTarget.Length > 255 ? normalizedTarget[..255] : normalizedTarget,
                EvalMode = evalMode,
                OverallScore = (byte)rubric.OverallScore,
                CommitScore = (byte)rubric.Pillars[0].Score,
                BranchScore = (byte)rubric.Pillars[1].Score,
                ReadmeScore = (byte)rubric.Pillars[3].Score,
                HygieneScore = (byte)rubric.Pillars[2].Score,
                MetricsJson = JsonConvert.SerializeObject(metricsPayload),
                AiReviewJson = aiReviewPayload != null ? JsonConvert.SerializeObject(aiReviewPayload) : null,
                EvaluatedAt = DateTime.UtcNow
            };

            _db.GitEvaluations.Add(entity);
            await _db.SaveChangesAsync(ct);
            return OkResult(BuildResponseObject(entity, fromCache: false, detectedUrls));
        }

        private async Task<GitEvaluationServiceResult> UpgradeCachedRuleToAiDeepAsync(
            GitEvaluation ruleCache,
            GitEvaluateRequestDto req,
            Application? application,
            Resume? linkedResume,
            string owner,
            string? repo,
            string roleHint,
            string cvHintText,
            List<string> detectedUrls,
            bool isProForDeep,
            CancellationToken ct)
        {
            var metricsJo = JObject.Parse(ruleCache.MetricsJson!);
            var sb = new StringBuilder();
            sb.AppendLine($"Đối tượng: {(string.IsNullOrEmpty(repo) ? owner : $"{owner}/{repo}")} | Điểm hiện tại: {ruleCache.OverallScore}/100");
            if (metricsJo["repoDetails"] is JArray rdArr)
            {
                foreach (var item in rdArr.OfType<JObject>())
                {
                    sb.AppendLine($"- {item["name"]} ({item["language"]}): {item["overallScore"]}/100 · {item["commitCount"]} commits, {item["branchCount"]} nhánh, {item["ownerCommitSharePct"]}% đóng góp, Docker:{item["hasDocker"]}, Test:{item["hasTests"]}, README:{item["hasReadme"]}");
                }
            }
            if (metricsJo["highlights"] is JArray hi && hi.Count > 0)
                sb.AppendLine("Điểm cộng: " + string.Join("; ", hi.Select(x => x.ToString()).Take(3)));
            if (metricsJo["warnings"] is JArray wa && wa.Count > 0)
                sb.AppendLine("Cảnh báo: " + string.Join("; ", wa.Select(x => x.ToString()).Take(3)));

            var (okAi, reviewJson, provider) = await CallLlmForGitDeepReviewAsync(
                string.IsNullOrEmpty(repo) ? $"Hồ sơ GitHub {owner}" : $"{owner}/{repo}",
                $"{roleHint} {(cvHintText.Length > 180 ? cvHintText[..180] : cvHintText)}".Trim(),
                sb.ToString(),
                isProForDeep,
                req.RequestUserId > 0 ? req.RequestUserId : (linkedResume?.UserID ?? 0));

            object aiReviewPayload;
            if (okAi && reviewJson != null)
            {
                aiReviewPayload = BuildAiReviewPayload(reviewJson, provider, new List<string>(), new List<string>())!;
            }
            else
            {
                aiReviewPayload = new
                {
                    provider = "Phân tích chuẩn",
                    executiveSummary = $"Hồ sơ {owner} đạt {ruleCache.OverallScore}/100 theo bảng chấm 4 trụ cột · 12 tiêu chí từ bằng chứng thật trên GitHub.",
                    cvConsistencyVerdict = "Đánh giá định lượng trực tiếp từ dữ liệu công khai trên GitHub.",
                    strengths = (metricsJo["highlights"] as JArray)?.Select(x => x.ToString()).ToList() ?? new List<string>(),
                    risks = (metricsJo["warnings"] as JArray)?.Select(x => x.ToString()).ToList() ?? new List<string>(),
                    interviewQuestions = new[]
                    {
                        new { question = $"Trong các dự án tiêu biểu của bạn trên GitHub ({owner}), quyết định kiến trúc nào bạn tự tin nhất?", reason = "Kiểm chứng mức độ làm chủ thiết kế hệ thống." },
                        new { question = "Bạn kiểm thử và triển khai các dự án này như thế nào để đảm bảo chạy ổn định trên môi trường mới?", reason = "Đánh giá tư duy tự động hóa và kiểm thử." },
                        new { question = "Trong dự án nhóm, bạn trực tiếp đảm nhận module và các Pull Request nào?", reason = "Xác minh đóng góp cá nhân thực tế." }
                    }
                };
            }

            var entity = new GitEvaluation
            {
                ApplicationId = application?.ApplicationID ?? ruleCache.ApplicationId,
                ResumeId = linkedResume?.ResumeID ?? ruleCache.ResumeId ?? req.ResumeId,
                UserId = linkedResume?.UserID ?? ruleCache.UserId ?? (req.RequestUserId > 0 ? req.RequestUserId : null),
                CompanyId = req.CompanyId > 0 ? req.CompanyId : (application?.Job?.CompanyID ?? ruleCache.CompanyId),
                GithubUrl = ruleCache.GithubUrl,
                NormalizedTarget = ruleCache.NormalizedTarget,
                EvalMode = "ai_deep",
                OverallScore = ruleCache.OverallScore,
                CommitScore = ruleCache.CommitScore,
                BranchScore = ruleCache.BranchScore,
                ReadmeScore = ruleCache.ReadmeScore,
                HygieneScore = ruleCache.HygieneScore,
                MetricsJson = ruleCache.MetricsJson,
                AiReviewJson = JsonConvert.SerializeObject(aiReviewPayload),
                EvaluatedAt = DateTime.UtcNow
            };
            _db.GitEvaluations.Add(entity);
            await _db.SaveChangesAsync(ct);

            return OkResult(BuildResponseObject(entity, fromCache: false, detectedUrls));
        }

        // ========================================================
        // ĐÁNH GIÁ 1 REPO & RUBRIC 4 TRỤ CỘT · 12 TIÊU CHÍ
        // ========================================================
        private async Task<EvaluatedRepoBundle> EvaluateSingleGitHubRepoAsync(
            HttpClient client,
            string evalOwner,
            JObject repoObj,
            int importanceScore,
            bool inCv,
            bool isPinned,
            string githubToken,
            SemaphoreSlim throttle,
            CancellationToken ct)
        {
            string rName = repoObj["name"]?.ToString() ?? string.Empty;
            string defaultBranch = repoObj["default_branch"]?.ToString() ?? "main";
            string repoDescription = repoObj["description"]?.ToString()?.Trim() ?? string.Empty;
            string homepageUrl = repoObj["homepage"]?.ToString()?.Trim() ?? string.Empty;
            string primaryLanguage = repoObj["language"]?.ToString() ?? "Khác";
            int repoStars = (int?)repoObj["stargazers_count"] ?? 0;
            int sizeKb = (int?)repoObj["size"] ?? 0;
            bool hasLicense = repoObj["license"] != null && repoObj["license"]!.Type == JTokenType.Object;
            string repoHtmlUrl = repoObj["html_url"]?.ToString() ?? $"https://github.com/{evalOwner}/{rName}";
            string updatedAt = DateTime.TryParse(repoObj["pushed_at"]?.ToString(), out var pdt) ? pdt.ToString("dd/MM/yyyy") : string.Empty;

            string repoApiBase = $"https://api.github.com/repos/{Uri.EscapeDataString(evalOwner)}/{Uri.EscapeDataString(rName)}";

            async Task<(bool Success, bool RateLimited, JToken? Json, string? ErrorMessage)> ThrottledGetAsync(string url)
            {
                await throttle.WaitAsync(ct);
                try { return await FetchGithubJsonAsync(client, url, githubToken, ct); }
                finally { throttle.Release(); }
            }

            var commitsTask = ThrottledGetAsync($"{repoApiBase}/commits?per_page=30");
            var branchesTask = ThrottledGetAsync($"{repoApiBase}/branches?per_page=30");
            var pullsTask = ThrottledGetAsync($"{repoApiBase}/pulls?state=all&per_page=20");
            var readmeTask = ThrottledGetAsync($"{repoApiBase}/readme");
            var contentsTask = ThrottledGetAsync($"{repoApiBase}/contents");
            var contributorsTask = ThrottledGetAsync($"{repoApiBase}/contributors?per_page=15");
            var treeTask = ThrottledGetAsync($"{repoApiBase}/git/trees/{Uri.EscapeDataString(defaultBranch)}?recursive=1");

            await Task.WhenAll(commitsTask, branchesTask, pullsTask, readmeTask, contentsTask, contributorsTask, treeTask);

            foreach (var r in new[] { commitsTask.Result, branchesTask.Result, pullsTask.Result, readmeTask.Result, contentsTask.Result })
            {
                if (r.RateLimited)
                    return new EvaluatedRepoBundle { Owner = evalOwner, Name = rName, RateLimited = true, ErrorMessage = r.ErrorMessage };
            }

            var rubric = ComputeFourPillarRubric(
                evalOwner, rName, defaultBranch, repoDescription, homepageUrl, hasLicense,
                commitsTask.Result.Json as JArray,
                branchesTask.Result.Json as JArray,
                pullsTask.Result.Json as JArray,
                readmeTask.Result.Success ? readmeTask.Result.Json as JObject : null,
                contentsTask.Result.Json as JArray,
                contributorsTask.Result.Json as JArray,
                treeTask.Result.Json as JObject);

            return new EvaluatedRepoBundle
            {
                Owner = evalOwner,
                Name = rName,
                HtmlUrl = repoHtmlUrl,
                DefaultBranch = defaultBranch,
                Language = primaryLanguage,
                Stars = repoStars,
                SizeKb = sizeKb,
                ImportanceScore = importanceScore,
                InCv = inCv,
                IsPinned = isPinned,
                HasLicense = hasLicense,
                UpdatedAt = updatedAt,
                Rubric = rubric
            };
        }

        private static (int OverallScore, List<GitPillarRubric> Pillars, List<string> Highlights, List<string> Warnings) BuildProfileAggregateRubric(
            string owner,
            List<EvaluatedRepoBundle> bundles)
        {
            if (bundles.Count == 1 && bundles[0].Rubric != null)
            {
                var r = bundles[0].Rubric!;
                return (r.OverallScore, r.Pillars, r.Highlights, r.Warnings);
            }

            double[] baseWeights = { 0.40, 0.25, 0.20, 0.08, 0.07 };
            int take = Math.Min(bundles.Count, baseWeights.Length);
            double wSum = 0;
            for (int i = 0; i < take; i++) wSum += baseWeights[i];

            int WeightedAvg(Func<EvaluatedRepoBundle, int> selector, int maxVal)
            {
                double val = 0;
                for (int i = 0; i < take; i++) val += selector(bundles[i]) * baseWeights[i];
                return Math.Clamp((int)Math.Round(val / Math.Max(0.01, wSum)), 0, maxVal);
            }

            int totalCommits = bundles.Sum(b => b.Rubric!.CommitCount);
            int totalConv = bundles.Sum(b => b.Rubric!.ConventionalCommits);
            int totalBranches = bundles.Sum(b => b.Rubric!.BranchCount);
            int totalPrs = bundles.Sum(b => b.Rubric!.PrCount);
            int avgOwnerShare = (int)Math.Round(bundles.Average(b => b.Rubric!.OwnerCommitSharePct));
            int teamRepoCount = bundles.Count(b => b.Rubric!.ContributorCount > 1);
            int dockerOrCiCount = bundles.Count(b => b.Rubric!.HasDocker || b.Rubric!.HasCi || b.Rubric!.HasTests);
            int cleanRepoCount = bundles.Count(b => b.Rubric!.HasGitignore && b.Rubric!.JunkFound.Count == 0);
            int readmeCount = bundles.Count(b => b.Rubric!.HasReadme);

            var templatePillars = bundles[0].Rubric!.Pillars;
            var aggPillars = new List<GitPillarRubric>();
            for (int pIdx = 0; pIdx < templatePillars.Count; pIdx++)
            {
                var tpl = templatePillars[pIdx];
                var subList = new List<GitSubCriterionScore>();
                int subSum = 0;
                for (int sIdx = 0; sIdx < tpl.SubCriteria.Count; sIdx++)
                {
                    var stpl = tpl.SubCriteria[sIdx];
                    int sc = WeightedAvg(b => b.Rubric!.Pillars[pIdx].SubCriteria[sIdx].Score, stpl.MaxScore);
                    subSum += sc;
                    string ev = stpl.Key switch
                    {
                        "commit_msg" => $"Tổng {totalCommits} commit gần nhất trên {bundles.Count} repo · {totalConv} chuẩn Conventional",
                        "cadence" => $"Trung bình {Math.Round(bundles.Average(b => b.Rubric!.ActiveDaysCount), 1)} ngày commit / dự án",
                        "branch_pr" => $"Tổng {totalBranches} nhánh · {totalPrs} Pull Request trên {bundles.Count} dự án",
                        "owner_share" => $"Chủ hồ sơ '{owner}' đóng góp trung bình {avgOwnerShare}% commit",
                        "team_balance" => teamRepoCount > 0 ? $"Có {teamRepoCount}/{bundles.Count} dự án làm việc nhóm nhiều thành viên" : $"Cả {bundles.Count} dự án là dự án cá nhân tự đảm nhận",
                        "consistency" => $"Điểm đều trên {bundles.Count} dự án tiêu biểu (thấp nhất {bundles.Min(b => b.Rubric!.OverallScore)}đ, cao nhất {bundles.Max(b => b.Rubric!.OverallScore)}đ)",
                        "structure" => $"Đánh giá cấu trúc thư mục trên {bundles.Count} dự án chính chủ",
                        "automation" => $"{dockerOrCiCount}/{bundles.Count} dự án có Docker, CI/CD hoặc Test tự động",
                        "hygiene" => $"{cleanRepoCount}/{bundles.Count} dự án sạch (.gitignore đầy đủ, không file rác)",
                        "readme_depth" => $"{readmeCount}/{bundles.Count} dự án có README.md mô tả dự án",
                        "reproducible" => $"Kiểm tra hướng dẫn cài đặt & tệp cấu hình mẫu trên {bundles.Count} dự án",
                        _ => $"Tổng hợp minh họa/demo trực quan trên {bundles.Count} dự án"
                    };
                    subList.Add(new GitSubCriterionScore
                    {
                        Key = stpl.Key,
                        Label = stpl.Label,
                        Score = sc,
                        MaxScore = stpl.MaxScore,
                        Evidence = ev
                    });
                }

                string pNote = tpl.Key switch
                {
                    "process" => $"Tổng hợp {bundles.Count} dự án: {totalCommits} commit, {totalBranches} nhánh, {totalPrs} PR.",
                    "collaboration" => $"Tỷ lệ đóng góp trung bình {avgOwnerShare}% · {teamRepoCount}/{bundles.Count} dự án nhóm.",
                    "architecture" => $"{dockerOrCiCount}/{bundles.Count} dự án có Docker/CI/Test · {cleanRepoCount}/{bundles.Count} repo sạch.",
                    _ => $"{readmeCount}/{bundles.Count} dự án có tài liệu README.md đầy đủ."
                };

                aggPillars.Add(new GitPillarRubric
                {
                    Key = tpl.Key,
                    Title = tpl.Title,
                    WeightPercent = tpl.WeightPercent,
                    Score = Math.Clamp(subSum, 0, tpl.MaxScore),
                    MaxScore = tpl.MaxScore,
                    Note = pNote,
                    SubCriteria = subList
                });
            }

            int overall = Math.Clamp(aggPillars.Sum(p => p.Score), 0, 100);
            var highlights = bundles.SelectMany(b => b.Rubric!.Highlights).Distinct().Take(4).ToList();
            var warnings = bundles.SelectMany(b => b.Rubric!.Warnings).Distinct().Take(4).ToList();
            return (overall, aggPillars, highlights, warnings);
        }

        private sealed class RubricComputationResult
        {
            public int OverallScore { get; set; }
            public List<GitPillarRubric> Pillars { get; set; } = new();
            public List<string> Highlights { get; set; } = new();
            public List<string> Warnings { get; set; } = new();
            public int CommitCount { get; set; }
            public int MeaningfulCommits { get; set; }
            public int ConventionalCommits { get; set; }
            public int ActiveDaysCount { get; set; }
            public int BranchCount { get; set; }
            public List<string> BranchNames { get; set; } = new();
            public int PrCount { get; set; }
            public int ContributorCount { get; set; }
            public int OwnerCommitSharePct { get; set; }
            public bool HasReadme { get; set; }
            public int ReadmeLength { get; set; }
            public bool HasGitignore { get; set; }
            public bool HasDocker { get; set; }
            public bool HasCi { get; set; }
            public bool HasTests { get; set; }
            public bool HasEnvExample { get; set; }
            public List<string> JunkFound { get; set; } = new();
            public string EvidenceTextForAi { get; set; } = string.Empty;
        }

        private static RubricComputationResult ComputeFourPillarRubric(
            string owner,
            string repo,
            string defaultBranch,
            string repoDescription,
            string homepageUrl,
            bool hasLicense,
            JArray? commitsArr,
            JArray? branchesArr,
            JArray? pullsArr,
            JObject? readmeObj,
            JArray? rootContentsArr,
            JArray? contributorsArr,
            JObject? treeObj)
        {
            var res = new RubricComputationResult();
            var commits = commitsArr ?? new JArray();
            var branches = branchesArr ?? new JArray();
            var pulls = pullsArr ?? new JArray();
            var rootItems = rootContentsArr ?? new JArray();
            var contributors = contributorsArr ?? new JArray();

            // --- TRỤ CỘT 1: TIẾN TRÌNH & KỶ LUẬT GIT (25% = 10 + 8 + 7) ---
            res.CommitCount = commits.Count;
            var activeDays = new HashSet<string>();
            var sampleCommits = new List<string>();
            var badSamples = new List<string>();

            foreach (var item in commits.OfType<JObject>())
            {
                string msg = (item["commit"]?["message"]?.ToString() ?? string.Empty).Split('\n')[0].Trim();
                string dateStr = item["commit"]?["author"]?["date"]?.ToString() ?? string.Empty;
                if (DateTime.TryParse(dateStr, out var dt))
                    activeDays.Add(dt.ToString("yyyy-MM-dd"));

                if (sampleCommits.Count < 15 && !string.IsNullOrWhiteSpace(msg))
                    sampleCommits.Add($"[{(dateStr.Length >= 10 ? dateStr[..10] : "?")}] {msg}");

                bool isTrivial = msg.Length < 8 || TrivialCommitMessages.Contains(msg);
                if (!isTrivial) res.MeaningfulCommits++;
                else if (badSamples.Count < 3) badSamples.Add(msg);

                if (ConventionalCommitRegex.IsMatch(msg)) res.ConventionalCommits++;
            }
            res.ActiveDaysCount = activeDays.Count;

            double meaningfulRatio = res.CommitCount > 0 ? (double)res.MeaningfulCommits / res.CommitCount : 0;
            double convRatio = res.CommitCount > 0 ? (double)res.ConventionalCommits / res.CommitCount : 0;

            int sub1Msg = Math.Clamp((int)Math.Round(meaningfulRatio * 6.0 + Math.Min(1.0, convRatio * 1.4) * 4.0), 0, 10);
            int sub1Cadence = res.ActiveDaysCount >= 8 ? 8 : (res.ActiveDaysCount >= 4 ? 6 : (res.ActiveDaysCount >= 2 ? 4 : (res.CommitCount > 0 ? 2 : 0)));

            var branchNames = branches.OfType<JObject>().Select(b => b["name"]?.ToString() ?? string.Empty).Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            res.BranchCount = branchNames.Count;
            res.BranchNames = branchNames.Take(8).ToList();
            res.PrCount = pulls.Count;

            bool hasFeatureBranch = branchNames.Any(b =>
                b.StartsWith("feat", StringComparison.OrdinalIgnoreCase)
                || b.StartsWith("fix", StringComparison.OrdinalIgnoreCase)
                || b.StartsWith("dev", StringComparison.OrdinalIgnoreCase)
                || b.Contains('-') || b.Contains('/'));

            int sub1Branch = 1;
            if (res.BranchCount >= 3) sub1Branch += 3;
            else if (res.BranchCount == 2) sub1Branch += 2;
            if (hasFeatureBranch) sub1Branch += 1;
            if (res.PrCount >= 2) sub1Branch += 2;
            else if (res.PrCount == 1) sub1Branch += 1;
            sub1Branch = Math.Clamp(sub1Branch, 0, 7);

            int pillar1Score = Math.Clamp(sub1Msg + sub1Cadence + sub1Branch, 0, 25);

            if (convRatio >= 0.4) res.Highlights.Add($"Tuân thủ Conventional Commits tốt ({res.ConventionalCommits}/{res.CommitCount} commit).");
            else if (res.CommitCount > 0 && res.ConventionalCommits == 0) res.Warnings.Add("Chưa áp dụng tiền tố chuẩn Conventional Commits (feat:, fix:, docs:, refactor:...).");
            if (res.CommitCount > 0 && meaningfulRatio < 0.6) res.Warnings.Add($"Nhiều commit đặt tên sơ sài ({string.Join(", ", badSamples.Select(s => $"\"{s}\""))}).");
            if (res.BranchCount <= 1) res.Warnings.Add($"Chỉ có duy nhất 1 nhánh ({defaultBranch}), có dấu hiệu push trực tiếp lên nhánh chính.");
            else res.Highlights.Add($"Phân nhánh tốt ({res.BranchCount} nhánh, {res.PrCount} Pull Request).");
            if (res.ActiveDaysCount <= 1 && res.CommitCount >= 3) res.Warnings.Add("Toàn bộ commit dồn trong 1 ngày, khó thấy tiến trình phát triển đều đặn.");

            var pillar1 = new GitPillarRubric
            {
                Key = "process",
                Title = "1. Tiến trình & Kỷ luật Git",
                WeightPercent = 25,
                Score = pillar1Score,
                MaxScore = 25,
                Note = $"{res.CommitCount} commit gần nhất trải trên {res.ActiveDaysCount} ngày, {res.BranchCount} nhánh và {res.PrCount} PR.",
                SubCriteria = new List<GitSubCriterionScore>
                {
                    new() { Key = "commit_msg", Label = "Chất lượng thông điệp commit", Score = sub1Msg, MaxScore = 10, Evidence = $"{res.MeaningfulCommits}/{res.CommitCount} commit rõ nghĩa · {res.ConventionalCommits} chuẩn Conventional" },
                    new() { Key = "cadence", Label = "Nhịp độ phát triển", Score = sub1Cadence, MaxScore = 8, Evidence = $"Hoạt động trải đều trên {res.ActiveDaysCount} ngày khác nhau" },
                    new() { Key = "branch_pr", Label = "Chiến lược nhánh & Pull Request", Score = sub1Branch, MaxScore = 7, Evidence = $"{res.BranchCount} nhánh · {res.PrCount} Pull Request" }
                }
            };

            // --- TRỤ CỘT 2: PHÂN CÔNG & ĐÓNG GÓP THỰC TẾ (25% = 10 + 8 + 7) ---
            var contribList = contributors.OfType<JObject>()
                .Select(c => (Login: c["login"]?.ToString() ?? string.Empty, Commits: (int?)c["contributions"] ?? 0))
                .Where(x => !string.IsNullOrWhiteSpace(x.Login) && !x.Login.EndsWith("[bot]", StringComparison.OrdinalIgnoreCase))
                .ToList();

            res.ContributorCount = Math.Max(1, contribList.Count);
            int totalContribs = contribList.Sum(x => x.Commits);
            int ownerContribs = contribList.FirstOrDefault(x => x.Login.Equals(owner, StringComparison.OrdinalIgnoreCase)).Commits;
            res.OwnerCommitSharePct = totalContribs > 0
                ? (int)Math.Round(ownerContribs * 100.0 / totalContribs)
                : (res.CommitCount > 0 ? 100 : 0);

            int sub2OwnerShare = res.OwnerCommitSharePct >= 35 ? 10
                : (res.OwnerCommitSharePct >= 20 ? 8 : (res.OwnerCommitSharePct >= 10 ? 5 : 2));

            int sub2Balance;
            string balanceEvidence;
            if (res.ContributorCount == 1)
            {
                sub2Balance = 6;
                balanceEvidence = "Dự án cá nhân (1 thành viên tự đảm nhận toàn bộ)";
            }
            else
            {
                int topContrib = contribList.Max(x => x.Commits);
                double topRatio = totalContribs > 0 ? (double)topContrib / totalContribs : 1.0;
                sub2Balance = topRatio <= 0.65 ? 8 : (topRatio <= 0.80 ? 6 : 4);
                balanceEvidence = $"Dự án nhóm {res.ContributorCount} thành viên · Người đóng góp cao nhất chiếm {(int)Math.Round(topRatio * 100)}%";
                if (res.OwnerCommitSharePct < 15)
                    res.Warnings.Add($"Chủ hồ sơ '{owner}' chỉ đóng góp {res.OwnerCommitSharePct}% tổng commit trong dự án nhóm — cần hỏi kỹ vai trò thực tế.");
                else
                    res.Highlights.Add($"Tham gia đóng góp thực chất trong nhóm ({res.OwnerCommitSharePct}% commit trên {res.ContributorCount} thành viên).");
            }

            int sub2Consistency = res.CommitCount >= 10 ? 7 : (res.CommitCount >= 4 ? 5 : 3);
            int pillar2Score = Math.Clamp(sub2OwnerShare + sub2Balance + sub2Consistency, 0, 25);

            var pillar2 = new GitPillarRubric
            {
                Key = "collaboration",
                Title = "2. Phân công & Đóng góp thực tế",
                WeightPercent = 25,
                Score = pillar2Score,
                MaxScore = 25,
                Note = $"{res.ContributorCount} thành viên · Chủ hồ sơ đóng góp {res.OwnerCommitSharePct}% commit.",
                SubCriteria = new List<GitSubCriterionScore>
                {
                    new() { Key = "owner_share", Label = "Tỷ lệ đóng góp của ứng viên", Score = sub2OwnerShare, MaxScore = 10, Evidence = $"Chủ hồ sơ '{owner}' đóng góp {res.OwnerCommitSharePct}% tổng commit" },
                    new() { Key = "team_balance", Label = "Độ cân bằng đội nhóm", Score = sub2Balance, MaxScore = 8, Evidence = balanceEvidence },
                    new() { Key = "consistency", Label = "Độ sâu & tính nhất quán dự án", Score = sub2Consistency, MaxScore = 7, Evidence = $"Repo chính chủ có {Math.Max(res.CommitCount, totalContribs)} lượt commit ghi nhận" }
                }
            };

            // --- TRỤ CỘT 3: KIẾN TRÚC, TỰ ĐỘNG HÓA & AN TOÀN (30% = 10 + 10 + 10) ---
            var rootNames = rootItems.OfType<JObject>()
                .Select(i => i["name"]?.ToString() ?? string.Empty)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var treePaths = (treeObj?["tree"] as JArray ?? new JArray())
                .OfType<JObject>()
                .Select(t => t["path"]?.ToString() ?? string.Empty)
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Take(200)
                .ToList();

            res.HasGitignore = rootNames.Contains(".gitignore");
            res.HasDocker = rootNames.Any(n => n.Contains("dockerfile", StringComparison.OrdinalIgnoreCase) || n.StartsWith("docker-compose", StringComparison.OrdinalIgnoreCase))
                || treePaths.Any(p => p.EndsWith("Dockerfile", StringComparison.OrdinalIgnoreCase) || p.Contains("docker-compose", StringComparison.OrdinalIgnoreCase));
            res.HasCi = rootNames.Contains(".github") || rootNames.Contains(".gitlab-ci.yml")
                || treePaths.Any(p => p.StartsWith(".github/workflows/", StringComparison.OrdinalIgnoreCase));
            res.HasTests = treePaths.Any(p =>
                p.Contains("test", StringComparison.OrdinalIgnoreCase)
                || p.Contains("__tests__", StringComparison.OrdinalIgnoreCase)
                || p.Contains(".spec.", StringComparison.OrdinalIgnoreCase));
            res.HasEnvExample = rootNames.Any(n => n.Contains(".env.example", StringComparison.OrdinalIgnoreCase) || n.Contains(".env.sample", StringComparison.OrdinalIgnoreCase));

            bool hasLayeredDirs = treePaths.Any(p =>
                Regex.IsMatch(p, @"(^|/)(src|app|controllers|services|models|components|modules|views|routes|api)/", RegexOptions.IgnoreCase));
            bool hasPkgManifest = rootNames.Any(n =>
                n.Equals("package.json", StringComparison.OrdinalIgnoreCase)
                || n.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                || n.Equals("requirements.txt", StringComparison.OrdinalIgnoreCase)
                || n.Equals("pyproject.toml", StringComparison.OrdinalIgnoreCase)
                || n.Equals("pom.xml", StringComparison.OrdinalIgnoreCase)
                || n.Equals("composer.json", StringComparison.OrdinalIgnoreCase)
                || n.Equals("go.mod", StringComparison.OrdinalIgnoreCase));

            res.JunkFound = new[] { "node_modules", "bin", "obj", "vendor", ".env", "__pycache__", ".idea", ".vs" }
                .Where(j => rootNames.Contains(j))
                .ToList();

            int sub3Structure = 3 + (hasLayeredDirs ? 4 : 0) + (hasPkgManifest ? 3 : 0);
            int sub3Automation = (res.HasDocker ? 4 : 0) + (res.HasCi ? 3 : 0) + (res.HasTests ? 3 : 0);
            int sub3Hygiene = (res.HasGitignore ? 4 : 0) + (res.JunkFound.Count == 0 ? 5 : Math.Max(0, 4 - res.JunkFound.Count * 2)) + (hasLicense ? 1 : 0);
            int pillar3Score = Math.Clamp(sub3Structure + sub3Automation + sub3Hygiene, 0, 30);

            if (res.HasGitignore) res.Highlights.Add("Có tệp .gitignore kiểm soát file rác.");
            else res.Warnings.Add("Thiếu tệp .gitignore ở thư mục gốc.");
            if (res.JunkFound.Count > 0) res.Warnings.Add($"Phát hiện thư mục/file nhạy cảm bị đẩy lên repo: {string.Join(", ", res.JunkFound)}.");
            if (res.HasDocker || res.HasCi) res.Highlights.Add($"Có áp dụng tự động hóa ({(res.HasDocker ? "Docker" : "")}{(res.HasDocker && res.HasCi ? " + " : "")}{(res.HasCi ? "CI/CD" : "")}).");
            if (!res.HasTests) res.Warnings.Add("Chưa phát hiện thư mục hoặc tệp kiểm thử tự động (unit/integration test).");

            var pillar3 = new GitPillarRubric
            {
                Key = "architecture",
                Title = "3. Kiến trúc, Tự động hóa & An toàn",
                WeightPercent = 30,
                Score = pillar3Score,
                MaxScore = 30,
                Note = $"{(hasLayeredDirs ? "Có phân tầng thư mục" : "Cấu trúc phẳng")} · {(res.HasDocker ? "Docker" : "Chưa Docker")} · {(res.HasTests ? "Có Test" : "Chưa có Test")}.",
                SubCriteria = new List<GitSubCriterionScore>
                {
                    new() { Key = "structure", Label = "Tổ chức & phân tầng mã nguồn", Score = sub3Structure, MaxScore = 10, Evidence = $"{(hasLayeredDirs ? "Phân tách thư mục rõ" : "Cấu trúc đơn giản")} · {(hasPkgManifest ? "Có file quản lý phụ thuộc" : "Thiếu manifest")}" },
                    new() { Key = "automation", Label = "Tự động hóa (Docker / CI / Test)", Score = sub3Automation, MaxScore = 10, Evidence = $"Docker: {(res.HasDocker ? "Có" : "Không")} · CI: {(res.HasCi ? "Có" : "Không")} · Test: {(res.HasTests ? "Có" : "Không")}" },
                    new() { Key = "hygiene", Label = "Vệ sinh & An toàn mã nguồn", Score = sub3Hygiene, MaxScore = 10, Evidence = res.JunkFound.Count == 0 ? (res.HasGitignore ? "Sạch rác, có .gitignore" : "Chưa có .gitignore") : $"Lộ file/rác: {string.Join(", ", res.JunkFound)}" }
                }
            };

            // --- TRỤ CỘT 4: TÀI LIỆU & KHẢ NĂNG TRÌNH BÀY (20% = 8 + 7 + 5) ---
            string readmeText = string.Empty;
            res.HasReadme = readmeObj != null;
            if (res.HasReadme)
            {
                readmeText = DecodeBase64Safe(readmeObj!["content"]?.ToString() ?? string.Empty);
                res.ReadmeLength = readmeText.Length;
            }

            bool hasHeadings = Regex.IsMatch(readmeText, @"^#{1,3}\s+", RegexOptions.Multiline);
            bool hasSetup = Regex.IsMatch(readmeText, @"(install|setup|getting started|usage|run|docker|npm |dotnet |pip |cài đặt|hướng dẫn|chạy dự án)", RegexOptions.IgnoreCase);
            bool hasVisual = readmeText.Contains("```") || readmeText.Contains("![") || readmeText.Contains("<img") || !string.IsNullOrWhiteSpace(homepageUrl);

            int sub4Readme = !res.HasReadme ? 0 : (res.ReadmeLength >= 800 ? 6 : (res.ReadmeLength >= 300 ? 4 : 2)) + (hasHeadings ? 2 : 0);
            int sub4Run = (hasSetup ? 5 : 0) + (res.HasEnvExample ? 2 : 0);
            int sub4Visual = (hasVisual ? 3 : 0) + (!string.IsNullOrWhiteSpace(repoDescription) ? 2 : 0);
            int pillar4Score = Math.Clamp(sub4Readme + sub4Run + sub4Visual, 0, 20);

            if (!res.HasReadme) res.Warnings.Add("Không có tệp README.md ở thư mục gốc.");
            else if (pillar4Score >= 15) res.Highlights.Add($"README trình bày đầy đủ ({res.ReadmeLength} ký tự, có hướng dẫn cài đặt).");
            else if (!hasSetup) res.Warnings.Add("README thiếu hướng dẫn cài đặt / lệnh chạy thử dự án.");

            var pillar4 = new GitPillarRubric
            {
                Key = "documentation",
                Title = "4. Tài liệu & Khả năng trình bày",
                WeightPercent = 20,
                Score = pillar4Score,
                MaxScore = 20,
                Note = res.HasReadme ? $"README {res.ReadmeLength} ký tự · {(hasSetup ? "Có hướng dẫn chạy" : "Thiếu hướng dẫn chạy")}." : "Thiếu README.md.",
                SubCriteria = new List<GitSubCriterionScore>
                {
                    new() { Key = "readme_depth", Label = "Độ đầy đủ của README", Score = sub4Readme, MaxScore = 8, Evidence = res.HasReadme ? $"{res.ReadmeLength} ký tự · {(hasHeadings ? "Có phân mục rõ" : "Ít cấu trúc")}" : "Không có README" },
                    new() { Key = "reproducible", Label = "Khả năng cài đặt & chạy lại", Score = sub4Run, MaxScore = 7, Evidence = $"{(hasSetup ? "Có hướng dẫn cài/chạy" : "Thiếu hướng dẫn")} · {(res.HasEnvExample ? "Có .env.example" : "Chưa có .env.example")}" },
                    new() { Key = "visual_demo", Label = "Minh họa & Demo trực quan", Score = sub4Visual, MaxScore = 5, Evidence = $"{(hasVisual ? "Có code block/ảnh/demo" : "Ít minh họa")} · {(!string.IsNullOrWhiteSpace(repoDescription) ? "Có mô tả repo" : "Thiếu mô tả")}" }
                }
            };

            res.Pillars = new List<GitPillarRubric> { pillar1, pillar2, pillar3, pillar4 };
            res.OverallScore = Math.Clamp(pillar1Score + pillar2Score + pillar3Score + pillar4Score, 0, 100);

            var evSb = new StringBuilder();
            evSb.AppendLine($"Repo: {owner}/{repo} | Nhánh chính: {defaultBranch} | Mô tả: {repoDescription}");
            evSb.AppendLine($"Tổng điểm định lượng: {res.OverallScore}/100 (Tiến trình: {pillar1Score}/25, Phân công: {pillar2Score}/25, Kiến trúc: {pillar3Score}/30, Tài liệu: {pillar4Score}/20)");
            evSb.AppendLine($"Thành viên ({res.ContributorCount}): chủ repo '{owner}' đóng góp {res.OwnerCommitSharePct}% commit.");
            evSb.AppendLine($"Nhánh ({res.BranchCount}): {string.Join(", ", res.BranchNames)} | Pull Requests: {res.PrCount}");
            evSb.AppendLine($"Tự động hóa: Docker={res.HasDocker}, CI={res.HasCi}, Tests={res.HasTests}, .gitignore={res.HasGitignore}, .env.example={res.HasEnvExample}, Rác/lộ={string.Join(",", res.JunkFound)}");
            evSb.AppendLine("Cấu trúc thư mục/file mẫu (tối đa 45 đường dẫn):");
            evSb.AppendLine(string.Join(", ", treePaths.Take(45)));
            evSb.AppendLine("15 commit gần nhất:");
            foreach (var c in sampleCommits) evSb.AppendLine("- " + c);
            if (!string.IsNullOrWhiteSpace(readmeText))
            {
                evSb.AppendLine("Trích đoạn đầu README:");
                evSb.AppendLine(readmeText.Length > 1000 ? readmeText[..1000] : readmeText);
            }
            res.EvidenceTextForAi = evSb.ToString();

            return res;
        }

        // ========================================================
        // HELPER AI DEEP REVIEW, QUOTA, PAT, PDF & RESPONSE
        // ========================================================
        private async Task<AiQuotaCheckResult> CheckDeepReviewQuotaAsync(int userId, ClaimsPrincipal? userPrincipal)
        {
            if (userId <= 0)
            {
                return new AiQuotaCheckResult { Allowed = true, IsPro = false, DailyLimit = 50, UsedToday = 0 };
            }
            return await _aiQuotaService.CheckQuotaAsync(userId, userPrincipal);
        }

        private async Task<(bool Success, JObject? Review, string Provider)> CallLlmForGitDeepReviewAsync(
            string repoFullName,
            string targetRoleOrCvHint,
            string evidenceSummary,
            bool isPro,
            int logUserId)
        {
            string safeEvidence = evidenceSummary.Length > 1650 ? evidenceSummary[..1650] : evidenceSummary;
            string safeRole = targetRoleOrCvHint.Length > 220 ? targetRoleOrCvHint[..220] : targetRoleOrCvHint;

            string userPrompt = $"Đối tượng: {repoFullName}\nVai trò/CV: {(string.IsNullOrWhiteSpace(safeRole) ? "Ứng viên CNTT" : safeRole)}\nBằng chứng thật từ Git API:\n{safeEvidence}";

            var sw = Stopwatch.StartNew();
            try
            {
                var aiRes = await _aiService.GenerateContentWithMetadataAsync(
                    prompt: userPrompt,
                    isPro: isPro,
                    systemInstruction: GitDeepReviewSystemPrompt,
                    temperature: 0.25,
                    responseJson: true);
                sw.Stop();

                string provider = string.IsNullOrWhiteSpace(aiRes.ProviderLabel) ? "AI Gateway" : aiRes.ProviderLabel;

                if (logUserId > 0)
                {
                    await _aiQuotaService.RecordUsageAsync(
                        logUserId,
                        "git_deep_review",
                        $"Git Deep Review: {repoFullName}",
                        aiRes.IsError ? "Error" : $"Success ({sw.ElapsedMilliseconds}ms)",
                        (userPrompt.Length + (aiRes.Content?.Length ?? 0)) / 4,
                        provider);
                }

                if (aiRes.IsError || string.IsNullOrWhiteSpace(aiRes.Content))
                    return (false, null, provider);

                string cleaned = StripJsonFence(aiRes.Content);
                var parsed = JObject.Parse(cleaned);
                return (true, parsed, provider);
            }
            catch (Exception ex)
            {
                sw.Stop();
                _logger.LogWarning(ex, "[GitEvaluation] Lỗi AI Deep Review cho {Repo}", repoFullName);
                return (false, null, "AI Gateway");
            }
        }

        private async Task<string> ResolveGitHubPatAsync(CancellationToken ct)
        {
            try
            {
                var encrypted = await _db.GeminiConfigs
                    .AsNoTracking()
                    .Where(c => c.Id == 1)
                    .Select(c => c.GitHubApiKey)
                    .FirstOrDefaultAsync(ct);

                if (!string.IsNullOrWhiteSpace(encrypted))
                {
                    string decrypted = _encryption.Decrypt(encrypted).Trim();
                    if (!string.IsNullOrWhiteSpace(decrypted))
                        return decrypted;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[GitEvaluation] Không thể đọc GitHubApiKey từ GeminiConfigs");
            }

            return (_config["GitHub:PersonalAccessToken"] ?? string.Empty).Trim();
        }

        private async Task<(List<string> Urls, string Text)> ExtractGitUrlsAndTextFromResumeAsync(
            Resume? resume,
            string? liveCvText,
            CancellationToken ct)
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(liveCvText))
                sb.AppendLine(liveCvText.Trim());

            if (resume != null)
            {
                if (!string.IsNullOrWhiteSpace(resume.Title)) sb.AppendLine(resume.Title);
                if (!string.IsNullOrWhiteSpace(resume.JobTitle)) sb.AppendLine(resume.JobTitle);
                if (!string.IsNullOrWhiteSpace(resume.Summary)) sb.AppendLine(resume.Summary);
                if (!string.IsNullOrWhiteSpace(resume.JsonContent)) sb.AppendLine(resume.JsonContent);
                if (resume.CanvasDocument != null && !string.IsNullOrWhiteSpace(resume.CanvasDocument.PagesJson))
                    sb.AppendLine(resume.CanvasDocument.PagesJson);

                if (resume.ResumeSections != null)
                {
                    foreach (var sec in resume.ResumeSections)
                    {
                        if (!string.IsNullOrWhiteSpace(sec.ContentJSON))
                            sb.AppendLine(sec.ContentJSON);
                    }
                }

                // Nếu chưa thấy link Git trong text/JSON và là CV PDF tải lên -> ưu tiên gọi Python AiMatchService (PyMuPDF Unicode + page.get_links), fallback C# FlateDecode
                if (!GitUrlRegex.IsMatch(sb.ToString()) && !string.IsNullOrWhiteSpace(resume.FileUploadUrl))
                {
                    string? pdfPath = ResolveUploadedPdfSafePath(resume.FileUploadUrl);
                    if (!string.IsNullOrWhiteSpace(pdfPath) && File.Exists(pdfPath))
                    {
                        try
                        {
                            byte[] bytes = await File.ReadAllBytesAsync(pdfPath, ct);
                            if (bytes.Length > 0 && bytes.Length <= 7 * 1024 * 1024)
                            {
                                var pyUrls = await ExtractGitUrlsViaPythonPdfAsync(bytes, Path.GetFileName(pdfPath), ct);
                                foreach (var u in pyUrls) sb.AppendLine(u);

                                if (!GitUrlRegex.IsMatch(sb.ToString()))
                                {
                                    string rawPdfText = ExtractRawTextAndLinksFromPdfBytes(bytes);
                                    if (!string.IsNullOrWhiteSpace(rawPdfText))
                                        sb.AppendLine(rawPdfText);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "[GitEvaluation] Không thể đọc file PDF CV #{ResumeId}", resume.ResumeID);
                        }
                    }
                }

                // Fallback sang trường PortfolioLinks trong hồ sơ tài khoản User và Kho cá nhân (Profile Vault) nếu CV không đính kèm link
                if (!GitUrlRegex.IsMatch(sb.ToString()) && !string.IsNullOrWhiteSpace(resume.User?.PortfolioLinks))
                {
                    sb.AppendLine(resume.User.PortfolioLinks);
                }

                if (!GitUrlRegex.IsMatch(sb.ToString()) && resume.UserID > 0)
                {
                    string vaultGithub = await GetSavedGithubLinkFromProfileAsync(resume.UserID, ct);
                    if (!string.IsNullOrWhiteSpace(vaultGithub))
                    {
                        sb.AppendLine(vaultGithub);
                    }
                }
            }

            string fullText = sb.ToString();
            return (ExtractGitUrlsFromText(fullText), fullText);
        }

        private async Task<string> GetSavedGithubLinkFromProfileAsync(int userId, CancellationToken ct)
        {
            return await ProfileContactLinksHelper.GetSavedGithubLinkFromVaultAsync(_db, userId, ct);
        }

        private string? ResolveUploadedPdfSafePath(string? dbFilePath)
        {
            if (string.IsNullOrWhiteSpace(dbFilePath)) return null;
            string rel = dbFilePath.Trim().Replace('\\', '/').TrimStart('/');
            if (rel.Contains("..", StringComparison.Ordinal)) return null;

            string[] roots = { _env.WebRootPath ?? string.Empty, _env.ContentRootPath ?? string.Empty };
            foreach (var root in roots)
            {
                if (string.IsNullOrWhiteSpace(root)) continue;
                try
                {
                    string rootFull = Path.GetFullPath(root);
                    string candidate = Path.GetFullPath(Path.Combine(rootFull, rel));
                    if (candidate.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) && File.Exists(candidate))
                        return candidate;
                }
                catch { }
            }
            return null;
        }

        private async Task SaveOrUpdateLinkForApplicationAsync(GitEvaluation source, Application app, int companyId, CancellationToken ct)
        {
            try
            {
                var latestForApp = await _db.GitEvaluations
                    .AsNoTracking()
                    .Where(g => g.ApplicationId == app.ApplicationID)
                    .OrderByDescending(g => g.EvaluatedAt)
                    .ThenByDescending(g => g.Id)
                    .FirstOrDefaultAsync(ct);

                if (latestForApp != null
                    && string.Equals(latestForApp.NormalizedTarget, source.NormalizedTarget, StringComparison.OrdinalIgnoreCase)
                    && latestForApp.OverallScore == source.OverallScore
                    && string.Equals(latestForApp.EvalMode, source.EvalMode, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                var existing = await _db.GitEvaluations.FirstOrDefaultAsync(
                    g => g.ApplicationId == app.ApplicationID && g.NormalizedTarget == source.NormalizedTarget && g.EvalMode == source.EvalMode, ct);

                if (existing != null)
                {
                    existing.GithubUrl = source.GithubUrl;
                    existing.OverallScore = source.OverallScore;
                    existing.CommitScore = source.CommitScore;
                    existing.BranchScore = source.BranchScore;
                    existing.ReadmeScore = source.ReadmeScore;
                    existing.HygieneScore = source.HygieneScore;
                    existing.MetricsJson = source.MetricsJson;
                    existing.AiReviewJson = source.AiReviewJson;
                    existing.EvaluatedAt = DateTime.UtcNow;
                }
                else
                {
                    _db.GitEvaluations.Add(new GitEvaluation
                    {
                        ApplicationId = app.ApplicationID,
                        ResumeId = app.ResumeID,
                        UserId = app.Resume?.UserID,
                        CompanyId = companyId > 0 ? companyId : app.Job?.CompanyID,
                        GithubUrl = source.GithubUrl,
                        NormalizedTarget = source.NormalizedTarget,
                        EvalMode = source.EvalMode,
                        OverallScore = source.OverallScore,
                        CommitScore = source.CommitScore,
                        BranchScore = source.BranchScore,
                        ReadmeScore = source.ReadmeScore,
                        HygieneScore = source.HygieneScore,
                        MetricsJson = source.MetricsJson,
                        AiReviewJson = source.AiReviewJson,
                        EvaluatedAt = DateTime.UtcNow
                    });
                }

                await _db.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[GitEvaluation] Không thể gắn cache cho Application #{Id}", app.ApplicationID);
            }
        }

        private static string GradeOf(int score) => score >= 80
            ? "Chuyên nghiệp"
            : (score >= 60 ? "Khá tốt" : (score >= 40 ? "Trung bình" : "Cần cải thiện"));

        private static object? BuildAiReviewPayload(JObject? aiReviewObj, string? provider, List<string> fallbackStrengths, List<string> fallbackRisks)
        {
            if (aiReviewObj == null) return null;
            return new
            {
                provider = string.IsNullOrWhiteSpace(provider) ? "AI" : provider,
                executiveSummary = aiReviewObj["executiveSummary"]?.ToString() ?? string.Empty,
                cvConsistencyVerdict = aiReviewObj["cvConsistencyVerdict"]?.ToString() ?? string.Empty,
                strengths = (aiReviewObj["strengths"] as JArray)?.Select(x => x.ToString()).Where(s => !string.IsNullOrWhiteSpace(s)).ToList() ?? fallbackStrengths,
                risks = (aiReviewObj["risks"] as JArray)?.Select(x => x.ToString()).Where(s => !string.IsNullOrWhiteSpace(s)).ToList() ?? fallbackRisks,
                interviewQuestions = (aiReviewObj["interviewQuestions"] as JArray)?.OfType<JObject>().Select(q => new
                {
                    question = q["question"]?.ToString() ?? string.Empty,
                    reason = q["reason"]?.ToString() ?? string.Empty
                }).Where(q => !string.IsNullOrWhiteSpace(q.question)).ToList()
            };
        }

        private static object BuildResponseObject(GitEvaluation entity, bool fromCache, List<string> detectedUrls)
        {
            object? metricsObj = null;
            if (!string.IsNullOrWhiteSpace(entity.MetricsJson))
            {
                try { metricsObj = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(entity.MetricsJson); } catch { }
            }
            object? aiReviewObj = null;
            if (!string.IsNullOrWhiteSpace(entity.AiReviewJson))
            {
                try { aiReviewObj = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(entity.AiReviewJson); } catch { }
            }

            return new
            {
                success = true,
                fromCache,
                evaluation = new
                {
                    id = entity.Id,
                    applicationId = entity.ApplicationId,
                    resumeId = entity.ResumeId,
                    githubUrl = entity.GithubUrl,
                    normalizedTarget = entity.NormalizedTarget,
                    evalMode = entity.EvalMode,
                    overallScore = (int)entity.OverallScore,
                    grade = GradeOf(entity.OverallScore),
                    commitScore = (int)(entity.CommitScore ?? 0),
                    branchScore = (int)(entity.BranchScore ?? 0),
                    readmeScore = (int)(entity.ReadmeScore ?? 0),
                    hygieneScore = (int)(entity.HygieneScore ?? 0),
                    evaluatedAt = entity.EvaluatedAt.AddHours(7).ToString("dd/MM/yyyy HH:mm"),
                    metrics = metricsObj,
                    aiReview = aiReviewObj,
                    detectedUrls,
                    cvHasGitLink = detectedUrls != null && detectedUrls.Count > 0
                }
            };
        }

        private static string BuildCompactMultiRepoEvidence(string owner, List<EvaluatedRepoBundle> bundles, int profileWeightedScore)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Hồ sơ GitHub: {owner} | Điểm tổng thể có trọng số Top {bundles.Count}: {profileWeightedScore}/100");
            sb.AppendLine("Danh sách dự án tiêu biểu đã chấm thật:");
            foreach (var b in bundles)
            {
                var r = b.Rubric!;
                sb.AppendLine($"- {b.Name} ({b.Language}{(b.InCv ? ", ghi trong CV" : "")}): {r.OverallScore}/100 " +
                              $"[Tiến trình {r.Pillars[0].Score}/25, Đóng góp {r.Pillars[1].Score}/25 ({r.OwnerCommitSharePct}%, {r.ContributorCount} TV), " +
                              $"Kiến trúc {r.Pillars[2].Score}/30 (Docker:{(r.HasDocker ? "Y" : "N")}, CI:{(r.HasCi ? "Y" : "N")}, Test:{(r.HasTests ? "Y" : "N")}), " +
                              $"Tài liệu {r.Pillars[3].Score}/20 (README:{(r.HasReadme ? r.ReadmeLength + "ch" : "N")})]");
            }
            var top = bundles[0].Rubric!;
            if (top.Highlights.Count > 0) sb.AppendLine("Điểm cộng nổi bật: " + string.Join("; ", top.Highlights.Take(3)));
            if (top.Warnings.Count > 0) sb.AppendLine("Điểm cần lưu ý: " + string.Join("; ", top.Warnings.Take(3)));
            return sb.ToString();
        }

        private static JObject BuildFallbackAiReview(string owner, string repo, RubricComputationResult r)
        {
            return new JObject
            {
                ["executiveSummary"] = $"Kho mã nguồn {owner}/{repo} đạt {r.OverallScore}/100 theo bộ tiêu chí 4 trụ cột ({r.CommitCount} commit trên {r.ActiveDaysCount} ngày, {r.BranchCount} nhánh, chủ hồ sơ đóng góp {r.OwnerCommitSharePct}%).",
                ["cvConsistencyVerdict"] = r.OwnerCommitSharePct >= 30
                    ? "Có bằng chứng đóng góp mã nguồn thực chất từ tài khoản ứng viên."
                    : "Tỷ lệ đóng góp commit của chủ hồ sơ còn thấp, cần hỏi trực tiếp để xác minh phạm vi code tự viết.",
                ["strengths"] = new JArray(r.Highlights.Take(4)),
                ["risks"] = new JArray(r.Warnings.Take(4)),
                ["interviewQuestions"] = new JArray(
                    new JObject
                    {
                        ["question"] = $"Trong dự án {repo}, bạn hãy giải thích kiến trúc thư mục và luồng dữ liệu chính của tính năng khó nhất mà bạn trực tiếp code?",
                        ["reason"] = "Kiểm chứng mức độ hiểu sâu kiến trúc thay vì chỉ ghép mã nguồn mẫu."
                    },
                    new JObject
                    {
                        ["question"] = r.BranchCount <= 1
                            ? $"Repo {repo} hiện chỉ dùng 1 nhánh {r.BranchNames.FirstOrDefault() ?? "main"}. Khi làm việc nhóm trên dự án thực tế bạn sẽ tổ chức nhánh và xử lý xung đột thế nào?"
                            : $"Trong {r.BranchCount} nhánh và {r.PrCount} PR của dự án {repo}, hãy kể lại 1 lần bạn review code hoặc xử lý conflict phức tạp nhất?",
                        ["reason"] = "Đánh giá kỹ năng quy trình Git thực tế trong môi trường doanh nghiệp."
                    },
                    new JObject
                    {
                        ["question"] = r.HasTests
                            ? $"Bạn đã viết kiểm thử cho những luồng quan trọng nào trong {repo}, và làm sao đảm bảo code mới không làm hỏng tính năng cũ?"
                            : $"Repo {repo} hiện chưa có bộ kiểm thử tự động — nếu đưa hệ thống này vào vận hành thật, bạn sẽ ưu tiên viết test cho phần nào trước?",
                        ["reason"] = "Đánh giá tư duy đảm bảo chất lượng phần mềm."
                    })
            };
        }

        private static async Task<HashSet<string>> FetchPinnedRepoNamesAsync(
            HttpClient client,
            string owner,
            string? bearerToken,
            CancellationToken ct)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(bearerToken) || string.IsNullOrWhiteSpace(owner))
                return result;

            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(4));

                var gqlBody = new
                {
                    query = "query($login:String!){ user(login:$login){ pinnedItems(first:6, types:REPOSITORY){ nodes{ ... on Repository { name } } } } }",
                    variables = new { login = owner }
                };
                using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.github.com/graphql");
                req.Headers.UserAgent.Add(new ProductInfoHeaderValue("SmartCV-GitEvaluator", "2.0"));
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken.Trim());
                req.Content = new StringContent(JsonConvert.SerializeObject(gqlBody), Encoding.UTF8, "application/json");

                using var resp = await client.SendAsync(req, cts.Token);
                if (!resp.IsSuccessStatusCode) return result;
                string body = await resp.Content.ReadAsStringAsync(cts.Token);
                var nodes = JObject.Parse(body)["data"]?["user"]?["pinnedItems"]?["nodes"] as JArray;
                if (nodes != null)
                {
                    foreach (var n in nodes.OfType<JObject>())
                    {
                        string? rName = n["name"]?.ToString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(rName)) result.Add(rName);
                    }
                }
            }
            catch { }
            return result;
        }

        private static async Task<(bool Success, bool RateLimited, JToken? Json, string? ErrorMessage)> FetchGithubJsonAsync(
            HttpClient client,
            string url,
            string? bearerToken,
            CancellationToken ct)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.UserAgent.Clear();
                req.Headers.UserAgent.Add(new ProductInfoHeaderValue("SmartCV-GitEvaluator", "2.0"));
                req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
                if (!string.IsNullOrWhiteSpace(bearerToken) && url.Contains("api.github.com", StringComparison.OrdinalIgnoreCase))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken.Trim());
                }

                using var resp = await client.SendAsync(req, ct);
                if (resp.StatusCode == HttpStatusCode.Forbidden || resp.StatusCode == (HttpStatusCode)429)
                {
                    return (false, true, null, "GitHub API đang giới hạn số lượt gọi. Admin có thể cấu hình GitHub PAT tại /Admin/GeminiConfig để nâng lên 5.000 lượt/giờ.");
                }
                if (resp.StatusCode == HttpStatusCode.NotFound)
                {
                    return (false, false, null, "Không tìm thấy tài khoản hoặc repository (hoặc repo đang đặt ở chế độ Private).");
                }
                if (!resp.IsSuccessStatusCode)
                {
                    return (false, false, null, $"Git API trả về mã lỗi {(int)resp.StatusCode}.");
                }

                string body = await resp.Content.ReadAsStringAsync(ct);
                if (string.IsNullOrWhiteSpace(body)) return (true, false, null, null);
                return (true, false, JToken.Parse(body), null);
            }
            catch (TaskCanceledException)
            {
                return (false, false, null, "Kết nối Git API quá thời gian chờ. Vui lòng thử lại.");
            }
            catch (Exception ex)
            {
                return (false, false, null, $"Lỗi khi gọi Git API: {ex.Message}");
            }
        }

        private static string StripJsonFence(string raw)
        {
            string s = (raw ?? string.Empty).Trim();
            if (s.StartsWith("```json", StringComparison.OrdinalIgnoreCase)) s = s[7..];
            else if (s.StartsWith("```")) s = s[3..];
            if (s.EndsWith("```")) s = s[..^3];
            s = s.Trim();
            int first = s.IndexOf('{');
            int last = s.LastIndexOf('}');
            if (first >= 0 && last > first) return s[first..(last + 1)];
            return s;
        }

        private async Task<List<string>> ExtractGitUrlsViaPythonPdfAsync(byte[] pdfBytes, string fileName, CancellationToken ct)
        {
            var urls = new List<string>();
            try
            {
                string pyBase = AppRuntimeHelper.GetPythonAiBaseUrl(_config);
                if (string.IsNullOrWhiteSpace(pyBase)) return urls;

                using var client = _httpFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(4);
                PythonAiAuthHelper.ApplyInternalApiKey(client, _config);

                using var form = new MultipartFormDataContent();
                var fileContent = new ByteArrayContent(pdfBytes);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                form.Add(fileContent, "file", string.IsNullOrWhiteSpace(fileName) ? "cv.pdf" : fileName);

                using var resp = await client.PostAsync($"{pyBase.TrimEnd('/')}/api/pii/extract-and-anonymize-pdf?include_vector=false", form, ct);
                if (!resp.IsSuccessStatusCode) return urls;

                string body = await resp.Content.ReadAsStringAsync(ct);
                var arr = JObject.Parse(body)["github_urls"] as JArray;
                if (arr != null)
                {
                    foreach (var tok in arr)
                    {
                        string u = tok.ToString().Trim();
                        if (!string.IsNullOrWhiteSpace(u)) urls.Add(u);
                    }
                }
            }
            catch
            {
                // Fallback an toàn về bộ đọc FlateDecode thuần C# nếu AiMatchService chưa bật
            }
            return urls;
        }

        private static string DecodeBase64Safe(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            try
            {
                string cleaned = raw.Replace("\n", string.Empty).Replace("\r", string.Empty).Trim();
                return Encoding.UTF8.GetString(Convert.FromBase64String(cleaned));
            }
            catch { return string.Empty; }
        }

        private static string ExtractRawTextAndLinksFromPdfBytes(byte[] pdfBytes)
        {
            var sb = new StringBuilder();
            string rawLatin1 = Encoding.Latin1.GetString(pdfBytes);
            foreach (Match m in Regex.Matches(rawLatin1, @"/URI\s*\(([^)]{4,400})\)", RegexOptions.IgnoreCase))
                sb.AppendLine(m.Groups[1].Value.Replace("\\(", "(").Replace("\\)", ")"));
            foreach (Match m in GitUrlRegex.Matches(rawLatin1))
                sb.AppendLine(m.Value);

            int searchPos = 0;
            byte[] startMarker = Encoding.ASCII.GetBytes("stream");
            byte[] endMarker = Encoding.ASCII.GetBytes("endstream");
            while (searchPos < pdfBytes.Length)
            {
                int sIdx = IndexOfBytes(pdfBytes, startMarker, searchPos);
                if (sIdx < 0) break;
                int dataStart = sIdx + startMarker.Length;
                if (dataStart < pdfBytes.Length && pdfBytes[dataStart] == (byte)'\r') dataStart++;
                if (dataStart < pdfBytes.Length && pdfBytes[dataStart] == (byte)'\n') dataStart++;
                int eIdx = IndexOfBytes(pdfBytes, endMarker, dataStart);
                if (eIdx < 0) break;
                int dataLen = eIdx - dataStart;
                searchPos = eIdx + endMarker.Length;
                if (dataLen <= 2 || dataLen > 2 * 1024 * 1024 || pdfBytes[dataStart] != 0x78) continue;
                try
                {
                    using var ms = new MemoryStream(pdfBytes, dataStart, dataLen, writable: false);
                    using var zlib = new ZLibStream(ms, CompressionMode.Decompress);
                    using var outMs = new MemoryStream();
                    zlib.CopyTo(outMs);
                    string decoded = Encoding.Latin1.GetString(outMs.ToArray());
                    if (decoded.Contains("github", StringComparison.OrdinalIgnoreCase) || decoded.Contains("gitlab", StringComparison.OrdinalIgnoreCase))
                        sb.AppendLine(decoded);
                }
                catch { }
            }
            return sb.ToString();
        }

        private static int IndexOfBytes(byte[] haystack, byte[] needle, int startIndex)
        {
            int limit = haystack.Length - needle.Length;
            for (int i = startIndex; i <= limit; i++)
            {
                bool match = true;
                for (int j = 0; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j]) { match = false; break; }
                }
                if (match) return i;
            }
            return -1;
        }

        private static GitEvaluationServiceResult OkResult(object payload) =>
            new() { StatusCode = StatusCodes.Status200OK, Payload = payload };
    }
}
