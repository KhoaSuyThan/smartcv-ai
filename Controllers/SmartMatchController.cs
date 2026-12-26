using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Services;
using Newtonsoft.Json;
using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using TiktokenSharp;
using Microsoft.AspNetCore.RateLimiting; // Sử dụng middleware Rate Limiting

namespace DoAnCS.Controllers
{
    [Authorize(Roles = "Recruiter,Admin")]
    [EnableRateLimiting("AiApiPolicy")] // Áp dụng Rate Limit theo IP
    public class SmartMatchController : BaseController
    {
        private readonly AppDbContext _context;
        private readonly IAIService _aiService;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IOllamaService _ollamaService;
        private readonly IAtsGroundingService _atsGroundingService;
        private readonly IAiQuotaService _aiQuotaService;
        private readonly IAiBenchmarkSnapshotService _benchmarkSnapshotService;
        private readonly ICvParsingService? _cvParsingService;
        private static readonly ConcurrentDictionary<string, object> _cacheWriteLocks = new();
        private static Dictionary<int, string>? _benchmarkCvTextCache = null;
        private static readonly object _benchmarkCvTextLock = new();

        public SmartMatchController(
            AppDbContext context,
            IAIService aiService,
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            IOllamaService ollamaService,
            IAtsGroundingService atsGroundingService,
            IAiQuotaService aiQuotaService,
            IAiBenchmarkSnapshotService benchmarkSnapshotService,
            ICvParsingService? cvParsingService = null)
        {
            _context = context;
            _aiService = aiService;
            _config = config; // Dùng để đọc URL Python service từ biến môi trường
            _httpClientFactory = httpClientFactory;
            _ollamaService = ollamaService;
            _atsGroundingService = atsGroundingService;
            _aiQuotaService = aiQuotaService;
            _benchmarkSnapshotService = benchmarkSnapshotService;
            _cvParsingService = cvParsingService;
        }

        /// <summary>
        /// Trang chính Smart CV Matcher - Recruiter chọn JD và xem kết quả
        /// </summary>
        public async Task<IActionResult> Index()
        {
            var isProClaim = User.FindFirst("IsPro")?.Value;
            bool isPro = (isProClaim == "True") || User.IsInRole("Admin");
            ViewBag.IsPro = isPro;

            // Lấy danh sách Jobs theo quyền
            IQueryable<Job> jobQuery = _context.Jobs.Include(j => j.Company).Where(j => j.Status == 1);

            if (User.IsInRole("Recruiter"))
            {
                var companyIdClaim = User.FindFirst("CompanyID")?.Value;
                if (companyIdClaim != null && int.TryParse(companyIdClaim, out int companyId))
                {
                    jobQuery = jobQuery.Where(j => j.CompanyID == companyId);
                }
                else
                {
                    jobQuery = jobQuery.Where(j => false);
                }
            }

            ViewBag.Jobs = await jobQuery.OrderByDescending(j => j.CreatedAt).ToListAsync();

            return View();
        }

        /// <summary>
        /// Trang kiểm chứng kiến trúc Local Multi-Model AI & số liệu Benchmark RQ1–RQ4 (chỉ dành cho Admin).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [DisableRateLimiting]
        [HttpGet]
        public IActionResult AiShowcase()
        {
            var snapshot = _benchmarkSnapshotService.GetSnapshot();
            return View(snapshot);
        }

        /// <summary>
        /// API kiểm tra trực tiếp trạng thái sống của 4 động cơ Local AI (chỉ dành cho Admin).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> AiLiveTelemetry()
        {
            var pythonBaseUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config);

            // Chạy song song kiểm tra FastAPI và Ollama để giảm độ trễ xuống tối đa ~2s ngay cả khi 1 service đang tắt
            var fastApiTask = Task.Run(async () =>
            {
                bool online = false;
                string serviceName = "SmartCV AI Match";
                long pingMs = 0;
                try
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var client = _httpClientFactory.CreateClient();
                    client.Timeout = TimeSpan.FromSeconds(2);
                    var res = await client.GetAsync($"{pythonBaseUrl.TrimEnd('/')}/health");
                    sw.Stop();
                    pingMs = sw.ElapsedMilliseconds;
                    if (res.IsSuccessStatusCode)
                    {
                        online = true;
                        string body = await res.Content.ReadAsStringAsync();
                        var jo = Newtonsoft.Json.Linq.JObject.Parse(body);
                        serviceName = jo["service"]?.ToString() ?? serviceName;
                    }
                }
                catch
                {
                    online = false;
                }
                return (online, serviceName, pingMs);
            });

            var ollamaTask = Task.Run(async () =>
            {
                bool online = await _ollamaService.IsAvailableAsync();
                if (!online)
                {
                    return (online, new List<string>(), new List<string>());
                }
                var installedTask = _ollamaService.GetInstalledModelsAsync();
                var loadedTask = _ollamaService.GetLoadedModelsAsync();
                await Task.WhenAll(installedTask, loadedTask);
                return (online, installedTask.Result, loadedTask.Result);
            });

            await Task.WhenAll(fastApiTask, ollamaTask);
            var (fastApiOnline, fastApiServiceName, fastApiPingMs) = fastApiTask.Result;
            var (ollamaOnline, installedModels, loadedModels) = ollamaTask.Result;

            bool hasSmartCvQlora = installedModels.Any(m => m.StartsWith("smartcv-ats-3b", StringComparison.OrdinalIgnoreCase));
            bool hasQwenBase = installedModels.Any(m => m.StartsWith("qwen2.5:3b", StringComparison.OrdinalIgnoreCase));

            // Đếm số lượng vector cache và file Edge-TTS cache cục bộ
            string ggufPath = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "nckh", "models", "smartcv-ats-3b-q4_k_m.gguf");
            bool ggufFilePresent = System.IO.File.Exists(ggufPath);
            string ttsCacheDir = Path.Combine(AppRuntimeHelper.ContentRootPath, "AiMatchService", "cache", "tts");
            int ttsCachedCount = Directory.Exists(ttsCacheDir) ? Directory.GetFiles(ttsCacheDir, "*.mp3").Length : 0;
            string v2VectorPath = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "nckh", "CV_Vector_Cache_384d_v2.npy");
            bool vectorV2Ready = System.IO.File.Exists(v2VectorPath);

            return Json(new
            {
                success = true,
                checkedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                privacyMode = "Zero-Data-Egress (100% Local AI)",
                estimatedCloudCostUsd = 0,
                fastApi = new
                {
                    online = fastApiOnline,
                    service = fastApiServiceName,
                    pingMs = fastApiPingMs,
                    vectorCacheV2Ready = vectorV2Ready,
                    ttsCachedAudioFiles = ttsCachedCount
                },
                ollama = new
                {
                    online = ollamaOnline,
                    hasSmartCvQlora = hasSmartCvQlora,
                    hasQwenBase = hasQwenBase,
                    ggufArtifactPresent = ggufFilePresent,
                    installedModels = installedModels,
                    loadedInMemoryModels = loadedModels
                }
            });
        }

        /// <summary>
        /// VÒNG 3 (Explainable Local LLM ATS): Thẩm định sâu 1 ứng viên bằng mô hình QLoRA tự huấn luyện smartcv-ats-3b
        /// (tự động fallback sang qwen2.5:3b nếu máy chưa nạp GGUF) kèm Lá chắn CV PDF, Confidence Cascade và AtsGroundingService.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeepVerifyCandidate(int jobId, int resumeId, string source = "live", bool forceRefresh = false, int? quantScore = null)
        {
            var isProClaim = User.FindFirst("IsPro")?.Value;
            bool isPro = (isProClaim == "True") || User.IsInRole("Admin");
            if (!isPro)
            {
                return Json(new { success = false, message = "Vui lòng nâng cấp tài khoản Pro để sử dụng Thẩm định sâu AI Local." });
            }

            var job = await _context.Jobs.Include(j => j.Company).FirstOrDefaultAsync(j => j.JobID == jobId);
            if (job == null)
            {
                return Json(new { success = false, message = "Không tìm thấy tin tuyển dụng." });
            }

            // SEC-03: Chống IDOR giữa các Recruiter theo CompanyID
            if (User.IsInRole("Recruiter"))
            {
                if (!CurrentCompanyId.HasValue || job.CompanyID != CurrentCompanyId.Value)
                {
                    return StatusCode(403, new { success = false, message = "Bạn không có quyền thẩm định hồ sơ cho tin tuyển dụng này." });
                }
            }

            string normalizedSource = NormalizeSource(source);
            string cvTextForLlm = string.Empty;
            string candidateLabel = $"Ứng viên #{resumeId}";
            var cvIntegrity = new CvIntegrityAuditDto();

            if (normalizedSource == "live")
            {
                var resume = await _context.Resumes
                    .AsNoTracking()
                    .Include(r => r.User)
                    .Include(r => r.ResumeSections)
                    .FirstOrDefaultAsync(r => r.ResumeID == resumeId);

                if (resume == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy hồ sơ CV trong hệ thống." });
                }

                // SEC-03: Chỉ cho phép đọc CV công khai hoặc CV đã ứng tuyển vào đúng Job này
                bool hasAppliedToJob = await _context.Applications
                    .AsNoTracking()
                    .AnyAsync(a => a.JobID == jobId && a.ResumeID == resumeId);

                if (!User.IsInRole("Admin") && !(resume.IsPublic && !resume.IsDraft) && !hasAppliedToJob)
                {
                    return StatusCode(403, new { success = false, message = "Hồ sơ ứng viên đang ở chế độ riêng tư và chưa ứng tuyển vào vị trí này." });
                }

                candidateLabel = !string.IsNullOrWhiteSpace(resume.User?.FullName)
                    ? resume.User!.FullName
                    : (!string.IsNullOrWhiteSpace(resume.FullName) ? resume.FullName! : candidateLabel);

                var skillNames = await _context.ResumeSkills
                    .AsNoTracking()
                    .Include(rs => rs.Skill)
                    .Where(rs => rs.ResumeID == resumeId)
                    .Select(rs => rs.Skill != null ? rs.Skill.SkillName : null)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Cast<string>()
                    .Distinct()
                    .ToListAsync();

                string rawLiveText = BuildCleanResumeText(resume, skillNames);

                // Nếu hồ sơ là file PDF tải lên trên máy chủ -> quét thêm lớp Lá chắn CV PDF (chữ trắng nền trắng, font < 2.8pt, ngoài trang)
                var (pdfText, pdfIntegrity) = await AuditUploadedResumePdfBestEffortAsync(resume.FileUploadUrl);
                if (pdfIntegrity != null)
                {
                    cvIntegrity = CvIntegrityAndCascadeHelper.MergeAudits(cvIntegrity, pdfIntegrity);
                }
                if (string.IsNullOrWhiteSpace(rawLiveText) || rawLiveText.Length < 40)
                {
                    if (!string.IsNullOrWhiteSpace(pdfText))
                    {
                        rawLiveText = pdfText;
                    }
                }

                if (string.IsNullOrWhiteSpace(rawLiveText) || rawLiveText.Length < 15)
                {
                    return Json(new { success = false, message = "Hồ sơ ứng viên chưa đủ nội dung văn bản để thẩm định sâu." });
                }

                // Tước bỏ Prompt Injection tiếng Việt/Anh trước khi ẩn danh PII & đưa vào LLM
                var (sanitizedLiveText, textAudit) = CvIntegrityAndCascadeHelper.AuditAndSanitizePlainCvText(rawLiveText);
                cvIntegrity = CvIntegrityAndCascadeHelper.MergeAudits(cvIntegrity, textAudit);

                // Ẩn danh PII trước khi đưa vào LLM (ưu tiên Python PII Sanitizer v2, fallback Regex nội bộ)
                cvTextForLlm = await AnonymizeCvTextBestEffortAsync(sanitizedLiveText);
            }
            else
            {
                string rawBenchText = GetBenchmarkCvText(resumeId);
                if (string.IsNullOrWhiteSpace(rawBenchText))
                {
                    return Json(new { success = false, message = $"Không tìm thấy văn bản hồ sơ mẫu #{resumeId} trong kho dữ liệu PII v2." });
                }
                var (sanitizedBenchText, benchAudit) = CvIntegrityAndCascadeHelper.AuditAndSanitizePlainCvText(rawBenchText);
                cvIntegrity = benchAudit;
                cvTextForLlm = sanitizedBenchText;
            }

            // Xác định điểm định lượng ONNX (quantScore) phục vụ Confidence-Gated Hybrid Cascade
            int? effectiveQuantScore = quantScore ?? await ResolveQuantScoreBestEffortAsync(jobId, normalizedSource, resumeId);

            // Cắt đúng chiều dài phân phối huấn luyện QLoRA (CV <= 2800, JD <= 1800 ký tự khớp generate_ats_train_deepseek.py)
            if (cvTextForLlm.Length > 2800)
            {
                cvTextForLlm = cvTextForLlm.Substring(0, 2800);
            }

            string cleanDesc = StripHTML(job.Description ?? "");
            string cleanReq = StripHTML(job.Requirements ?? "");
            string jdPromptText = $"Vị trí: {job.Title}\nCông ty: {job.Company?.Name ?? "N/A"}\nMô tả: {cleanDesc}\nYêu cầu: {cleanReq}";
            if (jdPromptText.Length > 1800)
            {
                jdPromptText = jdPromptText.Substring(0, 1800);
            }

            // Kiểm tra bộ nhớ đệm đĩa bền vững theo (JobID, Source, ResumeID) + hash nội dung JD/CV (v3 Lá chắn + 100% tiếng Việt)
            string contentHash = ComputeContentHash($"v3_shield_vi|{cvTextForLlm}|{jdPromptText}");
            if (!forceRefresh)
            {
                var cachedPayload = TryLoadDeepVerifyCache(jobId, normalizedSource, resumeId, contentHash);
                if (cachedPayload != null)
                {
                    if (cachedPayload["interviewQuestions"] == null)
                    {
                        var cachedMatched = cachedPayload["matchedSkills"]?.Select(x => x?["skill"]?.ToString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)) ?? Enumerable.Empty<string>();
                        var cachedMissing = cachedPayload["missingSkills"]?.Select(x => x?.ToString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)) ?? Enumerable.Empty<string>();
                        cachedPayload["interviewQuestions"] = Newtonsoft.Json.Linq.JArray.FromObject(BuildFallbackInterviewQuestions(job.Title, cachedMatched, cachedMissing));
                    }
                    if (cachedPayload["cvIntegrity"] == null)
                    {
                        cachedPayload["cvIntegrity"] = Newtonsoft.Json.Linq.JObject.FromObject(cvIntegrity);
                    }
                    int cachedDeepScore = (int?)cachedPayload["matchScore"] ?? 0;
                    string cachedModel = cachedPayload["telemetry"]?["modelUsed"]?.ToString() ?? "Ollama Local";
                    if (cachedPayload["cascade"] == null || effectiveQuantScore.HasValue)
                    {
                        cachedPayload["cascade"] = Newtonsoft.Json.Linq.JObject.FromObject(
                            CvIntegrityAndCascadeHelper.EvaluateCascadeDecision(effectiveQuantScore, cachedDeepScore, cachedModel));
                    }
                    cachedPayload["fromCache"] = true;
                    return Content(cachedPayload.ToString(Formatting.None), "application/json");
                }
            }

            // Chỉ kiểm tra & trừ Quota AI khi thực sự cần suy luận mới (Cache MISS hoặc bấm Thẩm định lại)
            var quota = await _aiQuotaService.CheckQuotaAsync(CurrentUserId, User);
            if (!quota.Allowed)
            {
                return StatusCode(429, new { success = false, message = quota.Message });
            }

            // Đồng bộ 100% SYSTEM_PROMPT_ATS & build_user_prompt (CV trước, JD sau) kèm quy tắc 100% tiếng Việt
            const string atsSystemPrompt = @"Bạn là hệ thống đánh giá mức độ phù hợp hồ sơ ATS (Applicant Tracking System) chuẩn khoa học của SmartCV.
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
   - Trường `skill` PHẢI là TÊN KỸ NĂNG NGẮN GỌN xuất hiện NGUYÊN VĂN trong CV (giữ đúng ngôn ngữ gốc như trong CV, vd: CV ghi ""English""/""communication""/""Git""/""SQL""/""JavaScript"" thì điền đúng ""English""/""communication""/""Git""/""SQL""/""JavaScript""; KHÔNG dịch ngược Anh↔Việt, KHÔNG gộp 2 kỹ năng bằng dấu ""/"", KHÔNG thêm ngoặc chú thích như ""(cơ bản)"", và KHÔNG suy diễn kỹ năng không có chữ trong CV như suy ""hệ điều hành"" -> ""Linux"" hay ""website"" -> ""RESTful API"").
   - Nếu CV thật sự không có kỹ năng nào xuất hiện rõ ràng khớp JD, hãy để `""matched_skills"": []` thay vì gán ghép.
