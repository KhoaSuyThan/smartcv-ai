-- ============================================================================
-- SmartCV AI (SQL Server) — SMARTCV-77 & SMARTCV-78:
-- 1. Tạo bảng GitEvaluations lưu cache 24h kết quả chấm GitHub/GitLab (4 trụ cột · 12 tiêu chí)
-- 2. Bổ sung cột GitHubApiKey (mã hóa AES) trên bảng GeminiConfigs lưu GitHub PAT (5.000 req/giờ)
-- Chạy an toàn nhiều lần (Idempotent).
-- ============================================================================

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

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'GeminiConfigs')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'GitHubApiKey')
        ALTER TABLE [GeminiConfigs] ADD [GitHubApiKey] NVARCHAR(MAX) NULL;
END;
