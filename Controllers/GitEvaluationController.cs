using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Controllers
{
    public sealed class StudioGitSelfCheckRequest
    {
        public int ResumeId { get; set; }
        public string? GithubUrl { get; set; }
        public string EvalMode { get; set; } = "auto";
        public bool ForceRefresh { get; set; } = false;
        public string? LiveCvText { get; set; }
    }

    public sealed class RecruiterGitEvalRequest
    {
        public int ApplicationId { get; set; }
        public int? JobId { get; set; }
        public int? ResumeId { get; set; }
        public string? GithubUrl { get; set; }
        public string EvalMode { get; set; } = "auto";
        public bool ForceRefresh { get; set; } = false;
    }

    public sealed class StandaloneGitEvalRequest
    {
        public string? GithubUrl { get; set; }
        public string EvalMode { get; set; } = "auto";
        public bool ForceRefresh { get; set; } = false;
    }

    public sealed class TestGitHubPatRequest
    {
        public string? Token { get; set; }
    }

    /// <summary>
    /// API Controller tách riêng cho tính năng Đánh giá GitHub/GitLab (SMARTCV-77 &amp; SMARTCV-78):
    /// - Ứng viên tự kiểm tra Git trong Canvas Studio: POST /api/canvas-studio/git-self-check
    /// - Nhà tuyển dụng chấm Git ứng viên trên /Jobs/Candidates: POST /api/git-eval/evaluate
    /// - Admin kiểm tra hạn mức GitHub PAT: POST /api/git-eval/test-token
    /// </summary>
    [ApiController]
    public class GitEvaluationController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly IConfiguration _config;
        private readonly IGitEvaluationService _gitEval;
        private readonly IHttpClientFactory _httpFactory;
        private readonly IEncryptionService _encryption;

        public GitEvaluationController(
            AppDbContext db,
            IConfiguration config,
            IGitEvaluationService gitEval,
            IHttpClientFactory httpFactory,
            IEncryptionService encryption)
        {
            _db = db;
            _config = config;
            _gitEval = gitEval;
            _httpFactory = httpFactory;
            _encryption = encryption;
        }

        private int GetCurrentUserId()
        {
            var claim = User.FindFirst("UserID")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out int uid) ? uid : 0;
        }

        private int? GetCurrentCompanyId()
        {
            var claim = User.FindFirst("CompanyID")?.Value;
            return int.TryParse(claim, out int cid) && cid > 0 ? cid : null;
        }

        // 1. Ứng viên tự chấm Git trong Canvas Studio
        [HttpPost("/api/canvas-studio/git-self-check")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StudioGitSelfCheck([FromBody] StudioGitSelfCheckRequest? req, CancellationToken ct)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return NotFound(new { success = false, message = "Trình thiết kế Canvas Studio hiện đang tạm đóng." });

            int uid = GetCurrentUserId();
            if (uid <= 0)
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập để sử dụng tính năng này." });

            req ??= new StudioGitSelfCheckRequest();

            // Chống IDOR: nếu truyền ResumeId phải kiểm tra đúng chủ sở hữu hoặc Admin
            if (req.ResumeId > 0)
            {
                var resume = await _db.Resumes.AsNoTracking().FirstOrDefaultAsync(r => r.ResumeID == req.ResumeId, ct);
                if (resume == null)
                    return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });

                if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
                    return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền truy cập CV này." });
            }

            string? targetUrl = string.IsNullOrWhiteSpace(req.GithubUrl) ? null : req.GithubUrl.Trim();
            if (string.IsNullOrWhiteSpace(targetUrl) && !string.IsNullOrWhiteSpace(req.LiveCvText))
            {
                targetUrl = GitEvaluationService.ExtractGitUrlsFromText(req.LiveCvText).FirstOrDefault();
            }

            string rawMode = (req.EvalMode ?? "auto").Trim().ToLowerInvariant();
            string safeMode = (rawMode == "ai_deep" || rawMode == "rule_basic" || rawMode == "auto") ? rawMode : "auto";

            var result = await _gitEval.EvaluateAsync(new GitEvaluateRequestDto
            {
                CompanyId = 0,
                ResumeId = req.ResumeId > 0 ? req.ResumeId : null,
                GithubUrl = targetUrl,
                EvalMode = safeMode,
                ForceRefresh = req.ForceRefresh,
                RequestUserId = uid,
                LiveCvText = req.LiveCvText,
                // Ứng viên tự chấm trong Studio: chỉ đánh giá năng lực & gợi ý cải thiện, không sinh câu hỏi PV của HR
                IncludeInterviewQuestions = false
            }, User, ct);

            return StatusCode(result.StatusCode, result.Payload);
        }

        // 2. Nhà tuyển dụng / Admin chấm Git ứng viên từ trang /Jobs/Candidates/{id} hoặc /SmartMatch
        [HttpPost("/api/git-eval/evaluate")]
        [HttpPost("/Jobs/EvaluateCandidateGit")]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EvaluateCandidateGit([FromBody] RecruiterGitEvalRequest? req, CancellationToken ct)
        {
            if (req == null || (req.ApplicationId <= 0 && (!req.JobId.HasValue || req.JobId.Value <= 0 || !req.ResumeId.HasValue || req.ResumeId.Value <= 0)))
                return BadRequest(new { success = false, message = "Thiếu mã đơn ứng tuyển hoặc cặp (jobId, resumeId) cần đánh giá." });

            int companyId;
            int? resolvedAppId = null;
            int resolvedResumeId;

            if (req.ApplicationId > 0)
            {
                var app = await _db.Applications
                    .AsNoTracking()
                    .Include(a => a.Job)
                    .FirstOrDefaultAsync(a => a.ApplicationID == req.ApplicationId, ct);

                if (app == null || app.Job == null)
                    return NotFound(new { success = false, message = "Không tìm thấy đơn ứng tuyển." });

                companyId = app.Job.CompanyID;
                if (User.IsInRole("Recruiter"))
                {
                    var currentComp = GetCurrentCompanyId();
                    if (!currentComp.HasValue || currentComp.Value != companyId)
                        return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền đánh giá ứng viên thuộc doanh nghiệp khác." });
                }

                resolvedAppId = app.ApplicationID;
                resolvedResumeId = app.ResumeID;
            }
            else
            {
                var job = await _db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.JobID == req.JobId!.Value, ct);
                if (job == null)
                    return NotFound(new { success = false, message = "Không tìm thấy tin tuyển dụng." });

                companyId = job.CompanyID;
                if (User.IsInRole("Recruiter"))
                {
                    var currentComp = GetCurrentCompanyId();
                    if (!currentComp.HasValue || currentComp.Value != companyId)
                        return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền thao tác trên tin tuyển dụng của doanh nghiệp khác." });
                }

                var linkedApp = await _db.Applications
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.JobID == job.JobID && a.ResumeID == req.ResumeId!.Value, ct);

                if (linkedApp != null)
                {
                    resolvedAppId = linkedApp.ApplicationID;
                    resolvedResumeId = linkedApp.ResumeID;
                }
                else
                {
                    var resume = await _db.Resumes.AsNoTracking().FirstOrDefaultAsync(r => r.ResumeID == req.ResumeId!.Value, ct);
                    if (resume == null)
                        return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV của ứng viên." });

                    if (!User.IsInRole("Admin") && !(resume.IsPublic && !resume.IsDraft))
                        return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Hồ sơ CV đang ở chế độ riêng tư và chưa ứng tuyển vào vị trí này." });

                    resolvedResumeId = resume.ResumeID;
                }
            }

            string rawMode = (req.EvalMode ?? "auto").Trim().ToLowerInvariant();
            string safeMode = (rawMode == "ai_deep" || rawMode == "rule_basic" || rawMode == "auto") ? rawMode : "auto";

            var result = await _gitEval.EvaluateAsync(new GitEvaluateRequestDto
            {
                CompanyId = companyId,
                ApplicationId = resolvedAppId,
                ResumeId = resolvedResumeId,
                GithubUrl = string.IsNullOrWhiteSpace(req.GithubUrl) ? null : req.GithubUrl.Trim(),
                EvalMode = safeMode,
                ForceRefresh = req.ForceRefresh,
                RequestUserId = GetCurrentUserId()
            }, User, ct);

            return StatusCode(result.StatusCode, result.Payload);
        }

        // 2b. Nhà tuyển dụng / Admin đánh giá một link GitHub/GitLab độc lập (ApplicationId = null, tuyệt đối không ghi đè điểm ứng viên)
        [HttpPost("/Jobs/EvaluateStandaloneGit")]
        [HttpPost("/api/git-eval/evaluate-standalone")]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EvaluateStandaloneGit([FromBody] StandaloneGitEvalRequest? req, CancellationToken ct)
        {
            string url = (req?.GithubUrl ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(url))
                return Ok(new { success = false, needManualUrl = true, message = "Vui lòng dán liên kết GitHub/GitLab cần kiểm tra độc lập." });

            string rawMode = (req?.EvalMode ?? "auto").Trim().ToLowerInvariant();
            string safeMode = (rawMode == "ai_deep" || rawMode == "rule_basic" || rawMode == "auto") ? rawMode : "auto";

            var result = await _gitEval.EvaluateAsync(new GitEvaluateRequestDto
            {
                CompanyId = GetCurrentCompanyId() ?? 0,
                ApplicationId = null,
                ResumeId = null,
                GithubUrl = url,
                EvalMode = safeMode,
                ForceRefresh = req?.ForceRefresh ?? false,
                RequestUserId = GetCurrentUserId()
            }, User, ct);

            return StatusCode(result.StatusCode, result.Payload);
        }

        // 3. Admin kiểm tra GitHub PAT & hạn mức 5.000 lượt/giờ trên trang /Admin/GeminiConfig
        [HttpPost("/api/git-eval/test-token")]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TestGitHubToken([FromBody] TestGitHubPatRequest? req, CancellationToken ct)
        {
            string token = (req?.Token ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(token))
            {
                var encrypted = await _db.GeminiConfigs.AsNoTracking().Where(c => c.Id == 1).Select(c => c.GitHubApiKey).FirstOrDefaultAsync(ct);
                if (!string.IsNullOrWhiteSpace(encrypted))
                    token = _encryption.Decrypt(encrypted).Trim();
            }

            if (string.IsNullOrWhiteSpace(token))
                return Ok(new { success = false, message = "Chưa nhập GitHub Personal Access Token để kiểm tra." });

            try
            {
                using var client = _httpFactory.CreateClient("github");
                using var httpReq = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/rate_limit");
                httpReq.Headers.UserAgent.Clear();
                httpReq.Headers.UserAgent.Add(new ProductInfoHeaderValue("SmartCV-GitEvaluator", "2.0"));
                httpReq.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
                httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using var resp = await client.SendAsync(httpReq, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    return Ok(new { success = false, message = $"Token không hợp lệ hoặc đã hết hạn (HTTP {(int)resp.StatusCode})." });
                }

                string body = await resp.Content.ReadAsStringAsync(ct);
                var core = JObject.Parse(body)["resources"]?["core"];
                int limit = (int?)core?["limit"] ?? 0;
                int remaining = (int?)core?["remaining"] ?? 0;

                return Ok(new
                {
                    success = true,
                    limit,
                    remaining,
                    message = $"Kết nối GitHub PAT thành công! Hạn mức còn lại: {remaining:N0}/{limit:N0} lượt/giờ."
                });
            }
            catch (Exception ex)
            {
                return Ok(new { success = false, message = AppRuntimeHelper.FormatClientError("Không thể kết nối tới GitHub API.", ex, "GitEval.TestToken") });
            }
        }
    }
}
