using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Services;

namespace DoAnCS.Controllers
{
    /// <summary>
    /// API Controller chính thức cho SmartCV Canvas Studio.
    /// Đọc và ghi tách biệt giữa bảng Resumes (dữ liệu nội dung nhẹ cho AI/Search)
    /// và các bảng chuyên dụng CanvasTemplates, ResumeCanvasDocuments, ResumeCanvasAssets.
    /// </summary>
    [ApiController]
    [Route("api/canvas-studio")]
    [Route("api/cvbuilder-beta")]
    public class CanvasStudioApiController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;
        private readonly IAIService? _aiService;
        private readonly IOllamaService? _ollamaService;
        private readonly IAiQuotaService? _aiQuotaService;
        private readonly IPdfExportSyncService? _pdfExportSyncService;

        public CanvasStudioApiController(
            AppDbContext context,
            IMemoryCache cache,
            IWebHostEnvironment env,
            IConfiguration config,
            IAIService? aiService = null,
            IOllamaService? ollamaService = null,
            IAiQuotaService? aiQuotaService = null,
            IPdfExportSyncService? pdfExportSyncService = null)
        {
            _context = context;
            _cache = cache;
            _env = env;
            _config = config;
            _aiService = aiService;
            _ollamaService = ollamaService;
            _aiQuotaService = aiQuotaService;
            _pdfExportSyncService = pdfExportSyncService;
        }

        private static readonly System.Threading.SemaphoreSlim PlaywrightPdfGate = new(2, 2);

        private IActionResult CanvasDisabledResult() =>
            NotFound(new { success = false, message = "Trình thiết kế Canvas Studio hiện đang tạm đóng." });

        // ========================================================
        // 0. GET: /api/canvas-studio/templates
        // ========================================================
        [HttpGet("templates")]
        public async Task<IActionResult> GetTemplates()
        {
            // BIZ-03: Đồng bộ cờ CanvasStudio:Enabled & AccessMode
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            if (!CanvasStudioAccessHelper.CanAccessFeature(_config, User))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền truy cập Canvas Studio." });

            var templates = await CanvasTemplateService.GetTemplatesAsync(_context);
            string json = JsonConvert.SerializeObject(new { success = true, templates }, Formatting.None);
            return Content(json, "application/json");
        }

