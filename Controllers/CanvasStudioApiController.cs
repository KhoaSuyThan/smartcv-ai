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

        public CanvasStudioApiController(
            AppDbContext context,
            IMemoryCache cache,
            IWebHostEnvironment env,
            IConfiguration config,
            IAIService? aiService = null,
            IOllamaService? ollamaService = null,
            IAiQuotaService? aiQuotaService = null)
        {
            _context = context;
            _cache = cache;
            _env = env;
            _config = config;
            _aiService = aiService;
            _ollamaService = ollamaService;
            _aiQuotaService = aiQuotaService;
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
                int rows = await _context.Database.ExecuteSqlRawAsync(
                    @"UPDATE Resumes 
                      SET Version = Version + 1, 
                          EditorType = 'canvas',
                          CanvasTemplateId = {0},
                          Title = {1},
                          JsonContent = {2}, 
                          FullName = {3}, 
                          JobTitle = {4}, 
                          Email = {5}, 
                          Phone = {6}, 
                          Address = {7}, 
                          Summary = {8}, 
                          UpdatedAt = {9} 
                      WHERE ResumeID = {10} AND Version = {11}",
                    resolvedTemplateId, updatedTitle, sanitizedLightJson, fullName, jobTitle, email, phone, address, summary, DateTime.UtcNow, id, request.ClientVersion);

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

            string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            string[] allowedExts = { ".png", ".jpg", ".jpeg", ".webp" };
            if (!allowedExts.Contains(ext))
            {
                return BadRequest(new { success = false, message = "Chỉ chấp nhận định dạng ảnh tĩnh PNG, JPEG hoặc WebP (không hỗ trợ SVG)." });
            }

            using var stream = file.OpenReadStream();
            byte[] header = new byte[12];
            int read = await stream.ReadAsync(header, 0, header.Length);
            stream.Position = 0;

            if (read < 12 || !ValidateRasterMagicBytes(header, ext))
            {
                return BadRequest(new { success = false, message = "Tệp không đúng định dạng ảnh hợp lệ hoặc chữ ký tệp bị giả mạo." });
            }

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
                ".jpg" or ".jpeg" => "image/jpeg",
                ".webp" => "image/webp",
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
                ".jpg" or ".jpeg" => "image/jpeg",
                ".webp" => "image/webp",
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
                else if (ext == ".jpg" || ext == ".jpeg")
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
            if (targetLang != "vi" && targetLang != "en")
            {
                return BadRequest(new { success = false, message = "Vui lòng chọn ngôn ngữ đích hợp lệ ('vi' hoặc 'en')." });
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

            var textMap = CanvasTranslationService.ExtractTranslatableFields(envelope);
            if (!textMap.Any())
            {
                return Ok(new { success = true, message = "Không có trường văn bản cần dịch.", data = envelope });
            }

            var translatedMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (_aiService != null)
            {
                try
                {
                    string prompt = CanvasTranslationService.BuildTranslationPrompt(textMap, request.TargetLanguage);
                    string systemInstruction = "Bạn là dịch giả chuyên nghiệp cho CV quốc tế. Hãy dịch các giá trị văn bản trong JSON sang ngôn ngữ đích. Chỉ trả về JSON thô hợp lệ.";
                    string aiResponse = await _aiService.GenerateContent(prompt, isProTranslate, systemInstruction, 0.2, true);

                    aiResponse = aiResponse.Trim();
                    if (aiResponse.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
                    {
                        aiResponse = aiResponse.Substring(7);
                    }
                    if (aiResponse.StartsWith("```"))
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
                        translatedMap[prop.Name] = prop.Value?.ToString() ?? "";
                    }

                    try
                    {
                        var aiLog = new AILog
                        {
                            UserID = currentUserId,
                            RequestType = "canvas_studio_translate",
                            InputText = $"Translate {textMap.Count} fields to {request.TargetLanguage}",
                            OutputText = "Successfully translated Canvas Studio text fields.",
                            UsedTokens = (prompt.Length / 4) + (aiResponse.Length / 4) + 100,
                            ApiProvider = "Gemini",
                            CreatedAt = DateTime.Now
                        };
                        _context.AILogs.Add(aiLog);
                    }
                    catch (Exception) { }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[CanvasStudioTranslate] Lỗi AI Service: {ex.Message}");
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Dịch vụ AI hiện không khả dụng. Vui lòng thử lại sau." });
                }
            }

            CanvasTranslationService.ApplyTranslations(envelope, translatedMap, request.TargetLanguage);
            CanvasDataProjector.ProjectCanvasPayload(envelope);

            envelope["metadata"] ??= new JObject();
            envelope["metadata"]!["updatedAt"] = DateTime.UtcNow.ToString("o");
            envelope["metadata"]!["lastTranslatedLanguage"] = targetLang;

            var translatedDesignDoc = envelope["designDocument"] as JObject;
            var lightTranslatedObj = (JObject)envelope.DeepClone();
            lightTranslatedObj.Remove("designDocument");
            lightTranslatedObj.Remove("theme");
            lightTranslatedObj.Remove("unplacedItems");

            string translatedLightJson = lightTranslatedObj.ToString(Formatting.None);
            string? jobTitle = envelope["general"]?["jobTitle"]?.ToString() ?? resume.JobTitle;
            string? summary = envelope["general"]?["summary"]?.ToString() ?? resume.Summary;

            int newVersion = request.ClientVersion + 1;
            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                int rows = await _context.Database.ExecuteSqlRawAsync(
                    @"UPDATE Resumes
                      SET Version = Version + 1,
                          EditorType = 'canvas',
                          JsonContent = {0},
                          JobTitle = {1},
                          Summary = {2},
                          UpdatedAt = {3}
                      WHERE ResumeID = {4} AND Version = {5}",
                    translatedLightJson, jobTitle, summary, DateTime.UtcNow, id, request.ClientVersion);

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
                return BadRequest(new { success = false, message = "Nội dung bullet point không được để trống." });
            }

            if (request.BulletText.Length > 500)
            {
                return BadRequest(new { success = false, message = "Nội dung bullet point vượt quá độ dài cho phép (tối đa 500 ký tự)." });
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
            if (safeJobTitle.Length > 100) safeJobTitle = safeJobTitle.Substring(0, 100).Trim();

            string prompt = $@"Dưới đây là một dòng mô tả kinh nghiệm làm việc của ứng viên cho vị trí '{safeJobTitle}':
""{request.BulletText}""

Nhiệm vụ: Diễn đạt lại dòng mô tả trên sao cho chuyên nghiệp, sắc bén và tối ưu hóa từ khóa tuyển dụng:
- Bắt đầu bằng một ĐỘNG TỪ HÀNH ĐỘNG mạnh mẽ (ví dụ: Xây dựng, Tối ưu, Tái cấu trúc, Dẫn dắt, Thiết kế, Triển khai...).
- Tinh gọn câu chữ, làm nổi bật trách nhiệm và kết quả dựa trên các chi tiết CÓ SẴN.

QUY TẮC BẮT BUỘC (STRICT GROUNDING):
1. GIỮ NGUYÊN SỰ THẬT: Chỉ sắp xếp và diễn đạt lại những thông tin người dùng đã cung cấp.
2. TUYỆT ĐỐI KHÔNG tự bịa đặt số liệu (phần trăm %, doanh thu, số lượng người dùng), tên công nghệ, dự án hoặc thành tích mà câu gốc KHÔNG đề cập.
3. Nếu câu gốc không có số liệu, KHÔNG tự chèn thêm các ký hiệu giả định (như [X%]) trừ khi câu văn yêu cầu so sánh rõ rệt.
4. CHỈ XUẤT RA ĐÚNG 01 DÒNG DUY NHẤT, không có lời dẫn, không dấu ngoặc kép bọc ngoài, không gạch đầu dòng.";

            string systemInstruction = "Bạn là chuyên gia tư vấn viết CV chuyên nghiệp. Hãy viết lại bullet point kinh nghiệm sắc bén, chuẩn ATS và tuyệt đối không bịa số liệu.";

            try
            {
                string suggested = string.Empty;
                string apiProvider = "Gemini";

                if (_ollamaService != null)
                {
                    try
                    {
                        if (await _ollamaService.IsAvailableAsync())
                        {
                            string ollamaRaw = await _ollamaService.GenerateTextAsync(prompt, systemInstruction, temperature: 0.3, timeoutSeconds: 30);
                            suggested = ollamaRaw.Trim().Trim('"', '\'', '`', '-').Trim();
                            string activeModel = await _ollamaService.GetActiveModelAsync() ?? "local";
                            apiProvider = $"Ollama Local ({activeModel})";
                        }
                    }
                    catch (Exception exOllama)
                    {
                        Console.WriteLine($"[CanvasStudioRewrite] Ollama error, fallback to Cloud: {exOllama.Message}");
                    }
                }

                if (string.IsNullOrWhiteSpace(suggested) && _aiService != null)
                {
                    var cloudRes = await _aiService.GenerateContentWithMetadataAsync(
                        prompt,
                        isProRewrite,
                        systemInstruction,
                        0.3,
                        false,
                        preferGroqFallback: true);
                    if (!cloudRes.IsError)
                    {
                        suggested = cloudRes.Content.Trim().Trim('"', '\'', '`', '-').Trim();
                        apiProvider = string.IsNullOrWhiteSpace(cloudRes.ProviderLabel) ? "Groq" : cloudRes.ProviderLabel;
                    }
                }

                if (string.IsNullOrWhiteSpace(suggested))
                {
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Không thể sinh nội dung từ AI. Vui lòng thử lại sau." });
                }

                try
                {
                    var aiLog = new AILog
                    {
                        UserID = currentUserId,
                        RequestType = "canvas_studio_bullet_rewrite",
                        InputText = request.BulletText,
                        OutputText = suggested,
                        UsedTokens = (prompt.Length / 4) + (suggested.Length / 4) + 80,
                        ApiProvider = apiProvider,
                        CreatedAt = DateTime.Now
                    };
                    _context.AILogs.Add(aiLog);
                    await _context.SaveChangesAsync();
                }
                catch (Exception) { }

                return Ok(new
                {
                    success = true,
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
    }

    public class CanvasRewriteBulletRequest
    {
        public string BulletText { get; set; } = string.Empty;
        public string? JobTitle { get; set; }
        public string? Company { get; set; }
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
}
