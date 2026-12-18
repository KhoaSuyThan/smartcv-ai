using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    /// <summary>
    /// Tự động đồng bộ schema bảng CompanyReviews và 2 cột ScreeningQuestionsJson / ScreeningAnswersJson,
    /// đồng thời seed đánh giá mẫu cho vài công ty IT tiêu biểu khi bảng CompanyReviews còn trống.
    /// </summary>
    public static class ItPlatformDatabaseInitializer
    {
        public static async Task EnsureSchemaAndSeedAsync(AppDbContext context)
        {
            // Chỉ thực thi raw SQL trên Relational DB (SQL Server), bỏ qua khi chạy EF Core InMemory trong xUnit
            if (context.Database.IsRelational())
            {
                const string ddlSql = @"
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CompanyReviews')
BEGIN
    CREATE TABLE [dbo].[CompanyReviews] (
        [ReviewID]          INT             IDENTITY(1, 1) NOT NULL PRIMARY KEY,
        [CompanyID]         INT             NOT NULL,
        [UserID]            INT             NOT NULL,
        [JobTitleRole]      NVARCHAR(120)   NOT NULL CONSTRAINT [DF_CompanyReviews_JobTitleRole] DEFAULT N'Nhân sự IT',
        [SalaryRating]      FLOAT           NOT NULL CONSTRAINT [DF_CompanyReviews_Salary] DEFAULT 4.0,
        [CultureRating]     FLOAT           NOT NULL CONSTRAINT [DF_CompanyReviews_Culture] DEFAULT 4.0,
        [OvertimeRating]    FLOAT           NOT NULL CONSTRAINT [DF_CompanyReviews_Overtime] DEFAULT 4.0,
        [TrainingRating]    FLOAT           NOT NULL CONSTRAINT [DF_CompanyReviews_Training] DEFAULT 4.0,
        [ManagementRating]  FLOAT           NOT NULL CONSTRAINT [DF_CompanyReviews_Management] DEFAULT 4.0,
        [OverallRating]     FLOAT           NOT NULL CONSTRAINT [DF_CompanyReviews_Overall] DEFAULT 4.0,
        [RecommendToFriend] BIT             NOT NULL CONSTRAINT [DF_CompanyReviews_Recommend] DEFAULT 1,
        [Title]             NVARCHAR(200)   NOT NULL,
        [Pros]              NVARCHAR(2000)  NULL,
        [Cons]              NVARCHAR(2000)  NULL,
        [CreatedAt]         DATETIME2       NOT NULL CONSTRAINT [DF_CompanyReviews_CreatedAt] DEFAULT GETDATE(),
        [UpdatedAt]         DATETIME2       NOT NULL CONSTRAINT [DF_CompanyReviews_UpdatedAt] DEFAULT GETDATE(),
        CONSTRAINT [FK_CompanyReviews_Companies] FOREIGN KEY ([CompanyID]) REFERENCES [dbo].[Companies]([CompanyID]) ON DELETE CASCADE,
        CONSTRAINT [FK_CompanyReviews_Users] FOREIGN KEY ([UserID]) REFERENCES [dbo].[Users]([UserID]) ON DELETE NO ACTION
    );
END;

IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('CompanyReviews') AND name = 'SalaryRating' AND TYPE_NAME(system_type_id) = 'int')
BEGIN
    DECLARE @sqlUpgrade NVARCHAR(MAX) = N'';
    SELECT @sqlUpgrade += N'ALTER TABLE [dbo].[CompanyReviews] DROP CONSTRAINT [' + dc.name + N']; '
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
    WHERE dc.parent_object_id = OBJECT_ID('CompanyReviews')
      AND c.name IN ('SalaryRating', 'CultureRating', 'OvertimeRating', 'TrainingRating', 'ManagementRating');
    IF LEN(@sqlUpgrade) > 0 EXEC sp_executesql @sqlUpgrade;

    ALTER TABLE [dbo].[CompanyReviews] ALTER COLUMN [SalaryRating] FLOAT NOT NULL;
    ALTER TABLE [dbo].[CompanyReviews] ALTER COLUMN [CultureRating] FLOAT NOT NULL;
    ALTER TABLE [dbo].[CompanyReviews] ALTER COLUMN [OvertimeRating] FLOAT NOT NULL;
    ALTER TABLE [dbo].[CompanyReviews] ALTER COLUMN [TrainingRating] FLOAT NOT NULL;
    ALTER TABLE [dbo].[CompanyReviews] ALTER COLUMN [ManagementRating] FLOAT NOT NULL;

    ALTER TABLE [dbo].[CompanyReviews] ADD CONSTRAINT [DF_CompanyReviews_Salary] DEFAULT 4.0 FOR [SalaryRating];
    ALTER TABLE [dbo].[CompanyReviews] ADD CONSTRAINT [DF_CompanyReviews_Culture] DEFAULT 4.0 FOR [CultureRating];
    ALTER TABLE [dbo].[CompanyReviews] ADD CONSTRAINT [DF_CompanyReviews_Overtime] DEFAULT 4.0 FOR [OvertimeRating];
    ALTER TABLE [dbo].[CompanyReviews] ADD CONSTRAINT [DF_CompanyReviews_Training] DEFAULT 4.0 FOR [TrainingRating];
    ALTER TABLE [dbo].[CompanyReviews] ADD CONSTRAINT [DF_CompanyReviews_Management] DEFAULT 4.0 FOR [ManagementRating];
END;

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_CompanyReviews_Company_User' AND object_id = OBJECT_ID('CompanyReviews'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_CompanyReviews_Company_User] ON [dbo].[CompanyReviews]([CompanyID], [UserID]);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_CompanyReviews_CompanyID' AND object_id = OBJECT_ID('CompanyReviews'))
    CREATE NONCLUSTERED INDEX [IX_CompanyReviews_CompanyID] ON [dbo].[CompanyReviews]([CompanyID]);

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Jobs')
   AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Jobs') AND name = 'ScreeningQuestionsJson')
    ALTER TABLE [dbo].[Jobs] ADD [ScreeningQuestionsJson] NVARCHAR(MAX) NULL;

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Applications')
   AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Applications') AND name = 'ScreeningAnswersJson')
    ALTER TABLE [dbo].[Applications] ADD [ScreeningAnswersJson] NVARCHAR(MAX) NULL;";

                await context.Database.ExecuteSqlRawAsync(ddlSql);
            }

            // Seed dữ liệu đánh giá mẫu cho vài công ty IT tiêu biểu nếu bảng CompanyReviews đang trống
            if (await context.CompanyReviews.AnyAsync())
            {
                return;
            }

            var users = await context.Users
                .AsNoTracking()
                .OrderBy(u => u.UserID)
                .Take(4)
                .Select(u => u.UserID)
                .ToListAsync();

            if (users.Count == 0)
            {
                return;
            }

            // Ưu tiên các công ty có tin tuyển dụng IT đang hoạt động để trang /Companies và /Home/Details có số liệu thực tế
            var targetCompanyIds = await context.Companies
                .AsNoTracking()
                .OrderByDescending(c => c.Jobs!.Count(j => j.Status == 1))
                .ThenBy(c => c.CompanyID)
                .Take(6)
                .Select(c => c.CompanyID)
                .ToListAsync();

            if (targetCompanyIds.Count == 0)
            {
                return;
            }

            var sampleTemplates = new[]
            {
                new
                {
                    Role = "Backend .NET Developer",
                    Salary = 4, Culture = 5, Ot = 4, Training = 5, Mgmt = 4, Recommend = true,
                    Title = "Môi trường kỹ thuật cởi mở, quy trình Code Review chặt chẽ",
                    Pros = "Đồng nghiệp giỏi, chịu khó chia sẻ kiến trúc hệ thống. Lương trả đúng hạn, có ngân sách học chứng chỉ Cloud/Azure và chính sách làm việc linh hoạt.",
                    Cons = "Giai đoạn gần release có thể hơi gấp, cần chủ động quản lý thời gian."
                },
                new
                {
                    Role = "Intern / Fresher Software Engineer",
                    Salary = 4, Culture = 5, Ot = 5, Training = 5, Mgmt = 5, Recommend = true,
                    Title = "Rất phù hợp cho sinh viên thực tập và Fresher IT",
                    Pros = "Có mentor hướng dẫn 1-1 từ tuần đầu tiên, được tham gia dự án thật với Git Flow và CI/CD. Hầu như không phải OT.",
                    Cons = "Trợ cấp thực tập ở mức khá, sẽ tăng rõ sau khi lên chính thức."
                },
                new
                {
                    Role = "Frontend React/Vue Developer",
                    Salary = 5, Culture = 4, Ot = 4, Training = 4, Mgmt = 4, Recommend = true,
                    Title = "Đãi ngộ cạnh tranh, sản phẩm công nghệ cập nhật mới",
                    Pros = "Tech stack hiện đại, Design System rõ ràng. Review lương 2 lần/năm và thưởng dự án minh bạch.",
                    Cons = "Tài liệu nghiệp vụ đôi lúc thay đổi nhanh theo yêu cầu khách hàng."
                },
                new
                {
                    Role = "QA / Automation Tester",
                    Salary = 4, Culture = 4, Ot = 3, Training = 4, Mgmt = 4, Recommend = true,
                    Title = "Quy trình Agile bài bản, team tôn trọng vai trò QA",
                    Pros = "Được hỗ trợ học Playwright/Selenium automation, thiết bị làm việc cấu hình mạnh, văn phòng tiện nghi.",
                    Cons = "Cuối sprint chạy regression test hơi áp lực nếu phát sinh bug muộn."
                }
            };

            var seededReviews = new List<CompanyReview>();
            var now = DateTime.Now;

            for (int cIdx = 0; cIdx < targetCompanyIds.Count; cIdx++)
            {
                int companyId = targetCompanyIds[cIdx];
                // Mỗi công ty seed tối đa bằng số user sẵn có (1..3 review) để không vi phạm UNIQUE(CompanyID, UserID)
                int reviewsForCompany = Math.Min(users.Count, cIdx < 3 ? 3 : 2);
                for (int uIdx = 0; uIdx < reviewsForCompany; uIdx++)
                {
                    var tpl = sampleTemplates[(cIdx + uIdx) % sampleTemplates.Length];
                    double overall = Math.Round((tpl.Salary + tpl.Culture + tpl.Ot + tpl.Training + tpl.Mgmt) / 5.0, 1);

                    seededReviews.Add(new CompanyReview
                    {
                        CompanyID = companyId,
                        UserID = users[uIdx],
                        JobTitleRole = tpl.Role,
                        SalaryRating = tpl.Salary,
                        CultureRating = tpl.Culture,
                        OvertimeRating = tpl.Ot,
                        TrainingRating = tpl.Training,
                        ManagementRating = tpl.Mgmt,
                        OverallRating = overall,
                        RecommendToFriend = tpl.Recommend,
                        Title = tpl.Title,
                        Pros = tpl.Pros,
                        Cons = tpl.Cons,
                        CreatedAt = now.AddDays(-(cIdx * 3 + uIdx * 5 + 2)),
                        UpdatedAt = now.AddDays(-(cIdx * 3 + uIdx * 5 + 2))
                    });
                }
            }

            if (seededReviews.Count > 0)
            {
                context.CompanyReviews.AddRange(seededReviews);
                await context.SaveChangesAsync();
            }
        }
    }
}