        // ========================================================
        // 0.1. POST: /api/canvas-studio/templates/save-blueprint (Admin Authoring)
        // ========================================================
        [HttpPost("templates/save-blueprint")]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(2 * 1024 * 1024)]
        public async Task<IActionResult> SaveTemplateBlueprint([FromBody] CanvasSaveTemplateBlueprintRequest request)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();
            if (request == null || string.IsNullOrWhiteSpace(request.TemplateKey))
            {
                return BadRequest(new { success = false, message = "Mã định danh mẫu (templateKey) không được để trống." });
            }

            string cleanKey = request.TemplateKey.Trim().ToLowerInvariant();
            if (!System.Text.RegularExpressions.Regex.IsMatch(cleanKey, @"^[a-z0-9][a-z0-9-]{1,78}$"))
            {
                return BadRequest(new { success = false, message = "templateKey chỉ chấp nhận chữ thường, chữ số và dấu gạch ngang (2-79 ký tự)." });
            }

            if (string.IsNullOrWhiteSpace(request.BlueprintJson))
            {
                return BadRequest(new { success = false, message = "Dữ liệu BlueprintJson không được để trống." });
            }

            JObject blueprintObj;
            try
            {
                blueprintObj = JObject.Parse(request.BlueprintJson);
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = AppRuntimeHelper.FormatClientError("Cú pháp BlueprintJson không hợp lệ.", ex, "Canvas.Blueprint") });
            }

            // Nếu Blueprint chứa mảng pages trực tiếp, kiểm định toàn bộ phần tử qua CanvasPayloadValidator
            if (blueprintObj["pages"] is JArray bpPages && bpPages.Count > 0)
            {
                var syntheticEnvelope = new JObject
                {
                    ["schemaVersion"] = 2,
                    ["editor"] = "canvas",
                    ["designDocument"] = blueprintObj
                };
                var valRes = CanvasPayloadValidator.ValidateAndSanitize(syntheticEnvelope.ToString(Formatting.None));
                if (!valRes.IsValid || valRes.Root == null)
                {
                    return BadRequest(new { success = false, message = valRes.ErrorMessage ?? "Blueprint không vượt qua bước kiểm định hình học A4." });
                }
                blueprintObj = (valRes.Root["designDocument"] as JObject) ?? blueprintObj;
            }

            JObject themeObj;
            try
            {
                themeObj = !string.IsNullOrWhiteSpace(request.ThemeJson)
                    ? JObject.Parse(request.ThemeJson)
                    : new JObject
                    {
                        ["primaryColor"] = request.AccentColor ?? "#2563eb",
                        ["headingColor"] = "#0f172a",
                        ["textColor"] = "#334155",
                        ["mutedColor"] = "#64748b",
                        ["backgroundColor"] = "#ffffff",
                        ["headingFont"] = request.PrimaryFont ?? "Inter, sans-serif",
                        ["bodyFont"] = request.PrimaryFont ?? "Inter, sans-serif"
                    };
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = AppRuntimeHelper.FormatClientError("Cú pháp ThemeJson không hợp lệ.", ex, "Canvas.Theme") });
            }

            JObject? sampleObj = null;
            if (!string.IsNullOrWhiteSpace(request.SampleDataJson))
            {
                try
                {
                    sampleObj = JObject.Parse(request.SampleDataJson);
                }
                catch (Exception ex)
                {
                    return BadRequest(new { success = false, message = AppRuntimeHelper.FormatClientError("Cú pháp SampleDataJson không hợp lệ.", ex, "Canvas.SampleData") });
                }
            }

            var existing = await _context.CanvasTemplates
                .FirstOrDefaultAsync(t => t.TemplateKey == cleanKey);

            string templateName = !string.IsNullOrWhiteSpace(request.TemplateName)
                ? request.TemplateName.Trim()
                : (existing?.TemplateName ?? cleanKey);
            string category = !string.IsNullOrWhiteSpace(request.IndustryCategory)
                ? request.IndustryCategory.Trim()
                : (existing?.IndustryCategory ?? "Đa ngành nghề");
            string layoutType = !string.IsNullOrWhiteSpace(request.LayoutType)
                ? request.LayoutType.Trim()
                : (existing?.LayoutType ?? "single-column");
            string badge = !string.IsNullOrWhiteSpace(request.Badge)
                ? request.Badge.Trim()
                : (existing?.Badge ?? "Chuẩn ATS");
            string description = request.Description?.Trim() ?? existing?.Description ?? string.Empty;
            string primaryFont = !string.IsNullOrWhiteSpace(request.PrimaryFont)
                ? request.PrimaryFont.Trim()
                : (existing?.PrimaryFont ?? "Inter, sans-serif");
            string accentColor = !string.IsNullOrWhiteSpace(request.AccentColor)
                ? request.AccentColor.Trim()
                : (existing?.AccentColor ?? (themeObj["primaryColor"]?.ToString() ?? "#2563eb"));
            string? thumbnailSvg = !string.IsNullOrWhiteSpace(request.ThumbnailSvg)
                ? request.ThumbnailSvg
                : existing?.ThumbnailSvg;
            int sortOrder = request.SortOrder ?? existing?.SortOrder ?? 10;
            bool isPremium = request.IsPremium ?? existing?.IsPremium ?? false;

            var featuresArr = request.Features != null && request.Features.Length > 0
                ? new JArray(request.Features)
                : (!string.IsNullOrWhiteSpace(existing?.FeaturesJson) ? JArray.Parse(existing.FeaturesJson) : new JArray("Thiết kế chuẩn A4", "Tương thích ATS", "Hỗ trợ đổi màu chủ đề 1-click"));

            if (sampleObj == null && !string.IsNullOrWhiteSpace(existing?.SampleDataJson))
            {
                try { sampleObj = JObject.Parse(existing.SampleDataJson); } catch { }
            }

            // 1. Ghi file JSON chuẩn hóa vào Data/CanvasTemplates/<cleanKey>.json để đồng bộ Git & Seeding
            string templatesDir = Path.Combine(_env.ContentRootPath, "Data", "CanvasTemplates");
            if (!Directory.Exists(templatesDir))
            {
                Directory.CreateDirectory(templatesDir);
            }

            var fileJsonObj = new JObject
            {
                ["schemaVersion"] = 2,
                ["metadata"] = new JObject
                {
                    ["templateKey"] = cleanKey,
                    ["templateName"] = templateName,
                    ["industryCategory"] = category,
                    ["layoutType"] = layoutType,
                    ["badge"] = badge,
                    ["description"] = description,
                    ["primaryFont"] = primaryFont,
                    ["accentColor"] = accentColor,
                    ["isPremium"] = isPremium,
                    ["sortOrder"] = sortOrder,
                    ["features"] = featuresArr,
                    ["thumbnailSvg"] = thumbnailSvg ?? string.Empty
                },
                ["theme"] = themeObj,
                ["sampleData"] = sampleObj ?? new JObject(),
                ["blueprint"] = blueprintObj
            };

            string targetFilePath = Path.Combine(templatesDir, $"{cleanKey}.json");
            await System.IO.File.WriteAllTextAsync(targetFilePath, fileJsonObj.ToString(Formatting.Indented));

            // 2. Upsert vào bảng SQL CanvasTemplates
            if (existing == null)
            {
                existing = new CanvasTemplate
                {
                    TemplateKey = cleanKey,
                    TemplateName = templateName,
                    IndustryCategory = category,
                    LayoutType = layoutType,
                    Badge = badge,
                    Description = description,
                    PrimaryFont = primaryFont,
                    AccentColor = accentColor,
                    ThumbnailSvg = thumbnailSvg,
                    FeaturesJson = featuresArr.ToString(Formatting.None),
                    ThemeJson = themeObj.ToString(Formatting.None),
                    SampleDataJson = sampleObj?.ToString(Formatting.None),
                    BlueprintJson = blueprintObj.ToString(Formatting.None),
                    IsPremium = isPremium,
                    IsActive = true,
                    SortOrder = sortOrder,
                    UsageCount = 0,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };
                _context.CanvasTemplates.Add(existing);
            }
            else
            {
                existing.TemplateName = templateName;
                existing.IndustryCategory = category;
                existing.LayoutType = layoutType;
                existing.Badge = badge;
                existing.Description = description;
                existing.PrimaryFont = primaryFont;
                existing.AccentColor = accentColor;
                if (!string.IsNullOrWhiteSpace(thumbnailSvg)) existing.ThumbnailSvg = thumbnailSvg;
                existing.FeaturesJson = featuresArr.ToString(Formatting.None);
                existing.ThemeJson = themeObj.ToString(Formatting.None);
                if (sampleObj != null) existing.SampleDataJson = sampleObj.ToString(Formatting.None);
                existing.BlueprintJson = blueprintObj.ToString(Formatting.None);
                existing.IsPremium = isPremium;
                existing.SortOrder = sortOrder;
                existing.UpdatedAt = DateTime.Now;
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                templateId = existing.Id,
                templateKey = existing.TemplateKey,
                savedFile = $"Data/CanvasTemplates/{cleanKey}.json",
                message = $"Đã lưu mẫu '{templateName}' vào CSDL và xuất file JSON thành công."
            });
        }

        // ========================================================
        // 0.2. GET: /api/canvas-studio/my-list (Danh sách CV Canvas của người dùng cho Modal Xuất PDF & Chuyển nhanh)
        // ========================================================
        [HttpGet("my-list")]
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> GetMyCanvasResumes()
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            int currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập." });
            }

            var items = await _context.Resumes
                .AsNoTracking()
                .Include(r => r.CanvasDocument)
                .Where(r => r.UserID == currentUserId &&
                            (r.EditorType == "canvas" || (r.Title != null && r.Title.StartsWith("CV Canvas:"))))
                .OrderByDescending(r => r.UpdatedAt)
                .Take(30)
                .Select(r => new
                {
                    resumeId = r.ResumeID,
                    title = r.Title ?? "CV Canvas",
                    jobTitle = r.JobTitle ?? string.Empty,
                    targetCompanyName = r.TargetCompanyName ?? string.Empty,
                    pageCount = r.CanvasDocument != null ? r.CanvasDocument.PageCount : 1,
                    updatedAt = r.UpdatedAt
                })
                .ToListAsync();

            return Ok(new { success = true, items });
        }

        // ========================================================
        // 1. GET: /api/canvas-studio/data/{id}
        // ========================================================
        [HttpGet("data/{id}")]
        public async Task<IActionResult> GetData(int id)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            var resume = await _context.Resumes
                .Include(r => r.CanvasDocument)
                .Include(r => r.CanvasTemplate)
                .FirstOrDefaultAsync(r => r.ResumeID == id);

            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền truy cập CV này." });
            }

            bool isCanvasByCol = string.Equals(resume.EditorType, "canvas", StringComparison.OrdinalIgnoreCase);
            var editorKind = isCanvasByCol
                ? CVEditorKind.Canvas
                : CVEditorDiscriminator.GetEditorKind(resume.JsonContent, resume.Title);

            if (editorKind != CVEditorKind.Canvas)
            {
                if (editorKind == CVEditorKind.Vue || editorKind == CVEditorKind.Empty)
                {
                    return BadRequest(new
                    {
                        success = false,
                        code = "NEEDS_CLONE",
                        message = "Hồ sơ chưa được chuyển đổi sang Canvas Studio. Vui lòng tạo bản sao để chỉnh sửa bằng Canvas."
                    });
                }

                return BadRequest(new
                {
                    success = false,
                    code = "UNSUPPORTED_FORMAT",
                    message = "Định dạng hồ sơ không tương thích với trình thiết kế Canvas Studio."
                });
            }

            // Ghép dữ liệu nội dung từ Resumes.JsonContent với dữ liệu đồ họa từ bảng ResumeCanvasDocuments
            JObject composedData;
            if (!string.IsNullOrWhiteSpace(resume.JsonContent) && resume.JsonContent.Trim() != "{}")
            {
                try
                {
                    composedData = JObject.Parse(resume.JsonContent);
                }
                catch (Exception)
                {
                    return StatusCode(StatusCodes.Status500InternalServerError, new
                    {
                        success = false,
                        code = "CORRUPTED_JSON",
                        message = "Dữ liệu JSON của hồ sơ bị lỗi định dạng, không thể phân tích cú pháp an toàn. Hệ thống đã chặn tự động ghi đè để bảo vệ dữ liệu hiện có."
                    });
                }
            }
            else
            {
                composedData = GenerateInitialCanvasEnvelope(resume);
            }

            if (resume.CanvasDocument != null && !string.IsNullOrWhiteSpace(resume.CanvasDocument.PagesJson))
            {
                try
                {
                    composedData["schemaVersion"] = resume.CanvasDocument.SchemaVersion;
                    composedData["designDocument"] = JObject.Parse(resume.CanvasDocument.PagesJson);

                    if (!string.IsNullOrWhiteSpace(resume.CanvasDocument.ThemeConfigJson))
                    {
                        composedData["theme"] = JObject.Parse(resume.CanvasDocument.ThemeConfigJson);
                    }

                    if (!string.IsNullOrWhiteSpace(resume.CanvasDocument.UnplacedItemsJson))
                    {
                        composedData["unplacedItems"] = JArray.Parse(resume.CanvasDocument.UnplacedItemsJson);
                    }
                }
                catch (Exception)
                {
                    return StatusCode(StatusCodes.Status500InternalServerError, new
                    {
                        success = false,
                        code = "CORRUPTED_CANVAS_DOCUMENT",
                        message = "Cấu trúc trang thiết kế bị lỗi định dạng JSON."
                    });
                }
            }
            else if (composedData["designDocument"] == null)
            {
                composedData["designDocument"] = CanvasTemplateService.CreateEmptyDesignDocumentJson();
            }

            composedData["editor"] = "canvas";
            if (resume.CanvasTemplate != null)
            {
                composedData["metadata"] ??= new JObject();
                composedData["metadata"]!["templateKey"] ??= resume.CanvasTemplate.TemplateKey;
            }

            var envelope = new JObject
            {
                ["success"] = true,
                ["resumeId"] = resume.ResumeID,
                ["title"] = resume.Title,
                ["version"] = resume.Version,
                ["isDraft"] = resume.IsDraft,
                ["data"] = composedData
            };
            return Content(envelope.ToString(Formatting.None), "application/json");
        }

        // ========================================================
        // 2. POST: /api/canvas-studio/save/{id}
        // ========================================================
        [HttpPost("save/{id}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(3 * 1024 * 1024)]
        public async Task<IActionResult> SaveData(int id, [FromBody] CanvasSaveRequest request)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            if (request == null || string.IsNullOrWhiteSpace(request.JsonContent))
            {
                return BadRequest(new { success = false, message = "Dữ liệu lưu trữ không được để trống." });
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền chỉnh sửa CV này." });
            }

            if (!string.IsNullOrEmpty(request.SaveRequestId) &&
                _cache.TryGetValue($"CanvasSave_{id}_{request.SaveRequestId}", out int committedVersion))
            {
                return Ok(new { success = true, newVersion = committedVersion, idempotent = true });
            }

            bool isCanvasByCol = string.Equals(resume.EditorType, "canvas", StringComparison.OrdinalIgnoreCase);
            var dbEditorKind = isCanvasByCol
                ? CVEditorKind.Canvas
                : CVEditorDiscriminator.GetEditorKind(resume.JsonContent, resume.Title);

            if (dbEditorKind != CVEditorKind.Canvas)
            {
                return BadRequest(new
                {
                    success = false,
                    code = "NEEDS_CLONE",
                    message = "Không thể ghi đè định dạng Canvas lên hồ sơ hiện có. Vui lòng tạo bản sao riêng."
                });
            }

            // 1. Kiểm định Schema & làm sạch XSS
            var valResult = CanvasPayloadValidator.ValidateAndSanitize(request.JsonContent);
            if (!valResult.IsValid || valResult.Root == null)
            {
                return BadRequest(new { success = false, message = valResult.ErrorMessage ?? "Payload không hợp lệ." });
            }

            // 2. Sinh phép chiếu tương thích cho các Consumer AI/Search/Portfolio
            var projectedRoot = CanvasDataProjector.ProjectCanvasPayload(valResult.Root);

            // 3. Tách riêng dữ liệu đồ họa (lưu sang ResumeCanvasDocuments) khỏi dữ liệu nội dung nhẹ (lưu ở Resumes)
            int schemaVersion = (int?)projectedRoot["schemaVersion"] ?? 1;
            var designDocObj = (projectedRoot["designDocument"] as JObject) ?? CanvasTemplateService.CreateEmptyDesignDocumentJson();
            int pageCount = Math.Max(1, (designDocObj["pages"] as JArray)?.Count ?? 1);
            string pagesJson = designDocObj.ToString(Formatting.None);
            string? themeConfigJson = projectedRoot["theme"]?.ToString(Formatting.None);
            string? unplacedItemsJson = projectedRoot["unplacedItems"]?.ToString(Formatting.None);

            var lightContentObj = (JObject)projectedRoot.DeepClone();
            lightContentObj.Remove("designDocument");
            lightContentObj.Remove("theme");
            lightContentObj.Remove("unplacedItems");
            string sanitizedLightJson = lightContentObj.ToString(Formatting.None);

            // Tra cứu khóa ngoại CanvasTemplateId từ metadata.templateKey
            int? resolvedTemplateId = resume.CanvasTemplateId;
            string? tplKey = projectedRoot["metadata"]?["templateKey"]?.ToString();
            if (!string.IsNullOrWhiteSpace(tplKey))
            {
                var matchedTpl = await _context.CanvasTemplates
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => t.TemplateKey == tplKey.Trim());
                if (matchedTpl != null)
                {
                    resolvedTemplateId = matchedTpl.Id;
                }
            }

            string? fullName = resume.FullName;
            string? jobTitle = resume.JobTitle;
            string? email = resume.Email;
            string? phone = resume.Phone;
            string? address = resume.Address;
            string? summary = resume.Summary;

            if (projectedRoot["general"] is JObject gen)
            {
                fullName = System.Net.WebUtility.HtmlDecode(gen["fullName"]?.ToString() ?? fullName);
                jobTitle = System.Net.WebUtility.HtmlDecode(gen["jobTitle"]?.ToString() ?? jobTitle);
                email = System.Net.WebUtility.HtmlDecode(gen["email"]?.ToString() ?? email);
                phone = System.Net.WebUtility.HtmlDecode(gen["phone"]?.ToString() ?? phone);
                address = System.Net.WebUtility.HtmlDecode(gen["address"]?.ToString() ?? address);
                summary = System.Net.WebUtility.HtmlDecode(gen["summary"]?.ToString() ?? summary);
            }

            // Cập nhật tiêu đề CV an toàn khi người dùng đổi tên trên Studio (không thay đổi schema DB)
            string updatedTitle = resume.Title ?? "CV Canvas Studio";
            if (!string.IsNullOrWhiteSpace(request.Title))
            {
                string cleanTitle = request.Title.Replace("\r", " ").Replace("\n", " ").Trim();
                if (cleanTitle.Length > 150) cleanTitle = cleanTitle.Substring(0, 150).Trim();
                if (!string.IsNullOrWhiteSpace(cleanTitle))
                {
                    updatedTitle = cleanTitle;
                }
            }

            // 4. Thực thi Transaction nguyên tử trên cả Resumes, ResumeCanvasDocuments & ResumeSections
            int newVersion = request.ClientVersion + 1;
            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                int rows = await _context.Database.ExecuteSqlInterpolatedAsync(
                    $@"UPDATE Resumes 
                      SET Version = Version + 1, 
                          EditorType = 'canvas',
                          CanvasTemplateId = {resolvedTemplateId},
                          Title = {updatedTitle},
                          JsonContent = {sanitizedLightJson}, 
                          FullName = {fullName}, 
                          JobTitle = {jobTitle}, 
                          Email = {email}, 
                          Phone = {phone}, 
                          Address = {address}, 
                          Summary = {summary}, 
                          UpdatedAt = {DateTime.UtcNow} 
                      WHERE ResumeID = {id} AND Version = {request.ClientVersion}");

                if (rows == 0)
                {
                    await tx.RollbackAsync();

                    var currentResume = await _context.Resumes.AsNoTracking().FirstOrDefaultAsync(r => r.ResumeID == id);
                    if (currentResume == null)
                    {
                        return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
                    }

                    return StatusCode(StatusCodes.Status409Conflict, new
                    {
                        success = false,
                        message = "Xung đột phiên bản: CV đã được cập nhật từ một phiên làm việc khác. Vui lòng tải lại trang để tránh mất dữ liệu.",
                        serverVersion = currentResume.Version
                    });
                }

                // 5. Upsert bảng ResumeCanvasDocuments
                var existingCanvasDoc = await _context.ResumeCanvasDocuments.FirstOrDefaultAsync(d => d.ResumeID == id);
                if (existingCanvasDoc != null)
                {
                    existingCanvasDoc.SchemaVersion = schemaVersion;
                    existingCanvasDoc.ThemeConfigJson = themeConfigJson;
                    existingCanvasDoc.PagesJson = pagesJson;
                    existingCanvasDoc.UnplacedItemsJson = unplacedItemsJson;
                    existingCanvasDoc.PageCount = pageCount;
                    existingCanvasDoc.UpdatedAt = DateTime.UtcNow;
                }
                else
                {
                    _context.ResumeCanvasDocuments.Add(new ResumeCanvasDocument
                    {
                        ResumeID = id,
                        SchemaVersion = schemaVersion,
                        ThemeConfigJson = themeConfigJson,
                        PagesJson = pagesJson,
                        UnplacedItemsJson = unplacedItemsJson,
                        PageCount = pageCount,
                        UpdatedAt = DateTime.UtcNow
                    });
                }

                // 6. Reconcile ResumeSections
                var existingSections = await _context.ResumeSections.Where(s => s.ResumeID == id).ToListAsync();
                var processedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                void UpsertSectionRecord(string secId, string secType, JToken? isVisToken, JArray? itemsArr, ref int sortOrder)
                {
                    string targetType = !string.IsNullOrEmpty(secType) ? secType : secId;
                    if (string.IsNullOrEmpty(targetType)) return;

                    bool isVis = isVisToken == null || (bool?)isVisToken != false;
                    if (!isVis) return;

                    string contentJson = itemsArr?.ToString(Formatting.None) ?? "[]";
                    processedTypes.Add(targetType);

                    var existing = existingSections.FirstOrDefault(s =>
                        s.SectionType.Equals(targetType, StringComparison.OrdinalIgnoreCase));

                    if (existing != null)
                    {
                        existing.ContentJSON = contentJson;
                        existing.SortOrder = sortOrder++;
                    }
                    else
                    {
                        _context.ResumeSections.Add(new ResumeSection
                        {
                            ResumeID = id,
                            SectionType = targetType,
                            ContentJSON = contentJson,
                            SortOrder = sortOrder++
                        });
                    }
                }

                int order = 1;
                if (projectedRoot["sections"] is JArray sectionsArray)
                {
                    foreach (var secToken in sectionsArray)
                    {
                        if (secToken is not JObject secObj) continue;
                        string secId = secObj["id"]?.ToString() ?? "";
                        string secType = secObj["type"]?.ToString() ?? "";
                        UpsertSectionRecord(secId, secType, secObj["isVisible"], secObj["items"] as JArray, ref order);
                    }
                }
                else if (projectedRoot["sections"] is JObject sectionsDict)
                {
                    foreach (var prop in sectionsDict.Properties())
                    {
                        if (prop.Value is not JObject secObj) continue;
                        string secId = prop.Name;
                        string secType = secObj["type"]?.ToString() ?? secId;
                        UpsertSectionRecord(secId, secType, secObj["isVisible"], secObj["items"] as JArray, ref order);
                    }
                }

                var toRemove = existingSections.Where(s => !processedTypes.Contains(s.SectionType)).ToList();
                if (toRemove.Any())
                {
                    _context.ResumeSections.RemoveRange(toRemove);
                }

                // 7. Xóa cache CVEmbedding cũ để tái tạo embedding mới khi matching
                var cachedEmbeddings = await _context.CVEmbeddings.Where(e => e.ResumeID == id).ToListAsync();
                if (cachedEmbeddings.Any())
                {
                    _context.CVEmbeddings.RemoveRange(cachedEmbeddings);
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                if (!string.IsNullOrEmpty(request.SaveRequestId))
                {
                    _cache.Set($"CanvasSave_{id}_{request.SaveRequestId}", newVersion, TimeSpan.FromMinutes(5));
                }

                return Ok(new
                {
                    success = true,
                    newVersion = newVersion,
                    savedAt = DateTime.UtcNow.ToString("o")
                });
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    success = false,
                    message = AppRuntimeHelper.FormatClientError("Lỗi hệ thống khi lưu dữ liệu CV.", ex, "Canvas.SaveData")
                });
            }
        }

        // ========================================================
        // 3. POST: /api/canvas-studio/upload-asset/{resumeId}
        // ========================================================
        [HttpPost("upload-asset/{resumeId}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(4 * 1024 * 1024)]
        public async Task<IActionResult> UploadAsset(int resumeId, IFormFile file)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            if (file == null || file.Length == 0)
            {
                return BadRequest(new { success = false, message = "Vui lòng chọn tệp hình ảnh hợp lệ." });
            }

            if (file.Length > 3 * 1024 * 1024)
            {
                return BadRequest(new { success = false, message = "Dung lượng ảnh vượt quá giới hạn 3MB." });
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == resumeId);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền tải tài nguyên lên CV này." });
            }

            int currentUserId = GetCurrentUserId();

            var imgValidation = FileSecurityHelper.ValidateImage(file, maxBytes: 3 * 1024 * 1024);
            if (!imgValidation.IsValid)
            {
                return BadRequest(new { success = false, message = imgValidation.ErrorMessage ?? "Tệp ảnh không hợp lệ." });
            }
            string ext = imgValidation.SafeExtension;

            using var stream = file.OpenReadStream();
            if (TryGetImageDimensions(stream, ext, out int imgWidth, out int imgHeight))
            {
                if (imgWidth > 4096 || imgHeight > 4096)
                {
                    return BadRequest(new { success = false, message = $"Kích thước ảnh vượt quá giới hạn tối đa 4096 x 4096 pixel ({imgWidth}x{imgHeight})." });
                }
            }
            stream.Position = 0;

            string storageDir = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "canvas_assets", resumeId.ToString());
            if (!Directory.Exists(storageDir))
            {
                Directory.CreateDirectory(storageDir);
            }

            string safeFileName = $"{Guid.NewGuid():N}{ext}";
            string filePath = Path.Combine(storageDir, safeFileName);
            string relativePath = Path.Combine("App_Data", "uploads", "canvas_assets", resumeId.ToString(), safeFileName).Replace('\\', '/');
            string mimeType = ext switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" or ".jfif" => "image/jpeg",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                ".bmp" => "image/bmp",
                ".avif" => "image/avif",
                _ => "application/octet-stream"
            };

            using (var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            {
                await file.CopyToAsync(fileStream);
            }

            // Ghi nhận metadata vào bảng ResumeCanvasAssets
            string origName = Path.GetFileName(file.FileName);
            if (origName.Length > 250) origName = origName[..250];

            var assetRecord = new ResumeCanvasAsset
            {
                ResumeID = resumeId,
                UserID = currentUserId > 0 ? currentUserId : resume.UserID,
                OriginalFileName = string.IsNullOrWhiteSpace(origName) ? safeFileName : origName,
                StoredFileName = safeFileName,
                RelativePath = relativePath,
                MimeType = mimeType,
                FileSizeBytes = file.Length,
                CreatedAt = DateTime.UtcNow
            };
            _context.ResumeCanvasAssets.Add(assetRecord);
            await _context.SaveChangesAsync();

            string fileUrl = $"/api/canvas-studio/asset/{resumeId}/{safeFileName}";
            return Ok(new
            {
                success = true,
                assetId = assetRecord.AssetId,
                fileUrl = fileUrl,
                fileName = safeFileName
            });
        }

        // ========================================================
        // 4. GET: /api/canvas-studio/asset/{resumeId}/{fileName}
        // ========================================================
        [HttpGet("asset/{resumeId}/{fileName}")]
        public async Task<IActionResult> GetAsset(int resumeId, string fileName)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            string cleanFileName = Path.GetFileName(fileName);
            if (string.IsNullOrWhiteSpace(cleanFileName) || cleanFileName != fileName)
            {
                return BadRequest(new { success = false, message = "Tên tệp không hợp lệ." });
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == resumeId);
            if (resume == null)
            {
                return NotFound();
            }

            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume, allowPublicRead: true))
            {
                bool hasValidPrintToken = false;
                var printToken = Request.Query["printToken"].FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(printToken) &&
                    _cache.TryGetValue($"print_render_token:{printToken}", out (int ResumeId, int UserId, int[]? SelectedPages) tokenData) &&
                    tokenData.ResumeId == resumeId)
                {
                    hasValidPrintToken = true;
                }

                // Cho phép Nhà tuyển dụng xem ảnh đính kèm trong CV Canvas đã nộp vào tin tuyển dụng của công ty mình
                bool isAuthorizedRecruiter = false;
                if (!hasValidPrintToken && User.IsInRole("Recruiter"))
                {
                    var companyIdClaim = User.FindFirst("CompanyID")?.Value;
                    if (int.TryParse(companyIdClaim, out int recruiterCompanyId) && recruiterCompanyId > 0)
                    {
                        isAuthorizedRecruiter = await _context.Applications
                            .AnyAsync(a => a.ResumeID == resumeId && a.Job.CompanyID == recruiterCompanyId);
                    }
                }

                if (!hasValidPrintToken && !isAuthorizedRecruiter)
                {
                    return StatusCode(StatusCodes.Status403Forbidden);
                }
            }

            string filePath = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "canvas_assets", resumeId.ToString(), cleanFileName);
            if (!System.IO.File.Exists(filePath))
            {
                return NotFound();
            }

            string ext = Path.GetExtension(cleanFileName).ToLowerInvariant();
            string contentType = ext switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" or ".jfif" => "image/jpeg",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                ".bmp" => "image/bmp",
                ".avif" => "image/avif",
                _ => "application/octet-stream"
            };

            Response.Headers["Cache-Control"] = "private, max-age=86400";
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            return PhysicalFile(filePath, contentType);
        }

        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst("UserID")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(userIdClaim, out int uid) ? uid : 0;
        }

        private static bool ValidateRasterMagicBytes(byte[] header, string ext)
        {
            if (header.Length < 4) return false;

            if (ext == ".png")
            {
                return header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
            }

            if (ext == ".jpg" || ext == ".jpeg")
            {
                return header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
            }

            if (ext == ".webp")
            {
                return header.Length >= 12 &&
                       header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                       header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;
            }

            return false;
        }

        private static bool TryGetImageDimensions(Stream stream, string ext, out int width, out int height)
        {
            width = 0;
            height = 0;
            try
            {
                stream.Position = 0;
                if (ext == ".png")
                {
                    byte[] buf = new byte[24];
                    if (stream.Read(buf, 0, 24) == 24)
                    {
                        width = (buf[16] << 24) | (buf[17] << 16) | (buf[18] << 8) | buf[19];
                        height = (buf[20] << 24) | (buf[21] << 16) | (buf[22] << 8) | buf[23];
                        return width > 0 && height > 0;
                    }
                }
                else if (ext == ".webp")
                {
                    byte[] buf = new byte[32];
                    if (stream.Read(buf, 0, 32) >= 30)
                    {
                        string fourCc = System.Text.Encoding.ASCII.GetString(buf, 12, 4);
                        if (fourCc == "VP8 ")
                        {
                            width = ((buf[27] & 0x3F) << 8) | buf[26];
                            height = ((buf[29] & 0x3F) << 8) | buf[28];
                            return width > 0 && height > 0;
                        }
                        else if (fourCc == "VP8L")
                        {
                            uint b1 = buf[21], b2 = buf[22], b3 = buf[23], b4 = buf[24];
                            width = (int)(1 + (((b2 & 0x3F) << 8) | b1));
                            height = (int)(1 + (((b4 & 0x0F) << 10) | (b3 << 2) | ((b2 & 0xC0) >> 6)));
                            return width > 0 && height > 0;
                        }
                        else if (fourCc == "VP8X")
                        {
                            width = 1 + (buf[24] | (buf[25] << 8) | (buf[26] << 16));
                            height = 1 + (buf[27] | (buf[28] << 8) | (buf[29] << 16));
                            return width > 0 && height > 0;
                        }
                    }
                }
                else if (ext == ".jpg" || ext == ".jpeg" || ext == ".jfif")
                {
                    int b;
                    while ((b = stream.ReadByte()) != -1)
                    {
                        if (b == 0xFF)
                        {
                            int marker = stream.ReadByte();
                            if (marker == 0xC0 || marker == 0xC1 || marker == 0xC2)
                            {
                                stream.Seek(3, SeekOrigin.Current);
                                int h1 = stream.ReadByte();
                                int h2 = stream.ReadByte();
                                int w1 = stream.ReadByte();
                                int w2 = stream.ReadByte();
                                if (h1 != -1 && h2 != -1 && w1 != -1 && w2 != -1)
                                {
                                    height = (h1 << 8) | h2;
                                    width = (w1 << 8) | w2;
                                    return width > 0 && height > 0;
                                }
                            }
                            else if (marker != 0x00 && marker != 0xFF && (marker < 0xD0 || marker > 0xD9))
                            {
                                int len1 = stream.ReadByte();
                                int len2 = stream.ReadByte();
                                if (len1 != -1 && len2 != -1)
                                {
                                    int len = (len1 << 8) | len2;
                                    if (len > 2) stream.Seek(len - 2, SeekOrigin.Current);
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                stream.Position = 0;
            }
            return false;
        }

        private static JObject GenerateInitialCanvasEnvelope(Resume resume)
        {
            return new JObject
            {
                ["schemaVersion"] = 1,
                ["editor"] = "canvas",
                ["general"] = new JObject
                {
                    ["fullName"] = resume.FullName ?? "NGUYỄN VĂN AN",
                    ["jobTitle"] = resume.JobTitle ?? "Kỹ Sư Phần Mềm Cao Cấp",
                    ["email"] = resume.Email ?? "an.nguyen@example.com",
                    ["phone"] = resume.Phone ?? "0912 345 678",
                    ["address"] = resume.Address ?? "Hà Nội, Việt Nam",
                    ["summary"] = resume.Summary ?? "Hơn 5 năm kinh nghiệm phát triển phần mềm kiến trúc phân tán."
                },
                ["skills"] = new JArray(),
                ["work"] = new JArray(),
                ["sections"] = new JArray
                {
                    new JObject
                    {
                        ["id"] = "experience",
                        ["type"] = "experience",
                        ["title"] = "Kinh nghiệm làm việc",
                        ["isVisible"] = true,
                        ["items"] = new JArray()
                    },
                    new JObject
                    {
                        ["id"] = "skills",
                        ["type"] = "skills",
                        ["title"] = "Kỹ năng chuyên môn",
                        ["isVisible"] = true,
                        ["items"] = new JArray()
                    }
                },
                ["designDocument"] = CanvasTemplateService.CreateEmptyDesignDocumentJson(),
                ["metadata"] = new JObject
                {
                    ["templateKey"] = "modern-minimalist",
                    ["needsInitialLayout"] = true,
                    ["updatedAt"] = DateTime.UtcNow.ToString("o")
                }
            };
        }

        // ========================================================
        // 5. POST: /api/canvas-studio/translate/{id}
        // ========================================================
        [HttpPost("translate/{id}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> Translate(int id, [FromBody] CanvasTranslateRequest request)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            var targetLang = request?.TargetLanguage?.Trim()?.ToLowerInvariant();
            if (targetLang is not ("vi" or "en" or "ja" or "ko" or "zh"))
            {
                return BadRequest(new { success = false, message = "Vui lòng chọn ngôn ngữ đích hợp lệ ('vi', 'en', 'ja', 'ko' hoặc 'zh')." });
            }

            if (request == null || request.ClientVersion < 0)
            {
                return BadRequest(new { success = false, message = "ClientVersion không hợp lệ." });
            }

            var resume = await _context.Resumes
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.ResumeID == id);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            int currentUserId = GetCurrentUserId();
            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền dịch hồ sơ này." });
            }

            // AI-02: Kiểm tra hạn mức sử dụng AI theo ngày
            bool isProTranslate = false;
            if (_aiQuotaService != null)
            {
                var quota = await _aiQuotaService.CheckQuotaAsync(currentUserId, User);
                if (!quota.Allowed)
                {
                    return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, message = quota.Message });
                }
                isProTranslate = quota.IsPro;
            }

            bool isCanvas = string.Equals(resume.EditorType, "canvas", StringComparison.OrdinalIgnoreCase)
                || CVEditorDiscriminator.GetEditorKind(resume.JsonContent, resume.Title) == CVEditorKind.Canvas;
            if (!isCanvas)
            {
                return BadRequest(new { success = false, message = "Tính năng này chỉ hỗ trợ hồ sơ CV Canvas Studio." });
            }

            if (string.IsNullOrWhiteSpace(resume.JsonContent))
            {
                return BadRequest(new { success = false, message = "Hồ sơ không có nội dung để dịch." });
            }

            JObject envelope;
            try
            {
                envelope = JObject.Parse(resume.JsonContent);
                if (resume.CanvasDocument != null && !string.IsNullOrWhiteSpace(resume.CanvasDocument.PagesJson))
                {
                    envelope["designDocument"] = JObject.Parse(resume.CanvasDocument.PagesJson);
                }
            }
            catch (Exception)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, code = "CORRUPTED_JSON", message = "Dữ liệu CV bị lỗi định dạng." });
            }

            var designPages = envelope["designDocument"]?["pages"] as JArray;
            HashSet<int>? allowedPageSet = (designPages != null && request?.PageIndices != null && request.PageIndices.Length > 0)
                ? request.PageIndices.Where(p => p >= 0 && p < designPages.Count).ToHashSet()
                : null;
            if (allowedPageSet != null && allowedPageSet.Count == 0)
            {
                allowedPageSet = null;
            }

            // Gom trực tiếp các text node trên trang được chọn để không dịch nhầm sang trang khác
            var toTranslate = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var nodeRefs = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
            if (designPages != null && designPages.Count > 0)
            {
                int nodeSeq = 0;
                for (int pgIdx = 0; pgIdx < designPages.Count; pgIdx++)
                {
                    if (allowedPageSet != null && !allowedPageSet.Contains(pgIdx)) continue;
                    if (designPages[pgIdx] is not JObject pg || pg["elements"] is not JArray els) continue;

                    foreach (var el in els.OfType<JObject>())
                    {
                        if (!string.Equals(el["type"]?.ToString(), "text", StringComparison.OrdinalIgnoreCase)) continue;
                        if (el["isHidden"]?.Value<bool>() == true) continue;

                        string? bTarget = el["binding"]?["target"]?.ToString();
                        if (string.Equals(bTarget, "general.fullName", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(bTarget, "general.email", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(bTarget, "general.phone", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        string txt = (el["text"]?.ToString() ?? string.Empty).Trim();
                        if (txt.Length < 2 || txt.Contains('@')) continue;

                        string key = $"n{nodeSeq++}";
                        toTranslate[key] = txt.Length > 600 ? txt[..600] : txt;
                        nodeRefs[key] = el;
                        if (toTranslate.Count >= 60) break;
                    }
                    if (toTranslate.Count >= 60) break;
                }
            }

            bool usedFallbackEnvelopeExtract = false;
            if (!toTranslate.Any() && allowedPageSet == null)
            {
                var legacyMap = CanvasTranslationService.ExtractTranslatableFields(envelope);
                foreach (var kv in legacyMap)
                {
                    toTranslate[kv.Key] = kv.Value;
                }
                usedFallbackEnvelopeExtract = toTranslate.Count > 0;
            }

            if (!toTranslate.Any())
            {
                return Ok(new { success = true, message = "Không có trường văn bản cần dịch.", data = envelope });
            }

            var translatedMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string apiProvider = "AI Gateway";
            if (_aiService != null)
            {
                try
                {
                    const int batchSize = 20;
                    var entries = toTranslate.ToList();
                    int totalPromptTokens = 0;
                    int totalCompletionTokens = 0;
                    int totalLatencyMs = 0;
                    decimal totalCostUsd = 0m;
                    string lastModelName = "";
                    string systemInstruction = "Bạn là dịch giả chuyên nghiệp cho CV CNTT quốc tế. Giữ nguyên key JSON, giữ tên riêng, email, SĐT, URL và tên công nghệ. Chỉ trả về JSON object thô hợp lệ.";

                    for (int i = 0; i < entries.Count; i += batchSize)
                    {
                        var chunk = entries.Skip(i).Take(batchSize).ToDictionary(k => k.Key, v => v.Value);
                        string prompt = CanvasTranslationService.BuildTranslationPrompt(chunk, targetLang);

                        var aiMeta = await _aiService.GenerateContentWithMetadataAsync(prompt, isProTranslate, systemInstruction, 0.2, true);
                        totalPromptTokens += aiMeta.PromptTokens;
                        totalCompletionTokens += aiMeta.CompletionTokens;
                        totalLatencyMs += (int)aiMeta.LatencyMs;
                        totalCostUsd += aiMeta.EstimatedCostUsd;
                        if (!string.IsNullOrWhiteSpace(aiMeta.ModelId)) lastModelName = aiMeta.ModelId;
                        if (aiMeta.IsError)
                        {
                            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = aiMeta.Content });
                        }

                        if (!string.IsNullOrWhiteSpace(aiMeta.ProviderLabel))
                        {
                            apiProvider = aiMeta.ProviderLabel;
                        }

                        string aiResponse = (aiMeta.Content ?? string.Empty).Trim();
                        if (aiResponse.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
                        {
                            aiResponse = aiResponse.Substring(7);
                        }
                        else if (aiResponse.StartsWith("```"))
                        {
                            aiResponse = aiResponse.Substring(3);
                        }
                        if (aiResponse.EndsWith("```"))
                        {
                            aiResponse = aiResponse.Substring(0, aiResponse.Length - 3);
                        }
                        aiResponse = aiResponse.Trim();

                        var parsedAi = JObject.Parse(aiResponse);
                        foreach (var prop in parsedAi.Properties())
                        {
                            string val = prop.Value?.ToString() ?? "";
                            if (!string.IsNullOrWhiteSpace(val))
                            {
                                translatedMap[prop.Name] = val.Trim();
                            }
                        }
                    }

                    try
                    {
                        int usedTok = totalPromptTokens + totalCompletionTokens;
                        var aiLog = new AILog
                        {
                            UserID = currentUserId,
                            RequestType = "canvas_studio_translate",
                            InputText = $"Translate {toTranslate.Count} fields to {targetLang}",
                            OutputText = "Successfully translated Canvas Studio text fields.",
                            UsedTokens = usedTok,
                            ApiProvider = apiProvider,
                            ModelName = string.IsNullOrWhiteSpace(lastModelName) ? null : lastModelName,
                            PromptTokens = totalPromptTokens,
                            CompletionTokens = totalCompletionTokens,
                            LatencyMs = totalLatencyMs,
                            EstimatedCostUsd = totalCostUsd,
                            IsSuccess = true,
                            CreatedAt = DateTime.Now
                        };
                        _context.AILogs.Add(aiLog);
                    }
                    catch (Exception) { }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[CanvasStudioTranslate] Lỗi AI Service: {ex.Message}");
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Dịch vụ AI hiện không khả dụng hoặc trả về JSON chưa hợp lệ. Vui lòng thử lại." });
                }
            }

            if (usedFallbackEnvelopeExtract)
            {
                CanvasTranslationService.ApplyTranslations(envelope, translatedMap, targetLang);
            }
            else
            {
                var generalObj = envelope["general"] as JObject ?? new JObject();
                envelope["general"] = generalObj;
                var sectionsToken = envelope["sections"] ?? new JArray();
                envelope["sections"] = sectionsToken;

                // Khi chỉ dịch 1 phần số trang: KHÔNG ghi đè general/sections dùng chung & gỡ binding để tránh lan sang trang khác
                bool isPartialPageTranslate = allowedPageSet != null && designPages != null && allowedPageSet.Count < designPages.Count;

                foreach (var kv in translatedMap)
                {
                    if (string.IsNullOrWhiteSpace(kv.Value) || !nodeRefs.TryGetValue(kv.Key, out var el)) continue;
                    string cleanVal = kv.Value.Trim();
                    el["text"] = cleanVal;
                    if (isPartialPageTranslate)
                    {
                        el.Remove("binding");
                    }
                    else
                    {
                        string? bTarget = el["binding"]?["target"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(bTarget))
                        {
                            UpdateBoundDataValue(generalObj, sectionsToken, bTarget, cleanVal);
                        }
                    }
                }
            }

            CanvasDataProjector.ProjectCanvasPayload(envelope);

            envelope["metadata"] ??= new JObject();
            envelope["metadata"]!["updatedAt"] = DateTime.UtcNow.ToString("o");
            envelope["metadata"]!["lastTranslatedLanguage"] = targetLang;

            // Tách bản JSON nhẹ lưu DB trước khi gắn các khóa phản hồi API (success, provider, version)
            var translatedDesignDoc = envelope["designDocument"] as JObject;
            var lightTranslatedObj = (JObject)envelope.DeepClone();
            lightTranslatedObj.Remove("designDocument");
            lightTranslatedObj.Remove("theme");
            lightTranslatedObj.Remove("unplacedItems");

            string translatedLightJson = lightTranslatedObj.ToString(Formatting.None);
            string? jobTitle = envelope["general"]?["jobTitle"]?.ToString() ?? resume.JobTitle;
            string? summary = envelope["general"]?["summary"]?.ToString() ?? resume.Summary;

            int newVersion = (request?.ClientVersion ?? resume.Version) + 1;
            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                int targetClientVersion = request?.ClientVersion ?? resume.Version;
                int rows = await _context.Database.ExecuteSqlInterpolatedAsync(
                    $@"UPDATE Resumes
                      SET Version = Version + 1,
                          EditorType = 'canvas',
                          JsonContent = {translatedLightJson},
                          JobTitle = {jobTitle},
                          Summary = {summary},
                          UpdatedAt = {DateTime.UtcNow}
                      WHERE ResumeID = {id} AND Version = {targetClientVersion}");

                if (rows == 0)
                {
                    await tx.RollbackAsync();
                    var currentResume = await _context.Resumes.AsNoTracking().FirstOrDefaultAsync(r => r.ResumeID == id);
                    if (currentResume == null)
                    {
                        return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
                    }

                    return StatusCode(StatusCodes.Status409Conflict, new
                    {
                        success = false,
                        code = "VERSION_CONFLICT",
                        serverVersion = currentResume.Version,
                        message = "Tài liệu đã được cập nhật ở phiên làm việc khác. Vui lòng tải lại trang để dịch trên bản mới nhất."
                    });
                }

                if (translatedDesignDoc != null)
                {
                    if (resume.CanvasDocument != null)
                    {
                        resume.CanvasDocument.PagesJson = translatedDesignDoc.ToString(Formatting.None);
                        resume.CanvasDocument.UpdatedAt = DateTime.UtcNow;
                    }
                    else
                    {
                        _context.ResumeCanvasDocuments.Add(new ResumeCanvasDocument
                        {
                            ResumeID = id,
                            SchemaVersion = 1,
                            PagesJson = translatedDesignDoc.ToString(Formatting.None),
                            PageCount = Math.Max(1, (translatedDesignDoc["pages"] as JArray)?.Count ?? 1),
                            UpdatedAt = DateTime.UtcNow
                        });
                    }
                    await _context.SaveChangesAsync();
                }

                await tx.CommitAsync();
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi hệ thống khi lưu bản dịch.", ex, "Canvas.Translate") });
            }

            envelope["success"] = true;
            envelope["provider"] = apiProvider;
            envelope["version"] = newVersion;
            return Content(envelope.ToString(Formatting.None), "application/json");
        }

        // ========================================================
        // 6. POST: /api/canvas-studio/ai/rewrite-bullet/{id}
        // ========================================================
        [HttpPost("ai/rewrite-bullet/{id}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> RewriteBullet(int id, [FromBody] CanvasRewriteBulletRequest request)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            if (string.IsNullOrWhiteSpace(request?.BulletText))
            {
                return BadRequest(new { success = false, message = "Nội dung cần viết lại không được để trống." });
            }

            string cleanBullet = request.BulletText.Trim();
            if (cleanBullet.Length > 800)
            {
                cleanBullet = cleanBullet[..800].Trim();
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            int currentUserId = GetCurrentUserId();
            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền chỉnh sửa hồ sơ này." });
            }

            // AI-02: Kiểm tra hạn mức sử dụng AI theo ngày
            bool isProRewrite = false;
            if (_aiQuotaService != null)
            {
                var quota = await _aiQuotaService.CheckQuotaAsync(currentUserId, User);
                if (!quota.Allowed)
                {
                    return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, message = quota.Message });
                }
                isProRewrite = quota.IsPro;
            }

            if (_aiService == null)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Dịch vụ AI chưa được khởi tạo." });
            }

            string safeJobTitle = string.IsNullOrWhiteSpace(request.JobTitle) ? "Chuyên viên" : request.JobTitle.Replace("\r", " ").Replace("\n", " ").Trim();
            if (safeJobTitle.Length > 100) safeJobTitle = safeJobTitle[..100].Trim();

            string normalizedSection = (request.SectionType ?? "general").Trim().ToLowerInvariant();
            string normalizedStyle = (request.Style ?? "star").Trim().ToLowerInvariant();

            string styleDirective = normalizedStyle switch
            {
                "concise" => "Súc tích, ngắn gọn hết mức (loại bỏ từ thừa, đi thẳng vào kỹ năng/kết quả cốt lõi).",
                "technical" => "Chuyên sâu kỹ thuật: giữ và làm rõ tên công nghệ, kiến trúc hoặc cách triển khai CÓ TRONG <INPUT>.",
                "professional" => "Chuyên nghiệp, ngôn từ chuẩn tuyển dụng & súc tích bậc cao.",
                "impact" => "Mạnh mẽ, nhấn mạnh tác động & vai trò chủ động bằng động từ hành động (không tự bịa số liệu).",
                "executive" => "Chuyên nghiệp, ngôn từ chuẩn tuyển dụng & súc tích bậc cao.",
                _ => "Theo tinh thần STAR/chuyên nghiệp, rõ ngữ cảnh và hành động kỹ thuật."
            };

            string sectionDirective = normalizedSection switch
            {
                "summary" => "Đây là đoạn MỤC TIÊU / TÓM TẮT NGHỀ NGHIỆP (Summary). Viết tối đa 2-4 câu ngắn, mạch lạc theo ngôi ẩn hoặc ngôi thứ nhất gián tiếp (không bắt đầu bằng 'Tôi tên là' nếu đoạn gốc không dùng).",
                "skills" => "Đây là mục KỸ NĂNG (Skills). Gom nhóm hoặc liệt kê sạch sẽ, đúng tên công nghệ CÓ TRONG <INPUT>, giữ cấu trúc dấu phẩy hoặc gạch đầu dòng • rõ ràng.",
                "education" => "Đây là mục HỌC VẤN (Education). Chuẩn hóa tên trường, ngành học, thời gian và thành tích CÓ TRONG <INPUT>, không biến thành mô tả công việc.",
                "project" => "Đây là mô tả DỰ ÁN (Project). Giữ nguyên tên dự án và công nghệ CÓ TRONG <INPUT>, diễn đạt rõ vai trò và kết quả thực tế.",
                "experience" => "Đây là mô tả KINH NGHIỆM LÀM VIỆC (Experience). Bắt đầu bằng động từ hành động mạnh, nêu rõ công việc và kết quả từ <INPUT>.",
                _ => "Giữ đúng ngữ cảnh và định dạng mục hiện tại của đoạn <INPUT>."
            };

            string customNote = string.IsNullOrWhiteSpace(request.CustomInstruction)
                ? string.Empty
                : $"\n- YÊU CẦU THÊM CỦA ỨNG VIÊN: {request.CustomInstruction.Trim().Replace("<", "").Replace(">", "")}";

            string cvHint = string.IsNullOrWhiteSpace(request.CvContext)
                ? string.Empty
                : $"\nNgữ cảnh bổ sung từ CV (CHỈ dùng để hiểu ngành/ngôn ngữ, KHÔNG chép từ khóa từ đây vào bản viết lại nếu <INPUT> không nhắc tới): {request.CvContext.Trim()[..Math.Min(request.CvContext.Trim().Length, 400)]}";

            string prompt = $@"Ứng viên đang ứng tuyển vị trí: '{safeJobTitle}'.
Loại mục CV: {normalizedSection}. {sectionDirective}
Phong cách viết lại: {styleDirective}{customNote}{cvHint}

<INPUT>
{cleanBullet}
</INPUT>

QUY TẮC NGHIÊM NGẶT (STRICT GROUNDING & OUTPUT FORMAT):
1. CHỈ ĐƯỢC viết lại nội dung nằm bên trong cặp thẻ <INPUT>...</INPUT>. Tuyệt đối KHÔNG sao chép kỹ năng hay chi tiết từ ngữ cảnh khác nếu <INPUT> không đề cập.
2. KHÔNG tự bịa đặt số liệu (%, KPI, doanh thu), tên công nghệ, dự án hoặc thành tích mới không có trong <INPUT>.
3. Giữ nguyên ngôn ngữ của <INPUT> (nếu tiếng Việt giữ tiếng Việt, nếu tiếng Anh giữ tiếng Anh), trừ khi yêu cầu thêm chỉ định dịch.
4. Nếu đoạn gốc có nhiều dòng hoặc nhiều gạch đầu dòng, giữ xuống dòng rõ ràng bằng '\n' (dùng ký tự `• ` nếu là danh sách).
5. CHỈ TRẢ VỀ ĐÚNG ĐOẠN VĂN BẢN ĐÃ VIẾT LẠI. Không lời chào, không giải thích, không tiêu đề ('Bản viết lại:', 'Đề xuất:'), không bọc dấu ngoặc kép hoặc markdown ```.";

            string systemInstruction = "Bạn là chuyên gia biên tập CV IT chuẩn ATS. Nhiệm vụ: chỉ viết lại đúng đoạn văn bản trong thẻ <INPUT>, tuyệt đối không thêm lời dẫn hay thông tin bịa đặt bên ngoài.";

            if (_aiService == null)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Dịch vụ AI chưa được khởi tạo trên máy chủ." });
            }

            try
            {
                // Đồng bộ hoàn toàn theo cấu hình /Admin/GeminiConfig (Local Ollama -> dự phòng Groq hoặc Cloud API đã chọn)
                var aiRes = await _aiService.GenerateContentWithMetadataAsync(
                    prompt,
                    isProRewrite,
                    systemInstruction,
                    0.35,
                    responseJson: false);

                if (aiRes.IsError || string.IsNullOrWhiteSpace(aiRes.Content))
                {
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                    {
                        success = false,
                        message = string.IsNullOrWhiteSpace(aiRes.Content)
                            ? "Không thể sinh nội dung từ AI. Vui lòng thử lại sau."
                            : aiRes.Content
                    });
                }

                string suggested = CleanRewrittenOutput(aiRes.Content);
                string apiProvider = string.IsNullOrWhiteSpace(aiRes.ProviderLabel) ? "AI Gateway" : aiRes.ProviderLabel;

                if (string.IsNullOrWhiteSpace(suggested))
                {
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Không thể sinh nội dung từ AI. Vui lòng thử lại sau." });
                }

                try
                {
                    int pTok = aiRes.PromptTokens > 0 ? aiRes.PromptTokens : (prompt.Length / 4);
                    int cTok = aiRes.CompletionTokens > 0 ? aiRes.CompletionTokens : (suggested.Length / 4);
                    var aiLog = new AILog
                    {
                        UserID = currentUserId,
                        RequestType = "canvas_studio_bullet_rewrite",
                        InputText = cleanBullet,
                        OutputText = suggested,
                        UsedTokens = pTok + cTok,
                        ApiProvider = apiProvider,
                        ModelName = string.IsNullOrWhiteSpace(aiRes.ModelId) ? null : aiRes.ModelId,
                        PromptTokens = pTok,
                        CompletionTokens = cTok,
                        LatencyMs = (int)aiRes.LatencyMs,
                        EstimatedCostUsd = aiRes.EstimatedCostUsd,
                        IsSuccess = true,
                        CreatedAt = DateTime.Now
                    };
                    _context.AILogs.Add(aiLog);
                    await _context.SaveChangesAsync();
                }
                catch (Exception) { }

                return Ok(new
                {
                    success = true,
                    provider = apiProvider,
                    originalText = request.BulletText,
                    suggestedText = suggested
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CanvasStudioRewrite] Lỗi AI Service: {ex.Message}");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Dịch vụ AI đang bận. Vui lòng thử lại sau." });
            }
        }

        // ========================================================
        // 7. POST: /api/canvas-studio/export-pdf/{id} (Xuất PDF Vector A4 qua Playwright)
        // ========================================================
        [HttpPost("export-pdf/{id}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ExportPdf(int id, [FromBody] CanvasExportPdfRequest? request)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            var resume = await _context.Resumes
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.ResumeID == id);
            if (resume == null)
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });

            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền xuất PDF hồ sơ này." });

            // Tạo one-time printToken sống 45s để Playwright render trang PrintRender nội bộ
            string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
            _cache.Set($"print_render_token:{token}", (resume.ResumeID, resume.UserID, request?.SelectedPages), TimeSpan.FromSeconds(45));

            // Ưu tiên loopback 127.0.0.1:{LocalPort} khi HTTP để tránh lỗi DNS/proxy tương tự chuẩn Docker, bật IgnoreHTTPSErrors nếu HTTPS
            bool isHttpLoopback = string.Equals(Request.Scheme, "http", StringComparison.OrdinalIgnoreCase)
                                  && HttpContext.Connection.LocalPort > 0;
            string origin = isHttpLoopback
                ? $"http://127.0.0.1:{HttpContext.Connection.LocalPort}"
                : $"{Request.Scheme}://{Request.Host}";
            string renderUrl = $"{origin}/Resume/PrintRender/{resume.ResumeID}?token={token}";

            await PlaywrightPdfGate.WaitAsync();
            try
            {
                using var playwright = await Playwright.CreateAsync();
                await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
                {
                    Headless = true,
                    Args = new[] { "--no-sandbox", "--disable-setuid-sandbox", "--disable-dev-shm-usage" }
                });

                await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
                {
                    ViewportSize = new ViewportSize { Width = 794, Height = 1123 },
                    IgnoreHTTPSErrors = !isHttpLoopback
                });
                var page = await context.NewPageAsync();

                await page.GotoAsync(renderUrl, new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.NetworkIdle,
                    Timeout = 30000
                });

                await page.WaitForFunctionAsync("() => window.__SCV_PRINT_READY === true", null, new PageWaitForFunctionOptions
                {
                    Timeout = 15000
                });

                byte[] pdfBytes = await page.PdfAsync(new PagePdfOptions
                {
                    Format = "A4",
                    PrintBackground = true,
                    PreferCSSPageSize = true,
                    Margin = new Margin { Top = "0", Right = "0", Bottom = "0", Left = "0" }
                });

                // Xác thực chữ ký %PDF- trước khi trả file về trình duyệt
                bool hasPdfSignature = pdfBytes.Length >= 5 &&
                    pdfBytes[0] == 0x25 && pdfBytes[1] == 0x50 && pdfBytes[2] == 0x44 && pdfBytes[3] == 0x46 && pdfBytes[4] == 0x2D;
                if (!hasPdfSignature)
                    throw new InvalidOperationException("Dữ liệu PDF xuất ra không chứa chữ ký %PDF- hợp lệ.");

                string rawName = string.IsNullOrWhiteSpace(request?.FileName)
                    ? (string.IsNullOrWhiteSpace(resume.Title) ? $"SmartCV_{resume.ResumeID}" : resume.Title)
                    : request.FileName.Trim();
                string safeName = System.Text.RegularExpressions.Regex.Replace(rawName, @"[^a-zA-Z0-9_\-\.\u00C0-\u1EF9 ]+", "_").Trim('_');
                if (string.IsNullOrWhiteSpace(safeName)) safeName = $"SmartCV_{resume.ResumeID}";
                if (!safeName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) safeName += ".pdf";

                return File(pdfBytes, "application/pdf", safeName);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CanvasStudioExportPdf] Lỗi Playwright: {ex.Message}");
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    success = false,
                    message = "Không thể xuất PDF bằng Playwright. Vui lòng kiểm tra trình duyệt Chromium Playwright trên máy chủ."
                });
            }
            finally
            {
                PlaywrightPdfGate.Release();
            }
        }

        // Làm sạch câu trả lời AI Rewrite (gỡ lời dẫn, markdown/thẻ XML và khoảng trắng thừa) nhưng giữ nguyên xuống dòng nội dung
        private static string CleanRewrittenOutput(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string s = raw.Trim();
            s = System.Text.RegularExpressions.Regex.Replace(s, @"^```[a-zA-Z]*\s*", string.Empty);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\s*```$", string.Empty);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"</?(?:INPUT|OUTPUT|REWRITE)[^>]*>", string.Empty, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"^(?:Bản\s*viết\s*lại|Đề\s*xuất|Gợi\s*ý|Suggested\s*Rewrite|Output)\s*[:：]\s*", string.Empty, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            s = s.Trim().Trim('"', '\'', '`').Trim();
            return s;
        }

        // ========================================================
        // 8. POST: /api/canvas-studio/ai/tailor-clone/{id} (Nhân bản CV 2 chế độ: Bản mới hoặc Trang tiếp theo)
        // ========================================================
        [HttpPost("ai/tailor-clone/{id}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> TailorClone(int id, [FromBody] CanvasTailorCloneRequest request)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            var source = await _context.Resumes
                .Include(r => r.CanvasDocument)
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.ResumeID == id);
            if (source == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy bản CV gốc của bạn." });
            }

            int currentUserId = GetCurrentUserId();
            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, source))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền nhân bản hồ sơ này." });
            }

            bool useAi = request?.UseAiTailor == true;
            string mode = string.Equals(request?.DestinationMode, "next_page", StringComparison.OrdinalIgnoreCase)
                ? "next_page"
                : "new_resume";

            string targetRole = (request?.TargetRole ?? string.Empty).Trim();
            string? targetCompanyName = null;
            string? jdText = null;
            int? validJobId = null;

            if (request?.TargetJobId.HasValue == true && request.TargetJobId.Value > 0)
            {
                var job = await _context.Jobs
                    .Include(j => j.Company)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(j => j.JobID == request.TargetJobId.Value && j.Status == 1);
                if (job != null)
                {
                    validJobId = job.JobID;
                    targetCompanyName = job.Company?.Name;
                    if (string.IsNullOrWhiteSpace(targetRole))
                    {
                        targetRole = job.Title;
                    }
                    jdText = string.Join("\n", new[] { job.Title, job.Company?.Name, job.Description, job.Requirements }
                        .Where(s => !string.IsNullOrWhiteSpace(s)));
                }
            }

            if (useAi && string.IsNullOrWhiteSpace(targetRole) && string.IsNullOrWhiteSpace(request?.NewInfoNotes))
            {
                return BadRequest(new { success = false, message = "Vui lòng chọn 1 việc làm, nhập vị trí mục tiêu hoặc nhập thông tin muốn AI điều chỉnh (hoặc tắt công tắc AI để sao chép nguyên mẫu)." });
            }

            bool isProUser = false;
            if (_aiQuotaService != null && useAi)
            {
                var quota = await _aiQuotaService.CheckQuotaAsync(currentUserId, User);
                if (!quota.Allowed)
                {
                    return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, message = quota.Message });
                }
                isProUser = quota.IsPro;
            }
            else if (mode == "new_resume")
            {
                var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserId);
                isProUser = user?.IsPro ?? false;
            }

            if (mode == "new_resume")
            {
                int totalCvCount = await _context.Resumes.CountAsync(r => r.UserID == currentUserId);
                int maxTotalResumes = isProUser ? 50 : 10;
                if (totalCvCount >= maxTotalResumes)
                {
                    return BadRequest(new { success = false, message = $"Tài khoản của bạn đã đạt giới hạn {maxTotalResumes} hồ sơ CV. Vui lòng xóa bớt CV không dùng để tạo thêm." });
                }
            }

            JObject envelope;
            try
            {
                envelope = string.IsNullOrWhiteSpace(source.JsonContent)
                    ? new JObject()
                    : JObject.Parse(source.JsonContent);
                if (source.CanvasDocument != null && !string.IsNullOrWhiteSpace(source.CanvasDocument.PagesJson))
                {
                    envelope["designDocument"] = JObject.Parse(source.CanvasDocument.PagesJson);
                }
            }
            catch
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, message = "Dữ liệu trang thiết kế của CV gốc bị lỗi định dạng." });
            }

            var designDoc = envelope["designDocument"] as JObject ?? new JObject { ["width"] = 794, ["height"] = 1123, ["pages"] = new JArray() };
            var pagesArr = designDoc["pages"] as JArray ?? new JArray();
            if (pagesArr.Count == 0)
            {
                return BadRequest(new { success = false, message = "Bản CV gốc chưa có trang thiết kế nào để nhân bản." });
            }

            List<int> chosenIndices;
            if (request?.SelectedPageIndices != null && request.SelectedPageIndices.Length > 0)
            {
                chosenIndices = request.SelectedPageIndices
                    .Where(p => p >= 0 && p < pagesArr.Count)
                    .Distinct()
                    .OrderBy(p => p)
                    .ToList();
            }
            else if (mode == "next_page" || request?.OnlySelectedPage == true)
            {
                chosenIndices = new List<int> { Math.Clamp(request?.SourcePageIndex ?? 0, 0, pagesArr.Count - 1) };
            }
            else
            {
                chosenIndices = Enumerable.Range(0, pagesArr.Count).ToList();
            }
            if (chosenIndices.Count == 0) chosenIndices.Add(0);

            List<JObject> targetPages;
            var clonedNextPages = new List<JObject>();
            if (mode == "next_page")
            {
                foreach (int srcIdx in chosenIndices)
                {
                    var cp = (JObject)pagesArr[srcIdx].DeepClone();
                    string pageSuffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(3)).ToLowerInvariant();
                    cp["id"] = $"page_tailor_{pageSuffix}";
                    if (cp["elements"] is JArray pageEls)
                    {
                        int elSeq = 0;
                        foreach (var el in pageEls.OfType<JObject>())
                        {
                            el["id"] = $"el_t{pageSuffix}_{elSeq++}";
                        }
                    }
                    clonedNextPages.Add(cp);
                }
                targetPages = clonedNextPages;
            }
            else
            {
                var selectedArr = new JArray();
                int seqPage = 1;
                foreach (int srcIdx in chosenIndices)
                {
                    var cp = (JObject)pagesArr[srcIdx].DeepClone();
                    cp["pageIndex"] = seqPage;
                    cp["pageNumber"] = seqPage;
                    seqPage++;
                    selectedArr.Add(cp);
                }
                pagesArr = selectedArr;
                designDoc["pages"] = pagesArr;
                envelope["designDocument"] = designDoc;
                targetPages = pagesArr.OfType<JObject>().ToList();
            }

            var editableMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var nodeRefs = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
            int nodeIdx = 0;
            foreach (var pg in targetPages)
            {
                if (pg["elements"] is not JArray els) continue;
                foreach (var el in els.OfType<JObject>())
                {
                    if (!string.Equals(el["type"]?.ToString(), "text", StringComparison.OrdinalIgnoreCase)) continue;
                    if (el["isHidden"]?.Value<bool>() == true) continue;

                    string bTarget = (el["binding"]?["target"]?.ToString() ?? string.Empty).Trim().ToLowerInvariant();
                    if (bTarget is "general.fullname" or "general.email" or "general.phone" or "general.address" or "general.dob" or "general.website" or "general.linkedin" or "general.github")
                        continue;
                    if (bTarget.Contains("education"))
                        continue;

                    string txt = (el["text"]?.ToString() ?? string.Empty).Trim();
                    if (txt.Length < 4 || txt.Contains('@') || txt.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string key = $"t{nodeIdx++}";
                    editableMap[key] = txt.Length > 500 ? txt[..500] : txt;
                    nodeRefs[key] = el;
                    if (editableMap.Count >= 35) break;
                }
                if (editableMap.Count >= 35) break;
            }

            string providerUsed = "clone_only";
            var generalObj = envelope["general"] as JObject ?? new JObject();
            envelope["general"] = generalObj;
            var sectionsToken = envelope["sections"] ?? new JArray();
            envelope["sections"] = sectionsToken;

            if (useAi && editableMap.Count > 0)
            {
                if (_aiService == null)
                {
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Dịch vụ AI chưa được khởi tạo." });
                }

                string roleLabel = string.IsNullOrWhiteSpace(targetRole) ? (request?.NewTitle ?? source.Title ?? "Chuyên viên IT") : targetRole;
                string sysPrompt =
                    "Bạn là chuyên gia tối ưu CV CNTT. Ứng viên đang tạo một phiên bản CV mới cho vị trí mục tiêu khác (ví dụ chuyển từ Frontend sang Backend hoặc Fullstack) dựa trên bố cục & văn phong của bản CV gốc. " +
                    "Nhiệm vụ: nhận vào một JSON object {key: text} chứa các khung chữ cần điều chỉnh (chức danh, mục tiêu, kỹ năng, mô tả dự án/kinh nghiệm) và trả về DUY NHẤT 1 JSON object có ĐÚNG CÁC KEY ĐẦU VÀO với nội dung đã viết lại cho vị trí mới. " +
                    "Quy tắc bắt buộc:\n" +
                    "1. Giữ nguyên văn phong, độ dài tương đương bản gốc để KHÔNG làm vỡ bố cục khung A4.\n" +
                    "2. Giữ nguyên ngôn ngữ của bản gốc (tiếng Việt hoặc tiếng Anh).\n" +
                    "3. Tích hợp tự nhiên thông tin kỹ năng/dự án mới mà ứng viên cung cấp (nếu có); KHÔNG tự bịa tên công ty hay thành tích không có thật.\n" +
                    "4. Nếu 1 key là tiêu đề mục hoặc thông tin không nên đổi, hãy giữ nguyên giá trị gốc.\n" +
                    "Chỉ trả về duy nhất JSON object hợp lệ, không markdown, không giải thích thêm.";

                var userSb = new System.Text.StringBuilder();
                userSb.AppendLine($"Vị trí mục tiêu của bản CV mới: {roleLabel}");
                if (!string.IsNullOrWhiteSpace(request?.NewInfoNotes))
                {
                    string notes = request.NewInfoNotes.Trim();
                    userSb.AppendLine($"Thông tin / Kỹ năng / Dự án mới ứng viên muốn đưa vào:\n{(notes.Length > 1500 ? notes[..1500] : notes)}");
                }
                if (!string.IsNullOrWhiteSpace(jdText))
                {
                    userSb.AppendLine($"Mô tả công việc (JD) mục tiêu tham khảo:\n{(jdText.Length > 1500 ? jdText[..1500] : jdText)}");
                }
                userSb.AppendLine("\nJSON các khối chữ hiện tại của bản CV gốc cần điều chỉnh:");
                userSb.AppendLine(JsonConvert.SerializeObject(editableMap, Formatting.None));

                try
                {
                    var aiMeta = await _aiService.GenerateContentWithMetadataAsync(userSb.ToString(), isProUser, sysPrompt, 0.3, true);
                    if (aiMeta.IsError)
                    {
                        return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = aiMeta.Content });
                    }

                    providerUsed = string.IsNullOrWhiteSpace(aiMeta.ProviderLabel) ? "AI Gateway" : aiMeta.ProviderLabel;
                    string rawJson = (aiMeta.Content ?? string.Empty).Trim();
                    if (rawJson.StartsWith("```json", StringComparison.OrdinalIgnoreCase)) rawJson = rawJson.Substring(7);
                    else if (rawJson.StartsWith("```")) rawJson = rawJson.Substring(3);
                    if (rawJson.EndsWith("```")) rawJson = rawJson.Substring(0, rawJson.Length - 3);
                    rawJson = rawJson.Trim();

                    var rewrittenObj = JObject.Parse(rawJson);
                    foreach (var prop in rewrittenObj.Properties())
                    {
                        string? newVal = prop.Value?.ToString();
                        if (string.IsNullOrWhiteSpace(newVal) || !nodeRefs.TryGetValue(prop.Name, out var el)) continue;
                        string cleanVal = newVal.Trim();
                        el["text"] = cleanVal;
                        el["isPlaceholder"] = false;
                        string? bTarget = el["binding"]?["target"]?.ToString();
                        if (mode == "new_resume" && !string.IsNullOrWhiteSpace(bTarget))
                        {
                            UpdateBoundDataValue(generalObj, sectionsToken, bTarget, cleanVal);
                        }
                    }

                    try
                    {
                        int pTok = aiMeta.PromptTokens > 0 ? aiMeta.PromptTokens : (userSb.Length / 4);
                        int cTok = aiMeta.CompletionTokens > 0 ? aiMeta.CompletionTokens : (rawJson.Length / 4);
                        _context.AILogs.Add(new AILog
                        {
                            UserID = currentUserId,
                            RequestType = "canvas_studio_tailor_clone",
                            InputText = $"Tailor {editableMap.Count} nodes for {roleLabel}",
                            OutputText = "Successfully tailored CV version.",
                            UsedTokens = pTok + cTok,
                            ApiProvider = providerUsed,
                            ModelName = string.IsNullOrWhiteSpace(aiMeta.ModelId) ? null : aiMeta.ModelId,
                            PromptTokens = pTok,
                            CompletionTokens = cTok,
                            LatencyMs = (int)aiMeta.LatencyMs,
                            EstimatedCostUsd = aiMeta.EstimatedCostUsd,
                            IsSuccess = true,
                            CreatedAt = DateTime.Now
                        });
                        await _context.SaveChangesAsync();
                    }
                    catch { }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[TailorClone] Lỗi AI Service: {ex.Message}");
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Không thể điều chỉnh nội dung CV qua AI lúc này. Vui lòng thử lại." });
                }
            }

            // Chế độ 1: Nối trang bản sao ngay bên dưới CV hiện tại -> gỡ binding trên trang bản sao để tránh xung đột trang gốc
            if (mode == "next_page" && clonedNextPages.Count > 0)
            {
                foreach (var cp in clonedNextPages)
                {
                    if (cp["elements"] is JArray clonedEls)
                    {
                        foreach (var el in clonedEls.OfType<JObject>())
                        {
                            el.Remove("binding");
                        }
                    }
                }

                return Content(JsonConvert.SerializeObject(new
                {
                    success = true,
                    mode = "next_page",
                    provider = providerUsed,
                    newPageData = clonedNextPages[0],
                    newPagesData = clonedNextPages
                }, Formatting.None), "application/json");
            }

            // Chế độ 2: Tạo bản CV mới độc lập trong Resumes + ResumeCanvasDocuments (giữ nguyên mẫu thiết kế)
            string newTitle = !string.IsNullOrWhiteSpace(request?.NewTitle)
                ? request.NewTitle.Trim()
                : (!string.IsNullOrWhiteSpace(targetRole) ? $"CV {targetRole}" : $"{source.Title} (Bản mới)");
            if (newTitle.Length > 150) newTitle = newTitle[..150];

            CanvasDataProjector.ProjectCanvasPayload(envelope);
            envelope["version"] = 1;
            envelope["metadata"] ??= new JObject();
            envelope["metadata"]!["updatedAt"] = DateTime.UtcNow.ToString("o");

            var lightClone = (JObject)envelope.DeepClone();
            lightClone.Remove("designDocument");
            lightClone.Remove("theme");
            lightClone.Remove("unplacedItems");

            string? newJobTitle = generalObj["jobTitle"]?.ToString();
            if (string.IsNullOrWhiteSpace(newJobTitle) && !string.IsNullOrWhiteSpace(targetRole))
                newJobTitle = targetRole;
            if (string.IsNullOrWhiteSpace(newJobTitle))
                newJobTitle = source.JobTitle;

            int actualRootId = source.ParentResumeID ?? source.ResumeID;
            var newResume = new Resume
            {
                UserID = currentUserId,
                TemplateID = source.TemplateID,
                Title = newTitle,
                FullName = source.FullName,
                JobTitle = newJobTitle,
                Email = source.Email,
                Phone = source.Phone,
                Address = source.Address,
                BirthDate = source.BirthDate,
                AvatarUrl = source.AvatarUrl,
                Summary = generalObj["summary"]?.ToString() ?? source.Summary,
                ThemeColor = source.ThemeColor,
                IsDraft = source.IsDraft,
                Version = 1,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                FileUploadUrl = null,
                IsPublic = false,
                Slug = null,
                ViewCount = 0,
                JsonContent = lightClone.ToString(Formatting.None),
                EditorType = "canvas",
                CanvasTemplateId = source.CanvasTemplateId,
                ParentResumeID = actualRootId,
                TargetJobID = validJobId,
                TargetCompanyName = targetCompanyName
            };

            _context.Resumes.Add(newResume);
            await _context.SaveChangesAsync();

            _context.ResumeCanvasDocuments.Add(new ResumeCanvasDocument
            {
                ResumeID = newResume.ResumeID,
                SchemaVersion = source.CanvasDocument?.SchemaVersion ?? 1,
                ThemeConfigJson = source.CanvasDocument?.ThemeConfigJson,
                PagesJson = designDoc.ToString(Formatting.None),
                UnplacedItemsJson = source.CanvasDocument?.UnplacedItemsJson,
                PageCount = Math.Max(1, pagesArr.Count),
                UpdatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                mode = "new_resume",
                provider = providerUsed,
                newResumeId = newResume.ResumeID,
                title = newResume.Title,
                redirectUrl = $"/Resume/Studio/{newResume.ResumeID}"
            });
        }

        // ========================================================
        // 9. POST: /api/canvas-studio/ai/cover-letter/{id}
        // Tạo nhanh Cover Letter AI 5 ngôn ngữ (VI/EN/JP/KR/CN) từ nội dung CV hiện tại
        // ========================================================
        [HttpPost("ai/cover-letter/{id:int}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> GenerateCoverLetter(int id, [FromBody] CanvasCoverLetterRequest? request)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            var resume = await _context.Resumes
                .AsNoTracking()
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.ResumeID == id);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            int currentUserId = GetCurrentUserId();
            if (!CanvasStudioAccessHelper.CanAccessResume(_config, User, resume))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền truy cập hồ sơ này." });
            }

            // Kiểm tra hạn mức sử dụng AI theo ngày qua IAiQuotaService (không khóa cứng Pro)
            bool isProUser = false;
            if (_aiQuotaService != null)
            {
                var quota = await _aiQuotaService.CheckQuotaAsync(currentUserId, User);
                if (!quota.Allowed)
                {
                    return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, message = quota.Message });
                }
                isProUser = quota.IsPro;
            }

            if (_aiService == null)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Dịch vụ AI chưa được khởi tạo." });
            }

            if (request == null)
            {
                return BadRequest(new { success = false, message = "Dữ liệu yêu cầu tạo thư xin việc không hợp lệ." });
            }

            // 1. Trích xuất ngữ cảnh CV theo phạm vi trang được chọn và ẩn danh PII trước khi gửi AI
            string rawCvContext = ResolveCoverLetterCvContext(resume, request.EffectiveLiveText, request.PageIndices);
            string sanitizedCvContext = PiiRedactionGuard.SanitizeForCloud(rawCvContext);
            if (sanitizedCvContext.Length > 3200)
                sanitizedCvContext = sanitizedCvContext[..3200];

            if (sanitizedCvContext.Length < 20)
            {
                return BadRequest(new { success = false, message = "Nội dung CV đang quá ngắn. Vui lòng nhập thêm thông tin kỹ năng, kinh nghiệm hoặc dự án trước khi tạo thư." });
            }

            // 2. Giải quyết JD mục tiêu (chọn việc làm hệ thống hoặc dán JD tự do)
            string? resolvedJobTitle = string.IsNullOrWhiteSpace(request.CustomJdTitle) ? null : request.CustomJdTitle.Trim();
            string? resolvedCompanyName = string.IsNullOrWhiteSpace(request.CompanyName) ? null : request.CompanyName.Trim();
            string jdText;

            if (request.JobId.HasValue && request.JobId.Value > 0)
            {
                var job = await _context.Jobs
                    .AsNoTracking()
                    .Include(j => j.Company)
                    .FirstOrDefaultAsync(j => j.JobID == request.JobId.Value && j.Status == 1);

                if (job == null)
                {
                    return NotFound(new { success = false, message = "Không tìm thấy tin tuyển dụng đã chọn hoặc tin đã đóng." });
                }

                resolvedJobTitle = job.Title;
                resolvedCompanyName = job.Company?.Name;
                string cleanDesc = StripHtmlTagsSimple(job.Description);
                string cleanReq = StripHtmlTagsSimple(job.Requirements);
                jdText = string.Join("\n", new[] { job.Title, job.Company?.Name, cleanDesc, cleanReq }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));
            }
            else
            {
                jdText = StripHtmlTagsSimple(request.CustomJdText);
                if (jdText.Length < 15)
                {
                    return BadRequest(new { success = false, message = "Vui lòng chọn 1 việc làm đang tuyển hoặc dán mô tả công việc (JD) tối thiểu 15 ký tự." });
                }
            }

            if (jdText.Length > 3500)
                jdText = jdText[..3500];

            string candidateName = !string.IsNullOrWhiteSpace(request.CandidateName)
                ? request.CandidateName.Trim()
                : (!string.IsNullOrWhiteSpace(resume.FullName)
                    ? resume.FullName.Trim()
                    : (User.Identity?.Name ?? "Ứng viên"));

            // 3. Chuẩn hóa ngôn ngữ (5 ngôn ngữ VI/EN/JP/KR/CN) và văn phong
            string lang = PdfExportSyncService.NormalizeLanguage(request.Language);
            string tone = (request.Tone ?? "professional").Trim().ToLowerInvariant();
            if (tone is not ("professional" or "concise" or "confident" or "creative"))
                tone = "professional";

            string toneDesc = tone switch
            {
                "concise" => "PHONG CÁCH SIÊU NGẮN GỌN & SÚC TÍCH: Độ dài khoảng 120 - 180 từ (hoặc tương đương 2 đoạn ngắn đối với CJK). Đi thẳng vào 1-2 năng lực cốt lõi khớp JD.",
                "confident" => "PHONG CÁCH TỰ TIN & QUYẾT ĐOÁN: Độ dài khoảng 220 - 260 từ (2-3 đoạn mạch lạc). Nhấn mạnh thành tựu thực tế có trong CV và cam kết tạo giá trị.",
                "creative" => "PHONG CÁCH SÁNG TẠO & NHIỆT HUYẾT: Độ dài khoảng 220 - 270 từ. Thể hiện năng lượng đổi mới và sự đồng điệu với vị trí mục tiêu.",
                _ => "PHONG CÁCH CHUYÊN NGHIỆP: Độ dài tiêu chuẩn khoảng 230 - 280 từ (3 đoạn văn cân đối). Chuẩn mực, trang trọng và lịch thiệp."
            };

            string companyLabel = string.IsNullOrWhiteSpace(resolvedCompanyName) ? "Quý Công ty" : resolvedCompanyName;
            string roleLabel = string.IsNullOrWhiteSpace(resolvedJobTitle) ? "Vị trí ứng tuyển" : resolvedJobTitle;

            string langInstruction = lang switch
            {
                "en" => "TIẾNG ANH chuyên nghiệp (Professional English). Mở thư bằng lời chào tiếng Anh phù hợp (ví dụ: 'Dear Hiring Manager,') và kết thư chuyên nghiệp ('Sincerely,').",
                "ja" => "TIẾNG NHẬT chuyên nghiệp (日本語) chuẩn văn phong thư ứng tuyển Nhật Bản (志望動機・送付状), dùng kính ngữ lịch sự (Keigo/です・ます調).",
                "ko" => "TIẾNG HÀN chuyên nghiệp (한국어) chuẩn văn phong thư xin việc/tự giới thiệu (자기소개서), dùng thể kính trọng lịch sự (하십시오체).",
                "zh" => "TIẾNG TRUNG GIẢN THỂ chuyên nghiệp (简体中文) chuẩn văn phong thư ứng tuyển (求职信), lịch sự và rõ ràng.",
                _ => $"TIẾNG VIỆT sạch sẽ, chuyên nghiệp (bắt đầu thẳng bằng lời chào như 'Kính gửi Bộ phận Tuyển dụng {companyLabel},')."
            };

            string systemInstruction = $@"Bạn là chuyên gia tư vấn viết thư xin việc hàng đầu.
