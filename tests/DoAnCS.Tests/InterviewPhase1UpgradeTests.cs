using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using DoAnCS.Controllers;
using DoAnCS.Data;
using DoAnCS.Hubs;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Models.ViewModels;
using DoAnCS.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace DoAnCS.Tests
{
    /// <summary>
    /// Bộ kiểm thử tự động cho PHẦN I (SMARTCV-79, SMARTCV-81, SMARTCV-82):
    /// - Hiệu chuẩn chống chấm ảo STAR (StarEvaluationCalibrator).
    /// - Phân bậc năng lực thích ứng 3 cấp, ma trận độ khó, thăng/lùi bậc chống cộng đúp &amp; chống nhảy cóc.
    /// - Kho đề duyệt 2 bước (approved-only), chuẩn hóa CaseStudy &amp; báo lỗi >= 3 user tự ẩn câu hỏi.
    /// </summary>
    public class InterviewPhase1UpgradeTests
    {
        private static AppDbContext CreateInMemoryDb(string name)
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: name)
                .Options;
            return new AppDbContext(opts);
        }

        [Fact]
        public void StarCalibrator_CauQuaNganHoacLapDe_ApTranKhongChamAo()
        {
            string question = "Hãy kể một sự cố hiệu năng SQL bạn từng xử lý trong dự án ASP.NET Core?";

            // Kịch bản 1: Câu cụt ngủn hoặc chỉ lặp lại đề nhưng model local 3B chấm ảo 80đ
            var shortRes = StarEvaluationCalibrator.Calibrate(
                question,
                "Em từng xử lý sự cố hiệu năng SQL trong dự án ASP.NET Core",
                s: 16, t: 16, a: 31, r: 17,
                feedback: "Tốt");
            Assert.True(shortRes.WasCapped);
            Assert.True(shortRes.Total <= 24, $"Câu lặp đề phải bị áp trần <= 24đ, thực tế: {shortRes.Total}");
            Assert.Equal(shortRes.S + shortRes.T + shortRes.A + shortRes.R, shortRes.Total);

            // Kịch bản 2: Câu bỏ dở ~18 từ (< 25 từ) -> áp trần cứng <= 38đ
            var incompleteRes = StarEvaluationCalibrator.Calibrate(
                question,
                "Trong dự án em gặp truy vấn chậm khi lọc dữ liệu nên em có xem lại và chỉnh sửa",
                s: 16, t: 16, a: 30, r: 16,
                feedback: "Khá tốt");
            Assert.True(incompleteRes.WasCapped);
            Assert.True(incompleteRes.Total <= 38, $"Câu bỏ dở < 25 từ phải bị áp trần <= 38đ, thực tế: {incompleteRes.Total}");

            // Kịch bản 2b: Câu 26 từ nhưng lặp nhiều từ của câu hỏi (novelWords < 20) -> áp trần <= 64đ
            var mediumRes = StarEvaluationCalibrator.Calibrate(
                question,
                "Trong dự án ASP.NET Core gặp sự cố hiệu năng SQL em có kiểm tra lại truy vấn SQL trong dự án và thêm index cho bảng đó chạy nhanh",
                s: 16, t: 16, a: 32, r: 16,
                feedback: "Khá");
            Assert.True(mediumRes.WasCapped);
            Assert.True(mediumRes.Total <= 64, $"Câu ngắn ít từ mới phải bị áp trần <= 64đ, thực tế: {mediumRes.Total}");

            // Kịch bản 3: Câu chi tiết >= 45 từ & >= 28 từ mới -> không bị cắt và nới nhẹ +5đ
            string richAns = "Trong đồ án hệ thống thương mại điện tử chạy ASP.NET Core và SQL Server có khoảng hai trăm nghìn bản ghi đơn hàng, trang lịch sử giao dịch bị tải chậm hơn bốn giây vào giờ cao điểm. Tôi chịu trách nhiệm tối ưu toàn bộ truy vấn tìm kiếm bằng cách chạy Execution Plan phát hiện tình trạng quét toàn bảng, sau đó thiết kế thêm composite index theo mã người dùng kèm ngày tạo, chuyển sang AsNoTracking cùng keyset pagination và bổ sung cache Redis cho danh mục tĩnh. Kết quả độ trễ trung vị giảm từ bốn nghìn mili giây xuống còn khoảng một trăm tám mươi mili giây, giảm bảy mươi phần trăm tải CPU máy chủ cơ sở dữ liệu.";
            var richRes = StarEvaluationCalibrator.Calibrate(question, richAns, 15, 15, 30, 14, "Tốt");
            Assert.False(richRes.WasCapped);
            Assert.Equal(79, richRes.Total);
        }

        [Theory]
        [InlineData(1, 10, 7, 3, 0)]
        [InlineData(2, 10, 2, 6, 2)]
        [InlineData(3, 10, 0, 3, 7)]
        [InlineData(1, 1, 1, 0, 0)]
        [InlineData(2, 1, 0, 1, 0)]
        [InlineData(3, 1, 0, 0, 1)]
        public void AdaptiveLevel_MaTranDoKho3Cap_ChinhXacVaBaoToanTong(byte level, int total, int expEasy, int expMed, int expHard)
        {
            var (easy, med, hard) = AdaptiveLevelService.GetDifficultyDistribution(level, total);
            Assert.Equal(total, easy + med + hard);
            Assert.Equal(expEasy, easy);
            Assert.Equal(expMed, med);
            Assert.Equal(expHard, hard);
        }

        [Fact]
        public void AdaptiveLevel_ResolveTrackKey_KhongKhopNhamTuCon()
        {
            // "JavaScript" không được khớp nhầm sang "java"
            Assert.Equal("js-ts", AdaptiveLevelService.ResolveTrackKey(null, new[] { "C#" }, "Full-Stack JavaScript TypeScript Developer"));
            // Vị trí "AI Engineer Intern" ưu tiên hơn tag phụ C# trong CV
            Assert.Equal("ai-qa-mobile", AdaptiveLevelService.ResolveTrackKey(null, new[] { "C#", ".NET", "SQL" }, "AI Engineer Intern"));
            Assert.Equal("dotnet", AdaptiveLevelService.ResolveTrackKey(null, null, "Backend ASP.NET Core C# Developer"));
        }

        [Fact]
        public async Task AdaptiveLevel_ThangLuiBacChongCongDupVaChongNhayCoc()
        {
            using var db = CreateInMemoryDb(nameof(AdaptiveLevel_ThangLuiBacChongCongDupVaChongNhayCoc));
            db.InterviewConfigs.Add(new InterviewConfig { Id = 1, LevelPromoteThreshold = 70, LevelDemoteThreshold = 55, LevelStreakRequired = 2 });
            await db.SaveChangesAsync();

            var bank = new InterviewQuestionBankService(NullLogger<InterviewQuestionBankService>.Instance);
            var svc = new AdaptiveLevelService(db, bank);

            // Người mới ở bậc 1 -> yêu cầu nhảy cóc bậc 3 phải bị khóa về 1
            var (cur0, eff0) = await svc.ResolveEffectiveLevelAsync(101, "dotnet", requestedLevel: 3);
            Assert.Equal((byte)1, cur0);
            Assert.Equal((byte)1, eff0);

            // Phiên 1 đạt 75đ -> chuỗi 1/2, giữ bậc 1
            var run1 = new InterviewRun { Id = 1, UserID = 101, TargetRole = ".NET Backend", TargetTrackKey = "dotnet", DifficultyLevel = 1, Status = InterviewRun.StatusPassed, FinalScore = 75 };
            db.InterviewRuns.Add(run1);
            await db.SaveChangesAsync();

            var out1 = await svc.ApplyCompletedRunAsync(run1);
            Assert.NotNull(out1);
            Assert.Equal("unchanged", out1!.Action);
            Assert.Equal((byte)1, out1.NewLevel);
            Assert.Equal((byte)1, out1.PassStreak);

            // Gọi lại trên cùng Run #1 phải idempotent (không cộng đúp chuỗi)
            var dup1 = await svc.ApplyCompletedRunAsync(run1);
            Assert.NotNull(dup1);
            var lvlAfterDup = await db.StudentTrackLevels.FirstAsync(x => x.UserID == 101 && x.TrackKey == "dotnet");
            Assert.Equal((byte)1, lvlAfterDup.PassStreak);
            Assert.Equal(1, lvlAfterDup.TotalRuns);

            // Phiên 2 đạt 80đ -> chuỗi 2/2 => THĂNG LÊN BẬC 2 (Khá)
            var run2 = new InterviewRun { Id = 2, UserID = 101, TargetRole = ".NET Backend", TargetTrackKey = "dotnet", DifficultyLevel = 1, Status = InterviewRun.StatusPassed, FinalScore = 80 };
            db.InterviewRuns.Add(run2);
            await db.SaveChangesAsync();

            var out2 = await svc.ApplyCompletedRunAsync(run2);
            Assert.NotNull(out2);
            Assert.Equal("promoted", out2!.Action);
            Assert.Equal((byte)2, out2.NewLevel);

            // Chọn ôn nhẹ bậc 1 khi đang bậc 2 -> practice_lower, không thay đổi bậc
            var run3 = new InterviewRun { Id = 3, UserID = 101, TargetRole = ".NET Backend", TargetTrackKey = "dotnet", DifficultyLevel = 1, Status = InterviewRun.StatusPassed, FinalScore = 95 };
            db.InterviewRuns.Add(run3);
            await db.SaveChangesAsync();
            var out3 = await svc.ApplyCompletedRunAsync(run3);
            Assert.Equal("practice_lower", out3!.Action);
            Assert.Equal((byte)2, out3.NewLevel);
        }

        [Fact]
        public async Task QuestionBank_ChiNapCauApprovedVaBaoLoi3UserTuAnKhoiPhongThi()
        {
            using var db = CreateInMemoryDb(nameof(QuestionBank_ChiNapCauApprovedVaBaoLoi3UserTuAnKhoiPhongThi));

            string validMcqPayload(string id, string q) =>
                $"{{\"id\":\"{id}\",\"track\":\"dotnet\",\"topic\":\"EF Core\",\"difficulty\":\"medium\",\"tags\":[\"C#\"],\"question\":\"{q}\",\"options\":[\"A1\",\"B1\",\"C1\",\"D1\"],\"correctIndex\":0,\"explanation\":\"OK\"}}";

            var approvedItem = new QuestionBankItem
            {
                ExternalKey = "test-mcq-approved-1",
                BankType = "mcq",
                TrackKey = "dotnet",
                Topic = "EF Core",
                Difficulty = 2,
                BloomLevel = "Apply",
                TagsJson = "[\"C#\"]",
                PayloadJson = validMcqPayload("test-mcq-approved-1", "Câu hỏi đã duyệt?"),
                SourceName = "Microsoft Learn",
                SourceUrl = "https://learn.microsoft.com/",
                Status = QuestionBankItem.StatusApproved
            };
            var draftItem = new QuestionBankItem
            {
                ExternalKey = "test-mcq-draft-1",
                BankType = "mcq",
                TrackKey = "dotnet",
                Topic = "EF Core Draft",
                Difficulty = 2,
                BloomLevel = "Apply",
                TagsJson = "[\"C#\"]",
                PayloadJson = validMcqPayload("test-mcq-draft-1", "Câu hỏi nháp AI chưa duyệt?"),
                SourceName = "Microsoft Learn",
                SourceUrl = "https://learn.microsoft.com/",
                Status = QuestionBankItem.StatusDraft
            };

            db.QuestionBankItems.AddRange(approvedItem, draftItem);
            await db.SaveChangesAsync();

            var bank = new InterviewQuestionBankService(NullLogger<InterviewQuestionBankService>.Instance);
            await bank.ReloadFromDatabaseAsync(db);

            // Chặn tuyệt đối câu Draft khỏi kho phòng thi
            Assert.True(bank.IsLoadedFromDatabase);
            Assert.Equal(1, bank.McqPoolCount);
            var picked = bank.SelectQuizQuestions(5, "C# .NET", out _, targetLevel: 2, trackKey: "dotnet");
            Assert.Single(picked);
            Assert.Equal("test-mcq-approved-1", picked[0].BankId);

            // Tạo InterviewController giả lập 3 user khác nhau báo lỗi cùng câu approvedItem
            var controller = CreateInterviewControllerForUser(db, bank, userId: 201);
            var r1 = await controller.ReportQuestion(new ReportQuestionRequest { QuestionItemId = approvedItem.Id, Reason = "wrong_answer", Detail = "Đáp án A sai so với tài liệu chính thức." });
            Assert.IsType<OkObjectResult>(r1);

            controller = CreateInterviewControllerForUser(db, bank, userId: 202);
            var r2 = await controller.ReportQuestion(new ReportQuestionRequest { QuestionItemId = approvedItem.Id, Reason = "ambiguous", Detail = "Câu hỏi diễn đạt chưa rõ ràng." });
            Assert.IsType<OkObjectResult>(r2);

            // Sau 2 báo lỗi vẫn đang approved
            var after2 = await db.QuestionBankItems.AsNoTracking().FirstAsync(x => x.Id == approvedItem.Id);
            Assert.Equal(QuestionBankItem.StatusApproved, after2.Status);

            // Người thứ 3 báo lỗi -> tự chuyển needs_review và rút ngay khỏi phòng thi
            controller = CreateInterviewControllerForUser(db, bank, userId: 203);
            var r3 = await controller.ReportQuestion(new ReportQuestionRequest { QuestionItemId = approvedItem.Id, Reason = "outdated", Detail = "Kiến thức đã thay đổi trên .NET 10." });
            Assert.IsType<OkObjectResult>(r3);

            var after3 = await db.QuestionBankItems.AsNoTracking().FirstAsync(x => x.Id == approvedItem.Id);
            Assert.Equal(QuestionBankItem.StatusNeedsReview, after3.Status);
            Assert.Equal(3, after3.ReportCount);
        }

        [Fact]
        public void QuestionBank_BuildSevenDayRoadmap_Du7NgayVaOnNhanhNeCauCu()
        {
            var bank = new InterviewQuestionBankService(NullLogger<InterviewQuestionBankService>.Instance);
            var resources = bank.GetStudyResourcesForTopics(new[] { "SQL Indexing", "EF Core" }, 6, "Backend .NET", "dotnet");
            var plan = bank.BuildSevenDayRoadmap(new List<string> { "SQL Indexing", "EF Core" }, resources, targetLevel: 2, targetRole: "Backend .NET", promoteThreshold: 70);

            Assert.Equal(7, plan.Days.Count);
            Assert.All(plan.Days, d =>
            {
                Assert.False(string.IsNullOrWhiteSpace(d.Title));
                Assert.NotEmpty(d.Tasks);
            });

            if (bank.McqPoolCount >= 10)
            {
                var firstPick = bank.SelectQuizQuestions(5, "C# SQL", out _, targetLevel: 1, trackKey: "dotnet");
                var exclude = firstPick.Where(x => !string.IsNullOrWhiteSpace(x.BankId)).Select(x => x.BankId!).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var drill = bank.SelectWeakTopicDrillQuestions(new List<string> { "SQL", "C#" }, "dotnet", exclude, count: 5, targetLevel: 1);
                Assert.Equal(5, drill.Count);
                Assert.DoesNotContain(drill, d => !string.IsNullOrWhiteSpace(d.BankId) && exclude.Contains(d.BankId));
            }
        }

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

        private static InterviewController CreateInterviewControllerForUser(AppDbContext db, IInterviewQuestionBankService bank, int userId)
        {
            var config = TestHelpers.CreateConfiguration();
            var env = new FakeWebHostEnvironment();
            var ctrl = new InterviewController(
                context: db,
                aiService: new StubAiService(),
                ollamaService: new StubOllamaService(),
                fillerAnalysisService: new FillerWordAnalysisService(),
                speechWpmService: new SpeechWpmService(Options.Create(new VoiceWpmOptions())),
                emotionDeliveryService: new EmotionDeliveryService(),
                emotionConfigService: new InterviewEmotionConfigService(config, env),
                aiQuotaService: new StubAiQuotaService(),
                questionBankService: bank,
                hubContext: new StubUserSessionHubContext(),
                resumeDataExtractor: new ResumeDataExtractor(),
                cvParsingService: new StubCvParsingService(),
                env: env,
                config: config,
                cache: new MemoryCache(new MemoryCacheOptions()));

            TestHelpers.AttachUser(ctrl, userId);
            return ctrl;
        }
    }
}
