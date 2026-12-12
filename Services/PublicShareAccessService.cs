using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace DoAnCS.Services
{
    public sealed class PublicShareAccessDecision
    {
        public bool Allowed { get; init; }
        public bool RequiresPasscode { get; init; }
        public bool IsOwnerOrAdmin { get; init; }
        public bool DeniedNotFound { get; init; }
    }

    public sealed class PasscodeVerificationResult
    {
        public bool Success { get; init; }
        public bool IsRateLimited { get; init; }
        public string? ErrorMessage { get; init; }
    }

    public interface IPublicShareAccessService
    {
        string NormalizeSlug(string? input);
        (bool IsValid, string NormalizedSlug, string? ErrorMessage) ValidateCustomSlug(string? rawSlug);
        Task<string> GenerateUniqueSlugAsync(string? baseName, int? excludeResumeId = null);
        (bool IsValid, string? ErrorMessage) ValidatePasscodeFormat(string? passcode);
        string HashPasscode(string passcode);
        bool VerifyPasscodeHash(string passcode, string hash);
        Task<PublicShareAccessDecision> EvaluateAccessAsync(HttpContext httpContext, Resume? resume, bool allowAppliedRecruiter = false);
        bool HasValidPasscodeGrant(HttpContext httpContext, Resume resume);
        void IssuePasscodeGrantCookie(HttpContext httpContext, Resume resume);
        PasscodeVerificationResult VerifyPasscodeWithRateLimit(HttpContext httpContext, Resume resume, string? passcode);
        string GetRobotsDirective(Resume? resume, bool isGateOrError = false);
        void ApplyRobotsAndCacheHeaders(HttpContext httpContext, string robotsDirective, bool noStore = false);
    }

    /// <summary>
    /// Dịch vụ tập trung kiểm soát bảo mật chia sẻ Portfolio/CV công khai:
    /// - Chuẩn hóa & chống dò quét Slug (cấm slug toàn số và từ khóa hệ thống)
    /// - Passcode Hash (BCrypt) + Chống brute-force (MemoryCache) + Signed HttpOnly Cookie (IDataProtector)
    /// - Đánh giá phân quyền thực sự (Authorization), tách biệt rõ với thiết lập robots/noindex.
    /// </summary>
    public sealed class PublicShareAccessService : IPublicShareAccessService
    {
        private const string ProtectorPurpose = "SmartCV.PublicShare.PasscodeGrant.v1";
        private const string CookiePrefix = "SmartCV_ShareGrant_";
        private const int MaxFailedAttempts = 5;
        private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);
        private static readonly TimeSpan GrantLifetime = TimeSpan.FromHours(2);

        private static readonly HashSet<string> ReservedSlugs = new(StringComparer.OrdinalIgnoreCase)
        {
            "admin", "account", "api", "auth", "cv", "home", "interview", "jobs",
            "login", "logout", "portfolio", "preview", "profile", "register", "resume",
            "resumes", "robots", "settings", "share", "sitemap", "support", "talent",
            "uploads", "p", "assets", "css", "js", "lib", "avt", "data", "images"
        };

        private readonly AppDbContext _context;
        private readonly IDataProtector _protector;
        private readonly IMemoryCache _cache;

        public PublicShareAccessService(
            AppDbContext context,
            IDataProtectionProvider dataProtectionProvider,
            IMemoryCache cache)
        {
            _context = context;
            _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
            _cache = cache;
        }

        public string NormalizeSlug(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;

            // Chuẩn hóa chữ đ/Đ tiếng Việt trước khi tách dấu
            string pre = input.Trim()
                .Replace('đ', 'd')
                .Replace('Đ', 'D')
                .ToLowerInvariant()
                .Normalize(NormalizationForm.FormD);

            var sb = new StringBuilder(pre.Length);
            foreach (char c in pre)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }

            string ascii = sb.ToString().Normalize(NormalizationForm.FormC);
            ascii = Regex.Replace(ascii, @"[^a-z0-9\s-]", "");
            ascii = Regex.Replace(ascii, @"[\s-]+", "-").Trim('-');
            return ascii;
        }

        public (bool IsValid, string NormalizedSlug, string? ErrorMessage) ValidateCustomSlug(string? rawSlug)
        {
            string normalized = NormalizeSlug(rawSlug);

            if (string.IsNullOrEmpty(normalized) || normalized.Length < 4 || normalized.Length > 60)
            {
                return (false, normalized, "Slug phải có từ 4 đến 60 ký tự (chỉ gồm chữ thường không dấu, số và dấu gạch ngang).");
            }

            if (Regex.IsMatch(normalized, @"^\d+$"))
            {
                return (false, normalized, "Slug không được chỉ gồm chữ số để tránh trùng lặp với ID hệ thống.");
            }

            if (ReservedSlugs.Contains(normalized))
            {
                return (false, normalized, "Slug này trùng với từ khóa hệ thống, vui lòng chọn tên khác.");
            }

            return (true, normalized, null);
        }

        public async Task<string> GenerateUniqueSlugAsync(string? baseName, int? excludeResumeId = null)
        {
            string prefix = NormalizeSlug(baseName);
            if (string.IsNullOrEmpty(prefix) || Regex.IsMatch(prefix, @"^\d+$"))
            {
                prefix = "ho-so";
            }
            if (prefix.Length > 36)
            {
                prefix = prefix.Substring(0, 36).TrimEnd('-');
            }
            if (string.IsNullOrEmpty(prefix))
            {
                prefix = "ho-so";
            }

            for (int attempt = 0; attempt < 8; attempt++)
            {
                string randomHex = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
                string candidate = $"{prefix}-{randomHex}";
                bool exists = await _context.Resumes.AnyAsync(r =>
                    r.Slug == candidate && (!excludeResumeId.HasValue || r.ResumeID != excludeResumeId.Value));
                if (!exists)
                {
                    return candidate;
                }
            }

            return $"ho-so-{Guid.NewGuid():N}"[..20];
        }

        public (bool IsValid, string? ErrorMessage) ValidatePasscodeFormat(string? passcode)
        {
            if (string.IsNullOrEmpty(passcode))
            {
                return (false, "Vui lòng nhập mật khẩu chia sẻ.");
            }

            if (passcode != passcode.Trim())
            {
                return (false, "Mật khẩu chia sẻ không được chứa khoảng trắng ở đầu hoặc cuối.");
            }

            if (passcode.Length < 4 || passcode.Length > 32)
            {
                return (false, "Mật khẩu chia sẻ phải có độ dài từ 4 đến 32 ký tự.");
            }

            return (true, null);
        }

        public string HashPasscode(string passcode)
        {
            return BCrypt.Net.BCrypt.HashPassword(passcode, workFactor: 10);
        }

        public bool VerifyPasscodeHash(string passcode, string hash)
        {
            if (string.IsNullOrEmpty(passcode) || string.IsNullOrEmpty(hash)) return false;
            try
            {
                return BCrypt.Net.BCrypt.Verify(passcode, hash);
            }
            catch
            {
                return false;
            }
        }

        public async Task<PublicShareAccessDecision> EvaluateAccessAsync(
            HttpContext httpContext,
            Resume? resume,
            bool allowAppliedRecruiter = false)
        {
            if (resume == null)
            {
                return new PublicShareAccessDecision { DeniedNotFound = true };
            }

            int currentUserId = GetCurrentUserId(httpContext.User);
            bool isOwner = currentUserId > 0 && resume.UserID == currentUserId;
            bool isAdmin = httpContext.User.IsInRole("Admin");

            if (isOwner || isAdmin)
            {
                return new PublicShareAccessDecision
                {
                    Allowed = true,
                    IsOwnerOrAdmin = true
                };
            }

            if (allowAppliedRecruiter && httpContext.User.IsInRole("Recruiter"))
            {
                var companyIdClaim = httpContext.User.FindFirst("CompanyID")?.Value;
                if (int.TryParse(companyIdClaim, out int companyId) && companyId > 0)
                {
                    bool hasApplied = await _context.Applications
                        .AnyAsync(a => a.ResumeID == resume.ResumeID && a.Job != null && a.Job.CompanyID == companyId);
                    if (hasApplied)
                    {
                        return new PublicShareAccessDecision { Allowed = true };
                    }
                }
            }

            // Nếu CV chưa công khai hoặc chưa có slug chia sẻ -> trả 404 đồng nhất (không rò rỉ thông tin)
            if (!resume.IsPublic || string.IsNullOrWhiteSpace(resume.Slug))
            {
                return new PublicShareAccessDecision { DeniedNotFound = true };
            }

            // Nếu có đặt passcode -> kiểm tra signed cookie hợp lệ khớp với ShareTokenVersion
            if (!string.IsNullOrWhiteSpace(resume.SharePasscodeHash))
            {
                if (HasValidPasscodeGrant(httpContext, resume))
                {
                    return new PublicShareAccessDecision { Allowed = true };
                }

                return new PublicShareAccessDecision { RequiresPasscode = true };
            }

            return new PublicShareAccessDecision { Allowed = true };
        }

        public bool HasValidPasscodeGrant(HttpContext httpContext, Resume resume)
        {
            if (resume == null || string.IsNullOrWhiteSpace(resume.SharePasscodeHash)) return true;

            string cookieName = GetGrantCookieName(resume.ResumeID);
            if (!httpContext.Request.Cookies.TryGetValue(cookieName, out string? token) || string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            try
            {
                string json = _protector.Unprotect(token);
                var payload = JsonSerializer.Deserialize<PasscodeGrantPayload>(json);
                if (payload == null) return false;

                long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                return payload.r == resume.ResumeID
                    && payload.v == resume.ShareTokenVersion
                    && payload.exp > nowUnix;
            }
            catch
            {
                return false;
            }
        }

        public void IssuePasscodeGrantCookie(HttpContext httpContext, Resume resume)
        {
            var payload = new PasscodeGrantPayload
            {
                r = resume.ResumeID,
                v = resume.ShareTokenVersion,
                exp = DateTimeOffset.UtcNow.Add(GrantLifetime).ToUnixTimeSeconds()
            };

            string protectedToken = _protector.Protect(JsonSerializer.Serialize(payload));
            string cookieName = GetGrantCookieName(resume.ResumeID);

            httpContext.Response.Cookies.Append(cookieName, protectedToken, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                Secure = httpContext.Request.IsHttps,
                Path = "/",
                MaxAge = GrantLifetime
            });
        }

        public PasscodeVerificationResult VerifyPasscodeWithRateLimit(HttpContext httpContext, Resume resume, string? passcode)
        {
            string clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            string cacheKey = $"share_passcode_fail_{resume.ResumeID}_{clientIp}";

            if (_cache.TryGetValue(cacheKey, out PasscodeFailEntry? failEntry) && failEntry != null)
            {
                if (failEntry.Count >= MaxFailedAttempts && failEntry.BlockedUntilUtc > DateTime.UtcNow)
                {
                    int minutesLeft = Math.Max(1, (int)Math.Ceiling((failEntry.BlockedUntilUtc - DateTime.UtcNow).TotalMinutes));
                    return new PasscodeVerificationResult
                    {
                        Success = false,
                        IsRateLimited = true,
                        ErrorMessage = $"Bạn đã nhập sai mật khẩu quá {MaxFailedAttempts} lần. Vui lòng thử lại sau khoảng {minutesLeft} phút."
                    };
                }
            }

            if (!string.IsNullOrEmpty(passcode) &&
                !string.IsNullOrEmpty(resume.SharePasscodeHash) &&
                VerifyPasscodeHash(passcode, resume.SharePasscodeHash))
            {
                _cache.Remove(cacheKey);
                return new PasscodeVerificationResult { Success = true };
            }

            int nextCount = (failEntry?.Count ?? 0) + 1;
            var updatedEntry = new PasscodeFailEntry
            {
                Count = nextCount,
                BlockedUntilUtc = nextCount >= MaxFailedAttempts ? DateTime.UtcNow.Add(LockoutWindow) : DateTime.MinValue
            };
            _cache.Set(cacheKey, updatedEntry, LockoutWindow);

            int remaining = Math.Max(0, MaxFailedAttempts - nextCount);
            string errMsg = remaining > 0
                ? $"Mật khẩu chia sẻ không đúng. Bạn còn {remaining} lần thử trước khi tạm khóa."
                : "Bạn đã nhập sai quá số lần quy định. Vui lòng thử lại sau 15 phút.";

            return new PasscodeVerificationResult
            {
                Success = false,
                IsRateLimited = remaining == 0,
                ErrorMessage = errMsg
            };
        }

        public string GetRobotsDirective(Resume? resume, bool isGateOrError = false)
        {
            if (isGateOrError || resume == null)
            {
                return "noindex, nofollow, noarchive";
            }

            if (resume.IsPublic &&
                !string.IsNullOrWhiteSpace(resume.Slug) &&
                resume.AllowSearchIndexing &&
                string.IsNullOrWhiteSpace(resume.SharePasscodeHash))
            {
                return "index, follow";
            }

            return "noindex, nofollow, noarchive";
        }

        public void ApplyRobotsAndCacheHeaders(HttpContext httpContext, string robotsDirective, bool noStore = false)
        {
            httpContext.Response.Headers["X-Robots-Tag"] = robotsDirective;
            if (noStore)
            {
                httpContext.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
                httpContext.Response.Headers["Pragma"] = "no-cache";
            }
        }

        private static string GetGrantCookieName(int resumeId) => $"{CookiePrefix}{resumeId}";

        private static int GetCurrentUserId(ClaimsPrincipal user)
        {
            var claim = user.FindFirst("UserID")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out int uid) ? uid : 0;
        }

        private sealed class PasscodeGrantPayload
        {
            public int r { get; set; }
            public int v { get; set; }
            public long exp { get; set; }
        }

        private sealed class PasscodeFailEntry
        {
            public int Count { get; set; }
            public DateTime BlockedUntilUtc { get; set; }
        }
    }
}