Hãy viết một bức Thư Xin Việc (Cover Letter) hoàn chỉnh bằng {langInstruction}
QUY TẮC BẮT BUỘC:
1. BẮT ĐẦU THẲNG TỪ LỜI CHÀO phù hợp ngôn ngữ đã chọn. TUYỆT ĐỐI KHÔNG sinh tiêu đề đầu thư như '**Thư Xin Việc**', 'Cover Letter', '# Thư Xin Việc'.
2. TUYỆT ĐỐI KHÔNG dùng ký tự phân cách như '---', '***', '___' và không bọc lời chào trong cặp dấu '**...**'.
3. CHỈ DÙNG kinh nghiệm, kỹ năng và dự án có thật trong CV, tuyệt đối không bịa đặt số liệu hay thông tin chưa nêu.
4. TUÂN THỦ NGHIÊM NGẶT độ dài theo phong cách đã chọn.
5. Trả về trực tiếp nội dung thư dạng văn bản sạch, không bọc trong markdown codeblock.";

            string userPrompt = $@"HỌ TÊN ỨNG VIÊN: {candidateName}
CÔNG TY ỨNG TUYỂN: {companyLabel}
VỊ TRÍ ỨNG TUYỂN: {roleLabel}
YÊU CẦU PHONG CÁCH: {toneDesc}

