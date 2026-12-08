using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    public interface ICvViewAnalyticsService
    {
        Task<CvViewRecordOutcome> RecordViewAsync(HttpContext httpContext, Resume? resume, string sourceChannel, CancellationToken ct = default);
        Task<CvAnalyticsSummaryResponse> GetOwnerAnalyticsAsync(int ownerUserId, int? resumeId, int rangeDays, CancellationToken ct = default);
        Task<(bool Success, string Message, bool AllowViewAnalytics, bool AllowRegionAggregation)> UpdatePrivacyPreferencesAsync(
            int ownerUserId, int resumeId, bool allowViewAnalytics, bool allowRegionAggregation, CancellationToken ct = default);
        Task<(bool Success, string Message)> ClearResumeAnalyticsAsync(int ownerUserId, int resumeId, CancellationToken ct = default);
        Task<(int DeletedDedupKeys, int DeletedDailyStats)> CleanupExpiredDataAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// Dịch vụ Analytics lượt xem CV chuẩn Privacy-by-Design:
    /// - Phân biệt Total View (sau lọc bot/owner &amp; burst 30s) và Unique View (1 khách/CV/ngày UTC qua HMAC + Daily Rotating Salt).
    /// - Không lưu IP thô, không GPS, không cookie theo dõi xuyên ngày.
    /// - Tôn trọng tín hiệu DNT / Sec-GPC và Consent cookie (scv_privacy_consent).
    /// - Vùng địa lý tổng hợp TẮT mặc định, chỉ ghi khi Opt-in 2 chiều + ngưỡng k-anonymity (&gt;= 3).
    /// </summary>
    public sealed class CvViewAnalyticsService : ICvViewAnalyticsService
    {
        public const string ChannelPortfolio = "portfolio";
        public const string ChannelPublicCv = "public_cv";
        public const string ChannelTalentPool = "talent_pool";

        public const string ConsentCookieName = "scv_privacy_consent";
        public const string ConsentEssential = "essential";
        public const string ConsentAnalyticsRegion = "analytics_region";
        public const string ConsentOptOut = "opt_out";

        public const int BurstDebounceSeconds = 30;
        public const int DefaultDailyRetentionDays = 90;
        public const int DefaultDedupRetentionHours = 48;
        public const int DefaultKAnonymityMinViews = 3;

        private static readonly Regex BotUaRegex = new(
            @"(bot\b|crawler|spider|slurp|bingpreview|facebookexternalhit|facebot|twitterbot|linkedinbot|whatsapp|telegrambot|zalo|discordbot|slackbot|applebot|googlebot|yandex|baiduspider|duckduckbot|semrush|ahrefs|mj12bot|dotbot|uptimerobot|pingdom|statuscake|lighthouse|pagespeed|gtmetrix|curl/|wget/|python-requests|python-urllib|httpx|aiohttp|axios/|postman|insomnia|okhttp|go-http-client|java/|apache-httpclient|headlesschrome|phantomjs|playwright|puppeteer|selenium|webdriver)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly HashSet<string> ApacCountries = new(StringComparer.OrdinalIgnoreCase)
        {
            "SG", "JP", "KR", "TH", "MY", "ID", "PH", "TW", "HK", "AU", "NZ", "IN", "CN", "LA", "KH", "MM", "BN"
        };

        private static readonly HashSet<string> EuCountries = new(StringComparer.OrdinalIgnoreCase)
        {
            "GB", "UK", "DE", "FR", "NL", "IT", "ES", "SE", "NO", "DK", "FI", "PL", "CH", "BE", "AT", "IE", "PT", "CZ", "RO", "HU"
        };

        private static readonly HashSet<string> NaCountries = new(StringComparer.OrdinalIgnoreCase)
        {
            "US", "CA", "MX"
        };

        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private readonly IConfiguration _config;
        private readonly ILogger<CvViewAnalyticsService>? _logger;

        public CvViewAnalyticsService(
            AppDbContext context,
            IMemoryCache cache,
            IConfiguration config,
            ILogger<CvViewAnalyticsService>? logger = null)
        {
            _context = context;
            _cache = cache;
            _config = config;
            _logger = logger;
        }

        // ================= STATIC PRIVACY & DETECTION HELPERS =================

        public static bool IsBotOrAutomatedRequest(string? userAgent, string? httpMethod, IHeaderDictionary? headers)
        {
            if (!string.Equals(httpMethod, HttpMethods.Get, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (headers != null)
            {
                string purpose = (headers["Purpose"].ToString() + " " +
                                  headers["Sec-Purpose"].ToString() + " " +
                                  headers["X-Purpose"].ToString() + " " +
                                  headers["X-Moz"].ToString()).ToLowerInvariant();
                if (purpose.Contains("prefetch") || purpose.Contains("prerender") || purpose.Contains("preview"))
                {
                    return true;
                }
            }

            if (string.IsNullOrWhiteSpace(userAgent) || userAgent.Trim().Length < 8)
            {
                return true;
            }

            return BotUaRegex.IsMatch(userAgent);
        }

        public static string GetConsentLevel(HttpContext? httpContext)
        {
            if (httpContext == null) return "unset";
            if (httpContext.Request.Cookies.TryGetValue(ConsentCookieName, out var raw) && !string.IsNullOrWhiteSpace(raw))
            {
                string val = raw.Trim().ToLowerInvariant();
                if (val == ConsentOptOut || val == ConsentAnalyticsRegion || val == ConsentEssential)
                {
                    return val;
                }
            }
            return "unset";
        }

        public static bool HasOptOutSignal(HttpContext? httpContext)
        {
            if (httpContext == null) return false;
            var headers = httpContext.Request.Headers;
            if (string.Equals(headers["DNT"].ToString().Trim(), "1", StringComparison.Ordinal))
            {
                return true;
            }
            if (string.Equals(headers["Sec-GPC"].ToString().Trim(), "1", StringComparison.Ordinal))
            {
                return true;
            }
            return string.Equals(GetConsentLevel(httpContext), ConsentOptOut, StringComparison.Ordinal);
        }

        public static string TruncateIpPrefix(IPAddress? ip)
        {
            if (ip == null) return "unknown";
            if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();

            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                var bytes = ip.GetAddressBytes();
                return $"{bytes[0]}.{bytes[1]}.{bytes[2]}.0/24";
            }

            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                var bytes = ip.GetAddressBytes();
                return $"{bytes[0]:x2}{bytes[1]:x2}:{bytes[2]:x2}{bytes[3]:x2}:{bytes[4]:x2}{bytes[5]:x2}::/48";
            }

            return "unknown";
        }

        public static string NormalizeBrowserFamily(string? userAgent)
        {
            if (string.IsNullOrWhiteSpace(userAgent)) return "other";
            string ua = userAgent.ToLowerInvariant();
            if (ua.Contains("edg/") || ua.Contains("edge/")) return "edge";
            if (ua.Contains("opr/") || ua.Contains("opera")) return "opera";
            if (ua.Contains("firefox/")) return "firefox";
            if (ua.Contains("chrome/") || ua.Contains("crios/")) return "chrome";
            if (ua.Contains("safari/") && !ua.Contains("chrome")) return "safari";
            return "other";
        }

        public static string ClassifyReferrerGroup(string? refererHeader, string? currentHost)
        {
            if (string.IsNullOrWhiteSpace(refererHeader)) return "direct";
            if (!Uri.TryCreate(refererHeader.Trim(), UriKind.Absolute, out var uri)) return "direct";

            string refHost = uri.Host.ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(currentHost))
            {
                string cleanCurrent = currentHost.Split(':')[0].ToLowerInvariant();
                if (string.Equals(refHost, cleanCurrent, StringComparison.OrdinalIgnoreCase))
                {
                    return "internal";
                }
            }

            if (refHost.Contains("google.") || refHost.Contains("bing.com") || refHost.Contains("duckduckgo.com") ||
                refHost.Contains("yahoo.") || refHost.Contains("coccoc.com"))
            {
                return "search";
            }

            if (refHost.Contains("linkedin.") || refHost.Contains("facebook.") || refHost.Contains("fb.com") ||
                refHost.Contains("zalo.") || refHost.Contains("t.me") || refHost.Contains("twitter.") ||
                refHost.Contains("x.com") || refHost.Contains("threads.net") || refHost.Contains("github.com"))
            {
                return "social";
            }

            return "other";
        }

        public static string ResolveAggregatedRegion(HttpContext? httpContext, bool ownerAllowsRegion, bool trustProxyHeaders)
        {
            if (httpContext == null || !ownerAllowsRegion) return "disabled";
            if (HasOptOutSignal(httpContext)) return "disabled";
            if (!string.Equals(GetConsentLevel(httpContext), ConsentAnalyticsRegion, StringComparison.Ordinal))
            {
                return "disabled";
            }

            bool isLoopback = httpContext.Connection.RemoteIpAddress != null && IPAddress.IsLoopback(httpContext.Connection.RemoteIpAddress);
            if (!trustProxyHeaders && !isLoopback)
            {
                return "UNKNOWN";
            }

            var headers = httpContext.Request.Headers;
            string? rawCountry = FirstNonEmpty(
                headers["CF-IPCountry"].ToString(),
                headers["CloudFront-Viewer-Country"].ToString(),
                headers["X-Vercel-IP-Country"].ToString(),
                headers["X-Country-Code"].ToString());

            return MapCountryCodeToRegionBucket(rawCountry);
        }

        public static string MapCountryCodeToRegionBucket(string? countryCode)
        {
            if (string.IsNullOrWhiteSpace(countryCode)) return "UNKNOWN";
            string code = countryCode.Trim().ToUpperInvariant();
            if (code.Length != 2 || code == "XX" || code == "T1") return "UNKNOWN";
            if (code == "VN") return "VN";
            if (ApacCountries.Contains(code)) return "APAC";
            if (EuCountries.Contains(code)) return "EU";
            if (NaCountries.Contains(code)) return "NA";
            return Regex.IsMatch(code, @"^[A-Z]{2}$") ? "OTHER" : "UNKNOWN";
        }

        public static List<CvAnalyticsBreakdownItemDto> ApplyKAnonymityToRegions(
            IEnumerable<(string Bucket, int TotalViews, int UniqueViews)> rawRows,
            int minThreshold = DefaultKAnonymityMinViews)
        {
            var validRows = rawRows
                .Where(r => !string.IsNullOrWhiteSpace(r.Bucket) && !string.Equals(r.Bucket, "disabled", StringComparison.OrdinalIgnoreCase) && r.TotalViews > 0)
                .GroupBy(r => r.Bucket.ToUpperInvariant())
                .Select(g => (Bucket: g.Key, TotalViews: g.Sum(x => x.TotalViews), UniqueViews: g.Sum(x => x.UniqueViews)))
                .ToList();

            int grandTotal = validRows.Sum(r => r.TotalViews);
            if (grandTotal == 0) return new List<CvAnalyticsBreakdownItemDto>();

            var result = new List<CvAnalyticsBreakdownItemDto>();
            int suppressedTotal = 0;
            int suppressedUnique = 0;

            foreach (var row in validRows.OrderByDescending(r => r.TotalViews))
            {
                if (row.TotalViews < minThreshold)
                {
                    suppressedTotal += row.TotalViews;
                    suppressedUnique += row.UniqueViews;
                }
                else
                {
                    result.Add(new CvAnalyticsBreakdownItemDto
                    {
                        Key = row.Bucket,
                        Label = GetRegionLabel(row.Bucket),
                        TotalViews = row.TotalViews,
                        UniqueViews = row.UniqueViews,
                        Percent = Math.Round((double)row.TotalViews * 100 / grandTotal, 1)
                    });
                }
            }

            if (suppressedTotal > 0)
            {
                result.Add(new CvAnalyticsBreakdownItemDto
                {
                    Key = "SUPPRESSED",
                    Label = $"Vùng khác (< {minThreshold} lượt xem)",
                    TotalViews = suppressedTotal,
                    UniqueViews = suppressedUnique,
                    Percent = Math.Round((double)suppressedTotal * 100 / grandTotal, 1)
                });
            }

            return result;
        }

        public string ComputeDailyVisitorHash(int resumeId, DateTime dateUtc, string ipPrefix, string browserFamily)
        {
            string baseSecret = _config["ViewAnalytics:DailyHashSecret"]
                ?? _config["PythonAI:InternalApiKey"]
                ?? Environment.MachineName;

            string dailySaltInput = $"{baseSecret}|SmartCV.ViewAnalytics.v1|{dateUtc:yyyy-MM-dd}";
            byte[] dailyKey = SHA256.HashData(Encoding.UTF8.GetBytes(dailySaltInput));

            string payload = $"{resumeId}|{dateUtc:yyyy-MM-dd}|{ipPrefix}|{browserFamily}";
            using var hmac = new HMACSHA256(dailyKey);
            byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        // ================= CORE TRACKING =================

        public async Task<CvViewRecordOutcome> RecordViewAsync(
            HttpContext httpContext,
            Resume? resume,
            string sourceChannel,
            CancellationToken ct = default)
        {
            if (resume == null || httpContext == null)
            {
                return new CvViewRecordOutcome { SkipReason = "not_found" };
            }

            try
            {
                int currentUserId = GetCurrentUserId(httpContext.User);
                if (currentUserId > 0 && currentUserId == resume.UserID)
                {
                    return new CvViewRecordOutcome { SkipReason = "owner" };
                }

                if (httpContext.User.IsInRole("Admin"))
                {
                    return new CvViewRecordOutcome { SkipReason = "admin" };
                }

                if (!resume.AllowViewAnalytics)
                {
                    return new CvViewRecordOutcome { SkipReason = "analytics_disabled" };
                }

                string ua = httpContext.Request.Headers["User-Agent"].ToString();
                if (IsBotOrAutomatedRequest(ua, httpContext.Request.Method, httpContext.Request.Headers))
                {
                    string reason = !string.Equals(httpContext.Request.Method, HttpMethods.Get, StringComparison.OrdinalIgnoreCase)
                        ? "non_get"
                        : "bot";
                    return new CvViewRecordOutcome { SkipReason = reason };
                }

                if (HasOptOutSignal(httpContext))
                {
                    return new CvViewRecordOutcome { SkipReason = "viewer_opt_out" };
                }

                string normalizedChannel = NormalizeChannel(sourceChannel);
                DateTime nowUtc = DateTime.UtcNow;
                DateTime todayUtc = nowUtc.Date;

                string ipPrefix = TruncateIpPrefix(httpContext.Connection.RemoteIpAddress);
                string browserFamily = NormalizeBrowserFamily(ua);
                string visitorHash = ComputeDailyVisitorHash(resume.ResumeID, todayUtc, ipPrefix, browserFamily);

                // Burst debounce 30s theo Resume + Kênh + VisitorHash
                string burstKey = $"cv_view_burst_{resume.ResumeID}_{normalizedChannel}_{visitorHash}";
                if (_cache.TryGetValue(burstKey, out _))
                {
                    return new CvViewRecordOutcome { SkipReason = "burst_debounced" };
                }

                bool isUnique = false;
                var existingDedup = await _context.ResumeViewDedupKeys
                    .FirstOrDefaultAsync(k =>
                        k.ResumeID == resume.ResumeID &&
                        k.ViewDateUtc == todayUtc &&
                        k.VisitorHash == visitorHash, ct);

                if (existingDedup == null)
                {
                    try
                    {
                        _context.ResumeViewDedupKeys.Add(new ResumeViewDedupKey
                        {
                            ResumeID = resume.ResumeID,
                            ViewDateUtc = todayUtc,
                            VisitorHash = visitorHash,
                            LastHitUtc = nowUtc
                        });
                        await _context.SaveChangesAsync(ct);
                        isUnique = true;
                    }
                    catch (DbUpdateException)
                    {
                        // Request đồng thời đã chèn trước -> dọn state tracker và xem như không unique
                        foreach (var entry in _context.ChangeTracker.Entries<ResumeViewDedupKey>().Where(e => e.State == EntityState.Added).ToList())
                        {
                            entry.State = EntityState.Detached;
                        }
                        isUnique = false;
                    }
                }
                else
                {
                    if ((nowUtc - existingDedup.LastHitUtc).TotalSeconds < BurstDebounceSeconds)
                    {
                        _cache.Set(burstKey, true, TimeSpan.FromSeconds(BurstDebounceSeconds));
                        return new CvViewRecordOutcome { SkipReason = "burst_debounced" };
                    }

                    existingDedup.LastHitUtc = nowUtc;
                    await _context.SaveChangesAsync(ct);
                }

                _cache.Set(burstKey, true, TimeSpan.FromSeconds(BurstDebounceSeconds));

                string referrerGroup = ClassifyReferrerGroup(
                    httpContext.Request.Headers["Referer"].ToString(),
                    httpContext.Request.Host.Host);

                string viewerType = httpContext.User.Identity?.IsAuthenticated == true
                    ? (httpContext.User.IsInRole("Recruiter") ? "recruiter" : "member")
                    : "anonymous";

                bool trustProxyHeaders = _config.GetValue<bool>("ViewAnalytics:TrustProxyRegionHeaders", false);
                string regionBucket = ResolveAggregatedRegion(httpContext, resume.AllowRegionAggregation, trustProxyHeaders);

                // Upsert thống kê ngày (tổng hợp, không chứa PII)
                var dailyStat = await _context.ResumeViewDailyStats
                    .FirstOrDefaultAsync(s =>
                        s.ResumeID == resume.ResumeID &&
                        s.ViewDateUtc == todayUtc &&
                        s.SourceChannel == normalizedChannel &&
                        s.ReferrerGroup == referrerGroup &&
                        s.ViewerType == viewerType &&
                        s.RegionBucket == regionBucket, ct);

                if (dailyStat == null)
                {
                    try
                    {
                        _context.ResumeViewDailyStats.Add(new ResumeViewDailyStat
                        {
                            ResumeID = resume.ResumeID,
                            ViewDateUtc = todayUtc,
                            SourceChannel = normalizedChannel,
                            ReferrerGroup = referrerGroup,
                            ViewerType = viewerType,
                            RegionBucket = regionBucket,
                            TotalViews = 1,
                            UniqueViews = isUnique ? 1 : 0,
                            UpdatedAtUtc = nowUtc
                        });
                        await _context.SaveChangesAsync(ct);
                    }
                    catch (DbUpdateException)
                    {
                        foreach (var entry in _context.ChangeTracker.Entries<ResumeViewDailyStat>().Where(e => e.State == EntityState.Added).ToList())
                        {
                            entry.State = EntityState.Detached;
                        }

                        await _context.ResumeViewDailyStats
                            .Where(s =>
                                s.ResumeID == resume.ResumeID &&
                                s.ViewDateUtc == todayUtc &&
                                s.SourceChannel == normalizedChannel &&
                                s.ReferrerGroup == referrerGroup &&
                                s.ViewerType == viewerType &&
                                s.RegionBucket == regionBucket)
                            .ExecuteUpdateAsync(setters => setters
                                .SetProperty(s => s.TotalViews, s => s.TotalViews + 1)
                                .SetProperty(s => s.UniqueViews, s => s.UniqueViews + (isUnique ? 1 : 0))
                                .SetProperty(s => s.UpdatedAtUtc, nowUtc), ct);
                    }
                }
                else
                {
                    dailyStat.TotalViews += 1;
                    if (isUnique) dailyStat.UniqueViews += 1;
                    dailyStat.UpdatedAtUtc = nowUtc;
                    await _context.SaveChangesAsync(ct);
                }

                // Cập nhật nguyên tử ViewCount (Total) & UniqueViewCount trên bảng Resumes
                if (isUnique)
                {
                    await _context.Resumes
                        .Where(r => r.ResumeID == resume.ResumeID)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(r => r.ViewCount, r => r.ViewCount + 1)
                            .SetProperty(r => r.UniqueViewCount, r => r.UniqueViewCount + 1), ct);
                    resume.ViewCount += 1;
                    resume.UniqueViewCount += 1;
                }
                else
                {
                    await _context.Resumes
                        .Where(r => r.ResumeID == resume.ResumeID)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(r => r.ViewCount, r => r.ViewCount + 1), ct);
                    resume.ViewCount += 1;
                }

                return new CvViewRecordOutcome
                {
                    Recorded = true,
                    CountedTotal = true,
                    CountedUnique = isUnique,
                    SkipReason = "none",
                    RegionBucket = regionBucket
                };
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "CvViewAnalytics warning cho ResumeID {ResumeId}", resume.ResumeID);
                return new CvViewRecordOutcome { SkipReason = "error" };
            }
        }

        // ================= QUERY & PRIVACY CONTROLS =================

        public async Task<CvAnalyticsSummaryResponse> GetOwnerAnalyticsAsync(
            int ownerUserId,
            int? resumeId,
            int rangeDays,
            CancellationToken ct = default)
        {
            int retentionDailyDays = _config.GetValue<int>("ViewAnalytics:DailyRetentionDays", DefaultDailyRetentionDays);
            int retentionDedupHours = _config.GetValue<int>("ViewAnalytics:DedupRetentionHours", DefaultDedupRetentionHours);
            int kMin = _config.GetValue<int>("ViewAnalytics:KAnonymityMinViews", DefaultKAnonymityMinViews);

            int safeDays = rangeDays switch
            {
                7 => 7,
                90 => 90,
                _ => 30
            };

            var ownerResumes = await _context.Resumes
                .AsNoTracking()
                .Where(r => r.UserID == ownerUserId)
                .OrderByDescending(r => r.IsPublic)
                .ThenByDescending(r => r.UpdatedAt)
                .Select(r => new CvAnalyticsResumeItemDto
                {
                    ResumeId = r.ResumeID,
                    Title = string.IsNullOrWhiteSpace(r.Title) ? $"CV #{r.ResumeID}" : r.Title,
                    JobTitle = r.JobTitle,
                    IsPublic = r.IsPublic,
                    Slug = r.Slug,
                    ViewCount = r.ViewCount,
                    UniqueViewCount = r.UniqueViewCount,
                    AllowViewAnalytics = r.AllowViewAnalytics,
                    AllowRegionAggregation = r.AllowRegionAggregation
                })
                .ToListAsync(ct);

            var selectedResume = resumeId.HasValue
                ? ownerResumes.FirstOrDefault(r => r.ResumeId == resumeId.Value)
                : null;

            int? effectiveResumeId = selectedResume?.ResumeId;
            var targetResumeIds = effectiveResumeId.HasValue
                ? new List<int> { effectiveResumeId.Value }
                : ownerResumes.Select(r => r.ResumeId).ToList();

            DateTime endDateUtc = DateTime.UtcNow.Date;
            DateTime startDateUtc = endDateUtc.AddDays(-(safeDays - 1));

            var periodStats = targetResumeIds.Count == 0
                ? new List<ResumeViewDailyStat>()
                : await _context.ResumeViewDailyStats
                    .AsNoTracking()
                    .Where(s => targetResumeIds.Contains(s.ResumeID) && s.ViewDateUtc >= startDateUtc && s.ViewDateUtc <= endDateUtc)
                    .ToListAsync(ct);

            int allTrackedDailyTotal = targetResumeIds.Count == 0
                ? 0
                : await _context.ResumeViewDailyStats
                    .AsNoTracking()
                    .Where(s => targetResumeIds.Contains(s.ResumeID))
                    .SumAsync(s => (int?)s.TotalViews, ct) ?? 0;

            int lifetimeTotal = effectiveResumeId.HasValue
                ? (selectedResume?.ViewCount ?? 0)
                : ownerResumes.Sum(r => r.ViewCount);

            int lifetimeUnique = effectiveResumeId.HasValue
                ? (selectedResume?.UniqueViewCount ?? 0)
                : ownerResumes.Sum(r => r.UniqueViewCount);

            int periodTotal = periodStats.Sum(s => s.TotalViews);
            int periodUnique = periodStats.Sum(s => s.UniqueViews);
            int recruiterViews = periodStats.Where(s => s.ViewerType == "recruiter").Sum(s => s.TotalViews);
            double uniqueRate = periodTotal > 0 ? Math.Round((double)periodUnique * 100 / periodTotal, 1) : 0;

            // Chuỗi theo ngày liên tục để biểu đồ không bị thiếu ngày trống
            var statsByDay = periodStats
                .GroupBy(s => s.ViewDateUtc.Date)
                .ToDictionary(g => g.Key, g => (Total: g.Sum(x => x.TotalViews), Unique: g.Sum(x => x.UniqueViews)));

            var dailySeries = new List<CvAnalyticsDailyPointDto>(safeDays);
            for (int i = 0; i < safeDays; i++)
            {
                DateTime day = startDateUtc.AddDays(i);
                statsByDay.TryGetValue(day, out var counts);
                dailySeries.Add(new CvAnalyticsDailyPointDto
                {
                    Date = day.ToString("yyyy-MM-dd"),
                    Label = day.ToString("dd/MM"),
                    TotalViews = counts.Total,
                    UniqueViews = counts.Unique
                });
            }

            var channels = BuildBreakdown(
                periodStats.GroupBy(s => s.SourceChannel)
                    .Select(g => (g.Key, GetChannelLabel(g.Key), g.Sum(x => x.TotalViews), g.Sum(x => x.UniqueViews))),
                periodTotal);

            var referrers = BuildBreakdown(
                periodStats.GroupBy(s => s.ReferrerGroup)
                    .Select(g => (g.Key, GetReferrerLabel(g.Key), g.Sum(x => x.TotalViews), g.Sum(x => x.UniqueViews))),
                periodTotal);

            var viewerTypes = BuildBreakdown(
                periodStats.GroupBy(s => s.ViewerType)
                    .Select(g => (g.Key, GetViewerTypeLabel(g.Key), g.Sum(x => x.TotalViews), g.Sum(x => x.UniqueViews))),
                periodTotal);

            var regions = ApplyKAnonymityToRegions(
                periodStats.Select(s => (s.RegionBucket, s.TotalViews, s.UniqueViews)),
                kMin);

            var topChannel = channels.FirstOrDefault();

            return new CvAnalyticsSummaryResponse
            {
                Success = true,
                ResumeId = effectiveResumeId,
                SelectedTitle = selectedResume?.Title ?? "Tất cả CV của tôi",
                RangeDays = safeDays,
                LifetimeTotalViews = lifetimeTotal,
                LifetimeUniqueViews = lifetimeUnique,
                PeriodTotalViews = periodTotal,
                PeriodUniqueViews = periodUnique,
                RecruiterViews = recruiterViews,
                UniqueRatePercent = uniqueRate,
                HistoricalUntrackedViews = Math.Max(0, lifetimeTotal - allTrackedDailyTotal),
                TopChannelKey = topChannel?.Key ?? "none",
                TopChannelLabel = topChannel?.Label ?? "Chưa có dữ liệu",
                AllowViewAnalytics = selectedResume?.AllowViewAnalytics ?? (ownerResumes.Any() && ownerResumes.All(r => r.AllowViewAnalytics)),
                AllowRegionAggregation = selectedResume?.AllowRegionAggregation ?? ownerResumes.Any(r => r.AllowRegionAggregation),
                RetentionDailyDays = retentionDailyDays,
                RetentionDedupHours = retentionDedupHours,
                KAnonymityThreshold = kMin,
                DailySeries = dailySeries,
                Channels = channels,
                Referrers = referrers,
                ViewerTypes = viewerTypes,
                Regions = regions,
                Resumes = ownerResumes
            };
        }

        public async Task<(bool Success, string Message, bool AllowViewAnalytics, bool AllowRegionAggregation)> UpdatePrivacyPreferencesAsync(
            int ownerUserId,
            int resumeId,
            bool allowViewAnalytics,
            bool allowRegionAggregation,
            CancellationToken ct = default)
        {
            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == resumeId && r.UserID == ownerUserId, ct);
            if (resume == null)
            {
                return (false, "Không tìm thấy CV hoặc bạn không có quyền chỉnh sửa.", false, false);
            }

            resume.AllowViewAnalytics = allowViewAnalytics;
            // Nếu tắt toàn bộ thống kê thì tự động tắt luôn thống kê vùng tổng hợp
            resume.AllowRegionAggregation = allowViewAnalytics && allowRegionAggregation;
            await _context.SaveChangesAsync(ct);

            return (true, "Đã cập nhật thiết lập quyền riêng tư thống kê cho CV.", resume.AllowViewAnalytics, resume.AllowRegionAggregation);
        }

        public async Task<(bool Success, string Message)> ClearResumeAnalyticsAsync(
            int ownerUserId,
            int resumeId,
            CancellationToken ct = default)
        {
            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == resumeId && r.UserID == ownerUserId, ct);
            if (resume == null)
            {
                return (false, "Không tìm thấy CV hoặc bạn không có quyền xóa dữ liệu thống kê.");
            }

            await _context.ResumeViewDedupKeys
                .Where(k => k.ResumeID == resumeId)
                .ExecuteDeleteAsync(ct);

            await _context.ResumeViewDailyStats
                .Where(s => s.ResumeID == resumeId)
                .ExecuteDeleteAsync(ct);

            resume.ViewCount = 0;
            resume.UniqueViewCount = 0;
            await _context.SaveChangesAsync(ct);

            return (true, "Đã xóa toàn bộ dữ liệu thống kê và đặt lại bộ đếm lượt xem của CV về 0.");
        }

        public async Task<(int DeletedDedupKeys, int DeletedDailyStats)> CleanupExpiredDataAsync(CancellationToken ct = default)
        {
            int retentionDailyDays = _config.GetValue<int>("ViewAnalytics:DailyRetentionDays", DefaultDailyRetentionDays);
            int retentionDedupHours = _config.GetValue<int>("ViewAnalytics:DedupRetentionHours", DefaultDedupRetentionHours);

            DateTime dedupCutoffUtc = DateTime.UtcNow.AddHours(-Math.Max(24, retentionDedupHours));
            DateTime dailyCutoffDate = DateTime.UtcNow.Date.AddDays(-Math.Max(7, retentionDailyDays));

            int deletedDedup = await _context.ResumeViewDedupKeys
                .Where(k => k.LastHitUtc < dedupCutoffUtc || k.ViewDateUtc < dedupCutoffUtc.Date)
                .ExecuteDeleteAsync(ct);

            int deletedDaily = await _context.ResumeViewDailyStats
                .Where(s => s.ViewDateUtc < dailyCutoffDate)
                .ExecuteDeleteAsync(ct);

            return (deletedDedup, deletedDaily);
        }

        // ================= PRIVATE HELPERS =================

        private static List<CvAnalyticsBreakdownItemDto> BuildBreakdown(
            IEnumerable<(string Key, string Label, int TotalViews, int UniqueViews)> items,
            int grandTotal)
        {
            return items
                .Where(x => x.TotalViews > 0)
                .OrderByDescending(x => x.TotalViews)
                .Select(x => new CvAnalyticsBreakdownItemDto
                {
                    Key = x.Key,
                    Label = x.Label,
                    TotalViews = x.TotalViews,
                    UniqueViews = x.UniqueViews,
                    Percent = grandTotal > 0 ? Math.Round((double)x.TotalViews * 100 / grandTotal, 1) : 0
                })
                .ToList();
        }

        private static string NormalizeChannel(string? channel)
        {
            string val = (channel ?? string.Empty).Trim().ToLowerInvariant();
            return val switch
            {
                ChannelPublicCv => ChannelPublicCv,
                ChannelTalentPool => ChannelTalentPool,
                _ => ChannelPortfolio
            };
        }

        private static string GetChannelLabel(string key) => key switch
        {
            ChannelPortfolio => "Trang Portfolio (/p/...)",
            ChannelPublicCv => "CV Trực tuyến (/cv/p/...)",
            ChannelTalentPool => "Kho nhân tài (Nhà tuyển dụng)",
            _ => key
        };

        private static string GetReferrerLabel(string key) => key switch
        {
            "direct" => "Truy cập trực tiếp / QR",
            "internal" => "Nội bộ SmartCV",
            "search" => "Công cụ tìm kiếm",
            "social" => "Mạng xã hội / Nhắn tin",
            _ => "Nguồn giới thiệu khác"
        };

        private static string GetViewerTypeLabel(string key) => key switch
        {
            "recruiter" => "Nhà tuyển dụng (đã đăng nhập)",
            "member" => "Thành viên SmartCV",
            _ => "Khách vãng lai"
        };

        private static string GetRegionLabel(string bucket) => bucket switch
        {
            "VN" => "Việt Nam",
            "APAC" => "Châu Á - Thái Bình Dương",
            "EU" => "Châu Âu",
            "NA" => "Bắc Mỹ",
            "OTHER" => "Khu vực quốc tế khác",
            _ => "Chưa xác định (Không có header vùng)"
        };

        private static int GetCurrentUserId(ClaimsPrincipal user)
        {
            var claim = user.FindFirst("UserID")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out int uid) ? uid : 0;
        }

        private static string? FirstNonEmpty(params string?[] values)
        {
            foreach (var v in values)
            {
                if (!string.IsNullOrWhiteSpace(v)) return v;
            }
            return null;
        }
    }
}
