using System;
using System.Threading.Tasks;
using DoAnCS.Data;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    /// <summary>
    /// Đồng bộ tự động schema cho tính năng chia sẻ Portfolio/CV công khai
    /// (SharePasscodeHash, ShareTokenVersion, AllowSearchIndexing, UX_Resumes_Slug).
    /// Chạy idempotent lúc khởi động trong Program.cs.
    /// </summary>
    public static class PublicShareDatabaseInitializer
    {
        public static async Task EnsureSchemaAsync(AppDbContext context)
        {
            const string addColumnsSql = @"
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Resumes')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Resumes') AND name = 'SharePasscodeHash')
        ALTER TABLE [dbo].[Resumes] ADD [SharePasscodeHash] NVARCHAR(255) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Resumes') AND name = 'ShareTokenVersion')
        ALTER TABLE [dbo].[Resumes] ADD [ShareTokenVersion] INT NOT NULL CONSTRAINT [DF_Resumes_ShareTokenVersion] DEFAULT 1;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Resumes') AND name = 'AllowSearchIndexing')
        ALTER TABLE [dbo].[Resumes] ADD [AllowSearchIndexing] BIT NOT NULL CONSTRAINT [DF_Resumes_AllowSearchIndexing] DEFAULT 0;
END

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'PrimaryPortfolioResumeId')
        ALTER TABLE [dbo].[Users] ADD [PrimaryPortfolioResumeId] INT NULL;
END";

            const string normalizeAndIndexSql = @"
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Resumes')
BEGIN
    UPDATE [dbo].[Resumes]
    SET [Slug] = NULL
    WHERE [Slug] IS NOT NULL AND LTRIM(RTRIM([Slug])) = '';

    ;WITH DuplicateSlugs AS (
        SELECT
            [ResumeID],
            [Slug],
            ROW_NUMBER() OVER (PARTITION BY [Slug] ORDER BY [ResumeID]) AS [RowNum]
        FROM [dbo].[Resumes]
        WHERE [Slug] IS NOT NULL
    )
    UPDATE r
    SET r.[Slug] = LEFT(d.[Slug], 235) + '-' + CAST(r.[ResumeID] AS NVARCHAR(15))
    FROM [dbo].[Resumes] r
    INNER JOIN DuplicateSlugs d ON r.[ResumeID] = d.[ResumeID]
    WHERE d.[RowNum] > 1;

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_Resumes_Slug' AND object_id = OBJECT_ID('Resumes'))
        CREATE UNIQUE NONCLUSTERED INDEX [UX_Resumes_Slug]
        ON [dbo].[Resumes]([Slug])
        WHERE [Slug] IS NOT NULL;
END";

            await context.Database.ExecuteSqlRawAsync(addColumnsSql);
            await context.Database.ExecuteSqlRawAsync(normalizeAndIndexSql);
        }
    }
}
