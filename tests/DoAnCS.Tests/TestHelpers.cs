using System.Net;
using System.Security.Claims;
using System.Text;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;

namespace DoAnCS.Tests;

internal static class TestHelpers
{
    public static AppDbContext CreateInMemoryDb(string? dbName = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString("N"))
            .Options;
        return new AppDbContext(options);
    }

    public static IConfiguration CreateConfiguration(Dictionary<string, string?>? overrides = null)
    {
        var defaults = new Dictionary<string, string?>
        {
            ["CanvasStudio:Enabled"] = "true",
            ["CanvasStudio:AccessMode"] = "Public",
            ["Ollama:Enabled"] = "true",
            ["Ollama:BaseUrl"] = "http://127.0.0.1:11434",
            ["Ollama:MaxConcurrentRequests"] = "2",
            ["Ollama:QueueWaitTimeoutSeconds"] = "6",
            ["Groq:ApiKey"] = "gsk_test_key_1234567890",
            ["Groq:FallbackFreeModel"] = "openai/gpt-oss-20b",
            ["Groq:FallbackProModel"] = "openai/gpt-oss-120b"
        };
        if (overrides != null)
        {
            foreach (var kv in overrides) defaults[kv.Key] = kv.Value;
        }
        return new ConfigurationBuilder().AddInMemoryCollection(defaults).Build();
    }

    public static ClaimsPrincipal BuildUserPrincipal(int userId, string role = "User", bool isPro = false)
    {
        var claims = new List<Claim>
        {
            new("UserID", userId.ToString()),
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Name, $"User {userId}"),
            new(ClaimTypes.Email, $"user{userId}@smartcv.test"),
            new(ClaimTypes.Role, role),
            new("IsPro", isPro.ToString())
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    public static void AttachUser(Controller controller, int userId, string role = "User", bool isPro = false)
    {
        var httpContext = new DefaultHttpContext { User = BuildUserPrincipal(userId, role, isPro) };
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new InMemoryTempDataProvider());
    }

    public static void AttachUser(ControllerBase controller, int userId, string role = "User", bool isPro = false)
    {
        var httpContext = new DefaultHttpContext { User = BuildUserPrincipal(userId, role, isPro) };
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
    }
}

internal sealed class InMemoryTempDataProvider : ITempDataProvider
{
    private IDictionary<string, object> _store = new Dictionary<string, object>();
    public IDictionary<string, object> LoadTempData(HttpContext context) => _store;
    public void SaveTempData(HttpContext context, IDictionary<string, object> values) => _store = new Dictionary<string, object>(values);
}

internal sealed class FakeWebHostEnvironment : IWebHostEnvironment
{
    public string ApplicationName { get; set; } = "DoAnCS";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; } = Path.GetTempPath();
    public string EnvironmentName { get; set; } = "Development";
    public string ContentRootPath { get; set; } = Path.GetTempPath();
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

    public List<HttpRequestMessage> Requests { get; } = new();
    public List<string> RequestBodies { get; } = new();

    public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
    {
        _handler = handler;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        string body = request.Content != null ? await request.Content.ReadAsStringAsync(cancellationToken) : string.Empty;
        RequestBodies.Add(body);
        return await _handler(request, cancellationToken);
    }

    public static HttpResponseMessage JsonResponse(HttpStatusCode status, string json)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}

internal sealed class StubHttpClientFactory : IHttpClientFactory
{
    private readonly HttpMessageHandler _handler;
    public StubHttpClientFactory(HttpMessageHandler? handler = null)
    {
        _handler = handler ?? new StubHttpMessageHandler((_, _) => Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, "{}")));
    }
    public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
}

internal sealed class PassthroughEncryptionService : IEncryptionService
{
    public string Encrypt(string plainText) => plainText ?? string.Empty;
    public string Decrypt(string cipherText) => cipherText ?? string.Empty;
}

