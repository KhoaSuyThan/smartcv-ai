using System;
using System.Collections.Generic;
using System.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Kết quả kiểm tra kết nối trực tiếp tới một nhà cung cấp AI (phục vụ nút Test Key trên Admin).
    /// </summary>
    public class AiConnectionTestResult
    {
        public bool Success { get; set; }
        public string Provider { get; set; } = string.Empty;
        public string ModelId { get; set; } = string.Empty;
        public long LatencyMs { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? ReplyPreview { get; set; }
    }

    /// <summary>
    /// Cặp định danh đã chuẩn hóa (Provider, ModelId) tách từ cấu hình lưu trong DB.
    /// </summary>
    public readonly record struct AiModelSelection(string Provider, string ModelId)
    {
        public string ToStorageValue() => $"{Provider}::{ModelId}";
    }

    /// <summary>
    /// Danh mục trung tâm quản lý các nhà cung cấp AI (Local Ollama + 5 hãng Cloud API)
    /// Đảm bảo đồng nhất 100% giữa tầng Backend (GeminiService) và giao diện Admin.
    /// </summary>
    public static class AiProviderCatalog
    {
        public const string Gemini = "gemini";
        public const string Groq = "groq";
        public const string DeepSeek = "deepseek";
        public const string Grok = "grok";
        public const string Claude = "claude";
        public const string Ollama = "ollama";

        private static readonly HashSet<string> ValidProviders = new(StringComparer.OrdinalIgnoreCase)
        {
            Gemini, Groq, DeepSeek, Grok, Claude, Ollama
        };

        /// <summary>
        /// Tập nhà cung cấp được phép sử dụng cho Tier FREE (nhóm $0 / Free Tier).
        /// </summary>
        private static readonly HashSet<string> FreeTierProviders = new(StringComparer.OrdinalIgnoreCase)
        {
            Ollama, Groq, Gemini
        };

        /// <summary>
        /// Danh sách model đã bị hãng tắt hoặc deprecated sắp tự chuyển hướng (2025-2026) cần tự nâng cấp sang bản kế nhiệm.
        /// </summary>
        private static readonly Dictionary<string, (string FreeReplacement, string ProReplacement)> RetiredModelFallbacks =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["gemini-2.0-flash"] = ("gemini::gemini-3.5-flash-lite", "gemini::gemini-3.8-flash"),
                ["gemini-2.0-flash-001"] = ("gemini::gemini-3.5-flash-lite", "gemini::gemini-3.8-flash"),
                ["gemini-2.5-flash"] = ("gemini::gemini-3.5-flash-lite", "gemini::gemini-3.8-flash"),
                ["gemini-2.5-pro"] = ("gemini::gemini-3.8-flash", "gemini::gemini-3.8-flash"),
                ["mixtral-8x7b-32768"] = ("groq::llama-3.3-70b-versatile", "groq::llama-3.3-70b-versatile")
            };

        /// <summary>
        /// Phân tách giá trị lưu trữ (hỗ trợ cả dạng mới "provider::model" và dạng cũ không tiền tố).
        /// </summary>
        public static AiModelSelection ParseModelSpec(string? rawValue, bool isPro = false)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return isPro
                    ? new AiModelSelection(Groq, "openai/gpt-oss-120b")
                    : new AiModelSelection(Groq, "openai/gpt-oss-20b");
            }

            string trimmed = rawValue.Trim();
            int sepIdx = trimmed.IndexOf("::", StringComparison.Ordinal);
            if (sepIdx > 0)
            {
                string prefix = trimmed[..sepIdx].Trim().ToLowerInvariant();
                string modelPart = trimmed[(sepIdx + 2)..].Trim();
                if (ValidProviders.Contains(prefix) && !string.IsNullOrEmpty(modelPart))
                {
                    return new AiModelSelection(prefix, modelPart);
                }
            }

            // Tương thích ngược với các chuỗi Model ID cũ không có tiền tố provider::
            string inferredProvider = InferProviderFromModelId(trimmed);
            return new AiModelSelection(inferredProvider, trimmed);
        }

        /// <summary>
        /// Suy luận nhà cung cấp từ tên Model ID khi dữ liệu cũ chưa có tiền tố "provider::".
        /// </summary>
        public static string InferProviderFromModelId(string modelId)
        {
            if (string.IsNullOrWhiteSpace(modelId)) return Gemini;
            string lower = modelId.Trim().ToLowerInvariant();

            if (lower.StartsWith("gemini-")) return Gemini;
            if (lower.StartsWith("deepseek-")) return DeepSeek;
            if (lower.StartsWith("grok-")) return Grok;
            if (lower.StartsWith("claude-")) return Claude;
            if (lower.StartsWith("llama-") || lower.StartsWith("mixtral-") || lower.StartsWith("openai/gpt-oss-")) return Groq;
            if (lower.Contains(':') || lower.StartsWith("qwen") || lower.StartsWith("smartcv-")) return Ollama;

            return Gemini;
        }

        /// <summary>
        /// Tự động chuyển đổi các Model ID đã bị hãng tắt sang bản thay thế an toàn.
        /// </summary>
        public static string NormalizeRetiredModel(string? rawValue, bool isPro)
        {
            var parsed = ParseModelSpec(rawValue, isPro);
            if (RetiredModelFallbacks.TryGetValue(parsed.ModelId, out var replacement))
            {
                return isPro ? replacement.ProReplacement : replacement.FreeReplacement;
            }
            return parsed.ToStorageValue();
        }

        /// <summary>
        /// Kiểm tra nhà cung cấp có được phép dùng trong Tier FREE ($0 / Miễn phí) hay không.
        /// </summary>
        public static bool IsAllowedForFreeTier(string? provider) =>
            !string.IsNullOrWhiteSpace(provider) && FreeTierProviders.Contains(provider.Trim());

        /// <summary>
        /// Chuẩn hóa model theo Tier: nâng cấp model retired và khóa cứng Tier FREE chỉ dùng nhóm miễn phí (Ollama, Groq, Gemini).
        /// </summary>
        public static string NormalizeForTier(string? rawValue, bool isPro)
        {
            string normalized = NormalizeRetiredModel(rawValue, isPro);
            var parsed = ParseModelSpec(normalized, isPro);

            // Model smartcv-ats-3b* dành riêng cố định cho ATS Vòng 3, không dùng cho luồng AI chung
            if (parsed.ModelId.StartsWith("smartcv-ats-3b", StringComparison.OrdinalIgnoreCase))
            {
                return $"{Ollama}::qwen2.5:3b";
            }

            if (!isPro)
            {
                if (!IsAllowedForFreeTier(parsed.Provider))
                {
                    return $"{Groq}::openai/gpt-oss-20b";
                }
            }
            return normalized;
        }

        /// <summary>
        /// Trả về tên hiển thị chuẩn hóa của nhà cung cấp (dùng cho log và thông báo lỗi).
        /// </summary>
        public static string GetDisplayName(string provider) => provider.ToLowerInvariant() switch
        {
            Gemini => "Google Gemini",
            Groq => "Groq",
            DeepSeek => "DeepSeek",
            Grok => "xAI Grok",
            Claude => "Anthropic Claude",
            Ollama => "Local Ollama",
            _ => provider
        };

        /// <summary>
        /// Trả về Model ID mặc định an toàn để ping kiểm tra API Key khi người dùng bấm nút Test Key.
        /// </summary>
        public static string GetDefaultTestModel(string provider) => provider.ToLowerInvariant() switch
        {
            Gemini => "gemini-3.5-flash-lite",
            Groq => "openai/gpt-oss-20b",
            DeepSeek => "deepseek-flash",
            Grok => "grok-4.3",
            Claude => "claude-haiku-5-5",
            Ollama => "qwen2.5:3b",
            _ => "openai/gpt-oss-20b"
        };

        /// <summary>
        /// Kiểm tra một nhà cung cấp có tuân theo chuẩn OpenAI Chat Completions (/chat/completions) hay không.
        /// </summary>
        public static bool IsOpenAiCompatible(string provider) =>
            provider.Equals(Groq, StringComparison.OrdinalIgnoreCase) ||
            provider.Equals(DeepSeek, StringComparison.OrdinalIgnoreCase) ||
            provider.Equals(Grok, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Trả về Endpoint chuẩn cho từng hãng theo chuẩn OpenAI-compatible.
        /// </summary>
        public static string GetOpenAiCompatibleEndpoint(string provider) => provider.ToLowerInvariant() switch
        {
            Groq => "https://api.groq.com/openai/v1/chat/completions",
            DeepSeek => "https://api.deepseek.com/v1/chat/completions",
            Grok => "https://api.x.ai/v1/chat/completions",
            _ => throw new ArgumentOutOfRangeException(nameof(provider), $"Không hỗ trợ OpenAI endpoint cho provider '{provider}'.")
        };

        /// <summary>
        /// Kiểm tra chuỗi provider có nằm trong danh sách hợp lệ không.
        /// </summary>
        public static bool IsValidProvider(string? provider) =>
            !string.IsNullOrWhiteSpace(provider) && ValidProviders.Contains(provider.Trim());
    }
}
