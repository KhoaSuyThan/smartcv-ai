using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DoAnCS.Services
{
    /// <summary>
    /// Ảnh chụp thông số token, độ trễ và chi phí USD thật của lượt gọi LLM gần nhất trong ngữ cảnh async hiện tại.
    /// </summary>
    public sealed record LlmUsageSnapshot(
        string Provider,
        string ModelName,
        int PromptTokens,
        int CompletionTokens,
        int TotalTokens,
        int LatencyMs,
        decimal EstimatedCostUsd,
        bool IsSuccess = true,
        string? ErrorMessage = null);

    /// <summary>
    /// Bộ lưu trữ telemetry bất đồng bộ (AsyncLocal) ánh xạ từ HybridLlmService của hutech-it-open-day.
    /// Giúp tách biệt hoàn toàn số liệu token giữa các request đồng thời mà không thay đổi chữ ký hàm AI cũ.
    /// </summary>
    public static class LlmTelemetryContext
    {
        public const string DefaultFallbackOrderCsv = "ollama,groq,gemini,deepseek,grok,claude";

        private static readonly string[] AllProvidersOrdered =
        {
            AiProviderCatalog.Ollama,
            AiProviderCatalog.Groq,
            AiProviderCatalog.Gemini,
            AiProviderCatalog.DeepSeek,
            AiProviderCatalog.Grok,
            AiProviderCatalog.Claude
        };

        private static readonly AsyncLocal<LlmUsageSnapshot?> LastUsageSlot = new();

        /// <summary>
        /// Ghi nhận snapshot token/chi phí thật của lượt gọi AI hiện tại.
        /// </summary>
        public static void RecordUsage(
            string provider,
            string modelName,
            int promptTokens,
            int completionTokens,
            int latencyMs = 0,
            bool isSuccess = true,
            string? errorMessage = null)
        {
            string safeProvider = string.IsNullOrWhiteSpace(provider) ? "unknown" : provider.Trim();
            string safeModel = string.IsNullOrWhiteSpace(modelName) ? "unknown" : modelName.Trim();
            int p = Math.Max(0, promptTokens);
            int c = Math.Max(0, completionTokens);
            int total = p + c;
            int lat = Math.Max(0, latencyMs);
            decimal cost = EstimateCostUsd(safeProvider, safeModel, p, c);
            string? safeErr = string.IsNullOrWhiteSpace(errorMessage)
                ? null
                : (errorMessage.Length > 500 ? errorMessage[..500] : errorMessage);

            LastUsageSlot.Value = new LlmUsageSnapshot(safeProvider, safeModel, p, c, total, lat, cost, isSuccess, safeErr);
        }

        /// <summary>
        /// Lấy và xóa snapshot gần nhất khỏi ngữ cảnh async hiện tại.
        /// </summary>
        public static LlmUsageSnapshot? TakeLastUsage()
        {
            var snap = LastUsageSlot.Value;
            LastUsageSlot.Value = null;
            return snap;
        }

        /// <summary>
        /// Đọc snapshot gần nhất mà không xóa.
        /// </summary>
        public static LlmUsageSnapshot? PeekLastUsage() => LastUsageSlot.Value;

        /// <summary>
        /// Xóa snapshot cũ trước khi bắt đầu một tác vụ AI mới.
        /// </summary>
        public static void Clear() => LastUsageSlot.Value = null;

        /// <summary>
        /// Ước tính chi phí USD tham khảo trên 1 triệu token (Ollama local luôn bằng 0).
        /// </summary>
        public static decimal EstimateCostUsd(string provider, string modelName, int promptTokens, int completionTokens)
        {
            string prov = (provider ?? string.Empty).Trim().ToLowerInvariant();
            string model = (modelName ?? string.Empty).Trim().ToLowerInvariant();

            if (prov.StartsWith("ollama") || prov.Contains("local minilm") || prov.Contains("onnx"))
                return 0m;

            decimal inPerM = 0m;
            decimal outPerM = 0m;

            if (prov.StartsWith("deepseek"))
            {
                bool isHeavy = model.Contains("reasoner") || model.Contains("r1") || model.Contains("pro");
                inPerM = isHeavy ? 0.55m : 0.27m;
                outPerM = isHeavy ? 2.19m : 1.10m;
            }
            else if (prov.StartsWith("groq"))
            {
                bool isLarge = model.Contains("70b") || model.Contains("120b");
                inPerM = isLarge ? 0.59m : 0.08m;
                outPerM = isLarge ? 0.79m : 0.10m;
            }
            else if (prov.StartsWith("gemini") || prov.Contains("google"))
            {
                inPerM = 0.10m;
                outPerM = 0.40m;
            }
            else if (prov.StartsWith("grok") || prov.Contains("xai"))
            {
                inPerM = 0.30m;
                outPerM = 0.50m;
            }
            else if (prov.StartsWith("claude") || prov.Contains("anthropic"))
            {
                if (model.Contains("opus"))
                {
                    inPerM = 15.00m;
                    outPerM = 75.00m;
                }
                else if (model.Contains("sonnet"))
                {
                    inPerM = 3.00m;
                    outPerM = 15.00m;
                }
                else
                {
                    inPerM = 0.80m;
                    outPerM = 4.00m;
                }
            }

            return Math.Round((Math.Max(0, promptTokens) * inPerM + Math.Max(0, completionTokens) * outPerM) / 1_000_000m, 6);
        }

        /// <summary>
        /// Chuẩn hóa chuỗi thứ tự ưu tiên dự phòng từ form/DB thành CSV gồm đủ 6 hãng hợp lệ, không trùng lặp.
        /// </summary>
        public static string NormalizeFallbackOrderCsv(string? raw)
        {
            var list = ParseNormalizedAllProviders(raw);
            return string.Join(',', list);
        }

        /// <summary>
        /// Trả về danh sách thứ tự ưu tiên dự phòng theo đúng Tier:
        /// - Tier FREE: khóa cứng chỉ giữ nhóm miễn phí (ollama, groq, gemini).
        /// - Tier PRO: đủ cả 6 hãng theo đúng thứ tự Admin kéo-thả.
        /// </summary>
        public static IReadOnlyList<string> ParseFallbackOrder(string? raw, bool isPro)
        {
            var all = ParseNormalizedAllProviders(raw);
            if (isPro)
                return all;

            return all.Where(p => AiProviderCatalog.IsAllowedForFreeTier(p)).ToList();
        }

        private static List<string> ParseNormalizedAllProviders(string? raw)
        {
            var result = new List<string>(AllProvidersOrdered.Length);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                // Hỗ trợ cả JSON array ("[\"ollama\",\"groq\"]") lẫn CSV ("ollama,groq")
                string cleaned = raw.Trim().Trim('[', ']');
                foreach (var part in cleaned.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    string p = part.Trim('"', '\'', ' ').ToLowerInvariant();
                    if (AiProviderCatalog.IsValidProvider(p) && !result.Contains(p))
                    {
                        result.Add(p);
                    }
                }
            }

            foreach (var d in AllProvidersOrdered)
            {
                if (!result.Contains(d))
                {
                    result.Add(d);
                }
            }

            return result;
        }
    }
}
