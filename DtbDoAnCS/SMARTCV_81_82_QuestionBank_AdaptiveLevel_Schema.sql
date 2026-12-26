-- ============================================================================
-- SMARTCV-81 & SMARTCV-82: Ngân hàng Đề Uy tín (Duyệt 2 Bước), Báo lỗi Câu hỏi
-- và Phân bậc Năng lực Thích ứng 3 Cấp (Cơ bản / Khá / Giỏi) theo Chuyên ngành IT.
-- Script idempotent an toàn cho SQL Server.
-- ============================================================================

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'QuestionBankItems')
BEGIN
    CREATE TABLE [QuestionBankItems] (
        [Id] BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [ExternalKey] NVARCHAR(80) NOT NULL,
        [BankType] NVARCHAR(20) NOT NULL,
        [TrackKey] NVARCHAR(40) NOT NULL,
        [Topic] NVARCHAR(120) NOT NULL,
        [Difficulty] TINYINT NOT NULL CONSTRAINT [DF_QuestionBankItems_Difficulty] DEFAULT (2),
        [BloomLevel] NVARCHAR(20) NOT NULL CONSTRAINT [DF_QuestionBankItems_BloomLevel] DEFAULT (N'Understand'),
        [TagsJson] NVARCHAR(MAX) NULL,
        [PayloadJson] NVARCHAR(MAX) NOT NULL,
        [SourceName] NVARCHAR(160) NOT NULL,
        [SourceUrl] NVARCHAR(500) NOT NULL,
        [OriginType] NVARCHAR(30) NOT NULL CONSTRAINT [DF_QuestionBankItems_OriginType] DEFAULT (N'seed_verified'),
        [ParentSeedId] BIGINT NULL,
        [Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_QuestionBankItems_Status] DEFAULT (N'approved'),
        [ReviewedBy] INT NULL,
        [ReviewedAt] DATETIME2 NULL,
        [ReviewNote] NVARCHAR(300) NULL,
        [ReportCount] INT NOT NULL CONSTRAINT [DF_QuestionBankItems_ReportCount] DEFAULT (0),
        [CreatedBy] INT NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_QuestionBankItems_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_QuestionBankItems_UpdatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [UQ_QuestionBankItems_ExternalKey] UNIQUE ([ExternalKey])
    );
    CREATE INDEX [IX_QuestionBankItems_Filter] ON [QuestionBankItems]([BankType], [Status], [Difficulty], [TrackKey]);
    CREATE INDEX [IX_QuestionBankItems_Parent] ON [QuestionBankItems]([ParentSeedId]);
    CREATE INDEX [IX_QuestionBankItems_Status_Updated] ON [QuestionBankItems]([Status], [UpdatedAt] DESC);
END;

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'QuestionReports')
BEGIN
    CREATE TABLE [QuestionReports] (
        [Id] BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [QuestionItemId] BIGINT NOT NULL,
        [SessionId] INT NULL,
        [UserID] INT NOT NULL,
        [Reason] NVARCHAR(40) NOT NULL CONSTRAINT [DF_QuestionReports_Reason] DEFAULT (N'other'),
        [Detail] NVARCHAR(500) NOT NULL,
        [Status] NVARCHAR(20) NOT NULL CONSTRAINT [DF_QuestionReports_Status] DEFAULT (N'open'),
        [ResolvedBy] INT NULL,
        [ResolvedAt] DATETIME2 NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_QuestionReports_CreatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [FK_QuestionReports_Item] FOREIGN KEY ([QuestionItemId])
            REFERENCES [QuestionBankItems]([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_QuestionReports_Item_Status] ON [QuestionReports]([QuestionItemId], [Status]);
    CREATE INDEX [IX_QuestionReports_User_Created] ON [QuestionReports]([UserID], [CreatedAt] DESC);
END;

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StudentTrackLevels')
BEGIN
    CREATE TABLE [StudentTrackLevels] (
        [Id] BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [UserID] INT NOT NULL,
        [TrackKey] NVARCHAR(40) NOT NULL,
        [CurrentLevel] TINYINT NOT NULL CONSTRAINT [DF_StudentTrackLevels_Level] DEFAULT (1),
        [PassStreak] TINYINT NOT NULL CONSTRAINT [DF_StudentTrackLevels_PassStreak] DEFAULT (0),
        [FailStreak] TINYINT NOT NULL CONSTRAINT [DF_StudentTrackLevels_FailStreak] DEFAULT (0),
        [TotalRuns] INT NOT NULL CONSTRAINT [DF_StudentTrackLevels_TotalRuns] DEFAULT (0),
        [BestScore] INT NOT NULL CONSTRAINT [DF_StudentTrackLevels_BestScore] DEFAULT (0),
        [LastRunId] INT NULL,
        [LastLevelChange] NVARCHAR(20) NULL,
        [LastLevelChangeAt] DATETIME2 NULL,
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_StudentTrackLevels_UpdatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [UQ_StudentTrackLevels_User_Track] UNIQUE ([UserID], [TrackKey]),
        CONSTRAINT [FK_StudentTrackLevels_Users] FOREIGN KEY ([UserID])
            REFERENCES [Users]([UserID]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_StudentTrackLevels_User] ON [StudentTrackLevels]([UserID]);
END;

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewRuns')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewRuns') AND name = 'TargetTrackKey')
        ALTER TABLE [InterviewRuns] ADD [TargetTrackKey] NVARCHAR(40) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewRuns') AND name = 'DifficultyLevel')
        ALTER TABLE [InterviewRuns] ADD [DifficultyLevel] TINYINT NOT NULL CONSTRAINT [DF_InterviewRuns_DifficultyLevel] DEFAULT (1);

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewRuns') AND name = 'LevelOutcomeJson')
        ALTER TABLE [InterviewRuns] ADD [LevelOutcomeJson] NVARCHAR(MAX) NULL;
END;
