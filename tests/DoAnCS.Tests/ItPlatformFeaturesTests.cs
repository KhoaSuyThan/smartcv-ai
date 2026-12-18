using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DoAnCS.Controllers;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DoAnCS.Tests;

public class ItPlatformFeaturesTests
{
    private static string ResolveProjectRoot()
    {
        // Tìm ngược lên thư mục chứa Data/CareerInsights
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "Data", "CareerInsights")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return AppContext.BaseDirectory;
    }

    [Fact]
    public async Task CompanyReviews_SubmitUpdateAndPreventIdorDelete()
    {
        using var db = TestHelpers.CreateInMemoryDb();
        db.Users.AddRange(
            new User { UserID = 1, FullName = "User A", Email = "a@it.vn", PasswordHash = "h", Role = "User" },
            new User { UserID = 2, FullName = "User B", Email = "b@it.vn", PasswordHash = "h", Role = "User" }
        );
        db.Companies.Add(new Company { CompanyID = 10, Name = "SmartTech VN", Industry = "Công nghệ thông tin" });
        await db.SaveChangesAsync();

        var controller = new CompaniesController(db);
        TestHelpers.AttachUser(controller, userId: 1, role: "User");

        // 1. User A gửi đánh giá 5 tiêu chí lần đầu
        var res1 = await controller.SubmitReview(new CompanyReviewInputModel
        {
            CompanyID = 10,
            JobTitleRole = "Backend .NET Developer",
            SalaryRating = 5,
            CultureRating = 4,
            OvertimeRating = 4,
            TrainingRating = 5,
            ManagementRating = 4,
            RecommendToFriend = true,
            Title = "Môi trường kỹ thuật rất tốt",
            Pros = "Team giỏi, ít OT"
        });
        Assert.IsType<RedirectResult>(res1);

        // 2. User A sửa lại đánh giá với điểm lẻ 0.5 (4.5, 3.5 -> trung bình 4.3)
        await controller.SubmitReview(new CompanyReviewInputModel
        {
            CompanyID = 10,
            JobTitleRole = "Senior .NET Developer",
            SalaryRating = 4.5,
            CultureRating = 4.5,
            OvertimeRating = 3.5,
            TrainingRating = 4.5,
            ManagementRating = 4.5,
            RecommendToFriend = true,
            Title = "Cập nhật sau 1 năm: Rất hài lòng"
        });

        var allReviews = await db.CompanyReviews.Where(r => r.CompanyID == 10).ToListAsync();
        Assert.Single(allReviews);
        Assert.Equal(4.5, allReviews[0].SalaryRating);
        Assert.Equal(3.5, allReviews[0].OvertimeRating);
        Assert.Equal(4.3, allReviews[0].OverallRating);
        Assert.Equal("Senior .NET Developer", allReviews[0].JobTitleRole);

        // 3. Chống IDOR: User B cố xóa review của User A -> 403 Forbid
        TestHelpers.AttachUser(controller, userId: 2, role: "User");
        var delAttempt = await controller.DeleteReview(allReviews[0].ReviewID);
        Assert.IsType<ForbidResult>(delAttempt);
        Assert.NotNull(await db.CompanyReviews.FindAsync(allReviews[0].ReviewID));
    }

    [Fact]
    public void ScreeningQuestions_ValidatesRequiredAnswersAndEnforcesMaxFive()
    {
        var sixQuestionsJson = """
        [
            {"id":"q1","question":"Bạn biết công nghệ nào?","type":"checkbox","required":true,"options":["C#/.NET","React","SQL","Docker"]},
            {"id":"q2","question":"Có thể làm việc tối thiểu 4 buổi/tuần?","type":"yesno","required":true},
            {"id":"q3","question":"Cấp bậc mong muốn?","type":"radio","required":false,"options":["Intern","Fresher","Junior"]},
            {"id":"q4","question":"Câu 4","type":"text","required":false},
            {"id":"q5","question":"Câu 5","type":"text","required":false},
            {"id":"q6","question":"Câu thứ 6 vượt giới hạn","type":"text","required":false}
        ]
        """;

        var normalizedQ = ScreeningQuestionHelper.NormalizeQuestionsJson(sixQuestionsJson);
        var parsedQ = ScreeningQuestionHelper.ParseQuestions(normalizedQ);
        Assert.Equal(5, parsedQ.Count);
        Assert.Equal("checkbox", parsedQ[0].Type);
        Assert.Equal(4, parsedQ[0].Options.Count);
        Assert.Equal("radio", parsedQ[2].Type);
        Assert.Equal(3, parsedQ[2].Options.Count);

        // Thiếu câu bắt buộc q2 -> phải báo lỗi
        var invalidRes = ScreeningQuestionHelper.ValidateAndNormalizeAnswers(
            normalizedQ,
            """[{"questionId":"q1","answer":"C#/.NET, SQL"}]""");
        Assert.False(invalidRes.IsValid);
        Assert.Contains("4 buổi/tuần", invalidRes.ErrorMessage);

        // Trả lời đủ các câu bắt buộc (kể cả Checkbox nhiều đáp án) -> hợp lệ
        var validRes = ScreeningQuestionHelper.ValidateAndNormalizeAnswers(
            normalizedQ,
            """[{"questionId":"q1","answer":"C#/.NET, SQL"},{"questionId":"q2","answer":"Có"},{"questionId":"q3","answer":"Fresher"}]""");
        Assert.True(validRes.IsValid);
        var savedAnswers = ScreeningQuestionHelper.ParseAnswers(validRes.NormalizedJson);
        Assert.Equal(5, savedAnswers.Count);
        Assert.Equal("C#/.NET, SQL", savedAnswers[0].Answer);
        Assert.Equal("Có", savedAnswers[1].Answer);
        Assert.Equal("Fresher", savedAnswers[2].Answer);
    }

    [Fact]
    public async Task CareerInsights_ParsesSalaryHybridAndEvaluatesSixAxisOrientation()
    {
        // 1. Kiểm tra parser lương đa định dạng
        var vndRange = CareerInsightsService.ParseSalaryRangeMillionVnd("15 - 25 triệu VNĐ/Tháng");
        Assert.NotNull(vndRange);
        Assert.Equal(15.0, vndRange!.Value.MinMillion);
        Assert.Equal(25.0, vndRange!.Value.MaxMillion);

        var usdRange = CareerInsightsService.ParseSalaryRangeMillionVnd("1500 - 2000 USD");
        Assert.NotNull(usdRange);
        Assert.True(usdRange!.Value.MinMillion > 35 && usdRange!.Value.MaxMillion > 45);

        Assert.Null(CareerInsightsService.ParseSalaryRangeMillionVnd("Thỏa thuận"));

        // 2. Kiểm tra Hybrid Salary Insights đọc DB + Benchmark
        using var db = TestHelpers.CreateInMemoryDb();
        db.Companies.Add(new Company { CompanyID = 1, Name = "TechCorp", Address = "TP. Hồ Chí Minh" });
        db.Users.Add(new User { UserID = 1, FullName = "HR", Email = "hr@tc.vn", PasswordHash = "h", Role = "Recruiter" });
        db.Jobs.AddRange(
            new Job { JobID = 1, CompanyID = 1, RecruiterID = 1, Title = "Junior Backend .NET Developer", Description = "Phát triển API .NET", Requirements = "C#, ASP.NET Core", Salary = "16 - 22 triệu", Deadline = DateTime.Today.AddDays(30), Status = 1, Location = "TP. Hồ Chí Minh" },
            new Job { JobID = 2, CompanyID = 1, RecruiterID = 1, Title = "Backend C# ASP.NET Engineer", Description = "Hệ thống Backend", Requirements = "C#, SQL Server", Salary = "18 - 26 triệu", Deadline = DateTime.Today.AddDays(30), Status = 1, Location = "TP. Hồ Chí Minh" }
        );
        await db.SaveChangesAsync();

        var service = new CareerInsightsService(db, ResolveProjectRoot());
        var insights = await service.BuildSalaryInsightsAsync("Junior", "Hồ Chí Minh");
        Assert.Equal(2, insights.TotalActiveJobs);
        var backendRole = insights.Roles.First(r => r.Key == "backend");
        Assert.Equal(2, backendRole.ActiveJobsCount);
        Assert.Equal(2, backendRole.ParsedSalaryJobsCount);
        Assert.Contains("Hybrid", backendRole.SourceBadge);

        // 3. Kiểm tra chấm điểm 18 câu định hướng IT -> ưu tiên Backend khi chọn 5 cho câu 1, 7, 13
        var answers = new Dictionary<int, int>();
        for (int i = 1; i <= 18; i++) answers[i] = 2;
        answers[1] = 5;
        answers[7] = 5;
        answers[13] = 5;

        var eval = service.EvaluateOrientation(answers);
        Assert.Equal(6, eval.Axes.Count);
        Assert.Equal(3, eval.TopRecommendations.Count);
        Assert.Equal("backend", eval.TopRecommendations[0].Key);
        Assert.Equal(100, eval.TopRecommendations[0].ScorePercent);
    }
}
