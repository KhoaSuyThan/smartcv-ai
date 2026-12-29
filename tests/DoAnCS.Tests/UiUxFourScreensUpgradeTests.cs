using System.Security.Claims;
using DoAnCS.Controllers;
using DoAnCS.Data;
using DoAnCS.Hubs;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Models.ViewModels;
using DoAnCS.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace DoAnCS.Tests;

/// <summary>
/// Kiểm thử tự động cho đợt nâng cấp 4 màn hình:
/// - Phỏng vấn theo chuyên ngành không cần CV (ResumeID nullable trên InterviewSessions &amp; InterviewRuns).
/// - Khóa thời gian làm bài 100% theo cấu hình Admin (bỏ qua durationMinutes gửi từ client).
/// - PreviewCV không tự đẩy Pending -&gt; Reviewing; BulkUpdateApplicationStatus tôn trọng CompanyID &amp; khóa Accepted.
/// </summary>
public class UiUxFourScreensUpgradeTests
{
    private sealed class DummyClientProxy : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class DummyHubClients : IHubClients
    {
        private static readonly IClientProxy Proxy = new DummyClientProxy();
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

    private sealed class DummyGroupManager : IGroupManager
    {
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class DummyHubContext : IHubContext<UserSessionHub>
    {
        public IHubClients Clients { get; } = new DummyHubClients();
        public IGroupManager Groups { get; } = new DummyGroupManager();
    }

    private sealed class DummyUrlHelper : IUrlHelper
    {
        public ActionContext ActionContext { get; } = new();
        public string? Action(UrlActionContext actionContext) => $"/Interview/{actionContext.Action}";
        public string? Content(string? contentPath) => contentPath;
        public bool IsLocalUrl(string? url) => true;
        public string? Link(string? routeName, object? values) => "/";
        public string? RouteUrl(UrlRouteContext routeContext) => "/";
    }

    private sealed class DummyEmailService : IEmailService
    {
        public Task SendEmailAsync(string email, string subject, string message) => Task.CompletedTask;
        public Task SendEmailAsync(string email, string subject, string message, string? replyTo, EmailAttachmentPayload? attachment = null) => Task.CompletedTask;
    }

    private sealed class DummyEmailQueue : IBackgroundEmailQueue
    {
        public bool EnqueueEmail(string toEmail, string subject, string htmlBody, string? replyTo = null, EmailAttachmentPayload? attachment = null) => true;
        public bool EnqueueLoginAlertEmail(string toEmail, string subject, string htmlBodyTemplate, string ipAddress, string locationPlaceholder = "{{LOCATION}}") => true;
        public ValueTask<BackgroundEmailWorkItem> DequeueAsync(CancellationToken cancellationToken) => ValueTask.FromResult(new BackgroundEmailWorkItem());
    }

    private static AppDbContext CreateTxSafeDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new AppDbContext(opts);
    }

    private static InterviewController CreateInterviewController(AppDbContext db, int userId)
    {
        var config = TestHelpers.CreateConfiguration();
        var env = new FakeWebHostEnvironment();
        var bankService = new InterviewQuestionBankService(NullLogger<InterviewQuestionBankService>.Instance);
        var controller = new InterviewController(
            db,
            new StubAiService(),
            new StubOllamaService(),
            new FillerWordAnalysisService(),
            new SpeechWpmService(Options.Create(new VoiceWpmOptions())),
            new EmotionDeliveryService(),
            new InterviewEmotionConfigService(config, env),
            new StubAiQuotaService(),
            bankService,
            new DummyHubContext(),
            new ResumeDataExtractor(),
            new StubCvParsingService(),
            env,
            config);
        TestHelpers.AttachUser(controller, userId, "User");
        controller.Url = new DummyUrlHelper();
        return controller;
    }

    private static JobsController CreateJobsController(AppDbContext db, int recruiterUserId, int companyId)
    {
        var controller = new JobsController(
            db,
            new DummyHubContext(),
            new DummyEmailService(),
            new DummyEmailQueue(),
            new FakeWebHostEnvironment());
        var claims = new List<Claim>
        {
            new("UserID", recruiterUserId.ToString()),
            new(ClaimTypes.NameIdentifier, recruiterUserId.ToString()),
            new(ClaimTypes.Role, "Recruiter"),
            new("CompanyID", companyId.ToString())
        };
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")) };
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, new InMemoryTempDataProvider());
        return controller;
    }

