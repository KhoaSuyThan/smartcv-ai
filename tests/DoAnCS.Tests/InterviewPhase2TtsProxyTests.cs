using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Controllers;
using DoAnCS.Hubs;
using DoAnCS.Models.Dtos;
using DoAnCS.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace DoAnCS.Tests;

/// <summary>
/// Kiểm thử tự động cho PHẦN II (2C): Proxy Neural TTS 2 tầng `/Interview/SpeakQuestion`
/// giữ bảo mật `X-Internal-Api-Key` phía server và chuyển tiếp header `X-TTS-Engine` / `X-TTS-Voice`.
/// </summary>
public class InterviewPhase2TtsProxyTests
{
    private sealed class StubHubClients : IHubClients
    {
        private static readonly IClientProxy Proxy = new StubClientProxy();
        public IClientProxy All => Proxy;
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => Proxy;
        public IClientProxy Client(string connectionId) => Proxy;
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => Proxy;
        public IClientProxy Group(string groupName) => Proxy;
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => Proxy;
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => Proxy;
        public IClientProxy User(string userId) => Proxy;
        public IClientProxy Users(IReadOnlyList<string> userIds) => Proxy;
    }

    private sealed class StubClientProxy : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubGroupManager : IGroupManager
    {
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubUserSessionHubContext : IHubContext<UserSessionHub>
    {
        public IHubClients Clients { get; } = new StubHubClients();
        public IGroupManager Groups { get; } = new StubGroupManager();
    }

    [Fact]
    public async Task SpeakQuestion_TuChoiVanBanNganVaChuyenTiepAudioKemInternalKey()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        var config = TestHelpers.CreateConfiguration(new Dictionary<string, string?>
        {
            ["PythonAI:BaseUrl"] = "http://127.0.0.1:8000",
            ["PythonAI:InternalApiKey"] = "unit-test-secret-key"
        });
        var env = new FakeWebHostEnvironment();

        var fakeMp3 = new byte[512];
        fakeMp3[0] = (byte)'I';
        fakeMp3[1] = (byte)'D';
        fakeMp3[2] = (byte)'3';

        string? observedInternalKey = null;
        string? observedUri = null;
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            observedUri = req.RequestUri?.ToString();
            if (req.Headers.TryGetValues("X-Internal-Api-Key", out var vals))
                observedInternalKey = string.Join(",", vals);

            var resp = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(fakeMp3)
            };
            resp.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("audio/mpeg");
            resp.Headers.Add("X-TTS-Engine", "edge-neural");
            resp.Headers.Add("X-TTS-Voice", "vi-VN-HoaiMyNeural");
            return Task.FromResult(resp);
        });

        var services = new ServiceCollection();
        services.AddSingleton(config);
        services.AddSingleton<IHttpClientFactory>(new StubHttpClientFactory(handler));
        var sp = services.BuildServiceProvider();

        var ctrl = new InterviewController(
            db,
            new StubAiService(),
            new StubOllamaService(),
            new FillerWordAnalysisService(),
            new SpeechWpmService(Options.Create(new VoiceWpmOptions())),
            new EmotionDeliveryService(),
            new InterviewEmotionConfigService(config, env),
            new StubAiQuotaService(),
            new InterviewQuestionBankService(NullLogger<InterviewQuestionBankService>.Instance),
            new StubUserSessionHubContext(),
            new ResumeDataExtractor(),
            new StubCvParsingService(),
            env,
            config);

        TestHelpers.AttachUser(ctrl, userId: 77);
        ctrl.ControllerContext.HttpContext.RequestServices = sp;

        // 1. Văn bản quá ngắn phải trả 400 BadRequest
        var bad = await ctrl.SpeakQuestion(new InterviewController.SpeakQuestionRequestDto { Text = "A" }, CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(bad);

        // 2. Văn bản hợp lệ phải gọi /api/tts/speak kèm X-Internal-Api-Key và trả MP3 + header engine
        var ok = await ctrl.SpeakQuestion(new InterviewController.SpeakQuestionRequestDto
        {
            Text = "Hãy giải thích cách tối ưu chỉ mục SQL Server.",
            Gender = "female",
            Rate = "+15%"
        }, CancellationToken.None);

        var fileRes = Assert.IsType<FileContentResult>(ok);
        Assert.Equal("audio/mpeg", fileRes.ContentType);
        Assert.Equal(512, fileRes.FileContents.Length);
        Assert.Equal("http://127.0.0.1:8000/api/tts/speak", observedUri);
        Assert.Equal("unit-test-secret-key", observedInternalKey);
        Assert.Equal("edge-neural", ctrl.Response.Headers["X-TTS-Engine"].ToString());
        Assert.Equal("vi-VN-HoaiMyNeural", ctrl.Response.Headers["X-TTS-Voice"].ToString());
    }
}
