using System.Collections.Generic;
using System.Threading.Tasks;

namespace DoAnCS.Services
{
    /// <summary>
    /// Kết quả suy luận kèm telemetry thực đo từ Ollama Local AI
    /// </summary>
    public class OllamaGenerationResult
    {
        public string RawResponse { get; set; } = string.Empty;
        public string ModelUsed { get; set; } = string.Empty;
        public long LatencyMs { get; set; }
        public int PromptTokens { get; set; }
        public int CompletionTokens { get; set; }
    }

    /// <summary>
    /// Giao thức giao tiếp với Local AI Inference Engine (Ollama REST API)
    /// </summary>
    public interface IOllamaService
    {
        /// <summary>Kiểm tra xem dịch vụ Ollama cục bộ có đang lắng nghe tại localhost:11434 không</summary>
        Task<bool> IsAvailableAsync();

        /// <summary>Lấy danh sách tất cả mô hình đã cài đặt trong Ollama cục bộ</summary>
        Task<List<string>> GetInstalledModelsAsync();

        /// <summary>Lấy danh sách mô hình đang nạp sẵn trong RAM/VRAM (GET /api/ps)</summary>
        Task<List<string>> GetLoadedModelsAsync();

        /// <summary>Lấy tên mô hình khả dụng tốt nhất theo thứ tự ưu tiên (qwen2.5:3b > qwen2.5:1.5b > qwen2.5-coder:7b)</summary>
        Task<string?> GetActiveModelAsync();

        /// <summary>Sinh phản hồi ép chuẩn JSON từ Local LLM</summary>
        Task<string> GenerateJsonAsync(string prompt, string? systemInstruction = null, double temperature = 0.15, int timeoutSeconds = 45);

        /// <summary>Sinh phản hồi JSON ưu tiên danh sách mô hình chỉ định (ví dụ smartcv-ats-3b QLoRA -> fallback qwen2.5:3b)</summary>
        Task<OllamaGenerationResult> GenerateJsonWithPreferredModelAsync(
            IEnumerable<string> preferredModels,
            string prompt,
            string? systemInstruction = null,
            double temperature = 0.1,
            int timeoutSeconds = 90);

        /// <summary>Sinh văn bản tự do thông thường</summary>
        Task<string> GenerateTextAsync(string prompt, string? systemInstruction = null, double temperature = 0.7, int timeoutSeconds = 45);

        /// <summary>Sinh thư xin việc Cover Letter chuẩn mực theo CV, JD và phong cách giọng văn</summary>
        Task<string> GenerateCoverLetterAsync(string resumeContext, string jobDescription, string tone, string? targetJobTitle = null, string? companyName = null, string? candidateName = null, string? recipientName = null);

        /// <summary>Preload trước mô hình vào GPU VRAM ngay khi người dùng vào phòng phỏng vấn</summary>
        Task PreloadModelAsync(string keepAlive = "5m", string? preferredModel = null);

        /// <summary>Giải phóng mô hình khỏi GPU VRAM ngay lập tức khi hoàn thành hoặc thoát phòng</summary>
        Task UnloadModelAsync();
    }
}
