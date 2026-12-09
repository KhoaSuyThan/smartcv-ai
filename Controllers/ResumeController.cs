using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;
using DoAnCS.Models;
using DoAnCS.Data; 
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using DoAnCS.Models.ViewModels;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using X.PagedList;
using X.PagedList.Extensions;

using DoAnCS.Services;
using DoAnCS.Models.Dtos;

namespace DoAnCS.Controllers
{
    [Authorize(Roles = "User,Admin")] // Chỉ cho phép Ứng viên (User) và Admin truy cập. Đã khóa với Nhà tuyển dụng (Recruiter).
    public class ResumeController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly ICvParsingService _cvParsingService;
        private readonly IAiQuotaService _aiQuotaService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IPublicShareAccessService _shareAccess;
        private readonly ICvViewAnalyticsService _viewAnalytics;
        private readonly IMemoryCache? _cache;
        private readonly ILogger<ResumeController>? _logger;

        public ResumeController(
            AppDbContext context,
            IConfiguration config,
            IWebHostEnvironment env,
            ICvParsingService cvParsingService,
            IAiQuotaService aiQuotaService,
            IHttpClientFactory httpClientFactory,
            IPublicShareAccessService shareAccess,
            ICvViewAnalyticsService viewAnalytics,
            IMemoryCache? cache = null,
            ILogger<ResumeController>? logger = null)
        {
            _context = context;
            _config = config;
            _env = env;
            _cvParsingService = cvParsingService;
            _aiQuotaService = aiQuotaService;
            _httpClientFactory = httpClientFactory;
            _shareAccess = shareAccess;
            _viewAnalytics = viewAnalytics;
            _cache = cache;
            _logger = logger;
        }
                // Trang render A4 thuần sạch phục vụ Playwright xuất PDF Vector chuẩn tiếng Việt
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> PrintRender(int id, [FromQuery] string? token = null)
        {
            if (string.IsNullOrWhiteSpace(token) || _cache == null ||
                !_cache.TryGetValue($"print_render_token:{token}", out (int ResumeId, int UserId, int[]? SelectedPages) tokenData) ||
                tokenData.ResumeId != id)
            {
                return Unauthorized("Phiên in PDF không hợp lệ hoặc đã hết hạn.");
            }

            var resume = await _context.Resumes
                .AsNoTracking()
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.ResumeID == id);
            if (resume == null) return NotFound();

            string pagesJsonRaw = "{\"pages\":[]}";
            string generalJsonRaw = "{}";
            string sectionsJsonRaw = "[]";
            string metadataJsonRaw = "{}";
            string themeJsonRaw = "null";
            string templateKey = "modern-minimalist";

            try
            {
                if (!string.IsNullOrWhiteSpace(resume.JsonContent))
                {
                    var envObj = Newtonsoft.Json.Linq.JObject.Parse(resume.JsonContent);
                    if (envObj["general"] != null) generalJsonRaw = envObj["general"]!.ToString(Newtonsoft.Json.Formatting.None);
                    if (envObj["sections"] != null) sectionsJsonRaw = envObj["sections"]!.ToString(Newtonsoft.Json.Formatting.None);
                    if (envObj["metadata"] != null)
                    {
                        metadataJsonRaw = envObj["metadata"]!.ToString(Newtonsoft.Json.Formatting.None);
                        templateKey = envObj["metadata"]?["templateKey"]?.ToString() ?? templateKey;
                    }
                    if (envObj["theme"] != null) themeJsonRaw = envObj["theme"]!.ToString(Newtonsoft.Json.Formatting.None);
                    if (envObj["designDocument"] != null) pagesJsonRaw = envObj["designDocument"]!.ToString(Newtonsoft.Json.Formatting.None);
                }

                if (resume.CanvasDocument != null)
                {
                    if (!string.IsNullOrWhiteSpace(resume.CanvasDocument.PagesJson))
                        pagesJsonRaw = resume.CanvasDocument.PagesJson;
                    if (!string.IsNullOrWhiteSpace(resume.CanvasDocument.ThemeConfigJson))
                        themeJsonRaw = resume.CanvasDocument.ThemeConfigJson;
                }
            }
            catch { /* giữ fallback mặc định an toàn */ }

            string templateDtoJson = "null";
            try
            {
                var templates = await CanvasTemplateService.GetTemplatesAsync(_context);
                var matchedTpl = templates.FirstOrDefault(t => string.Equals(t.Key, templateKey, StringComparison.OrdinalIgnoreCase))
                                 ?? templates.FirstOrDefault();
                if (matchedTpl != null)
                {
                    templateDtoJson = Newtonsoft.Json.JsonConvert.SerializeObject(matchedTpl);
                }
            }
            catch { }

