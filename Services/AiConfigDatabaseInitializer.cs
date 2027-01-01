using System;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    /// <summary>
    /// Đồng bộ tự động schema bảng GeminiConfigs cho kiến trúc AI Đa nhà cung cấp (Multi-Provider)
    /// Chạy idempotent mỗi khi khởi động ứng dụng để mọi máy trong nhóm tự có đủ cột mới.
    /// </summary>
    public static class AiConfigDatabaseInitializer
    {
        public static async Task EnsureSchemaAndSeedAsync(AppDbContext context)
        {
            if (context.Database.IsRelational())
            {
                const string alterSql = @"
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'GeminiConfigs')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'DeepSeekApiKey')
        ALTER TABLE [GeminiConfigs] ADD [DeepSeekApiKey] NVARCHAR(MAX) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'GrokApiKey')
        ALTER TABLE [GeminiConfigs] ADD [GrokApiKey] NVARCHAR(MAX) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'ClaudeApiKey')
        ALTER TABLE [GeminiConfigs] ADD [ClaudeApiKey] NVARCHAR(MAX) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'GitHubApiKey')
        ALTER TABLE [GeminiConfigs] ADD [GitHubApiKey] NVARCHAR(MAX) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'EnableCloudFallback')
        ALTER TABLE [GeminiConfigs] ADD [EnableCloudFallback] BIT NOT NULL CONSTRAINT [DF_GeminiConfigs_EnableCloudFallback] DEFAULT 1;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'FallbackOrderJson')
        ALTER TABLE [GeminiConfigs] ADD [FallbackOrderJson] NVARCHAR(200) NULL;
END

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
END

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
        [EnterpriseMaxOutCount] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_EntMaxOutCount] DEFAULT (3),
        [EnterpriseMaxOutSeconds] INT NOT NULL CONSTRAINT [DF_InterviewConfigs_EntMaxOutSec] DEFAULT (30),
        [UpdatedBy] INT NULL,
        [UpdatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_InterviewConfigs_UpdatedAt] DEFAULT (GETUTCDATE())
    );
END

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
END

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewSessions')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewSessions') AND name = 'RunId')
        ALTER TABLE [InterviewSessions] ADD [RunId] INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewSessions') AND name = 'RoundNumber')
        ALTER TABLE [InterviewSessions] ADD [RoundNumber] INT NULL;

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE object_id = OBJECT_ID('InterviewSessions') AND name = 'IX_InterviewSessions_RunId')
        CREATE INDEX [IX_InterviewSessions_RunId] ON [InterviewSessions]([RunId]);
END";

                await context.Database.ExecuteSqlRawAsync(alterSql);
            }

            // Đảm bảo luôn tồn tại bản ghi cấu hình AI mặc định Id = 1
            var config = await context.GeminiConfigs.FirstOrDefaultAsync(c => c.Id == 1);
            if (config == null)
            {
                context.GeminiConfigs.Add(new GeminiConfig
                {
                    Id = 1,
                    ModelName = "groq::openai/gpt-oss-20b",
                    ProModelName = "groq::openai/gpt-oss-120b",
                    Temperature = 0.7,
                    ProTemperature = 0.9,
                    MaxOutputTokens = 2048,
                    ProMaxOutputTokens = 4096,
                    UserRateLimit = 10,
                    ProUserRateLimit = 50,
                    TopCandidatesCount = 10,
                    EnableCloudFallback = true,
                    FallbackOrderJson = LlmTelemetryContext.DefaultFallbackOrderCsv
                });
                await context.SaveChangesAsync();
            }
            else
            {
                // Tự động chuẩn hóa các model ID đã bị hãng tắt (retired) và khóa Tier FREE chỉ dùng nhóm hãng miễn phí
                bool updated = false;
                var normalizedFree = AiProviderCatalog.NormalizeForTier(config.ModelName, isPro: false);
                if (!string.Equals(config.ModelName, normalizedFree, StringComparison.Ordinal))
                {
                    config.ModelName = normalizedFree;
                    updated = true;
                }

                var normalizedPro = AiProviderCatalog.NormalizeForTier(config.ProModelName, isPro: true);
                if (!string.Equals(config.ProModelName, normalizedPro, StringComparison.Ordinal))
                {
                    config.ProModelName = normalizedPro;
                    updated = true;
                }

                if (string.IsNullOrWhiteSpace(config.FallbackOrderJson))
                {
                    config.FallbackOrderJson = LlmTelemetryContext.DefaultFallbackOrderCsv;
                    updated = true;
                }

                if (updated)
                {
                    await context.SaveChangesAsync();
                }
            }

            // Đảm bảo bản ghi cấu hình phỏng vấn động đơn nhất Id = 1 tồn tại
            if (!await context.InterviewConfigs.AnyAsync(c => c.Id == 1))
            {
                context.InterviewConfigs.Add(new InterviewConfig { Id = 1, UpdatedAt = DateTime.UtcNow });
                await context.SaveChangesAsync();
            }
        }
    }
}
