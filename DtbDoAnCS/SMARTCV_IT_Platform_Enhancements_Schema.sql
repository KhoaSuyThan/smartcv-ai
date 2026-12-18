-- =========================================================================
-- SMARTCV: IT-First Platform Enhancements Schema
-- 1. Bảng CompanyReviews (Đánh giá Công ty IT 5 tiêu chí ẩn danh)
-- 2. Cột Jobs.ScreeningQuestionsJson & Applications.ScreeningAnswersJson
-- An toàn chạy lại nhiều lần (Idempotent) trên SQL Server
-- =========================================================================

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
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_CompanyReviews_Company_User' AND object_id = OBJECT_ID('CompanyReviews'))
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX [UX_CompanyReviews_Company_User]
        ON [dbo].[CompanyReviews]([CompanyID], [UserID]);
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_CompanyReviews_CompanyID' AND object_id = OBJECT_ID('CompanyReviews'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_CompanyReviews_CompanyID]
        ON [dbo].[CompanyReviews]([CompanyID]);
END
GO

-- Câu hỏi sàng lọc nhanh khi Ứng tuyển (LinkedIn Easy Apply)
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Jobs')
   AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Jobs') AND name = 'ScreeningQuestionsJson')
BEGIN
    ALTER TABLE [dbo].[Jobs] ADD [ScreeningQuestionsJson] NVARCHAR(MAX) NULL;
END
GO

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Applications')
   AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Applications') AND name = 'ScreeningAnswersJson')
BEGIN
    ALTER TABLE [dbo].[Applications] ADD [ScreeningAnswersJson] NVARCHAR(MAX) NULL;
END
GO

-- Nâng cấp 5 cột điểm CompanyReviews từ INT -> FLOAT nếu bảng đã được tạo từ phiên bản trước (hỗ trợ lẻ .5)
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
END
GO
