using System.Text.Json;
using DoAnCS.Controllers;
using DoAnCS.Hubs;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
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

    [Fact]
    public void GradeCodeChallenge_SqlCoBoDuLieuAn_ChamDungTyLeVaTuongThichNguoc()
    {
        var svc = new InterviewQuestionBankService(NullLogger<InterviewQuestionBankService>.Instance);

        var sqlWithHidden = new CodeChallengeStoredItem
        {
            Kind = "code_sql",
            CodeSql = new CodeSqlBankItem
            {
                StarterSql = "SELECT 1;",
                SetupSql = "CREATE TABLE t(a INT);",
                HiddenSetupSql = "CREATE TABLE t(a INT); INSERT INTO t VALUES (2);",
                HiddenExpectedRows = new List<List<JsonElement>>()
            }
        };

        // Client cố gửi TotalTests = 1 nhưng server có HiddenSetupSql -> vẫn chấm trên mẫu số 2
        var (partialScore, partialFeedback) = svc.GradeCodeChallenge(sqlWithHidden, new CodeSubmissionItemDto
        {
            Kind = "code_sql",
            SubmittedCode = "SELECT a FROM t;",
            PassedTests = 1,
            TotalTests = 1
        });
        Assert.Equal(50, partialScore);
        Assert.Contains("1/2", partialFeedback);

        var (fullScore, fullFeedback) = svc.GradeCodeChallenge(sqlWithHidden, new CodeSubmissionItemDto
        {
            Kind = "code_sql",
            SubmittedCode = "SELECT a FROM t;",
            PassedTests = 2,
            TotalTests = 2
        });
        Assert.Equal(100, fullScore);
        Assert.Contains("2/2", fullFeedback);

        // Phiên SQL cũ không có bộ dữ liệu ẩn vẫn chấm 100 khi passed = 1
        var sqlLegacy = new CodeChallengeStoredItem
        {
            Kind = "code_sql",
            CodeSql = new CodeSqlBankItem
            {
                StarterSql = "SELECT 1;",
                SetupSql = "CREATE TABLE t(a INT);"
            }
        };
        var (legacyScore, _) = svc.GradeCodeChallenge(sqlLegacy, new CodeSubmissionItemDto
        {
            Kind = "code_sql",
            SubmittedCode = "SELECT a FROM t;",
            PassedTests = 1,
            TotalTests = 1
        });
        Assert.Equal(100, legacyScore);
    }

    [Fact]
    public async Task UpdateRunProgressAsync_Round1AntiEliminationAndPassAdvance()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        SeedUserAndResume(db, 101, 101);
        var run = new InterviewRun
        {
            Id = 500,
            UserID = 101,
            ResumeID = 101,
            TargetRole = "Backend .NET",
            CurrentRound = 1,
            Status = InterviewRun.StatusInProgress,
            RetriesUsed = 2,
            MaxRetries = 2,
            PassThreshold = 70
        };
        db.InterviewRuns.Add(run);
        // Quiz = 35 (< 40 liệt), Code = 100 -> Weighted = 0.4*35 + 0.6*100 = 74 >= 70 nhưng VẪN TRƯỢT do luật chống liệt < 40
        db.InterviewSessions.AddRange(
            new InterviewSession { SessionID = 501, UserID = 101, ResumeID = 101, RunId = 500, RoundNumber = 1, InterviewType = 1, Status = 1, OverallScore = 35 },
            new InterviewSession { SessionID = 502, UserID = 101, ResumeID = 101, RunId = 500, RoundNumber = 1, InterviewType = 3, Status = 1, OverallScore = 100 }
        );
        await db.SaveChangesAsync();

        var ctrl = CreateController(db, 101);
        await ctrl.UpdateRunProgressAsync(500);
        var failedRun = await db.InterviewRuns.FirstAsync(r => r.Id == 500);
        Assert.Equal(74, failedRun.Round1Score);
        Assert.Equal(1, failedRun.CurrentRound);
        Assert.Equal(InterviewRun.StatusFailed, failedRun.Status);
        Assert.NotNull(failedRun.CompletedAt);

        // Trường hợp làm lại đạt: Quiz = 80, Code = 90 -> Weighted = 86 >= 70, không liệt -> mở Vòng 2
        var run2 = new InterviewRun
        {
            Id = 510,
            UserID = 101,
            ResumeID = 101,
            TargetRole = "Backend .NET",
            CurrentRound = 1,
            Status = InterviewRun.StatusInProgress,
            RetriesUsed = 0,
            MaxRetries = 2,
            PassThreshold = 70
        };
        db.InterviewRuns.Add(run2);
        db.InterviewSessions.AddRange(
            new InterviewSession { SessionID = 511, UserID = 101, ResumeID = 101, RunId = 510, RoundNumber = 1, InterviewType = 1, Status = 1, OverallScore = 80 },
            new InterviewSession { SessionID = 512, UserID = 101, ResumeID = 101, RunId = 510, RoundNumber = 1, InterviewType = 3, Status = 1, OverallScore = 90 }
        );
        await db.SaveChangesAsync();

        await ctrl.UpdateRunProgressAsync(510);
        var passedR1 = await db.InterviewRuns.FirstAsync(r => r.Id == 510);
        Assert.Equal(86, passedR1.Round1Score);
        Assert.Equal(2, passedR1.CurrentRound);
        Assert.Equal(InterviewRun.StatusInProgress, passedR1.Status);
    }

    [Fact]
    public async Task UpdateRunProgressAsync_Round2AndFinalWeighted40_60_SavesEmotionSummary()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        SeedUserAndResume(db, 102, 102);
        db.InterviewRuns.Add(new InterviewRun
        {
            Id = 600,
            UserID = 102,
            ResumeID = 102,
            TargetRole = "Fullstack Dev",
            CurrentRound = 2,
            Status = InterviewRun.StatusInProgress,
            RetriesUsed = 0,
            MaxRetries = 2,
            PassThreshold = 70,
            Round1Score = 80
        });
        db.InterviewSessions.AddRange(
            new InterviewSession { SessionID = 601, UserID = 102, ResumeID = 102, RunId = 600, RoundNumber = 1, InterviewType = 1, Status = 1, OverallScore = 80 },
            new InterviewSession { SessionID = 602, UserID = 102, ResumeID = 102, RunId = 600, RoundNumber = 1, InterviewType = 3, Status = 1, OverallScore = 80 },
            new InterviewSession { SessionID = 603, UserID = 102, ResumeID = 102, RunId = 600, RoundNumber = 2, InterviewType = 4, Status = 1, OverallScore = 75 },
            new InterviewSession { SessionID = 604, UserID = 102, ResumeID = 102, RunId = 600, RoundNumber = 2, InterviewType = 0, Status = 1, OverallScore = 95 }
        );
        var emotionSvc = new EmotionDeliveryService();
        var mergedSpeechJson = emotionSvc.MergeIntoSpeechMetricsJson(
            null,
            new EmotionMetricsPayload
            {
                QuestionIndex = 1,
                TotalSamples = 10,
                EyeContactPct = 82,
                ConfidenceScore = 85,
                PositivityScore = 78,
                FramingPct = 90,
                DeliveryScore = 84,
                FaceVisiblePct = 96,
                ReadingCuePct = 8,
                DominantLabel = "Tự tin"
            },
            "Câu trả lời STAR mẫu.");
        db.InterviewMessages.Add(new InterviewMessage
        {
            SessionID = 604,
            Role = "candidate",
            Content = "Câu trả lời STAR mẫu.",
            Score = 95,
            SpeechMetricsJson = mergedSpeechJson
        });
        await db.SaveChangesAsync();

        var ctrl = CreateController(db, 102);
        await ctrl.UpdateRunProgressAsync(600);
        var finished = await db.InterviewRuns.FirstAsync(r => r.Id == 600);
        // R2 = 0.4*75 + 0.6*95 = 87; Final = 0.4*80 + 0.6*87 = 84.2 -> 84
        Assert.Equal(87, finished.Round2Score);
        Assert.Equal(84, finished.FinalScore);
        Assert.Equal(InterviewRun.StatusPassed, finished.Status);
        Assert.NotNull(finished.CompletedAt);
        Assert.False(string.IsNullOrWhiteSpace(finished.EmotionSummaryJson));
    }
}