internal sealed class StubAiQuotaService : IAiQuotaService
{
    public Task<AiQuotaCheckResult> CheckQuotaAsync(int userId, ClaimsPrincipal? user = null)
        => Task.FromResult(new AiQuotaCheckResult { Allowed = true, IsPro = false, DailyLimit = 50, UsedToday = 0 });

    public Task RecordUsageAsync(int userId, string requestType, string inputText, string outputText, int usedTokens, string apiProvider)
        => Task.CompletedTask;
}

internal sealed class StubCvParsingService : ICvParsingService
{
    public Task<(bool Success, string RawText, int WordCount, bool IsScannedOrEmpty, string? ErrorMessage)> ExtractRawTextFromPdfAsync(Stream pdfStream, string fileName)
        => Task.FromResult<(bool, string, int, bool, string?)>((true, string.Empty, 0, false, null));

    public Task<(bool Success, string RawText, int WordCount, bool IsScannedOrEmpty, CvIntegrityAuditDto Integrity, string? ErrorMessage)> ExtractRawTextWithIntegrityFromPdfAsync(Stream pdfStream, string fileName)
        => Task.FromResult<(bool, string, int, bool, CvIntegrityAuditDto, string?)>((true, string.Empty, 0, false, new CvIntegrityAuditDto(), null));

    public Task<DoAnCS.Models.Dtos.ParsedCvDto> ParseRawTextToStructuredCvAsync(string rawText)
        => Task.FromResult(new DoAnCS.Models.Dtos.ParsedCvDto());

    public string MapToVueBuilderJson(DoAnCS.Models.Dtos.ParsedCvDto dto, string targetTemplate = "NguyenYenNhi")
        => "{}";
}

internal sealed class StubPublicShareAccessService : IPublicShareAccessService
{
    public string NormalizeSlug(string? input) => (input ?? string.Empty).Trim().ToLowerInvariant();
    public (bool IsValid, string NormalizedSlug, string? ErrorMessage) ValidateCustomSlug(string? rawSlug) => (true, NormalizeSlug(rawSlug), null);
    public Task<string> GenerateUniqueSlugAsync(string? baseName, int? excludeResumeId = null) => Task.FromResult($"cv-{excludeResumeId ?? 1}");
    public (bool IsValid, string? ErrorMessage) ValidatePasscodeFormat(string? passcode) => (true, null);
    public string HashPasscode(string passcode) => passcode;
    public bool VerifyPasscodeHash(string passcode, string hash) => passcode == hash;
    public Task<PublicShareAccessDecision> EvaluateAccessAsync(HttpContext httpContext, Resume? resume, bool allowAppliedRecruiter = false)
        => Task.FromResult(new PublicShareAccessDecision { Allowed = true, IsOwnerOrAdmin = true });
    public bool HasValidPasscodeGrant(HttpContext httpContext, Resume resume) => true;
    public void IssuePasscodeGrantCookie(HttpContext httpContext, Resume resume) { }
    public PasscodeVerificationResult VerifyPasscodeWithRateLimit(HttpContext httpContext, Resume resume, string? passcode)
        => new() { Success = true };
    public string GetRobotsDirective(Resume? resume, bool isGateOrError = false) => "noindex, nofollow";
    public void ApplyRobotsAndCacheHeaders(HttpContext httpContext, string robotsDirective, bool noStore = false) { }
}

internal sealed class StubCvViewAnalyticsService : ICvViewAnalyticsService
{
    public Task<DoAnCS.Models.Dtos.CvViewRecordOutcome> RecordViewAsync(HttpContext httpContext, Resume? resume, string sourceChannel, CancellationToken ct = default)
        => Task.FromResult(new DoAnCS.Models.Dtos.CvViewRecordOutcome());

    public Task<DoAnCS.Models.Dtos.CvAnalyticsSummaryResponse> GetOwnerAnalyticsAsync(int ownerUserId, int? resumeId, int rangeDays, CancellationToken ct = default)
        => Task.FromResult(new DoAnCS.Models.Dtos.CvAnalyticsSummaryResponse());

