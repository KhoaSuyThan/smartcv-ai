using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using DoAnCS.Controllers;
using DoAnCS.Data;
using DoAnCS.Hubs;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json;
using Xunit;

namespace DoAnCS.Tests
{
    public class OpenDayParityUpgradesTests
    {
        private static AppDbContext CreateInMemoryDb(string name)
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"{name}_{Guid.NewGuid():N}")
                .Options;
            return new AppDbContext(opts);
        }

        private static EnterpriseAssessmentService CreateAssessmentService(AppDbContext db)
        {
            var cache = new MemoryCache(new MemoryCacheOptions());
            var ivCfg = new InterviewConfigService(db, cache, new StubEmotionConfigService());
            return new EnterpriseAssessmentService(
                db,
                new StubAiService(),
                ivCfg,
                NullLogger<EnterpriseAssessmentService>.Instance);
        }

        [Fact]
        public async Task EnterpriseAssessment_SaveDraft_F5Penalty_AutoLocksAtMaxOut_AndGradesSavedDraft()
        {
            await using var db = CreateInMemoryDb(nameof(EnterpriseAssessment_SaveDraft_F5Penalty_AutoLocksAtMaxOut_AndGradesSavedDraft));
            var svc = CreateAssessmentService(db);

            db.Companies.Add(new Company { CompanyID = 10, Name = "FPT Software" });
            var assessment = new EnterpriseAssessment
            {
                CompanyID = 10,
                RecruiterUserID = 20,
                CandidateUserID = 30,
                Title = "Đề PV Backend .NET",
                Status = EnterpriseAssessment.StatusInProgress,
                TimeLimitMinutes = 30,
                MaxOutCount = 2,
                MaxOutSeconds = 30,
                IntegrityScore = 100,
                IntegrityVerdict = "clean",
                StartedAt = DateTime.UtcNow.AddSeconds(-20),
                CreatedAt = DateTime.UtcNow.AddMinutes(-5),
                UpdatedAt = DateTime.UtcNow.AddSeconds(-20)
            };
            var q1 = new EnterpriseAssessmentQuestion
            {
                SourceType = "hr_custom",
                RoundType = "quiz",
                RoundNumber = 1,
                SortOrder = 1,
                QuestionText = "ASP.NET Core sử dụng cơ chế DI mặc định nào?",
                PayloadJson = JsonConvert.SerializeObject(new
                {
                    options = new[] { "IServiceCollection tích hợp sẵn", "Không có DI", "Chỉ XML", "COM+" },
                    correctOptionIndex = 0,
                    explanation = "ASP.NET Core tích hợp sẵn DI container qua IServiceCollection."
                })
            };
            assessment.Questions.Add(q1);
            db.EnterpriseAssessments.Add(assessment);
            await db.SaveChangesAsync();

            // 1. Ứng viên lưu nháp đáp án đúng (option 0)
            var saveRes = await svc.SaveDraftAnswersAsync(
                assessment.Id,
                candidateUserId: 30,
                isAdmin: false,
                new SaveEnterpriseDraftRequestDto
                {
                    Answers = new List<SubmitAssessmentAnswerItemDto>
                    {
                        new() { QuestionId = q1.Id, SelectedOptionIndex = 0 }
                    }
                });
            Assert.True(saveRes.Success);

            // 2. Lần F5 thứ nhất: +1 OutOfFocusCount (1/2), trừ 15đ toàn vẹn -> còn 85, vẫn đang thi
            var (afterF5_1, pen1) = await svc.HandleCandidateAccessAndAutoFinalizeAsync(
                assessment.Id, candidateUserId: 30, isAdmin: false, countReloadViolation: true);
            Assert.True(pen1);
            Assert.NotNull(afterF5_1);
            Assert.Equal(1, afterF5_1!.OutOfFocusCount);
            Assert.Equal(85, afterF5_1.IntegrityScore);
            Assert.Equal(EnterpriseAssessment.StatusInProgress, afterF5_1.Status);

            // Lùi mốc thời gian log reload 4 giây để mô phỏng lần F5 thứ hai thực sự (vượt debounce 3s)
            afterF5_1.ProctoringLogJson = afterF5_1.ProctoringLogJson!.Replace(
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()[..8],
                "10000000");
            await db.SaveChangesAsync();

            // 3. Lần F5 thứ hai chạm MaxOutCount (2/2) -> tự động khóa bài (disqualified) và chấm điểm bản nháp đã lưu (100đ năng lực, <=35đ toàn vẹn)
            var (afterF5_2, pen2) = await svc.HandleCandidateAccessAndAutoFinalizeAsync(
                assessment.Id, candidateUserId: 30, isAdmin: false, countReloadViolation: true);
            Assert.True(pen2);
            Assert.NotNull(afterF5_2);
            Assert.Equal(EnterpriseAssessment.StatusDisqualified, afterF5_2!.Status);
            Assert.Equal(100, afterF5_2.OverallScore);
            Assert.True(afterF5_2.IntegrityScore <= 35);
            Assert.Equal("max_out_count", afterF5_2.SubmitReason);

            // 4. Reset Demo đưa đề về trạng thái mới gửi (sent, 100/100 toàn vẹn, 0/2 rời màn hình, giữ nguyên câu hỏi)
            var (resetOk, resetErr) = await svc.ResetAssessmentForDemoAsync(assessment.Id, candidateUserId: 30, isAdmin: false);
            Assert.True(resetOk, resetErr);
            var reloaded = await db.EnterpriseAssessments.Include(a => a.Questions).FirstAsync(a => a.Id == assessment.Id);
            Assert.Equal(EnterpriseAssessment.StatusSent, reloaded.Status);
            Assert.Equal(100, reloaded.IntegrityScore);
            Assert.Equal(0, reloaded.OutOfFocusCount);
            Assert.Null(reloaded.OverallScore);
            Assert.Single(reloaded.Questions);
            Assert.Null(reloaded.Questions.First().CandidateAnswerJson);
        }

        [Fact]
        public async Task EnterpriseAssessmentController_ResetDemo_AllowsLocalhostOrAdmin_BlocksProductionCandidate()
        {
            await using var db = CreateInMemoryDb(nameof(EnterpriseAssessmentController_ResetDemo_AllowsLocalhostOrAdmin_BlocksProductionCandidate));
            var svc = CreateAssessmentService(db);
            var cfg = new ConfigurationBuilder().Build();

            db.Companies.Add(new Company { CompanyID = 1, Name = "SmartCV Corp" });
            var assessment = new EnterpriseAssessment
            {
                CompanyID = 1,
                RecruiterUserID = 2,
                CandidateUserID = 42,
                Title = "Đề PV Demo",
                Status = EnterpriseAssessment.StatusDisqualified,
                IntegrityScore = 30,
                OutOfFocusCount = 3
            };
            db.EnterpriseAssessments.Add(assessment);
            await db.SaveChangesAsync();

            static EnterpriseAssessmentController CreateCtrl(IEnterpriseAssessmentService s, IConfiguration c, string host, int userId, string role)
            {
                var ctrl = new EnterpriseAssessmentController(s, new StubAiService(), new SimpleHttpClientFactory(), c);
                var httpCtx = new DefaultHttpContext();
                httpCtx.Request.Host = new HostString(host);
                httpCtx.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim("UserID", userId.ToString()),
                    new Claim(ClaimTypes.Role, role)
                }, "TestAuth"));
                ctrl.ControllerContext = new ControllerContext { HttpContext = httpCtx };
                return ctrl;
            }

            // 1. Domain production + ứng viên thường -> Bị chặn cứng HTTP 403
            var prodCtrl = CreateCtrl(svc, cfg, "smartcv.vn", 42, "User");
            Assert.False(prodCtrl.IsLocalDemoAllowed());
            var prodRes = await prodCtrl.ResetDemo(assessment.Id);
            var forbidden = Assert.IsType<ObjectResult>(prodRes);
            Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);

            // 2. Localhost + ứng viên thường -> Cho phép phục vụ quay demo / bảo vệ hội đồng
            var localCtrl = CreateCtrl(svc, cfg, "localhost", 42, "User");
            Assert.True(localCtrl.IsLocalDemoAllowed());
            var localRes = await localCtrl.ResetDemo(assessment.Id);
            Assert.IsType<OkObjectResult>(localRes);

            // 3. Domain production + Admin -> Vẫn cho phép
            var adminCtrl = CreateCtrl(svc, cfg, "smartcv.vn", 99, "Admin");
            Assert.True(adminCtrl.IsLocalDemoAllowed());
        }

        [Fact]
        public void LlmJsonRepairHelper_And_AtsGroundingService_RepairsTruncatedVietnameseJson()
        {
            const string sourceCv = "Kinh nghiệm 2 năm phát triển Backend với ASP.NET Core 8, C#, SQL Server và Docker trong hệ thống Microservices.";
            // Mô phỏng JSON bị cắt ngang giữa câu tiếng Việt khi model 3B chạm trần num_predict
            const string truncatedModelJson = @"```json
{
  ""match_score"": 78,
  ""sub_scores"": {
    ""hard_skills_40"": 32,
    ""experience_projects_30"": 24,
    ""role_seniority_fit_20"": 14,
    ""presentation_evidence_10"": 8
  },
  ""matched_skills"": [
    { ""skill"": ""ASP.NET Core"", ""evidence_quote"": ""phát triển Backend với ASP.NET Core 8, C#, SQL Server"" },
    { ""skill"": ""Docker"", ""evidence_quote"": ""Docker trong hệ thống Microservices";

            var grounding = new AtsGroundingService();
            var verified = grounding.ValidateAndVerify(truncatedModelJson, sourceCv);

            Assert.True(verified.Success, verified.ErrorMessage);
            Assert.Equal(78, verified.MatchScore);
            Assert.Equal(2, verified.MatchedSkills.Count);
            Assert.All(verified.MatchedSkills, m => Assert.True(m.IsFullyGrounded));
        }

        [Fact]
        public void SimpleXlsxBuilder_GeneratesValidOpenXmlWorkbook_WithVietnameseUnicodeAndNumericScores()
        {
            var headers = new[] { "STT", "Họ và tên ứng viên", "Điểm AI SmartMatch (%)", "Trạng thái duyệt (ATS)" };
            var rows = new List<IReadOnlyList<object?>>
            {
                new object?[] { 1, "Nguyễn Văn Khoa", 92, "Tiềm năng" },
                new object?[] { 2, "Trần Thị Minh Ánh", "Chưa quét", "Phỏng vấn" }
            };

            byte[] xlsxBytes = SimpleXlsxBuilder.BuildSingleSheetWorkbook("Ứng viên #15", headers, rows);
            Assert.NotNull(xlsxBytes);
            Assert.True(xlsxBytes.Length > 500);

            using var ms = new MemoryStream(xlsxBytes);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
            Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
            Assert.NotNull(zip.GetEntry("xl/styles.xml"));

            var sheetEntry = zip.GetEntry("xl/worksheets/sheet1.xml");
            Assert.NotNull(sheetEntry);
            using var reader = new StreamReader(sheetEntry!.Open());
            string sheetXml = reader.ReadToEnd();
            var doc = XDocument.Parse(sheetXml);

            Assert.Contains("Nguyễn Văn Khoa", sheetXml);
            Assert.Contains("Trần Thị Minh Ánh", sheetXml);
            Assert.Contains("<v>92</v>", sheetXml);
            Assert.NotNull(doc.Root);
        }

        [Fact]
        public void HomeController_MultiKeywordAndCompanySearch_ParsesAndRanksRelevanceAccurately()
        {
            var groups = HomeController.ParseJobSearchPhraseGroups("Backend .NET FPT, Frontend ReactJS");
            Assert.Equal(2, groups.Count);
            Assert.Equal(new[] { "Backend", ".NET", "FPT" }, groups[0]);
            Assert.Equal(new[] { "Frontend", "ReactJS" }, groups[1]);

            var words = new[] { "Backend", ".NET", "FPT" };
            int exactCompanyAndTitleScore = HomeController.ComputeJobKeywordRelevanceScore(
                title: "Backend Developer (.NET Core / C#)",
                companyName: "FPT Software",
                location: "TP. Hồ Chí Minh",
                requirements: "Kinh nghiệm ASP.NET Core, SQL Server",
                description: "Phát triển hệ thống lớn",
                rawQuery: "Backend .NET FPT",
                distinctWords: words);

            int partialDescOnlyScore = HomeController.ComputeJobKeywordRelevanceScore(
                title: "Nhân viên Kiểm thử Phần mềm",
                companyName: "Công ty ABC",
                location: "Hà Nội",
                requirements: "Biết viết test case",
                description: "Làm việc cùng đội Backend trong dự án",
                rawQuery: "Backend .NET FPT",
                distinctWords: words);

            Assert.True(exactCompanyAndTitleScore > partialDescOnlyScore);
        }

        [Fact]
        public void UserSessionHub_GetOnlineStats_TracksAuthenticatedUsersAndGuestTabsAccurately()
        {
            string authConn1 = $"test_auth_c1_{Guid.NewGuid():N}";
            string authConn2 = $"test_auth_c2_{Guid.NewGuid():N}";
            string guestConn = $"test_guest_c1_{Guid.NewGuid():N}";
            const int testUid = 987654;

            var before = UserSessionHub.GetOnlineStats();
            try
            {
                UserSessionHub.RegisterAuthenticatedConnection(testUid, authConn1, "sess1", 1000L);
                UserSessionHub.RegisterAuthenticatedConnection(testUid, authConn2, "sess1", 1000L); // Cùng 1 user mở 2 tab -> vẫn tính 1 thành viên
                UserSessionHub.RegisterGuestConnection(guestConn);

                var during = UserSessionHub.GetOnlineStats();
                Assert.Equal(before.AuthenticatedUsers + 1, during.AuthenticatedUsers);
                Assert.Equal(before.GuestTabs + 1, during.GuestTabs);
                Assert.Equal(before.TotalOnline + 2, during.TotalOnline);
                Assert.Equal(before.TotalConnections + 3, during.TotalConnections);
            }
            finally
            {
                UserSessionHub.UnregisterConnection(authConn1, testUid);
                UserSessionHub.UnregisterConnection(authConn2, testUid);
                UserSessionHub.UnregisterConnection(guestConn);
            }

            var after = UserSessionHub.GetOnlineStats();
            Assert.Equal(before.AuthenticatedUsers, after.AuthenticatedUsers);
            Assert.Equal(before.GuestTabs, after.GuestTabs);
        }

        private sealed class SimpleHttpClientFactory : IHttpClientFactory
        {
            public HttpClient CreateClient(string name) => new();
        }

        private sealed class StubEmotionConfigService : IInterviewEmotionConfigService
        {
            private bool _enabled = true;
            public bool IsEmotionTrackingEnabled() => _enabled;
            public void SetEmotionTrackingEnabled(bool enabled) => _enabled = enabled;
        }
    }
}
