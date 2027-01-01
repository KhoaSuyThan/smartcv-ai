using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DoAnCS.Tests;

/// <summary>
/// Kiểm thử tự động cho PHẦN IV (4A → 4D):
/// - Chống IDOR tuyệt đối cho HR (CompanyID) &amp; Ứng viên (CandidateUserID).
/// - Xử lý đúng System.Text.Json.JsonElement trong PayloadJson (không bị {"ValueKind":1}).
/// - Khóa cứng quy chế MaxOutCount / MaxOutSeconds từ cấu hình Admin.
/// - Chấm V1 Live Code tất định 50/30/20, Quiz 100, ẩn đáp án khi trả đề cho ứng viên.
/// - Luật tự khóa bài khi chạm MaxOutCount / MaxOutSeconds &amp; tách bạch OverallScore với IntegrityScore.
/// </summary>
public class EnterpriseAssessmentTests
{
    private static async Task<(Company CompA, Company CompB, Job JobA, User Candidate, User OtherCandidate, Application AppA)> SeedScenarioAsync(Data.AppDbContext db)
    {
        var compA = new Company { CompanyID = 10, Name = "SmartTech Corp" };
        var compB = new Company { CompanyID = 20, Name = "OtherCorp" };
        var recruiterA = new User { UserID = 101, FullName = "HR A", Email = "hra@test.local", Role = "Recruiter", CompanyID = 10 };
        var candidate = new User { UserID = 201, FullName = "Nguyễn Văn An", Email = "an@test.local", Role = "User" };
        var otherCand = new User { UserID = 202, FullName = "Trần Thị Bình", Email = "binh@test.local", Role = "User" };
        var jobA = new Job
        {
            JobID = 301,
            CompanyID = 10,
            RecruiterID = 101,
            Title = "Backend .NET Developer",
            Description = "Phát triển hệ thống ASP.NET Core 10 và SQL Server.",
            Requirements = "Thành thạo C#, ASP.NET Core, SQL Server.",
            Salary = "15 - 25 triệu",
            Location = "TP.HCM",
            Deadline = DateTime.Now.AddDays(30),
            Status = 1
        };
        var resumeA = new Resume { ResumeID = 401, UserID = 201, Title = "CV Backend .NET", IsPublic = true };
        var appA = new Application { ApplicationID = 501, JobID = 301, ResumeID = 401, Status = "Reviewing", AppliedAt = DateTime.Now };

        db.Companies.AddRange(compA, compB);
        db.Users.AddRange(recruiterA, candidate, otherCand);
        db.Jobs.Add(jobA);
        db.Resumes.Add(resumeA);
        db.Applications.Add(appA);
        await db.SaveChangesAsync();
        return (compA, compB, jobA, candidate, otherCand, appA);
    }

    private static EnterpriseAssessmentService BuildService(Data.AppDbContext db, out InterviewConfigService cfgSvc)
    {
        var config = TestHelpers.CreateConfiguration();
        var env = new FakeWebHostEnvironment();
        cfgSvc = new InterviewConfigService(db, new MemoryCache(new MemoryCacheOptions()), new InterviewEmotionConfigService(config, env));
        return new EnterpriseAssessmentService(
            db,
            new StubAiService(),
            cfgSvc,
            NullLogger<EnterpriseAssessmentService>.Instance);
    }

    [Fact]
    public async Task ChinhSachChongIdor_ChanHrCongTyKhacVaUngVienKhac()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        var (compA, compB, _, cand, otherCand, appA) = await SeedScenarioAsync(db);
        var svc = BuildService(db, out _);

        // 1. HR Công ty B cố thêm câu hỏi vào đơn ứng tuyển của Công ty A -> PHẢI trả 403 Forbidden
        var hrBRes = await svc.AddQuestionAsync(
            companyId: compB.CompanyID,
            recruiterUserId: 999,
            isAdmin: false,
            new AddEnterpriseQuestionRequestDto
            {
                ApplicationId = appA.ApplicationID,
                SourceType = "hr_custom",
                RoundType = "star_qa",
                QuestionText = "Hãy giải thích cách bạn tối ưu hóa câu truy vấn SQL trong dự án?"
            });
        Assert.False(hrBRes.Success);
        Assert.Equal(403, hrBRes.StatusCode);

