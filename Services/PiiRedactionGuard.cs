using System.Text.RegularExpressions;

namespace DoAnCS.Services
{
    /// <summary>
    /// Lớp lá chắn riêng tư (PII Privacy Gate) chạy 100% cục bộ trên Backend C#
    /// Tự động ẩn danh hóa thông tin định danh cá nhân (Email, SĐT, Ngày sinh, URL cá nhân/MXH, CCCD)
    /// trước khi gửi văn bản ra các Cloud AI API (Gemini, Groq, DeepSeek, xAI Grok, Claude).
    /// Tuyến Local Ollama không cần che vì 100% dữ liệu xử lý on-premise.
    /// </summary>
    public static class PiiRedactionGuard
    {
        private static readonly Regex EmailRegex = new(
            @"\b[A-Za-z0-9._%+\-]+(?:\s*[\r\n]\s*)?@(?:\s*[\r\n]\s*)?[A-Za-z0-9.\-]+(?:\s*[\r\n]\s*)?\.[A-Za-z]{2,}\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex PhoneRegex = new(
            @"(?<!\d)(?:\(\+?84\)|\+84|84|0)(?:[\s.\-()]?\d){8,10}(?!\d)",
            RegexOptions.Compiled);

        private static readonly Regex DobRegex = new(
            @"\b(?:0?[1-9]|[12]\d|3[01])\s*[\/\-\.]\s*(?:0?[1-9]|1[0-2])\s*[\/\-\.]\s*(?:19[6-9]\d|200[0-9])\b",
            RegexOptions.Compiled);

        private static readonly Regex IdCardRegex = new(
            @"(?i)(?:cccd|cmnd|căn\s*cước|citizen\s*id)\s*[:\-]?\s*\d{9,12}\b",
            RegexOptions.Compiled);

        private static readonly Regex SocialUrlRegex = new(
            @"(?i)(?:https?://)?(?:www\.)?(?:facebook(?:\.com)?|fb\.com|fb\.me|linkedin\.com|zalo\.me|instagram\.com|tiktok\.com|github\.com|behance\.net)/[^\s\])>,;""']+",
            RegexOptions.Compiled);

        /// <summary>
        /// Ẩn danh hóa các trường PII nhạy cảm trong chuỗi đầu vào trước khi gửi tới Cloud LLM.
        /// Không thay đổi các từ khóa kỹ thuật IT hay cấu trúc prompt/JSON.
        /// </summary>
        public static string SanitizeForCloud(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            string sanitized = EmailRegex.Replace(text, "[ANONYMIZED_EMAIL]");
            sanitized = SocialUrlRegex.Replace(sanitized, "[ANONYMIZED_LINK]");
            sanitized = IdCardRegex.Replace(sanitized, "[ANONYMIZED_ID]");
            sanitized = DobRegex.Replace(sanitized, "[ANONYMIZED_DOB]");
            sanitized = PhoneRegex.Replace(sanitized, match =>
            {
                string digits = Regex.Replace(match.Value, @"\D", "");
                // Tránh che nhầm các chuỗi số không phải SĐT VN (độ dài chuẩn 9-11 chữ số)
                if (digits.Length < 9 || digits.Length > 11) return match.Value;
                if (match.Value.Contains('/')) return match.Value;
                return "[ANONYMIZED_PHONE]";
            });

            return sanitized;
        }
    }
}
