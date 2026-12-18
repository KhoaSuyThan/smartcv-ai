using System.Net;
using DoAnCS.Models;
using DoAnCS.Services;
using Xunit;

namespace DoAnCS.Tests;

/// <summary>
/// Kiểm chứng định tuyến Multi-Provider AI (GeminiService) kết hợp OllamaConcurrencyGate:
/// - Local Ollama thành công khi còn slot.
/// - Khi Ollama bận (hết slot SemaphoreSlim) + EnableCloudFallback=true -> che PII & tự chuyển sang Groq.
/// - Khi Ollama bận + EnableCloudFallback=false -> báo lỗi rõ, không gọi Groq.
/// </summary>
public class AiRoutingTests
{
    [Fact]
    public async Task GenerateContentWithMetadataAsync_WhenOllamaSlotExhausted_FallsBackToGroqWithPiiRedaction()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.GeminiConfigs.Add(new GeminiConfig
        {
            Id = 1,
            ModelName = "ollama::qwen2.5:3b",
            GroqApiKey = "gsk_test_groq_key",
            EnableCloudFallback = true,
            Temperature = 0.2,
            MaxOutputTokens = 512
        });
        await db.SaveChangesAsync();

        var handler = new StubHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsoluteUri.Contains("api.groq.com"))
            {
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(
                    HttpStatusCode.OK,
                    "{\"choices\":[{\"message\":{\"content\":\"Phản hồi từ Groq dự phòng\"}}]}"));
            }
            return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.ServiceUnavailable, "{\"error\":\"busy\"}"));
        });

        // Tạo gate max=1 và chiếm sẵn 1 slot để mô phỏng Ollama Local đang quá tải
        using var busyGate = new OllamaConcurrencyGate(maxConcurrentRequests: 1, queueWaitTimeout: TimeSpan.FromMilliseconds(40));
        using var occupiedSlot = await busyGate.TryAcquireAsync();
        Assert.NotNull(occupiedSlot);

        var service = new GeminiService(
            db,
            new StubHttpClientFactory(handler),
            new PassthroughEncryptionService(),
            TestHelpers.CreateConfiguration(),
            busyGate);

        var res = await service.GenerateContentWithMetadataAsync(
            prompt: "Ứng viên có email secret.user@gmail.com và SĐT 0912345678, kinh nghiệm C# ASP.NET Core.",
            isPro: false);

        Assert.False(res.IsError);
        Assert.Equal("Phản hồi từ Groq dự phòng", res.Content);
        Assert.Equal(AiProviderCatalog.Groq, res.Provider);
        Assert.Contains("Dự phòng Ollama", res.ProviderLabel);

        // Xác minh không hề gửi request thừa sang Ollama và PII đã được che trước khi gửi sang Groq
        Assert.DoesNotContain(handler.Requests, r => r.RequestUri!.AbsoluteUri.Contains("11434"));
        Assert.Single(handler.Requests);
        Assert.DoesNotContain("secret.user@gmail.com", handler.RequestBodies[0]);
        Assert.DoesNotContain("0912345678", handler.RequestBodies[0]);
    }

    [Fact]
    public async Task GenerateContentWithMetadataAsync_WhenOllamaBusyAndFallbackDisabled_ReturnsClearErrorWithoutCallingGroq()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.GeminiConfigs.Add(new GeminiConfig
        {
            Id = 1,
            ModelName = "ollama::qwen2.5:3b",
            GroqApiKey = "gsk_test_groq_key",
            EnableCloudFallback = false,
            Temperature = 0.2,
            MaxOutputTokens = 512
        });
        await db.SaveChangesAsync();

        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, "{}")));

        using var busyGate = new OllamaConcurrencyGate(maxConcurrentRequests: 1, queueWaitTimeout: TimeSpan.FromMilliseconds(40));
        using var occupiedSlot = await busyGate.TryAcquireAsync();

        var service = new GeminiService(
            db,
            new StubHttpClientFactory(handler),
            new PassthroughEncryptionService(),
            TestHelpers.CreateConfiguration(),
            busyGate);

        var res = await service.GenerateContentWithMetadataAsync("Kiểm thử khi tắt fallback", isPro: false);

        Assert.True(res.IsError);
        Assert.Contains("đang bận", res.Content, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(handler.Requests); // Tuyệt đối không gọi Groq khi công tắc đang tắt
    }
}
