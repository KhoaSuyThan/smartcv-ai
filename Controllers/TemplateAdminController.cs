using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// Hỗ trợ Live Preview A4 thật, phân trang, lọc, bật/ẩn nhanh và chỉnh sửa trực quan 2 bước.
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
        public async Task<IActionResult> Index(string? q = null, string? status = null, string? layout = null, int page = 1)
        {
            const int pageSize = 10; // Chia 20 mẫu thành đúng 2 trang (10 mẫu/trang) gọn và nhẹ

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
                SortOrder = t.SortOrder,
                UsageCount = Math.Max(t.UsageCount, resumeCounts.GetValueOrDefault(t.Id, 0)),
                UpdatedAt = t.UpdatedAt
            }).ToList();

            // Thống kê tổng trước khi áp bộ lọc tìm kiếm
            ViewBag.TotalCount = rows.Count;
            ViewBag.ActiveCount = rows.Count(r => r.IsActive);
            ViewBag.HiddenCount = rows.Count(r => !r.IsActive);
            ViewBag.TotalUsage = rows.Sum(r => r.UsageCount);
            ViewBag.LayoutOptions = rows
                .Select(r => r.LayoutType)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToList();

            // Danh sách nhãn Badge chuẩn tổng hợp từ DB + preset để chọn bằng dropdown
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
            ViewBag.CurrentPage = currentPage;
            ViewBag.TotalPages = totalPages;
            ViewBag.PageSize = pageSize;
            ViewBag.FilteredCount = filteredCount;

            return View(pagedList);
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

            // Không cho phép ẩn mẫu đang bật cuối cùng để tránh kho Tạo CV bị trống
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
        /// Cập nhật thông tin hiển thị, màu nhấn, font chữ, thứ tự và đồng bộ ThemeJson + Cache.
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
            tpl.UpdatedAt = DateTime.Now;

            // Đồng bộ màu nhấn & font chữ vào ThemeJson để Live Preview và CV tạo mới phản ánh đúng thay đổi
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
            TrySyncTemplateJsonMetadata(tpl);

            return Ok(new
            {
                success = true,
                message = $"Đã cập nhật mẫu \"{tpl.TemplateName}\"."
            });
        }

        // Đồng bộ metadata & theme sang tệp JSON gốc trong Data/CanvasTemplates (nếu tồn tại) để giữ đồng nhất khi khởi động lại
        private void TrySyncTemplateJsonMetadata(CanvasTemplate tpl)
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
                    meta["sortOrder"] = tpl.SortOrder;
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
        public int SortOrder { get; set; }
        public int UsageCount { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public sealed class ToggleTemplateActiveDto
    {
        public int Id { get; set; }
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
    }
}
