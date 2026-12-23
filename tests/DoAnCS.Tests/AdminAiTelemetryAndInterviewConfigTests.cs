using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace DoAnCS.Tests
{
    public class AdminAiTelemetryAndInterviewConfigTests
    {
        private static AppDbContext CreateInMemoryDb(string name)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: name)
                .Options;
            return new AppDbContext(options);
        }

        [Fact]
        public void LlmTelemetryContext_RecordsAndConsumesRealTokensAndCosts()
        {
            LlmTelemetryContext.Clear();
            LlmTelemetryContext.RecordUsage("groq", "llama-3.3-70b-versatile", 1000, 500, 420, true);

            var snap = LlmTelemetryContext.TakeLastUsage();
            Assert.NotNull(snap);
            Assert.Equal("groq", snap!.Provider);
            Assert.Equal("llama-3.3-70b-versatile", snap.ModelName);
            Assert.Equal(1000, snap.PromptTokens);
            Assert.Equal(500, snap.CompletionTokens);
            Assert.Equal(1500, snap.TotalTokens);
            Assert.Equal(420, snap.LatencyMs);
            Assert.True(snap.EstimatedCostUsd > 0m);
            Assert.Null(LlmTelemetryContext.TakeLastUsage());

            // Ollama local luôn có chi phí $0
            Assert.Equal(0m, LlmTelemetryContext.EstimateCostUsd("ollama", "qwen2.5:3b", 50000, 20000));
        }

        [Fact]
        public void LlmTelemetryContext_ParseFallbackOrder_EnforcesFreeTierSeparation()
        {
            const string customOrder = "deepseek,claude,groq,ollama,grok,gemini";

            var freeChain = LlmTelemetryContext.ParseFallbackOrder(customOrder, isPro: false);
            Assert.Equal(new[] { "groq", "ollama", "gemini" }, freeChain);

            var proChain = LlmTelemetryContext.ParseFallbackOrder(customOrder, isPro: true);
            Assert.Equal(new[] { "deepseek", "claude", "groq", "ollama", "grok", "gemini" }, proChain);
        }

        [Fact]
        public async Task AiConfigDatabaseInitializer_SeedsInterviewConfigAndFallbackOrder_OnInMemory()
        {
            await using var db = CreateInMemoryDb(nameof(AiConfigDatabaseInitializer_SeedsInterviewConfigAndFallbackOrder_OnInMemory));
            await AiConfigDatabaseInitializer.EnsureSchemaAndSeedAsync(db);

            var geminiCfg = await db.GeminiConfigs.FirstOrDefaultAsync(x => x.Id == 1);
            Assert.NotNull(geminiCfg);
            Assert.False(string.IsNullOrWhiteSpace(geminiCfg!.FallbackOrderJson));

            var ivCfg = await db.InterviewConfigs.FirstOrDefaultAsync(x => x.Id == 1);
            Assert.NotNull(ivCfg);
            Assert.Equal(70, ivCfg!.PassThresholdPercent);
        }

        [Fact]
        public async Task InterviewConfigService_SavesClampsInvalidatesCacheAndSyncsEmotionToggle()
        {
            await using var db = CreateInMemoryDb(nameof(InterviewConfigService_SavesClampsInvalidatesCacheAndSyncsEmotionToggle));
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var cfgRoot = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Interview:EnableEmotionTracking"] = "true" })
                .Build();
            var emotionStub = new FakeEmotionConfigService();
            var service = new InterviewConfigService(db, cache, emotionStub);

            var initial = await service.GetAsync();
            Assert.Equal(70, initial.PassThresholdPercent);

            var saved = await service.SaveAsync(new InterviewConfigUpdateRequest
            {
                QuizQuestionCount = 15,
                QuizMaxQuestionCount = 10, // Cố tình nhỏ hơn default để kiểm tra clamp
                QuizMinutesPerQuestion = 1.5m,
                CodeQuestionCount = 4,
                CodeMaxQuestionCount = 6,
                CodeMinutesPerQuestion = 7.5m,
                CaseQuestionCount = 2,
                CaseMaxQuestionCount = 4,
                CaseMinutesPerQuestion = 5.0m,
                StarQuestionCount = 5,
                StarMaxQuestionCount = 8,
                StarMinutesPerQuestion = 3.5m,
                PassThresholdPercent = 80,
                MaxRetriesPerRun = 2,
                DailySessionLimit = 6,
                LevelPromoteThreshold = 75,
                LevelDemoteThreshold = 90, // Sai logic -> phải tự clamp < LevelPromoteThreshold
                LevelStreakRequired = 3,
                RequireMultiRound = true,
                EnableEmotionTracking = false
            }, adminUserId: 99);

            Assert.Equal(10, saved.QuizQuestionCount);
            Assert.Equal(15, saved.QuizDurationMinutes); // ceil(10 * 1.5)
            Assert.Equal(30, saved.CodeDurationMinutes); // ceil(4 * 7.5)
            Assert.Equal(80, saved.PassThresholdPercent);
            Assert.Equal(6, saved.DailySessionLimit);
            Assert.True(saved.LevelDemoteThreshold < saved.LevelPromoteThreshold);
            Assert.False(saved.EnableEmotionTracking);
            Assert.False(emotionStub.IsEmotionTrackingEnabled());

            // Cache phải trả ngay giá trị mới sau SaveAsync
            var reloaded = await service.GetAsync();
            Assert.Equal(80, reloaded.PassThresholdPercent);
            Assert.True(reloaded.RequireMultiRound);
        }

        [Fact]
        public async Task AiQuotaService_RecordUsageAsync_PersistsRealTelemetrySnapshot()
        {
            await using var db = CreateInMemoryDb(nameof(AiQuotaService_RecordUsageAsync_PersistsRealTelemetrySnapshot));
            db.GeminiConfigs.Add(new GeminiConfig { Id = 1, TotalTokensUsed = 100 });
            await db.SaveChangesAsync();

            var quota = new AiQuotaService(db);
            LlmTelemetryContext.RecordUsage("deepseek", "deepseek-chat", 1200, 350, 890, true);
            await quota.RecordUsageAsync(1, "deep_ats_match", "cv text", "ats result", usedTokens: 9999, apiProvider: "DeepSeek");

            var log = await db.AILogs.FirstAsync();
            Assert.Equal(1200, log.PromptTokens);
            Assert.Equal(350, log.CompletionTokens);
            Assert.Equal(1550, log.UsedTokens);
            Assert.Equal(890, log.LatencyMs);
            Assert.Equal("deepseek-chat", log.ModelName);
            Assert.True(log.EstimatedCostUsd > 0m);
            Assert.True(log.IsSuccess);

            var cfg = await db.GeminiConfigs.FirstAsync(x => x.Id == 1);
            Assert.Equal(1650, cfg.TotalTokensUsed);
        }

        [Fact]
        public async Task SystemTelemetryService_AggregatesRangesPercentilesAndAlerts()
        {
            await using var db = CreateInMemoryDb(nameof(SystemTelemetryService_AggregatesRangesPercentilesAndAlerts));
            var now = DateTime.Now;
            db.AILogs.AddRange(
                new AILog { RequestType = "rewrite", ApiProvider = "Groq", ModelName = "llama-3.1-8b-instant", PromptTokens = 200, CompletionTokens = 100, UsedTokens = 300, LatencyMs = 400, EstimatedCostUsd = 0.0001m, IsSuccess = true, CreatedAt = now.AddHours(-1) },
                new AILog { RequestType = "rewrite", ApiProvider = "Groq", ModelName = "llama-3.1-8b-instant", PromptTokens = 300, CompletionTokens = 150, UsedTokens = 450, LatencyMs = 600, EstimatedCostUsd = 0.0002m, IsSuccess = true, CreatedAt = now.AddHours(-2) },
                new AILog { RequestType = "translate", ApiProvider = "Ollama", ModelName = "qwen2.5:3b", PromptTokens = 500, CompletionTokens = 250, UsedTokens = 750, LatencyMs = 1200, EstimatedCostUsd = 0m, IsSuccess = true, CreatedAt = now.AddHours(-3) },
                new AILog { RequestType = "star", ApiProvider = "Gemini", ModelName = "gemini-3.5-flash-lite", PromptTokens = 0, CompletionTokens = 0, UsedTokens = 0, LatencyMs = 2000, EstimatedCostUsd = 0m, IsSuccess = false, ErrorMessage = "HTTP 400", CreatedAt = now.AddHours(-4) },
                new AILog { RequestType = "star", ApiProvider = "Gemini", ModelName = "gemini-3.5-flash-lite", PromptTokens = 0, CompletionTokens = 0, UsedTokens = 0, LatencyMs = 18000, EstimatedCostUsd = 0m, IsSuccess = false, ErrorMessage = "Timeout", CreatedAt = now.AddHours(-5) },
                new AILog { RequestType = "old_log", ApiProvider = "Groq", ModelName = "old", PromptTokens = 1000, CompletionTokens = 1000, UsedTokens = 2000, LatencyMs = 500, EstimatedCostUsd = 0.01m, IsSuccess = true, CreatedAt = now.AddDays(-10) }
            );
            await db.SaveChangesAsync();

            var cfgRoot = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Ollama:Enabled"] = "false",
                    ["PythonAi:BaseUrl"] = "http://127.0.0.1:19999"
                })
                .Build();
            var service = new SystemTelemetryService(db, new StubHttpClientFactory(), new FakeEncryptionService(), cfgRoot);

            var dash24h = await service.GetDashboardAsync("24h");
            Assert.Equal(5, dash24h.Summary.TotalCalls);
            Assert.Equal(2, dash24h.Summary.FailedCalls);
            Assert.Equal(40.0, dash24h.Summary.ErrorRate);
            Assert.Equal(1500, dash24h.Summary.TotalTokens);
            Assert.Equal(24, dash24h.Timeline.Count);
            Assert.Contains(dash24h.Alerts, a => a.Title.Contains("Tỷ lệ lỗi AI cao"));
            Assert.Contains(dash24h.Alerts, a => a.Title.Contains("Python AiMatchService ngoại tuyến"));

            var dash30d = await service.GetDashboardAsync("30d");
            Assert.Equal(6, dash30d.Summary.TotalCalls);
            Assert.Equal(30, dash30d.Timeline.Count);
        }

        private sealed class FakeEmotionConfigService : IInterviewEmotionConfigService
        {
            private bool _enabled = true;
            public bool IsEmotionTrackingEnabled() => _enabled;
            public void SetEmotionTrackingEnabled(bool enabled) => _enabled = enabled;
        }

        private sealed class FakeEncryptionService : IEncryptionService
        {
            public string Encrypt(string plainText) => plainText;
            public string Decrypt(string cipherText) => cipherText;
        }

        private sealed class StubHttpClientFactory : IHttpClientFactory
        {
            public HttpClient CreateClient(string name) => new(new AlwaysFailHandler());
        }

        private sealed class AlwaysFailHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}