    [Fact]
    public async Task StartMultiRound_TrackModeWithoutCv_SucceedsAndCreatesNullableResumeSessions()
    {
        using var db = CreateTxSafeDb();
        db.Users.Add(new User { UserID = 501, FullName = "SV Chua Co CV", Email = "nocv@test.local", PasswordHash = "x", Role = "User" });
        await db.SaveChangesAsync();

        var controller = CreateInterviewController(db, 501);
        var res = await controller.StartMultiRound(new StartMultiRoundRequest
        {
            ResumeId = null,
            TargetMode = "track",
            TrackKey = "dotnet",
            TargetLevel = 1,
            QuizCount = 3,
            CodeCount = 1,
            CaseCount = 1,
            StarCount = 2
        });

        var ok = Assert.IsType<OkObjectResult>(res);
        Assert.NotNull(ok.Value);

        var run = await db.InterviewRuns.SingleAsync(r => r.UserID == 501);
        Assert.Null(run.ResumeID);
        Assert.Equal("dotnet", run.TargetTrackKey);
        Assert.StartsWith("Chuyên ngành:", run.SourceCvLabel);

        var v1Sessions = await db.InterviewSessions.Where(s => s.RunId == run.Id).ToListAsync();
        Assert.Equal(2, v1Sessions.Count); // Quiz + Code V1
        Assert.All(v1Sessions, s => Assert.Null(s.ResumeID));
    }

    [Fact]
    public async Task StartPracticeSession_TrackModeWithoutCv_LocksDurationToAdminConfigIgnoringClientOverride()
    {
        using var db = CreateTxSafeDb();
        db.Users.Add(new User { UserID = 502, FullName = "SV Track", Email = "track@test.local", PasswordHash = "x", Role = "User" });
        db.InterviewConfigs.Add(new InterviewConfig
        {
            Id = 1,
            QuizQuestionCount = 10,
            QuizMaxQuestionCount = 30,
            QuizMinutesPerQuestion = 1.0m,
            CodeQuestionCount = 3,
            CodeMaxQuestionCount = 10,
            CodeMinutesPerQuestion = 5.0m,
            CaseQuestionCount = 2,
            CaseMaxQuestionCount = 5,
            CaseMinutesPerQuestion = 5.0m,
            StarQuestionCount = 3,
            StarMaxQuestionCount = 6,
            StarMinutesPerQuestion = 4.0m
        });
        await db.SaveChangesAsync();

        var controller = CreateInterviewController(db, 502);
        // Client cố tình truyền durationMinutes = 180 nhưng Admin quy định 5 phút/câu * 2 câu = 10 phút (600s)
        var res = await controller.StartPracticeSession(
            resumeId: null,
            interviewType: 3, // Code & Săn lỗi (Zero-AI)
            questionCount: 2,
            jobId: null,
            targetMode: "track",
            enableCloudFallback: true,
            durationMinutes: 180,
            trackKey: "backend_dotnet",
            targetLevel: 1);

        var redirect = Assert.IsType<RedirectToActionResult>(res);
        Assert.Equal(nameof(InterviewController.PracticeCode), redirect.ActionName);

        var session = await db.InterviewSessions.SingleAsync(s => s.UserID == 502);
        Assert.Null(session.ResumeID);
        Assert.Contains("TimeLimit:600", session.AiEvaluation ?? string.Empty);
        Assert.DoesNotContain("TimeLimit:10800", session.AiEvaluation ?? string.Empty);
    }

