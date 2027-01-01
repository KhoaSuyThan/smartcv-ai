using System.Threading.Tasks;
using DoAnCS.Data;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    /// <summary>
    /// Đồng bộ tự động bảng GitEvaluations (SQL Server) phục vụ cache 24h đánh giá GitHub/GitLab (SMARTCV-77).
    /// Chạy idempotent mỗi khi khởi động ứng dụng để mọi máy trong nhóm tự có schema mà không cần thao tác tay.
    /// </summary>
    public static class GitEvaluationDatabaseInitializer
    {
        public static async Task EnsureSchemaAsync(AppDbContext context)
        {
            const string sql = @"
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'GitEvaluations')
BEGIN
    CREATE TABLE [GitEvaluations] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [ApplicationId] INT NULL,
        [ResumeId] INT NULL,
        [UserId] INT NULL,
        [CompanyId] INT NULL,
        [GithubUrl] NVARCHAR(500) NOT NULL,
        [NormalizedTarget] NVARCHAR(255) NOT NULL,
        [EvalMode] NVARCHAR(20) NOT NULL CONSTRAINT [DF_GitEvaluations_EvalMode] DEFAULT ('rule_basic'),
        [OverallScore] TINYINT NOT NULL CONSTRAINT [DF_GitEvaluations_OverallScore] DEFAULT (0),
        [CommitScore] TINYINT NULL,
        [BranchScore] TINYINT NULL,
        [ReadmeScore] TINYINT NULL,
        [HygieneScore] TINYINT NULL,
        [MetricsJson] NVARCHAR(MAX) NULL,
        [AiReviewJson] NVARCHAR(MAX) NULL,
        [EvaluatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_GitEvaluations_EvaluatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [FK_GitEvaluations_Users] FOREIGN KEY ([UserId]) REFERENCES [Users]([UserID]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_GitEvaluations_Target_Mode' AND object_id = OBJECT_ID('GitEvaluations'))
    CREATE INDEX [IX_GitEvaluations_Target_Mode] ON [GitEvaluations]([NormalizedTarget], [EvalMode]);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_GitEvaluations_ApplicationId' AND object_id = OBJECT_ID('GitEvaluations'))
    CREATE INDEX [IX_GitEvaluations_ApplicationId] ON [GitEvaluations]([ApplicationId]);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_GitEvaluations_ResumeId' AND object_id = OBJECT_ID('GitEvaluations'))
    CREATE INDEX [IX_GitEvaluations_ResumeId] ON [GitEvaluations]([ResumeId]);
";

            await context.Database.ExecuteSqlRawAsync(sql);
        }
    }
}
