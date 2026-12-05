using System.Net.Http;
using Microsoft.Extensions.Configuration;

namespace DoAnCS.Services
{
    /// <summary>
    /// Helper bảo vệ giao tiếp nội bộ giữa ASP.NET Core và Python FastAPI (AI-01).
    /// Tự động gắn header X-Internal-Api-Key vào mọi yêu cầu gọi sang AiMatchService.
    /// </summary>
    public static class PythonAiAuthHelper
    {
        public const string HeaderName = "X-Internal-Api-Key";
        public const string DefaultDevKey = "smartcv-dev-internal-key-2026";

        /// <summary>
        /// Đọc khóa nội bộ từ cấu hình PythonAI:InternalApiKey (fallback khóa dev cục bộ khi chạy local).
        /// </summary>
        public static string GetInternalApiKey(IConfiguration? configuration)
        {
            var configured = configuration?["PythonAI:InternalApiKey"];
            return string.IsNullOrWhiteSpace(configured) ? DefaultDevKey : configured.Trim();
        }

        /// <summary>
        /// Gắn header X-Internal-Api-Key vào HttpClient (tránh trùng lặp header).
        /// </summary>
        public static void ApplyInternalApiKey(HttpClient client, IConfiguration? configuration)
        {
            if (client == null) return;
            var key = GetInternalApiKey(configuration);
            if (client.DefaultRequestHeaders.Contains(HeaderName))
            {
                client.DefaultRequestHeaders.Remove(HeaderName);
            }
            client.DefaultRequestHeaders.Add(HeaderName, key);
        }

        /// <summary>
        /// Gắn header X-Internal-Api-Key vào từng HttpRequestMessage độc lập.
        /// </summary>
        public static void ApplyInternalApiKey(HttpRequestMessage request, IConfiguration? configuration)
        {
            if (request == null) return;
            var key = GetInternalApiKey(configuration);
            if (request.Headers.Contains(HeaderName))
            {
                request.Headers.Remove(HeaderName);
            }
            request.Headers.Add(HeaderName, key);
        }
    }
}