    [Fact]
    public async Task JobsController_PreviewCv_KeepsPendingStatusAndBulkPromoteRespectsCompanyIdAndAcceptedLock()
    {
        using var db = CreateTxSafeDb();
        db.Companies.AddRange(
            new Company { CompanyID = 10, Name = "Cong Ty A" },
            new Company { CompanyID = 20, Name = "Cong Ty B" });
        db.Users.AddRange(
            new User { UserID = 601, FullName = "HR A", Email = "hra@test.local", PasswordHash = "x", Role = "Recruiter", CompanyID = 10 },
            new User { UserID = 602, FullName = "UV 1", Email = "uv1@test.local", PasswordHash = "x", Role = "User" },
            new User { UserID = 603, FullName = "UV 2", Email = "uv2@test.local", PasswordHash = "x", Role = "User" });
        db.Jobs.AddRange(
            new Job { JobID = 101, CompanyID = 10, Title = "Backend .NET", Description = "Desc", Requirements = "Req", Location = "HCM", Status = 1, Deadline = DateTime.UtcNow.AddDays(30) },
            new Job { JobID = 202, CompanyID = 20, Title = "Java Dev", Description = "Desc", Requirements = "Req", Location = "HCM", Status = 1, Deadline = DateTime.UtcNow.AddDays(30) });
        db.Resumes.AddRange(
            new Resume { ResumeID = 701, UserID = 602, Title = "CV 1", EditorType = "vue", JsonContent = "{}" },
            new Resume { ResumeID = 702, UserID = 603, Title = "CV 2", EditorType = "vue", JsonContent = "{}" });
        db.Applications.AddRange(
            new Application { ApplicationID = 801, JobID = 101, ResumeID = 701, Status = "Pending" },
            new Application { ApplicationID = 802, JobID = 101, ResumeID = 702, Status = "Accepted" },
            new Application { ApplicationID = 803, JobID = 202, ResumeID = 701, Status = "Pending" });
        await db.SaveChangesAsync();

        var controller = CreateJobsController(db, recruiterUserId: 601, companyId: 10);

        // 1. Mở xem CV KHÔNG tự chuyển Pending -> Reviewing
        var previewRes = await controller.PreviewCV(801);
        Assert.IsType<ViewResult>(previewRes);
        var appAfterPreview = await db.Applications.FindAsync(801);
        Assert.Equal("Pending", appAfterPreview!.Status);

        // 2. Bulk đẩy vào Kanban Tiềm năng: chỉ cập nhật 801 (Pending thuộc Company 10), bỏ qua 802 (Accepted) & 803 (Company 20)
        var bulkRes = await controller.BulkUpdateApplicationStatus(new[] { 801, 802, 803 }, "Reviewing");
        Assert.IsType<JsonResult>(bulkRes);

        Assert.Equal("Reviewing", (await db.Applications.FindAsync(801))!.Status);
        Assert.Equal("Accepted", (await db.Applications.FindAsync(802))!.Status);
        Assert.Equal("Pending", (await db.Applications.FindAsync(803))!.Status);
    }

