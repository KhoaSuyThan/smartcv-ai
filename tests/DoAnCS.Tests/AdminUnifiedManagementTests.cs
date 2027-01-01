using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Controllers;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DoAnCS.Tests;

/// <summary>
/// Kiểm thử tự động cho đợt đồng bộ quản trị Admin theo chuẩn /TemplateAdmin,
/// khóa tài khoản thật (Users.IsLocked), rút đề thi /QuestionBank và nâng cấp TestingDashboard 6 kịch bản E2E.
/// </summary>
public sealed class AdminUnifiedManagementTests
{
    private sealed class DummyEmotionConfigService : IInterviewEmotionConfigService
    {
        private bool _enabled = true;
        public bool IsEmotionTrackingEnabled() => _enabled;
        public void SetEmotionTrackingEnabled(bool enabled) => _enabled = enabled;
    }

    private sealed class LocalUrlHelper : IUrlHelper
    {
        public ActionContext ActionContext { get; } = new();
        public string? Action(UrlActionContext actionContext) => $"/{actionContext.Controller}/{actionContext.Action}";
        public string? Content(string? contentPath) => contentPath;
        public bool IsLocalUrl(string? url) => !string.IsNullOrEmpty(url) && url.StartsWith('/');
        public string? Link(string? routeName, object? values) => "/";
        public string? RouteUrl(UrlRouteContext routeContext) => "/";
    }

    private static AdminController CreateAdminController(AppDbContext db, int adminUserId = 1, IAiBenchmarkSnapshotService? benchmarkService = null)
    {
        var config = TestHelpers.CreateConfiguration();
        var cache = new MemoryCache(new MemoryCacheOptions());
        var env = new FakeWebHostEnvironment();
        var enc = new PassthroughEncryptionService();
        var emotion = new DummyEmotionConfigService();
        var httpFactory = new StubHttpClientFactory();
        var ai = new StubAiService();
        var runner = new AutomationTestRunner(db, httpFactory, ai, config);
        var telemetry = new SystemTelemetryService(db, httpFactory, enc, config);
        var interviewCfg = new InterviewConfigService(db, cache, emotion);

        var ctrl = new AdminController(
            db,
            env,
            ai,
            config,
            cache,
            runner,
            enc,
            emotion,
            telemetry,
            interviewCfg,
            benchmarkService);

        TestHelpers.AttachUser(ctrl, adminUserId, "Admin");
        ctrl.Url = new LocalUrlHelper();
        return ctrl;
    }

    [Fact]
    public async Task TemplateAdmin_Create_And_ProtectedDelete_EnforcesUsageAndActiveMinimum()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        db.CanvasTemplates.Add(new CanvasTemplate
        {
            Id = 1,
            TemplateKey = "base-template",
            TemplateName = "Mẫu Nền Chuẩn ATS",
            IndustryCategory = "IT",
            LayoutType = "two-column",
            PrimaryFont = "Inter, sans-serif",
            AccentColor = "#2563eb",
            ThemeJson = """{"primaryColor":"#2563eb"}""",
            SampleDataJson = """{"general":{"fullName":"Test"}}""",
            BlueprintJson = """{"staticElements":[],"flows":[]}""",
            IsActive = true,
            SortOrder = 1
        });
        await db.SaveChangesAsync();

        var ctrl = new TemplateAdminController(db);
        TestHelpers.AttachUser(ctrl, 1, "Admin");

        // 1. Tạo mới mẫu CV trực tuyến (kèm nhãn PRO IsPremium = true) thành công và nhân bản blueprint mẫu nền
        var createRes = await ctrl.Create(new CreateTemplateDto
        {
            TemplateName = "Mẫu Kỹ Sư Phần Mềm PRO",
            TemplateKey = "software-engineer-pro",
            IndustryCategory = "IT, Thực tập",
            LayoutType = "two-column",
            Badge = "PRO ATS",
            PrimaryFont = "Be Vietnam Pro, sans-serif",
            AccentColor = "#0f766e",
            IsPremium = true,
            IsActive = true,
            SortOrder = 2
        });
        Assert.IsType<OkObjectResult>(createRes);

        var created = await db.CanvasTemplates.SingleAsync(t => t.TemplateKey == "software-engineer-pro");
        Assert.True(created.IsPremium);
        Assert.False(string.IsNullOrWhiteSpace(created.BlueprintJson));

