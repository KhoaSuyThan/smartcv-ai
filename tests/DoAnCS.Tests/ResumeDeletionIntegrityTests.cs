using DoAnCS.Controllers;
using DoAnCS.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DoAnCS.Tests;

public class ResumeDeletionIntegrityTests
{
    private static ResumeController BuildResumeController(Data.AppDbContext db, int userId)
    {
        var controller = new ResumeController(
            db,
            TestHelpers.CreateConfiguration(),
            new FakeWebHostEnvironment(),
            new StubCvParsingService(),
            new StubAiQuotaService(),
            new StubHttpClientFactory(),
            new StubPublicShareAccessService(),
            new StubCvViewAnalyticsService());
        TestHelpers.AttachUser(controller, userId, "User");
        return controller;
    }

    [Fact]
    public async Task Delete_RemovesResumeWithAllDependentRecordsAndPreservesCoverLetter()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        var user = new User
        {
            UserID = 10,
            FullName = "Nguyễn Văn A",
            Email = "a@smartcv.test",
            PasswordHash = "hash",
            Role = "User",
            PrimaryPortfolioResumeId = 100
        };
        var rootResume = new Resume { ResumeID = 100, UserID = 10, Title = "CV Gốc", EditorType = "canvas" };
        var childResume = new Resume { ResumeID = 101, UserID = 10, Title = "CV Bản sao", ParentResumeID = 100, EditorType = "canvas" };
        var coverLetter = new CoverLetter { Id = 1, UserId = 10, ResumeId = 100, Title = "Thư ứng tuyển FPT", Content = "Nội dung thư" };
        var session = new InterviewSession { SessionID = 1, UserID = 10, ResumeID = 100, InterviewType = 0, Status = 1 };
        var tracker = new ApplicationTracker { TrackerID = 1, UserID = 10, JobID = 50, ResumeID = 100, KanbanStatus = "Interested" };
        var embedding = new CVEmbedding { Id = 1, ResumeID = 100, VectorJson = "[0.1,0.2]" };
        var prep = new RecruiterInterviewPrep { PrepID = 1, RecruiterID = 99, ResumeID = 100, JobID = 50, QuestionsJson = "[]" };

        db.Users.Add(user);
        db.Resumes.AddRange(rootResume, childResume);
        db.CoverLetters.Add(coverLetter);
        db.InterviewSessions.Add(session);
        db.ApplicationTrackers.Add(tracker);
        db.CVEmbeddings.Add(embedding);
        db.RecruiterInterviewPreps.Add(prep);
        await db.SaveChangesAsync();

        var controller = BuildResumeController(db, 10);
        var result = await controller.Delete(100) as JsonResult;

        Assert.NotNull(result);
        var successProp = result!.Value!.GetType().GetProperty("success")?.GetValue(result.Value);
        Assert.Equal(true, successProp);

        // CV gốc đã xóa sạch, không lỗi FK
        Assert.Null(await db.Resumes.FindAsync(100));
        // Phiên bản con trở thành CV độc lập
        var updatedChild = await db.Resumes.FindAsync(101);
        Assert.NotNull(updatedChild);
        Assert.Null(updatedChild!.ParentResumeID);
        // Portfolio chính của user được gỡ tham chiếu sạch
        var updatedUser = await db.Users.FindAsync(10);
        Assert.Null(updatedUser!.PrimaryPortfolioResumeId);
        // CoverLetter vẫn được bảo toàn, chỉ gỡ ResumeId = null
        var updatedCl = await db.CoverLetters.FindAsync(1);
        Assert.NotNull(updatedCl);
        Assert.Null(updatedCl!.ResumeId);
        // Thẻ Kanban giữ nguyên, chỉ gỡ ResumeId = null
        var updatedTracker = await db.ApplicationTrackers.FindAsync(1);
        Assert.NotNull(updatedTracker);
        Assert.Null(updatedTracker!.ResumeID);
        // Các bản ghi phụ thuộc gắn cứng đã bị dọn sạch
        Assert.Empty(await db.InterviewSessions.Where(s => s.ResumeID == 100).ToListAsync());
        Assert.Empty(await db.CVEmbeddings.Where(e => e.ResumeID == 100).ToListAsync());
        Assert.Empty(await db.RecruiterInterviewPreps.Where(p => p.ResumeID == 100).ToListAsync());
    }

    [Fact]
    public async Task Delete_BlocksDeletingResumeAlreadyUsedInJobApplication()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.Users.Add(new User { UserID = 11, FullName = "User 11", Email = "u11@smartcv.test", PasswordHash = "h", Role = "User" });
        db.Resumes.Add(new Resume { ResumeID = 200, UserID = 11, Title = "CV Đã nộp", EditorType = "canvas" });
        db.Applications.Add(new Application { ApplicationID = 1, JobID = 50, ResumeID = 200, Status = "Pending" });
        await db.SaveChangesAsync();

        var controller = BuildResumeController(db, 11);
        var result = await controller.Delete(200) as JsonResult;

        Assert.NotNull(result);
        var successProp = result!.Value!.GetType().GetProperty("success")?.GetValue(result.Value);
        Assert.Equal(false, successProp);
        // CV đã nộp ứng tuyển vẫn còn nguyên trong DB
        Assert.NotNull(await db.Resumes.FindAsync(200));
    }
}
