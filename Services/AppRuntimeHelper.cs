using System;
using System.IO;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace DoAnCS.Services
{
    /// <summary>
    /// Helper vận hành tập trung cho Production/Development (OPS-01):
    /// - Chuẩn hóa ContentRootPath & UploadsFolder đa nền tảng (Windows/Linux), thay cho Directory.GetCurrentDirectory().
    /// - Thống nhất cấu hình URL PythonAI và Ollama.
    /// - Ẩn ex.Message nội bộ trước khi trả về client trên Production và ghi đầy đủ stack trace vào Serilog.
    /// </summary>
    public static class AppRuntimeHelper
    {
        private static string _contentRootPath = AppContext.BaseDirectory;
        private static bool _isDevelopment = true;

        public static string ContentRootPath => _contentRootPath;
        public static bool IsDevelopment => _isDevelopment;

        /// <summary>
        /// Khởi tạo từ builder.Environment trong Program.cs ngay khi ứng dụng khởi động.
        /// </summary>
        public static void Initialize(IHostEnvironment environment)
        {
            if (environment == null) return;
            _contentRootPath = !string.IsNullOrWhiteSpace(environment.ContentRootPath)
                ? environment.ContentRootPath
                : AppContext.BaseDirectory;
            _isDevelopment = environment.IsDevelopment();
        }

        /// <summary>
        /// Cho phép thiết lập trạng thái môi trường khi chạy unit test độc lập.
        /// </summary>
        public static void ConfigureForTesting(string contentRootPath, bool isDevelopment)
        {
            _contentRootPath = string.IsNullOrWhiteSpace(contentRootPath) ? AppContext.BaseDirectory : contentRootPath;
            _isDevelopment = isDevelopment;
        }

        /// <summary>
        /// Lấy thư mục lưu trữ file upload an toàn đa nền tảng (Windows & Linux).
        /// Nếu cấu hình chứa đường dẫn ổ đĩa Windows (vd: C:\...) nhưng đang chạy trên Linux/macOS thì tự fallback.
        /// </summary>
        public static string GetUploadsFolder(IConfiguration? configuration, string? contentRootOverride = null)
        {
            var configured = configuration?["StorageSettings:UploadsFolder"]?.Trim();
            if (!string.IsNullOrWhiteSpace(configured))
            {
                bool isWindowsDrivePath = configured.Length >= 2 && char.IsLetter(configured[0]) && configured[1] == ':';
                if (OperatingSystem.IsWindows() || !isWindowsDrivePath)
                {
                    return configured;
                }
            }

            var root = !string.IsNullOrWhiteSpace(contentRootOverride) ? contentRootOverride : ContentRootPath;
            return Path.GetFullPath(Path.Combine(root, "..", "DoAnWeb_Uploads"));
        }

        /// <summary>
        /// Thống nhất một điểm đọc duy nhất cho Python FastAPI BaseUrl (ưu tiên PythonAI:BaseUrl, fallback AiMatchService:BaseUrl).
        /// </summary>
        public static string GetPythonAiBaseUrl(IConfiguration? configuration)
        {
            var url = configuration?["PythonAI:BaseUrl"];
            if (string.IsNullOrWhiteSpace(url))
            {
                url = configuration?["AiMatchService:BaseUrl"];
            }
            return string.IsNullOrWhiteSpace(url) ? "http://127.0.0.1:8000" : url.Trim().TrimEnd('/');
        }

        /// <summary>
        /// Thống nhất điểm đọc URL Ollama Local/Remote từ cấu hình Ollama:BaseUrl.
        /// </summary>
        public static string GetOllamaBaseUrl(IConfiguration? configuration)
        {
            var url = configuration?["Ollama:BaseUrl"];
            return string.IsNullOrWhiteSpace(url) ? "http://127.0.0.1:11434" : url.Trim().TrimEnd('/');
        }

        /// <summary>
        /// Ẩn thông điệp ngoại lệ nội bộ (ex.Message) trên môi trường Production để tránh lộ cấu trúc hệ thống/SQL.
        /// Luôn ghi đầy đủ Exception vào Serilog để quản trị viên tra cứu trong logs/app-.log.
        /// </summary>
        public static string FormatClientError(string userFriendlyMessage, Exception ex, string? contextTag = null)
        {
            if (string.IsNullOrWhiteSpace(contextTag))
            {
                Log.Error(ex, "{Message}", userFriendlyMessage);
            }
            else
            {
                Log.Error(ex, "[{ContextTag}] {Message}", contextTag, userFriendlyMessage);
            }

            if (_isDevelopment)
            {
                return $"{userFriendlyMessage} (Chi tiết Dev: {ex.Message})";
            }

            return userFriendlyMessage;
        }
    }
}
