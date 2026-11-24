namespace DoAnCS.Services;

public interface IAIService {
    Task<string> GenerateContent(string prompt, bool isPro = false, string? systemInstruction = null, double? temperature = null, bool responseJson = false);
    Task<float[]> GenerateEmbeddingAsync(string text);
    Task<List<float[]>> GenerateEmbeddingsAsync(List<string> texts);
    Task<AiConnectionTestResult> TestProviderConnectionAsync(string provider, string? rawApiKey = null, string? modelId = null) =>
        Task.FromResult(new AiConnectionTestResult { Success = false, Provider = provider, Message = "Chức năng kiểm tra kết nối chưa được triển khai." });
}