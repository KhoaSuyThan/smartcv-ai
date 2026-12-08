using System.Threading.Tasks;
using DoAnCS.Data;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    /// <summary>
    /// Đồng bộ tự động schema Analytics lượt xem CV (Privacy-by-Design):
    /// - Resumes: UniqueViewCount, AllowViewAnalytics, AllowRegionAggregation
    /// - Bảng ResumeViewDailyStats &amp; ResumeViewDedupKeys cùng các Index
    /// Chạy idempotent lúc khởi động trong Program.cs.
    /// </summary>
    public static class CvViewAnalyticsDatabaseInitializer
    {
        public static async Task EnsureSchemaAsync(AppDbContext context)
        {
            const string alterResumesSql = @"
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Resumes')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Resumes') AND name = 'UniqueViewCount')
        ALTER TABLE [dbo].[Resumes] ADD [UniqueViewCount] INT NOT NULL CONSTRAINT [DF_Resumes_UniqueViewCount] DEFAULT 0;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Resumes') AND name = 'AllowViewAnalytics')
        ALTER TABLE [dbo].[Resumes] ADD [AllowViewAnalytics] BIT NOT NULL CONSTRAINT [DF_Resumes_AllowViewAnalytics] DEFAULT 1;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Resumes') AND name = 'AllowRegionAggregation')
        ALTER TABLE [dbo].[Resumes] ADD [AllowRegionAggregation] BIT NOT NULL CONSTRAINT [DF_Resumes_AllowRegionAggregation] DEFAULT 0;
END";

            const string createDailyStatsSql = @"
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ResumeViewDailyStats')
BEGIN
    CREATE TABLE [dbo].[ResumeViewDailyStats] (
        [StatID] INT IDENTITY(1,1) NOT NULL,
        [ResumeID] INT NOT NULL,
        [ViewDateUtc] DATE NOT NULL,
        [SourceChannel] NVARCHAR(32) NOT NULL CONSTRAINT [DF_ResumeViewDailyStats_SourceChannel] DEFAULT N'portfolio',
        [ReferrerGroup] NVARCHAR(32) NOT NULL CONSTRAINT [DF_ResumeViewDailyStats_ReferrerGroup] DEFAULT N'direct',
        [ViewerType] NVARCHAR(24) NOT NULL CONSTRAINT [DF_ResumeViewDailyStats_ViewerType] DEFAULT N'anonymous',
        [RegionBucket] NVARCHAR(32) NOT NULL CONSTRAINT [DF_ResumeViewDailyStats_RegionBucket] DEFAULT N'disabled',
        [TotalViews] INT NOT NULL CONSTRAINT [DF_ResumeViewDailyStats_TotalViews] DEFAULT 0,
        [UniqueViews] INT NOT NULL CONSTRAINT [DF_ResumeViewDailyStats_UniqueViews] DEFAULT 0,
        [UpdatedAtUtc] DATETIME2 NOT NULL CONSTRAINT [DF_ResumeViewDailyStats_UpdatedAtUtc] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_ResumeViewDailyStats] PRIMARY KEY ([StatID]),
        CONSTRAINT [FK_ResumeViewDailyStats_Resumes] FOREIGN KEY ([ResumeID]) REFERENCES [dbo].[Resumes]([ResumeID]) ON DELETE CASCADE
    );
END

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'ResumeViewDailyStats')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_ResumeViewDailyStats_Key' AND object_id = OBJECT_ID('ResumeViewDailyStats'))
        CREATE UNIQUE NONCLUSTERED INDEX [UX_ResumeViewDailyStats_Key]
        ON [dbo].[ResumeViewDailyStats]([ResumeID], [ViewDateUtc], [SourceChannel], [ReferrerGroup], [ViewerType], [RegionBucket]);

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ResumeViewDailyStats_Date' AND object_id = OBJECT_ID('ResumeViewDailyStats'))
        CREATE NONCLUSTERED INDEX [IX_ResumeViewDailyStats_Date]
        ON [dbo].[ResumeViewDailyStats]([ViewDateUtc]);
END";

            const string createDedupKeysSql = @"
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ResumeViewDedupKeys')
BEGIN
    CREATE TABLE [dbo].[ResumeViewDedupKeys] (
        [DedupID] BIGINT IDENTITY(1,1) NOT NULL,
        [ResumeID] INT NOT NULL,
        [ViewDateUtc] DATE NOT NULL,
        [VisitorHash] CHAR(64) NOT NULL,
        [LastHitUtc] DATETIME2 NOT NULL CONSTRAINT [DF_ResumeViewDedupKeys_LastHitUtc] DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_ResumeViewDedupKeys] PRIMARY KEY ([DedupID]),
        CONSTRAINT [FK_ResumeViewDedupKeys_Resumes] FOREIGN KEY ([ResumeID]) REFERENCES [dbo].[Resumes]([ResumeID]) ON DELETE CASCADE
    );
END

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'ResumeViewDedupKeys')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_ResumeViewDedupKeys_Resume_Date_Hash' AND object_id = OBJECT_ID('ResumeViewDedupKeys'))
        CREATE UNIQUE NONCLUSTERED INDEX [UX_ResumeViewDedupKeys_Resume_Date_Hash]
        ON [dbo].[ResumeViewDedupKeys]([ResumeID], [ViewDateUtc], [VisitorHash]);

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_ResumeViewDedupKeys_Date' AND object_id = OBJECT_ID('ResumeViewDedupKeys'))
        CREATE NONCLUSTERED INDEX [IX_ResumeViewDedupKeys_Date]
        ON [dbo].[ResumeViewDedupKeys]([ViewDateUtc]);
END";

            await context.Database.ExecuteSqlRawAsync(alterResumesSql);
            await context.Database.ExecuteSqlRawAsync(createDailyStatsSql);
            await context.Database.ExecuteSqlRawAsync(createDedupKeysSql);
        }
    }
}
