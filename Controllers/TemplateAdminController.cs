using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Services;

namespace DoAnCS.Controllers
{
    /// <summary>
    /// Quản lý kho mẫu CV trực tuyến (CanvasTemplates) dành riêng cho Admin.
    /// Đã hợp nhất toàn bộ chức năng từ trang Mẫu CV Canvas cũ: Live Preview A4, tạo mới, mở Studio, sửa 2 bước, bật/ẩn và xóa có bảo vệ.
    /// </summary>
    [Authorize(Roles = "Admin")]
    public class TemplateAdminController : Controller
    {
        private readonly AppDbContext _db;
        private readonly IWebHostEnvironment? _env;

        public TemplateAdminController(AppDbContext db, IWebHostEnvironment? env = null)
        {
            _db = db;
            _env = env;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? q = null, string? status = null, string? layout = null, string? tier = null, int page = 1)
        {
            const int pageSize = 10;

            var allTemplates = await _db.CanvasTemplates
                .AsNoTracking()
                .OrderBy(t => t.SortOrder)
                .ThenBy(t => t.Id)
                .ToListAsync();

            // Đếm số bản CV người dùng đang sử dụng từng mẫu từ bảng Resumes
            var resumeCounts = await _db.Resumes
                .AsNoTracking()
                .Where(r => r.CanvasTemplateId.HasValue)
                .GroupBy(r => r.CanvasTemplateId!.Value)
                .Select(g => new { TemplateId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TemplateId, x => x.Count);

            var rows = allTemplates.Select(t => new TemplateAdminRowVm
            {
                Id = t.Id,
                TemplateKey = t.TemplateKey,
                TemplateName = t.TemplateName,
                IndustryCategory = t.IndustryCategory,
                LayoutType = t.LayoutType,
                Badge = t.Badge,
                Description = t.Description ?? string.Empty,
                PrimaryFont = t.PrimaryFont,
                AccentColor = t.AccentColor,
                IsActive = t.IsActive,
                IsPremium = t.IsPremium,
                SortOrder = t.SortOrder,
                UsageCount = Math.Max(t.UsageCount, resumeCounts.GetValueOrDefault(t.Id, 0)),
                UpdatedAt = t.UpdatedAt
            }).ToList();

            // Thống kê tổng trước khi áp bộ lọc tìm kiếm
            ViewBag.TotalCount = rows.Count;
            ViewBag.ActiveCount = rows.Count(r => r.IsActive);
            ViewBag.HiddenCount = rows.Count(r => !r.IsActive);
            ViewBag.ProCount = rows.Count(r => r.IsPremium);
            ViewBag.TotalUsage = rows.Sum(r => r.UsageCount);
            ViewBag.LayoutOptions = rows
                .Select(r => r.LayoutType)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToList();

            var presetBadges = new[]
            {
                "Chuẩn ATS",
                "Thanh lịch & Chuẩn ATS",
                "Cổ điển & Trang trọng",
                "Hiện đại",
                "Tối giản",
                "Chuyên nghiệp",
                "Thực tập / Fresher",
                "Nổi bật",
                "Khuyên dùng cho Tech / Dev"
            };
            ViewBag.BadgeOptions = presetBadges
                .Concat(rows.Select(r => r.Badge))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToList();

            // Truyền đầy đủ Blueprint/SampleData của tất cả mẫu (cả ẩn và hiện) để dựng Live Preview A4
            var allTemplateDtos = await CanvasTemplateService.GetAllTemplatesAsync(_db);
            ViewBag.TemplatesPreviewJson = JsonConvert.SerializeObject(allTemplateDtos).Replace("</", "<\\/");

            string keyword = (q ?? string.Empty).Trim();
            string statusFilter = (status ?? "all").Trim().ToLowerInvariant();
            string layoutFilter = (layout ?? string.Empty).Trim();
            string tierFilter = (tier ?? "all").Trim().ToLowerInvariant();

            IEnumerable<TemplateAdminRowVm> filtered = rows;
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                filtered = filtered.Where(r =>
                    r.TemplateName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                    || r.TemplateKey.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                    || r.IndustryCategory.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                    || r.Badge.Contains(keyword, StringComparison.OrdinalIgnoreCase));
            }

            if (statusFilter == "active")
                filtered = filtered.Where(r => r.IsActive);
            else if (statusFilter == "hidden")
                filtered = filtered.Where(r => !r.IsActive);

            if (tierFilter == "pro")
                filtered = filtered.Where(r => r.IsPremium);
            else if (tierFilter == "free")
                filtered = filtered.Where(r => !r.IsPremium);

            if (!string.IsNullOrWhiteSpace(layoutFilter))
                filtered = filtered.Where(r => string.Equals(r.LayoutType, layoutFilter, StringComparison.OrdinalIgnoreCase));

            var filteredList = filtered.ToList();
            int filteredCount = filteredList.Count;
            int totalPages = Math.Max(1, (int)Math.Ceiling(filteredCount / (double)pageSize));
            int currentPage = Math.Clamp(page, 1, totalPages);
            var pagedList = filteredList
                .Skip((currentPage - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            ViewBag.SearchQuery = keyword;
            ViewBag.StatusFilter = statusFilter;
            ViewBag.LayoutFilter = layoutFilter;
            ViewBag.TierFilter = tierFilter;
            ViewBag.CurrentPage = currentPage;
            ViewBag.TotalPages = totalPages;
            ViewBag.PageSize = pageSize;
            ViewBag.FilteredCount = filteredCount;

            return View(pagedList);
        }

        /// <summary>
        /// Tạo mẫu CV trực tuyến mới từ khung Blueprint chuẩn (1 cột hoặc 2 cột) và đồng bộ file JSON gốc.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([FromBody] CreateTemplateDto? dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.TemplateName))
                return BadRequest(new { success = false, message = "Tên mẫu CV không được để trống." });

            string rawKey = string.IsNullOrWhiteSpace(dto.TemplateKey) ? dto.TemplateName : dto.TemplateKey;
            string cleanKey = Regex.Replace(rawKey.Trim().ToLowerInvariant(), @"[^a-z0-9\-]", "-");
            cleanKey = Regex.Replace(cleanKey, @"-+", "-").Trim('-');
            if (string.IsNullOrWhiteSpace(cleanKey))
                return BadRequest(new { success = false, message = "Mã mẫu (Key) chỉ gồm chữ thường không dấu, số và dấu gạch ngang." });

            if (await _db.CanvasTemplates.AnyAsync(t => t.TemplateKey == cleanKey))
                return BadRequest(new { success = false, message = $"Mã mẫu \"{cleanKey}\" đã tồn tại trong hệ thống." });

            string safeLayout = string.IsNullOrWhiteSpace(dto.LayoutType) ? "single-column" : dto.LayoutType.Trim();
            string safeAccent = !string.IsNullOrWhiteSpace(dto.AccentColor) && dto.AccentColor.StartsWith("#")
                ? dto.AccentColor.Trim()
                : "#2563eb";
            string safeFont = string.IsNullOrWhiteSpace(dto.PrimaryFont) ? "Inter, sans-serif" : dto.PrimaryFont.Trim();
            string safeCategory = string.IsNullOrWhiteSpace(dto.IndustryCategory) ? "Chuẩn ATS" : dto.IndustryCategory.Trim();
            string safeBadge = string.IsNullOrWhiteSpace(dto.Badge) ? "Chuẩn ATS" : dto.Badge.Trim();
            int sortOrder = dto.SortOrder > 0 ? dto.SortOrder : (await _db.CanvasTemplates.CountAsync() + 1);

            JObject rootObj = new JObject { ["schemaVersion"] = 2 };
            if (_env != null)
            {
                string baseFile = safeLayout is "two-column" or "sidebar-left" or "sidebar-right"
                    ? "professional-two-column.json"
                    : "modern-minimalist.json";
                string basePath = Path.Combine(_env.ContentRootPath, "Data", "CanvasTemplates", baseFile);
                if (System.IO.File.Exists(basePath))
                {
                    try { rootObj = JObject.Parse(await System.IO.File.ReadAllTextAsync(basePath)); }
                    catch { /* fallback khung trống nếu file mẫu không đọc được */ }
                }
            }

            var metaObj = (rootObj["metadata"] as JObject) ?? new JObject();
            metaObj["templateKey"] = cleanKey;
            metaObj["templateName"] = dto.TemplateName.Trim();
            metaObj["industryCategory"] = safeCategory;
            metaObj["layoutType"] = safeLayout;
            metaObj["badge"] = safeBadge;
            metaObj["primaryFont"] = safeFont;
            metaObj["accentColor"] = safeAccent;
            metaObj["description"] = dto.Description?.Trim() ?? string.Empty;
            metaObj["isPremium"] = dto.IsPremium;
            metaObj["sortOrder"] = sortOrder;
            metaObj.Remove("isDeleted");
            rootObj["metadata"] = metaObj;

            if (rootObj["theme"] == null || rootObj["blueprint"] == null)
            {
                var dbSeed = await _db.CanvasTemplates
                    .AsNoTracking()
                    .OrderByDescending(t => t.LayoutType == safeLayout)
                    .ThenBy(t => t.SortOrder)
                    .FirstOrDefaultAsync(t => t.BlueprintJson != null);

                if (dbSeed != null)
                {
                    if (rootObj["theme"] == null && !string.IsNullOrWhiteSpace(dbSeed.ThemeJson))
                    {
                        try { rootObj["theme"] = JObject.Parse(dbSeed.ThemeJson); } catch { }
                    }
                    if (rootObj["sampleData"] == null && !string.IsNullOrWhiteSpace(dbSeed.SampleDataJson))
                    {
                        try { rootObj["sampleData"] = JObject.Parse(dbSeed.SampleDataJson); } catch { }
                    }
                    if (rootObj["blueprint"] == null && !string.IsNullOrWhiteSpace(dbSeed.BlueprintJson))
                    {
                        try { rootObj["blueprint"] = JObject.Parse(dbSeed.BlueprintJson); } catch { }
                    }
                }
            }

            rootObj["theme"] ??= new JObject
            {
                ["primaryColor"] = safeAccent,
                ["headingFont"] = safeFont,
                ["bodyFont"] = safeFont
            };
            rootObj["sampleData"] ??= new JObject();
            rootObj["blueprint"] ??= new JObject
            {
                ["staticElements"] = new JArray(),
                ["flows"] = new JArray()
            };

            if (rootObj["theme"] is JObject themeObj)
            {
                themeObj["primaryColor"] = safeAccent;
                if (themeObj["accentColor"] != null) themeObj["accentColor"] = safeAccent;
                if (themeObj["headingFont"] != null) themeObj["headingFont"] = safeFont;
                if (themeObj["bodyFont"] != null) themeObj["bodyFont"] = safeFont;
                if (themeObj["fontFamily"] != null) themeObj["fontFamily"] = safeFont;
            }

            if (_env != null)
            {
                try
                {
                    string dir = Path.Combine(_env.ContentRootPath, "Data", "CanvasTemplates");
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    string targetJsonPath = Path.Combine(dir, $"{cleanKey}.json");
                    await System.IO.File.WriteAllTextAsync(targetJsonPath, rootObj.ToString(Formatting.Indented));
                }
                catch { /* không chặn tạo bản ghi DB nếu thư mục chỉ đọc */ }
            }

            var entity = new CanvasTemplate
            {
                TemplateKey = cleanKey,
                TemplateName = dto.TemplateName.Trim(),
                IndustryCategory = safeCategory,
                LayoutType = safeLayout,
                Badge = safeBadge,
                Description = dto.Description?.Trim(),
                PrimaryFont = safeFont,
                AccentColor = safeAccent,
                ThumbnailSvg = metaObj["thumbnailSvg"]?.ToString(),
                FeaturesJson = metaObj["features"]?.ToString(Formatting.None),
                ThemeJson = rootObj["theme"]?.ToString(Formatting.None),
                SampleDataJson = rootObj["sampleData"]?.ToString(Formatting.None),
                BlueprintJson = rootObj["blueprint"]?.ToString(Formatting.None),
                IsPremium = dto.IsPremium,
                IsActive = dto.IsActive,
                SortOrder = sortOrder,
                UsageCount = 0,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

            _db.CanvasTemplates.Add(entity);
            await _db.SaveChangesAsync();
            CanvasTemplateService.InvalidateCache();

            return Ok(new
            {
                success = true,
                id = entity.Id,
                message = $"Đã tạo mẫu CV \"{entity.TemplateName}\" thành công."
            });
        }

        /// <summary>
        /// Bật/ẩn nhanh một mẫu CV trên kho mẫu người dùng (luôn giữ lại ít nhất 1 mẫu đang bật).
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive([FromBody] ToggleTemplateActiveDto? dto)
        {
            if (dto == null || dto.Id <= 0)
                return BadRequest(new { success = false, message = "Thiếu mã mẫu CV." });

            var tpl = await _db.CanvasTemplates.FirstOrDefaultAsync(t => t.Id == dto.Id);
            if (tpl == null)
                return NotFound(new { success = false, message = "Không tìm thấy mẫu CV." });

            if (tpl.IsActive)
            {
                int activeCount = await _db.CanvasTemplates.CountAsync(t => t.IsActive);
                if (activeCount <= 1)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Phải giữ lại ít nhất 1 mẫu CV đang bật cho ứng viên sử dụng."
                    });
                }
            }

