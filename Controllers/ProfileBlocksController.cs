using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Controllers
{
    public sealed class SyncProfileToResumesRequest
    {
        public bool IncludeBasicProfile { get; set; } = false;
        public bool IncludePriorityBlocks { get; set; } = false;
        public int? BlockId { get; set; }
        public int? CurrentResumeId { get; set; }
    }

    public sealed class ProfileBlockBatchDto
    {
        public List<ProfileBlockDto> Items { get; set; } = new();
    }

    public sealed class ProfileBlockDto
    {
        public string Category { get; set; } = "experience";
        public string Title { get; set; } = string.Empty;
        public string? Organization { get; set; }
        public string? TimeRange { get; set; }
        public string? DescriptionHtml { get; set; }
        public string? ExtraJson { get; set; }
        /// <summary>Thẻ ngành IT (lưu trong ContentJson, không cần đổi schema DB).</summary>
        public List<string>? RoleTags { get; set; }
        public bool IsDefault { get; set; }
        public int SortOrder { get; set; }
    }

    public sealed class ContactLinksDto
    {
        public string? Github { get; set; }
        public string? Portfolio { get; set; }
        public string? Linkedin { get; set; }
        public string? Address { get; set; }
    }

    public sealed class RoleTagDto
    {
        public string? Name { get; set; }
    }

    /// <summary>
    /// Quản lý Kho thông tin cá nhân tái sử dụng (UserProfileBlocks - SMARTCV-72),
    /// tối đa 3 ảnh đại diện ưu tiên, 4 liên kết IT đồng bộ 2 chiều với /Account/Profile
    /// và đồng bộ 1 chạm lên 1 hoặc tất cả CV (cả Resumes và ResumeCanvasDocuments).
    /// </summary>
    [Authorize(Roles = "User,Admin")]
    public sealed class ProfileBlocksController : Controller
    {
        public const string AvatarCategory = ProfileContactLinksHelper.AvatarCategory;
        public const string LegacyAvatarCategory = ProfileContactLinksHelper.LegacyAvatarCategory;
        public const string ContactLinksCategory = ProfileContactLinksHelper.ContactLinksCategory;
        public const string CustomRoleTagsCategory = "custom_role_tags";
        private const int MaxCustomRoleTags = 30;

        // Whitelist 7 nhóm thông tin tái sử dụng trong CV
        private static readonly HashSet<string> AllowedCategories = new(StringComparer.OrdinalIgnoreCase)
        {
            "education",
            "experience",
            "project",
            "certificate",
            "award",
            "hobby",
            "skill"
        };

        // Whitelist thẻ ngành IT chuẩn để phân loại nhanh khối CV (lưu bên trong ContentJson)
        private static readonly string[] CanonicalRoleTags =
        {
            "Backend",
            "Frontend",
            "Full-Stack",
            "AI / Data",
            "Mobile",
            "QA / DevOps",
            "Chung"
        };

        private static string? CleanRoleTagLabel(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string noTags = Regex.Replace(raw, @"<[^>]+>", " ");
            string cleaned = Regex.Replace(noTags, @"[\r\n\t\x00-\x1F]+", " ").Trim();
            cleaned = Regex.Replace(cleaned, @"\s{2,}", " ");
            if (cleaned.Length == 0) return null;
            return cleaned.Length > 40 ? cleaned[..40].Trim() : cleaned;
        }

        private static List<string> NormalizeRoleTags(IEnumerable<string>? rawTags)
        {
            if (rawTags == null) return new List<string>();
            var result = new List<string>();
            foreach (var raw in rawTags)
            {
                string? cleaned = CleanRoleTagLabel(raw);
                if (string.IsNullOrEmpty(cleaned)) continue;
                string? canonical = CanonicalRoleTags.FirstOrDefault(t =>
                    string.Equals(t, cleaned, StringComparison.OrdinalIgnoreCase));
                string finalTag = canonical ?? cleaned;
                if (!result.Contains(finalTag, StringComparer.OrdinalIgnoreCase))
                {
                    result.Add(finalTag);
                }
            }
            // Nếu đã gắn ngành cụ thể thì bỏ nhãn "Chung" dư thừa
            if (result.Count > 1)
                result.RemoveAll(t => string.Equals(t, "Chung", StringComparison.OrdinalIgnoreCase));
            return result.Take(6).ToList();
        }

        private async Task<List<string>> LoadCustomRoleTagsAsync(int userId, CancellationToken ct)
        {
            var customTags = new List<string>();
            var row = await _db.UserProfileBlocks.AsNoTracking()
                .Where(b => b.UserID == userId && b.Category == CustomRoleTagsCategory)
                .OrderByDescending(b => b.UpdatedAt)
                .ThenByDescending(b => b.Id)
                .Select(b => b.ContentJson)
                .FirstOrDefaultAsync(ct);

            if (!string.IsNullOrWhiteSpace(row))
            {
                try
                {
                    var jo = JObject.Parse(row);
                    if (jo["tags"] is JArray arr)
                    {
                        foreach (var t in arr.Values<string>())
                        {
                            string? cleaned = CleanRoleTagLabel(t);
                            if (!string.IsNullOrEmpty(cleaned) &&
                                !CanonicalRoleTags.Contains(cleaned, StringComparer.OrdinalIgnoreCase) &&
                                !customTags.Contains(cleaned, StringComparer.OrdinalIgnoreCase))
                            {
                                customTags.Add(cleaned);
                            }
                        }
                    }
                }
                catch
                {
                    // Bỏ qua JSON hỏng
                }
            }

            // Gộp thêm các thẻ tùy chỉnh đã được gắn sẵn trên các block hiện hữu của user
            var existingContents = await _db.UserProfileBlocks.AsNoTracking()
                .Where(b => b.UserID == userId &&
                            b.Category != AvatarCategory &&
                            b.Category != LegacyAvatarCategory &&
                            b.Category != ContactLinksCategory &&
                            b.Category != CustomRoleTagsCategory &&
                            b.ContentJson != null)
                .Select(b => b.ContentJson)
                .ToListAsync(ct);

            foreach (var c in existingContents)
            {
                foreach (var t in ExtractRoleTags(c))
                {
                    if (!CanonicalRoleTags.Contains(t, StringComparer.OrdinalIgnoreCase) &&
                        !customTags.Contains(t, StringComparer.OrdinalIgnoreCase))
                    {
                        customTags.Add(t);
                    }
                }
            }

            return customTags.Take(MaxCustomRoleTags).ToList();
        }

        private async Task SaveCustomRoleTagsListAsync(int userId, List<string> tags, CancellationToken ct)
        {
            string json = JsonConvert.SerializeObject(new { tags });
            var existing = await _db.UserProfileBlocks
                .Where(b => b.UserID == userId && b.Category == CustomRoleTagsCategory)
                .OrderByDescending(b => b.Id)
                .FirstOrDefaultAsync(ct);

            if (existing != null)
            {
                existing.ContentJson = json;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                _db.UserProfileBlocks.Add(new UserProfileBlock
                {
                    UserID = userId,
                    Category = CustomRoleTagsCategory,
                    Title = "Danh sách ngành tùy chỉnh",
                    ContentJson = json,
                    IsDefault = false,
                    DisplayOrder = 0,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }
            await _db.SaveChangesAsync(ct);
        }

        private static List<string> ExtractRoleTags(string? contentJson)
        {
            if (string.IsNullOrWhiteSpace(contentJson)) return new List<string>();
            try
            {
                var jo = JObject.Parse(contentJson);
                if (jo["roleTags"] is JArray arr)
                {
                    return NormalizeRoleTags(arr.Values<string>().Where(v => !string.IsNullOrWhiteSpace(v))!);
                }
            }
            catch
            {
                // Bỏ qua JSON không đúng định dạng roleTags
            }
            return new List<string>();
        }

        private static string? MergeRoleTagsIntoContentJson(string? baseContentJson, List<string>? incomingRoleTags)
        {
            if (incomingRoleTags == null)
                return ProfileContactLinksHelper.TrimMax(baseContentJson, 2000);

            JObject jo;
            try
            {
                jo = !string.IsNullOrWhiteSpace(baseContentJson) ? JObject.Parse(baseContentJson) : new JObject();
            }
            catch
            {
                jo = new JObject();
            }

            var cleaned = NormalizeRoleTags(incomingRoleTags);
            if (cleaned.Count > 0)
                jo["roleTags"] = new JArray(cleaned);
            else
                jo.Remove("roleTags");

            if (!jo.HasValues) return null;
            return ProfileContactLinksHelper.TrimMax(jo.ToString(Formatting.None), 2000);
        }

        private readonly AppDbContext _db;
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly IMemoryCache _cache;

        public ProfileBlocksController(
            AppDbContext db,
            IConfiguration config,
            IWebHostEnvironment env,
            IMemoryCache cache)
        {
            _db = db;
            _config = config;
            _env = env;
            _cache = cache;
        }

        private int GetCurrentUserId()
        {
            var claim = User?.FindFirst("UserID")?.Value ?? User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out int uid) ? uid : 0;
        }

        private string GetAvatarStorageDir()
        {
            string uploadsRoot = AppRuntimeHelper.GetUploadsFolder(_config, _env.ContentRootPath);
            string dir = Path.Combine(uploadsRoot, "profile-avatars");
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static bool IsAvatarCategory(string? category) =>
            string.Equals(category, AvatarCategory, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(category, LegacyAvatarCategory, StringComparison.OrdinalIgnoreCase);

        // =========================================================================
        // 1. API LẤY THÔNG TIN CƠ BẢN ĐỂ MATCH VÀO CV (Họ tên, Email, SĐT, 4 liên kết IT, 3 Avatar)
        // =========================================================================
        [HttpGet("/api/profile-blocks/basic-profile")]
        public async Task<IActionResult> GetBasicProfile(CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            var user = await _db.Users
                .Where(u => u.UserID == userId)
                .FirstOrDefaultAsync(ct);

            var avatarBlocks = await _db.UserProfileBlocks.AsNoTracking()
                .Where(b => b.UserID == userId && (b.Category == AvatarCategory || b.Category == LegacyAvatarCategory))
                .OrderByDescending(b => b.IsDefault)
                .ThenByDescending(b => b.UpdatedAt)
                .Select(b => new { b.Id, b.IsDefault, b.UpdatedAt })
                .ToListAsync(ct);

            // Tự đồng bộ 1 lần ảnh đại diện từ /Account/Profile sang Kho cá nhân nếu Kho chưa có ảnh
            if (avatarBlocks.Count == 0 && user != null && !string.IsNullOrWhiteSpace(user.AvatarUrl))
            {
                string uploadsRoot = AppRuntimeHelper.GetUploadsFolder(_config, _env.ContentRootPath);
                if (await ProfileContactLinksHelper.SyncAvatarFromUserProfileAsync(_db, user, uploadsRoot, ct))
                {
                    avatarBlocks = await _db.UserProfileBlocks.AsNoTracking()
                        .Where(b => b.UserID == userId && (b.Category == AvatarCategory || b.Category == LegacyAvatarCategory))
                        .OrderByDescending(b => b.IsDefault)
                        .ThenByDescending(b => b.UpdatedAt)
                        .Select(b => new { b.Id, b.IsDefault, b.UpdatedAt })
                        .ToListAsync(ct);
                }
            }

            var avatars = avatarBlocks.Select(a => new
            {
                id = a.Id,
                url = $"/api/profile-blocks/avatar/{a.Id}?v={a.UpdatedAt.Ticks}",
                isDefault = a.IsDefault
            }).ToList();
            var primaryAvatar = avatars.FirstOrDefault(a => a.isDefault) ?? avatars.FirstOrDefault();

            var links = await ProfileContactLinksHelper.LoadEffectiveLinksAsync(
                _db, userId, user?.PortfolioLinks, user?.Address, ct);

            return Ok(new
            {
                success = true,
                fullname = (user?.FullName ?? string.Empty).Trim(),
                email = (user?.Email ?? string.Empty).Trim(),
                phone = NormalizePhone(user?.Phone),
                address = links.Address,
                github = links.Github,
                portfolio = links.Portfolio,
                linkedin = links.Linkedin,
                avatarUrl = primaryAvatar?.url,
                avatars
            });
        }

        // =========================================================================
        // 2. API LẤY & LƯU ĐỒNG BỘ 2 CHIỀU 4 TRƯỜNG LIÊN KẾT IT VỚI /Account/Profile
        // =========================================================================
        [HttpGet("/api/profile-blocks/contact-links")]
        public async Task<IActionResult> GetContactLinks(CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            var user = await _db.Users.AsNoTracking()
                .Where(u => u.UserID == userId)
                .Select(u => new { u.PortfolioLinks, u.Address })
                .FirstOrDefaultAsync(ct);

            var links = await ProfileContactLinksHelper.LoadEffectiveLinksAsync(
                _db, userId, user?.PortfolioLinks, user?.Address, ct);

            return Ok(new
            {
                success = true,
                github = links.Github,
                portfolio = links.Portfolio,
                linkedin = links.Linkedin,
                address = links.Address
            });
        }

        [HttpPut("/api/profile-blocks/contact-links")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveContactLinks([FromBody] ContactLinksDto? dto, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            var cleaned = await ProfileContactLinksHelper.SaveAndSyncToUserAsync(
                _db,
                userId,
                new ProfileContactLinksData
                {
                    Github = dto?.Github ?? string.Empty,
                    Portfolio = dto?.Portfolio ?? string.Empty,
                    Linkedin = dto?.Linkedin ?? string.Empty,
                    Address = dto?.Address ?? string.Empty
                },
                ct);

            return Ok(new
            {
                success = true,
                message = "Đã lưu liên kết IT vào Kho cá nhân & đồng bộ sang Hồ sơ tài khoản.",
                github = cleaned.Github,
                portfolio = cleaned.Portfolio,
                linkedin = cleaned.Linkedin,
                address = cleaned.Address
            });
        }

        // =========================================================================
        // 2b. API QUẢN LÝ NGÀNH TÙY CHỈNH (CUSTOM ROLE TAGS - 0 ĐỔI SCHEMA DB)
        // =========================================================================
        [HttpGet("/api/profile-blocks/role-tags")]
        public async Task<IActionResult> GetRoleTags(CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            var defaultTags = CanonicalRoleTags.ToList();
            var customTags = await LoadCustomRoleTagsAsync(userId, ct);
            var allTags = defaultTags.Where(t => !string.Equals(t, "Chung", StringComparison.OrdinalIgnoreCase))
                .Concat(customTags)
                .Append("Chung")
                .ToList();

            return Ok(new { success = true, defaultTags, customTags, allTags });
        }

        [HttpPost("/api/profile-blocks/role-tags")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddRoleTag([FromBody] RoleTagDto? dto, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            string? cleaned = CleanRoleTagLabel(dto?.Name);
            if (string.IsNullOrEmpty(cleaned))
                return BadRequest(new { success = false, message = "Vui lòng nhập tên ngành hợp lệ (tối đa 40 ký tự)." });

            if (string.Equals(cleaned, "all", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cleaned, "Tất cả", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { success = false, message = "Tên ngành này đã được hệ thống sử dụng." });

            if (CanonicalRoleTags.Contains(cleaned, StringComparer.OrdinalIgnoreCase))
                return BadRequest(new { success = false, message = $"Ngành \"{cleaned}\" đã có sẵn trong danh sách." });

            var customTags = await LoadCustomRoleTagsAsync(userId, ct);
            if (customTags.Contains(cleaned, StringComparer.OrdinalIgnoreCase))
                return BadRequest(new { success = false, message = $"Ngành \"{cleaned}\" đã tồn tại." });

            if (customTags.Count >= MaxCustomRoleTags)
                return BadRequest(new { success = false, message = $"Tối đa {MaxCustomRoleTags} ngành tùy chỉnh." });

            customTags.Add(cleaned);
            await SaveCustomRoleTagsListAsync(userId, customTags, ct);

            var defaultTags = CanonicalRoleTags.ToList();
            var allTags = defaultTags.Where(t => !string.Equals(t, "Chung", StringComparison.OrdinalIgnoreCase))
                .Concat(customTags)
                .Append("Chung")
                .ToList();

            return Ok(new
            {
                success = true,
                tag = cleaned,
                message = $"Đã thêm ngành \"{cleaned}\".",
                defaultTags,
                customTags,
                allTags
            });
        }

        [HttpDelete("/api/profile-blocks/role-tags")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteRoleTag([FromQuery] string? name, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            string? cleaned = CleanRoleTagLabel(name);
            if (string.IsNullOrEmpty(cleaned))
                return BadRequest(new { success = false, message = "Thiếu tên ngành cần xóa." });

            var row = await _db.UserProfileBlocks
                .Where(b => b.UserID == userId && b.Category == CustomRoleTagsCategory)
                .OrderByDescending(b => b.Id)
                .FirstOrDefaultAsync(ct);

            var savedTags = new List<string>();
            if (row != null && !string.IsNullOrWhiteSpace(row.ContentJson))
            {
                try
                {
                    var jo = JObject.Parse(row.ContentJson);
                    if (jo["tags"] is JArray arr)
                    {
                        savedTags = arr.Values<string>()
                            .Select(CleanRoleTagLabel)
                            .Where(x => !string.IsNullOrEmpty(x) && !string.Equals(x, cleaned, StringComparison.OrdinalIgnoreCase))
                            .Cast<string>()
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList();
                    }
                }
                catch { }
                row.ContentJson = JsonConvert.SerializeObject(new { tags = savedTags });
                row.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
            }

            var defaultTags = CanonicalRoleTags.ToList();
            var allTags = defaultTags.Where(t => !string.Equals(t, "Chung", StringComparison.OrdinalIgnoreCase))
                .Concat(savedTags)
                .Append("Chung")
                .ToList();

            return Ok(new
            {
                success = true,
                message = $"Đã xóa ngành \"{cleaned}\".",
                defaultTags,
                customTags = savedTags,
                allTags
            });
        }

        // =========================================================================
        // 3. API LẤY / THÊM / SỬA / XÓA / ƯU TIÊN CÁC KHỐI TÁI SỬ DỤNG
        // =========================================================================
        [HttpGet("/api/profile-blocks")]
        public async Task<IActionResult> List([FromQuery] string? category = null, [FromQuery] string? roleTag = null, CancellationToken ct = default)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            // Tự đồng bộ kỹ năng từ /Account/Profile sang Kho cá nhân nếu người dùng có dữ liệu sẵn
            if (string.IsNullOrWhiteSpace(category) ||
                string.Equals(category.Trim(), ProfileContactLinksHelper.SkillCategory, StringComparison.OrdinalIgnoreCase))
            {
                var currentUser = await _db.Users.FirstOrDefaultAsync(u => u.UserID == userId, ct);
                if (currentUser != null && !string.IsNullOrWhiteSpace(currentUser.Skills))
                {
                    await ProfileContactLinksHelper.SyncSkillsFromUserProfileAsync(_db, currentUser, ct);
                }
            }

            var query = _db.UserProfileBlocks.AsNoTracking()
                .Where(b => b.UserID == userId &&
                            b.Category != AvatarCategory &&
                            b.Category != LegacyAvatarCategory &&
                            b.Category != ContactLinksCategory &&
                            b.Category != CustomRoleTagsCategory);

            if (!string.IsNullOrWhiteSpace(category) && AllowedCategories.Contains(category.Trim()))
            {
                string cat = category.Trim().ToLowerInvariant();
                query = query.Where(b => b.Category == cat);
            }

            var rawItems = await query
                .OrderByDescending(b => b.IsDefault)
                .ThenBy(b => b.DisplayOrder)
                .ThenByDescending(b => b.UpdatedAt)
                .Select(b => new
                {
                    id = b.Id,
                    category = b.Category,
                    title = b.Title,
                    organization = b.Organization,
                    timeRange = b.TimeRange,
                    descriptionHtml = b.DescriptionHtml,
                    extraJson = b.ContentJson,
                    isDefault = b.IsDefault,
                    sortOrder = b.DisplayOrder,
                    updatedAt = b.UpdatedAt
                })
                .ToListAsync(ct);

            string filterTag = (roleTag ?? string.Empty).Trim();
            var items = rawItems
                .Select(b => new
                {
                    b.id,
                    b.category,
                    b.title,
                    b.organization,
                    b.timeRange,
                    b.descriptionHtml,
                    b.extraJson,
                    roleTags = ExtractRoleTags(b.extraJson),
                    b.isDefault,
                    b.sortOrder,
                    b.updatedAt
                })
                .Where(b =>
                {
                    if (string.IsNullOrEmpty(filterTag) ||
                        string.Equals(filterTag, "all", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(filterTag, "Tất cả", StringComparison.OrdinalIgnoreCase))
                        return true;
                    if (string.Equals(filterTag, "Chung", StringComparison.OrdinalIgnoreCase))
                        return b.roleTags.Count == 0 || b.roleTags.Contains("Chung", StringComparer.OrdinalIgnoreCase);
                    return b.roleTags.Contains(filterTag, StringComparer.OrdinalIgnoreCase);
                })
                .ToList();

            return Ok(new { success = true, items });
        }

        [HttpPost("/api/profile-blocks")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([FromBody] ProfileBlockDto? dto, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            if (dto == null || string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest(new { success = false, message = "Vui lòng nhập tiêu đề cho mục thông tin." });

            string category = (dto.Category ?? string.Empty).Trim().ToLowerInvariant();
            if (!AllowedCategories.Contains(category))
                return BadRequest(new { success = false, message = "Nhóm thông tin không hợp lệ." });

            // Cho phép bật nhiều mục ưu tiên trong cùng 1 nhóm (điền tuần tự vào items.0, items.1, items.2...)
            var entity = new UserProfileBlock
            {
                UserID = userId,
                Category = category,
                Title = ProfileContactLinksHelper.TrimMax(dto.Title, 180) ?? string.Empty,
                Organization = ProfileContactLinksHelper.TrimMax(dto.Organization, 180),
                TimeRange = ProfileContactLinksHelper.TrimMax(dto.TimeRange, 80),
                DescriptionHtml = SanitizePlainMultiline(dto.DescriptionHtml),
                ContentJson = MergeRoleTagsIntoContentJson(dto.ExtraJson, dto.RoleTags),
                IsDefault = dto.IsDefault,
                DisplayOrder = dto.SortOrder,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _db.UserProfileBlocks.Add(entity);
            await _db.SaveChangesAsync(ct);

            return Ok(new
            {
                success = true,
                message = "Đã lưu vào Kho thông tin CV.",
                item = new
                {
                    id = entity.Id,
                    category = entity.Category,
                    title = entity.Title,
                    organization = entity.Organization,
                    timeRange = entity.TimeRange,
                    descriptionHtml = entity.DescriptionHtml,
                    extraJson = entity.ContentJson,
                    roleTags = ExtractRoleTags(entity.ContentJson),
                    isDefault = entity.IsDefault,
                    sortOrder = entity.DisplayOrder,
                    updatedAt = entity.UpdatedAt
                }
            });
        }

        [HttpPost("/api/profile-blocks/batch")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBatch([FromBody] ProfileBlockBatchDto? req, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            if (req == null || req.Items == null || req.Items.Count == 0)
                return BadRequest(new { success = false, message = "Danh sách mục trống." });

            if (req.Items.Count > 50)
                return BadRequest(new { success = false, message = "Mỗi lần lưu nhanh tối đa 50 mục." });

            var validEntities = new List<UserProfileBlock>();
            foreach (var dto in req.Items)
            {
                if (dto == null || string.IsNullOrWhiteSpace(dto.Title)) continue;
                string category = (dto.Category ?? string.Empty).Trim().ToLowerInvariant();
                if (!AllowedCategories.Contains(category)) continue;

                validEntities.Add(new UserProfileBlock
                {
                    UserID = userId,
                    Category = category,
                    Title = ProfileContactLinksHelper.TrimMax(dto.Title, 180) ?? string.Empty,
                    Organization = ProfileContactLinksHelper.TrimMax(dto.Organization, 180),
                    TimeRange = ProfileContactLinksHelper.TrimMax(dto.TimeRange, 80),
                    DescriptionHtml = SanitizePlainMultiline(dto.DescriptionHtml),
                    ContentJson = MergeRoleTagsIntoContentJson(dto.ExtraJson, dto.RoleTags),
                    IsDefault = false,
                    DisplayOrder = dto.SortOrder,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }

            if (validEntities.Count == 0)
                return BadRequest(new { success = false, message = "Không có mục hợp lệ để lưu." });

            // Hỗ trợ cả SQL Server transaction thực lẫn EF Core InMemory provider trong Unit Test
            bool supportsTx = _db.Database.IsRelational();
            await using var tx = supportsTx ? await _db.Database.BeginTransactionAsync(ct) : null;
            try
            {
                _db.UserProfileBlocks.AddRange(validEntities);
                await _db.SaveChangesAsync(ct);
                if (tx != null) await tx.CommitAsync(ct);
            }
            catch
            {
                if (tx != null) await tx.RollbackAsync(ct);
                throw;
            }

            return Ok(new
            {
                success = true,
                createdCount = validEntities.Count,
                message = $"Đã thêm nhanh {validEntities.Count} mục vào Kho cá nhân."
            });
        }

        [HttpPut("/api/profile-blocks/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(int id, [FromBody] ProfileBlockDto? dto, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            var entity = await _db.UserProfileBlocks
                .FirstOrDefaultAsync(b => b.Id == id && b.UserID == userId &&
                                          b.Category != AvatarCategory &&
                                          b.Category != LegacyAvatarCategory &&
                                          b.Category != ContactLinksCategory &&
                                          b.Category != CustomRoleTagsCategory, ct);
            if (entity == null)
                return NotFound(new { success = false, message = "Không tìm thấy mục thông tin cần sửa." });

            if (dto == null || string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest(new { success = false, message = "Vui lòng nhập tiêu đề." });

            string category = (dto.Category ?? entity.Category).Trim().ToLowerInvariant();
            if (!AllowedCategories.Contains(category))
                return BadRequest(new { success = false, message = "Nhóm thông tin không hợp lệ." });

            entity.Category = category;
            entity.Title = ProfileContactLinksHelper.TrimMax(dto.Title, 180) ?? entity.Title;
            entity.Organization = ProfileContactLinksHelper.TrimMax(dto.Organization, 180);
            entity.TimeRange = ProfileContactLinksHelper.TrimMax(dto.TimeRange, 80);
            entity.DescriptionHtml = SanitizePlainMultiline(dto.DescriptionHtml);
            entity.ContentJson = MergeRoleTagsIntoContentJson(dto.ExtraJson ?? entity.ContentJson, dto.RoleTags);
            entity.IsDefault = dto.IsDefault;
            entity.DisplayOrder = dto.SortOrder;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);

            return Ok(new
            {
                success = true,
                message = "Đã cập nhật mục thông tin.",
                item = new
                {
                    id = entity.Id,
                    category = entity.Category,
                    title = entity.Title,
                    organization = entity.Organization,
                    timeRange = entity.TimeRange,
                    descriptionHtml = entity.DescriptionHtml,
                    extraJson = entity.ContentJson,
                    roleTags = ExtractRoleTags(entity.ContentJson),
                    isDefault = entity.IsDefault,
                    sortOrder = entity.DisplayOrder,
                    updatedAt = entity.UpdatedAt
                }
            });
        }

        [HttpPut("/api/profile-blocks/{id:int}/default")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleDefaultBlock(int id, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            var target = await _db.UserProfileBlocks
                .FirstOrDefaultAsync(b => b.Id == id && b.UserID == userId &&
                                          b.Category != AvatarCategory &&
                                          b.Category != LegacyAvatarCategory &&
                                          b.Category != ContactLinksCategory &&
                                          b.Category != CustomRoleTagsCategory, ct);
            if (target == null)
                return NotFound(new { success = false, message = "Không tìm thấy mục thông tin." });

            bool nextState = !target.IsDefault;
            // Cho phép bật nhiều mục ưu tiên độc lập trong cùng một nhóm (Kỹ năng, Dự án, Bằng cấp, Học vấn...)
            target.IsDefault = nextState;
            target.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            return Ok(new
            {
                success = true,
                isDefault = nextState,
                message = nextState ? "Đã bật ưu tiên cho mục này." : "Đã tắt ưu tiên."
            });
        }

        [HttpDelete("/api/profile-blocks/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            var entity = await _db.UserProfileBlocks
                .FirstOrDefaultAsync(b => b.Id == id && b.UserID == userId &&
                                          b.Category != AvatarCategory &&
                                          b.Category != LegacyAvatarCategory &&
                                          b.Category != ContactLinksCategory &&
                                          b.Category != CustomRoleTagsCategory, ct);
            if (entity == null)
                return NotFound(new { success = false, message = "Không tìm thấy mục thông tin cần xóa." });

            _db.UserProfileBlocks.Remove(entity);
            await _db.SaveChangesAsync(ct);

            return Ok(new { success = true, message = "Đã xóa mục khỏi Kho thông tin CV." });
        }

        // =========================================================================
        // 4. UPLOAD (TỐI ĐA 3 ẢNH), CHỌN ẢNH ƯU TIÊN, XÓA & PHỤC VỤ ẢNH ĐẠI DIỆN CV
        // =========================================================================
        [HttpPost("/api/profile-blocks/avatar")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadAvatar(IFormFile? file, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            var existingAvatars = await _db.UserProfileBlocks
                .Where(b => b.UserID == userId && (b.Category == AvatarCategory || b.Category == LegacyAvatarCategory))
                .OrderByDescending(b => b.IsDefault)
                .ThenByDescending(b => b.UpdatedAt)
                .ToListAsync(ct);

            if (existingAvatars.Count >= 3)
                return BadRequest(new { success = false, message = "Tối đa 3 ảnh đại diện. Hãy xóa bớt 1 ảnh trước khi tải mới." });

            var validation = FileSecurityHelper.ValidateImage(file, maxBytes: 3 * 1024 * 1024);
            if (!validation.IsValid || file == null)
                return BadRequest(new { success = false, message = validation.ErrorMessage ?? "Ảnh không hợp lệ." });

            string dir = GetAvatarStorageDir();
            string storedName = $"avatar_{userId}_{Guid.NewGuid():N}{validation.SafeExtension}";
            string fullPath = Path.Combine(dir, storedName);

            await using (var fs = System.IO.File.Create(fullPath))
            {
                await file.CopyToAsync(fs, ct);
            }

            string mime = validation.SafeExtension switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                ".bmp" => "image/bmp",
                ".avif" => "image/avif",
                _ => "image/jpeg"
            };

            // Ảnh đầu tiên tự động đặt làm ảnh ưu tiên
            bool makeDefault = existingAvatars.All(a => !a.IsDefault);
            var block = new UserProfileBlock
            {
                UserID = userId,
                Category = AvatarCategory,
                Title = "Ảnh đại diện CV",
                ContentJson = JsonConvert.SerializeObject(new { fileName = storedName, mimeType = mime }),
                IsDefault = makeDefault,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.UserProfileBlocks.Add(block);
            await _db.SaveChangesAsync(ct);

            var list = existingAvatars.Append(block)
                .OrderByDescending(b => b.IsDefault)
                .ThenByDescending(b => b.UpdatedAt)
                .Select(a => new
                {
                    id = a.Id,
                    url = $"/api/profile-blocks/avatar/{a.Id}?v={a.UpdatedAt.Ticks}",
                    isDefault = a.IsDefault
                }).ToList();

            return Ok(new
            {
                success = true,
                message = "Đã thêm ảnh đại diện.",
                avatarUrl = list.FirstOrDefault(x => x.isDefault)?.url ?? list.FirstOrDefault()?.url,
                avatars = list
            });
        }

        [HttpPut("/api/profile-blocks/avatar/{blockId:int}/default")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetDefaultAvatar(int blockId, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            var avatars = await _db.UserProfileBlocks
                .Where(b => b.UserID == userId && (b.Category == AvatarCategory || b.Category == LegacyAvatarCategory))
                .ToListAsync(ct);
            var target = avatars.FirstOrDefault(a => a.Id == blockId);
            if (target == null)
                return NotFound(new { success = false, message = "Không tìm thấy ảnh đại diện." });

            foreach (var a in avatars)
            {
                a.IsDefault = a.Id == blockId;
                a.UpdatedAt = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(ct);

            var list = avatars
                .OrderByDescending(b => b.IsDefault)
                .ThenByDescending(b => b.UpdatedAt)
                .Select(a => new
                {
                    id = a.Id,
                    url = $"/api/profile-blocks/avatar/{a.Id}?v={a.UpdatedAt.Ticks}",
                    isDefault = a.IsDefault
                }).ToList();

            return Ok(new
            {
                success = true,
                message = "Đã chọn ảnh ưu tiên.",
                avatarUrl = list.FirstOrDefault(x => x.isDefault)?.url,
                avatars = list
            });
        }

        [HttpDelete("/api/profile-blocks/avatar/{blockId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAvatar(int blockId, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });

            var target = await _db.UserProfileBlocks
                .FirstOrDefaultAsync(b => b.Id == blockId && b.UserID == userId &&
                                          (b.Category == AvatarCategory || b.Category == LegacyAvatarCategory), ct);
            if (target == null)
                return NotFound(new { success = false, message = "Không tìm thấy ảnh đại diện." });

            bool wasDefault = target.IsDefault;
            TryDeleteOldAvatar(GetAvatarStorageDir(), target.ContentJson);
            _db.UserProfileBlocks.Remove(target);
            await _db.SaveChangesAsync(ct);

            var remaining = await _db.UserProfileBlocks
                .Where(b => b.UserID == userId && (b.Category == AvatarCategory || b.Category == LegacyAvatarCategory))
                .OrderByDescending(b => b.UpdatedAt)
                .ToListAsync(ct);

            if (wasDefault && remaining.Count > 0 && remaining.All(a => !a.IsDefault))
            {
                remaining[0].IsDefault = true;
                await _db.SaveChangesAsync(ct);
            }

            var list = remaining
                .OrderByDescending(b => b.IsDefault)
                .ThenByDescending(b => b.UpdatedAt)
                .Select(a => new
                {
                    id = a.Id,
                    url = $"/api/profile-blocks/avatar/{a.Id}?v={a.UpdatedAt.Ticks}",
                    isDefault = a.IsDefault
                }).ToList();

            return Ok(new
            {
                success = true,
                message = "Đã xóa ảnh đại diện.",
                avatarUrl = list.FirstOrDefault(x => x.isDefault)?.url ?? list.FirstOrDefault()?.url,
                avatars = list
            });
        }

        [HttpGet("/api/profile-blocks/avatar/{blockId:int}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetAvatar(int blockId, [FromQuery] string? printToken = null, CancellationToken ct = default)
        {
            var block = await _db.UserProfileBlocks.AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == blockId &&
                                          (b.Category == AvatarCategory || b.Category == LegacyAvatarCategory), ct);
            if (block == null || string.IsNullOrWhiteSpace(block.ContentJson))
                return NotFound();

            // Xác thực quyền truy cập: chủ sở hữu, Admin, Recruiter có đơn ứng tuyển, CV công khai, hoặc token in PDF
            bool authorized = false;
            int currentUserId = GetCurrentUserId();
            if (User?.Identity?.IsAuthenticated == true)
            {
                if (currentUserId == block.UserID || User.IsInRole("Admin"))
                {
                    authorized = true;
                }
                else if (User.IsInRole("Recruiter"))
                {
                    int recruiterCompanyId = int.TryParse(User.FindFirst("CompanyID")?.Value, out int cid) ? cid : 0;
                    if (recruiterCompanyId > 0)
                    {
                        authorized = await _db.Applications
                            .AnyAsync(a => a.Resume.UserID == block.UserID && a.Job.CompanyID == recruiterCompanyId, ct);
                    }
                }
            }

            if (!authorized && !string.IsNullOrWhiteSpace(printToken))
            {
                if (_cache.TryGetValue($"print_render_token:{printToken}", out (int ResumeId, int UserId, int[]? SelectedPages) tokenData) &&
                    tokenData.UserId == block.UserID)
                {
                    authorized = true;
                }
            }

            if (!authorized)
            {
                // Cho phép xem nếu ứng viên đang công khai CV chứa URL ảnh đại diện này
                string marker = $"/api/profile-blocks/avatar/{block.Id}";
                authorized = await _db.Resumes.AsNoTracking()
                    .AnyAsync(r => r.UserID == block.UserID && r.IsPublic &&
                                   ((r.AvatarUrl != null && r.AvatarUrl.Contains(marker)) ||
                                    (r.CanvasDocument != null && r.CanvasDocument.PagesJson.Contains(marker))), ct);
            }

            if (!authorized)
                return Forbid();

            string? fileName = null;
            string mimeType = "image/jpeg";
            try
            {
                var meta = JsonConvert.DeserializeObject<Dictionary<string, string>>(block.ContentJson);
                if (meta != null)
                {
                    meta.TryGetValue("fileName", out fileName);
                    if (meta.TryGetValue("mimeType", out var mt) && !string.IsNullOrWhiteSpace(mt))
                        mimeType = mt;
                }
            }
            catch
            {
                return NotFound();
            }

            string dir = GetAvatarStorageDir();
            if (!FileSecurityHelper.TryResolveSafePath(dir, fileName, out string fullPath) || !System.IO.File.Exists(fullPath))
                return NotFound();

            Response.Headers["Cache-Control"] = "private, max-age=3600";
            return PhysicalFile(fullPath, mimeType);
        }

        // =========================================================================
        // 5. API ĐỒNG BỘ THÔNG TIN CƠ BẢN / MỤC ƯU TIÊN SANG TẤT CẢ CV CỦA USER
        // (Cập nhật đồng thời Resumes VÀ ResumeCanvasDocuments.PagesJson của DoAnCS)
        // =========================================================================
        [HttpPost("/api/profile-blocks/sync-to-resumes")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SyncToAllResumes([FromBody] SyncProfileToResumesRequest? req, CancellationToken ct)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0) return Unauthorized(new { success = false });
            if (req == null || (!req.IncludeBasicProfile && !req.IncludePriorityBlocks && !req.BlockId.HasValue))
                return BadRequest(new { success = false, message = "Thiếu nội dung cần đồng bộ." });

            var resumes = await _db.Resumes
                .Include(r => r.CanvasDocument)
                .Where(r => r.UserID == userId)
                .ToListAsync(ct);

            if (resumes.Count == 0)
                return Ok(new { success = true, updatedCount = 0, totalResumes = 0, message = "Bạn chưa có bản CV nào để cập nhật." });

            string fullname = string.Empty, email = string.Empty, phone = string.Empty;
            string address = string.Empty, github = string.Empty, portfolio = string.Empty, linkedin = string.Empty;
            string? avatarUrl = null;
            if (req.IncludeBasicProfile)
            {
                var user = await _db.Users.AsNoTracking()
                    .Where(u => u.UserID == userId)
                    .Select(u => new { u.FullName, u.Email, u.Phone, u.Address, u.PortfolioLinks })
                    .FirstOrDefaultAsync(ct);
                fullname = (user?.FullName ?? string.Empty).Trim();
                email = (user?.Email ?? string.Empty).Trim();
                phone = NormalizePhone(user?.Phone);

                var links = await ProfileContactLinksHelper.LoadEffectiveLinksAsync(
                    _db, userId, user?.PortfolioLinks, user?.Address, ct);
                github = ProfileContactLinksHelper.FormatDisplayLink(links.Github);
                portfolio = ProfileContactLinksHelper.FormatDisplayLink(links.Portfolio);
                linkedin = ProfileContactLinksHelper.FormatDisplayLink(links.Linkedin);
                address = links.Address;

                var avatarBlock = await _db.UserProfileBlocks.AsNoTracking()
                    .Where(b => b.UserID == userId && (b.Category == AvatarCategory || b.Category == LegacyAvatarCategory))
                    .OrderByDescending(b => b.IsDefault)
                    .ThenByDescending(b => b.UpdatedAt)
                    .Select(b => new { b.Id, b.UpdatedAt })
                    .FirstOrDefaultAsync(ct);
                if (avatarBlock != null)
                    avatarUrl = $"/api/profile-blocks/avatar/{avatarBlock.Id}?v={avatarBlock.UpdatedAt.Ticks}";
            }

            UserProfileBlock? targetBlock = null;
            if (req.BlockId.HasValue && req.BlockId.Value > 0)
            {
                targetBlock = await _db.UserProfileBlocks.AsNoTracking()
                    .FirstOrDefaultAsync(b => b.Id == req.BlockId.Value && b.UserID == userId &&
                                              b.Category != AvatarCategory &&
                                              b.Category != LegacyAvatarCategory &&
                                              b.Category != ContactLinksCategory &&
                                              b.Category != CustomRoleTagsCategory, ct);
                if (targetBlock == null)
                    return NotFound(new { success = false, message = "Không tìm thấy mục cần đồng bộ." });
            }

            var blocksToSync = new List<UserProfileBlock>();
            if (targetBlock != null) blocksToSync.Add(targetBlock);

            if (req.IncludePriorityBlocks)
            {
                var priorities = await _db.UserProfileBlocks.AsNoTracking()
                    .Where(b => b.UserID == userId &&
                                b.Category != AvatarCategory &&
                                b.Category != LegacyAvatarCategory &&
                                b.Category != ContactLinksCategory &&
                                b.Category != CustomRoleTagsCategory &&
                                b.IsDefault)
                    .ToListAsync(ct);
                foreach (var p in priorities)
                {
                    if (blocksToSync.All(x => x.Id != p.Id))
                        blocksToSync.Add(p);
                }
            }

            var secKeyMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["education"] = "education",
                ["experience"] = "experience",
                ["project"] = "projects",
                ["certificate"] = "certificates",
                ["award"] = "awards",
                ["skill"] = "skills",
                ["hobby"] = "hobbies"
            };

            int updatedResumes = 0;
            foreach (var resume in resumes)
            {
                bool changed = false;

                // 1. Cập nhật các cột thông tin cơ bản trên bảng Resumes + object general/sections trong Resumes.JsonContent
                if (req.IncludeBasicProfile)
                {
                    if (!string.IsNullOrEmpty(fullname) && resume.FullName != fullname) { resume.FullName = fullname; changed = true; }
                    if (!string.IsNullOrEmpty(email) && resume.Email != email) { resume.Email = email; changed = true; }
                    if (!string.IsNullOrEmpty(phone) && resume.Phone != phone) { resume.Phone = phone; changed = true; }
                    if (!string.IsNullOrEmpty(address) && resume.Address != address) { resume.Address = address; changed = true; }
                    if (!string.IsNullOrEmpty(avatarUrl) && resume.AvatarUrl != avatarUrl) { resume.AvatarUrl = avatarUrl; changed = true; }
                }

                if (!string.IsNullOrWhiteSpace(resume.JsonContent))
                {
                    try
                    {
                        var root = JObject.Parse(resume.JsonContent);
                        bool jsonChanged = false;

                        if (req.IncludeBasicProfile)
                        {
                            if (root["general"] is not JObject general)
                            {
                                general = new JObject();
                                root["general"] = general;
                            }
                            if (!string.IsNullOrEmpty(fullname) && general["fullName"]?.ToString() != fullname) { general["fullName"] = fullname; jsonChanged = true; }
                            if (!string.IsNullOrEmpty(email) && general["email"]?.ToString() != email) { general["email"] = email; jsonChanged = true; }
                            if (!string.IsNullOrEmpty(phone) && general["phone"]?.ToString() != phone) { general["phone"] = phone; jsonChanged = true; }
                            if (!string.IsNullOrEmpty(address) && general["address"]?.ToString() != address) { general["address"] = address; jsonChanged = true; }
                            if (!string.IsNullOrEmpty(github) && general["github"]?.ToString() != github) { general["github"] = github; jsonChanged = true; }
                            if (!string.IsNullOrEmpty(portfolio) && general["portfolio"]?.ToString() != portfolio) { general["portfolio"] = portfolio; jsonChanged = true; }
                            if (!string.IsNullOrEmpty(linkedin) && general["linkedin"]?.ToString() != linkedin) { general["linkedin"] = linkedin; jsonChanged = true; }
                            if (!string.IsNullOrEmpty(avatarUrl) && general["avatar"]?.ToString() != avatarUrl) { general["avatar"] = avatarUrl; jsonChanged = true; }
                        }

                        if (blocksToSync.Count > 0 && root["sections"] is JArray sectionsArr)
                        {
                            // Gom các mục ưu tiên theo từng nhóm để điền tuần tự vào items[0], items[1], items[2]...
                            var jsonSlotTracker = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                            foreach (var blk in blocksToSync)
                            {
                                if (!blk.IsDefault || !secKeyMap.TryGetValue(blk.Category, out var baseSecKey)) continue;
                                var aliases = string.Equals(blk.Category, "certificate", StringComparison.OrdinalIgnoreCase)
                                    ? new[] { "certifications", "certificates" }
                                    : new[] { baseSecKey };

                                var secObj = sectionsArr.OfType<JObject>().FirstOrDefault(s =>
                                    aliases.Any(a =>
                                        string.Equals(s["id"]?.ToString(), a, StringComparison.OrdinalIgnoreCase) ||
                                        string.Equals(s["type"]?.ToString(), a, StringComparison.OrdinalIgnoreCase)));
                                if (secObj?["items"] is not JArray items) continue;

                                int slotIdx = jsonSlotTracker.TryGetValue(blk.Category, out var curSlot) ? curSlot : 0;

                                // Riêng Kỹ năng: rải nhiều dòng hoặc ghép "• Tiêu đề: nội dung" vào lần lượt items[0], items[1]...
                                if (string.Equals(blk.Category, "skill", StringComparison.OrdinalIgnoreCase))
                                {
                                    var skillLines = BuildSkillBulletLines(blk);
                                    foreach (var sText in skillLines)
                                    {
                                        while (items.Count <= slotIdx) items.Add(new JObject());
                                        if (items[slotIdx] is JObject sit && sit["name"]?.ToString() != sText)
                                        {
                                            sit["name"] = sText;
                                            jsonChanged = true;
                                        }
                                        slotIdx++;
                                    }
                                    jsonSlotTracker[blk.Category] = slotIdx;
                                    continue;
                                }

                                jsonSlotTracker[blk.Category] = slotIdx + 1;
                                while (items.Count <= slotIdx) items.Add(new JObject());
                                if (items[slotIdx] is not JObject it) continue;

                                if (baseSecKey == "education")
                                {
                                    if (!string.IsNullOrEmpty(blk.Title) && it["school"]?.ToString() != blk.Title) { it["school"] = blk.Title; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.Organization) && it["major"]?.ToString() != blk.Organization) { it["major"] = blk.Organization; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.TimeRange) && it["time"]?.ToString() != blk.TimeRange) { it["time"] = blk.TimeRange; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.DescriptionHtml) && it["desc"]?.ToString() != blk.DescriptionHtml) { it["desc"] = blk.DescriptionHtml; jsonChanged = true; }
                                }
                                else if (baseSecKey == "experience")
                                {
                                    if (!string.IsNullOrEmpty(blk.Title) && it["role"]?.ToString() != blk.Title) { it["role"] = blk.Title; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.Organization) && it["company"]?.ToString() != blk.Organization) { it["company"] = blk.Organization; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.TimeRange) && it["time"]?.ToString() != blk.TimeRange) { it["time"] = blk.TimeRange; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.DescriptionHtml) && it["desc"]?.ToString() != blk.DescriptionHtml) { it["desc"] = blk.DescriptionHtml; jsonChanged = true; }
                                }
                                else if (baseSecKey == "projects")
                                {
                                    if (!string.IsNullOrEmpty(blk.Title) && it["name"]?.ToString() != blk.Title) { it["name"] = blk.Title; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.Organization) && it["role"]?.ToString() != blk.Organization) { it["role"] = blk.Organization; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.TimeRange) && it["time"]?.ToString() != blk.TimeRange) { it["time"] = blk.TimeRange; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.DescriptionHtml) && it["desc"]?.ToString() != blk.DescriptionHtml) { it["desc"] = blk.DescriptionHtml; jsonChanged = true; }
                                }
                                else if (baseSecKey == "certificates" || baseSecKey == "awards" || baseSecKey == "hobbies")
                                {
                                    if (!string.IsNullOrEmpty(blk.Title) && it["name"]?.ToString() != blk.Title) { it["name"] = blk.Title; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.TimeRange) && it["time"]?.ToString() != blk.TimeRange) { it["time"] = blk.TimeRange; jsonChanged = true; }
                                    if (!string.IsNullOrEmpty(blk.DescriptionHtml) && it["desc"]?.ToString() != blk.DescriptionHtml) { it["desc"] = blk.DescriptionHtml; jsonChanged = true; }
                                }
                            }
                        }

                        if (jsonChanged)
                        {
                            resume.JsonContent = root.ToString(Formatting.None);
                            changed = true;
                        }
                    }
                    catch
                    {
                        // Bỏ qua nếu JsonContent không hợp lệ
                    }
                }

                // 2. Cập nhật cấu trúc trang A4 trong ResumeCanvasDocuments.PagesJson
                if (resume.CanvasDocument != null && !string.IsNullOrWhiteSpace(resume.CanvasDocument.PagesJson))
                {
                    try
                    {
                        var tokenRoot = JToken.Parse(resume.CanvasDocument.PagesJson);
                        JArray? pages = tokenRoot is JArray arrRoot
                            ? arrRoot
                            : (tokenRoot as JObject)?["pages"] as JArray;

                        if (pages != null)
                        {
                            bool pagesChanged = ApplySyncToCanvasPages(
                                pages,
                                req.IncludeBasicProfile,
                                req.IncludePriorityBlocks,
                                fullname, email, phone, address, github, portfolio, linkedin, avatarUrl,
                                blocksToSync,
                                secKeyMap);

                            if (pagesChanged)
                            {
                                resume.CanvasDocument.PagesJson = tokenRoot.ToString(Formatting.None);
                                resume.CanvasDocument.UpdatedAt = DateTime.UtcNow;
                                changed = true;
                            }
                        }
                    }
                    catch
                    {
                        // Bỏ qua nếu PagesJson lỗi
                    }
                }

                if (changed)
                {
                    resume.Version += 1;
                    resume.UpdatedAt = DateTime.Now;
                    updatedResumes++;
                }
            }

            if (updatedResumes > 0)
                await _db.SaveChangesAsync(ct);

            int? currentResumeVersion = null;
            if (req.CurrentResumeId.HasValue && req.CurrentResumeId.Value > 0)
            {
                currentResumeVersion = resumes
                    .FirstOrDefault(r => r.ResumeID == req.CurrentResumeId.Value)?.Version;
            }

            return Ok(new
            {
                success = true,
                updatedCount = updatedResumes,
                totalResumes = resumes.Count,
                currentResumeVersion,
                message = updatedResumes > 0
                    ? $"Đã đồng bộ sang {updatedResumes}/{resumes.Count} bản CV."
                    : "Tất cả CV đã khớp sẵn hoặc chưa chèn mục này."
            });
        }

        private static bool ApplySyncToCanvasPages(
            JArray pages,
            bool includeBasicProfile,
            bool includePriorityBlocks,
            string fullname,
            string email,
            string phone,
            string address,
            string github,
            string portfolio,
            string linkedin,
            string? avatarUrl,
            List<UserProfileBlock> blocksToSync,
            Dictionary<string, string> secKeyMap)
        {
            bool pagesChanged = false;

            if (includeBasicProfile && pages.Count > 0 && pages[0] is JObject firstPage && firstPage["elements"] is JArray els)
            {
                JObject? nameCandidate = null;
                double maxHeaderSize = 0;
                foreach (var token in els)
                {
                    if (token is not JObject el || el["type"]?.ToString() != "text") continue;
                    string target = (el["binding"]?["target"]?.ToString() ?? "").ToLowerInvariant();
                    string key = (el["fieldKey"]?.ToString() ?? el["role"]?.ToString() ?? "").ToLowerInvariant();
                    if (target == "general.fullname" || key is "fullname" or "full_name" or "name")
                    {
                        nameCandidate = el;
                        break;
                    }
                    double y = el["y"]?.Value<double>() ?? 999;
                    double fs = el["fontSize"]?.Value<double>() ?? el["style"]?["fontSize"]?.Value<double>() ?? 0;
                    if (y < 280 && fs >= 20 && fs > maxHeaderSize)
                    {
                        maxHeaderSize = fs;
                        nameCandidate = el;
                    }
                }

                if (nameCandidate != null && !string.IsNullOrEmpty(fullname) && nameCandidate["text"]?.ToString() != fullname)
                {
                    nameCandidate["text"] = fullname;
                    pagesChanged = true;
                }

                bool avatarFound = false;
                bool githubFound = false;
                JObject? lastContactEl = null;
                foreach (var token in els)
                {
                    if (token is not JObject el) continue;
                    string type = el["type"]?.ToString() ?? "";
                    string target = (el["binding"]?["target"]?.ToString() ?? "").ToLowerInvariant();
                    if (type == "text")
                    {
                        // Bỏ qua phần tử thuộc nội dung mục (Học vấn/Kinh nghiệm/Dự án...) để không nhận nhầm mốc năm "2022 - 2026" thành SĐT
                        if (target.StartsWith("sections.") || el["sourceBlockId"] != null || el["sourceBlockRole"] != null) continue;
                        string key = (el["fieldKey"]?.ToString() ?? el["role"]?.ToString() ?? "").ToLowerInvariant();
                        string rawText = el["text"]?.ToString() ?? "";
                        double y = el["y"]?.Value<double>() ?? 999;
                        bool isYearRange = Regex.IsMatch(rawText, @"\b(19|20)\d{2}\s*[-–—/]\s*((19|20)\d{2}|hiện tại|nay|present)\b", RegexOptions.IgnoreCase);
                        bool isEmail = target == "general.email" || key.Contains("email") || (y < 360 && Regex.IsMatch(rawText, @"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}"));
                        bool isPhone = !isEmail && !isYearRange && (target == "general.phone" || key.Contains("phone") || key.Contains("sdt") || (y < 360 && Regex.IsMatch(rawText.Replace(" ", "").Replace("-", "").Replace(".", ""), @"^\+?\d{9,12}$")));
                        bool isAddress = target == "general.address" || key.Contains("address");
                        bool isGithub = target == "general.github" || key.Contains("github") || (y < 420 && Regex.IsMatch(rawText, @"(github|gitlab)\.com/", RegexOptions.IgnoreCase));
                        bool isLinkedin = target == "general.linkedin" || key.Contains("linkedin") || (y < 420 && rawText.Contains("linkedin.com/", StringComparison.OrdinalIgnoreCase));
                        bool isPortfolio = target == "general.portfolio" || key.Contains("portfolio");

                        if (isEmail || isPhone || isAddress || isGithub || isPortfolio || isLinkedin)
                        {
                            if (lastContactEl == null || y >= (lastContactEl["y"]?.Value<double>() ?? 0))
                                lastContactEl = el;
                        }

                        if (isEmail && !string.IsNullOrEmpty(email) && rawText != email) { el["text"] = email; el.Remove("runs"); pagesChanged = true; }
                        else if (isPhone && !string.IsNullOrEmpty(phone) && rawText != phone) { el["text"] = phone; el.Remove("runs"); pagesChanged = true; }
                        else if (isAddress && !string.IsNullOrEmpty(address) && rawText != address) { el["text"] = address; el.Remove("runs"); pagesChanged = true; }
                        else if (isGithub)
                        {
                            githubFound = true;
                            if (!string.IsNullOrEmpty(github) && rawText != github) { el["text"] = github; el.Remove("runs"); pagesChanged = true; }
                        }
                        else if (isPortfolio)
                        {
                            if (!string.IsNullOrEmpty(portfolio) && rawText != portfolio) { el["text"] = portfolio; el.Remove("runs"); pagesChanged = true; }
                        }
                        else if (isLinkedin)
                        {
                            if (!string.IsNullOrEmpty(linkedin) && rawText != linkedin) { el["text"] = linkedin; el.Remove("runs"); pagesChanged = true; }
                        }
                    }
                    else if (type == "image" && !string.IsNullOrEmpty(avatarUrl))
                    {
                        string id = (el["id"]?.ToString() ?? "").ToLowerInvariant();
                        string grp = (el["groupId"]?.ToString() ?? "").ToLowerInvariant();
                        string role = (el["fieldKey"]?.ToString() ?? el["role"]?.ToString() ?? el["dataKey"]?.ToString() ?? "").ToLowerInvariant();
                        double y = el["y"]?.Value<double>() ?? 999;
                        double w = el["width"]?.Value<double>() ?? 0;
                        double h = el["height"]?.Value<double>() ?? 0;
                        bool isAvatar = id.Contains("avatar") || grp.Contains("avatar") || target.Contains("avatar") ||
                                        role.Contains("avatar") || role.Contains("photo") || role.Contains("portrait") ||
                                        (y < 340 && Math.Abs(w - h) < 60 && w >= 60 && w <= 240);
                        if (isAvatar)
                        {
                            avatarFound = true;
                            if (el["src"]?.ToString() != avatarUrl)
                            {
                                el["src"] = avatarUrl;
                                pagesChanged = true;
                            }
                        }
                    }
                }

                // Thống nhất: chỉ tự chèn mới GitHub (vẫn cập nhật Portfolio/LinkedIn nếu mẫu có sẵn ô); chỉ dịch phần dưới đúng phần thực sự chồng lấn
                if (lastContactEl != null && !githubFound && !string.IsNullOrEmpty(github))
                {
                    var missingLinks = new List<(string Id, string Target, string Text)>
                    {
                        ("el-contact-github", "general.github", github)
                    };

                    double baseX = lastContactEl["x"]?.Value<double>() ?? 50;
                    double baseY = lastContactEl["y"]?.Value<double>() ?? 150;
                    double baseW = Math.Max(120, Math.Min(Math.Max(190, lastContactEl["width"]?.Value<double>() ?? 220), 760 - baseX));
                    double stepY = 22;
                    double newBottom = baseY + stepY * missingLinks.Count + 20;
                    bool isHeaderContact = baseY <= 220;

                    var belowCandidates = new List<JObject>();
                    double minBelowY = double.PositiveInfinity;
                    foreach (var other in els.OfType<JObject>())
                    {
                        if (other["isLocked"]?.Value<bool>() == true) continue;
                        if (other["autoFlow"]?.Value<bool>() == false) continue;
                        double oy = other["y"]?.Value<double>() ?? 0;
                        double ox = other["x"]?.Value<double>() ?? 0;
                        double ow = other["width"]?.Value<double>() ?? 0;
                        double oh = other["height"]?.Value<double>() ?? 0;
                        string idL = (other["id"]?.ToString() ?? "").ToLowerInvariant();
                        bool isFixedDecor = (other["type"]?.ToString() ?? "") == "shape" &&
                            (oh > 400 || (oy + oh) >= 1105 || Regex.IsMatch(idL, "(accent|decor|corner|footer|sidebar|bg)", RegexOptions.IgnoreCase));
                        if (isFixedDecor) continue;
                        bool sameCol = isHeaderContact || (ox < baseX + baseW + 12 && (ox + ow) > baseX - 12);
                        if (sameCol && oy > baseY + 6)
                        {
                            belowCandidates.Add(other);
                            if (oy < minBelowY) minBelowY = oy;
                        }
                    }

                    double neededShift = !double.IsInfinity(minBelowY)
                        ? Math.Max(0, Math.Ceiling(newBottom + 12 - minBelowY))
                        : 0;
                    if (neededShift > 0)
                    {
                        foreach (var other in belowCandidates)
                        {
                            double oy = other["y"]?.Value<double>() ?? 0;
                            double oh = other["height"]?.Value<double>() ?? 0;
                            other["y"] = Math.Min(1118 - Math.Max(12, oh), oy + neededShift);
                        }
                    }

                    for (int idx = 0; idx < missingLinks.Count; idx++)
                    {
                        var item = missingLinks[idx];
                        els.Add(new JObject
                        {
                            ["id"] = item.Id,
                            ["type"] = "text",
                            ["x"] = baseX,
                            ["y"] = baseY + stepY * (idx + 1),
                            ["width"] = baseW,
                            ["height"] = 20,
                            ["zIndex"] = lastContactEl["zIndex"]?.Value<int>() ?? 3,
                            ["rotation"] = 0,
                            ["isLocked"] = false,
                            ["isHidden"] = false,
                            ["opacity"] = 100,
                            ["groupId"] = lastContactEl["groupId"]?.ToString() ?? "grp-contact",
                            ["autoFlow"] = true,
                            ["text"] = item.Text,
                            ["fontFamily"] = lastContactEl["fontFamily"]?.ToString() ?? lastContactEl["style"]?["fontFamily"]?.ToString() ?? "Inter, sans-serif",
                            ["fontSize"] = lastContactEl["fontSize"]?.Value<double>() ?? lastContactEl["style"]?["fontSize"]?.Value<double>() ?? 11,
                            ["fontWeight"] = "normal",
                            ["color"] = lastContactEl["color"]?.ToString() ?? lastContactEl["style"]?["color"]?.ToString() ?? "#334155",
                            ["textAlign"] = lastContactEl["textAlign"]?.ToString() ?? lastContactEl["style"]?["textAlign"]?.ToString() ?? "left",
                            ["binding"] = new JObject { ["target"] = item.Target, ["mode"] = "two-way" }
                        });
                    }
                    pagesChanged = true;
                }

                // Nếu CV chỉ còn khung el-avatar-ring mà thiếu phần tử ảnh el-avatar -> tự chèn lại vào giữa khung
                if (!avatarFound && !string.IsNullOrEmpty(avatarUrl))
                {
                    var ring = els.OfType<JObject>().FirstOrDefault(e =>
                        e["type"]?.ToString() == "shape" &&
                        ((e["id"]?.ToString() ?? "").Contains("avatar", StringComparison.OrdinalIgnoreCase) ||
                         (e["groupId"]?.ToString() ?? "").Contains("avatar", StringComparison.OrdinalIgnoreCase)));
                    if (ring != null)
                    {
                        double pad = 4;
                        double rx = ring["x"]?.Value<double>() ?? 60;
                        double ry = ring["y"]?.Value<double>() ?? 38;
                        double rw = ring["width"]?.Value<double>() ?? 136;
                        double rh = ring["height"]?.Value<double>() ?? 136;
                        double rr = ring["style"]?["borderRadius"]?.Value<double>() ?? ring["borderRadius"]?.Value<double>() ?? (Math.Min(rw, rh) / 2);
                        int rz = ring["zIndex"]?.Value<int>() ?? 2;
                        els.Add(new JObject
                        {
                            ["id"] = "el-avatar",
                            ["type"] = "image",
                            ["x"] = rx + pad,
                            ["y"] = ry + pad,
                            ["width"] = Math.Max(40, rw - pad * 2),
                            ["height"] = Math.Max(40, rh - pad * 2),
                            ["zIndex"] = rz + 2,
                            ["rotation"] = 0,
                            ["isLocked"] = false,
                            ["isHidden"] = false,
                            ["opacity"] = 100,
                            ["groupId"] = ring["groupId"]?.ToString() ?? "grp-avatar",
                            ["autoFlow"] = true,
                            ["src"] = avatarUrl,
                            ["objectFit"] = "cover",
                            ["borderRadius"] = Math.Max(0, rr - pad),
                            ["binding"] = new JObject { ["target"] = "general.avatar", ["mode"] = "two-way" }
                        });
                        pagesChanged = true;
                    }
                }
            }

            // Đồng bộ nội dung khối đã chèn (sourceBlockId) & phân bổ các mục Ưu tiên tuần tự theo slot 0, 1, 2...
            var prioritySlotTracker = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var blk in blocksToSync)
            {
                bool matchedBySlot = false;
                if (includePriorityBlocks && blk.IsDefault && secKeyMap.TryGetValue(blk.Category, out var baseSecKey))
                {
                    // Hỗ trợ alias certifications / certificates cho mục bằng cấp
                    var aliases = string.Equals(blk.Category, "certificate", StringComparison.OrdinalIgnoreCase)
                        ? new[] { "certifications", "certificates" }
                        : new[] { baseSecKey };

                    string activeSecKey = aliases[0];
                    foreach (var alias in aliases)
                    {
                        bool hasAlias = pages.OfType<JObject>()
                            .SelectMany(p => (p["elements"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
                            .Any(el => el["type"]?.ToString() == "text"
                                && (el["binding"]?["target"]?.ToString() ?? "").StartsWith($"sections.{alias}.items.", StringComparison.OrdinalIgnoreCase));
                        if (hasAlias) { activeSecKey = alias; break; }
                    }

                    int slotIdx = prioritySlotTracker.TryGetValue(blk.Category, out var curIdx) ? curIdx : 0;

                    // Xử lý riêng cho Kỹ năng: rải nhiều dòng hoặc ghép "• Tiêu đề: nội dung" vào lần lượt skills.items.{slot}
                    if (string.Equals(blk.Category, "skill", StringComparison.OrdinalIgnoreCase))
                    {
                        var skillTexts = BuildSkillBulletLines(blk);
                        foreach (var sText in skillTexts)
                        {
                            string sPrefix = $"sections.{activeSecKey}.items.{slotIdx}.";
                            slotIdx++;
                            foreach (var pageToken in pages)
                            {
                                if (pageToken is not JObject pObj || pObj["elements"] is not JArray pEls) continue;
                                var sBound = pEls.OfType<JObject>()
                                    .Where(el => el["type"]?.ToString() == "text" && (el["binding"]?["target"]?.ToString() ?? "").StartsWith(sPrefix, StringComparison.OrdinalIgnoreCase))
                                    .ToList();
                                if (sBound.Count == 0) continue;
                                matchedBySlot = true;
                                foreach (var el in sBound)
                                {
                                    if (el["text"]?.ToString() != sText)
                                    {
                                        el["text"] = sText;
                                        el.Remove("runs");
                                        el["sourceBlockId"] = blk.Id;
                                        el["sourceBlockRole"] = "title";
                                        pagesChanged = true;
                                    }
                                }
                            }
                        }
                        prioritySlotTracker[blk.Category] = slotIdx;
                        continue;
                    }

                    prioritySlotTracker[blk.Category] = slotIdx + 1;

                    string prefix = $"sections.{activeSecKey}.items.{slotIdx}.";
                    foreach (var pageToken in pages)
                    {
                        if (pageToken is not JObject pObj || pObj["elements"] is not JArray pEls) continue;
                        var bound = pEls.OfType<JObject>()
                            .Where(el => el["type"]?.ToString() == "text" && (el["binding"]?["target"]?.ToString() ?? "").StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                            .ToList();
                        if (bound.Count == 0) continue;
                        matchedBySlot = true;

                        foreach (var el in bound)
                        {
                            string field = (el["binding"]?["target"]?.ToString() ?? "")[prefix.Length..].ToLowerInvariant();
                            string? nextVal;
                            string roleTag;
                            if (string.Equals(activeSecKey, "projects", StringComparison.OrdinalIgnoreCase))
                            {
                                (nextVal, roleTag) = field switch
                                {
                                    "name" or "title" => (blk.Title, "title"),
                                    "role" or "company" or "org" or "position" => (blk.Organization ?? "", "org"),
                                    "time" or "date" or "year" or "period" => (blk.TimeRange ?? "", "time"),
                                    "desc" or "description" or "details" or "summary" => (blk.DescriptionHtml ?? "", "desc"),
                                    _ => (null, "")
                                };
                            }
                            else
                            {
                                (nextVal, roleTag) = field switch
                                {
                                    "school" or "role" or "name" or "title" => (blk.Title, "title"),
                                    "major" or "company" or "issuer" or "org" or "position" => (blk.Organization ?? "", "org"),
                                    "time" or "date" or "year" or "period" => (blk.TimeRange ?? "", "time"),
                                    "desc" or "description" or "details" or "summary" => (blk.DescriptionHtml ?? "", "desc"),
                                    _ => (null, "")
                                };
                            }
                            if (!string.IsNullOrEmpty(nextVal) && el["text"]?.ToString() != nextVal)
                            {
                                el["text"] = nextVal;
                                el.Remove("runs");
                                el["sourceBlockId"] = blk.Id;
                                el["sourceBlockRole"] = roleTag;
                                pagesChanged = true;
                            }
                        }
                    }
                }

                if (!matchedBySlot)
                {
                    foreach (var pageToken in pages)
                    {
                        if (pageToken is not JObject pObj || pObj["elements"] is not JArray pEls) continue;
                        var matched = pEls.OfType<JObject>()
                            .Where(el => el["type"]?.ToString() == "text" && el["sourceBlockId"]?.Value<int?>() == blk.Id)
                            .ToList();

                        if (matched.Count == 0) continue;

                        var titleEl = matched.FirstOrDefault(el => el["sourceBlockRole"]?.ToString() == "title") ?? matched[0];
                        var timeEl = matched.FirstOrDefault(el => el["sourceBlockRole"]?.ToString() == "time");
                        var orgEl = matched.FirstOrDefault(el => el["sourceBlockRole"]?.ToString() == "org");
                        var descEl = matched.FirstOrDefault(el => el["sourceBlockRole"]?.ToString() == "desc");

                        if (titleEl["text"]?.ToString() != blk.Title) { titleEl["text"] = blk.Title; titleEl.Remove("runs"); pagesChanged = true; }
                        if (timeEl != null && timeEl["text"]?.ToString() != (blk.TimeRange ?? "")) { timeEl["text"] = blk.TimeRange ?? ""; timeEl.Remove("runs"); pagesChanged = true; }
                        if (orgEl != null && orgEl["text"]?.ToString() != (blk.Organization ?? "")) { orgEl["text"] = blk.Organization ?? ""; orgEl.Remove("runs"); pagesChanged = true; }
                        if (descEl != null && descEl["text"]?.ToString() != (blk.DescriptionHtml ?? "")) { descEl["text"] = blk.DescriptionHtml ?? ""; descEl.Remove("runs"); pagesChanged = true; }
                    }
                }
            }

            return pagesChanged;
        }

        // Tách nội dung 1 mục Kỹ năng thành danh sách dòng bullet gọn để rải vào skills.items.{i}
        private static List<string> BuildSkillBulletLines(UserProfileBlock blk)
        {
            var descLines = (blk.DescriptionHtml ?? string.Empty)
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToList();

            var skillTexts = new List<string>();
            if (descLines.Count > 1)
            {
                skillTexts.AddRange(descLines);
            }
            else if (descLines.Count == 1)
            {
                string cleanLine = descLines[0].TrimStart('•', '-', '*', ' ');
                skillTexts.Add(string.IsNullOrWhiteSpace(blk.Title) ? $"• {cleanLine}" : $"• {blk.Title}: {cleanLine}");
            }
            else if (!string.IsNullOrWhiteSpace(blk.Title))
            {
                skillTexts.Add(blk.Title.StartsWith("•") ? blk.Title : $"• {blk.Title}");
            }
            return skillTexts;
        }

        // =========================================================================
        // Helpers
        // =========================================================================
        private static string NormalizePhone(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string p = raw.Trim();
            if (Regex.IsMatch(p, @"^\d{9}$") && !p.StartsWith('0'))
                return "0" + p;
            return p;
        }

        private static string? SanitizePlainMultiline(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            // Lưu văn bản thuần (strip thẻ HTML nguy hiểm) để chèn an toàn vào khung text Canvas
            string noTags = Regex.Replace(raw, @"<[^>]+>", " ");
            string decoded = WebUtility.HtmlDecode(noTags).Replace("\r\n", "\n").Trim();
            return decoded.Length > 4000 ? decoded[..4000] : decoded;
        }

        private static void TryDeleteOldAvatar(string dir, string? contentJson)
        {
            if (string.IsNullOrWhiteSpace(contentJson)) return;
            try
            {
                var meta = JsonConvert.DeserializeObject<Dictionary<string, string>>(contentJson);
                if (meta != null && meta.TryGetValue("fileName", out var oldFile) &&
                    FileSecurityHelper.TryResolveSafePath(dir, oldFile, out string oldFullPath) &&
                    System.IO.File.Exists(oldFullPath))
                {
                    System.IO.File.Delete(oldFullPath);
                }
            }
            catch
            {
                // Bỏ qua nếu không xóa được file cũ
            }
        }
    }
}