        // 2. Gắn 1 CV của người dùng vào mẫu mới -> Xóa cứng phải bị chặn (400 BadRequest) để bảo vệ CV người dùng
        db.Resumes.Add(new Resume
        {
            ResumeID = 100,
            UserID = 5,
            Title = "CV của ứng viên",
            CanvasTemplateId = created.Id,
            EditorType = "canvas"
        });
        await db.SaveChangesAsync();

        var blockedDelete = await ctrl.Delete(new ToggleTemplateActiveDto { Id = created.Id });
        Assert.IsType<BadRequestObjectResult>(blockedDelete);
        Assert.NotNull(await db.CanvasTemplates.FindAsync(created.Id));

        // 3. Khi không còn CV nào sử dụng và hệ thống còn >= 2 mẫu đang bật -> Cho phép xóa sạch
        db.Resumes.RemoveRange(db.Resumes);
        await db.SaveChangesAsync();

        var okDelete = await ctrl.Delete(new ToggleTemplateActiveDto { Id = created.Id });
        Assert.IsType<OkObjectResult>(okDelete);
        Assert.Null(await db.CanvasTemplates.FindAsync(created.Id));
    }

    [Fact]
    public async Task AdminController_ToggleLockUser_PreventsSelfLock_UpdatesDb_AndInvalidatesSessionTracker()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        db.Users.AddRange(
            new User { UserID = 1, FullName = "Admin Chính", Email = "admin@smartcv.vn", Role = "Admin", IsLocked = false },
            new User { UserID = 42, FullName = "Ứng Viên Vi Phạm", Email = "spam@smartcv.vn", Role = "User", IsLocked = false }
        );
        await db.SaveChangesAsync();

        var ctrl = CreateAdminController(db, adminUserId: 1);

        // 1. Admin tự khóa chính mình -> phải bị chặn 400 BadRequest
        var selfLock = await ctrl.ToggleLockUser(new AdminIdDto { Id = 1 });
        Assert.IsType<BadRequestObjectResult>(selfLock);
        Assert.False((await db.Users.FindAsync(1))!.IsLocked);

        // 2. Đặt sẵn cache phiên đang hoạt động cho User #42 rồi bấm Khóa
        SessionTracker.UpdateSession(42, loginTime: 1000L, isPro: false, isLocked: false);
        Assert.True(SessionTracker.TryGetCachedState(42, out _, out _, out bool cachedLockedBefore));
        Assert.False(cachedLockedBefore);
        Assert.Equal(true, SessionTracker.IsValidSessionFromCache(42, 1000L));

        var lockRes = await ctrl.ToggleLockUser(new AdminIdDto { Id = 42 });
        Assert.IsType<OkObjectResult>(lockRes);
        Assert.True((await db.Users.FindAsync(42))!.IsLocked);

        // Cache phiên phải bị xóa ngay lập tức để OnValidatePrincipal kiểm tra DB và thu hồi cookie ở request tiếp theo
        Assert.False(SessionTracker.TryGetCachedState(42, out _, out _, out _));

        // Và khi refresh cache với isLocked = true thì IsValidSessionFromCache phải trả về false ngay cả khi loginTime khớp
        SessionTracker.RefreshCache(42, loginTime: 1000L, isPro: false, isLocked: true);
        Assert.Equal(false, SessionTracker.IsValidSessionFromCache(42, 1000L));

        // 3. Mở khóa lại 1 chạm
        var unlockRes = await ctrl.ToggleLockUser(new AdminIdDto { Id = 42 });
        Assert.IsType<OkObjectResult>(unlockRes);
        Assert.False((await db.Users.FindAsync(42))!.IsLocked);
    }

    [Fact]
    public async Task AdminController_CanvasRedirects_And_ProtectedDeleteVueTemplate_WorkCorrectly()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        db.VueTemplates.AddRange(
            new VueTemplate { Id = 10, TemplateName = "Mẫu Đang Dùng", ComponentName = "NguyenYenNhi", Category = "IT", IsActive = true },
            new VueTemplate { Id = 11, TemplateName = "Mẫu Chưa Dùng", ComponentName = "UnusedTemplate", Category = "IT", IsActive = false }
        );
        db.Resumes.Add(new Resume
        {
            ResumeID = 200,
            UserID = 2,
            Title = "CV Vue đang dùng",
            EditorType = "vue",
            JsonContent = """{"template":"NguyenYenNhi","personalInfo":{"name":"An"}}"""
        });
        await db.SaveChangesAsync();

        var ctrl = CreateAdminController(db);

        // 1. Hai đường dẫn quản lý Canvas cũ đều chuyển hướng 302 về trang hợp nhất /TemplateAdmin
        var redir1 = Assert.IsType<RedirectToActionResult>(ctrl.CanvasTemplates());
        Assert.Equal("TemplateAdmin", redir1.ControllerName);

        var redir2 = Assert.IsType<RedirectToActionResult>(ctrl.Templates());
        Assert.Equal("TemplateAdmin", redir2.ControllerName);

        // 2. Xóa mẫu Vue đang có CV sử dụng -> bị chặn và giữ nguyên bản ghi
        await ctrl.DeleteVueTemplate(10);
        Assert.NotNull(await db.VueTemplates.FindAsync(10));
        Assert.NotNull(ctrl.TempData["Error"]);

        // 3. Xóa mẫu Vue có 0 lượt sử dụng -> xóa thành công
        await ctrl.DeleteVueTemplate(11);
        Assert.Null(await db.VueTemplates.FindAsync(11));
    }

    [Fact]
    public async Task QuestionBankController_WithdrawFromExam_MovesApprovedItemToNeedsReview()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        db.QuestionBankItems.Add(new QuestionBankItem
        {
            Id = 77,
            ExternalKey = "mcq-dotnet-77",
            BankType = "mcq",
            TrackKey = "dotnet",
            Topic = "ASP.NET Core Middleware",
            Difficulty = 2,
            BloomLevel = "Apply",
            OriginType = QuestionBankItem.OriginHuman,
            Status = QuestionBankItem.StatusApproved,
            SourceName = "Microsoft Learn",
            SourceUrl = "https://learn.microsoft.com/aspnet/core/fundamentals/middleware/",
            PayloadJson = """{"id":"mcq-dotnet-77","question":"Middleware chạy theo mô hình nào?","options":["Pipeline","Tree","Graph","Heap"],"correctIndex":0}"""
        });
        await db.SaveChangesAsync();

        var bankSvc = new InterviewQuestionBankService(NullLogger<InterviewQuestionBankService>.Instance);
        var ctrl = new QuestionBankController(db, bankSvc, new StubAiService(), NullLogger<QuestionBankController>.Instance);
        TestHelpers.AttachUser(ctrl, 1, "Admin");

        var res = await ctrl.WithdrawFromExam(77, CancellationToken.None);
        Assert.IsType<OkObjectResult>(res);

        var updated = await db.QuestionBankItems.FindAsync(77L);
        Assert.NotNull(updated);
        Assert.Equal(QuestionBankItem.StatusNeedsReview, updated!.Status);
    }

    [Fact]
    public async Task TestingDatabaseInitializer_SeedsSixCanonicalScenarios_WithoutBrokenGetLogout_AndHealthSuiteChecksFourPillars()
    {
        await using var db = TestHelpers.CreateInMemoryDb();

        // Giả lập kịch bản cũ bị lỗi GET /Account/Logout
        db.TestSteps.Add(new TestStep
        {
            ScenarioName = "Auth E2E",
            StepOrder = 1,
            ActionType = "Navigate",
            Value = "/Account/Logout",
            Description = "Bước cũ gây HTTP 405"
        });
        await db.SaveChangesAsync();

        await TestingDatabaseInitializer.EnsureDefaultScenariosAsync(db);

        var scenarios = await db.TestSteps
            .Select(s => s.ScenarioName)
            .Distinct()
            .ToListAsync();

        Assert.Equal(6, scenarios.Count);
        Assert.Contains("Auth E2E", scenarios);
        Assert.Contains("Jobs E2E", scenarios);
        Assert.Contains("Auth Validation E2E", scenarios);
        Assert.Contains("Jobs Validation E2E", scenarios);
        Assert.Contains("Canvas CV E2E", scenarios);
        Assert.Contains("Interview Practice E2E", scenarios);

        // Không còn bất kỳ bước nào gọi thẳng GET /Account/Logout; phải nâng cấp lên PostLogout
        Assert.False(await db.TestSteps.AnyAsync(s => s.ActionType == "Navigate" && s.Value == "/Account/Logout"));
        Assert.True(await db.TestSteps.AnyAsync(s => s.ActionType == "PostLogout"));

        // Kiểm tra Health Suite trả đủ 4 trụ cột hạ tầng (SQL Server, FastAPI, Ollama, AI Gateway)
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            string url = req.RequestUri?.ToString() ?? string.Empty;
            if (url.Contains("/health") || url.Contains("/docs"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            if (url.Contains("/api/tags"))
                return Task.FromResult(StubHttpMessageHandler.JsonResponse(HttpStatusCode.OK, """{"models":[{"name":"smartcv-ats-3b"},{"name":"qwen2.5:3b"}]}"""));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        var runner = new AutomationTestRunner(
            db,
            new StubHttpClientFactory(handler),
            new StubAiService(),
            TestHelpers.CreateConfiguration());

        var health = await runner.RunSystemHealthSuiteAsync();
        Assert.Equal(4, health.TestCases.Count);
        Assert.Contains(health.TestCases, c => c.Name.Contains("SQL Server"));
        Assert.Contains(health.TestCases, c => c.Name.Contains("FastAPI"));
        Assert.Contains(health.TestCases, c => c.Name.Contains("Ollama"));
        Assert.Contains(health.TestCases, c => c.Name.Contains("AI Gateway"));
    }

    [Fact]
    public async Task Admin_AiShowcase_LoadsComprehensiveResearchMetrics_FromRealBenchmarkJsonFiles_And_Feedbacks_FiltersAndDeletes()
    {
        // Trỏ trực tiếp về thư mục gốc kho mã nguồn để kiểm thử nạp thật cả 7 tệp JSON thực nghiệm (bao gồm trường null trong results_rq3_star.json)
        string repoRoot = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", ".."));
        if (!System.IO.Directory.Exists(System.IO.Path.Combine(repoRoot, "tests", "DoAnCS.Tests")))
        {
            repoRoot = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        }

        await using var db = TestHelpers.CreateInMemoryDb();
        db.Users.Add(new User { UserID = 10, FullName = "Nguyễn Quốc Hùng", Email = "hung@smartcv.vn", Role = "User" });
        db.SiteFeedbacks.AddRange(
            new SiteFeedback { Id = 1, UserID = 10, Rating = 5.0, Comment = "Xuất PDF Vector rất sắc nét", UpdatedAt = System.DateTime.Now },
            new SiteFeedback { Id = 2, UserID = 10, Rating = 3.5, Comment = "", UpdatedAt = System.DateTime.Now.AddMinutes(-5) }
        );
        await db.SaveChangesAsync();

        var ctrl = CreateAdminController(db, benchmarkService: AiBenchmarkSnapshotService.CreateWithRoot(repoRoot));

        // 1. AiShowcase trả về đầy đủ 5 nhóm dữ liệu nghiên cứu trực tiếp từ 7 tệp JSON thực nghiệm trên đĩa mà không phát sinh lỗi JValue null
        var showcaseRes = Assert.IsType<ViewResult>(await ctrl.AiShowcase());
        var snap = Assert.IsType<AiBenchmarkSnapshot>(showcaseRes.Model);
        Assert.True(snap.LoadedFromLiveFiles);
        Assert.Equal(7, snap.LoadedFileCount);
        Assert.Equal(8, snap.PiiRows.Count);
        Assert.Equal(8, snap.Rq1MethodRows.Count);
        Assert.Equal(5, snap.Rq1AblationRows.Count);
        Assert.Equal(6, snap.Rq2Rows.Count);
        Assert.Equal(4, snap.Rq3StarRows.Count);
        Assert.Equal(4, snap.Rq3VoiceRows.Count);
        Assert.Equal(5, snap.Rq4ConcurrencyRows.Count);

        // 2. Feedbacks lọc đúng theo mức sao và nội dung nhận xét, đồng thời cho phép xóa phản hồi
        var fbFiltered = Assert.IsType<ViewResult>(await ctrl.Feedbacks(rating: "5", comment: "with", page: 1));
        var fbList = Assert.IsAssignableFrom<System.Collections.Generic.IEnumerable<SiteFeedback>>(fbFiltered.Model).ToList();
        Assert.Single(fbList);
        Assert.Equal(1, fbList[0].Id);

        await ctrl.DeleteFeedback(2);
        Assert.Null(await db.SiteFeedbacks.FindAsync(2));
    }
}
