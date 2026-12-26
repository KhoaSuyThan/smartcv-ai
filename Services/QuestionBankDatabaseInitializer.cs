using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    /// <summary>
    /// Đồng bộ schema SQL Server idempotent cho SMARTCV-81 &amp; SMARTCV-82 (QuestionBankItems, QuestionReports,
    /// StudentTrackLevels, 3 cột mở rộng InterviewRuns) và tự động nạp kho 698 đề chuẩn hóa (543 đề gốc + 155 đề mở rộng).
    /// Tuyệt đối không ghi đè các bản ghi đã tồn tại để bảo toàn chỉnh sửa của Admin.
    /// </summary>
    public static class QuestionBankDatabaseInitializer
    {
        private static readonly JsonSerializerOptions JsonReadOpts = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private static readonly JsonSerializerOptions JsonWriteOpts = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public static async Task EnsureSchemaAndSeedAsync(
            AppDbContext context,
            string contentRootPath,
            IInterviewQuestionBankService? bankService = null,
            ILogger? logger = null,
            CancellationToken ct = default)
        {
            if (context.Database.IsRelational())
            {
                const string ddlSql = @"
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
END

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
END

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
END

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'InterviewRuns')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewRuns') AND name = 'TargetTrackKey')
        ALTER TABLE [InterviewRuns] ADD [TargetTrackKey] NVARCHAR(40) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewRuns') AND name = 'DifficultyLevel')
        ALTER TABLE [InterviewRuns] ADD [DifficultyLevel] TINYINT NOT NULL CONSTRAINT [DF_InterviewRuns_DifficultyLevel] DEFAULT (1);

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('InterviewRuns') AND name = 'LevelOutcomeJson')
        ALTER TABLE [InterviewRuns] ADD [LevelOutcomeJson] NVARCHAR(MAX) NULL;
END

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('InterviewSessions')
      AND name = 'ResumeID'
      AND is_nullable = 0
)
BEGIN
    ALTER TABLE [InterviewSessions] ALTER COLUMN [ResumeID] INT NULL;
