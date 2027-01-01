using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Models.Dtos;

namespace DoAnCS.Services;

/// <summary>
/// Kết quả sinh văn bản từ Cloud/Hybrid AI kèm nhãn nhà cung cấp & thời gian suy luận thực tế.
/// </summary>
public class AiGenerationMetadataResult
{
    public string Content { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string ModelId { get; set; } = string.Empty;
    public string ProviderLabel { get; set; } = string.Empty;
    public long LatencyMs { get; set; }
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public bool IsError { get; set; }
}

/// <summary>
/// Kết quả chuyển giọng nói thành văn bản từ Groq Whisper (whisper-large-v3-turbo).
/// </summary>
public class SpeechTranscriptionResult
{
    public bool Success { get; set; }
    public string Transcript { get; set; } = string.Empty;
    public double DurationSeconds { get; set; }
    public double LatencySeconds { get; set; }
    public string Provider { get; set; } = "Groq Whisper";
    public string ModelUsed { get; set; } = "whisper-large-v3-turbo";
    public string? ErrorMessage { get; set; }
    public List<SpeechTimingSegmentDto> Segments { get; set; } = new();
    public List<SpeechWordTimingDto> Words { get; set; } = new();
}

public interface IAIService {
    /// <summary>Đọc cặp (Provider, ModelId) hiện hành mà Admin đã cấu hình cho Tier Free hoặc Pro.</summary>
    Task<AiModelSelection> GetActiveModelSelectionAsync(bool isPro = false);

    /// <summary>Kiểm tra trạng thái công tắc tổng "Dự phòng Cloud AI (Groq)" trên trang cấu hình Admin.</summary>
    Task<bool> IsCloudFallbackEnabledAsync();

    Task<string> GenerateContent(string prompt, bool isPro = false, string? systemInstruction = null, double? temperature = null, bool responseJson = false);
    Task<AiGenerationMetadataResult> GenerateContentWithMetadataAsync(
        string prompt,
        bool isPro = false,
        string? systemInstruction = null,
        double? temperature = null,
        bool responseJson = false,
        bool preferGroqFallback = false,
        bool? allowCloudFallbackOverride = null);
    Task<SpeechTranscriptionResult> TranscribeAudioWithGroqAsync(
        Stream audioStream,
        string fileName,
        string language = "vi",
        string? prompt = null,
        CancellationToken cancellationToken = default);
    Task<float[]> GenerateEmbeddingAsync(string text);
    Task<List<float[]>> GenerateEmbeddingsAsync(List<string> texts);
    Task<AiConnectionTestResult> TestProviderConnectionAsync(string provider, string? rawApiKey = null, string? modelId = null) =>
        Task.FromResult(new AiConnectionTestResult { Success = false, Provider = provider, Message = "Chức năng kiểm tra kết nối chưa được triển khai." });
}