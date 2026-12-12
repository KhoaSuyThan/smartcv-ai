using System;
using System.Security.Claims;
using DoAnCS.Models;
using Microsoft.Extensions.Configuration;

namespace DoAnCS.Services
{
    /// <summary>
    /// Helper kiểm tra tập trung trạng thái kích hoạt và chế độ phân quyền Canvas Studio (BIZ-03),
    /// dùng thống nhất giữa MVC Controller (ResumeController) và API Controller (CanvasStudioApiController).
    /// </summary>
    public static class CanvasStudioAccessHelper
    {
        /// <summary>
        /// Kiểm tra cờ bật/tắt Canvas Studio (ưu tiên CanvasStudio:Enabled, fallback FeatureFlags:EnableBetaDesigner).
        /// </summary>
        public static bool IsEnabled(IConfiguration configuration)
        {
            return configuration.GetValue<bool?>("CanvasStudio:Enabled")
                ?? configuration.GetValue<bool>("FeatureFlags:EnableBetaDesigner", false);
        }

        /// <summary>
        /// Trả về chế độ truy cập cấu hình: "AdminOnly" (mặc định) hoặc "Public".
        /// </summary>
        public static string GetAccessMode(IConfiguration configuration)
        {
            var mode = configuration.GetValue<string>("CanvasStudio:AccessMode");
            return string.Equals(mode, "Public", StringComparison.OrdinalIgnoreCase)
                ? "Public"
                : "AdminOnly";
        }

        /// <summary>
        /// Trích xuất UserID từ ClaimsPrincipal hiện tại (0 nếu chưa đăng nhập).
        /// </summary>
        public static int GetCurrentUserId(ClaimsPrincipal? user)
        {
            if (user == null) return 0;
            var raw = user.FindFirst("UserID")?.Value
                ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(raw, out int uid) ? uid : 0;
        }

        /// <summary>
        /// Kiểm tra có được phép xem trang Kho mẫu CV Canvas công khai (/Resume/CanvasTemplates) hay không.
        /// Khi AccessMode = Public, cho phép cả khách chưa đăng nhập duyệt kho mẫu (tạo CV vẫn yêu cầu đăng nhập).
        /// </summary>
        public static bool CanBrowseCatalog(IConfiguration configuration, ClaimsPrincipal? user)
        {
            if (!IsEnabled(configuration)) return false;

            if (user?.IsInRole("Admin") == true) return true;

            string mode = GetAccessMode(configuration);
            return string.Equals(mode, "Public", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Kiểm tra người dùng hiện tại có được phép dùng tính năng Canvas Studio hay không.
        /// Nếu CanvasStudio:Enabled == false thì luôn trả về false.
        /// </summary>
        public static bool CanAccessFeature(IConfiguration configuration, ClaimsPrincipal? user)
        {
            if (!IsEnabled(configuration) || user == null) return false;

            bool isAdmin = user.IsInRole("Admin");
            string mode = GetAccessMode(configuration);

            if (string.Equals(mode, "Public", StringComparison.OrdinalIgnoreCase))
            {
                return isAdmin || GetCurrentUserId(user) > 0;
            }

            // Chế độ AdminOnly: chỉ Admin mới được truy cập
            return isAdmin;
        }

        /// <summary>
        /// Kiểm tra quyền truy cập một bản ghi CV cụ thể trong Canvas Studio.
        /// </summary>
        public static bool CanAccessResume(IConfiguration configuration, ClaimsPrincipal? user, Resume? resume, bool allowPublicRead = false)
        {
            if (!IsEnabled(configuration) || resume == null) return false;

            bool isAdmin = user?.IsInRole("Admin") == true;
            if (isAdmin) return true;

            string mode = GetAccessMode(configuration);
            if (!string.Equals(mode, "Public", StringComparison.OrdinalIgnoreCase))
            {
                // Ở chế độ AdminOnly, chặn toàn bộ người dùng thường (kể cả API đọc/ghi)
                return false;
            }

            int currentUserId = GetCurrentUserId(user);
            if (currentUserId > 0 && resume.UserID == currentUserId) return true;

            return allowPublicRead && resume.IsPublic;
        }
    }
}