            tpl.IsActive = !tpl.IsActive;
            tpl.UpdatedAt = DateTime.Now;
            await _db.SaveChangesAsync();
            CanvasTemplateService.InvalidateCache();

            return Ok(new
            {
                success = true,
                isActive = tpl.IsActive,
                message = tpl.IsActive
                    ? $"Đã bật hiển thị mẫu \"{tpl.TemplateName}\"."
                    : $"Đã ẩn mẫu \"{tpl.TemplateName}\" khỏi kho mẫu CV."
            });
        }

        /// <summary>
        /// Cập nhật thông tin hiển thị, màu nhấn, font chữ, thứ tự, cờ PRO và đồng bộ ThemeJson + Cache.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update([FromBody] UpdateTemplateDto? dto)
        {
            if (dto == null || dto.Id <= 0 || string.IsNullOrWhiteSpace(dto.TemplateName))
                return BadRequest(new { success = false, message = "Tên mẫu CV không được để trống." });

            var tpl = await _db.CanvasTemplates.FirstOrDefaultAsync(t => t.Id == dto.Id);
            if (tpl == null)
                return NotFound(new { success = false, message = "Không tìm thấy mẫu CV." });

            if (!dto.IsActive && tpl.IsActive)
            {
                int activeCount = await _db.CanvasTemplates.CountAsync(t => t.IsActive);
                if (activeCount <= 1)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Phải giữ lại ít nhất 1 mẫu CV đang bật cho ứng viên sử dụng."
                    });
                }
            }

            tpl.TemplateName = dto.TemplateName.Trim();
            tpl.IndustryCategory = string.IsNullOrWhiteSpace(dto.IndustryCategory) ? "Chuẩn ATS" : dto.IndustryCategory.Trim();
            tpl.LayoutType = string.IsNullOrWhiteSpace(dto.LayoutType) ? tpl.LayoutType : dto.LayoutType.Trim();
            tpl.Badge = string.IsNullOrWhiteSpace(dto.Badge) ? "Chuẩn ATS" : dto.Badge.Trim();
            tpl.PrimaryFont = string.IsNullOrWhiteSpace(dto.PrimaryFont) ? tpl.PrimaryFont : dto.PrimaryFont.Trim();
            tpl.AccentColor = string.IsNullOrWhiteSpace(dto.AccentColor) ? tpl.AccentColor : dto.AccentColor.Trim();
            tpl.Description = dto.Description?.Trim();
            tpl.SortOrder = dto.SortOrder;
            tpl.IsActive = dto.IsActive;
            tpl.IsPremium = dto.IsPremium;
            tpl.UpdatedAt = DateTime.Now;

            if (!string.IsNullOrWhiteSpace(tpl.ThemeJson))
            {
                try
                {
                    var themeObj = JObject.Parse(tpl.ThemeJson);
                    themeObj["primaryColor"] = tpl.AccentColor;
                    if (themeObj["accentColor"] != null) themeObj["accentColor"] = tpl.AccentColor;
                    if (themeObj["headingFont"] != null) themeObj["headingFont"] = tpl.PrimaryFont;
                    if (themeObj["bodyFont"] != null) themeObj["bodyFont"] = tpl.PrimaryFont;
                    if (themeObj["fontFamily"] != null) themeObj["fontFamily"] = tpl.PrimaryFont;
                    tpl.ThemeJson = themeObj.ToString(Formatting.None);
                }
                catch { /* giữ nguyên ThemeJson nếu không phải JSON chuẩn */ }
            }

            await _db.SaveChangesAsync();
            CanvasTemplateService.InvalidateCache();
            TrySyncTemplateJsonMetadata(tpl, isDeleted: false);

            return Ok(new
            {
                success = true,
                message = $"Đã cập nhật mẫu \"{tpl.TemplateName}\"."
            });
        }

        /// <summary>
        /// Xóa mẫu CV có bảo vệ: chặn xóa cứng nếu đang có CV người dùng sử dụng (hướng dẫn bấm Ẩn mẫu).
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete([FromBody] ToggleTemplateActiveDto? dto)
        {
            if (dto == null || dto.Id <= 0)
                return BadRequest(new { success = false, message = "Thiếu mã mẫu CV." });

            var tpl = await _db.CanvasTemplates.FirstOrDefaultAsync(t => t.Id == dto.Id);
            if (tpl == null)
                return NotFound(new { success = false, message = "Không tìm thấy mẫu CV." });

            int resumeUsage = await _db.Resumes.CountAsync(r => r.CanvasTemplateId == tpl.Id);
            int effectiveUsage = Math.Max(tpl.UsageCount, resumeUsage);
            if (effectiveUsage > 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = $"Mẫu \"{tpl.TemplateName}\" đang có {effectiveUsage} bản CV sử dụng. Vui lòng dùng nút \"Ẩn mẫu\" để bảo toàn CV của người dùng."
                });
            }

            if (tpl.IsActive)
            {
                int activeCount = await _db.CanvasTemplates.CountAsync(t => t.IsActive);
                if (activeCount <= 1)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Không thể xóa mẫu CV đang bật cuối cùng của hệ thống."
                    });
                }
            }

            TrySyncTemplateJsonMetadata(tpl, isDeleted: true);
            _db.CanvasTemplates.Remove(tpl);
            await _db.SaveChangesAsync();
            CanvasTemplateService.InvalidateCache();

            return Ok(new
            {
                success = true,
                message = $"Đã xóa mẫu \"{tpl.TemplateName}\" khỏi kho mẫu CV."
            });
        }

        private void TrySyncTemplateJsonMetadata(CanvasTemplate tpl, bool isDeleted)
        {
            if (_env == null || string.IsNullOrWhiteSpace(tpl.TemplateKey)) return;
            try
            {
                string safeKey = Path.GetFileName(tpl.TemplateKey.Trim());
                if (string.IsNullOrWhiteSpace(safeKey) || safeKey != tpl.TemplateKey.Trim()) return;

                string jsonPath = Path.Combine(_env.ContentRootPath, "Data", "CanvasTemplates", $"{safeKey}.json");
                if (!System.IO.File.Exists(jsonPath)) return;

                var root = JObject.Parse(System.IO.File.ReadAllText(jsonPath));
                if (root["metadata"] is JObject meta)
                {
                    meta["templateName"] = tpl.TemplateName;
                    meta["industryCategory"] = tpl.IndustryCategory;
                    meta["layoutType"] = tpl.LayoutType;
                    meta["badge"] = tpl.Badge;
                    meta["primaryFont"] = tpl.PrimaryFont;
                    meta["accentColor"] = tpl.AccentColor;
                    meta["description"] = tpl.Description ?? string.Empty;
                    meta["isPremium"] = tpl.IsPremium;
                    meta["sortOrder"] = tpl.SortOrder;
                    if (isDeleted) meta["isDeleted"] = true;
                    else meta.Remove("isDeleted");
                }
                if (root["theme"] is JObject themeObj)
                {
                    themeObj["primaryColor"] = tpl.AccentColor;
                    if (themeObj["accentColor"] != null) themeObj["accentColor"] = tpl.AccentColor;
                    if (themeObj["headingFont"] != null) themeObj["headingFont"] = tpl.PrimaryFont;
                    if (themeObj["bodyFont"] != null) themeObj["bodyFont"] = tpl.PrimaryFont;
                    if (themeObj["fontFamily"] != null) themeObj["fontFamily"] = tpl.PrimaryFont;
                }
                System.IO.File.WriteAllText(jsonPath, root.ToString(Formatting.Indented));
            }
            catch { /* không chặn thao tác lưu DB nếu file chỉ đọc */ }
        }
    }

    public sealed class TemplateAdminRowVm
    {
        public int Id { get; set; }
        public string TemplateKey { get; set; } = string.Empty;
        public string TemplateName { get; set; } = string.Empty;
        public string IndustryCategory { get; set; } = string.Empty;
        public string LayoutType { get; set; } = string.Empty;
        public string Badge { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string PrimaryFont { get; set; } = string.Empty;
        public string AccentColor { get; set; } = "#2563eb";
        public bool IsActive { get; set; }
        public bool IsPremium { get; set; }
        public int SortOrder { get; set; }
        public int UsageCount { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public sealed class ToggleTemplateActiveDto
    {
        public int Id { get; set; }
    }

    public sealed class CreateTemplateDto
    {
        public string TemplateName { get; set; } = string.Empty;
        public string? TemplateKey { get; set; }
        public string? IndustryCategory { get; set; }
        public string? LayoutType { get; set; }
        public string? Badge { get; set; }
        public string? PrimaryFont { get; set; }
        public string? AccentColor { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsPremium { get; set; }
    }

    public sealed class UpdateTemplateDto
    {
        public int Id { get; set; }
        public string TemplateName { get; set; } = string.Empty;
        public string? IndustryCategory { get; set; }
        public string? LayoutType { get; set; }
        public string? Badge { get; set; }
        public string? PrimaryFont { get; set; }
        public string? AccentColor { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsPremium { get; set; }
    }
}
