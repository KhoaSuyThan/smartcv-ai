using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Kết quả 4 trường liên kết &amp; liên hệ IT dùng chung giữa Kho cá nhân (Profile Vault),
    /// trang /Account/Profile và dịch vụ chấm điểm Git.
    /// </summary>
    public sealed class ProfileContactLinksData
    {
        public string Github { get; set; } = string.Empty;
        public string Portfolio { get; set; } = string.Empty;
        public string Linkedin { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
    }

    /// <summary>
    /// Helper chuẩn hóa và đồng bộ 2 chiều 4 liên kết IT (GitHub/GitLab, Portfolio, LinkedIn, Địa chỉ)
    /// giữa bảng UserProfileBlocks (Category = 'contact_links') và Users.PortfolioLinks / Users.Address.
    /// </summary>
    public static class ProfileContactLinksHelper
    {
        public const string ContactLinksCategory = "contact_links";
        public const string AvatarCategory = "avatar";
        public const string LegacyAvatarCategory = "profile_avatar";
        public const string SkillCategory = "skill";
        public const string AccountProfileSourceTag = "account_profile";
        public const string SyncedAvatarTitle = "Ảnh đại diện hồ sơ";
        public const string SyncedSkillTitle = "Kỹ năng từ Hồ sơ cá nhân";

        public static string NormalizeOptionalUrl(string? raw, int maxLen = 300)
        {
            string val = (raw ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(val)) return string.Empty;
            if (Regex.IsMatch(val, @"^(javascript|vbscript|data):", RegexOptions.IgnoreCase)) return string.Empty;
            if (!Regex.IsMatch(val, @"^https?://", RegexOptions.IgnoreCase))
                val = "https://" + val.TrimStart('/');
            return val.Length > maxLen ? val[..maxLen] : val;
        }

        public static string FormatDisplayLink(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return string.Empty;
            return Regex.Replace(url.Trim(), @"^https?://(www\.)?", "", RegexOptions.IgnoreCase).TrimEnd('/');
        }

        public static string? TrimMax(string? value, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string trimmed = value.Trim();
            return trimmed.Length > maxLen ? trimmed[..maxLen] : trimmed;
        }

        /// <summary>
        /// Phân tách chuỗi PortfolioLinks (mỗi dòng 1 URL trên /Account/Profile) thành 3 trường GitHub/LinkedIn/Portfolio.
        /// </summary>
        public static ProfileContactLinksData ParseFromUserFields(string? portfolioLinks, string? address)
        {
            var data = new ProfileContactLinksData
            {
                Address = TrimMax(address, 160) ?? string.Empty
            };

            if (!string.IsNullOrWhiteSpace(portfolioLinks))
            {
                var lines = portfolioLinks
                    .Split(new[] { "\r\n", "\n", ";" }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim())
                    .Where(l => !string.IsNullOrEmpty(l));

                foreach (var rawLine in lines)
                {
                    string normalized = NormalizeOptionalUrl(rawLine, 300);
                    if (string.IsNullOrEmpty(normalized)) continue;

                    string lower = normalized.ToLowerInvariant();
                    if (lower.Contains("github.com") || lower.Contains("gitlab.com"))
                    {
                        if (string.IsNullOrEmpty(data.Github)) data.Github = normalized;
                    }
                    else if (lower.Contains("linkedin.com"))
                    {
                        if (string.IsNullOrEmpty(data.Linkedin)) data.Linkedin = normalized;
                    }
                    else
                    {
                        if (string.IsNullOrEmpty(data.Portfolio)) data.Portfolio = normalized;
                    }
                }
            }

            return data;
        }

        public static ProfileContactLinksData ParseFromJson(string? contentJson)
        {
            if (string.IsNullOrWhiteSpace(contentJson))
                return new ProfileContactLinksData();

            try
            {
                var jo = JObject.Parse(contentJson);
                return new ProfileContactLinksData
                {
                    Github = NormalizeOptionalUrl(jo["github"]?.ToString(), 300),
                    Portfolio = NormalizeOptionalUrl(jo["portfolio"]?.ToString(), 300),
                    Linkedin = NormalizeOptionalUrl(jo["linkedin"]?.ToString(), 300),
                    Address = TrimMax(jo["address"]?.ToString(), 160) ?? string.Empty
                };
            }
            catch
            {
                return new ProfileContactLinksData();
            }
        }

        /// <summary>
        /// Gộp 3 liên kết IT vào chuỗi Users.PortfolioLinks, giữ nguyên các URL phụ khác (nếu người dùng từng lưu trên /Account/Profile).
        /// </summary>
        public static string? BuildMergedPortfolioLinks(string? existingPortfolioLinks, ProfileContactLinksData links)
        {
            var others = new List<string>();
            if (!string.IsNullOrWhiteSpace(existingPortfolioLinks))
            {
                var existingLines = existingPortfolioLinks
                    .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim())
                    .Where(l => !string.IsNullOrEmpty(l))
                    .ToList();

                bool skippedFirstPortfolio = false;
                foreach (var line in existingLines)
                {
                    string lower = line.ToLowerInvariant();
                    if (lower.Contains("github.com") || lower.Contains("gitlab.com") || lower.Contains("linkedin.com"))
                        continue;
                    if (!skippedFirstPortfolio)
                    {
                        skippedFirstPortfolio = true;
                        continue;
                    }
                    others.Add(line);
                }
            }

            var merged = new List<string>();
            if (!string.IsNullOrWhiteSpace(links.Linkedin)) merged.Add(links.Linkedin.Trim());
            if (!string.IsNullOrWhiteSpace(links.Github)) merged.Add(links.Github.Trim());
            if (!string.IsNullOrWhiteSpace(links.Portfolio)) merged.Add(links.Portfolio.Trim());
            foreach (var extra in others)
            {
                if (!merged.Contains(extra, StringComparer.OrdinalIgnoreCase))
                    merged.Add(extra);
            }

            return merged.Count > 0 ? string.Join("\n", merged) : null;
        }

        /// <summary>
        /// Nạp 4 liên kết IT ưu tiên từ UserProfileBlocks (contact_links), tự fallback sang Users.PortfolioLinks &amp; Users.Address.
        /// </summary>
        public static async Task<ProfileContactLinksData> LoadEffectiveLinksAsync(
            AppDbContext db,
            int userId,
            string? userPortfolioLinks,
            string? userAddress,
            CancellationToken ct = default)
        {
            var fromUser = ParseFromUserFields(userPortfolioLinks, userAddress);
            string? rawVault = await db.UserProfileBlocks.AsNoTracking()
                .Where(b => b.UserID == userId && b.Category == ContactLinksCategory)
                .OrderByDescending(b => b.UpdatedAt)
                .ThenByDescending(b => b.Id)
                .Select(b => b.ContentJson)
                .FirstOrDefaultAsync(ct);

            if (string.IsNullOrWhiteSpace(rawVault))
                return fromUser;

            var fromVault = ParseFromJson(rawVault);
            return new ProfileContactLinksData
            {
                Github = !string.IsNullOrEmpty(fromVault.Github) ? fromVault.Github : fromUser.Github,
                Portfolio = !string.IsNullOrEmpty(fromVault.Portfolio) ? fromVault.Portfolio : fromUser.Portfolio,
                Linkedin = !string.IsNullOrEmpty(fromVault.Linkedin) ? fromVault.Linkedin : fromUser.Linkedin,
                Address = !string.IsNullOrEmpty(fromVault.Address) ? fromVault.Address : fromUser.Address
            };
        }

        /// <summary>
        /// Đồng bộ từ Kho cá nhân (Canvas Studio) -> UserProfileBlocks ('contact_links') và ngược lại sang bảng Users.
        /// </summary>
        public static async Task<ProfileContactLinksData> SaveAndSyncToUserAsync(
            AppDbContext db,
            int userId,
            ProfileContactLinksData rawInput,
            CancellationToken ct = default)
        {
            var cleaned = new ProfileContactLinksData
            {
                Github = NormalizeOptionalUrl(rawInput.Github, 300),
                Portfolio = NormalizeOptionalUrl(rawInput.Portfolio, 300),
                Linkedin = NormalizeOptionalUrl(rawInput.Linkedin, 300),
                Address = TrimMax(rawInput.Address, 160) ?? string.Empty
            };

            string json = JsonConvert.SerializeObject(new
            {
                github = cleaned.Github,
                portfolio = cleaned.Portfolio,
                linkedin = cleaned.Linkedin,
                address = cleaned.Address
            });

            var existing = await db.UserProfileBlocks
                .Where(b => b.UserID == userId && b.Category == ContactLinksCategory)
                .OrderByDescending(b => b.Id)
                .FirstOrDefaultAsync(ct);

            if (existing != null)
            {
                existing.ContentJson = json;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                db.UserProfileBlocks.Add(new UserProfileBlock
                {
                    UserID = userId,
                    Category = ContactLinksCategory,
                    Title = "Liên kết & Liên hệ IT",
                    ContentJson = json,
                    IsDefault = true,
                    DisplayOrder = 0,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }

            var user = await db.Users.FirstOrDefaultAsync(u => u.UserID == userId, ct);
            if (user != null)
            {
                user.PortfolioLinks = BuildMergedPortfolioLinks(user.PortfolioLinks, cleaned);
                user.Address = string.IsNullOrEmpty(cleaned.Address) ? null : cleaned.Address;
            }

            await db.SaveChangesAsync(ct);
            return cleaned;
        }

        /// <summary>
        /// Tách chuỗi kỹ năng (phẩy, chấm phẩy hoặc xuống dòng) thành danh sách không trùng lặp để lưu vào Kho cá nhân.
        /// </summary>
        public static List<string> ParseSkillsList(string? rawSkills)
        {
            if (string.IsNullOrWhiteSpace(rawSkills))
                return new List<string>();

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            var tokens = rawSkills.Split(new[] { "\r\n", "\n", ",", ";" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var raw in tokens)
            {
                string clean = Regex.Replace(raw.Trim(), @"^[•\-*]\s*", "").Trim();
                if (clean.Length == 0 || clean.Length > 100) continue;
                if (seen.Add(clean))
                    result.Add(clean);
            }
            return result;
        }

        private static bool IsSyncedFromAccountProfile(string? contentJson)
        {
            if (string.IsNullOrWhiteSpace(contentJson)) return false;
            try
            {
                var jo = JObject.Parse(contentJson);
                return string.Equals(jo["source"]?.ToString(), AccountProfileSourceTag, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static void TryDeleteProfileAvatarFile(string profileAvatarsDir, string? contentJson)
        {
            if (string.IsNullOrWhiteSpace(contentJson)) return;
            try
            {
                var jo = JObject.Parse(contentJson);
                string fileName = System.IO.Path.GetFileName(jo["fileName"]?.ToString() ?? string.Empty);
                if (!string.IsNullOrEmpty(fileName) &&
                    FileSecurityHelper.TryResolveSafePath(profileAvatarsDir, fileName, out string fullPath) &&
                    System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                }
            }
            catch
            {
                // Bỏ qua lỗi dọn tệp cũ để không chặn thao tác lưu hồ sơ
            }
        }

        /// <summary>
        /// Đồng bộ ngược ảnh đại diện từ Users.AvatarUrl (thư mục /avt) sang Kho cá nhân (profile-avatars).
        /// Chỉ cập nhật/xóa đúng block ảnh có nguồn account_profile, không đụng ảnh CV user tự tải riêng.
        /// </summary>
        public static async Task<bool> SyncAvatarFromUserProfileAsync(
            AppDbContext db,
            User user,
            string? uploadsRoot,
            CancellationToken ct = default)
        {
            if (user == null || user.UserID <= 0 || string.IsNullOrWhiteSpace(uploadsRoot))
                return false;

            string profileAvatarsDir = System.IO.Path.Combine(uploadsRoot, "profile-avatars");
            System.IO.Directory.CreateDirectory(profileAvatarsDir);

            var avatars = await db.UserProfileBlocks
                .Where(b => b.UserID == user.UserID && (b.Category == AvatarCategory || b.Category == LegacyAvatarCategory))
                .OrderByDescending(b => b.IsDefault)
                .ThenByDescending(b => b.UpdatedAt)
                .ToListAsync(ct);

            var syncedBlock = avatars.FirstOrDefault(b =>
                string.Equals(b.Title, SyncedAvatarTitle, StringComparison.OrdinalIgnoreCase) ||
                IsSyncedFromAccountProfile(b.ContentJson));

            // Nếu người dùng đã xóa ảnh đại diện trên /Account/Profile -> xóa block đồng bộ tương ứng
            if (string.IsNullOrWhiteSpace(user.AvatarUrl))
            {
                if (syncedBlock == null) return false;
                TryDeleteProfileAvatarFile(profileAvatarsDir, syncedBlock.ContentJson);
                db.UserProfileBlocks.Remove(syncedBlock);
                await db.SaveChangesAsync(ct);
                return true;
            }

            // Chỉ copy các tệp cục bộ nằm an toàn trong thư mục uploads/avt
            if (!user.AvatarUrl.StartsWith("/avt/", StringComparison.OrdinalIgnoreCase))
                return false;

            string avtDir = System.IO.Path.Combine(uploadsRoot, "avt");
            string sourceFileName = System.IO.Path.GetFileName(user.AvatarUrl);
            if (!FileSecurityHelper.TryResolveSafePath(avtDir, sourceFileName, out string sourcePath) ||
                !System.IO.File.Exists(sourcePath))
            {
                return false;
            }

            // Nếu đã đồng bộ đúng file nguồn này rồi thì bỏ qua để tránh copy lặp
            if (syncedBlock != null && !string.IsNullOrWhiteSpace(syncedBlock.ContentJson))
            {
                try
                {
                    var prev = JObject.Parse(syncedBlock.ContentJson);
                    if (string.Equals(prev["sourceAvatarFile"]?.ToString(), sourceFileName, StringComparison.OrdinalIgnoreCase))
                        return false;
                }
                catch { }
            }

            // Giữ giới hạn tối đa 3 ảnh trong Kho cá nhân
            if (syncedBlock == null && avatars.Count >= 3)
                return false;

            string ext = System.IO.Path.GetExtension(sourceFileName).ToLowerInvariant();
            string mime = ext switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                ".bmp" => "image/bmp",
                ".avif" => "image/avif",
                _ => "image/jpeg"
            };

            string copiedName = $"avatar_{user.UserID}_profile_{Guid.NewGuid():N}{(string.IsNullOrEmpty(ext) ? ".jpg" : ext)}";
            string destPath = System.IO.Path.Combine(profileAvatarsDir, copiedName);
            System.IO.File.Copy(sourcePath, destPath, overwrite: true);

            string newJson = JsonConvert.SerializeObject(new
            {
                fileName = copiedName,
                mimeType = mime,
                source = AccountProfileSourceTag,
                sourceAvatarFile = sourceFileName
            });

            if (syncedBlock != null)
            {
                TryDeleteProfileAvatarFile(profileAvatarsDir, syncedBlock.ContentJson);
                syncedBlock.Title = SyncedAvatarTitle;
                syncedBlock.ContentJson = newJson;
                syncedBlock.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                bool makeDefault = avatars.All(a => !a.IsDefault);
                db.UserProfileBlocks.Add(new UserProfileBlock
                {
                    UserID = user.UserID,
                    Category = AvatarCategory,
                    Title = SyncedAvatarTitle,
                    ContentJson = newJson,
                    IsDefault = makeDefault,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }

            await db.SaveChangesAsync(ct);
            return true;
        }

        /// <summary>
        /// Đồng bộ kỹ năng từ Users.Skills sang UserProfileBlocks (Category = 'skill').
        /// Không đụng vào các khối kỹ năng người dùng tự tạo riêng cho từng CV.
        /// </summary>
        public static async Task<bool> SyncSkillsFromUserProfileAsync(
            AppDbContext db,
            User user,
            CancellationToken ct = default)
        {
            if (user == null || user.UserID <= 0) return false;

            var skills = ParseSkillsList(user.Skills);
            var existingSkills = await db.UserProfileBlocks
                .Where(b => b.UserID == user.UserID && b.Category == SkillCategory)
                .OrderByDescending(b => b.Id)
                .ToListAsync(ct);

            var syncedBlock = existingSkills.FirstOrDefault(b =>
                IsSyncedFromAccountProfile(b.ContentJson) ||
                string.Equals(b.Title, SyncedSkillTitle, StringComparison.OrdinalIgnoreCase));

            if (skills.Count == 0)
            {
                if (syncedBlock == null) return false;
                db.UserProfileBlocks.Remove(syncedBlock);
                await db.SaveChangesAsync(ct);
                return true;
            }

            string descLines = string.Join("\n", skills.Select(s => "• " + s));
            string metaJson = JsonConvert.SerializeObject(new { source = AccountProfileSourceTag });

            if (syncedBlock != null)
            {
                if (string.Equals(syncedBlock.DescriptionHtml, descLines, StringComparison.Ordinal))
                    return false;
                syncedBlock.Title = SyncedSkillTitle;
                syncedBlock.DescriptionHtml = descLines;
                syncedBlock.ContentJson = metaJson;
                syncedBlock.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                bool makeDefault = existingSkills.All(b => !b.IsDefault);
                db.UserProfileBlocks.Add(new UserProfileBlock
                {
                    UserID = user.UserID,
                    Category = SkillCategory,
                    Title = SyncedSkillTitle,
                    DescriptionHtml = descLines,
                    ContentJson = metaJson,
                    IsDefault = makeDefault,
                    DisplayOrder = 0,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }

            await db.SaveChangesAsync(ct);
            return true;
        }

        /// <summary>
        /// Đồng bộ ngược từ trang /Account/Profile -> bảng UserProfileBlocks
        /// (4 liên kết IT + Địa chỉ, Kỹ năng và Ảnh đại diện nếu truyền uploadsRoot).
        /// </summary>
        public static async Task SyncFromUserProfileToVaultAsync(
            AppDbContext db,
            User user,
            CancellationToken ct = default,
            string? uploadsRoot = null)
        {
            if (user == null || user.UserID <= 0) return;

            var parsed = ParseFromUserFields(user.PortfolioLinks, user.Address);
            string json = JsonConvert.SerializeObject(new
            {
                github = parsed.Github,
                portfolio = parsed.Portfolio,
                linkedin = parsed.Linkedin,
                address = parsed.Address
            });

            var existing = await db.UserProfileBlocks
                .Where(b => b.UserID == user.UserID && b.Category == ContactLinksCategory)
                .OrderByDescending(b => b.Id)
                .FirstOrDefaultAsync(ct);

            if (existing != null)
            {
                existing.ContentJson = json;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                db.UserProfileBlocks.Add(new UserProfileBlock
                {
                    UserID = user.UserID,
                    Category = ContactLinksCategory,
                    Title = "Liên kết & Liên hệ IT",
                    ContentJson = json,
                    IsDefault = true,
                    DisplayOrder = 0,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }

            await db.SaveChangesAsync(ct);

            // Đồng bộ tiếp Kỹ năng & Ảnh đại diện từ Hồ sơ người dùng sang Kho cá nhân
            await SyncSkillsFromUserProfileAsync(db, user, ct);
            if (!string.IsNullOrWhiteSpace(uploadsRoot))
            {
                await SyncAvatarFromUserProfileAsync(db, user, uploadsRoot, ct);
            }
        }

        /// <summary>
        /// Lấy nhanh link GitHub/GitLab lưu trong Kho cá nhân phục vụ fallback chấm điểm Git.
        /// </summary>
        public static async Task<string> GetSavedGithubLinkFromVaultAsync(
            AppDbContext db,
            int userId,
            CancellationToken ct = default)
        {
            if (userId <= 0) return string.Empty;
            try
            {
                string? raw = await db.UserProfileBlocks.AsNoTracking()
                    .Where(b => b.UserID == userId && b.Category == ContactLinksCategory)
                    .OrderByDescending(b => b.UpdatedAt)
                    .ThenByDescending(b => b.Id)
                    .Select(b => b.ContentJson)
                    .FirstOrDefaultAsync(ct);

                if (!string.IsNullOrWhiteSpace(raw))
                {
                    var links = ParseFromJson(raw);
                    return links.Github;
                }
            }
            catch
            {
                // Bỏ qua nếu bảng chưa được khởi tạo trên môi trường cũ
            }
            return string.Empty;
        }
    }
}