4. `recommendation` chỉ được nhận 1 trong 3 giá trị: ""Strong Fit"" (>=75), ""Potential Fit"" (45-74), ""Weak Fit"" (<45).
5. NGÔN NGỮ BẮT BUỘC: Toàn bộ nhận xét trong `strengths` và `gaps_and_suggestions` PHẢI viết 100% bằng TIẾNG VIỆT tự nhiên, rõ ràng, ngay cả khi CV hoặc JD viết bằng tiếng Anh (chỉ giữ nguyên thuật ngữ/tên công nghệ chuyên ngành và chuỗi trích dẫn nguyên văn `evidence_quote` từ CV).

Định dạng JSON bắt buộc (chấm từng tiêu chí trong sub_scores TRƯỚC rồi cộng tổng vào match_score; các con số bên dưới chỉ là minh họa kiểu số nguyên, PHẢI tự chấm lại theo CV/JD thực tế):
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
  ""strengths"": [""Điểm mạnh bám sát bằng chứng trong CV (100% tiếng Việt)""],
  ""gaps_and_suggestions"": [""Điểm thiếu hụt và gợi ý cải thiện cụ thể (100% tiếng Việt)""],
  ""recommendation"": ""Strong Fit | Potential Fit | Weak Fit""
}";

            string userPrompt = "Hãy đánh giá cặp CV và JD dưới đây và trả về đúng JSON Schema yêu cầu.\n\n"
                + $"=== HỒ SƠ ỨNG VIÊN (CV ĐÃ ẨN DANH PII) ===\n{cvTextForLlm}\n\n"
                + $"=== TIN TUYỂN DỤNG (JD) ===\n{jdPromptText}";

            try
            {
                string rawLlmResponse = string.Empty;
                string modelUsed = string.Empty;
                long latencyMs = 0;
                bool isFineTunedQlora = false;
                string privacyMode = "Zero-Data-Egress (100% Local AI)";
                string providerLogName = string.Empty;

                // Riêng SmartMatch Vòng 3 luôn cố định ưu tiên model QLoRA tự huấn luyện smartcv-ats-3b trên Ollama Local ($0)
                // để tránh tốn chi phí API dù Tier Pro chọn hãng trả phí; chỉ dự phòng sang Groq API khi Ollama lỗi và công tắc tổng đang bật.
                bool cloudFallbackEnabled = await _aiService.IsCloudFallbackEnabledAsync();

                try
                {
                    var genResult = await _ollamaService.GenerateJsonWithPreferredModelAsync(
                        new[] { "smartcv-ats-3b", "qwen2.5:3b" },
                        userPrompt,
                        systemInstruction: atsSystemPrompt,
                        temperature: 0.1,
                        timeoutSeconds: 95);

                    rawLlmResponse = genResult.RawResponse;
                    modelUsed = genResult.ModelUsed;
                    latencyMs = genResult.LatencyMs;
                    isFineTunedQlora = modelUsed.StartsWith("smartcv-ats-3b", StringComparison.OrdinalIgnoreCase);
                    providerLogName = $"Ollama Local ({modelUsed})";
                }
                catch (Exception ollamaEx)
                {
                    if (!cloudFallbackEnabled)
                    {
                        throw new InvalidOperationException($"Ollama Local (smartcv-ats-3b) gặp sự cố ({ollamaEx.Message}) và công tắc Dự phòng Cloud AI đang tắt.");
                    }

                    // Dự phòng sang Groq API ($0 Free Tier) khi Ollama lỗi (CV đã ẩn danh PII sẵn + vẫn hậu kiểm AtsGroundingService)
                    Console.WriteLine($"[SmartMatch DeepVerify] Ollama không khả dụng ({ollamaEx.Message}) → Dự phòng Groq API...");
                    var cloudRes = await _aiService.GenerateContentWithMetadataAsync(
                        prompt: userPrompt,
                        isPro: true,
                        systemInstruction: atsSystemPrompt,
                        temperature: 0.1,
                        responseJson: true,
                        preferGroqFallback: true,
                        allowCloudFallbackOverride: true);

                    if (cloudRes.IsError || string.IsNullOrWhiteSpace(cloudRes.Content))
                    {
                        throw new InvalidOperationException($"Ollama Local lỗi ({ollamaEx.Message}) và Groq API dự phòng cũng thất bại ({cloudRes.Content}).");
                    }

                    rawLlmResponse = cloudRes.Content;
                    modelUsed = cloudRes.ModelId;
                    latencyMs = cloudRes.LatencyMs;
                    isFineTunedQlora = false;
                    privacyMode = $"PII-Anonymized + {cloudRes.ProviderLabel}";
                    providerLogName = cloudRes.ProviderLabel;
                }

                var verified = _atsGroundingService.ValidateAndVerify(rawLlmResponse, cvTextForLlm);
                if (!verified.Success)
                {
                    return Json(new
                    {
                        success = false,
                        message = verified.ErrorMessage ?? "Không thể hậu kiểm kết quả từ mô hình AI."
                    });
                }

                await _aiQuotaService.RecordUsageAsync(
                    CurrentUserId,
                    "deep_ats_qlora_verify",
                    $"Job #{jobId} | Resume #{resumeId} | Source: {normalizedSource}",
                    $"Model: {modelUsed} | Score: {verified.MatchScore} | Grounding: {verified.GroundingSummary.GroundingRatePct}% | Latency: {latencyMs}ms",
                    0,
                    providerLogName);

                var cascadeDecision = CvIntegrityAndCascadeHelper.EvaluateCascadeDecision(
                    effectiveQuantScore,
                    verified.MatchScore,
                    providerLogName);

                var responsePayload = new
                {
                    success = true,
                    fromCache = false,
                    cachedAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm"),
                    contentHash = contentHash,
                    candidateName = candidateLabel,
                    jobTitle = job.Title,
                    source = normalizedSource,
                    matchScore = verified.MatchScore,
                    recommendation = verified.Recommendation,
                    cvIntegrity = cvIntegrity,
                    cascade = cascadeDecision,
                    subScores = new
                    {
                        hardSkills40 = verified.SubScores.HardSkills40,
                        experienceProjects30 = verified.SubScores.ExperienceProjects30,
                        roleSeniorityFit20 = verified.SubScores.RoleSeniorityFit20,
                        presentationEvidence10 = verified.SubScores.PresentationEvidence10,
                        computedTotal = verified.SubScores.ComputedTotal
                    },
                    matchedSkills = verified.MatchedSkills.Select(s => new
                    {
                        skill = s.Skill,
                        evidenceQuote = s.EvidenceQuote,
                        isQuoteVerified = s.IsQuoteVerified,
                        isSkillVerified = s.IsSkillVerified,
                        isFullyGrounded = s.IsFullyGrounded
                    }).ToList(),
                    missingSkills = verified.MissingSkills,
                    strengths = verified.Strengths,
                    gapsAndSuggestions = verified.GapsAndSuggestions,
                    interviewQuestions = BuildFallbackInterviewQuestions(
                        job.Title,
                        verified.MatchedSkills.Select(s => s.Skill),
                        verified.MissingSkills),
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
                    telemetry = new
                    {
                        modelUsed = modelUsed,
                        isFineTunedQlora = isFineTunedQlora,
                        latencyMs = latencyMs,
                        privacyMode = privacyMode,
                        estimatedApiCostUsd = 0
                    }
                };

                // Lưu kết quả Vòng 3 vào cache đĩa atomic để lần sau mở tức thì không phải chạy lại từ đầu
                SaveDeepVerifyCache(jobId, normalizedSource, resumeId, responsePayload);

                return Json(responsePayload);
            }
            catch (InvalidOperationException aiEx)
            {
                return Json(new
                {
                    success = false,
                    message = aiEx.Message
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = AppRuntimeHelper.FormatClientError(
                        "Không thể hoàn tất thẩm định AI. Hãy kiểm tra cấu hình tại /Admin/GeminiConfig.",
                        ex,
                        "SmartMatch.DeepVerifyCandidate")
                });
            }
        }

        /// <summary>
        /// Quét best-effort tệp PDF CV tải lên (nếu nằm trong wwwroot) bằng Lá chắn CV PDF Python
        /// để phát hiện chữ trắng nền trắng, font &lt; 2.8pt, ngoài trang và Prompt Injection.
        /// </summary>
        private async Task<(string? CleanText, CvIntegrityAuditDto? Integrity)> AuditUploadedResumePdfBestEffortAsync(string? fileUploadUrl)
        {
            if (_cvParsingService == null || string.IsNullOrWhiteSpace(fileUploadUrl))
                return (null, null);

            string trimmed = fileUploadUrl.Trim();
            if (!trimmed.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                return (null, null);

            if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return (null, null);

            try
            {
                string wwwroot = Path.GetFullPath(Path.Combine(AppRuntimeHelper.ContentRootPath, "wwwroot"));
                string relPath = trimmed.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
                string fullPath = Path.GetFullPath(Path.Combine(wwwroot, relPath));
                if (!fullPath.StartsWith(wwwroot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    return (null, null);
                if (!System.IO.File.Exists(fullPath))
                    return (null, null);

                await using var stream = System.IO.File.OpenRead(fullPath);
                var parsed = await _cvParsingService.ExtractRawTextWithIntegrityFromPdfAsync(stream, Path.GetFileName(fullPath));
                if (parsed.Success)
                {
                    return (parsed.RawText, parsed.Integrity);
                }
            }
            catch
            {
                // Best-effort: giữ luồng chính không gián đoạn nếu Python tạm bận
            }

            return (null, null);
        }

        /// <summary>
        /// Tra nhanh điểm định lượng ONNX (Vòng 2) từ tệp cache SmartMatch hoặc bảng CVMatchResults
        /// phục vụ đối chiếu Confidence-Gated Hybrid Cascade (&gt; 22đ -&gt; disagreement_verify_v2).
        /// </summary>
        private async Task<int?> ResolveQuantScoreBestEffortAsync(int jobId, string normalizedSource, int resumeId)
        {
            try
            {
                string cachePath = ResolveExistingCachePath(jobId, normalizedSource);
                if (!string.IsNullOrEmpty(cachePath) && System.IO.File.Exists(cachePath))
                {
                    string jsonStr = await System.IO.File.ReadAllTextAsync(cachePath);
                    var jo = Newtonsoft.Json.Linq.JObject.Parse(jsonStr);
                    if (jo["candidates"] is Newtonsoft.Json.Linq.JArray arr)
                    {
                        foreach (var item in arr)
                        {
                            if ((int?)item["resumeId"] == resumeId && item["matchScore"] != null)
                            {
                                double? rawScore = (double?)item["matchScore"];
                                if (rawScore.HasValue) return (int)Math.Round(rawScore.Value);
                            }
                        }
                    }
                }
            }
            catch { }

            if (normalizedSource == "live")
            {
                try
                {
                    var dbScore = await _context.CVMatchResults
                        .AsNoTracking()
                        .Where(m => m.JobID == jobId && m.ResumeID == resumeId)
                        .Select(m => (int?)m.MatchScore)
                        .FirstOrDefaultAsync();
                    if (dbScore.HasValue) return dbScore.Value;
                }
                catch { }
            }

            return null;
        }

        // Sinh 3 câu hỏi phỏng vấn thực chiến xoay quanh kỹ năng khớp, khoảng trống CV và tình huống xử lý lỗi
        private static List<string> BuildFallbackInterviewQuestions(
            string? jobTitle,
            IEnumerable<string> matchedSkills,
            IEnumerable<string> missingSkills)
        {
            string role = string.IsNullOrWhiteSpace(jobTitle) ? "vị trí ứng tuyển" : jobTitle.Trim();
            var matched = matchedSkills.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToList();
            var missing = missingSkills.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToList();

            string q1 = matched.Count > 0
                ? $"Bạn đã áp dụng {string.Join(", ", matched)} trong dự án thực tế nào? Hãy trình bày quyết định thiết kế kỹ thuật chính và kết quả đo được."
                : $"Trong các dự án đã làm gần đây, phần nào bạn tự tin nhất liên quan trực tiếp đến vị trí {role}?";

            string q2 = missing.Count > 0
                ? $"Tin tuyển dụng {role} yêu cầu {string.Join(", ", missing)} nhưng CV chưa thể hiện rõ — bạn từng tiếp cận mảng này ở mức độ nào và kế hoạch bắt nhịp trong 2 tuần đầu ra sao?"
                : $"Với yêu cầu chuyên sâu của vị trí {role}, đâu là điểm kỹ thuật bạn cho rằng mình cần tối ưu thêm khi vào làm chính thức?";

            string q3 = $"Hãy mô tả một sự cố hoặc bài toán hiệu năng/lỗi khó nhất bạn từng trực tiếp xử lý khi làm {role}: bạn đã khoanh vùng nguyên nhân gốc rễ và kiểm chứng lại như thế nào?";

            return new List<string> { q1, q2, q3 };
        }

        // Cache bộ nhớ cho danh sách file PDF trong CV_Vector_Index.json để truy xuất cực nhanh
        private static Dictionary<int, string>? _pdfFilenameCache = null;
        private static readonly object _pdfCacheLock = new object();

        /// <summary>
        /// API: Xem tệp hồ sơ PDF gốc của ứng viên từ bộ dữ liệu benchmark (Blind Hiring)
        /// </summary>
        [HttpGet]
        public IActionResult ViewCandidatePdf(int id)
        {
            var isProClaim = User.FindFirst("IsPro")?.Value;
            bool isPro = (isProClaim == "True") || User.IsInRole("Admin");
            if (!isPro)
            {
                return Forbid();
            }

            string filename = GetCandidatePdfFilename(id);
            if (string.IsNullOrEmpty(filename))
            {
                return NotFound($"Không tìm thấy tệp hồ sơ ứng viên #{id} trong chỉ mục hệ thống.");
            }

            string pdfPath = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "Raw_PDFs", filename);
            if (!System.IO.File.Exists(pdfPath))
            {
                return NotFound($"Tệp PDF gốc không tồn tại trên hệ thống lưu trữ: {filename}");
            }

            // Mở file PDF trực tiếp trên trình duyệt (inline preview)
            Response.Headers.Append("Content-Disposition", $"inline; filename=\"Candidate_{id}.pdf\"");
            return PhysicalFile(pdfPath, "application/pdf");
        }

        /// <summary>
        /// API: Phân tích 2-Stage Hybrid Matching Engine (BIZ-01):
        /// - source = "live" (mặc định): Quét CV công khai thật từ DB (Resumes + CVEmbeddings)
        ///   kèm CV ứng viên đã nộp vào chính Job đó.
        /// - source = "benchmark": Quét tập mẫu 3.320 CV tĩnh phục vụ demo / bảo vệ NCKH.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AnalyzeJob(int jobId, string source = "live")
        {
            var isProClaim = User.FindFirst("IsPro")?.Value;
            bool isPro = (isProClaim == "True") || User.IsInRole("Admin");
            if (!isPro)
            {
                return Json(new { success = false, message = "Vui lòng nâng cấp tài khoản Pro để sử dụng tính năng Smart Match." });
            }

            var job = await _context.Jobs.Include(j => j.Company).FirstOrDefaultAsync(j => j.JobID == jobId);
            if (job == null)
                return Json(new { success = false, message = "Không tìm thấy tin tuyển dụng." });

            if (User.IsInRole("Recruiter"))
            {
                var companyIdClaim = User.FindFirst("CompanyID")?.Value;
                if (companyIdClaim == null || !int.TryParse(companyIdClaim, out int cid) || job.CompanyID != cid)
                    return Json(new { success = false, message = "Bạn không có quyền phân tích tin này." });
            }

            string normalizedSource = NormalizeSource(source);

            // Chuẩn bị thông tin JD
            string cleanDesc = StripHTML(job.Description ?? "");
            string cleanReq = StripHTML(job.Requirements ?? "");
            string jdText = $"Vị trí: {job.Title}\nCông ty: {job.Company?.Name ?? "N/A"}\nMô tả: {cleanDesc}\nYêu cầu: {cleanReq}\nMức lương: {job.Salary ?? "Thỏa thuận"}";

            // Trích xuất tự động kỹ năng, cấp bậc và số năm kinh nghiệm từ JD
            var (hardSkills, expYears, level) = ExtractJobMetadata(job.Title, cleanDesc, cleanReq);

            var configData = await _context.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync();
            var pythonBaseUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config);
            int finalTopK = (configData?.TopCandidatesCount >= 10) ? configData.TopCandidatesCount : 10;

            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(45);
                PythonAiAuthHelper.ApplyInternalApiKey(client, _config);
                {

                    HybridMatchResponse? matchResponse;
                    Dictionary<int, Resume> liveResumeLookup = new();
                    Dictionary<int, int> appliedResumeToAppId = new();

                    if (normalizedSource == "live")
                    {
                        // Lấy danh sách ứng viên đã nộp đơn vào chính Job này (được phép quét kể cả khi CV để riêng tư)
                        var jobApps = await _context.Applications
                            .AsNoTracking()
                            .Where(a => a.JobID == jobId)
                            .Select(a => new { a.ResumeID, a.ApplicationID })
                            .ToListAsync();

                        foreach (var a in jobApps)
                        {
                            if (!appliedResumeToAppId.ContainsKey(a.ResumeID))
                                appliedResumeToAppId[a.ResumeID] = a.ApplicationID;
                        }

                        var appliedIds = appliedResumeToAppId.Keys.ToList();

                        // Quét CV công khai thật (không phải bản nháp) + CV đã ứng tuyển vào Job này
                        var dbResumes = await _context.Resumes
                            .AsNoTracking()
                            .Include(r => r.User)
                            .Include(r => r.ResumeSections)
                            .Where(r => (r.IsPublic && !r.IsDraft) || appliedIds.Contains(r.ResumeID))
                            .ToListAsync();

                        var resumeIds = dbResumes.Select(r => r.ResumeID).ToList();

                        // Nạp danh sách kỹ năng theo ResumeID từ bảng trung gian ResumeSkills
                        var skillMap = await _context.ResumeSkills
                            .AsNoTracking()
                            .Include(rs => rs.Skill)
                            .Where(rs => resumeIds.Contains(rs.ResumeID))
                            .GroupBy(rs => rs.ResumeID)
                            .ToDictionaryAsync(
                                g => g.Key,
                                g => g.Select(x => x.Skill?.SkillName).Where(n => !string.IsNullOrWhiteSpace(n)).Cast<string>().Distinct().ToList());

                        var existingEmbeddings = await _context.CVEmbeddings
                            .AsNoTracking()
                            .Where(e => resumeIds.Contains(e.ResumeID))
                            .ToDictionaryAsync(e => e.ResumeID, e => e);

                        var liveItems = new List<object>();
                        foreach (var r in dbResumes)
                        {
                            skillMap.TryGetValue(r.ResumeID, out var rSkills);
                            string cleanText = BuildCleanResumeText(r, rSkills);
                            if (string.IsNullOrWhiteSpace(cleanText) || cleanText.Length < 10)
                                continue;

                            List<float>? cachedVec = null;
                            if (existingEmbeddings.TryGetValue(r.ResumeID, out var emb) &&
                                emb.UpdatedAt >= r.UpdatedAt &&
                                !string.IsNullOrWhiteSpace(emb.VectorJson))
                            {
                                try
                                {
                                    var parsed = JsonConvert.DeserializeObject<List<float>>(emb.VectorJson);
                                    if (parsed != null && parsed.Count > 0)
                                        cachedVec = parsed;
                                }
                                catch { /* Bỏ qua vector lỗi để FastAPI tự sinh lại */ }
                            }

                            liveResumeLookup[r.ResumeID] = r;
                            liveItems.Add(new
                            {
                                id = r.ResumeID,
                                raw_text = cleanText,
                                embedding = cachedVec
                            });
                        }

                        if (!liveItems.Any())
                        {
                            return Json(new
                            {
                                success = false,
                                source = "live",
                                message = "Hiện chưa có CV công khai hoặc đơn ứng tuyển nào có nội dung trong hệ thống. Bạn có thể chuyển sang 'Kho mẫu 3.320 CV' để xem bản demo."
                            });
                        }

                        Console.WriteLine($"[SmartMatch Live] Bắt đầu phân tích Job #{jobId} ({job.Title}) với {liveItems.Count} CV người dùng thật...");

                        var livePayload = new
                        {
                            jd_text = jdText,
                            hard_skills = hardSkills,
                            experience_years_required = expYears,
                            level = level,
                            title = job.Title,
                            filter_top_k = 25,
                            final_top_k = finalTopK,
                            candidates = liveItems
                        };

                        var response = await client.PostAsJsonAsync($"{pythonBaseUrl}/api/match/hybrid-match-live", livePayload);
                        if (!response.IsSuccessStatusCode)
                        {
                            string errText = await response.Content.ReadAsStringAsync();
                            Console.WriteLine($"[SmartMatch Live Error] Python AI trả về mã lỗi {response.StatusCode}: {errText}");
                            return Json(new { success = false, message = "Dịch vụ Python AI phản hồi không thành công. Kiểm tra lại server Python cổng 8000." });
                        }

                        string rawJson = await response.Content.ReadAsStringAsync();
                        matchResponse = JsonConvert.DeserializeObject<HybridMatchResponse>(rawJson);

                        // Lưu cache lại các vector mới được FastAPI sinh on-demand vào bảng CVEmbeddings
                        if (matchResponse?.generated_embeddings != null && matchResponse.generated_embeddings.Any())
                        {
                            await UpsertResumeEmbeddingsAsync(matchResponse.generated_embeddings);
                        }
                    }
                    else
                    {
                        Console.WriteLine($"[SmartMatch Benchmark] Bắt đầu phân tích Job #{jobId} ({job.Title}) với Kho mẫu 3.320 CVs...");

                        var hybridPayload = new
                        {
                            jd_text = jdText,
                            hard_skills = hardSkills,
                            experience_years_required = expYears,
                            level = level,
                            title = job.Title,
                            filter_top_k = 25,
                            final_top_k = finalTopK
                        };

                        var response = await client.PostAsJsonAsync($"{pythonBaseUrl}/api/match/hybrid-match", hybridPayload);
                        if (!response.IsSuccessStatusCode)
                        {
                            string errText = await response.Content.ReadAsStringAsync();
                            Console.WriteLine($"[SmartMatch Error] Python AI trả về mã lỗi {response.StatusCode}: {errText}");
                            return Json(new { success = false, message = "Dịch vụ Python AI phản hồi không thành công. Kiểm tra lại server Python cổng 8000." });
                        }

                        string rawJson = await response.Content.ReadAsStringAsync();
                        matchResponse = JsonConvert.DeserializeObject<HybridMatchResponse>(rawJson);
                    }

                    if (matchResponse == null || matchResponse.top_candidates == null || !matchResponse.top_candidates.Any())
                    {
                        return Json(new { success = false, source = normalizedSource, message = "Không tìm thấy ứng viên phù hợp trong cơ sở dữ liệu." });
                    }

                    int recruiterId = CurrentUserId;
                    var savedResumeIds = await _context.SavedCandidates
                        .Where(s => s.RecruiterId == recruiterId)
                        .Select(s => s.ResumeId)
                        .ToListAsync();

                    var savedBenchmarkIds = GetSavedBenchmarkIds(recruiterId);
                    var allSavedIds = new HashSet<int>(savedResumeIds);
                    allSavedIds.UnionWith(savedBenchmarkIds);

                    // Chuẩn hóa danh sách kết quả gửi về UI (phân biệt rõ ứng viên thật vs kho mẫu)
                    var candidates = matchResponse.top_candidates.Select((c, idx) =>
                    {
                        float detectedYears = 0;
                        if (!string.IsNullOrEmpty(c.experience_eval))
                        {
                            var m = Regex.Match(c.experience_eval, @"(\d+(?:\.\d+)?)");
                            if (m.Success) float.TryParse(m.Groups[1].Value, out detectedYears);
                        }

                        var strengthList = !string.IsNullOrWhiteSpace(c.strengths)
                            ? c.strengths.Split(new[] { "; ", ";" }, StringSplitOptions.RemoveEmptyEntries).ToList()
                            : new List<string>();

                        var suggestionList = !string.IsNullOrWhiteSpace(c.suggestions)
                            ? c.suggestions.Split(new[] { "; ", ";" }, StringSplitOptions.RemoveEmptyEntries).ToList()
                            : new List<string>();

                        bool isLive = normalizedSource == "live" && liveResumeLookup.TryGetValue(c.id, out _);
                        Resume? liveResume = isLive ? liveResumeLookup[c.id] : null;
                        bool isApplied = isLive && appliedResumeToAppId.TryGetValue(c.id, out int appId);
                        int? applicationId = isApplied ? appliedResumeToAppId[c.id] : null;

                        string displayName = isLive
                            ? (!string.IsNullOrWhiteSpace(liveResume?.User?.FullName) ? liveResume!.User!.FullName
                                : (!string.IsNullOrWhiteSpace(liveResume?.FullName) ? liveResume!.FullName! : $"Ứng viên #{c.id}"))
                            : $"Ứng viên #{c.id}";

                        string displayRole = isLive
                            ? (!string.IsNullOrWhiteSpace(liveResume?.JobTitle) ? liveResume!.JobTitle!
                                : (!string.IsNullOrWhiteSpace(liveResume?.Title) ? liveResume!.Title : job.Title))
                            : job.Title;

                        string? displayAvatar = isLive
                            ? (!string.IsNullOrWhiteSpace(liveResume?.AvatarUrl) ? liveResume!.AvatarUrl
                                : (!string.IsNullOrWhiteSpace(liveResume?.User?.AvatarUrl) ? liveResume!.User!.AvatarUrl : null))
                            : null;

                        string? viewCvUrl = null;
                        if (isLive && liveResume != null)
                        {
                            if (applicationId.HasValue)
                                viewCvUrl = $"/Jobs/PreviewCV?applicationId={applicationId.Value}";
                            else if (!string.IsNullOrWhiteSpace(liveResume.FileUploadUrl))
                                viewCvUrl = liveResume.FileUploadUrl;
                            else
                                viewCvUrl = $"/Talent/Details/{liveResume.UserID}";
                        }

                        return new
                        {
                            rank = idx + 1,
                            resumeId = c.id,
                            userId = liveResume?.UserID,
                            source = normalizedSource,
                            isApplied = isApplied,
                            applicationId = applicationId,
                            fullName = displayName,
                            jobTitle = displayRole,
                            avatarUrl = displayAvatar,
                            hasPdf = !isLive,
                            viewCvUrl = viewCvUrl,
                            matchScore = (int)Math.Round(c.ats_score),
                            semanticScore = Math.Round(c.semantic_score * 100, 1),
                            matchedSkills = c.matched_skills ?? new List<string>(),
                            missingSkills = c.missing_skills ?? new List<string>(),
                            provenSkills = c.proven_skills ?? new List<string>(),
                            unverifiedSkills = c.unverified_skills ?? new List<string>(),
                            knockoutPassed = c.knockout_passed,
                            seniorityFit = c.seniority_fit ?? "Phù hợp",
                            experienceYearsDetected = detectedYears,
                            experienceEval = c.experience_eval ?? "Phù hợp yêu cầu",
                            strengths = strengthList,
                            suggestions = suggestionList,
                            summary = c.summary ?? "Hồ sơ ứng viên được đánh giá qua công nghệ lọc ATS và mô hình ngôn ngữ ngữ nghĩa.",
                            recommendation = c.recommendation ?? "good_match",
                            isSaved = allSavedIds.Contains(c.id)
                        };
                    }).ToList();

                    // Ghi nhận AILog phục vụ thống kê & kiểm toán
                    try
                    {
                        var log = new AILog
                        {
                            UserID = CurrentUserId,
                            RequestType = normalizedSource == "live" ? "hybrid_smart_match_live" : "hybrid_smart_match",
                            InputText = $"Job #{jobId} ({job.Title}) | Source: {normalizedSource} | Exp: {expYears}y | Level: {level}",
                            OutputText = $"Quét: {matchResponse.total_scanned} CVs | Top: {candidates.Count} | Total Latency: {matchResponse.latency?.total_latency_ms}ms",
                            UsedTokens = 0,
                            ApiProvider = "Local MiniLM + ATS Scorer",
                            ModelName = "paraphrase-multilingual-MiniLM-L12-v2",
                            PromptTokens = 0,
                            CompletionTokens = 0,
                            LatencyMs = (int)(matchResponse.latency?.total_latency_ms ?? 0),
                            EstimatedCostUsd = 0m,
                            IsSuccess = true,
                            CreatedAt = DateTime.Now
                        };
                        _context.AILogs.Add(log);
                        await _context.SaveChangesAsync();
                    }
                    catch (Exception logEx)
                    {
                        Console.WriteLine($"[SmartMatch Log Error] {logEx.Message}");
                    }

                    // Lưu cache kết quả riêng theo (JobID, Source)
                    SaveJobMatchResultsCache(jobId, normalizedSource, job.Title, job.Company?.Name ?? "N/A", candidates, matchResponse.latency, matchResponse.total_scanned);

                    string sourceLabel = normalizedSource == "live" ? "CV người dùng thực tế" : "kho mẫu benchmark";
                    return Json(new
                    {
                        success = true,
                        source = normalizedSource,
                        message = $"Phân tích Hybrid AI hoàn tất: Đã quét {matchResponse.total_scanned:N0} {sourceLabel} và chọn lọc Top {candidates.Count} ứng viên phù hợp nhất.",
                        jobTitle = job.Title,
                        companyName = job.Company?.Name,
                        totalCandidates = candidates.Count,
                        totalScanned = matchResponse.total_scanned,
                        latency = matchResponse.latency,
                        avgScore = candidates.Any() ? Math.Round(candidates.Average(x => x.matchScore), 1) : 0,
                        candidates = candidates
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartMatch Exception] Lỗi kết nối dịch vụ Python AI: {ex.Message}");
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Không thể kết nối đến Dịch vụ Python AI.", ex, "SmartMatch.AnalyzeJob") });
            }
        }

        /// <summary>
        /// API: Lấy kết quả xếp hạng cho 1 Job (Ưu tiên đọc cache tệp JSON nhanh, fallback DB)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetResults(int jobId, string source = "live")
        {
            var isProClaim = User.FindFirst("IsPro")?.Value;
            bool isPro = (isProClaim == "True") || User.IsInRole("Admin");
            if (!isPro)
            {
                return Json(new { success = false, message = "Vui lòng nâng cấp tài khoản Pro để sử dụng tính năng Smart Match." });
            }

            // SEC-03: Kiểm tra quyền sở hữu Job theo CompanyID để chống IDOR giữa các Recruiter
            var targetJob = await _context.Jobs.FindAsync(jobId);
            if (targetJob == null)
            {
                return Json(new { success = false, message = "Không tìm thấy tin tuyển dụng." });
            }
            if (!User.IsInRole("Admin") && (!CurrentCompanyId.HasValue || targetJob.CompanyID != CurrentCompanyId.Value))
            {
                return StatusCode(403, new { success = false, message = "Bạn không có quyền xem kết quả Smart Match của tin tuyển dụng này." });
            }

            string normalizedSource = NormalizeSource(source);

            int recruiterId = CurrentUserId;
            var savedResumeIds = await _context.SavedCandidates
                .Where(s => s.RecruiterId == recruiterId)
                .Select(s => s.ResumeId)
                .ToListAsync();

            var savedBenchmarkIds = GetSavedBenchmarkIds(recruiterId);
            var allSavedIds = new HashSet<int>(savedResumeIds);
            allSavedIds.UnionWith(savedBenchmarkIds);

            // 1. Kiểm tra cache kết quả từ tệp JSON đệm theo (JobID, Source)
            string cachePath = ResolveExistingCachePath(jobId, normalizedSource);
            if (!string.IsNullOrEmpty(cachePath) && System.IO.File.Exists(cachePath))
            {
                try
                {
                    string jsonStr = await System.IO.File.ReadAllTextAsync(cachePath);
                    var cachedData = JsonConvert.DeserializeObject<dynamic>(jsonStr);
                    if (cachedData is not null && cachedData.candidates is not null)
                    {
                        foreach (var c in cachedData.candidates)
                        {
                            int resId = (int)(c.resumeId ?? 0);
                            c.isSaved = allSavedIds.Contains(resId);
                        }
                        cachedData.success = true;
                        cachedData.source = normalizedSource;

                        string cleanJson = JsonConvert.SerializeObject(cachedData);
                        return Content(cleanJson, "application/json");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SmartMatch Cache Read Error] {ex.Message}");
                }
            }

            // 2. Fallback: Chỉ đọc bảng CVMatchResults trong SQL Server cho chế độ live
            if (normalizedSource != "live")
                return Json(new { success = false, source = normalizedSource, message = "Chưa có kết quả phân tích Kho mẫu 3.320 CV cho tin tuyển dụng này. Nhấn 'Phân tích AI' để bắt đầu." });

            var results = await _context.CVMatchResults
                .Include(r => r.Resume)
                    .ThenInclude(r => r.User)
                .Include(r => r.Job)
                    .ThenInclude(j => j.Company)
                .Where(r => r.JobID == jobId)
                .OrderByDescending(r => r.MatchScore)
                .ToListAsync();

            if (!results.Any())
                return Json(new { success = false, message = "Chưa có kết quả phân tích cho tin tuyển dụng này." });

            var data = results.Select((r, index) => new
            {
                rank = index + 1,
                resumeId = r.ResumeID,
                userId = r.Resume?.UserID,
                fullName = r.Resume?.User?.FullName ?? r.Resume?.FullName ?? $"Ứng viên #{r.ResumeID}",
                jobTitle = r.Resume?.JobTitle ?? "Chưa rõ",
                avatarUrl = !string.IsNullOrWhiteSpace(r.Resume?.AvatarUrl) ? r.Resume.AvatarUrl
                           : (!string.IsNullOrWhiteSpace(r.Resume?.User?.AvatarUrl) ? r.Resume.User.AvatarUrl : null),
                hasPdf = false,
                matchScore = r.MatchScore,
                matchedSkills = SafeParseJsonArray(r.MatchedSkills),
                missingSkills = SafeParseJsonArray(r.MissingSkills),
                provenSkills = new List<string>(),
                unverifiedSkills = new List<string>(),
                seniorityFit = "Phù hợp",
                suggestions = SafeParseJsonArray(r.Suggestions),
                strengths = SafeParseJsonArray(r.Strengths),
                summary = r.Summary,
                recommendation = r.Recommendation,
                analyzedAt = r.AnalyzedAt.ToString("dd/MM/yyyy HH:mm"),
                isSaved = savedResumeIds.Contains(r.ResumeID)
            });

            var job = results.First().Job;

            return Json(new
            {
                success = true,
                jobTitle = job.Title,
                companyName = job.Company?.Name,
                totalCandidates = results.Count,
                totalScanned = results.Count,
                avgScore = Math.Round(results.Average(r => r.MatchScore), 1),
                candidates = data
            });
        }

        /// <summary>
        /// API POST: Lấy dữ liệu đối soát so sánh song song 2-3 ứng viên theo JobID từ kết quả cache đã xác thực
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GetComparisonCandidates([FromBody] CandidateComparisonRequest request)
        {
            if (request == null || request.ResumeIds == null)
            {
                return Json(new { success = false, message = "Dữ liệu yêu cầu không hợp lệ." });
            }

            var isProClaim = User.FindFirst("IsPro")?.Value;
            bool isPro = (isProClaim == "True") || User.IsInRole("Admin");
            if (!isPro)
            {
                return Json(new { success = false, message = "Vui lòng nâng cấp tài khoản Pro để sử dụng tính năng so sánh ứng viên." });
            }

            var distinctIds = request.ResumeIds.Distinct().ToList();
            if (distinctIds.Count < 2 || distinctIds.Count > 3)
            {
                return Json(new { success = false, message = "Chỉ được chọn so sánh từ 2 đến 3 ứng viên." });
            }

            // Kiểm tra quyền đối với Job
            var job = await _context.Jobs.Include(j => j.Company).FirstOrDefaultAsync(j => j.JobID == request.JobId);
            if (job == null)
            {
                return Json(new { success = false, message = "Không tìm thấy tin tuyển dụng." });
            }

            if (User.IsInRole("Recruiter"))
            {
                var companyIdClaim = User.FindFirst("CompanyID")?.Value;
                if (companyIdClaim == null || !int.TryParse(companyIdClaim, out int cid) || job.CompanyID != cid)
                {
                    return Json(new { success = false, message = "Bạn không có quyền xem dữ liệu của tin tuyển dụng này." });
                }
            }

            // 1. Kiểm tra cache tệp JSON theo nguồn dữ liệu (live | benchmark)
            string normalizedSource = NormalizeSource(request.Source);
            string cachePath = ResolveExistingCachePath(request.JobId, normalizedSource);
            if (!string.IsNullOrEmpty(cachePath) && System.IO.File.Exists(cachePath))
            {
                try
                {
                    string jsonStr = await System.IO.File.ReadAllTextAsync(cachePath);
                    var cachedData = JsonConvert.DeserializeObject<Newtonsoft.Json.Linq.JObject>(jsonStr);
                    var candidatesArray = cachedData?["candidates"] as Newtonsoft.Json.Linq.JArray;
                    if (candidatesArray != null)
                    {
                        var matchedList = new List<CandidateComparisonItemDto>();
                        foreach (var token in candidatesArray)
                        {
                            int resId = (int?)token["resumeId"] ?? 0;
                            if (distinctIds.Contains(resId))
                            {
                                var item = new CandidateComparisonItemDto
                                {
                                    Rank = (int?)token["rank"] ?? 0,
                                    ResumeId = resId,
                                    FullName = (string?)token["fullName"] ?? $"Ứng viên #{resId}",
                                    JobTitle = (string?)token["jobTitle"] ?? "Chưa rõ",
                                    AvatarUrl = (string?)token["avatarUrl"],
                                    MatchScore = (int?)token["matchScore"] ?? 0,
                                    SemanticScore = token["semanticScore"] != null ? (double?)token["semanticScore"] : null,
                                    MatchedSkills = token["matchedSkills"]?.ToObject<List<string>>() ?? new List<string>(),
                                    ProvenSkills = token["provenSkills"]?.ToObject<List<string>>() ?? new List<string>(),
                                    MissingSkills = token["missingSkills"]?.ToObject<List<string>>() ?? new List<string>(),
                                    UnverifiedSkills = token["unverifiedSkills"]?.ToObject<List<string>>() ?? new List<string>(),
                                    KnockoutPassed = (bool?)token["knockoutPassed"] ?? true,
                                    SeniorityFit = (string?)token["seniorityFit"] ?? "Phù hợp",
                                    ExperienceYearsDetected = (double?)token["experienceYearsDetected"] ?? 0.0,
                                    ExperienceEval = (string?)token["experienceEval"] ?? "Phù hợp yêu cầu",
                                    Strengths = token["strengths"]?.ToObject<List<string>>() ?? new List<string>(),
                                    Suggestions = token["suggestions"]?.ToObject<List<string>>() ?? new List<string>(),
                                    Summary = (string?)token["summary"] ?? "",
                                    Recommendation = (string?)token["recommendation"] ?? "good_match"
                                };
                                matchedList.Add(item);
                            }
                        }

                        if (matchedList.Count >= 2)
                        {
                            // Sắp xếp đúng theo thứ tự ID được chọn
                            matchedList = matchedList.OrderBy(c => distinctIds.IndexOf(c.ResumeId)).ToList();

                            return Json(new
                            {
                                success = true,
                                jobId = job.JobID,
                                jobTitle = job.Title,
                                companyName = job.Company?.Name ?? "N/A",
                                candidates = matchedList
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SmartMatch Comparison Cache Error] {ex.Message}");
                }
            }

            // 2. Fallback: Nếu không có trong cache, kiểm tra từ CSDL SQL Server (CVMatchResults)
            var dbCandidates = await _context.CVMatchResults
                .Include(r => r.Resume)
                    .ThenInclude(r => r.User)
                .Where(r => r.JobID == request.JobId && distinctIds.Contains(r.ResumeID))
                .ToListAsync();

            if (dbCandidates.Count >= 2)
            {
                var mappedList = dbCandidates
                    .OrderBy(r => distinctIds.IndexOf(r.ResumeID))
                    .Select((r, idx) => new CandidateComparisonItemDto
                    {
                        Rank = idx + 1,
                        ResumeId = r.ResumeID,
                        FullName = r.Resume?.User?.FullName ?? r.Resume?.FullName ?? $"Ứng viên #{r.ResumeID}",
                        JobTitle = r.Resume?.JobTitle ?? "Chưa rõ",
                        AvatarUrl = !string.IsNullOrWhiteSpace(r.Resume?.AvatarUrl) ? r.Resume.AvatarUrl
                                   : (!string.IsNullOrWhiteSpace(r.Resume?.User?.AvatarUrl) ? r.Resume.User.AvatarUrl : null),
                        MatchScore = r.MatchScore,
                        SemanticScore = null, // Giữ null nếu CSDL không lưu điểm ngữ nghĩa riêng, tránh gây hiểu nhầm
                        MatchedSkills = SafeParseJsonArray(r.MatchedSkills),
                        MissingSkills = SafeParseJsonArray(r.MissingSkills),
                        ProvenSkills = new List<string>(),
                        UnverifiedSkills = new List<string>(),
                        KnockoutPassed = true,
                        SeniorityFit = "Phù hợp",
                        ExperienceYearsDetected = 0.0,
                        ExperienceEval = "Dữ liệu CSDL",
                        Strengths = SafeParseJsonArray(r.Strengths),
                        Suggestions = SafeParseJsonArray(r.Suggestions),
                        Summary = r.Summary ?? "Hồ sơ ứng viên lưu trong cơ sở dữ liệu.",
                        Recommendation = r.Recommendation ?? "good_match"
                    }).ToList();

                return Json(new
                {
                    success = true,
                    jobId = job.JobID,
                    jobTitle = job.Title,
                    companyName = job.Company?.Name ?? "N/A",
                    candidates = mappedList
                });
            }

            return Json(new { success = false, message = "Không tìm thấy đủ hồ sơ ứng viên hợp lệ trong kết quả của tin tuyển dụng này." });
        }

        /// <summary>Lưu hoặc bỏ lưu ứng viên (Hỗ trợ cả ứng viên trong DB lẫn ứng viên Benchmark 3.320 CV)</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleSaveCandidate(int resumeId, string? fullName, string? jobTitle, int? matchScore)
        {
            int recruiterId = CurrentUserId;
            if (recruiterId <= 0)
            {
                return Json(new { success = false, message = "Bạn cần đăng nhập để lưu ứng viên." });
            }

            // 1. Kiểm tra xem ứng viên có thuộc bảng Resumes trong SQL Server hay không
            bool isDbResume = await _context.Resumes.AnyAsync(r => r.ResumeID == resumeId);
            if (isDbResume)
            {
                var existing = await _context.SavedCandidates
                    .FirstOrDefaultAsync(s => s.RecruiterId == recruiterId && s.ResumeId == resumeId);

                if (existing != null)
                {
                    _context.SavedCandidates.Remove(existing);
                    await _context.SaveChangesAsync();
                    return Json(new { success = true, saved = false, message = "Đã bỏ lưu ứng viên." });
                }
                else
                {
                    var saved = new SavedCandidate
                    {
                        RecruiterId = recruiterId,
                        ResumeId = resumeId,
                        SavedAt = DateTime.Now
                    };
                    _context.SavedCandidates.Add(saved);
                    await _context.SaveChangesAsync();
                    return Json(new { success = true, saved = true, message = "Đã lưu ứng viên vào danh sách tiềm năng." });
                }
            }
            else
            {
                // 2. Ứng viên thuộc bộ Benchmark ngoài DB -> Lưu vào file JSON an toàn
                ToggleBenchmarkCandidate(recruiterId, resumeId, fullName, jobTitle, matchScore, out bool isSaved);
                string msg = isSaved ? "Đã lưu ứng viên vào danh sách tiềm năng." : "Đã bỏ lưu ứng viên.";
                return Json(new { success = true, saved = isSaved, message = msg });
            }
        }

        // ===========================
        // PRIVATE HELPER METHODS
        // ===========================

        /// <summary>Trích xuất text từ JSON CV để gửi cho AI phân tích (Đã được tối ưu nén Token)</summary>
        private string ExtractCVText(Resume resume)
        {
            var sb = new StringBuilder();

            // Ứng dụng Blind Hiring (Tuyển dụng mù): Loại bỏ Tên, Thông tin liên hệ, chỉ giữ lại ID và Vị trí
            sb.AppendLine($"[Ứng viên ID: {resume.ResumeID}] | Vị trí: {resume.JobTitle ?? "N/A"}");

            // Parse JsonContent nếu có
            if (!string.IsNullOrEmpty(resume.JsonContent))
            {
                try
                {
                    dynamic? json = JsonConvert.DeserializeObject(resume.JsonContent);
                    if (json != null)
                    {
                        // 1. Kiểm tra nếu là CV tải lên từ file PDF đã được bóc tách và che PII
                        if (json.is_pdf_upload == true && json.clean_text != null)
                        {
                            string cleanText = json.clean_text.ToString();
                            sb.AppendLine("\n[Nội dung hồ sơ PDF]");
                            sb.AppendLine(cleanText);
                            return sb.ToString().Trim();
                        }

                        // 2. Trích xuất Tóm tắt mục tiêu từ general (Stage 0 Canonical)
                        if (json.general != null && json.general.summary != null)
                        {
                            string summaryText = StripHTML(json.general.summary.ToString());
                            if (!string.IsNullOrWhiteSpace(summaryText))
                            {
                                sb.AppendLine("\n[Tóm tắt mục tiêu nghề nghiệp]");
                                sb.AppendLine(summaryText);
                            }
                        }

                        // 3. Trích xuất sections từ JSON (Hỗ trợ cả Object Dictionary Stage 0 và Array Legacy)
                        bool hasExtractedSections = false;
                        if (json.sections != null)
                        {
                            var sectionsToken = (Newtonsoft.Json.Linq.JToken)json.sections;

                            // HÀM TIỆN ÍCH NỘI BỘ XỬ LÝ 1 SECTION
                            void ProcessSingleSection(string secType, string secTitle, Newtonsoft.Json.Linq.JToken? secItems, bool isVisible)
                            {
                                // BẢO MẬT QUYỀN RIÊNG TƯ: Tuyệt đối không trích xuất section bị ẩn
                                if (!isVisible) return;

                                string typeLower = secType.ToLowerInvariant();
                                if (typeLower == "hobbies" || typeLower == "references" ||
                                    typeLower == "activities" || typeLower == "additional" ||
                                    typeLower == "contact")
                                {
                                    return;
                                }

                                if (secItems == null || !secItems.Any()) return;

                                sb.AppendLine($"\n[{(string.IsNullOrWhiteSpace(secTitle) ? secType : secTitle)}]");
                                hasExtractedSections = true;

                                foreach (var item in secItems)
                                {
                                    var parts = new List<string>();

                                    // Thực thể chính (Công ty / Trường học / Dự án)
                                    var comp = item["company"] ?? item["school"] ?? item["institution"] ?? item["university"] ?? item["name"];
                                    if (comp != null) parts.Add(comp.ToString());

                                    // Vị trí / Ngành học / Bằng cấp
                                    var pos = item["position"] ?? item["role"] ?? item["title"];
                                    if (pos != null) parts.Add(pos.ToString());

                                    var maj = item["major"] ?? item["degree"];
                                    if (maj != null && (pos == null || maj.ToString() != pos.ToString())) parts.Add(maj.ToString());

                                    // Thời gian (period hoặc startDate-endDate hoặc time)
                                    string dateStr = "";
                                    var periodToken = item["period"] ?? item["time"] ?? item["duration"] ?? item["year"];
                                    if (periodToken != null)
                                    {
                                        dateStr = periodToken.ToString();
                                    }
                                    else if (item["startDate"] != null || item["endDate"] != null)
                                    {
                                        dateStr = $"{item["startDate"]}-{item["endDate"]}".Trim('-');
                                    }
                                    if (!string.IsNullOrWhiteSpace(dateStr)) parts.Add($"({dateStr})");

                                    // Công nghệ (nếu có)
                                    if (item["technologies"] != null) parts.Add($"Tech: {item["technologies"]}");

                                    // Mô tả (description hoặc desc)
                                    var descToken = item["description"] ?? item["desc"];
                                    if (descToken != null)
                                    {
                                        string desc = StripHTML(descToken.ToString());
                                        if (!string.IsNullOrWhiteSpace(desc)) parts.Add(desc);
                                    }

                                    if (parts.Any()) sb.AppendLine("- " + string.Join(" | ", parts));
                                }
                            }

                            // TRƯỜNG HỢP A: sections là JObject (Stage 0 Canonical: { "experience": {...}, "education": {...} })
                            if (sectionsToken is Newtonsoft.Json.Linq.JObject secObj)
                            {
                                foreach (var prop in secObj.Properties())
                                {
                                    var val = prop.Value;
                                    bool isVis = val["isVisible"] == null || (bool?)val["isVisible"] != false;
                                    string sType = val["type"]?.ToString() ?? prop.Name;
                                    string sTitle = val["title"]?.ToString() ?? sType;
                                    var items = val["items"];
                                    ProcessSingleSection(sType, sTitle, items, isVis);
                                }
                            }
                            // TRƯỜNG HỢP B: sections là JArray (Legacy Vue Builder Array)
                            else if (sectionsToken is Newtonsoft.Json.Linq.JArray secArr)
                            {
                                foreach (var section in secArr)
                                {
                                    bool isVis = section["isVisible"] == null || (bool?)section["isVisible"] != false;
                                    string sType = section["type"]?.ToString() ?? section["id"]?.ToString() ?? "";
                                    string sTitle = section["title"]?.ToString() ?? sType;
                                    var items = section["items"];
                                    ProcessSingleSection(sType, sTitle, items, isVis);
                                }
                            }
                        }

                        // 4. Fallback: Trích xuất từ projection root.work nếu sections chưa có dữ liệu
                        if (!hasExtractedSections && json.work != null)
                        {
                            var workArr = (Newtonsoft.Json.Linq.JArray)json.work;
                            if (workArr.Any())
                            {
                                sb.AppendLine("\n[Kinh nghiệm làm việc]");
                                foreach (var w in workArr)
                                {
                                    var parts = new List<string>();
                                    if (w["company"] is not null) parts.Add(w["company"]!.ToString());
                                    if (w["position"] is not null) parts.Add(w["position"]!.ToString());
                                    if (w["period"] is not null) parts.Add($"({w["period"]})");
                                    if (w["description"] is not null) parts.Add(StripHTML(w["description"]!.ToString()));
                                    if (parts.Any()) sb.AppendLine("- " + string.Join(" | ", parts));
                                }
                            }
                        }

                        // 5. Trích xuất skills nén trên 1 dòng (Hỗ trợ cả mảng chuỗi root.skills và mảng object)
                        if (json.skills != null)
                        {
                            var skillsList = new List<string>();
                            foreach (var skill in json.skills)
                            {
                                if (skill is Newtonsoft.Json.Linq.JValue val)
                                {
                                    skillsList.Add(val.ToString());
                                }
                                else
                                {
                                    string skillName = skill.name?.ToString() ?? skill.ToString();
                                    string level = skill.level?.ToString() ?? "";
                                    skillsList.Add($"{skillName}{(string.IsNullOrEmpty(level) ? "" : $"({level})")}");
                                }
                            }
                            if (skillsList.Any()) sb.AppendLine($"\n[Kỹ năng] {string.Join(", ", skillsList)}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SmartMatch] JSON parse error for Resume #{resume.ResumeID}: {ex.Message}");
                }
            }

            // Thêm skills từ User profile
            if (!string.IsNullOrEmpty(resume.User?.Skills))
                sb.AppendLine($"\n[Profile Skills] {resume.User.Skills}");

            return sb.ToString();
        }

        /// <summary>Tạo prompt phân tích so khớp CV với JD</summary>
        private string BuildMatchPrompt(string cvText, string jdText)
        {
            return $@"Bạn là Tech Recruiter AI cực kỳ khắt khe. Phân tích độ phù hợp của CV với Job Description (JD).

=== JD ===
{jdText}

=== CV ===
{cvText}

[LUẬT ĐÁNH GIÁ NGHIÊM NGẶT - BẮT BUỘC TUÂN THỦ]
1. KIỂM TRA CHỨC DANH (QUAN TRỌNG NHẤT): Nếu vị trí ứng viên không liên quan (VD: JD cần Backend, CV là Frontend/Security/BA), trừ điểm nặng, matchScore KHÔNG ĐƯỢC VƯỢT QUÁ 49.
2. NỀN TẢNG CỐT LÕI: Nếu CV thiếu các công nghệ lõi mà JD yêu cầu (VD: JD cần .NET, CV chỉ có Nodejs), matchScore KHÔNG ĐƯỢC VƯỢT QUÁ 49.
3. THANG ĐIỂM (matchScore): 
   - Dưới 30: Không phù hợp (Sai ngành, không có kỹ năng).
   - Từ 30 đến 49: Ít phù hợp (Thiếu nhiều kỹ năng cốt lõi).
   - Từ 50 đến 79: Phù hợp 1 phần (Đáp ứng cơ bản, còn thiếu vài kỹ năng).
   - Từ 80 đến 100: Phù hợp (Đáp ứng rất tốt yêu cầu).
4. TIẾT KIỆM TỪ NGỮ: Trả lời ngắn gọn nhất có thể để tiết kiệm token.

Output JSON thuần (KHÔNG markdown, KHÔNG text phụ):
{{
""matchScore"": <0-100, khắt khe>,
""matchedSkills"": [<các kỹ năng trùng khớp, tối đa 5>],
""missingSkills"": [<kỹ năng JD cần mà CV KHÔNG CÓ, tối đa 5>],
""strengths"": [<2 điểm mạnh cực kỳ ngắn gọn>],
""suggestions"": [<2 gợi ý CỤ THỂ để cải thiện CV>],
""summary"": ""<Nhận xét tổng quan tối đa 2 câu sắc bén>"",
""recommendation"": ""<strong_match|good_match|partial_match|weak_match>""
}}";
        }

        /// <summary>Xóa toàn bộ thẻ HTML và khoảng trắng thừa để tiết kiệm Token</summary>
        private string StripHTML(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            // Xóa thẻ HTML
            var stripped = Regex.Replace(input, "<.*?>", string.Empty);
            // Chuẩn hóa khoảng trắng thừa thành 1 dấu cách
            stripped = Regex.Replace(stripped, @"\s+", " ");
            // Giới hạn độ dài tối đa 1 phần văn bản để chống tràn token (VD: max 3000 ký tự)
            if (stripped.Length > 3000) stripped = stripped.Substring(0, 3000) + "...";
            return stripped.Trim();
        }

        /// <summary>Parse JSON từ kết quả AI trả về</summary>
        private MatchResultDto? ParseMatchResult(string aiResult)
        {
            try
            {
                // Tìm đoạn JSON hợp lệ bằng cách cắt từ '{' đến '}'
                int startIndex = aiResult.IndexOf('{');
                int endIndex = aiResult.LastIndexOf('}');
                
                if (startIndex < 0 || endIndex < startIndex)
                {
                    Console.WriteLine($"[SmartMatch] Không tìm thấy JSON trong phản hồi:\n{aiResult}");
                    return null;
                }

                string cleaned = aiResult.Substring(startIndex, endIndex - startIndex + 1);

                dynamic? json = JsonConvert.DeserializeObject(cleaned);
                if (json == null) return null;

                return new MatchResultDto
                {
                    MatchScore = Math.Clamp((int)(json.matchScore ?? 0), 0, 100),
                    MatchedSkills = json.matchedSkills != null ? JsonConvert.SerializeObject(json.matchedSkills) : "[]",
                    MissingSkills = json.missingSkills != null ? JsonConvert.SerializeObject(json.missingSkills) : "[]",
                    Suggestions = json.suggestions != null ? JsonConvert.SerializeObject(json.suggestions) : "[]",
                    Strengths = json.strengths != null ? JsonConvert.SerializeObject(json.strengths) : "[]",
                    Summary = json.summary?.ToString() ?? "",
                    Recommendation = json.recommendation?.ToString() ?? "partial_match"
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartMatch] JSON parse error: {ex.Message}\nRaw: {aiResult}");
                return null;
            }
        }

        /// <summary>An toàn parse JSON array string</summary>
        private List<string> SafeParseJsonArray(string? jsonArrayStr)
        {
            if (string.IsNullOrWhiteSpace(jsonArrayStr)) return new List<string>();
            try
            {
                return JsonConvert.DeserializeObject<List<string>>(jsonArrayStr) ?? new List<string>();
            }
            catch
            {
                return new List<string>();
            }
        }

        /// <summary>Tính toán độ tương đồng Cosine (Cosine Similarity) giữa 2 mảng vector</summary>
        private double CalculateCosineSimilarity(float[] vectorA, float[] vectorB)
        {
            if (vectorA == null || vectorB == null || vectorA.Length != vectorB.Length || vectorA.Length == 0)
                return 0;

            double dotProduct = 0;
            double normA = 0;
            double normB = 0;

            for (int i = 0; i < vectorA.Length; i++)
            {
                dotProduct += vectorA[i] * vectorB[i];
                normA += vectorA[i] * vectorA[i];
                normB += vectorB[i] * vectorB[i];
            }

            if (normA == 0 || normB == 0) return 0;
            return dotProduct / (Math.Sqrt(normA) * Math.Sqrt(normB));
        }

        private static string NormalizeSource(string? source)
        {
            return string.Equals(source?.Trim(), "benchmark", StringComparison.OrdinalIgnoreCase)
                ? "benchmark"
                : "live";
        }

        private static string GetJobMatchCachePath(int jobId, string source)
        {
            string cacheDir = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "JobMatchResults");
            return Path.Combine(cacheDir, $"{jobId}_{NormalizeSource(source)}.json");
        }

        private static string ResolveExistingCachePath(int jobId, string source)
        {
            string normalized = NormalizeSource(source);
            string primary = GetJobMatchCachePath(jobId, normalized);
            if (System.IO.File.Exists(primary)) return primary;

            // Tương thích ngược với tệp cache cũ {jobId}.json dành cho benchmark
            if (normalized == "benchmark")
            {
                string legacy = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "JobMatchResults", $"{jobId}.json");
                if (System.IO.File.Exists(legacy)) return legacy;
            }
            return string.Empty;
        }

        /// <summary>
        /// BIZ-01: Trích xuất nội dung văn bản sạch từ bản ghi Resume thật (Title, JobTitle, Sections, Skills, JsonContent).
        /// </summary>
        private string BuildCleanResumeText(Resume resume, List<string>? skillNames = null)
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(resume.FullName)) sb.AppendLine($"Họ tên: {resume.FullName}");
            if (!string.IsNullOrWhiteSpace(resume.JobTitle)) sb.AppendLine($"Vị trí ứng tuyển: {resume.JobTitle}");
            if (!string.IsNullOrWhiteSpace(resume.Title)) sb.AppendLine($"Tiêu đề CV: {resume.Title}");

            if (skillNames != null && skillNames.Any())
            {
                sb.AppendLine("Kỹ năng: " + string.Join(", ", skillNames));
            }

            if (resume.ResumeSections != null && resume.ResumeSections.Any())
            {
                foreach (var sec in resume.ResumeSections.OrderBy(s => s.SortOrder))
                {
                    if (string.IsNullOrWhiteSpace(sec.ContentJSON)) continue;
                    try
                    {
                        var secToken = Newtonsoft.Json.Linq.JToken.Parse(sec.ContentJSON);
                        var secParts = new List<string>();
                        ExtractTextFromJToken(secToken, secParts, 0);
                        if (secParts.Any())
                            sb.AppendLine($"{sec.SectionType}: {string.Join(" ", secParts.Distinct())}");
                    }
                    catch
                    {
                        string cleanContent = StripHTML(sec.ContentJSON);
                        if (!string.IsNullOrWhiteSpace(cleanContent))
                            sb.AppendLine($"{sec.SectionType}: {cleanContent}");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(resume.JsonContent))
            {
                try
                {
                    var token = Newtonsoft.Json.Linq.JToken.Parse(resume.JsonContent);
                    var jsonParts = new List<string>();
                    ExtractTextFromJToken(token, jsonParts, 0);
                    if (jsonParts.Any())
                        sb.AppendLine(string.Join("\n", jsonParts.Distinct()));
                }
                catch
                {
                    // Fallback nếu JsonContent chứa văn bản thô không phải JSON
                    string plain = StripHTML(resume.JsonContent);
                    if (!string.IsNullOrWhiteSpace(plain)) sb.AppendLine(plain);
                }
            }

            return Regex.Replace(sb.ToString(), @"[ \t]+", " ").Trim();
        }

        private static readonly HashSet<string> IgnoredResumeJsonKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "id", "key", "type", "editor", "schemaVersion", "template", "templateKey", "theme",
            "color", "backgroundColor", "textColor", "borderColor", "font", "fontFamily", "fontSize",
            "fontWeight", "textAlign", "lineHeight", "x", "y", "width", "height", "rotation", "opacity",
            "zIndex", "padding", "margin", "radius", "borderRadius", "avatar", "avatarUrl", "photo",
            "image", "imageUrl", "src", "icon", "layout", "style", "styles", "css", "className"
        };

        private void ExtractTextFromJToken(Newtonsoft.Json.Linq.JToken? token, List<string> output, int depth)
        {
            if (token == null || depth > 12 || output.Count > 400) return;

            switch (token.Type)
            {
                case Newtonsoft.Json.Linq.JTokenType.Object:
                    foreach (var prop in ((Newtonsoft.Json.Linq.JObject)token).Properties())
                    {
                        if (IgnoredResumeJsonKeys.Contains(prop.Name)) continue;
                        ExtractTextFromJToken(prop.Value, output, depth + 1);
                    }
                    break;
                case Newtonsoft.Json.Linq.JTokenType.Array:
                    foreach (var item in (Newtonsoft.Json.Linq.JArray)token)
                    {
                        ExtractTextFromJToken(item, output, depth + 1);
                    }
                    break;
                case Newtonsoft.Json.Linq.JTokenType.String:
                    var raw = (string?)token;
                    if (string.IsNullOrWhiteSpace(raw)) return;
                    if (raw.StartsWith("data:image", StringComparison.OrdinalIgnoreCase) ||
                        raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                        raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                        raw.StartsWith("#") && raw.Length <= 9)
                        return;
                    string clean = StripHTML(raw).Trim();
                    if (clean.Length >= 2) output.Add(clean);
                    break;
            }
        }

        /// <summary>
        /// Upsert các vector embedding mới sinh từ FastAPI vào bảng CVEmbeddings để tái sử dụng cho lần quét sau.
        /// </summary>
        private async Task UpsertResumeEmbeddingsAsync(List<GeneratedEmbeddingDto> generated)
        {
            try
            {
                var ids = generated.Select(g => g.id).Distinct().ToList();
                var existing = await _context.CVEmbeddings
                    .Where(e => ids.Contains(e.ResumeID))
                    .ToDictionaryAsync(e => e.ResumeID, e => e);

                foreach (var item in generated)
                {
                    if (item.vector == null || item.vector.Count == 0) continue;
                    string vecJson = JsonConvert.SerializeObject(item.vector);
                    if (existing.TryGetValue(item.id, out var entity))
                    {
                        entity.VectorJson = vecJson;
                        entity.UpdatedAt = DateTime.Now;
                    }
                    else
                    {
                        _context.CVEmbeddings.Add(new CVEmbedding
                        {
                            ResumeID = item.id,
                            VectorJson = vecJson,
                            UpdatedAt = DateTime.Now
                        });
                    }
                }
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartMatch Embedding Cache Warning] {ex.Message}");
            }
        }

        /// <summary>Lưu bộ nhớ đệm kết quả phân tích theo (JobID, Source) vào tệp JSON</summary>
        private void SaveJobMatchResultsCache(int jobId, string source, string jobTitle, string companyName, object candidates, LatencyDto? latency, int totalScanned)
        {
            try
            {
                string cacheDir = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "JobMatchResults");
                if (!Directory.Exists(cacheDir))
                {
                    Directory.CreateDirectory(cacheDir);
                }

                string normalizedSource = NormalizeSource(source);
                string cachePath = GetJobMatchCachePath(jobId, normalizedSource);
                var cachePayload = new
                {
                    success = true,
                    jobId = jobId,
                    source = normalizedSource,
                    jobTitle = jobTitle,
                    companyName = companyName,
                    totalScanned = totalScanned,
                    totalCandidates = ((System.Collections.IList)candidates).Count,
                    avgScore = ((System.Collections.IEnumerable)candidates).Cast<dynamic>().Any()
                        ? Math.Round(((System.Collections.IEnumerable)candidates).Cast<dynamic>().Average(x => (double)x.matchScore), 1) : 0,
                    latency = latency,
                    analyzedAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
                    candidates = candidates
                };

                string jsonStr = JsonConvert.SerializeObject(cachePayload, Formatting.Indented);
                // PERF-04: Ghi file cache atomic (tệp tạm -> File.Move) kết hợp khóa theo đường dẫn chống corrupt JSON
                var pathLock = _cacheWriteLocks.GetOrAdd(cachePath, _ => new object());
                lock (pathLock)
                {
                    string tempPath = $"{cachePath}.{Guid.NewGuid():N}.tmp";
                    System.IO.File.WriteAllText(tempPath, jsonStr, Encoding.UTF8);
                    System.IO.File.Move(tempPath, cachePath, overwrite: true);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartMatch Cache Save Error] {ex.Message}");
            }
        }

        /// <summary>Tính mã băm SHA-256 rút gọn của cặp nội dung JD|CV để vô hiệu hóa cache nếu hồ sơ/tin tuyển dụng thay đổi</summary>
        private static string ComputeContentHash(string input)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input ?? string.Empty));
            return Convert.ToHexString(bytes).Substring(0, 16);
        }

        private static string GetDeepVerifyCachePath(int jobId, string normalizedSource, int resumeId)
        {
            string cacheDir = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "JobMatchResults");
            if (!Directory.Exists(cacheDir))
            {
                Directory.CreateDirectory(cacheDir);
            }
            return Path.Combine(cacheDir, $"deep_job_{jobId}_{normalizedSource}_resume_{resumeId}.json");
        }

        private Newtonsoft.Json.Linq.JObject? TryLoadDeepVerifyCache(int jobId, string normalizedSource, int resumeId, string expectedHash)
        {
            try
            {
                string path = GetDeepVerifyCachePath(jobId, normalizedSource, resumeId);
                if (!System.IO.File.Exists(path)) return null;
                string json = System.IO.File.ReadAllText(path, Encoding.UTF8);
                var obj = Newtonsoft.Json.Linq.JObject.Parse(json);
                string savedHash = obj["contentHash"]?.ToString() ?? string.Empty;
                if (!string.Equals(savedHash, expectedHash, StringComparison.Ordinal))
                {
                    return null;
                }
                return obj;
            }
            catch
            {
                return null;
            }
        }

        private void SaveDeepVerifyCache(int jobId, string normalizedSource, int resumeId, object payload)
        {
            try
            {
                string path = GetDeepVerifyCachePath(jobId, normalizedSource, resumeId);
                string jsonStr = JsonConvert.SerializeObject(payload, Formatting.Indented);
                var pathLock = _cacheWriteLocks.GetOrAdd(path, _ => new object());
                lock (pathLock)
                {
                    string tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
                    System.IO.File.WriteAllText(tempPath, jsonStr, Encoding.UTF8);
                    System.IO.File.Move(tempPath, path, overwrite: true);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartMatch DeepVerify Cache Save Warning] {ex.Message}");
            }
        }

        /// <summary>Ẩn danh PII cho văn bản CV live (ưu tiên Python PII Sanitizer v2, fallback Regex nội bộ)</summary>
        private async Task<string> AnonymizeCvTextBestEffortAsync(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText)) return string.Empty;
            try
            {
                var pythonBaseUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config);
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(5);
                PythonAiAuthHelper.ApplyInternalApiKey(client, _config);
                var res = await client.PostAsJsonAsync($"{pythonBaseUrl.TrimEnd('/')}/api/pii/anonymize-text", new { text = rawText });
                if (res.IsSuccessStatusCode)
                {
                    string body = await res.Content.ReadAsStringAsync();
                    var jo = Newtonsoft.Json.Linq.JObject.Parse(body);
                    string? cleaned = jo["clean_text"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(cleaned))
                    {
                        return cleaned;
                    }
                }
            }
            catch
            {
                // Fallback sang ẩn danh Regex cục bộ nếu Python server chưa bật
            }

            string masked = Regex.Replace(rawText, @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}", "[EMAIL]");
            masked = Regex.Replace(masked, @"(?:\+84|0)(?:[\s.\-]?\d){8,10}", "[PHONE_NUMBER]");
            return masked;
        }

        /// <summary>Đọc văn bản CV đã ẩn danh PII của kho mẫu benchmark theo resumeId (ánh xạ 1-1 qua chỉ mục vector)</summary>
        private string GetBenchmarkCvText(int candidateId)
        {
            lock (_benchmarkCvTextLock)
            {
                if (_benchmarkCvTextCache == null)
                {
                    _benchmarkCvTextCache = new Dictionary<int, string>();
                    try
                    {
                        string v2Idx = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "nckh", "CV_Vector_Index_v2.json");
                        string v2Cvs = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "nckh", "Clean_CVs_PII_v2.json");
                        string v1Idx = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "CV_Vector_Index.json");
                        string v1Cvs = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "Clean_Anonymized_CVs.json");

                        bool useV2 = System.IO.File.Exists(v2Idx) && System.IO.File.Exists(v2Cvs);
                        string idxPath = useV2 ? v2Idx : v1Idx;
                        string cvsPath = useV2 ? v2Cvs : v1Cvs;

                        if (System.IO.File.Exists(idxPath) && System.IO.File.Exists(cvsPath))
                        {
                            var idxList = JsonConvert.DeserializeObject<List<IndexEntryDto>>(System.IO.File.ReadAllText(idxPath));
                            var cvArr = Newtonsoft.Json.Linq.JArray.Parse(System.IO.File.ReadAllText(cvsPath));
                            if (idxList != null)
                            {
                                int count = Math.Min(idxList.Count, cvArr.Count);
                                for (int i = 0; i < count; i++)
                                {
                                    string text = cvArr[i]?["raw_clean_text"]?.ToString() ?? string.Empty;
                                    if (!string.IsNullOrWhiteSpace(text))
                                    {
                                        _benchmarkCvTextCache[idxList[i].id] = text;
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[SmartMatch Benchmark CV Text Cache Error] {ex.Message}");
                    }
                }

                return _benchmarkCvTextCache.TryGetValue(candidateId, out var result) ? result : string.Empty;
            }
        }

        /// <summary>Ánh xạ ID ứng viên sang tên file PDF vật lý (ưu tiên chỉ mục PII v2, tự fallback về v1)</summary>
        private string GetCandidatePdfFilename(int candidateId)
        {
            lock (_pdfCacheLock)
            {
                if (_pdfFilenameCache == null)
                {
                    _pdfFilenameCache = new Dictionary<int, string>();
                    try
                    {
                        string v2IndexPath = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "nckh", "CV_Vector_Index_v2.json");
                        string v1IndexPath = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "CV_Vector_Index.json");
                        string indexPath = System.IO.File.Exists(v2IndexPath) ? v2IndexPath : v1IndexPath;
                        if (System.IO.File.Exists(indexPath))
                        {
                            string json = System.IO.File.ReadAllText(indexPath);
                            var indexList = JsonConvert.DeserializeObject<List<IndexEntryDto>>(json);
                            if (indexList != null)
                            {
                                foreach (var entry in indexList)
                                {
                                    if (!string.IsNullOrEmpty(entry.filename))
                                    {
                                        _pdfFilenameCache[entry.id] = entry.filename;
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[SmartMatch PDF Cache Error] {ex.Message}");
                    }
                }

                if (_pdfFilenameCache.TryGetValue(candidateId, out var filename))
                {
                    return filename;
                }
                return string.Empty;
            }
        }

        /// <summary>Trích xuất kỹ năng, số năm kinh nghiệm và cấp bậc từ JD</summary>
        private (List<string> hardSkills, float expYears, string level) ExtractJobMetadata(string title, string desc, string req)
        {
            string fullText = $"{title} {desc} {req}".ToLower();
            
            // 1. Phân loại Cấp bậc (Level)
            string level = "Middle";
            if (fullText.Contains("senior") || fullText.Contains("chuyên viên cao cấp") || fullText.Contains("chính"))
                level = "Senior";
            else if (fullText.Contains("lead") || fullText.Contains("trưởng nhóm") || fullText.Contains("manager") || fullText.Contains("quản lý"))
                level = "Lead";
            else if (fullText.Contains("junior") || fullText.Contains("fresher") || fullText.Contains("thực tập") || fullText.Contains("intern"))
                level = "Junior";

            // 2. Trích xuất Số năm kinh nghiệm (Experience Years)
            float expYears = level == "Senior" ? 4.0f : (level == "Lead" ? 6.0f : (level == "Junior" ? 1.0f : 2.5f));
            var expMatch = Regex.Match(fullText, @"(\d+)(?:-\d+)?\s*(?:\+)?\s*(?:năm|nam|years|year)\s*(?:kinh nghiệm|kinh nghiem|exp)?");
            if (expMatch.Success && float.TryParse(expMatch.Groups[1].Value, out float parsedYears))
            {
                expYears = parsedYears;
            }

            // 3. Trích xuất Kỹ năng cứng (Hard Skills)
            var commonSkills = new[]
            {
                "C#", ".NET", "ASP.NET", ".NET Core", "Entity Framework", "SQL Server", "MySQL", "PostgreSQL", "MongoDB",
                "Java", "Spring Boot", "Python", "Django", "FastAPI", "Flask", "React", "ReactJS", "Vue", "VueJS", "Angular",
                "NodeJS", "TypeScript", "JavaScript", "Docker", "Kubernetes", "AWS", "Azure", "GCP", "CI/CD", "Git",
                "Microservices", "RESTful API", "GraphQL", "Redis", "Kafka", "RabbitMQ", "HTML", "CSS", "Tailwind",
                "Figma", "UI/UX", "Machine Learning", "Deep Learning", "NLP", "Pandas", "Scikit-Learn", "PyTorch", "TensorFlow",
                "Data Analysis", "Power BI", "Excel", "Tableau", "Kế toán", "Thuế", "Marketing", "SEO", "Content", "HR"
            };

            var detectedSkills = new List<string>();
            foreach (var skill in commonSkills)
            {
                string pattern = $@"\b{Regex.Escape(skill.ToLower())}\b";
                if (Regex.IsMatch(fullText, pattern))
                {
                    detectedSkills.Add(skill);
                }
            }

            // Nếu không quét được kỹ năng nào, bổ sung mặc định dựa vào title
            if (!detectedSkills.Any())
            {
                if (fullText.Contains(".net") || fullText.Contains("c#"))
                    detectedSkills.AddRange(new[] { "C#", ".NET Core", "SQL Server" });
                else if (fullText.Contains("react") || fullText.Contains("frontend"))
                    detectedSkills.AddRange(new[] { "React", "JavaScript", "HTML/CSS" });
                else if (fullText.Contains("python"))
                    detectedSkills.AddRange(new[] { "Python", "FastAPI", "SQL" });
                else
                    detectedSkills.AddRange(new[] { "Communication", "Problem Solving", "Git" });
            }

            return (detectedSkills.Distinct().Take(8).ToList(), expYears, level);
        }

        private class IndexEntryDto
        {
            public int id { get; set; }
            public string filename { get; set; } = string.Empty;
        }

        public class HybridMatchResponse
        {
            public bool success { get; set; }
            public int total_scanned { get; set; }
            public int v1_passed_count { get; set; }
            public int final_count { get; set; }
            public LatencyDto? latency { get; set; }
            public List<HybridCandidateDto>? top_candidates { get; set; }
            public List<GeneratedEmbeddingDto>? generated_embeddings { get; set; }
        }

        public class GeneratedEmbeddingDto
        {
            public int id { get; set; }
            public List<float>? vector { get; set; }
        }

        public class LatencyDto
        {
            public double v1_vector_cache_ms { get; set; }
            public double v2_ats_scoring_ms { get; set; }
            public double total_latency_ms { get; set; }
        }

        public class HybridCandidateDto
        {
            public int matrix_row { get; set; }
            public int id { get; set; }
            public string filename { get; set; } = string.Empty;
            public string language { get; set; } = string.Empty;
            public double semantic_score { get; set; }
            public double ats_score { get; set; }
            public List<string>? matched_skills { get; set; }
            public List<string>? missing_skills { get; set; }
            public List<string>? proven_skills { get; set; }
            public List<string>? unverified_skills { get; set; }
            public bool knockout_passed { get; set; }
            public string? experience_eval { get; set; }
            public string? seniority_fit { get; set; }
            public string? strengths { get; set; }
            public string? suggestions { get; set; }
            public string? summary { get; set; }
            public string? recommendation { get; set; }
        }

        /// <summary>DTO tạm cho việc parse kết quả AI</summary>
        private class MatchResultDto
        {
            public int MatchScore { get; set; }
            public string MatchedSkills { get; set; } = string.Empty;
            public string MissingSkills { get; set; } = string.Empty;
            public string Suggestions { get; set; } = string.Empty;
            public string Strengths { get; set; } = string.Empty;
            public string Summary { get; set; } = string.Empty;
            public string Recommendation { get; set; } = string.Empty;
        }

        public class PythonFilterResponse
        {
            public List<PythonTopCV> top_cvs { get; set; } = new List<PythonTopCV>();
        }

        public class PythonTopCV
        {
            public int resume_id { get; set; }
            public double similarity { get; set; }
        }

        /// <summary>Response từ endpoint /api/embed-cv của Python</summary>
        public class EmbedCVResponse
        {
            public List<float> vector { get; set; } = new List<float>();
        }

        // ===========================
        // BENCHMARK SAVED CANDIDATE MODELS & HELPERS
        // ===========================

        public class SavedBenchmarkCandidate
        {
            public int ResumeId { get; set; }
            public string FullName { get; set; } = string.Empty;
            public string JobTitle { get; set; } = string.Empty;
            public int MatchScore { get; set; }
            public DateTime SavedAt { get; set; } = DateTime.Now;
        }

        private static readonly object _benchmarkLock = new object();

        private static string GetBenchmarkSavedFilePath(int recruiterId)
        {
            string dir = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "SavedBenchmark");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            return Path.Combine(dir, $"{recruiterId}.json");
        }

        public static List<SavedBenchmarkCandidate> GetSavedBenchmarkCandidates(int recruiterId)
        {
            if (recruiterId <= 0) return new List<SavedBenchmarkCandidate>();
            string path = GetBenchmarkSavedFilePath(recruiterId);
            if (!System.IO.File.Exists(path)) return new List<SavedBenchmarkCandidate>();
            lock (_benchmarkLock)
            {
                try
                {
                    string content = System.IO.File.ReadAllText(path);
                    return JsonConvert.DeserializeObject<List<SavedBenchmarkCandidate>>(content) ?? new List<SavedBenchmarkCandidate>();
                }
                catch
                {
                    return new List<SavedBenchmarkCandidate>();
                }
            }
        }

        public static HashSet<int> GetSavedBenchmarkIds(int recruiterId)
        {
            return GetSavedBenchmarkCandidates(recruiterId).Select(c => c.ResumeId).ToHashSet();
        }

        public static bool ToggleBenchmarkCandidate(int recruiterId, int resumeId, string? fullName, string? jobTitle, int? matchScore, out bool isSaved)
        {
            lock (_benchmarkLock)
            {
                var list = GetSavedBenchmarkCandidates(recruiterId);
                var existing = list.FirstOrDefault(c => c.ResumeId == resumeId);
                if (existing != null)
                {
                    list.Remove(existing);
                    isSaved = false;
                }
                else
                {
                    list.Add(new SavedBenchmarkCandidate
                    {
                        ResumeId = resumeId,
                        FullName = string.IsNullOrWhiteSpace(fullName) ? $"Ứng viên #{resumeId}" : fullName,
                        JobTitle = string.IsNullOrWhiteSpace(jobTitle) ? "Ứng viên" : jobTitle,
                        MatchScore = matchScore ?? 0,
                        SavedAt = DateTime.Now
                    });
                    isSaved = true;
                }
                string path = GetBenchmarkSavedFilePath(recruiterId);
                string json = JsonConvert.SerializeObject(list, Formatting.Indented);
                System.IO.File.WriteAllText(path, json);
                return true;
            }
        }

        public class CandidateComparisonRequest
        {
            public int JobId { get; set; }
            public List<int>? ResumeIds { get; set; }
            public string? Source { get; set; }
        }

        public class CandidateComparisonItemDto
        {
            public int Rank { get; set; }
            public int ResumeId { get; set; }
            public string FullName { get; set; } = string.Empty;
            public string JobTitle { get; set; } = string.Empty;
            public string? AvatarUrl { get; set; }
            public int MatchScore { get; set; }
            public double? SemanticScore { get; set; }
            public List<string> MatchedSkills { get; set; } = new();
            public List<string> ProvenSkills { get; set; } = new();
            public List<string> MissingSkills { get; set; } = new();
            public List<string> UnverifiedSkills { get; set; } = new();
            public bool KnockoutPassed { get; set; }
            public string SeniorityFit { get; set; } = string.Empty;
            public double ExperienceYearsDetected { get; set; }
            public string ExperienceEval { get; set; } = string.Empty;
            public List<string> Strengths { get; set; } = new();
            public List<string> Suggestions { get; set; } = new();
            public string Summary { get; set; } = string.Empty;
            public string Recommendation { get; set; } = string.Empty;
        }
    }
}
