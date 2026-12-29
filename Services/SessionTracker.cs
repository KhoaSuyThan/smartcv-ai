using System;
using System.Collections.Concurrent;

namespace DoAnCS.Services
{
    /// <summary>
    /// Quản lý phiên đăng nhập (SSO enforcement) và cache ngắn hạn trạng thái IsPro (PERF-01).
    /// Chiến lược Hybrid: memory cache 30 giây để loại bỏ DB query lặp lại trên mọi HTTP request,
    /// kèm chủ động Invalidate/Update ngay khi nâng hoặc hạ gói Pro.
    /// </summary>
    public static class SessionTracker
    {
        private sealed record CachedSessionState(long LoginTime, bool? IsPro, bool IsLocked, DateTime ExpiryUtc);

        // Cache ngắn hạn trong RAM: UserID → (LastLoginTime, IsPro, IsLocked, CacheExpiry)
        private static readonly ConcurrentDictionary<int, CachedSessionState> _memCache = new();

        private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Cập nhật session mới nhất — ghi vào cache, giữ nguyên trạng thái IsPro/IsLocked nếu đã biết.
        /// </summary>
        public static void UpdateSession(int userId, long loginTime, bool? isPro = null, bool isLocked = false)
        {
            bool? preservedPro = isPro;
            if (!preservedPro.HasValue && _memCache.TryGetValue(userId, out var prev) && DateTime.UtcNow <= prev.ExpiryUtc)
            {
                preservedPro = prev.IsPro;
            }
            _memCache[userId] = new CachedSessionState(loginTime, preservedPro, isLocked, DateTime.UtcNow.Add(CacheDuration));
        }

        /// <summary>
        /// Kiểm tra session còn hợp lệ không từ cache (giữ tương thích ngược).
        /// Trả về null nếu cache đã hết hạn → cần query DB.
        /// </summary>
        public static bool? IsValidSessionFromCache(int userId, long loginTime)
        {
            if (TryGetCachedState(userId, out long cachedLoginTime, out _, out bool isLocked))
            {
                return !isLocked && loginTime >= cachedLoginTime;
            }
            return null;
        }

        /// <summary>
        /// Đọc đồng thời LastLoginTime và IsPro từ cache 30s (giữ tương thích ngược).
        /// </summary>
        public static bool TryGetCachedState(int userId, out long loginTime, out bool? isPro)
        {
            return TryGetCachedState(userId, out loginTime, out isPro, out _);
        }

        /// <summary>
        /// Đọc đồng thời LastLoginTime, IsPro và IsLocked từ cache 30s.
        /// </summary>
        public static bool TryGetCachedState(int userId, out long loginTime, out bool? isPro, out bool isLocked)
        {
            if (_memCache.TryGetValue(userId, out var cached))
            {
                if (DateTime.UtcNow <= cached.ExpiryUtc)
                {
                    loginTime = cached.LoginTime;
                    isPro = cached.IsPro;
                    isLocked = cached.IsLocked;
                    return true;
                }
                _memCache.TryRemove(userId, out _);
            }

            loginTime = 0;
            isPro = null;
            isLocked = false;
            return false;
        }

        /// <summary>
        /// Cập nhật cache sau khi đọc được giá trị mới từ DB.
        /// </summary>
        public static void RefreshCache(int userId, long loginTime, bool? isPro = null, bool isLocked = false)
        {
            _memCache[userId] = new CachedSessionState(loginTime, isPro, isLocked, DateTime.UtcNow.Add(CacheDuration));
        }

        /// <summary>
        /// Cập nhật ngay trạng thái IsPro trong cache khi PayOS / Admin / ProExpirationService thay đổi gói Pro.
        /// </summary>
        public static void UpdateProStatus(int userId, bool isPro)
        {
            if (_memCache.TryGetValue(userId, out var existing))
            {
                _memCache[userId] = new CachedSessionState(existing.LoginTime, isPro, existing.IsLocked, DateTime.UtcNow.Add(CacheDuration));
            }
        }

        /// <summary>
        /// Xóa cache của một user để buộc đọc lại từ DB ở request tiếp theo.
        /// </summary>
        public static void InvalidateUserCache(int userId)
        {
            _memCache.TryRemove(userId, out _);
        }
    }
}