            ViewBag.PrintToken = token;
            ViewBag.SelectedPagesJson = Newtonsoft.Json.JsonConvert.SerializeObject(tokenData.SelectedPages ?? Array.Empty<int>());
            ViewBag.TemplateDtoJson = templateDtoJson;
            ViewBag.PagesJsonRaw = pagesJsonRaw;
            ViewBag.GeneralJsonRaw = generalJsonRaw;
            ViewBag.SectionsJsonRaw = sectionsJsonRaw;
            ViewBag.MetadataJsonRaw = metadataJsonRaw;
            ViewBag.ThemeJsonRaw = themeJsonRaw;

            return View(resume);
        }

        // ==========================================
        // ANALYTICS LƯỢT XEM CV (PRIVACY-BY-DESIGN)
        // ==========================================

        [HttpGet("/Resume/Analytics/{id:int?}")]
        public async Task<IActionResult> Analytics(int? id = null)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                return RedirectToAction("Login", "Account");
            }

            if (id.HasValue && id.Value > 0)
            {
                bool ownsResume = await _context.Resumes.AsNoTracking()
                    .AnyAsync(r => r.ResumeID == id.Value && r.UserID == userId);
                if (!ownsResume)
                {
                    return NotFound();
                }
            }

            var initialData = await _viewAnalytics.GetOwnerAnalyticsAsync(userId, id, 30);
            return View("Analytics", initialData);
        }

        [HttpGet("/Resume/GetAnalyticsData")]
        public async Task<IActionResult> GetAnalyticsData(int? resumeId = null, int days = 30)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập để xem thống kê." });
            }

            if (resumeId.HasValue && resumeId.Value > 0)
            {
                bool ownsResume = await _context.Resumes.AsNoTracking()
                    .AnyAsync(r => r.ResumeID == resumeId.Value && r.UserID == userId);
                if (!ownsResume)
                {
                    return NotFound(new { success = false, message = "Không tìm thấy CV hoặc bạn không có quyền xem thống kê." });
                }
            }

            var data = await _viewAnalytics.GetOwnerAnalyticsAsync(userId, resumeId, days);
            return Json(data);
        }

        [HttpPost("/Resume/UpdateAnalyticsPrivacy")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateAnalyticsPrivacy([FromBody] UpdateAnalyticsPrivacyRequest model)
        {
            if (model == null || model.ResumeId <= 0)
            {
                return BadRequest(new { success = false, message = "Yêu cầu không hợp lệ." });
            }

            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            var result = await _viewAnalytics.UpdatePrivacyPreferencesAsync(
                userId,
                model.ResumeId,
                model.AllowViewAnalytics,
                model.AllowRegionAggregation);

            if (!result.Success)
            {
                return NotFound(new { success = false, message = result.Message });
            }

            return Json(new
            {
                success = true,
                message = result.Message,
                allowViewAnalytics = result.AllowViewAnalytics,
                allowRegionAggregation = result.AllowRegionAggregation
            });
        }

        [HttpPost("/Resume/ClearAnalytics")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClearAnalytics([FromBody] ClearAnalyticsRequest model)
        {
            if (model == null || model.ResumeId <= 0)
            {
                return BadRequest(new { success = false, message = "Yêu cầu không hợp lệ." });
            }

            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            var result = await _viewAnalytics.ClearResumeAnalyticsAsync(userId, model.ResumeId);
            if (!result.Success)
            {
                return NotFound(new { success = false, message = result.Message });
            }

            return Json(new { success = true, message = result.Message });
        }
    }

    public class TogglePublicRequest
    {
        public int ResumeId { get; set; }
        public bool IsPublic { get; set; }
    }

    public class UpdateShareSettingsRequest
    {
        public int ResumeId { get; set; }
        public bool IsPublic { get; set; }
        public string? CustomSlug { get; set; }
        public bool AllowSearchIndexing { get; set; }
        public string? PasscodeAction { get; set; } // "keep" | "set" | "remove"
        public string? Passcode { get; set; }
        public bool? AllowViewAnalytics { get; set; }
        public bool? AllowRegionAggregation { get; set; }
    }

    public class RevokeShareLinkRequest
    {
        public int ResumeId { get; set; }
        public string? Mode { get; set; } // "rotate" | "private"
    }

    /// <summary>DTO nhận kết quả trích xuất và che PII từ AiMatchService</summary>
    public class PyExtractPdfResponse
    {
        public bool success { get; set; }
        public string? filename { get; set; }
        public string? clean_text { get; set; }
        public string? language { get; set; }
        public int word_count { get; set; }
        public List<float>? vector { get; set; }
    }
}