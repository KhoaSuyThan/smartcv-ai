using DoAnCS.Controllers;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DoAnCS.Tests;

/// <summary>
/// Kiểm chứng bảo mật phân quyền ngang (BOLA / IDOR):
/// User A (ID=1) tuyệt đối không thể đọc, sửa, xóa hoặc truy cập dữ liệu của User B (ID=2).
/// </summary>
public class SecurityIdorTests
{
    [Fact]
    public async Task ResumeController_UserA_CannotDeleteOrCloneUserBResume()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.Users.AddRange(
            new User { UserID = 1, FullName = "User A", Email = "a@test.com", PasswordHash = "h", Role = "User" },
            new User { UserID = 2, FullName = "User B", Email = "b@test.com", PasswordHash = "h", Role = "User" }
        );
        db.Resumes.Add(new Resume { ResumeID = 20, UserID = 2, Title = "CV Riêng Tư User B", EditorType = "canvas" });
        await db.SaveChangesAsync();

        var controller = new ResumeController(
            db,
            TestHelpers.CreateConfiguration(),
            new FakeWebHostEnvironment(),
            new StubCvParsingService(),
            new StubAiQuotaService(),
            new StubHttpClientFactory(),
            new StubPublicShareAccessService(),
            new StubCvViewAnalyticsService());
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        // 1. User A cố xóa CV của User B
        var deleteRes = await controller.Delete(20) as JsonResult;
        Assert.NotNull(deleteRes);
        Assert.Equal(false, deleteRes!.Value!.GetType().GetProperty("success")?.GetValue(deleteRes.Value));
        Assert.NotNull(await db.Resumes.FindAsync(20));

        // 2. User A cố tạo bản sao CV từ CV gốc của User B
        var cloneRes = await controller.CreateJobVersion(new CreateJobVersionDto
        {
            RootResumeId = 20,
            VersionTitle = "Đánh cắp CV User B"
        }) as JsonResult;
        Assert.NotNull(cloneRes);
        Assert.Equal(false, cloneRes!.Value!.GetType().GetProperty("success")?.GetValue(cloneRes.Value));
        Assert.Equal(1, db.Resumes.Count());
    }

    [Fact]
    public async Task CoverLetterController_UserA_CannotReadOrDeleteUserBLetterOrResumeInfo()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.Users.AddRange(
            new User { UserID = 1, FullName = "User A", Email = "a@test.com", PasswordHash = "h", Role = "User" },
            new User { UserID = 2, FullName = "User B", Email = "b@test.com", PasswordHash = "h", Role = "User" }
        );
        db.Resumes.Add(new Resume { ResumeID = 21, UserID = 2, Title = "CV User B", FullName = "Bí Mật B" });
        db.CoverLetters.Add(new CoverLetter { Id = 30, UserId = 2, ResumeId = 21, Title = "Thư User B", Content = "Nội dung riêng tư" });
        await db.SaveChangesAsync();

        var controller = new CoverLetterController(
            db,
            new StubOllamaService(),
            new StubAiService(),
            new ResumeDataExtractor(),
            new StubAiQuotaService(),
            NullLogger<CoverLetterController>.Instance);
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        // User A cố đọc thư của User B -> 404 NotFound (không rò rỉ dữ liệu)
        var getRes = Assert.IsType<NotFoundObjectResult>(await controller.Get(30));
        Assert.Equal(false, getRes.Value!.GetType().GetProperty("success")?.GetValue(getRes.Value));

        // User A cố xóa thư của User B -> 404 NotFound và bản ghi vẫn còn nguyên
        var delRes = Assert.IsType<NotFoundObjectResult>(await controller.Delete(30));
        Assert.Equal(false, delRes.Value!.GetType().GetProperty("success")?.GetValue(delRes.Value));
        Assert.NotNull(await db.CoverLetters.FindAsync(30));

        // User A cố đọc thông tin tóm tắt CV của User B -> 404 NotFound
        var infoRes = Assert.IsType<NotFoundObjectResult>(await controller.GetResumeInfo(21));
        Assert.Equal(false, infoRes.Value!.GetType().GetProperty("success")?.GetValue(infoRes.Value));
    }

    [Fact]
    public async Task CanvasStudioApiController_UserA_CannotReadSaveOrRewriteUserBDocument()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.Users.AddRange(
            new User { UserID = 1, FullName = "User A", Email = "a@test.com", PasswordHash = "h", Role = "User" },
            new User { UserID = 2, FullName = "User B", Email = "b@test.com", PasswordHash = "h", Role = "User" }
        );
        db.Resumes.Add(new Resume { ResumeID = 40, UserID = 2, Title = "Canvas User B", EditorType = "canvas", Version = 1 });
        await db.SaveChangesAsync();

        using var memCache = new MemoryCache(new MemoryCacheOptions());
        var controller = new CanvasStudioApiController(
            db,
            memCache,
            new FakeWebHostEnvironment(),
            TestHelpers.CreateConfiguration(),
            new StubAiService(),
            new StubOllamaService(),
            new StubAiQuotaService());
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        // 1. User A cố đọc Canvas document của User B -> 403 Forbid hoặc 404 NotFound
        var getResult = await controller.GetData(40);
        Assert.True(getResult is ForbidResult or NotFoundObjectResult or ObjectResult { StatusCode: 403 or 404 });

        // 2. User A cố lưu đè Canvas document của User B
        var saveResult = await controller.SaveData(40, new CanvasSaveRequest
        {
            ClientVersion = 1,
            JsonContent = "{\"general\":{\"fullName\":\"Hacked\"}}"
        });
        Assert.True(saveResult is ForbidResult or NotFoundObjectResult or ObjectResult { StatusCode: 403 or 404 });

        // 3. User A cố gọi AI Rewrite trên CV của User B
        var rewriteResult = await controller.RewriteBullet(40, new CanvasRewriteBulletRequest
        {
            BulletText = "Xây dựng API ASP.NET Core"
        });
        Assert.True(rewriteResult is ForbidResult or NotFoundObjectResult or ObjectResult { StatusCode: 403 or 404 });
    }
}
