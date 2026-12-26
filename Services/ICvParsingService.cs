using System.IO;
using System.Threading.Tasks;
using DoAnCS.Models.Dtos;

namespace DoAnCS.Services
{
    /// <summary>
    /// Giao diện dịch vụ bóc tách nội dung CV PDF và chuyển đổi sang Schema Vue CV Builder
    /// </summary>
    public interface ICvParsingService
    {
        /// <summary>
        /// Gửi file PDF sang microservice Python để lấy văn bản thô nguyên bản (giữ nguyên PII: email, phone, links)
        /// </summary>
        Task<(bool Success, string RawText, int WordCount, bool IsScannedOrEmpty, string? ErrorMessage)> ExtractRawTextFromPdfAsync(Stream pdfStream, string fileName);

        /// <summary>
        /// Trích xuất văn bản PDF kèm báo cáo Lá chắn CV (phát hiện chữ ẩn, chữ siêu nhỏ, ngoài trang &amp; Prompt Injection)
        /// </summary>
        Task<(bool Success, string RawText, int WordCount, bool IsScannedOrEmpty, CvIntegrityAuditDto Integrity, string? ErrorMessage)> ExtractRawTextWithIntegrityFromPdfAsync(Stream pdfStream, string fileName);

        /// <summary>
        /// Sử dụng AI (ưu tiên Local Ollama Qwen 2.5 3B, fallback Gemini) phân tích văn bản thô thành DTO có cấu trúc
        /// </summary>
        Task<ParsedCvDto> ParseRawTextToStructuredCvAsync(string rawText);

        /// <summary>
        /// Ánh xạ DTO bóc tách sang chuỗi JsonContent đúng 100% định dạng của Vue CV Builder (App.vue)
        /// </summary>
        string MapToVueBuilderJson(ParsedCvDto dto, string targetTemplate = "NguyenYenNhi");
    }
}