END";
                await context.Database.ExecuteSqlRawAsync(ddlSql, ct);
            }

            await SeedQuestionBankItemsAsync(context, contentRootPath, logger, ct);

            if (bankService != null)
            {
                await bankService.ReloadFromDatabaseAsync(context, ct);
            }
        }

        public static async Task SeedQuestionBankItemsAsync(
            AppDbContext context,
            string contentRootPath,
            ILogger? logger = null,
            CancellationToken ct = default)
        {
            string bankDir = Path.Combine(contentRootPath, "Data", "InterviewBanks");
            if (!Directory.Exists(bankDir))
            {
                logger?.LogWarning("[QuestionBankInit] Không tìm thấy thư mục ngân hàng đề tại {Dir}", bankDir);
                return;
            }

            var existingKeys = new HashSet<string>(
                await context.QuestionBankItems.AsNoTracking().Select(x => x.ExternalKey).ToListAsync(ct),
                StringComparer.OrdinalIgnoreCase);

            var toInsert = new List<QuestionBankItem>();
            DateTime now = DateTime.UtcNow;

            static string Clip(string? s, int max)
            {
                string val = (s ?? string.Empty).Trim();
                return val.Length <= max ? val : val[..max];
            }

            void TryAdd(
                string externalKey,
                string bankType,
                string trackKey,
                string topic,
                byte difficulty,
                string bloomLevel,
                List<string>? tags,
                string payloadJson,
                string sourceName,
                string sourceUrl)
            {
                string key = Clip(externalKey, 80);
                if (string.IsNullOrWhiteSpace(key) || existingKeys.Contains(key)) return;
                existingKeys.Add(key);

                var safeTags = tags ?? new List<string>();
                byte safeDiff = Math.Clamp(difficulty, (byte)1, (byte)3);

                toInsert.Add(new QuestionBankItem
                {
                    ExternalKey = key,
                    BankType = Clip(bankType, 20),
                    TrackKey = AdaptiveLevelService.ResolveTrackKey(trackKey, safeTags, topic),
                    Topic = Clip(string.IsNullOrWhiteSpace(topic) ? "Kiến thức CNTT" : topic, 120),
                    Difficulty = safeDiff,
                    BloomLevel = Clip(string.IsNullOrWhiteSpace(bloomLevel) ? AdaptiveLevelService.DefaultBloomForDifficulty(safeDiff) : bloomLevel, 20),
                    TagsJson = JsonSerializer.Serialize(safeTags),
                    PayloadJson = payloadJson,
                    SourceName = Clip(sourceName, 160),
                    SourceUrl = Clip(sourceUrl, 500),
                    OriginType = QuestionBankItem.OriginSeed,
                    Status = QuestionBankItem.StatusApproved,
                    ReviewedAt = now,
                    ReviewNote = "Đề gốc chuẩn hóa từ kho tài liệu chính thống.",
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }

            // 1. 300 câu Trắc nghiệm IT (mcq_it_bank.json)
            foreach (var item in ReadJsonList<McqBankItem>(bankDir, "mcq_it_bank.json", logger))
            {
                string tk = AdaptiveLevelService.ResolveTrackKey(item.Track, item.Tags, item.Topic);
                byte diff = AdaptiveLevelService.NormalizeDifficulty(item.Difficulty, 2);
                var (srcName, srcUrl) = AdaptiveLevelService.GetCanonicalSourceForTrack(tk, "mcq");
                TryAdd(item.Id, "mcq", tk, item.Topic, diff, AdaptiveLevelService.DefaultBloomForDifficulty(diff),
                    item.Tags, JsonSerializer.Serialize(item, JsonWriteOpts), srcName, srcUrl);
            }

            // 2. 35 bài Code JS (giữ nguyên toàn bộ test case ẩn SMARTCV-86)
            foreach (var item in ReadJsonList<CodeJsBankItem>(bankDir, "code_js_bank.json", logger))
            {
                string tk = AdaptiveLevelService.ResolveTrackKey(null, item.Tags, "javascript " + item.Title);
                byte diff = AdaptiveLevelService.NormalizeDifficulty(item.Difficulty, 2);
                var (srcName, srcUrl) = AdaptiveLevelService.GetCanonicalSourceForTrack(tk, "code_js");
                TryAdd(item.Id, "code_js", tk, item.Title, diff, AdaptiveLevelService.DefaultBloomForDifficulty(diff),
                    item.Tags, JsonSerializer.Serialize(item, JsonWriteOpts), srcName, srcUrl);
            }

            // 3. 30 bài Code Python (giữ nguyên toàn bộ test case ẩn SMARTCV-86)
            foreach (var item in ReadJsonList<CodeJsBankItem>(bankDir, "code_python_bank.json", logger))
            {
                string tk = item.Tags.Any(t => t.Equals("AI", StringComparison.OrdinalIgnoreCase) || t.Equals("ML", StringComparison.OrdinalIgnoreCase))
                    ? "ai-qa-mobile"
                    : "python";
                byte diff = AdaptiveLevelService.NormalizeDifficulty(item.Difficulty, 2);
                var (srcName, srcUrl) = AdaptiveLevelService.GetCanonicalSourceForTrack(tk, "code_python");
                TryAdd(item.Id, "code_python", tk, item.Title, diff, AdaptiveLevelService.DefaultBloomForDifficulty(diff),
                    item.Tags, JsonSerializer.Serialize(item, JsonWriteOpts), srcName, srcUrl);
            }

            // 4. 30 bài Code SQL (giữ nguyên bộ dữ liệu ẩn hiddenSetupSql / hiddenExpectedRows của SMARTCV-86)
            foreach (var item in ReadJsonList<CodeSqlBankItem>(bankDir, "code_sql_bank.json", logger))
            {
                byte diff = AdaptiveLevelService.NormalizeDifficulty(item.Difficulty, 2);
                var (srcName, srcUrl) = AdaptiveLevelService.GetCanonicalSourceForTrack("sql-db", "code_sql");
                TryAdd(item.Id, "code_sql", "sql-db", item.Title, diff, AdaptiveLevelService.DefaultBloomForDifficulty(diff),
                    item.Tags, JsonSerializer.Serialize(item, JsonWriteOpts), srcName, srcUrl);
            }

            // 5. 85 bài Săn lỗi BugHunt
            foreach (var item in ReadJsonList<BugHuntBankItem>(bankDir, "bughunt_bank.json", logger))
            {
                string tk = AdaptiveLevelService.ResolveTrackKey(null, item.Tags, $"{item.Language} {item.Title}");
                byte diff = AdaptiveLevelService.NormalizeDifficulty(item.Difficulty, 2);
                var (srcName, srcUrl) = AdaptiveLevelService.GetCanonicalSourceForTrack(tk, "bughunt");
                TryAdd(item.Id, "bughunt", tk, item.Title, diff, AdaptiveLevelService.DefaultBloomForDifficulty(diff),
                    item.Tags, JsonSerializer.Serialize(item, JsonWriteOpts), srcName, srcUrl);
            }

            // 6. 63 Tình huống Case Study sẵn có của DoAnWeb
            foreach (var item in ReadJsonList<CaseStudyBankItem>(bankDir, "casestudy_bank.json", logger))
            {
                string tk = AdaptiveLevelService.ResolveTrackKey(null, item.Tags, $"{item.Title} {item.Context}");
                byte diff = AdaptiveLevelService.NormalizeDifficulty(item.Difficulty, 2);
                var (srcName, srcUrl) = AdaptiveLevelService.GetCanonicalSourceForTrack(tk, "casestudy");
                TryAdd(item.Id, "casestudy", tk, item.Title, diff, AdaptiveLevelService.DefaultBloomForDifficulty(diff),
                    item.Tags, JsonSerializer.Serialize(item, JsonWriteOpts), srcName, srcUrl);
            }

            // 7. 155 câu mở rộng Giai đoạn 2 (seed_expansion_p2.json) đã gắn nguồn gốc & Bloom
            string expPath = Path.Combine(bankDir, "seed_expansion_p2.json");
            if (File.Exists(expPath))
            {
                try
                {
                    string expRaw = await File.ReadAllTextAsync(expPath, ct);
                    using var doc = JsonDocument.Parse(expRaw);
                    if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in doc.RootElement.EnumerateArray())
                        {
                            if (el.ValueKind != JsonValueKind.Object) continue;
                            string extKey = el.TryGetProperty("externalKey", out var ek) ? (ek.GetString() ?? string.Empty) : string.Empty;
                            string bankType = el.TryGetProperty("bankType", out var bt) ? (bt.GetString() ?? "mcq") : "mcq";
                            string trackKey = el.TryGetProperty("trackKey", out var tk) ? (tk.GetString() ?? "dotnet") : "dotnet";
                            string topic = el.TryGetProperty("topic", out var tp) ? (tp.GetString() ?? "Kiến thức CNTT") : "Kiến thức CNTT";

                            byte diff = 2;
                            if (el.TryGetProperty("difficulty", out var dp))
                            {
                                diff = dp.ValueKind == JsonValueKind.Number
                                    ? (byte)Math.Clamp(dp.GetInt32(), 1, 3)
                                    : AdaptiveLevelService.NormalizeDifficulty(dp.GetString(), 2);
                            }

                            string bloom = el.TryGetProperty("bloomLevel", out var bl)
                                ? (bl.GetString() ?? AdaptiveLevelService.DefaultBloomForDifficulty(diff))
                                : AdaptiveLevelService.DefaultBloomForDifficulty(diff);

                            var tags = new List<string>();
                            if (el.TryGetProperty("tags", out var tg) && tg.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var t in tg.EnumerateArray())
                                {
                                    string? tv = t.GetString();
                                    if (!string.IsNullOrWhiteSpace(tv)) tags.Add(tv.Trim());
                                }
                            }

                            var canon = AdaptiveLevelService.GetCanonicalSourceForTrack(trackKey, bankType);
                            string srcName = el.TryGetProperty("sourceName", out var sn) && !string.IsNullOrWhiteSpace(sn.GetString())
                                ? sn.GetString()!
                                : canon.SourceName;
                            string srcUrl = el.TryGetProperty("sourceUrl", out var su) && !string.IsNullOrWhiteSpace(su.GetString())
                                ? su.GetString()!
                                : canon.SourceUrl;

                            string payloadJson = "{}";
                            if (el.TryGetProperty("payload", out var pl) && pl.ValueKind == JsonValueKind.Object)
                            {
                                // Chuyển đổi chuẩn hóa CaseStudy từ định dạng seed_expansion (prompt/rubric/outcome) sang CaseStudyBankItem của DoAnWeb
                                payloadJson = bankType.Equals("casestudy", StringComparison.OrdinalIgnoreCase)
                                    ? NormalizeCaseStudyPayloadJson(pl, extKey, topic, diff, tags)
                                    : pl.GetRawText();
                            }

                            TryAdd(extKey, bankType, trackKey, topic, diff, bloom, tags, payloadJson, srcName, srcUrl);
                        }
                    }
                }
                catch (Exception ex)
                {
                    logger?.LogWarning(ex, "[QuestionBankInit] Lỗi nạp seed_expansion_p2.json");
                }
            }

            if (toInsert.Count > 0)
            {
                context.QuestionBankItems.AddRange(toInsert);
                await context.SaveChangesAsync(ct);
                logger?.LogInformation("[QuestionBankInit] Đã nạp mới {Added} câu hỏi vào QuestionBankItems (tổng: {Total}).",
                    toInsert.Count, existingKeys.Count);
            }
        }

        /// <summary>
        /// Chuẩn hóa payload CaseStudy từ cả 2 định dạng (DoAnWeb native và hutech seed_expansion_p2)
        /// về đúng schema CaseStudyBankItem của DoAnWeb để GradeCaseStudy &amp; PracticeCaseStudy.cshtml dùng mượt 100%.
        /// </summary>
        public static string NormalizeCaseStudyPayloadJson(
            JsonElement payloadEl,
            string fallbackId,
            string fallbackTitle,
            byte difficulty,
            List<string> fallbackTags)
        {
            // Nếu đã có trường steps[].question theo chuẩn DoAnWeb thì giữ nguyên
            if (payloadEl.TryGetProperty("steps", out var stArr)
                && stArr.ValueKind == JsonValueKind.Array
                && stArr.GetArrayLength() > 0
                && stArr[0].TryGetProperty("question", out _))
            {
                return payloadEl.GetRawText();
            }

            string id = payloadEl.TryGetProperty("id", out var idp) && !string.IsNullOrWhiteSpace(idp.GetString())
                ? idp.GetString()!
                : fallbackId;
            string title = payloadEl.TryGetProperty("title", out var tlp) && !string.IsNullOrWhiteSpace(tlp.GetString())
                ? tlp.GetString()!
                : fallbackTitle;
            string domain = payloadEl.TryGetProperty("domain", out var dmp) && !string.IsNullOrWhiteSpace(dmp.GetString())
                ? dmp.GetString()!
                : (payloadEl.TryGetProperty("industry", out var ind) && !string.IsNullOrWhiteSpace(ind.GetString()) ? ind.GetString()! : "Công nghệ thông tin");
            string context = payloadEl.TryGetProperty("context", out var ctx) ? (ctx.GetString() ?? string.Empty) : string.Empty;

            var constraints = new List<string>();
            if (payloadEl.TryGetProperty("constraints", out var cArr) && cArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var c in cArr.EnumerateArray())
                {
                    string? cv = c.GetString();
                    if (!string.IsNullOrWhiteSpace(cv)) constraints.Add(cv.Trim());
                }
            }
            if (constraints.Count == 0)
            {
                constraints.Add("Đảm bảo hệ thống hoạt động ổn định, không gián đoạn dịch vụ hiện hành.");
                constraints.Add("Cân bằng giữa tính khả thi triển khai nhanh và khả năng bảo trì dài hạn.");
                constraints.Add("Kiểm soát rủi ro bảo mật, toàn vẹn dữ liệu và hiệu năng khi lưu lượng tăng.");
            }

            var steps = new List<CaseStudyStepItem>();
            if (payloadEl.TryGetProperty("steps", out var rawSteps) && rawSteps.ValueKind == JsonValueKind.Array)
            {
                foreach (var rs in rawSteps.EnumerateArray())
                {
                    string qText = rs.TryGetProperty("question", out var qp) ? (qp.GetString() ?? string.Empty)
                        : (rs.TryGetProperty("prompt", out var pp) ? (pp.GetString() ?? string.Empty) : string.Empty);
                    var step = new CaseStudyStepItem { Question = qText.Trim() };

                    if (rs.TryGetProperty("options", out var rawOpts) && rawOpts.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var ro in rawOpts.EnumerateArray())
                        {
                            string oText = ro.TryGetProperty("text", out var ot) ? (ot.GetString() ?? string.Empty) : string.Empty;
                            int baseScore = ro.TryGetProperty("score", out var sc) && sc.ValueKind == JsonValueKind.Number ? sc.GetInt32() : 50;

                            int analysis = baseScore, feasibility = baseScore, risk = baseScore, impact = baseScore;
                            if (ro.TryGetProperty("rubric", out var rub) && rub.ValueKind == JsonValueKind.Object)
                            {
                                if (rub.TryGetProperty("analysis", out var a) && a.ValueKind == JsonValueKind.Number) analysis = a.GetInt32();
                                if (rub.TryGetProperty("feasibility", out var f) && f.ValueKind == JsonValueKind.Number) feasibility = f.GetInt32();
                                if (rub.TryGetProperty("risk", out var r) && r.ValueKind == JsonValueKind.Number) risk = r.GetInt32();
                                if (rub.TryGetProperty("impact", out var im) && im.ValueKind == JsonValueKind.Number) impact = im.GetInt32();
                            }

                            string outcome = ro.TryGetProperty("outcome", out var oc) ? (oc.GetString() ?? string.Empty) : string.Empty;
                            string feedback = ro.TryGetProperty("feedback", out var fb) ? (fb.GetString() ?? string.Empty) : string.Empty;
                            string consequence = string.IsNullOrWhiteSpace(feedback)
                                ? outcome
                                : (string.IsNullOrWhiteSpace(outcome) ? feedback : $"{outcome} {feedback}");

                            step.Options.Add(new CaseStudyOptionItem
                            {
                                Text = oText.Trim(),
                                Scores = new CaseStudyOptionScore
                                {
                                    Analysis = Math.Clamp(analysis, 0, 100),
                                    Feasibility = Math.Clamp(feasibility, 0, 100),
                                    Risk = Math.Clamp(risk, 0, 100),
                                    Impact = Math.Clamp(impact, 0, 100)
                                },
                                Consequence = consequence.Trim()
                            });
                        }
                    }

                    if (step.Options.Count > 0) steps.Add(step);
                }
            }

            string bestSummary = payloadEl.TryGetProperty("bestSummary", out var bs) && !string.IsNullOrWhiteSpace(bs.GetString())
                ? bs.GetString()!
                : "Ưu tiên khoanh vùng nguyên nhân gốc có bằng chứng, triển khai giải pháp khả thi ít rủi ro và bổ sung cơ chế giám sát/phòng ngừa dài hạn.";

            var normalized = new CaseStudyBankItem
            {
                Id = id,
                Title = title,
                Domain = domain,
                Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(difficulty),
                Tags = fallbackTags,
                Context = context,
                Constraints = constraints,
                Steps = steps,
                BestSummary = bestSummary
            };

            return JsonSerializer.Serialize(normalized, JsonWriteOpts);
        }

        private static List<T> ReadJsonList<T>(string dir, string fileName, ILogger? logger)
        {
            string path = Path.Combine(dir, fileName);
            if (!File.Exists(path)) return new List<T>();
            try
            {
                string raw = File.ReadAllText(path);
                return JsonSerializer.Deserialize<List<T>>(raw, JsonReadOpts) ?? new List<T>();
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "[QuestionBankInit] Lỗi đọc file {File}", fileName);
                return new List<T>();
            }
        }
    }
}
