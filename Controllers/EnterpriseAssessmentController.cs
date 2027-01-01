using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace DoAnCS.Controllers
{
    /// <summary>
    /// Hệ thống Phỏng vấn Online Chính thức của Doanh nghiệp (PHẦN IV — 2 Vòng + Proctoring 7 Lớp):
    /// - Nhánh HR (Recruiter/Admin): Gom câu hỏi 4 nguồn, xóa câu, phát hành đề gửi Email &amp; Chuông, xem báo cáo chống gian lận.
    /// - Nhánh Ứng viên (User/Admin): Vào phòng thi Single-Page Stepper Fullscreen, log Proctoring 7 lớp, TTS 0ms &amp; Micro STT, nộp bài.
    /// </summary>
    [Route("EnterpriseAssessment/[action]/{id?}")]
    public class EnterpriseAssessmentController : BaseController
    {
        private readonly IEnterpriseAssessmentService _svc;
        private readonly IAIService _aiService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _config;

        public EnterpriseAssessmentController(
            IEnterpriseAssessmentService svc,
            IAIService aiService,
            IHttpClientFactory httpClientFactory,
            IConfiguration config)
        {
            _svc = svc;
            _aiService = aiService;
            _httpClientFactory = httpClientFactory;
            _config = config;
        }

        private bool IsAdmin => User.IsInRole("Admin");

        /// <summary>
        /// Chỉ cho phép tính năng Reset nhanh đề Demo khi chạy trên Localhost (localhost / 127.0.0.1 / ::1) hoặc tài khoản Admin.
        /// Khóa cứng HTTP 403 trên Production đối với ứng viên thông thường.
        /// </summary>
        public bool IsLocalDemoAllowed()
        {
            if (IsAdmin) return true;
            string host = (HttpContext?.Request?.Host.Host ?? string.Empty).Trim().ToLowerInvariant();
            return host is "localhost" or "127.0.0.1" or "::1";
        }

        // =========================================================================
        // 1. NHÁNH DOANH NGHIỆP (HR / ADMIN): GOM ĐỀ, PHÁT HÀNH & XEM BÁO CÁO
        // =========================================================================

        [HttpGet]
        [Authorize(Roles = "Recruiter,Admin")]
        public async Task<IActionResult> GetQueue(int? applicationId = null, int? jobId = null, int? resumeId = null, CancellationToken ct = default)
        {
            var res = await _svc.GetQueueAsync(CurrentCompanyId, IsAdmin, applicationId, jobId, resumeId, ct);
            if (!res.Success) return StatusCode(res.StatusCode, new { success = false, message = res.Message });
            return Ok(res.Payload);
        }

        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddQuestion([FromBody] AddEnterpriseQuestionRequestDto req, CancellationToken ct = default)
        {
            var res = await _svc.AddQuestionAsync(CurrentCompanyId, CurrentUserId, IsAdmin, req, ct);
            if (!res.Success) return StatusCode(res.StatusCode, new { success = false, message = res.Message });
            return Ok(res.Payload);
        }

        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddQuestionsBatch([FromBody] AddEnterpriseQuestionsBatchRequestDto req, CancellationToken ct = default)
        {
            var res = await _svc.AddQuestionsBatchAsync(CurrentCompanyId, CurrentUserId, IsAdmin, req, ct);
            if (!res.Success) return StatusCode(res.StatusCode, new { success = false, message = res.Message });
            return Ok(res.Payload);
        }

        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveQuestion(long id, CancellationToken ct = default)
        {
            var res = await _svc.RemoveQuestionAsync(CurrentCompanyId, IsAdmin, id, ct);
            if (!res.Success) return StatusCode(res.StatusCode, new { success = false, message = res.Message });
            return Ok(res.Payload);
        }

        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Send([FromBody] SendEnterpriseAssessmentRequestDto req, CancellationToken ct = default)
        {
            string baseUrl = Request != null ? $"{Request.Scheme}://{Request.Host}" : string.Empty;
            var res = await _svc.SendAssessmentAsync(CurrentCompanyId, CurrentUserId, IsAdmin, req, baseUrl, ct);
            if (!res.Success) return StatusCode(res.StatusCode, new { success = false, message = res.Message });
            return Ok(res.Payload);
        }

        [HttpGet]
        [Authorize(Roles = "Recruiter,Admin")]
        public async Task<IActionResult> GetReport(int id, CancellationToken ct = default)
        {
            var res = await _svc.GetReportForEnterpriseAsync(CurrentCompanyId, IsAdmin, id, ct);
            if (!res.Success) return StatusCode(res.StatusCode, new { success = false, message = res.Message });
            return Ok(res.Payload);
        }

        // =========================================================================
        // 2. NHÁNH ỨNG VIÊN (USER / ADMIN): PHÒNG PHỎNG VẤN ONLINE 2 VÒNG + PROCTORING
        // =========================================================================

        [HttpGet]
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> Take(int id, CancellationToken ct = default)
        {
            if (CurrentUserId <= 0) return RedirectToAction("Login", "Account");

            // Hỗ trợ ?reset=1 để làm mới nhanh đề Demo trên Localhost hoặc tài khoản Admin
            if (string.Equals(Request?.Query["reset"], "1", StringComparison.Ordinal))
            {
                if (!IsLocalDemoAllowed())
                    return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Chức năng làm mới đề Demo chỉ được mở trên Localhost hoặc cho Quản trị viên." });

                var (resetOk, _) = await _svc.ResetAssessmentForDemoAsync(id, CurrentUserId, IsAdmin, ct);
                if (resetOk)
                    return Redirect($"/EnterpriseAssessment/Take/{id}");
            }

            var (assessment, reloadPenalized) = await _svc.HandleCandidateAccessAndAutoFinalizeAsync(
                id,
                CurrentUserId,
                IsAdmin,
                countReloadViolation: true,
                ct);

            if (assessment == null) return NotFound("Không tìm thấy đề phỏng vấn Online dành cho tài khoản của bạn.");
            if (assessment.Status == EnterpriseAssessment.StatusDraft && !IsAdmin)
                return Forbid();

            int remainSec = assessment.TimeLimitMinutes * 60;
            if (assessment.Status == EnterpriseAssessment.StatusInProgress && assessment.StartedAt.HasValue)
            {
                int elapsed = (int)(DateTime.UtcNow - assessment.StartedAt.Value).TotalSeconds;
                remainSec = Math.Max(0, assessment.TimeLimitMinutes * 60 - elapsed);
            }

            ViewBag.CompanyName = assessment.Company?.Name ?? "Doanh nghiệp tuyển dụng";
            ViewBag.JobTitleName = assessment.Job?.Title ?? assessment.Title;
            ViewBag.ReloadPenalized = reloadPenalized;
            ViewBag.RemainSeconds = remainSec;
            ViewBag.IsLocalDemoAllowed = IsLocalDemoAllowed();
            // Bắt buộc dùng System.Text.Json vì ProjectAssessmentDto chứa JsonElement (tránh {"ValueKind":1})
            ViewBag.AssessmentJson = System.Text.Json.JsonSerializer.Serialize(
                EnterpriseAssessmentService.ProjectAssessmentDto(
                    assessment,
                    includeSolutions: assessment.Status is EnterpriseAssessment.StatusSubmitted or EnterpriseAssessment.StatusDisqualified));
            ViewData["Title"] = $"Phỏng vấn Online chính thức — {ViewBag.CompanyName}";
            return View(assessment);
        }

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveDraft(int id, [FromBody] SaveEnterpriseDraftRequestDto? req, CancellationToken ct = default)
        {
            var res = await _svc.SaveDraftAnswersAsync(id, CurrentUserId, IsAdmin, req, ct);
            if (!res.Success) return StatusCode(res.StatusCode, new { success = false, message = res.Message });
            return Ok(res.Payload);
        }

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetDemo(int id, CancellationToken ct = default)
        {
            if (!IsLocalDemoAllowed())
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Chức năng làm mới đề Demo chỉ bật trên môi trường Localhost hoặc cho Quản trị viên." });

            var (ok, err) = await _svc.ResetAssessmentForDemoAsync(id, CurrentUserId, IsAdmin, ct);
            if (!ok)
                return BadRequest(new { success = false, message = err ?? "Không thể làm mới đề phỏng vấn." });

            return Ok(new { success = true, redirectUrl = $"/EnterpriseAssessment/Take/{id}" });
        }

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Start(int id, CancellationToken ct = default)
        {
            var (ok, err, assessment) = await _svc.StartAttemptAsync(id, CurrentUserId, IsAdmin, ct);
            if (!ok || assessment == null)
                return BadRequest(new { success = false, message = err ?? "Không thể mở đề phỏng vấn." });

            int remainSec = assessment.TimeLimitMinutes * 60;
            if (assessment.StartedAt.HasValue)
            {
                int elapsed = (int)(DateTime.UtcNow - assessment.StartedAt.Value).TotalSeconds;
                remainSec = Math.Max(0, assessment.TimeLimitMinutes * 60 - elapsed);
            }

            return Ok(new
            {
                success = true,
                remainSeconds = remainSec,
                maxOutCount = (int)assessment.MaxOutCount,
                maxOutSeconds = assessment.MaxOutSeconds,
                outOfFocusCount = assessment.OutOfFocusCount,
                integrityScore = assessment.IntegrityScore
            });
        }

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LogProctoring(int id, [FromBody] ProctoringEventRequestDto evt, CancellationToken ct = default)
        {
            var res = await _svc.RecordProctoringEventAsync(id, CurrentUserId, IsAdmin, evt ?? new ProctoringEventRequestDto(), ct);
            if (!res.Success) return StatusCode(res.StatusCode, new { success = false, message = res.Message });
            return Ok(res.Payload);
        }

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(int id, [FromBody] SubmitEnterpriseAssessmentRequestDto req, CancellationToken ct = default)
        {
            var res = await _svc.SubmitAssessmentAsync(id, CurrentUserId, IsAdmin, req ?? new SubmitEnterpriseAssessmentRequestDto(), ct);
            if (!res.Success) return StatusCode(res.StatusCode, new { success = false, message = res.Message });
            return Ok(res.Payload);
        }

        public sealed class SpeakRequestDto
        {
            public string Text { get; set; } = string.Empty;
            public string Gender { get; set; } = "female";
            public string Rate { get; set; } = "+0%";
        }

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SpeakText([FromBody] SpeakRequestDto req, CancellationToken ct = default)
        {
            string text = (req?.Text ?? string.Empty).Trim();
            if (text.Length < 2)
                return BadRequest(new { success = false, message = "Thiếu nội dung đọc." });
            if (text.Length > 1500) text = text[..1500];

            try
            {
                string pyUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config).TrimEnd('/');
                var client = _httpClientFactory.CreateClient("VoiceTtsClient");
                client.Timeout = TimeSpan.FromSeconds(18);
                PythonAiAuthHelper.ApplyInternalApiKey(client, _config);

                using var resp = await client.PostAsJsonAsync(
                    $"{pyUrl}/api/tts/speak",
                    new
                    {
                        text,
                        gender = string.Equals(req?.Gender, "male", StringComparison.OrdinalIgnoreCase) ? "male" : "female",
                        rate = string.IsNullOrWhiteSpace(req?.Rate) ? "+0%" : req!.Rate.Trim()
                    },
                    ct);

                if (!resp.IsSuccessStatusCode)
                    return StatusCode(503, new { success = false, fallbackBrowser = true });

                byte[] bytes = await resp.Content.ReadAsByteArrayAsync(ct);
                if (bytes.Length < 100)
                    return StatusCode(503, new { success = false, fallbackBrowser = true });

                if (resp.Headers.TryGetValues("X-TTS-Engine", out var engVals))
                    Response.Headers["X-TTS-Engine"] = string.Join(",", engVals);
                if (resp.Headers.TryGetValues("X-TTS-Voice", out var voiceVals))
                    Response.Headers["X-TTS-Voice"] = string.Join(",", voiceVals);

                return File(bytes, "audio/mpeg");
            }
            catch
            {
                return StatusCode(503, new { success = false, fallbackBrowser = true });
            }
        }

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TranscribeVoice(int id, IFormFile? audio, CancellationToken ct = default)
        {
            if (audio == null || audio.Length == 0 || audio.Length > 10 * 1024 * 1024)
                return BadRequest(new { success = false, message = "Tệp ghi âm không hợp lệ hoặc quá lớn (> 10MB)." });

            await using var stream = audio.OpenReadStream();
            var res = await _aiService.TranscribeAudioWithGroqAsync(
                stream,
                audio.FileName ?? "answer.webm",
                language: "vi",
                prompt: "Phỏng vấn kỹ thuật IT bằng tiếng Việt và tiếng Anh",
                cancellationToken: ct);

            return Ok(new { success = res.Success, text = res.Transcript, message = res.ErrorMessage });
        }
    }
}