        // 2. HR Công ty A thêm câu & phát hành đề thành công
        var addA = await svc.AddQuestionAsync(
            companyId: compA.CompanyID,
            recruiterUserId: 101,
            isAdmin: false,
            new AddEnterpriseQuestionRequestDto
            {
                ApplicationId = appA.ApplicationID,
                SourceType = "cv_deep",
                RoundType = "star_qa",
                QuestionText = "Trình bày cách bạn xử lý bất đồng bộ và deadlock trong ASP.NET Core?"
            });
        Assert.True(addA.Success);

        var sent = await svc.SendAssessmentAsync(
            companyId: compA.CompanyID,
            recruiterUserId: 101,
            isAdmin: false,
            new SendEnterpriseAssessmentRequestDto { ApplicationId = appA.ApplicationID, Title = "Đề PV Backend" },
            "https://smartcv.local");
        Assert.True(sent.Success);

        int assessmentId = db.EnterpriseAssessments.Single().Id;

        // 3. Ứng viên khác (UserID 202) cố mở/bắt đầu/nộp đề của UserID 201 -> PHẢI bị chặn hoàn toàn
        var loadedWrong = await svc.LoadForCandidateAsync(assessmentId, otherCand.UserID, isAdmin: false);
        Assert.Null(loadedWrong);

        var startWrong = await svc.StartAttemptAsync(assessmentId, otherCand.UserID, isAdmin: false);
        Assert.False(startWrong.Ok);

