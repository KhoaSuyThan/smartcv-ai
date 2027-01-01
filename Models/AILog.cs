using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    public class AILog
    {
        [Key]
        public int LogID { get; set; }
        public int? UserID { get; set; }
        public User? User { get; set; }

        public string RequestType { get; set; } = string.Empty;
        public string InputText { get; set; } = string.Empty;
        public string OutputText { get; set; } = string.Empty;
        public int UsedTokens { get; set; }
        public string? ApiProvider { get; set; } // "Gemini", "Groq", "Ollama", "DeepSeek", "Grok", "Claude"
        [MaxLength(120)]
        public string? ModelName { get; set; }
        public int? PromptTokens { get; set; }
        public int? CompletionTokens { get; set; }
        public int? LatencyMs { get; set; }
        [Column(TypeName = "decimal(10, 6)")]
        public decimal? EstimatedCostUsd { get; set; }
        public bool IsSuccess { get; set; } = true;
        [MaxLength(500)]
        public string? ErrorMessage { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}