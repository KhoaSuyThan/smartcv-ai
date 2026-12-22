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
END";

            await context.Database.ExecuteSqlRawAsync(alterSql);

            // Đảm bảo luôn tồn tại bản ghi cấu hình mặc định Id = 1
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
                    EnableCloudFallback = true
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

                if (updated)
                {
                    await context.SaveChangesAsync();
                }
            }
        }
    }
}
