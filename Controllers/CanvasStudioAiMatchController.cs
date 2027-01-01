using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Controllers
{
    /// <summary>
    /// API Controller tách riêng cho Gói B trong Canvas Studio:
    /// - SMARTCV-73: Chấm điểm ATS & Keyword Gap 2 chế độ (Chấm nhanh ONNX 0 token & Chấm chuyên sâu Rubric + Grounding)
    /// - SMARTCV-74: So khớp Việc làm AI nội tuyến (Xếp hạng toàn cục Vòng 1 + Chấm chi tiết Top 20 Vòng 2)
    /// Tách khỏi CanvasStudioApiController để tránh xung đột mã nguồn khi nhiều thành viên phát triển song song.
    /// </summary>
    [ApiController]
    [Route("api/canvas-studio/ai")]
    [Route("api/cvbuilder-beta/ai")]
    [Authorize(Roles = "User,Admin")]
    public class CanvasStudioAiMatchController : ControllerBase
    {
        private static readonly Regex HtmlTagRegex = new("<[^>]*>", RegexOptions.Compiled);
        private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

        // System Prompt đồng bộ 100% chuẩn huấn luyện QLoRA smartcv-ats-3b & SmartMatchController.DeepVerifyCandidate
        private const string AtsDeepSystemPrompt = @"Bạn là hệ thống đánh giá mức độ phù hợp hồ sơ ATS (Applicant Tracking System) chuẩn khoa học của SmartCV.
Hãy chấm điểm cặp CV ứng viên (đã ẩn danh PII) và Tin tuyển dụng (JD) theo đúng Rubric 4 tiêu chí (tổng 100 điểm):
- hard_skills_40 (0..40): Mức độ đáp ứng kỹ năng kỹ thuật cốt lõi bắt buộc trong JD.
- experience_projects_30 (0..30): Mức độ chứng minh kỹ năng qua dự án thực tế / kinh nghiệm làm việc.
- role_seniority_fit_20 (0..20): Độ tương thích vai trò (Frontend/Backend/Mobile/AI/QA/DevOps/BA) và số năm kinh nghiệm.
- presentation_evidence_10 (0..10): Mức độ rõ ràng, có số liệu/bằng chứng cụ thể trong CV.

QUY TẮC BẮT BUỘC:
1. Chỉ trả về DUY NHẤT 1 JSON hợp lệ, KHÔNG kèm chữ giải thích hay Markdown fence bên ngoài.
2. Tổng 4 tiêu chí trong sub_scores PHẢI bằng chính xác match_score (không được sai lệch).
3. Với mỗi mục trong `matched_skills`:
   - Trường `evidence_quote` PHẢI là trích đoạn NGUYÊN VĂN (exact substring) sao chép trực tiếp từ văn bản CV được cung cấp — TUYỆT ĐỐI KHÔNG tự viết lại hay chép từ JD.
   - Trường `skill` PHẢI là TÊN KỸ NĂNG NGẮN GỌN xuất hiện NGUYÊN VĂN trong CV (giữ đúng ngôn ngữ gốc như trong CV; KHÔNG dịch ngược Anh↔Việt, KHÔNG gộp 2 kỹ năng bằng dấu ""/"", KHÔNG thêm ngoặc chú thích, và KHÔNG suy diễn kỹ năng không có chữ trong CV).
   - Nếu CV thật sự không có kỹ năng nào xuất hiện rõ ràng khớp JD, hãy để `""matched_skills"": []` thay vì gán ghép.
4. `recommendation` chỉ được nhận 1 trong 3 giá trị: ""Strong Fit"" (>=75), ""Potential Fit"" (45-74), ""Weak Fit"" (<45).
5. NGÔN NGỮ BẮT BUỘC: Toàn bộ nội dung trong `strengths` và `gaps_and_suggestions` PHẢI viết 100% bằng TIẾNG VIỆT tự nhiên, rõ ràng, ngay cả khi CV hoặc JD viết bằng tiếng Anh (chỉ giữ nguyên thuật ngữ kỹ thuật và chuỗi `evidence_quote` trích nguyên văn từ CV).

Định dạng JSON bắt buộc:
{
  ""sub_scores"": {
    ""hard_skills_40"": 25,
    ""experience_projects_30"": 18,
    ""role_seniority_fit_20"": 12,
    ""presentation_evidence_10"": 7
  },
  ""match_score"": 62,
  ""matched_skills"": [
    {""skill"": ""Tên kỹ năng"", ""evidence_quote"": ""trích nguyên văn từ CV (KHÔNG chép từ JD)""}
  ],
  ""missing_skills"": [""Kỹ năng JD yêu cầu nhưng CV thiếu""],
  ""strengths"": [""Điểm mạnh bám sát bằng chứng trong CV""],
  ""gaps_and_suggestions"": [""Điểm thiếu hụt và gợi ý cải thiện cụ thể""],
  ""recommendation"": ""Strong Fit | Potential Fit | Weak Fit""
}";

        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IJobMatchingAiService _jobMatchingAiService;
        private readonly IJobVectorIndexService _jobVectorIndexService;
        private readonly IAtsGroundingService _atsGroundingService;
        private readonly IOllamaService _ollamaService;
        private readonly IAIService _aiService;
        private readonly IAiQuotaService _aiQuotaService;
        private readonly IResumeDataExtractor? _resumeDataExtractor;

        public CanvasStudioAiMatchController(
            AppDbContext context,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            IJobMatchingAiService jobMatchingAiService,
            IJobVectorIndexService jobVectorIndexService,
            IAtsGroundingService atsGroundingService,
            IOllamaService ollamaService,
            IAIService aiService,
            IAiQuotaService aiQuotaService,
            IResumeDataExtractor? resumeDataExtractor = null)
        {
            _context = context;
            _config = config;
            _httpClientFactory = httpClientFactory;
            _jobMatchingAiService = jobMatchingAiService;
            _jobVectorIndexService = jobVectorIndexService;
            _atsGroundingService = atsGroundingService;
            _ollamaService = ollamaService;
            _aiService = aiService;
            _aiQuotaService = aiQuotaService;
            _resumeDataExtractor = resumeDataExtractor;
        }

        private IActionResult CanvasDisabledResult() =>
            NotFound(new { success = false, message = "Trình thiết kế Canvas Studio hiện đang tạm đóng." });

        private int GetCurrentUserId()
        {
            var claim = User.FindFirst("UserID")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out int uid) ? uid : 0;
        }

        // ========================================================
        // 1. GET: /api/canvas-studio/ai/jobs
        // Lấy danh sách việc làm đang mở (Status == 1) cho bộ chọn JD của Modal Chấm ATS
        // ========================================================
        [HttpGet("jobs")]
        public async Task<IActionResult> GetActiveJobs([FromQuery] string? q = null, [FromQuery] int limit = 200, CancellationToken ct = default)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            string keyword = (q ?? string.Empty).Trim();
            int take = Math.Clamp(limit, 10, 250);

            var query = _context.Jobs
                .AsNoTracking()
                .Include(j => j.Company)
                .Where(j => j.Status == 1);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(j =>
                    j.Title.Contains(keyword) ||
                    (j.Company != null && j.Company.Name.Contains(keyword)) ||
                    (j.Location != null && j.Location.Contains(keyword)));
            }

            var rawList = await query
                .OrderByDescending(j => j.CreatedAt)
                .Take(take)
                .Select(j => new
                {
                    j.JobID,
                    j.Title,
                    CompanyName = j.Company != null ? j.Company.Name : "Doanh nghiệp tuyển dụng",
                    j.Location,
                    j.Description,
                    j.Requirements
                })
                .ToListAsync(ct);

            var jobs = rawList.Select(j =>
            {
                string cleanDesc = StripHtml(j.Description);
                string cleanReq = StripHtml(j.Requirements);
                int totalChars = cleanDesc.Length + cleanReq.Length;
                return new
                {
                    jobId = j.JobID,
                    jobTitle = j.Title,
                    companyName = j.CompanyName,
                    workLocation = string.IsNullOrWhiteSpace(j.Location) ? "Việt Nam" : j.Location!.Trim(),
                    detailUrl = $"/Home/Details/{j.JobID}",
                    hasStructuredJd = totalChars >= 200,
                    isSummaryOnly = totalChars < 200
                };
            }).ToList();

            return Ok(new
            {
                success = true,
                total = jobs.Count,
                jobs
            });
        }

        // ========================================================
        // 2. POST: /api/canvas-studio/ai/ats-scan/{id}
        // Chấm nhanh ATS & Keyword Gap bằng Python ONNX (0 token LLM, không trừ quota)
        // ========================================================
        [HttpPost("ats-scan/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ScanAtsFast(int id, [FromBody] StudioAtsScanRequest? request, CancellationToken ct = default)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            var resume = await _context.Resumes
                .AsNoTracking()
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.ResumeID == id, ct);

            if (resume == null)
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });

            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền truy cập CV này." });

            string cvText = ResolveEffectiveCvText(resume, request?.EffectiveLiveText);
            if (cvText.Length < 25)
                return BadRequest(new { success = false, message = "Nội dung CV quá ngắn. Hãy nhập thông tin kỹ năng, kinh nghiệm hoặc dự án trước khi quét ATS." });

            // Lá chắn CV: quét & tước bỏ Prompt Injection trước khi gửi chấm ATS nhanh
            var (sanitizedCvText, localIntegrity) = CvIntegrityAndCascadeHelper.AuditAndSanitizePlainCvText(cvText);

            var jdResolved = await ResolveTargetJdAsync(request, ct);
            if (!jdResolved.Success)
                return StatusCode(jdResolved.StatusCode, new { success = false, message = jdResolved.ErrorMessage });

            var pythonBaseUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config);
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(8);
            PythonAiAuthHelper.ApplyInternalApiKey(client, _config);

            var payload = new PythonAtsEvaluateRequest
            {
                CvText = sanitizedCvText,
                JdTitle = jdResolved.JdTitle,
                JdText = jdResolved.JdText,
                MinExperienceYears = 0f,
                Level = DetectExpectedLevel(jdResolved.JdTitle)
            };

            try
            {
                using var response = await client.PostAsJsonAsync($"{pythonBaseUrl.TrimEnd('/')}/api/ats/evaluate", payload, ct);
                if (!response.IsSuccessStatusCode)
                {
                    string errBody = await response.Content.ReadAsStringAsync(ct);
                    return StatusCode(StatusCodes.Status502BadGateway, new
                    {
                        success = false,
                        message = string.IsNullOrWhiteSpace(errBody)
                            ? "Dịch vụ Python AI chấm ATS nhanh tạm thời không phản hồi."
                            : "Không thể chấm điểm ATS nhanh lúc này. Vui lòng kiểm tra Python AiMatchService."
                    });
                }

                var data = await response.Content.ReadFromJsonAsync<PythonAtsEvaluateResponse>(cancellationToken: ct);
                if (data == null || !data.Success)
                {
                    return StatusCode(StatusCodes.Status502BadGateway, new { success = false, message = "Kết quả chấm điểm ATS từ Python AI không hợp lệ." });
                }

                var mergedIntegrity = CvIntegrityAndCascadeHelper.MergeAudits(localIntegrity, data.CvIntegrity?.ToAuditDto());

                return Ok(new
                {
                    success = true,
                    companyName = jdResolved.CompanyName,
                    jobTitle = jdResolved.JdTitle,
                    sourceUrl = jdResolved.SourceUrl,
                    isSummaryOnly = jdResolved.IsSummaryOnly,
                    summaryNotice = jdResolved.IsSummaryOnly
                        ? "Mô tả công việc mục tiêu khá ngắn — kết quả ATS mang tính tham khảo theo tiêu đề và từ khóa hiện có."
                        : null,
                    atsScore = data.AtsScore,
                    semanticScore = data.SemanticScore,
                    matchedSkills = data.MatchedSkills,
                    missingSkills = data.MissingSkills,
                    provenSkills = data.ProvenSkills,
                    unverifiedSkills = data.UnverifiedSkills,
                    knockoutPassed = data.KnockoutPassed,
                    experienceEval = data.ExperienceEval,
                    seniorityFit = data.SeniorityFit,
                    strengths = data.Strengths,
                    suggestions = data.Suggestions,
                    summary = data.Summary,
                    recommendation = data.Recommendation,
                    cvIntegrity = mergedIntegrity,
                    latencyMs = data.LatencyMs
                });
            }
            catch (TaskCanceledException)
            {
                return StatusCode(StatusCodes.Status504GatewayTimeout, new { success = false, message = "Dịch vụ chấm ATS nhanh phản hồi quá chậm. Vui lòng thử lại." });
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    message = AppRuntimeHelper.FormatClientError("Không thể kết nối Python AiMatchService để chấm ATS nhanh.", ex, "Canvas.AtsFast")
                });
            }
        }

        // ========================================================
        // 3. POST: /api/canvas-studio/ai/ats-deep-scan/{id}
        // Chấm chuyên sâu Rubric 40/30/20/10 + Grounding chống ảo giác (trừ quota ngày qua IAiQuotaService)
        // ========================================================
        [HttpPost("ats-deep-scan/{id:int}")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> ScanAtsDeep(int id, [FromBody] StudioAtsScanRequest? request, CancellationToken ct = default)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            var resume = await _context.Resumes
                .AsNoTracking()
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.ResumeID == id, ct);

            if (resume == null)
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });

            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền truy cập CV này." });

            int currentUserId = GetCurrentUserId();
            var quota = await _aiQuotaService.CheckQuotaAsync(currentUserId, User);
            if (!quota.Allowed)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, message = quota.Message });
            }

            string rawCvText = ResolveEffectiveCvText(resume, request?.EffectiveLiveText);
            if (rawCvText.Length < 25)
                return BadRequest(new { success = false, message = "Nội dung CV quá ngắn. Hãy nhập thông tin kỹ năng, kinh nghiệm hoặc dự án trước khi phân tích chuyên sâu." });

            // Lá chắn CV: quét & tước bỏ Prompt Injection trước khi ẩn danh PII & gửi LLM chấm chuyên sâu
            var (sanitizedCvText, cvIntegrity) = CvIntegrityAndCascadeHelper.AuditAndSanitizePlainCvText(rawCvText);

            var jdResolved = await ResolveTargetJdAsync(request, ct);
            if (!jdResolved.Success)
                return StatusCode(jdResolved.StatusCode, new { success = false, message = jdResolved.ErrorMessage });

            // Ẩn danh PII (Python best-effort + Regex Guard cục bộ) và cắt đúng chiều dài huấn luyện QLoRA
            string cvTextForLlm = await AnonymizeCvTextBestEffortAsync(sanitizedCvText, ct);
            if (cvTextForLlm.Length > 2800) cvTextForLlm = cvTextForLlm[..2800];

            string jdPromptText = string.IsNullOrWhiteSpace(jdResolved.CompanyName)
                ? $"Vị trí: {jdResolved.JdTitle}\nNội dung JD:\n{jdResolved.JdText}"
                : $"Vị trí: {jdResolved.JdTitle}\nCông ty: {jdResolved.CompanyName}\nNội dung JD:\n{jdResolved.JdText}";
            if (jdPromptText.Length > 1800) jdPromptText = jdPromptText[..1800];

            string userPrompt = "Hãy đánh giá cặp CV và JD dưới đây và trả về đúng JSON Schema yêu cầu.\n\n"
                + $"=== HỒ SƠ ỨNG VIÊN (CV ĐÃ ẨN DANH PII) ===\n{cvTextForLlm}\n\n"
                + $"=== TIN TUYỂN DỤNG (JD) ===\n{jdPromptText}";

            string rawLlmResponse;
            string modelUsed;
            long latencyMs;
            string providerLogName;
            string privacyMode = "Zero-Data-Egress (Local AI)";

            bool cloudFallbackEnabled = await _aiService.IsCloudFallbackEnabledAsync();

            try
            {
                try
                {
                    var genResult = await _ollamaService.GenerateJsonWithPreferredModelAsync(
                        new[] { "smartcv-ats-3b", "qwen2.5:3b" },
                        userPrompt,
                        systemInstruction: AtsDeepSystemPrompt,
                        temperature: 0.1,
                        timeoutSeconds: 95);

                    rawLlmResponse = genResult.RawResponse;
                    modelUsed = genResult.ModelUsed;
                    latencyMs = genResult.LatencyMs;
                    providerLogName = $"Ollama Local ({modelUsed})";
                }
                catch (Exception ollamaEx)
                {
                    if (!cloudFallbackEnabled)
                    {
                        return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                        {
                            success = false,
                            message = $"Ollama Local (smartcv-ats-3b) tạm thời không khả dụng và công tắc Dự phòng Cloud AI đang tắt ({ollamaEx.Message})."
                        });
                    }

                    // Dự phòng sang Groq Cloud API khi Ollama gặp sự cố (CV đã ẩn danh PII sẵn)
                    var cloudRes = await _aiService.GenerateContentWithMetadataAsync(
                        prompt: userPrompt,
                        isPro: quota.IsPro,
                        systemInstruction: AtsDeepSystemPrompt,
                        temperature: 0.1,
                        responseJson: true,
                        preferGroqFallback: true,
                        allowCloudFallbackOverride: true);

                    if (cloudRes.IsError || string.IsNullOrWhiteSpace(cloudRes.Content))
                    {
                        return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                        {
                            success = false,
                            message = string.IsNullOrWhiteSpace(cloudRes.Content)
                                ? "Không thể phân tích ATS chuyên sâu do cả Ollama Local và Cloud AI dự phòng đều lỗi."
                                : cloudRes.Content
                        });
                    }

                    rawLlmResponse = cloudRes.Content;
                    modelUsed = string.IsNullOrWhiteSpace(cloudRes.ModelId) ? "Cloud Fallback" : cloudRes.ModelId;
                    latencyMs = cloudRes.LatencyMs;
                    providerLogName = string.IsNullOrWhiteSpace(cloudRes.ProviderLabel) ? "Groq Cloud" : cloudRes.ProviderLabel;
                    privacyMode = $"PII-Anonymized + {providerLogName}";
                }

                // Hậu kiểm Grounding chống ảo giác trích dẫn từ CV nguồn
                var verified = _atsGroundingService.ValidateAndVerify(rawLlmResponse, cvTextForLlm);
                if (!verified.Success)
                {
                    return StatusCode(StatusCodes.Status502BadGateway, new
                    {
                        success = false,
                        message = verified.ErrorMessage ?? "Mô hình AI trả về dữ liệu chưa khớp định dạng Rubric."
                    });
                }

                // Ghi nhận lượt sử dụng quota ngày vào AILogs
                await _aiQuotaService.RecordUsageAsync(
                    currentUserId,
                    "canvas_studio_ats_deep",
                    $"Resume #{id} | JD: {jdResolved.JdTitle}",
                    $"Model: {modelUsed} | Score: {verified.MatchScore} | Grounding: {verified.GroundingSummary.GroundingRatePct}% | Latency: {latencyMs}ms",
                    0,
                    providerLogName);

                string summaryText = BuildDeepSummaryText(verified, jdResolved.JdTitle);
                var cascadeDecision = CvIntegrityAndCascadeHelper.EvaluateCascadeDecision(
                    request?.LastFastAtsScore,
                    verified.MatchScore,
                    providerLogName);

                return Ok(new
                {
                    success = true,
                    companyName = jdResolved.CompanyName,
                    jobTitle = jdResolved.JdTitle,
                    sourceUrl = jdResolved.SourceUrl,
                    isSummaryOnly = jdResolved.IsSummaryOnly,
                    summaryNotice = jdResolved.IsSummaryOnly
                        ? "Mô tả công việc mục tiêu khá ngắn — kết quả phân tích chuyên sâu mang tính tham khảo."
                        : null,
                    provider = providerLogName,
                    modelUsed,
                    privacyMode,
                    latencyMs,
                    overallScore = verified.MatchScore,
                    cvIntegrity,
                    cascade = cascadeDecision,
                    rubric = new
                    {
                        hardSkills = verified.SubScores.HardSkills40,
                        experienceProjects = verified.SubScores.ExperienceProjects30,
                        roleSeniorityFit = verified.SubScores.RoleSeniorityFit20,
                        presentationEvidence = verified.SubScores.PresentationEvidence10
                    },
                    matchedSkills = verified.MatchedSkills.Select(m => new
                    {
                        skill = m.Skill,
                        evidenceQuote = m.EvidenceQuote,
                        isQuoteVerified = m.IsQuoteVerified,
                        isSkillVerified = m.IsSkillVerified,
                        isFullyGrounded = m.IsFullyGrounded
                    }).ToList(),
                    groundingSummary = new
                    {
                        strictRawJsonValid = verified.GroundingSummary.StrictRawJsonValid,
                        schemaValid = verified.GroundingSummary.SchemaValid,
                        totalSkillClaims = verified.GroundingSummary.TotalSkillClaims,
                        verifiedSkillClaims = verified.GroundingSummary.VerifiedSkillClaims,
                        hallucinatedClaims = verified.GroundingSummary.HallucinatedClaims,
                        groundingRatePct = verified.GroundingSummary.GroundingRatePct,
                        scoreAdjustedToSubScores = verified.GroundingSummary.ScoreAdjustedToSubScores,
                        warnings = verified.GroundingSummary.Warnings
                    },
                    missingSkills = verified.MissingSkills,
                    strengths = verified.Strengths,
                    improvements = verified.GapsAndSuggestions,
                    summary = summaryText,
                    recommendation = verified.Recommendation
                });
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    message = AppRuntimeHelper.FormatClientError("Không thể hoàn tất phân tích ATS chuyên sâu lúc này.", ex, "Canvas.AtsDeep")
                });
            }
        }

        // ========================================================
        // 4. POST: /api/canvas-studio/ai/match-jobs/{id}
        // So khớp Việc làm AI 2 vòng ngay trong Modal Canvas Studio (0 token LLM, không trừ quota)
        // ========================================================
        [HttpPost("match-jobs/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MatchStudioJobs(int id, [FromBody] StudioJobMatchRequest? request, CancellationToken ct = default)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            var sw = Stopwatch.StartNew();
            var resume = await _context.Resumes
                .AsNoTracking()
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.ResumeID == id, ct);

            if (resume == null)
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });

            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền truy cập CV này." });

            string effectiveCvText = ResolveEffectiveCvText(resume, request?.EffectiveLiveText);
            if (effectiveCvText.Length < 25)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Nội dung CV đang quá ngắn. Hãy nhập thông tin kỹ năng, dự án hoặc kinh nghiệm trước khi so khớp việc làm."
                });
            }

            // Nạp toàn bộ việc làm đang hoạt động (Status == 1)
            var activeJobs = await _context.Jobs
                .AsNoTracking()
                .Include(j => j.Company)
                .Where(j => j.Status == 1)
                .OrderByDescending(j => j.CreatedAt)
                .ToListAsync(ct);

            if (activeJobs.Count == 0)
            {
                sw.Stop();
                return Ok(new
                {
                    success = true,
                    totalJobsScanned = 0,
                    isGlobalRanked = false,
                    latencyMs = sw.ElapsedMilliseconds,
                    jobs = Array.Empty<object>()
                });
            }

            var profile = BuildLiveMatchProfile(resume, effectiveCvText);
            int topK = Math.Clamp(request?.TopK ?? 20, 5, 20);
            var jobLookup = activeJobs.ToDictionary(j => j.JobID);
            var allIds = activeJobs.Select(j => j.JobID).ToList();

            // Vòng 1 Toàn cục: xếp hạng toàn bộ kho việc làm bằng JobVectorIndexService (< 50ms)
            List<Job> topJobs;
            bool isGlobalRanked = false;
            var rankRes = await _jobVectorIndexService.RankJobIdsAsync(profile, allIds, ct);
            if (rankRes != null && rankRes.Success && rankRes.RankedJobIds.Count > 0)
            {
                var ordered = new List<Job>(topK);
                var seen = new HashSet<int>();
                foreach (var rawId in rankRes.RankedJobIds)
                {
                    if (int.TryParse(rawId, out int jid) && seen.Add(jid) && jobLookup.TryGetValue(jid, out var foundJob))
                    {
                        ordered.Add(foundJob);
                        if (ordered.Count >= topK) break;
                    }
                }
                if (ordered.Count < topK)
                {
                    foreach (var fallbackJob in activeJobs)
                    {
                        if (seen.Add(fallbackJob.JobID))
                        {
                            ordered.Add(fallbackJob);
                            if (ordered.Count >= topK) break;
                        }
                    }
                }
                topJobs = ordered;
                isGlobalRanked = true;
            }
            else
            {
                topJobs = activeJobs.Take(topK).ToList();
            }

            // Vòng 2 Chi tiết: chấm điểm Semantic + Evidence cho Top K việc làm
            var batchRes = await _jobMatchingAiService.MatchJobsAsync(profile, topJobs, ct);
            sw.Stop();

            if (batchRes == null || !batchRes.Success || batchRes.Results.Count == 0)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    message = "Dịch vụ Python AiMatchService đang khởi động hoặc tạm gián đoạn. Vui lòng thử lại sau vài giây."
                });
            }

            var matchedItems = new List<object>();
            foreach (var item in batchRes.Results.OrderByDescending(r => r.MatchScore))
            {
                if (!int.TryParse(item.JobId, out int jid) || !jobLookup.TryGetValue(jid, out var job))
                    continue;

                int rawJdLen = StripHtml(job.Description).Length + StripHtml(job.Requirements).Length;
                string normalizedLevel = !string.IsNullOrWhiteSpace(item.MatchLevel)
                    ? item.MatchLevel
                    : (item.MatchScore >= 70 ? "Phù hợp cao" : (item.MatchScore >= 40 ? "Phù hợp một phần" : "Liên quan thấp"));
                matchedItems.Add(new
                {
                    jobId = job.JobID,
                    companyName = job.Company?.Name ?? "Doanh nghiệp tuyển dụng",
                    jobTitle = job.Title,
                    workLocation = string.IsNullOrWhiteSpace(job.Location) ? "Việt Nam" : job.Location!.Trim(),
                    detailUrl = $"/Home/Details/{job.JobID}",
                    score = item.MatchScore,
                    matchLevel = normalizedLevel,
                    semanticPercent = (int)Math.Round(item.SemanticSimilarity * 100.0),
                    evidencePercent = (int)Math.Round(item.EvidenceScore * 100.0),
                    matchedEvidence = item.MatchedEvidence ?? new List<string>(),
                    provenInProjects = item.ProvenInProjects ?? new List<string>(),
                    missingEvidence = item.MissingEvidence ?? new List<string>(),
                    explanation = item.Explanation ?? string.Empty,
                    isSummaryOnly = rawJdLen < 200
                });
            }

            return Ok(new
            {
                success = true,
                totalJobsScanned = activeJobs.Count,
                isGlobalRanked,
                latencyMs = sw.ElapsedMilliseconds,
                jobs = matchedItems
            });
        }

        // ========================================================
        // HELPER NỘI BỘ
        // ========================================================
        private sealed class ResolvedJdResult
        {
            public bool Success { get; init; }
            public int StatusCode { get; init; } = StatusCodes.Status200OK;
            public string? ErrorMessage { get; init; }
            public string JdTitle { get; init; } = string.Empty;
            public string JdText { get; init; } = string.Empty;
            public string? CompanyName { get; init; }
            public string? SourceUrl { get; init; }
            public bool IsSummaryOnly { get; init; }
        }

        private async Task<ResolvedJdResult> ResolveTargetJdAsync(StudioAtsScanRequest? request, CancellationToken ct)
        {
            if (request != null && request.JobId.HasValue && request.JobId.Value > 0)
            {
                var job = await _context.Jobs
                    .AsNoTracking()
                    .Include(j => j.Company)
                    .FirstOrDefaultAsync(j => j.JobID == request.JobId.Value && j.Status == 1, ct);

                if (job == null)
                {
                    return new ResolvedJdResult
                    {
                        Success = false,
                        StatusCode = StatusCodes.Status404NotFound,
                        ErrorMessage = "Không tìm thấy tin tuyển dụng đã chọn hoặc tin đã đóng."
                    };
                }

                string cleanDesc = StripHtml(job.Description);
                string cleanReq = StripHtml(job.Requirements);
                string combined = string.Join("\n", new[] { job.Title, job.Company?.Name, cleanDesc, cleanReq }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));

                return new ResolvedJdResult
                {
                    Success = true,
                    JdTitle = job.Title,
                    JdText = combined,
                    CompanyName = job.Company?.Name,
                    SourceUrl = $"/Home/Details/{job.JobID}",
                    IsSummaryOnly = (cleanDesc.Length + cleanReq.Length) < 200
                };
            }

            if (!string.IsNullOrWhiteSpace(request?.CustomJdText))
            {
                string jdText = request.CustomJdText.Trim();
                if (jdText.Length < 20)
                {
                    return new ResolvedJdResult
                    {
                        Success = false,
                        StatusCode = StatusCodes.Status400BadRequest,
                        ErrorMessage = "Nội dung JD dán vào cần tối thiểu 20 ký tự."
                    };
                }

                string jdTitle = string.IsNullOrWhiteSpace(request.CustomJdTitle)
                    ? "Vị trí mục tiêu"
                    : request.CustomJdTitle.Trim();

                return new ResolvedJdResult
                {
                    Success = true,
                    JdTitle = jdTitle,
                    JdText = jdText,
                    CompanyName = null,
                    SourceUrl = null,
                    IsSummaryOnly = jdText.Length < 200
                };
            }

            return new ResolvedJdResult
            {
                Success = false,
                StatusCode = StatusCodes.Status400BadRequest,
                ErrorMessage = "Vui lòng chọn 1 tin tuyển dụng trên hệ thống hoặc dán nội dung JD cần đối chiếu."
            };
        }

        private CandidateMatchProfile BuildLiveMatchProfile(Resume resume, string effectiveCvText)
        {
            // Khởi tạo từ ResumeDataExtractor nếu có để tận dụng danh sách kỹ năng & kinh nghiệm chuẩn hóa
            var baseProfile = _resumeDataExtractor != null
                ? _resumeDataExtractor.ExtractProfile(resume)
                : new CandidateMatchProfile { ResumeId = resume.ResumeID };

            string cleanLive = PiiRedactionGuard.SanitizeForCloud(effectiveCvText);
            string title = !string.IsNullOrWhiteSpace(baseProfile.Title)
                ? baseProfile.Title
                : (resume.JobTitle ?? resume.Title ?? string.Empty).Trim();

            return new CandidateMatchProfile
            {
                ResumeId = resume.ResumeID,
                Title = title,
                Summary = baseProfile.Summary,
                Skills = baseProfile.Skills ?? new List<string>(),
                ExperienceSummary = string.IsNullOrWhiteSpace(baseProfile.ExperienceSummary) ? cleanLive : baseProfile.ExperienceSummary,
                ProjectEvidenceText = cleanLive,
                EducationSummary = baseProfile.EducationSummary,
                CleanTextForEmbedding = cleanLive.Length > 3500 ? cleanLive[..3500] : cleanLive,
                HasSufficientData = cleanLive.Length >= 25
            };
        }

        private async Task<string> AnonymizeCvTextBestEffortAsync(string rawText, CancellationToken ct)
        {
            string current = rawText;
            try
            {
                var pythonBaseUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config);
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromMilliseconds(2500);
                PythonAiAuthHelper.ApplyInternalApiKey(client, _config);

                using var res = await client.PostAsJsonAsync(
                    $"{pythonBaseUrl.TrimEnd('/')}/api/pii/anonymize-text",
                    new { text = rawText },
                    ct);
                if (res.IsSuccessStatusCode)
                {
                    var body = await res.Content.ReadFromJsonAsync<PythonAnonymizeTextResponse>(cancellationToken: ct);
                    if (!string.IsNullOrWhiteSpace(body?.CleanText))
                    {
                        current = body.CleanText.Trim();
                    }
                }
            }
            catch
            {
                // Fallback an toàn sang lớp Regex cục bộ PiiRedactionGuard bên dưới
            }

            return PiiRedactionGuard.SanitizeForCloud(current);
        }

        private static string ResolveEffectiveCvText(Resume resume, string? liveCvText)
        {
            if (!string.IsNullOrWhiteSpace(liveCvText))
                return liveCvText.Trim();

            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(resume.JobTitle)) sb.AppendLine(resume.JobTitle.Trim());
            if (!string.IsNullOrWhiteSpace(resume.Summary)) sb.AppendLine(resume.Summary.Trim());

            if (resume.CanvasDocument != null && !string.IsNullOrWhiteSpace(resume.CanvasDocument.PagesJson))
            {
                try
                {
                    var doc = JObject.Parse(resume.CanvasDocument.PagesJson);
                    if (doc["pages"] is JArray pages)
                    {
                        foreach (var pg in pages.OfType<JObject>())
                        {
                            if (pg["elements"] is not JArray els) continue;
                            foreach (var el in els.OfType<JObject>())
                            {
                                if (!string.Equals(el["type"]?.ToString(), "text", StringComparison.OrdinalIgnoreCase)) continue;
                                if (el["isHidden"]?.Value<bool>() == true || el["isPlaceholder"]?.Value<bool>() == true) continue;
                                string t = (el["text"]?.ToString() ?? string.Empty).Trim();
                                if (t.Length >= 2) sb.AppendLine(t);
                            }
                        }
                    }
                }
                catch { }
            }

            return sb.ToString().Trim();
        }

        private static string BuildDeepSummaryText(AtsDeepVerificationResult verified, string jdTitle)
        {
            int matchedCount = verified.MatchedSkills.Count;
            int missingCount = verified.MissingSkills.Count;
            return $"Hồ sơ đạt {verified.MatchScore}/100 ({verified.Recommendation}) cho vị trí {jdTitle}, khớp {matchedCount} kỹ năng có bằng chứng và còn thiếu {missingCount} kỹ năng cần bổ sung.";
        }

        private static string DetectExpectedLevel(string jdTitle)
        {
            string lower = (jdTitle ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("intern") || lower.Contains("thực tập")) return "Intern";
            if (lower.Contains("senior") || lower.Contains("lead") || lower.Contains("trưởng nhóm")) return "Senior";
            if (lower.Contains("middle") || lower.Contains("mid")) return "Middle";
            if (lower.Contains("junior")) return "Junior";
            return "Fresher";
        }

        private static string StripHtml(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            string stripped = HtmlTagRegex.Replace(input, " ");
            stripped = System.Net.WebUtility.HtmlDecode(stripped);
            return WhitespaceRegex.Replace(stripped, " ").Trim();
        }

        private sealed class PythonAtsEvaluateRequest
        {
            [JsonPropertyName("cv_text")] public string CvText { get; set; } = string.Empty;
            [JsonPropertyName("jd_title")] public string JdTitle { get; set; } = string.Empty;
            [JsonPropertyName("jd_text")] public string JdText { get; set; } = string.Empty;
            [JsonPropertyName("hard_skills")] public List<string>? HardSkills { get; set; }
            [JsonPropertyName("preferred_skills")] public List<string>? PreferredSkills { get; set; }
            [JsonPropertyName("min_experience_years")] public float MinExperienceYears { get; set; }
            [JsonPropertyName("level")] public string Level { get; set; } = "Fresher";
        }

        private sealed class PythonAtsEvaluateResponse
        {
            [JsonPropertyName("success")] public bool Success { get; set; }
            [JsonPropertyName("latency_ms")] public double LatencyMs { get; set; }
            [JsonPropertyName("ats_score")] public double AtsScore { get; set; }
            [JsonPropertyName("semantic_score")] public double SemanticScore { get; set; }
            [JsonPropertyName("matched_skills")] public List<string> MatchedSkills { get; set; } = new();
            [JsonPropertyName("missing_skills")] public List<string> MissingSkills { get; set; } = new();
            [JsonPropertyName("proven_skills")] public List<string> ProvenSkills { get; set; } = new();
            [JsonPropertyName("unverified_skills")] public List<string> UnverifiedSkills { get; set; } = new();
            [JsonPropertyName("knockout_passed")] public bool KnockoutPassed { get; set; }
            [JsonPropertyName("experience_eval")] public string? ExperienceEval { get; set; }
            [JsonPropertyName("seniority_fit")] public string? SeniorityFit { get; set; }
            [JsonPropertyName("strengths")] public string? Strengths { get; set; }
            [JsonPropertyName("suggestions")] public string? Suggestions { get; set; }
            [JsonPropertyName("summary")] public string? Summary { get; set; }
            [JsonPropertyName("recommendation")] public string? Recommendation { get; set; }
            [JsonPropertyName("cv_integrity")] public PythonCvIntegrityDto? CvIntegrity { get; set; }
        }

        private sealed class PythonAnonymizeTextResponse
        {
            [JsonPropertyName("clean_text")] public string? CleanText { get; set; }
        }
    }

    public sealed class StudioAtsScanRequest
    {
        public int? JobId { get; set; }
        public string? CustomJdTitle { get; set; }
        public string? CustomJdText { get; set; }
        public string? LiveCvText { get; set; }
        public string? LivePlainText { get; set; }
        public int? LastFastAtsScore { get; set; }
        public string? EffectiveLiveText => !string.IsNullOrWhiteSpace(LiveCvText) ? LiveCvText : LivePlainText;
    }

    public sealed class StudioJobMatchRequest
    {
        public string? LiveCvText { get; set; }
        public string? LivePlainText { get; set; }
        public int TopK { get; set; } = 20;
        public string? EffectiveLiveText => !string.IsNullOrWhiteSpace(LiveCvText) ? LiveCvText : LivePlainText;
    }
}
