-- ============================================================================
-- SMARTCV-84: Nâng cấp Admin AI (Telemetry Token thật, Kéo-thả thứ tự hãng &
--             Cấu hình Phỏng vấn động) — Script SQL Server Idempotent
-- An toàn chạy lặp lại nhiều lần trên mọi môi trường (Dev / Staging / Prod).
-- ============================================================================

-- 1. Bổ sung các cột Telemetry Token thật trên bảng AILogs
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'AILogs')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AILogs') AND name = 'ApiProvider')
        ALTER TABLE [AILogs] ADD [ApiProvider] NVARCHAR(100) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AILogs') AND name = 'ModelName')
        ALTER TABLE [AILogs] ADD [ModelName] NVARCHAR(120) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AILogs') AND name = 'PromptTokens')
        ALTER TABLE [AILogs] ADD [PromptTokens] INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AILogs') AND name = 'CompletionTokens')
        ALTER TABLE [AILogs] ADD [CompletionTokens] INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AILogs') AND name = 'LatencyMs')
        ALTER TABLE [AILogs] ADD [LatencyMs] INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AILogs') AND name = 'EstimatedCostUsd')
        ALTER TABLE [AILogs] ADD [EstimatedCostUsd] DECIMAL(10, 6) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AILogs') AND name = 'IsSuccess')
        ALTER TABLE [AILogs] ADD [IsSuccess] BIT NOT NULL CONSTRAINT [DF_AILogs_IsSuccess] DEFAULT (1);

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('AILogs') AND name = 'ErrorMessage')
        ALTER TABLE [AILogs] ADD [ErrorMessage] NVARCHAR(500) NULL;

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE object_id = OBJECT_ID('AILogs') AND name = 'IX_AILogs_CreatedAt_ApiProvider')
        CREATE INDEX [IX_AILogs_CreatedAt_ApiProvider] ON [AILogs]([CreatedAt] DESC, [ApiProvider]);
END;

-- 2. Bổ sung thứ tự ưu tiên dự phòng kéo-thả trên bảng GeminiConfigs
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'GeminiConfigs')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'FallbackOrderJson')
        ALTER TABLE [GeminiConfigs] ADD [FallbackOrderJson] NVARCHAR(200) NULL;
END;

-- 3. Tạo bảng cấu hình phòng luyện phỏng vấn động (singleton Id = 1)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewConfigs')
BEGIN
    CREATE TABLE [InterviewConfigs] (
        [Id] INT NOT NULL PRIMARY KEY,
        [QuizQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_QuizCount] DEFAULT (10),
        [QuizMaxQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_QuizMax] DEFAULT (30),
        [QuizMinutesPerQuestion] DECIMAL(4, 1) NOT NULL CONSTRAINT [DF_InterviewConfigs_QuizMinPerQ] DEFAULT (1.0),
        [QuizDurationMinutes] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_QuizDuration] DEFAULT (10),
        [CodeQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CodeCount] DEFAULT (3),
        [CodeMaxQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CodeMax] DEFAULT (10),
        [CodeMinutesPerQuestion] DECIMAL(4, 1) NOT NULL CONSTRAINT [DF_InterviewConfigs_CodeMinPerQ] DEFAULT (5.0),
        [CodeDurationMinutes] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CodeDuration] DEFAULT (15),
        [CaseQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CaseCount] DEFAULT (2),
        [CaseMaxQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CaseMax] DEFAULT (5),
        [CaseMinutesPerQuestion] DECIMAL(4, 1) NOT NULL CONSTRAINT [DF_InterviewConfigs_CaseMinPerQ] DEFAULT (5.0),
        [CaseDurationMinutes] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_CaseDuration] DEFAULT (10),
        [StarQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_StarCount] DEFAULT (3),
        [StarMaxQuestionCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_StarMax] DEFAULT (6),
        [StarMinutesPerQuestion] DECIMAL(4, 1) NOT NULL CONSTRAINT [DF_InterviewConfigs_StarMinPerQ] DEFAULT (4.0),
        [StarDurationMinutes] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_StarDuration] DEFAULT (12),
        [PassThresholdPercent] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_PassPct] DEFAULT (70),
        [MaxRetriesPerRun] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_MaxRetries] DEFAULT (1),
        [DailySessionLimit] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_DailyLimit] DEFAULT (3),
        [LevelPromoteThreshold] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_Promote] DEFAULT (70),
        [LevelDemoteThreshold] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_Demote] DEFAULT (55),
        [LevelStreakRequired] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_Streak] DEFAULT (2),
        [RequireMultiRound] BIT NOT NULL CONSTRAINT [DF_InterviewConfigs_MultiRound] DEFAULT (0),
        [EnableEmotionTracking] BIT NOT NULL CONSTRAINT [DF_InterviewConfigs_Emotion] DEFAULT (1),
        [UpdatedBy] INT NULL,
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_InterviewConfigs_UpdatedAt] DEFAULT (GETUTCDATE())
    );