    [Fact]
    public async Task QuestionBankController_IndexAndApprovedPage_OnlyLoadActiveTabCurrentPage()
    {
        using var db = CreateTxSafeDb();
        for (int i = 1; i <= 20; i++)
        {
            db.QuestionBankItems.Add(new QuestionBankItem
            {
                ExternalKey = $"mcq-page-{i:D2}",
                BankType = "mcq",
                TrackKey = "dotnet",
                Topic = $"Chủ đề {i}",
                Difficulty = 1,
                BloomLevel = "Understand",
                PayloadJson = $"{{\"question\":\"Câu hỏi số {i}\",\"options\":[\"A\",\"B\",\"C\",\"D\"],\"correctIndex\":0}}",
                SourceName = "Microsoft Learn",
                SourceUrl = "https://learn.microsoft.com/",
                Status = QuestionBankItem.StatusApproved
            });
        }
        db.QuestionBankItems.Add(new QuestionBankItem
        {
            ExternalKey = "mcq-draft-01",
            BankType = "mcq",
            TrackKey = "dotnet",
            Topic = "Nháp AI",
            Difficulty = 2,
            BloomLevel = "Apply",
            PayloadJson = "{\"question\":\"Nháp\"}",
            SourceName = "Microsoft Learn",
            SourceUrl = "https://learn.microsoft.com/",
            Status = QuestionBankItem.StatusDraft
        });
        await db.SaveChangesAsync();

        var bankSvc = new InterviewQuestionBankService(NullLogger<InterviewQuestionBankService>.Instance);
        var ctrl = new QuestionBankController(db, bankSvc, new StubAiService(), NullLogger<QuestionBankController>.Instance);
        TestHelpers.AttachUser(ctrl, 1, "Admin");

        // Tab Kho đề trang 1: chỉ nạp đúng 15 câu của trang 1, KHÔNG nạp PendingItems / Reports
        var idxRes = Assert.IsType<ViewResult>(await ctrl.Index(tab: "approved", page: 1));
        var vm = Assert.IsType<QuestionBankIndexViewModel>(idxRes.Model);
        Assert.Equal(15, vm.ApprovedItems.Count);
        Assert.Equal(2, vm.TotalPages);
        Assert.Empty(vm.PendingItems);
        Assert.Empty(vm.Reports);

        // Chuyển sang trang 2 qua AJAX ApprovedPage: chỉ nạp đúng 5 câu còn lại
        var page2Res = Assert.IsType<OkObjectResult>(await ctrl.ApprovedPage(page: 2));
        var json = System.Text.Json.JsonSerializer.Serialize(page2Res.Value);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(2, doc.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(5, doc.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task ResumeController_ConvertPdfToCanvas_CreatesEditableCanvasResumeAndBlocksIdor()
    {
        using var db = CreateTxSafeDb();
        db.Users.AddRange(
            new User { UserID = 701, FullName = "Nguyen Van PDF", Email = "pdf@test.local", Phone = "0901234567", PasswordHash = "x", Role = "User" },
            new User { UserID = 702, FullName = "Other User", Email = "other@test.local", PasswordHash = "x", Role = "User" });

        db.Resumes.Add(new Resume
        {
            ResumeID = 910,
            UserID = 701,
            Title = "CV_Backend_DotNet",
            JobTitle = "Backend .NET Developer",
            FullName = "Nguyen Van PDF",
            Email = "pdf@test.local",
            EditorType = "pdf",
            FileUploadUrl = "/uploads/cvs/sample.pdf",
            JsonContent = "{\"is_pdf_upload\":true,\"clean_text\":\"Nguyen Van PDF - Backend .NET Developer voi 2 nam kinh nghiem ASP.NET Core, SQL Server, Docker.\"}",
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        });
        await db.SaveChangesAsync();

        var config = TestHelpers.CreateConfiguration();
        var env = new FakeWebHostEnvironment();

        // 1. Chặn IDOR khi tài khoản khác (702) cố chuyển đổi CV PDF của 701
        var attackerCtrl = new ResumeController(
            db, config, env, new StubCvParsingService(), new StubAiQuotaService(),
            new StubHttpClientFactory(), new StubPublicShareAccessService(), new StubCvViewAnalyticsService());
        TestHelpers.AttachUser(attackerCtrl, 702, "User");
        attackerCtrl.Url = new DummyUrlHelper();

        var blockedRes = await attackerCtrl.ConvertPdfToCanvas(910);
        Assert.IsType<NotFoundObjectResult>(blockedRes);

        // 2. Chính chủ (701) chuyển đổi thành công sang bản thiết kế Canvas Studio độc lập (giữ nguyên PDF gốc)
        var ownerCtrl = new ResumeController(
            db, config, env, new CvParsingService(new StubHttpClientFactory(), config, new StubOllamaService(), new StubAiService(), NullLogger<CvParsingService>.Instance),
            new StubAiQuotaService(), new StubHttpClientFactory(), new StubPublicShareAccessService(), new StubCvViewAnalyticsService());
        TestHelpers.AttachUser(ownerCtrl, 701, "User");
        ownerCtrl.Url = new DummyUrlHelper();

        var okRes = Assert.IsType<JsonResult>(await ownerCtrl.ConvertPdfToCanvas(910));
        var payloadJson = System.Text.Json.JsonSerializer.Serialize(okRes.Value);
        using var payloadDoc = System.Text.Json.JsonDocument.Parse(payloadJson);
        Assert.True(payloadDoc.RootElement.GetProperty("success").GetBoolean());
        int createdCanvasId = payloadDoc.RootElement.GetProperty("resumeId").GetInt32();

        var createdCv = await db.Resumes.Include(r => r.CanvasDocument).FirstOrDefaultAsync(r => r.ResumeID == createdCanvasId);
        Assert.NotNull(createdCv);
        Assert.Equal("canvas", createdCv!.EditorType);
        Assert.Equal(701, createdCv.UserID);
        Assert.NotNull(createdCv.CanvasDocument);

        // File PDF gốc (#910) vẫn được giữ nguyên vẹn 100%
        var originalPdf = await db.Resumes.FindAsync(910);
        Assert.NotNull(originalPdf);
        Assert.Equal("pdf", originalPdf!.EditorType);
    }
}
