using System.Text.Json;
using DoAnCS.Controllers;
using DoAnCS.Hubs;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace DoAnCS.Tests;

public class InterviewFocusModeTests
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

    private sealed class StubUrlHelper : IUrlHelper
    {
        public ActionContext ActionContext { get; } = new();
        public string? Action(UrlActionContext actionContext) => $"/Interview/{actionContext.Action}";
        public string? Content(string? contentPath) => contentPath;
        public bool IsLocalUrl(string? url) => true;
        public string? Link(string? routeName, object? values) => "/";
        public string? RouteUrl(UrlRouteContext routeContext) => "/";
    }

    private static InterviewController CreateController(DoAnCS.Data.AppDbContext db, int userId)
    {
        var config = TestHelpers.CreateConfiguration();
        var env = new FakeWebHostEnvironment();
        var bankService = new InterviewQuestionBankService(NullLogger<InterviewQuestionBankService>.Instance);
        var filler = new FillerWordAnalysisService();
        var wpm = new SpeechWpmService(Options.Create(new VoiceWpmOptions()));
        var emotionConfig = new InterviewEmotionConfigService(config, env);
        var emotion = new EmotionDeliveryService();
        var extractor = new ResumeDataExtractor();
        var controller = new InterviewController(
            db,
            new StubAiService(),
            new StubOllamaService(),
            filler,
            wpm,
            emotion,
            emotionConfig,
            new StubAiQuotaService(),
            bankService,
            new StubUserSessionHubContext(),
            extractor,
            new StubCvParsingService(),
            env,
            config);
        TestHelpers.AttachUser(controller, userId);
        controller.Url = new StubUrlHelper();
        return controller;
    }

    private static (User user, Resume resume) SeedUserAndResume(DoAnCS.Data.AppDbContext db, int userId, int resumeId)
    {
        var user = new User { UserID = userId, FullName = $"User {userId}", Email = $"u{userId}@test.local", PasswordHash = "x", Role = "User" };
        var resume = new Resume { ResumeID = resumeId, UserID = userId, Title = "CV Test", JobTitle = "Backend Dev", JsonContent = "{}" };
        db.Users.Add(user);
        db.Resumes.Add(resume);
        return (user, resume);
    }

    [Fact]
    public async Task MarkStarted_ChotDeadlineMotLan_F5KhongCongThemGio()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        SeedUserAndResume(db, userId: 10, resumeId: 100);
        var session = new InterviewSession
        {
            SessionID = 500,
            UserID = 10,
            ResumeID = 100,
            InterviewType = 1,
            Status = 0,
            AiEvaluation = "TimeLimit:600|Diagnostic:{}"
        };
        db.InterviewSessions.Add(session);
        db.InterviewMessages.Add(new InterviewMessage { MessageID = 1, SessionID = 500, Role = "interviewer", Content = "Q1?" });
        await db.SaveChangesAsync();

        var controller = CreateController(db, userId: 10);

        var firstRes = Assert.IsType<OkObjectResult>(await controller.MarkStarted(500));
        using var firstDoc = JsonDocument.Parse(JsonSerializer.Serialize(firstRes.Value));
        Assert.False(firstDoc.RootElement.GetProperty("alreadyStarted").GetBoolean());
        string firstDeadline = firstDoc.RootElement.GetProperty("deadlineAt").GetString()!;

        // Gọi lại lần 2 (mô phỏng F5 sau 1 giây)
        await Task.Delay(50);
        var secondRes = Assert.IsType<OkObjectResult>(await controller.MarkStarted(500));
        using var secondDoc = JsonDocument.Parse(JsonSerializer.Serialize(secondRes.Value));
        Assert.True(secondDoc.RootElement.GetProperty("alreadyStarted").GetBoolean());
        string secondDeadline = secondDoc.RootElement.GetProperty("deadlineAt").GetString()!;

        Assert.Equal(firstDeadline, secondDeadline);
    }

    [Fact]
    public async Task MarkStarted_ChongIDOR_UserKhacBiTuChoi()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        SeedUserAndResume(db, userId: 1, resumeId: 11);
        SeedUserAndResume(db, userId: 2, resumeId: 22);
        db.InterviewSessions.Add(new InterviewSession
        {
            SessionID = 600,
            UserID = 1,
            ResumeID = 11,
            InterviewType = 3,
            Status = 0,
            AiEvaluation = "TimeLimit:900|Tags:js"
        });
        await db.SaveChangesAsync();

        var attackerCtrl = CreateController(db, userId: 2);
        var res = await attackerCtrl.MarkStarted(600);
        Assert.IsType<NotFoundObjectResult>(res);
    }

    [Fact]
    public async Task SubmitPracticeCode_LuuFocusTelemetryKhongTruDiem_VaGetLamSachMarker()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        SeedUserAndResume(db, userId: 30, resumeId: 300);
        var storedItem = new CodeChallengeStoredItem
        {
            Kind = "bughunt",
            BankId = "bh-test",
            Title = "Test Bug",
            Language = "javascript",
            Difficulty = "Dễ",
            BugHunt = new BugHuntBankItem
            {
                Id = "bh-test",
                Title = "Test Bug",
                Language = "javascript",
                Prompt = "Tìm lỗi",
                CodeLines = new List<string> { "const x = 1;", "return x;" },
                BugLine = 1,
                Options = new List<string> { "A", "B", "C", "D" },
                CorrectOptionIndex = 2,
                FixedCode = "let x = 1;",
                Explanation = "Giải thích"
            }
        };
        var startedAt = DateTime.Now.AddMinutes(-3);
        db.InterviewSessions.Add(new InterviewSession
        {
            SessionID = 700,
            UserID = 30,
            ResumeID = 300,
            InterviewType = 3,
            Status = 0,
            AiEvaluation = $"TimeLimit:900|StartedAt:{startedAt:O}|Deadline:{startedAt.AddSeconds(900):O}|Tags:js"
        });
        db.InterviewMessages.Add(new InterviewMessage
        {
            MessageID = 701,
            SessionID = 700,
            Role = "interviewer",
            Content = "Test Bug",
            ChoicesJson = JsonSerializer.Serialize(storedItem)
        });
        await db.SaveChangesAsync();

        var ctrl = CreateController(db, userId: 30);
        var submitReq = new SubmitPracticeCodeRequest
        {
            SessionId = 700,
            Answers = new List<CodeSubmissionItemDto>
            {
                new() { MessageId = 701, Kind = "bughunt", SelectedLine = 1, SelectedOptionIndex = 2 }
            },
            FocusTelemetry = new FocusTelemetryPayload
            {
                FullscreenExitCount = 4,
                TabSwitchCount = 5,
                WindowBlurCount = 2,
                TotalAwaySeconds = 45,
                EnteredFullscreen = true
            }
        };

        var submitRes = Assert.IsType<OkObjectResult>(await ctrl.SubmitPracticeCode(submitReq));
        using var submitDoc = JsonDocument.Parse(JsonSerializer.Serialize(submitRes.Value));
        // Dù rời tab/thoát FS nhiều lần, điểm vẫn phải giữ nguyên 100/100 (không trừ điểm)
        Assert.Equal(100, submitDoc.RootElement.GetProperty("overallScore").GetInt32());

        var getRes = Assert.IsType<ViewResult>(await ctrl.PracticeCode(700));
        var vm = Assert.IsType<PracticeCodeViewModel>(getRes.Model);
        Assert.Equal(100, vm.OverallScore);
        Assert.DoesNotContain("<!--SCV_FOCUS:", vm.AiEvaluation ?? string.Empty);
        Assert.NotNull(vm.FocusTelemetry);
        Assert.Equal(4, vm.FocusTelemetry!.FullscreenExitCount);
        Assert.Equal(5, vm.FocusTelemetry.TabSwitchCount);
        Assert.Equal(2, vm.FocusTelemetry.WindowBlurCount);
        Assert.Equal(45, vm.FocusTelemetry.TotalAwaySeconds);
        Assert.True(vm.FocusTelemetry.ActualDurationSeconds >= 170);
    }

    [Fact]
    public async Task SubmitPracticeCaseStudy_LuuFocusTelemetryKhongTruDiem_VaGetLamSachMarker()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        SeedUserAndResume(db, userId: 40, resumeId: 400);
        var scItem = new CaseStudyBankItem
        {
            Id = "cs-test",
            Title = "Case Test",
            Domain = "Backend",
            Difficulty = "Dễ",
            Context = "Bối cảnh",
            Constraints = new List<string> { "R1", "R2" },
            BestSummary = "Tổng kết",
            Steps = new List<CaseStudyStepItem>
            {
                new()
                {
                    Question = "Bước 1",
                    Options = new List<CaseStudyOptionItem>
                    {
                        new() { Text = "Opt0", Consequence = "C0", Scores = new CaseStudyOptionScore { Analysis = 100, Feasibility = 100, Risk = 100, Impact = 100 } },
                        new() { Text = "Opt1", Consequence = "C1", Scores = new CaseStudyOptionScore { Analysis = 50, Feasibility = 50, Risk = 50, Impact = 50 } }
                    }
                }
            }
        };
        var startedAt = DateTime.Now.AddMinutes(-2);
        db.InterviewSessions.Add(new InterviewSession
        {
            SessionID = 800,
            UserID = 40,
            ResumeID = 400,
            InterviewType = 4,
            Status = 0,
            AiEvaluation = $"TimeLimit:600|StartedAt:{startedAt:O}|Deadline:{startedAt.AddSeconds(600):O}|Tags:backend"
        });
        db.InterviewMessages.Add(new InterviewMessage
        {
            MessageID = 801,
            SessionID = 800,
            Role = "interviewer",
            Content = "Case Test",
            ChoicesJson = JsonSerializer.Serialize(scItem)
        });
        await db.SaveChangesAsync();

        var ctrl = CreateController(db, userId: 40);
        var submitReq = new SubmitPracticeCaseStudyRequest
        {
            SessionId = 800,
            Answers = new List<CaseStudyAnswerItemDto>
            {
                new() { MessageId = 801, SelectedOptions = new List<int> { 0 } }
            },
            FocusTelemetry = new FocusTelemetryPayload
            {
                FullscreenExitCount = 2,
                TabSwitchCount = 3,
                WindowBlurCount = 0,
                TotalAwaySeconds = 18,
                EnteredFullscreen = true
            }
        };

        var submitRes = Assert.IsType<OkObjectResult>(await ctrl.SubmitPracticeCaseStudy(submitReq));
        using var submitDoc = JsonDocument.Parse(JsonSerializer.Serialize(submitRes.Value));
        Assert.Equal(100, submitDoc.RootElement.GetProperty("overallScore").GetInt32());

        var getRes = Assert.IsType<ViewResult>(await ctrl.PracticeCaseStudy(800));
        var vm = Assert.IsType<PracticeCaseStudyViewModel>(getRes.Model);
        Assert.Equal(100, vm.OverallScore);
        Assert.DoesNotContain("<!--SCV_FOCUS:", vm.AiEvaluation ?? string.Empty);
        Assert.NotNull(vm.FocusTelemetry);
        Assert.Equal(2, vm.FocusTelemetry!.FullscreenExitCount);
        Assert.Equal(3, vm.FocusTelemetry.TabSwitchCount);
        Assert.Equal(18, vm.FocusTelemetry.TotalAwaySeconds);
    }
}