        // 4. Đúng ứng viên (UserID 201) mở đề thành công
        var loadedRight = await svc.LoadForCandidateAsync(assessmentId, cand.UserID, isAdmin: false);
        Assert.NotNull(loadedRight);
        Assert.Equal(EnterpriseAssessment.StatusSent, loadedRight!.Status);
    }

    [Fact]
    public async Task KhoaCungQuyCheAdmin_JsonElementPayloadSachVaTaoThongBaoChuong()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        var (compA, _, _, cand, _, appA) = await SeedScenarioAsync(db);
        var svc = BuildService(db, out var cfgSvc);

        // Admin đặt quy chế tập trung: 5 lần rời màn hình, mỗi lần tối đa 45s
        await cfgSvc.SaveAsync(new InterviewConfigUpdateRequest
        {
            EnterpriseMaxOutCount = 5,
            EnterpriseMaxOutSeconds = 45
        }, adminUserId: 1);

        // Payload đi qua ASP.NET Core [FromBody] dạng System.Text.Json.JsonElement
        using var payloadDoc = JsonDocument.Parse("""
        {
          "repo": "student/order-api",
          "commitShaShort": "a1b2c3d",
          "filePath": "Services/OrderService.cs",
          "bugLine": 2,
          "originalLine": "if (total > 0 && discount <= total)",
          "mutatedLine": "if (total > 0 || discount <= total)",
          "options": ["Gây giảm giá âm", "Lỗi cú pháp", "Chậm vòng lặp", "Không đổi"],
          "correctOptionIndex": 0,
          "explanation": "Đổi && sang || làm điều kiện đúng ngay cả khi discount > total."
        }
        """);

        var addRes = await svc.AddQuestionAsync(
            compA.CompanyID,
            101,
            isAdmin: false,
            new AddEnterpriseQuestionRequestDto
            {
                ApplicationId = appA.ApplicationID,
                SourceType = "github_live_code",
                RoundType = "live_code",
                Topic = "OrderService.cs",
                QuestionText = "Tìm dòng bị tiêm lỗi logic trong OrderService.cs và sửa lại.",
                Payload = payloadDoc.RootElement.Clone()
            });
        Assert.True(addRes.Success);

        var savedQ = db.EnterpriseAssessmentQuestions.Single();
        Assert.Equal(1, savedQ.RoundNumber); // live_code tự vào Vòng 1
        Assert.DoesNotContain("ValueKind", savedQ.PayloadJson ?? string.Empty);
        Assert.Contains("OrderService.cs", savedQ.PayloadJson ?? string.Empty);

        // Phát hành đề -> khóa cứng MaxOutCount=5, MaxOutSeconds=45 từ Admin + tạo thông báo chuông
        var sendRes = await svc.SendAssessmentAsync(
            compA.CompanyID,
            101,
            isAdmin: false,
            new SendEnterpriseAssessmentRequestDto { ApplicationId = appA.ApplicationID },
            "https://smartcv.local");
        Assert.True(sendRes.Success);

        var assessment = db.EnterpriseAssessments.Single();
        Assert.Equal((byte)5, assessment.MaxOutCount);
        Assert.Equal(45, assessment.MaxOutSeconds);

        var notif = db.Notifications.Single(n => n.UserID == cand.UserID);
        Assert.Equal($"/EnterpriseAssessment/Take/{assessment.Id}", notif.Link);
        Assert.Equal("Interview", notif.Type);

        // ProjectAssessmentDto(includeSolutions: false) PHẢI ẩn tuyệt đối đáp án chuẩn khỏi ứng viên
        string studentJson = JsonSerializer.Serialize(EnterpriseAssessmentService.ProjectAssessmentDto(assessment, includeSolutions: false));
        Assert.DoesNotContain("originalLine", studentJson);
        Assert.DoesNotContain("correctOptionIndex", studentJson);
        Assert.DoesNotContain("\"bugLine\"", studentJson);
    }

    [Fact]
    public void GradeLiveCodeMutationQuestion_ChamTatDinh50_30_20ChinhXac()
    {
        var q = new EnterpriseAssessmentQuestion
        {
            RoundType = "live_code",
            PayloadJson = """
            {
              "bugLine": 3,
              "originalLine": "if (balance >= amount && amount > 0)",
              "mutatedLine": "if (balance > amount && amount > 0)",
              "correctOptionIndex": 1,
              "explanation": "Đổi >= thành > làm rút hết toàn bộ số dư bị từ chối sai."
            }
            """
        };

        // 1. Đúng cả 3 bước -> 100đ
        var full = EnterpriseAssessmentService.GradeLiveCodeMutationQuestion(q, new SubmitAssessmentAnswerItemDto
        {
            SelectedBugLine = 3,
            SelectedOptionIndex = 1,
            FixedCodeLine = "if (balance >= amount && amount > 0)"
        });
        Assert.Equal(100, full.Score);

        // 2. Chỉ đúng dòng lỗi (+50) và phương án (+30), bỏ trống dòng sửa -> 80đ
        var partial80 = EnterpriseAssessmentService.GradeLiveCodeMutationQuestion(q, new SubmitAssessmentAnswerItemDto
        {
            SelectedBugLine = 3,
            SelectedOptionIndex = 1,
            FixedCodeLine = ""
        });
        Assert.Equal(80, partial80.Score);

        // 3. Chọn sai dòng lỗi (0) nhưng chọn đúng phương án (+30) và gõ lại đúng mã gốc (+20) -> 50đ
        var partial50 = EnterpriseAssessmentService.GradeLiveCodeMutationQuestion(q, new SubmitAssessmentAnswerItemDto
        {
            SelectedBugLine = 1,
            SelectedOptionIndex = 1,
            FixedCodeLine = "if (balance >= amount && amount > 0)"
        });
        Assert.Equal(50, partial50.Score);

        // 4. Bỏ trống -> 0đ
        var empty = EnterpriseAssessmentService.GradeLiveCodeMutationQuestion(q, null);
        Assert.Equal(0, empty.Score);
    }

    [Fact]
    public async Task ProctoringVaNopBai_TuKhoaKhiChamMaxOutVaTachBachDiemNangLucVoiToanVen()
    {
        await using var db = TestHelpers.CreateInMemoryDb();
        var (compA, _, _, cand, _, appA) = await SeedScenarioAsync(db);
        var svc = BuildService(db, out _);

        // Gom batch 2 câu (1 Quiz V1 + 1 câu trùng để kiểm tra chống trùng)
        var batchRes = await svc.AddQuestionsBatchAsync(compA.CompanyID, 101, false, new AddEnterpriseQuestionsBatchRequestDto
        {
            ApplicationId = appA.ApplicationID,
            Items = new List<AddEnterpriseQuestionRequestDto>
            {
                new()
                {
                    SourceType = "hr_custom",
                    RoundType = "quiz",
                    Topic = "HTTP",
                    QuestionText = "Mã trạng thái HTTP nào biểu thị thiếu quyền truy cập tài nguyên (Forbidden)?",
                    Payload = new { options = new[] { "401", "403", "404", "500" }, correctOptionIndex = 1 }
                },
                new()
                {
                    SourceType = "hr_custom",
                    RoundType = "quiz",
                    Topic = "HTTP",
                    QuestionText = "Mã trạng thái HTTP nào biểu thị thiếu quyền truy cập tài nguyên (Forbidden)?",
                    Payload = new { options = new[] { "401", "403", "404", "500" }, correctOptionIndex = 1 }
                }
            }
        });
        Assert.True(batchRes.Success);
        Assert.Single(db.EnterpriseAssessmentQuestions); // Câu trùng đã bị lọc

        await svc.SendAssessmentAsync(compA.CompanyID, 101, false, new SendEnterpriseAssessmentRequestDto { ApplicationId = appA.ApplicationID }, "https://smartcv.local");
        var assessment = db.EnterpriseAssessments.Single();
        var qId = db.EnterpriseAssessmentQuestions.Single().Id;

        var startRes = await svc.StartAttemptAsync(assessment.Id, cand.UserID, isAdmin: false);
        Assert.True(startRes.Ok);

        // Mô phỏng vi phạm chạm ngưỡng MaxOutCount = 3 -> forceAutoSubmit PHẢI là true
        var evtRes = await svc.RecordProctoringEventAsync(assessment.Id, cand.UserID, false, new ProctoringEventRequestDto
        {
            Type = "exit_fullscreen",
            Severity = "critical",
            Penalty = 15,
            OutCount = 3,
            DurationSeconds = 5,
            Detail = "Thoát Fullscreen lần 3/3",
            SnapshotDataUrl = "data:image/jpeg;base64,/9j/4AAQSkZJRgABAQEASABIAAD/"
        });
        Assert.True(evtRes.Success);
        string evtJson = JsonSerializer.Serialize(evtRes.Payload);
        Assert.Contains("\"forceAutoSubmit\":true", evtJson);

        // Nộp bài tự khóa vì max_out_count nhưng câu Quiz V1 vẫn trả lời đúng (100đ) -> tách bạch Năng lực vs Toàn vẹn!
        var subRes = await svc.SubmitAssessmentAsync(assessment.Id, cand.UserID, false, new SubmitEnterpriseAssessmentRequestDto
        {
            SubmitReason = "max_out_count",
            OutOfFocusCount = 3,
            TotalOutSeconds = 12,
            Answers = new List<SubmitAssessmentAnswerItemDto>
            {
                new() { QuestionId = qId, SelectedOptionIndex = 1 }
            }
        });
        Assert.True(subRes.Success);

        var done = db.EnterpriseAssessments.Single();
        Assert.Equal(EnterpriseAssessment.StatusDisqualified, done.Status);
        Assert.Equal(100, done.Round1Score);
        Assert.Equal(100, done.OverallScore); // Năng lực tách bạch hoàn toàn khỏi điểm toàn vẹn
        Assert.True(done.IntegrityScore <= 35);
        Assert.Equal("high_risk", done.IntegrityVerdict);
    }
}