    public Task<(bool Success, string Message, bool AllowViewAnalytics, bool AllowRegionAggregation)> UpdatePrivacyPreferencesAsync(
        int ownerUserId, int resumeId, bool allowViewAnalytics, bool allowRegionAggregation, CancellationToken ct = default)
        => Task.FromResult((true, "OK", allowViewAnalytics, allowRegionAggregation));

    public Task<(bool Success, string Message)> ClearResumeAnalyticsAsync(int ownerUserId, int resumeId, CancellationToken ct = default)
        => Task.FromResult((true, "OK"));

    public Task<(int DeletedDedupKeys, int DeletedDailyStats)> CleanupExpiredDataAsync(CancellationToken ct = default)
        => Task.FromResult((0, 0));
}

internal sealed class StubOllamaService : IOllamaService
{
    public Task<bool> IsAvailableAsync() => Task.FromResult(false);
    public Task<string?> GetActiveModelAsync() => Task.FromResult<string?>(null);
    public Task<List<string>> GetInstalledModelsAsync() => Task.FromResult(new List<string>());
    public Task<List<string>> GetLoadedModelsAsync() => Task.FromResult(new List<string>());
    public Task<string> GenerateJsonAsync(string prompt, string? systemInstruction = null, double temperature = 0.15, int timeoutSeconds = 45) => Task.FromResult("{}");
    public Task<OllamaGenerationResult> GenerateJsonWithPreferredModelAsync(IEnumerable<string> preferredModels, string prompt, string? systemInstruction = null, double temperature = 0.1, int timeoutSeconds = 90)
        => Task.FromResult(new OllamaGenerationResult { RawResponse = "{}", ModelUsed = "stub" });
    public Task<string> GenerateTextAsync(string prompt, string? systemInstruction = null, double temperature = 0.7, int timeoutSeconds = 45) => Task.FromResult("ok");
    public Task<string> GenerateCoverLetterAsync(string resumeContext, string jobDescription, string tone, string? targetJobTitle = null, string? companyName = null, string? candidateName = null, string? recipientName = null)
        => Task.FromResult("Kính gửi Ban tuyển dụng,");
    public Task PreloadModelAsync(string keepAlive = "5m", string? preferredModel = null) => Task.CompletedTask;
    public Task UnloadModelAsync() => Task.CompletedTask;
}

internal sealed class StubAiService : IAIService
{
    public Task<AiModelSelection> GetActiveModelSelectionAsync(bool isPro = false)
        => Task.FromResult(new AiModelSelection(AiProviderCatalog.Ollama, "qwen2.5:3b"));

    public Task<bool> IsCloudFallbackEnabledAsync() => Task.FromResult(true);

    public Task<string> GenerateContent(string prompt, bool isPro = false, string? systemInstruction = null, double? temperature = null, bool responseJson = false)
        => Task.FromResult("Nội dung AI mẫu");

    public Task<AiGenerationMetadataResult> GenerateContentWithMetadataAsync(
        string prompt,
        bool isPro = false,
        string? systemInstruction = null,
        double? temperature = null,
        bool responseJson = false,
        bool preferGroqFallback = false,
        bool? allowCloudFallbackOverride = null)
        => Task.FromResult(new AiGenerationMetadataResult { Content = "Nội dung AI mẫu", IsError = false, Provider = "Stub", ModelId = "stub", ProviderLabel = "Stub" });

    public Task<SpeechTranscriptionResult> TranscribeAudioWithGroqAsync(
        Stream audioStream,
        string fileName,
        string language = "vi",
        string? prompt = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new SpeechTranscriptionResult { Success = true, Transcript = "ok" });

    public Task<float[]> GenerateEmbeddingAsync(string text) => Task.FromResult(Array.Empty<float>());
    public Task<List<float[]>> GenerateEmbeddingsAsync(List<string> texts) => Task.FromResult(new List<float[]>());
}