=== HỒ SƠ ỨNG VIÊN (CV ĐÃ ẨN DANH PII) ===
{sanitizedCvContext}

=== MÔ TẢ CÔNG VIỆC (JD) ===
{jdText}";

            try
            {
                var aiRes = await _aiService.GenerateContentWithMetadataAsync(
                    prompt: userPrompt,
                    isPro: isProUser,
                    systemInstruction: systemInstruction,
                    temperature: 0.35,
                    responseJson: false);

                if (aiRes.IsError || string.IsNullOrWhiteSpace(aiRes.Content))
                {
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                    {
                        success = false,
                        message = string.IsNullOrWhiteSpace(aiRes.Content)
                            ? "Không thể sinh thư xin việc do dịch vụ AI tạm thời không phản hồi. Vui lòng thử lại sau."
                            : aiRes.Content
                    });
                }

                string cleanedContent = CleanCoverLetterMarkdown(aiRes.Content);
                if (string.IsNullOrWhiteSpace(cleanedContent))
                {
                    return StatusCode(StatusCodes.Status502BadGateway, new { success = false, message = "Dịch vụ AI trả về nội dung rỗng. Vui lòng thử lại." });
                }

                string providerLabel = string.IsNullOrWhiteSpace(aiRes.ProviderLabel) ? "AI Gateway" : aiRes.ProviderLabel;

                // Ghi nhận lượt sử dụng quota ngày vào AILogs
                if (_aiQuotaService != null)
                {
                    int estTokens = (sanitizedCvContext.Length + jdText.Length + cleanedContent.Length) / 4 + 120;
                    await _aiQuotaService.RecordUsageAsync(
                        currentUserId,
                        "canvas_studio_cover_letter",
                        $"CanvasCoverLetter ({lang}/{tone}) | Resume #{id} | Job: {roleLabel}",
                        cleanedContent,
                        estTokens,
                        providerLabel);
                }

                return Ok(new
                {
                    success = true,
                    content = cleanedContent,
                    coverLetter = cleanedContent,
                    language = lang,
                    tone,
                    provider = providerLabel,
                    modelUsed = aiRes.ModelId,
                    latencyMs = aiRes.LatencyMs,
                    jobTitle = resolvedJobTitle ?? roleLabel,
                    companyName = resolvedCompanyName,
                    candidateName
                });
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    message = AppRuntimeHelper.FormatClientError("Không thể sinh thư xin việc bằng AI lúc này.", ex, "Canvas.CoverLetter")
                });
            }
        }

        // ========================================================
        // 10. POST: /api/canvas-studio/ai/cover-letter/export-pdf
        // Xuất PDF A4 từ nội dung Cover Letter (Playwright Chromium, hỗ trợ font VI/EN/JP/KR/CN)
        // ========================================================
        [HttpPost("ai/cover-letter/export-pdf")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(1 * 1024 * 1024)]
        public async Task<IActionResult> ExportCoverLetterPdf([FromBody] CanvasCoverLetterExportPdfRequest? request)
        {
            if (!CanvasStudioAccessHelper.IsEnabled(_config))
                return CanvasDisabledResult();

            if (request == null || string.IsNullOrWhiteSpace(request.Content))
            {
                return BadRequest(new { success = false, message = "Nội dung thư xin việc không được để trống." });
            }

            string trimmedContent = request.Content.Trim();
            if (trimmedContent.Length > 20000)
            {
                return BadRequest(new { success = false, message = "Nội dung thư xin việc vượt quá giới hạn tối đa 20.000 ký tự." });
            }

            string lang = PdfExportSyncService.NormalizeLanguage(request.Language);
            string html = PdfExportSyncService.BuildCoverLetterA4Html(new CoverLetterPdfModel
            {
                Content = trimmedContent,
                Language = lang,
                CandidateName = request.CandidateName,
                CandidateTitle = request.CandidateTitle,
                CandidateEmail = request.CandidateEmail,
                CandidatePhone = request.CandidatePhone,
                CandidateAddress = request.CandidateAddress,
                JobTitle = request.JobTitle,
                CompanyName = request.CompanyName
            });

            var pdfService = _pdfExportSyncService ?? new PdfExportSyncService();
            try
            {
                byte[] pdfBytes = await pdfService.RenderHtmlToPdfBytesAsync(html, HttpContext.RequestAborted);
                if (!PdfExportSyncService.HasPdfSignature(pdfBytes))
                    throw new InvalidOperationException("Dữ liệu PDF xuất ra không chứa chữ ký %PDF- hợp lệ.");

                string baseName = !string.IsNullOrWhiteSpace(request.FileName)
                    ? request.FileName.Trim()
                    : (!string.IsNullOrWhiteSpace(request.JobTitle)
                        ? $"CoverLetter_{request.JobTitle.Trim()}_{lang.ToUpperInvariant()}"
                        : $"CoverLetter_{lang.ToUpperInvariant()}");

                string safeName = System.Text.RegularExpressions.Regex.Replace(baseName, @"[^a-zA-Z0-9_\-\.\u00C0-\u1EF9 ]+", "_").Trim('_', ' ');
                if (safeName.Length > 90) safeName = safeName[..90].Trim('_', ' ');
                if (string.IsNullOrWhiteSpace(safeName)) safeName = $"CoverLetter_{lang.ToUpperInvariant()}";
                if (!safeName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) safeName += ".pdf";

                return File(pdfBytes, "application/pdf", safeName);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CanvasCoverLetterPdf] Lỗi Playwright: {ex.Message}");
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    success = false,
                    message = "Không thể xuất PDF thư xin việc lúc này. Vui lòng kiểm tra trình duyệt Chromium Playwright trên máy chủ."
                });
            }
        }

        private static string ResolveCoverLetterCvContext(Resume resume, string? liveText, int[]? pageIndices)
        {
            if (!string.IsNullOrWhiteSpace(liveText))
                return liveText.Trim();

            var sb = new System.Text.StringBuilder();
            if (!string.IsNullOrWhiteSpace(resume.JobTitle)) sb.AppendLine(resume.JobTitle.Trim());
            if (!string.IsNullOrWhiteSpace(resume.Summary)) sb.AppendLine(resume.Summary.Trim());

            if (resume.CanvasDocument != null && !string.IsNullOrWhiteSpace(resume.CanvasDocument.PagesJson))
            {
                try
                {
                    var doc = JObject.Parse(resume.CanvasDocument.PagesJson);
                    if (doc["pages"] is JArray pages && pages.Count > 0)
                    {
                        var allowed = (pageIndices != null && pageIndices.Length > 0)
                            ? pageIndices.Where(i => i >= 0 && i < pages.Count).ToHashSet()
                            : null;
                        if (allowed != null && allowed.Count == 0) allowed = null;

                        for (int idx = 0; idx < pages.Count; idx++)
                        {
                            if (allowed != null && !allowed.Contains(idx)) continue;
                            if (pages[idx] is not JObject pg || pg["elements"] is not JArray els) continue;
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

            if (sb.Length < 25 && !string.IsNullOrWhiteSpace(resume.JsonContent))
            {
                try
                {
                    var root = JObject.Parse(resume.JsonContent);
                    if (root["sections"] is JArray secs)
                    {
                        foreach (var sec in secs.OfType<JObject>())
                        {
                            if (sec["items"] is not JArray items) continue;
                            foreach (var it in items.OfType<JObject>())
                            {
                                foreach (var prop in it.Properties())
                                {
                                    if (prop.Value.Type == JTokenType.String)
                                    {
                                        string val = prop.Value.ToString().Trim();
                                        if (val.Length >= 3) sb.AppendLine(val);
                                    }
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            return sb.ToString().Trim();
        }

        private static string StripHtmlTagsSimple(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string noTags = System.Text.RegularExpressions.Regex.Replace(raw, "<[^>]*>", " ");
            return System.Text.RegularExpressions.Regex.Replace(System.Net.WebUtility.HtmlDecode(noTags), @"\s+", " ").Trim();
        }

        private static string CleanCoverLetterMarkdown(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string cleaned = raw.Trim();

            if (cleaned.StartsWith("```markdown", StringComparison.OrdinalIgnoreCase))
                cleaned = cleaned.Substring(11).Trim();
            else if (cleaned.StartsWith("```"))
                cleaned = cleaned.Substring(3).Trim();

            if (cleaned.EndsWith("```"))
                cleaned = cleaned.Substring(0, cleaned.Length - 3).Trim();

            var lines = cleaned.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None).ToList();
            while (lines.Count > 0)
            {
                string firstLine = lines[0].Trim();
                if (string.IsNullOrWhiteSpace(firstLine))
                {
                    lines.RemoveAt(0);
                    continue;
                }

                if (System.Text.RegularExpressions.Regex.IsMatch(firstLine, @"^(\*\*|#|\*)*\s*(Thư Xin Việc|Cover Letter|Thu Xin Viec).*", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
                    System.Text.RegularExpressions.Regex.IsMatch(firstLine, @"^[-*_]{3,}$"))
                {
                    lines.RemoveAt(0);
                    continue;
                }

                break;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = lines[i].Trim();
                if (System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^[-*_]{3,}$"))
                {
                    lines[i] = string.Empty;
                }
                else if (trimmed.StartsWith("**") && trimmed.EndsWith("**") && trimmed.Length >= 4)
                {
                    lines[i] = trimmed.Substring(2, trimmed.Length - 4).Trim();
                }
            }

            string result = string.Join("\n", lines).Trim();
            return System.Text.RegularExpressions.Regex.Replace(result, @"\n{3,}", "\n\n");
        }

        private static void UpdateBoundDataValue(JObject general, JToken sections, string bindingTarget, string newValue)
        {
            if (string.IsNullOrWhiteSpace(bindingTarget)) return;
            string normalized = System.Text.RegularExpressions.Regex.Replace(
                bindingTarget.Trim(),
                @"\[(?:id=['""]?)?([^'""\]]+)['""]?\]",
                ".$1");
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\.+", ".");
            var tokens = normalized.Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 2) return;

            if (string.Equals(tokens[0], "general", StringComparison.OrdinalIgnoreCase))
            {
                general[tokens[1]] = newValue;
                return;
            }

            if (!string.Equals(tokens[0], "sections", StringComparison.OrdinalIgnoreCase)) return;

            JObject? secObj = null;
            string secKey = tokens[1].ToLowerInvariant();
            if (sections is JArray secArr)
            {
                secObj = secArr.OfType<JObject>().FirstOrDefault(s =>
                    string.Equals(s["id"]?.ToString(), secKey, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(s["type"]?.ToString(), secKey, StringComparison.OrdinalIgnoreCase));
            }
            else if (sections is JObject secDict)
            {
                secObj = secDict.Properties()
                    .FirstOrDefault(p => string.Equals(p.Name, secKey, StringComparison.OrdinalIgnoreCase))?.Value as JObject;
            }

            if (secObj == null) return;
            if (tokens.Length == 3 && string.Equals(tokens[2], "title", StringComparison.OrdinalIgnoreCase))
            {
                secObj["title"] = newValue;
                return;
            }

            if (tokens.Length >= 5 &&
                string.Equals(tokens[2], "items", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(tokens[3], out int itemIdx) &&
                secObj["items"] is JArray itemsArr &&
                itemIdx >= 0 && itemIdx < itemsArr.Count &&
                itemsArr[itemIdx] is JObject itemObj)
            {
                string field = tokens[4];
                itemObj[field] = newValue;
                string fieldLower = field.ToLowerInvariant();
                if (fieldLower is "role" or "position" or "title")
                {
                    itemObj["role"] = newValue;
                    itemObj["position"] = newValue;
                    itemObj["title"] = newValue;
                }
                else if (fieldLower is "desc" or "description")
                {
                    itemObj["desc"] = newValue;
                    itemObj["description"] = newValue;
                }
                else if (fieldLower is "time" or "period")
                {
                    itemObj["time"] = newValue;
                    itemObj["period"] = newValue;
                }
                else if (fieldLower is "major" or "degree")
                {
                    itemObj["major"] = newValue;
                    if (itemObj["degree"] != null || fieldLower == "degree")
                        itemObj["degree"] = newValue;
                }
                else if (fieldLower is "school" or "institution" or "university")
                {
                    itemObj["school"] = newValue;
                }
            }
        }
    }

    public class CanvasExportPdfRequest
    {
        public int[]? SelectedPages { get; set; }
        public string? FileName { get; set; }
    }

    public class CanvasTranslateRequest
    {
        public string TargetLanguage { get; set; } = "en";
        public int ClientVersion { get; set; }
        public int[]? PageIndices { get; set; }
    }

    public class CanvasTailorCloneRequest
    {
        public string? DestinationMode { get; set; } = "new_resume";
        public int? TargetJobId { get; set; }
        public string? TargetRole { get; set; }
        public string? NewTitle { get; set; }
        public string? NewInfoNotes { get; set; }
        public bool UseAiTailor { get; set; } = true;
        public int SourcePageIndex { get; set; }
        public bool OnlySelectedPage { get; set; }
        public int[]? SelectedPageIndices { get; set; }
    }

    public class CanvasRewriteBulletRequest
    {
        public string BulletText { get; set; } = string.Empty;
        public string? JobTitle { get; set; }
        public string? Company { get; set; }
        public string? SectionType { get; set; }
        public string? Style { get; set; }
        public string? CustomInstruction { get; set; }
        public string? CvContext { get; set; }
    }

    public class CanvasSaveRequest
    {
        public int ClientVersion { get; set; }
        public string? SaveRequestId { get; set; }
        public string? Title { get; set; }
        public string JsonContent { get; set; } = string.Empty;
    }

    public class CanvasSaveTemplateBlueprintRequest
    {
        public string TemplateKey { get; set; } = string.Empty;
        public string? TemplateName { get; set; }
        public string? IndustryCategory { get; set; }
        public string? LayoutType { get; set; }
        public string? Badge { get; set; }
        public string? Description { get; set; }
        public string? PrimaryFont { get; set; }
        public string? AccentColor { get; set; }
        public bool? IsPremium { get; set; }
        public int? SortOrder { get; set; }
        public string[]? Features { get; set; }
        public string? ThumbnailSvg { get; set; }
        public string? ThemeJson { get; set; }
        public string? SampleDataJson { get; set; }
        public string BlueprintJson { get; set; } = string.Empty;
    }

    public class CanvasCoverLetterRequest
    {
        public int? JobId { get; set; }
        public string? CustomJdTitle { get; set; }
        public string? CompanyName { get; set; }
        public string? CustomJdText { get; set; }
        public string? Language { get; set; } = "vi";
        public string? Tone { get; set; } = "professional";
        public int[]? PageIndices { get; set; }
        public string? LivePlainText { get; set; }
        public string? LiveCvText { get; set; }
        public string? CandidateName { get; set; }

        public string? EffectiveLiveText =>
            !string.IsNullOrWhiteSpace(LivePlainText) ? LivePlainText : LiveCvText;
    }

    public class CanvasCoverLetterExportPdfRequest
    {
        public string Content { get; set; } = string.Empty;
        public string? Language { get; set; } = "vi";
        public string? CandidateName { get; set; }
        public string? CandidateTitle { get; set; }
        public string? CandidateEmail { get; set; }
        public string? CandidatePhone { get; set; }
        public string? CandidateAddress { get; set; }
        public string? JobTitle { get; set; }
        public string? CompanyName { get; set; }
        public string? FileName { get; set; }
    }
}
