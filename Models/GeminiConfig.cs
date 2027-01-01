using System.ComponentModel.DataAnnotations;

namespace DoAnCS.Models
{
    public class GeminiConfig
    {
        [Key]
        public int Id { get; set; } = 1; // Chỉ dùng 1 bản ghi duy nhất

        // 1. Core Settings (Free & Multi-Provider API Keys - mã hóa AES)
        public string? ApiKey { get; set; }
        public string? GroqApiKey { get; set; }
        public string? DeepSeekApiKey { get; set; }
        public string? GrokApiKey { get; set; }
        public string? ClaudeApiKey { get; set; }
        public string? GitHubApiKey { get; set; }   // GitHub Personal Access Token (mã hóa AES, nâng giới hạn lên 5.000 req/giờ)
        public string? ChatbotApiKey { get; set; }  // Key riêng cho Chatbox AI (tách quota)
        public string? ModelName { get; set; } = "gemini::gemini-3.5-flash-lite";
        public double Temperature { get; set; } = 0.7;
        public int MaxOutputTokens { get; set; } = 2048;

        // 1.1 Core Settings (Pro)
        public string? ProModelName { get; set; } = "gemini::gemini-3.8-flash";
        public double ProTemperature { get; set; } = 0.9;
        public int ProMaxOutputTokens { get; set; } = 4096;

        // 1.2 Fallback Routing Policy
        /// <summary>Khi chọn Local Ollama mà dịch vụ bận/lỗi, tự động che PII và chuyển sang Groq API (mặc định: true)</summary>
        public bool EnableCloudFallback { get; set; } = true;

        /// <summary>Thứ tự ưu tiên dự phòng giữa các nhà cung cấp AI (CSV lowercase, do Admin kéo-thả)</summary>
        public string? FallbackOrderJson { get; set; } = "ollama,groq,gemini,deepseek,grok,claude";

        // 2. Prompt Management
        public string? SystemInstruction { get; set; }
        public string? ChatbotSystemInstruction { get; set; }
        public string? SkillTemplate { get; set; }
        public string? SummaryTemplate { get; set; }
        public string? GrammarTemplate { get; set; }

        // 3. Quota & Limits
        public int UserRateLimit { get; set; } = 10;
        public int ProUserRateLimit { get; set; } = 50; 
        public long TotalTokensUsed { get; set; } = 0; // Cộng dồn để tính tiền

        // 4. Smart Match Settings
        /// <summary>Số ứng viên tối đa đưa vào phân tích ATS sau bước lọc Vector (mặc định: 10)</summary>
        public int TopCandidatesCount { get; set; } = 10;
    }
}