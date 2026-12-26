-- =========================================================================
-- SMARTCV PHẦN IV (4A): HỆ THỐNG PHỎNG VẤN ONLINE CHÍNH THỨC CỦA DOANH NGHIỆP
-- (2 Vòng + Giám sát Proctoring 7 lớp + Quy chế khóa tập trung của Admin)
-- Script SQL Server idempotent — an toàn chạy lặp nhiều lần trên SSMS
-- =========================================================================

-- 1. Bảng Đề Phỏng vấn Online Chính thức của Doanh nghiệp
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EnterpriseAssessments')
BEGIN
    CREATE TABLE [EnterpriseAssessments] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [CompanyID] INT NOT NULL,
        [RecruiterUserID] INT NOT NULL,
        [ApplicationID] INT NULL,
        [CandidateUserID] INT NOT NULL,
        [JobID] INT NULL,
        [Title] NVARCHAR(255) NOT NULL,
        [Status] NVARCHAR(30) NOT NULL CONSTRAINT [DF_EnterpriseAssessments_Status] DEFAULT (N'draft'),
        [TimeLimitMinutes] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_TimeLimit] DEFAULT (30),
        [MaxOutCount] TINYINT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_MaxOutCount] DEFAULT (3),
        [MaxOutSeconds] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_MaxOutSeconds] DEFAULT (30),
        [ExpiresAt] DATETIME2 NULL,
        [SentAt] DATETIME2 NULL,
        [StartedAt] DATETIME2 NULL,
        [SubmittedAt] DATETIME2 NULL,
        [SubmitReason] NVARCHAR(120) NULL,
        [Round1Score] INT NULL,
        [Round2Score] INT NULL,
        [OverallScore] INT NULL,
        [IntegrityScore] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_IntegrityScore] DEFAULT (100),
        [IntegrityVerdict] NVARCHAR(30) NOT NULL CONSTRAINT [DF_EnterpriseAssessments_IntegrityVerdict] DEFAULT (N'clean'),
        [OutOfFocusCount] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_OutOfFocusCount] DEFAULT (0),
        [TotalOutSeconds] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessments_TotalOutSeconds] DEFAULT (0),
        [ProctoringLogJson] NVARCHAR(MAX) NULL,
        [ViolationSnapshotsJson] NVARCHAR(MAX) NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_EnterpriseAssessments_CreatedAt] DEFAULT (GETUTCDATE()),
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_EnterpriseAssessments_UpdatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [FK_EnterpriseAssessments_Companies] FOREIGN KEY ([CompanyID])
            REFERENCES [Companies]([CompanyID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EnterpriseAssessments_Recruiter] FOREIGN KEY ([RecruiterUserID])
            REFERENCES [Users]([UserID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EnterpriseAssessments_Candidate] FOREIGN KEY ([CandidateUserID])
            REFERENCES [Users]([UserID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EnterpriseAssessments_Applications] FOREIGN KEY ([ApplicationID])
            REFERENCES [Applications]([ApplicationID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EnterpriseAssessments_Jobs] FOREIGN KEY ([JobID])
            REFERENCES [Jobs]([JobID]) ON DELETE NO ACTION
    );
    CREATE INDEX [IX_EnterpriseAssessments_Company_App_Id]
        ON [EnterpriseAssessments]([CompanyID], [ApplicationID], [Id] DESC);
    CREATE INDEX [IX_EnterpriseAssessments_Candidate_Status_Id]
        ON [EnterpriseAssessments]([CandidateUserID], [Status], [Id] DESC);
END;

-- 2. Bảng Câu hỏi Đề Phỏng vấn Online (gom từ 4 nguồn: github_live_code | github_qa | cv_deep | hr_custom)
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EnterpriseAssessmentQuestions')
BEGIN
    CREATE TABLE [EnterpriseAssessmentQuestions] (
        [Id] BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [AssessmentId] INT NOT NULL,
        [SourceType] NVARCHAR(30) NOT NULL CONSTRAINT [DF_EnterpriseAssessmentQuestions_Source] DEFAULT (N'hr_custom'),
        [RoundType] NVARCHAR(30) NOT NULL CONSTRAINT [DF_EnterpriseAssessmentQuestions_RoundType] DEFAULT (N'star_qa'),
        [RoundNumber] TINYINT NOT NULL CONSTRAINT [DF_EnterpriseAssessmentQuestions_RoundNum] DEFAULT (2),
        [SortOrder] INT NOT NULL CONSTRAINT [DF_EnterpriseAssessmentQuestions_SortOrder] DEFAULT (0),
        [Topic] NVARCHAR(180) NULL,
        [QuestionText] NVARCHAR(MAX) NOT NULL,
        [PayloadJson] NVARCHAR(MAX) NULL,
        [CandidateAnswerJson] NVARCHAR(MAX) NULL,
        [AiScore] INT NULL,
        [AiFeedback] NVARCHAR(MAX) NULL,
        [GradedAt] DATETIME2 NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_EnterpriseAssessmentQuestions_CreatedAt] DEFAULT (GETUTCDATE()),
        CONSTRAINT [FK_EnterpriseAssessmentQuestions_Assessment] FOREIGN KEY ([AssessmentId])
            REFERENCES [EnterpriseAssessments]([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_EnterpriseAssessmentQuestions_Assessment_Round]
        ON [EnterpriseAssessmentQuestions]([AssessmentId], [RoundNumber], [SortOrder]);
END;

-- 3. Bổ sung 2 cột Quy chế Chống gian lận PV Online Doanh nghiệp vào bảng InterviewConfigs (khóa tập trung cho Admin)
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewConfigs')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewConfigs') AND name = 'EnterpriseMaxOutCount')
        ALTER TABLE [InterviewConfigs] ADD [EnterpriseMaxOutCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_EntMaxOutCount] DEFAULT (3);

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewConfigs') AND name = 'EnterpriseMaxOutSeconds')
        ALTER TABLE [InterviewConfigs] ADD [EnterpriseMaxOutSeconds] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_EntMaxOutSec] DEFAULT (30);
END;