END;

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewConfigs')
   AND NOT EXISTS (SELECT 1 FROM [InterviewConfigs] WHERE [Id] = 1)
BEGIN
    INSERT INTO [InterviewConfigs] ([Id]) VALUES (1);
END;

-- 4. Bảng phiên phỏng vấn 2 vòng InterviewRuns & cột liên kết trên InterviewSessions
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewRuns')
BEGIN
    CREATE TABLE [InterviewRuns] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [UserID] INT NOT NULL,
        [ResumeID] INT NULL,
        [JobID] INT NULL,
        [SourceCvLabel] NVARCHAR(200) NOT NULL CONSTRAINT [DF_InterviewRuns_SourceCvLabel] DEFAULT (N''),
        [TargetRole] NVARCHAR(200) NOT NULL CONSTRAINT [DF_InterviewRuns_TargetRole] DEFAULT (N''),
        [CurrentRound] INT NOT NULL CONSTRAINT [DF_InterviewRuns_CurrentRound] DEFAULT (1),
        [Status] NVARCHAR(25) NOT NULL CONSTRAINT [DF_InterviewRuns_Status] DEFAULT (N'in_progress'),
        [RetriesUsed] INT NOT NULL CONSTRAINT [DF_InterviewRuns_RetriesUsed] DEFAULT (0),
        [MaxRetries] INT NOT NULL CONSTRAINT [DF_InterviewRuns_MaxRetries] DEFAULT (1),
        [PassThreshold] INT NOT NULL CONSTRAINT [DF_InterviewRuns_PassThreshold] DEFAULT (70),
        [Round1Score] INT NULL,
        [Round2Score] INT NULL,
        [FinalScore] INT NULL,
        [WeakTopicsJson] NVARCHAR(MAX) NULL,
        [EmotionSummaryJson] NVARCHAR(MAX) NULL,
        [StartedAt] DATETIME2 NOT NULL CONSTRAINT [DF_InterviewRuns_StartedAt] DEFAULT (GETDATE()),
        [CompletedAt] DATETIME2 NULL,
        CONSTRAINT [FK_InterviewRuns_Users] FOREIGN KEY ([UserID]) REFERENCES [Users]([UserID]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_InterviewRuns_User_StartedAt] ON [InterviewRuns]([UserID], [StartedAt] DESC);
END;

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewSessions')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewSessions') AND name = 'RunId')
        ALTER TABLE [InterviewSessions] ADD [RunId] INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewSessions') AND name = 'RoundNumber')
        ALTER TABLE [InterviewSessions] ADD [RoundNumber] INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE object_id = OBJECT_ID('InterviewSessions') AND name = 'IX_InterviewSessions_RunId')
        CREATE INDEX [IX_InterviewSessions_RunId] ON [InterviewSessions]([RunId]);
END;
