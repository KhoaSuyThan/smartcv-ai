using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    public interface IInterviewQuestionBankService
    {
        int McqPoolCount { get; }
        int CodeAndBugHuntPoolCount { get; }
        int CaseStudyPoolCount { get; }
        int TotalPoolCount { get; }
        bool IsLoadedFromDatabase { get; }

        IReadOnlyList<InterviewTrackOption> GetTrackOptions();
        InterviewTrackOption? FindTrack(string? key);
        Task ReloadFromDatabaseAsync(AppDbContext db, CancellationToken ct = default);

        List<string> ExtractRelevantTags(string contextText);
        List<QuizQuestionDto> SelectQuizQuestions(int count, string contextText, out List<string> detectedTags);
        List<QuizQuestionDto> SelectQuizQuestions(int count, string contextText, out List<string> detectedTags, byte targetLevel, string? trackKey = null);
        List<QuizQuestionDto> SelectWeakTopicDrillQuestions(List<string> weakTopics, string? trackKey, HashSet<string>? excludeBankIds, int count, byte targetLevel = 1);

        List<CodeChallengeStoredItem> SelectCodeAndBugHuntItems(int count, string contextText, out List<string> detectedTags);
        List<CodeChallengeStoredItem> SelectCodeAndBugHuntItems(int count, string contextText, out List<string> detectedTags, byte targetLevel, string? trackKey = null);

        List<CaseStudyBankItem> SelectCaseStudyItems(int count, string contextText, out List<string> detectedTags);
        List<CaseStudyBankItem> SelectCaseStudyItems(int count, string contextText, out List<string> detectedTags, byte targetLevel, string? trackKey = null);

        (int score, string feedback) GradeCodeChallenge(CodeChallengeStoredItem stored, CodeSubmissionItemDto? submission);
        (int score, string feedback, CaseStudyOptionScore avgPillars) GradeCaseStudy(CaseStudyBankItem stored, CaseStudyAnswerItemDto? submission);

        List<StudyResourceItem> GetStudyResourcesForTopics(IEnumerable<string> weakTopics, int maxResults = 6, string? targetRole = null, string? trackKey = null);
        StudyRoadmapPayload BuildSevenDayRoadmap(List<string> weakTopics, List<StudyResourceItem> resources, byte targetLevel, string targetRole, int promoteThreshold = 70);
    }

    /// <summary>
    /// Singleton quản lý Ngân hàng Đề luyện phỏng vấn thuần IT (680+ bài, duyệt 2 bước):
    /// - Nguồn chính: bảng QuestionBankItems trong SQL Server, CHỈ nạp câu Status == "approved"
    ///   (chặn tuyệt đối draft / rejected / needs_review khỏi phòng thi).
    /// - Fallback tự động: 6 file JSON gốc + seed_expansion_p2.json khi khởi động hoặc test offline.
    /// - Hỗ trợ ma trận phân bổ độ khó 3 bậc (Cơ bản 70/30/0 · Khá 20/60/20 · Giỏi 0/35/65),
    ///   ôn nhanh chủ đề yếu 5 câu, lộ trình 7 ngày và bảo toàn chấm SQL 2 bộ dữ liệu ẩn SMARTCV-86.
    /// </summary>
    public class InterviewQuestionBankService : IInterviewQuestionBankService
    {
        private sealed record BankEntry<T>(
            long? DbItemId,
            string ExternalKey,
            string TrackKey,
            byte Difficulty,
            string BloomLevel,
            string SourceName,
            string SourceUrl,
            List<string> Tags,
            T Item);

        private sealed class BankSnapshot
        {
            public List<BankEntry<McqBankItem>> Mcq { get; init; } = new();
            public List<BankEntry<CodeJsBankItem>> CodeJs { get; init; } = new();
            public List<BankEntry<CodeJsBankItem>> CodePy { get; init; } = new();
            public List<BankEntry<CodeSqlBankItem>> CodeSql { get; init; } = new();
            public List<BankEntry<BugHuntBankItem>> BugHunt { get; init; } = new();
            public List<BankEntry<CaseStudyBankItem>> CaseStudy { get; init; } = new();
            public bool FromDatabase { get; init; }
            public DateTime LoadedAtUtc { get; init; } = DateTime.UtcNow;
        }

        private static readonly JsonSerializerOptions JsonReadOpts = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly ILogger<InterviewQuestionBankService> _logger;
        private readonly List<StudyResourceItem> _studyResources;
        private volatile BankSnapshot _snapshot;

        // 12 chuyên ngành IT chuẩn đồng bộ giữa Sảnh PV, Phân bậc 3 cấp và Cổng duyệt /QuestionBank
        private static readonly List<InterviewTrackOption> Tracks = new()
        {
            new() { Key = "dotnet", Label = "Lập trình Backend (.NET / C#)", ShortDesc = "ASP.NET Core, EF Core, SQL", Tags = new() { "C#", ".NET", "ASP.NET Core", "ASP.NET", "EF Core", "Backend", "SQL" } },
            new() { Key = "java", Label = "Lập trình Backend (Java)", ShortDesc = "Spring Boot, JPA, SQL", Tags = new() { "Java", "Spring", "JPA", "Backend", "SQL" } },
            new() { Key = "frontend", Label = "Lập trình Frontend (Web UI)", ShortDesc = "React, Vue, HTML/CSS", Tags = new() { "React", "Vue", "Frontend", "JavaScript", "TypeScript", "CSS", "Web" } },
            new() { Key = "js-ts", Label = "Lập trình Full-Stack Web", ShortDesc = "JavaScript, TypeScript, Node.js", Tags = new() { "JavaScript", "TypeScript", "Frontend", "Backend", "Full-Stack", "Node.js" } },
            new() { Key = "nodejs", Label = "Lập trình Backend (Node.js)", ShortDesc = "Express, REST API, Auth", Tags = new() { "Node.js", "Express", "API", "Backend", "JavaScript", "SQL" } },
            new() { Key = "python", Label = "Lập trình Backend (Python)", ShortDesc = "FastAPI, Asyncio, Data", Tags = new() { "Python", "FastAPI", "Backend", "Async", "SQL" } },
            new() { Key = "sql-db", Label = "Cơ sở dữ liệu & Kỹ thuật Dữ liệu", ShortDesc = "SQL Server, PostgreSQL, Redis", Tags = new() { "SQL", "Database", "Indexing", "Redis", "NoSQL", "Data" } },
            new() { Key = "dsa", Label = "Cấu trúc dữ liệu & Giải thuật", ShortDesc = "DSA, Graph, DP, Big-O", Tags = new() { "DSA", "Algorithm", "Data Structures", "Graph", "Array", "DP" } },
            new() { Key = "oop-solid", Label = "Kỹ thuật & Kiến trúc Phần mềm", ShortDesc = "OOP, SOLID, Design Patterns", Tags = new() { "OOP", "SOLID", "Design Patterns", "Clean Code", "Architecture" } },
            new() { Key = "devops-git", Label = "DevOps & Quản trị Hệ thống", ShortDesc = "Docker, Linux, CI/CD, Git", Tags = new() { "Docker", "DevOps", "Linux", "CI/CD", "Git" } },
            new() { Key = "network-sec", Label = "An toàn Thông tin & Mạng máy tính", ShortDesc = "OWASP, Security, JWT, HTTPS", Tags = new() { "Security", "OWASP", "Networking", "HTTP", "Auth", "XSS" } },
            new() { Key = "ai-qa-mobile", Label = "Trí tuệ Nhân tạo, Kiểm thử & Mobile", ShortDesc = "AI/ML, QA Testing, Flutter", Tags = new() { "AI", "ML", "RAG", "QA", "Testing", "Mobile", "Flutter", "Android", "React Native" } }
        };

        // Bản đồ từ khóa đồng nghĩa trong CV/JD -> các tag chuẩn của ngân hàng đề
        private static readonly Dictionary<string, string[]> KeywordTagMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["c#"] = new[] { "C#", ".NET", "ASP.NET", "ASP.NET Core", "Backend" },
            ["csharp"] = new[] { "C#", ".NET", "ASP.NET", "ASP.NET Core", "Backend" },
            [".net"] = new[] { "C#", ".NET", "ASP.NET", "ASP.NET Core", "EF Core", "Backend" },
            ["asp.net"] = new[] { "C#", ".NET", "ASP.NET", "ASP.NET Core", "EF Core", "Backend" },
            ["entity framework"] = new[] { "EF Core", "C#", "SQL", "Database" },
            ["java"] = new[] { "Java", "Spring", "Backend", "SQL" },
            ["spring"] = new[] { "Java", "Spring", "Backend", "Database" },
            ["hibernate"] = new[] { "Java", "Spring", "SQL", "Database" },
            ["c++"] = new[] { "C++", "Memory", "Algorithm", "Pointers" },
            ["cpp"] = new[] { "C++", "Memory", "Algorithm", "Pointers" },
            ["javascript"] = new[] { "JavaScript", "Frontend", "Full-Stack" },
            ["typescript"] = new[] { "TypeScript", "JavaScript", "Frontend", "React" },
            ["vue"] = new[] { "Vue", "JavaScript", "Frontend" },
            ["react"] = new[] { "React", "TypeScript", "JavaScript", "Frontend" },
            ["angular"] = new[] { "TypeScript", "Frontend", "JavaScript" },
            ["frontend"] = new[] { "Frontend", "JavaScript", "TypeScript", "Vue", "React" },
            ["front-end"] = new[] { "Frontend", "JavaScript", "TypeScript", "Vue", "React" },
            ["node"] = new[] { "Node.js", "JavaScript", "TypeScript", "Backend", "Full-Stack" },
            ["python"] = new[] { "Python", "FastAPI", "Backend", "AI" },
            ["fastapi"] = new[] { "Python", "FastAPI", "Backend", "AI" },
            ["django"] = new[] { "Python", "Backend" },
            ["flask"] = new[] { "Python", "Backend" },
            ["machine learning"] = new[] { "AI", "ML", "Python", "Data" },
            ["deep learning"] = new[] { "AI", "ML", "Python", "Data" },
            ["ai"] = new[] { "AI", "Python", "NLP", "Data" },
            ["llm"] = new[] { "AI", "Python", "NLP" },
            ["sql"] = new[] { "SQL", "Database", "Backend", "Data" },
            ["mysql"] = new[] { "SQL", "Database", "Backend" },
            ["postgres"] = new[] { "SQL", "Database", "Backend" },
            ["sql server"] = new[] { "SQL", "Database", "C#", "Backend" },
            ["data"] = new[] { "Data", "SQL", "Analytics", "Python" },
            ["security"] = new[] { "Security", "OWASP", "Backend" },
            ["backend"] = new[] { "Backend", "SQL", "System Design", "API" },
            ["back-end"] = new[] { "Backend", "SQL", "System Design", "API" },
            ["fullstack"] = new[] { "Full-Stack", "JavaScript", "Backend", "SQL" },
            ["full-stack"] = new[] { "Full-Stack", "JavaScript", "Backend", "SQL" },
            ["devops"] = new[] { "DevOps", "Docker", "Linux", "System Design", "Performance" },
            ["docker"] = new[] { "Docker", "DevOps", "Linux", "Backend" },
            ["linux"] = new[] { "Linux", "DevOps", "Security" },
            ["flutter"] = new[] { "Mobile", "Flutter" },
            ["android"] = new[] { "Mobile", "Android" },
            ["qa"] = new[] { "QA", "Testing", "API" },
            ["tester"] = new[] { "QA", "Testing" },
            ["product"] = new[] { "Product", "BA", "UX", "Prioritization" },
            ["business analyst"] = new[] { "BA", "Product", "Requirements", "Data" },
            ["ba"] = new[] { "BA", "Product", "Requirements" }
        };

        public InterviewQuestionBankService(ILogger<InterviewQuestionBankService> logger)
        {
            _logger = logger;
            var bankDir = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "InterviewBanks");

            _studyResources = LoadBank<StudyResourceItem>(Path.Combine(bankDir, "study_resources.json"));
            _snapshot = LoadSnapshotFromJsonFiles(bankDir);

            _logger.LogInformation(
                "InterviewQuestionBankService loaded from JSON fallback: MCQ={Mcq}, JS={Js}, Python={Py}, SQL={Sql}, BugHunt={Bug}, CaseStudy={Case} (Total={Total})",
                _snapshot.Mcq.Count, _snapshot.CodeJs.Count, _snapshot.CodePy.Count,
                _snapshot.CodeSql.Count, _snapshot.BugHunt.Count, _snapshot.CaseStudy.Count, TotalPoolCount);
        }

        public int McqPoolCount => _snapshot.Mcq.Count;
        public int CodeAndBugHuntPoolCount => _snapshot.CodeJs.Count + _snapshot.CodePy.Count + _snapshot.CodeSql.Count + _snapshot.BugHunt.Count;
        public int CaseStudyPoolCount => _snapshot.CaseStudy.Count;
        public int TotalPoolCount => McqPoolCount + CodeAndBugHuntPoolCount + CaseStudyPoolCount;
        public bool IsLoadedFromDatabase => _snapshot.FromDatabase;

        public IReadOnlyList<InterviewTrackOption> GetTrackOptions() => Tracks;

        public InterviewTrackOption? FindTrack(string? key) =>
            string.IsNullOrWhiteSpace(key)
                ? null
                : Tracks.FirstOrDefault(t => string.Equals(t.Key, key.Trim(), StringComparison.OrdinalIgnoreCase));

        private BankSnapshot LoadSnapshotFromJsonFiles(string bankDir)
        {
            var mcq = new List<BankEntry<McqBankItem>>();
            var js = new List<BankEntry<CodeJsBankItem>>();
            var py = new List<BankEntry<CodeJsBankItem>>();
            var sql = new List<BankEntry<CodeSqlBankItem>>();
            var bh = new List<BankEntry<BugHuntBankItem>>();
            var cs = new List<BankEntry<CaseStudyBankItem>>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var x in LoadBank<McqBankItem>(Path.Combine(bankDir, "mcq_it_bank.json")))
            {
                if (!seenKeys.Add(x.Id)) continue;
                string tk = AdaptiveLevelService.ResolveTrackKey(x.Track, x.Tags, x.Topic);
                byte d = AdaptiveLevelService.NormalizeDifficulty(x.Difficulty, 2);
                var (sn, su) = AdaptiveLevelService.GetCanonicalSourceForTrack(tk, "mcq");
                mcq.Add(new BankEntry<McqBankItem>(null, x.Id, tk, d, AdaptiveLevelService.DefaultBloomForDifficulty(d), sn, su, x.Tags ?? new(), x));
            }

            foreach (var x in LoadBank<CodeJsBankItem>(Path.Combine(bankDir, "code_js_bank.json")))
            {
                if (!seenKeys.Add(x.Id)) continue;
                string tk = AdaptiveLevelService.ResolveTrackKey(null, x.Tags, "javascript " + x.Title);
                byte d = AdaptiveLevelService.NormalizeDifficulty(x.Difficulty, 2);
                var (sn, su) = AdaptiveLevelService.GetCanonicalSourceForTrack(tk, "code_js");
                js.Add(new BankEntry<CodeJsBankItem>(null, x.Id, tk, d, AdaptiveLevelService.DefaultBloomForDifficulty(d), sn, su, x.Tags ?? new(), x));
            }

            foreach (var x in LoadBank<CodeJsBankItem>(Path.Combine(bankDir, "code_python_bank.json")))
            {
                if (!seenKeys.Add(x.Id)) continue;
                string tk = (x.Tags != null && x.Tags.Any(t => t.Equals("AI", StringComparison.OrdinalIgnoreCase) || t.Equals("ML", StringComparison.OrdinalIgnoreCase))) ? "ai-qa-mobile" : "python";
                byte d = AdaptiveLevelService.NormalizeDifficulty(x.Difficulty, 2);
                var (sn, su) = AdaptiveLevelService.GetCanonicalSourceForTrack(tk, "code_python");
                py.Add(new BankEntry<CodeJsBankItem>(null, x.Id, tk, d, AdaptiveLevelService.DefaultBloomForDifficulty(d), sn, su, x.Tags ?? new(), x));
            }

            foreach (var x in LoadBank<CodeSqlBankItem>(Path.Combine(bankDir, "code_sql_bank.json")))
            {
                if (!seenKeys.Add(x.Id)) continue;
                byte d = AdaptiveLevelService.NormalizeDifficulty(x.Difficulty, 2);
                var (sn, su) = AdaptiveLevelService.GetCanonicalSourceForTrack("sql-db", "code_sql");
                sql.Add(new BankEntry<CodeSqlBankItem>(null, x.Id, "sql-db", d, AdaptiveLevelService.DefaultBloomForDifficulty(d), sn, su, x.Tags ?? new(), x));
            }

            foreach (var x in LoadBank<BugHuntBankItem>(Path.Combine(bankDir, "bughunt_bank.json")))
            {
                if (!seenKeys.Add(x.Id)) continue;
                string tk = AdaptiveLevelService.ResolveTrackKey(null, x.Tags, $"{x.Language} {x.Title}");
                byte d = AdaptiveLevelService.NormalizeDifficulty(x.Difficulty, 2);
                var (sn, su) = AdaptiveLevelService.GetCanonicalSourceForTrack(tk, "bughunt");
                bh.Add(new BankEntry<BugHuntBankItem>(null, x.Id, tk, d, AdaptiveLevelService.DefaultBloomForDifficulty(d), sn, su, x.Tags ?? new(), x));
            }

            foreach (var x in LoadBank<CaseStudyBankItem>(Path.Combine(bankDir, "casestudy_bank.json")))
            {
                if (!seenKeys.Add(x.Id)) continue;
                string tk = AdaptiveLevelService.ResolveTrackKey(null, x.Tags, $"{x.Title} {x.Context}");
                byte d = AdaptiveLevelService.NormalizeDifficulty(x.Difficulty, 2);
                var (sn, su) = AdaptiveLevelService.GetCanonicalSourceForTrack(tk, "casestudy");
                cs.Add(new BankEntry<CaseStudyBankItem>(null, x.Id, tk, d, AdaptiveLevelService.DefaultBloomForDifficulty(d), sn, su, x.Tags ?? new(), x));
            }

            // Nạp bổ sung 155 câu mở rộng seed_expansion_p2.json (nếu có file)
            string expPath = Path.Combine(bankDir, "seed_expansion_p2.json");
            if (File.Exists(expPath))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(expPath));
                    if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var el in doc.RootElement.EnumerateArray())
                        {
                            if (el.ValueKind != JsonValueKind.Object) continue;
                            string extKey = el.TryGetProperty("externalKey", out var ek) ? (ek.GetString() ?? string.Empty) : string.Empty;
                            if (string.IsNullOrWhiteSpace(extKey) || !seenKeys.Add(extKey)) continue;

                            string bankType = el.TryGetProperty("bankType", out var bt) ? (bt.GetString() ?? "mcq") : "mcq";
                            string trackKey = el.TryGetProperty("trackKey", out var tk) ? (tk.GetString() ?? "dotnet") : "dotnet";
                            string topic = el.TryGetProperty("topic", out var tp) ? (tp.GetString() ?? "Kiến thức CNTT") : "Kiến thức CNTT";
                            byte diff = el.TryGetProperty("difficulty", out var dp)
                                ? (dp.ValueKind == JsonValueKind.Number ? (byte)Math.Clamp(dp.GetInt32(), 1, 3) : AdaptiveLevelService.NormalizeDifficulty(dp.GetString(), 2))
                                : (byte)2;
                            string bloom = el.TryGetProperty("bloomLevel", out var bl) ? (bl.GetString() ?? AdaptiveLevelService.DefaultBloomForDifficulty(diff)) : AdaptiveLevelService.DefaultBloomForDifficulty(diff);
                            var tags = new List<string>();
                            if (el.TryGetProperty("tags", out var tg) && tg.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var t in tg.EnumerateArray())
                                {
                                    var s = t.GetString();
                                    if (!string.IsNullOrWhiteSpace(s)) tags.Add(s.Trim());
                                }
                            }
                            var canon = AdaptiveLevelService.GetCanonicalSourceForTrack(trackKey, bankType);
                            string sn = el.TryGetProperty("sourceName", out var snp) && !string.IsNullOrWhiteSpace(snp.GetString()) ? snp.GetString()! : canon.SourceName;
                            string su = el.TryGetProperty("sourceUrl", out var sup) && !string.IsNullOrWhiteSpace(sup.GetString()) ? sup.GetString()! : canon.SourceUrl;

                            if (!el.TryGetProperty("payload", out var pl) || pl.ValueKind != JsonValueKind.Object) continue;

                            if (bankType == "mcq")
                            {
                                var item = JsonSerializer.Deserialize<McqBankItem>(pl.GetRawText(), JsonReadOpts);
                                if (item != null && item.Options.Count >= 4)
                                {
                                    item.Id = extKey;
                                    mcq.Add(new BankEntry<McqBankItem>(null, extKey, trackKey, diff, bloom, sn, su, tags, item));
                                }
                            }
                            else if (bankType == "casestudy")
                            {
                                string normJson = QuestionBankDatabaseInitializer.NormalizeCaseStudyPayloadJson(pl, extKey, topic, diff, tags);
                                var item = JsonSerializer.Deserialize<CaseStudyBankItem>(normJson, JsonReadOpts);
                                if (item != null && item.Steps.Count > 0)
                                {
                                    cs.Add(new BankEntry<CaseStudyBankItem>(null, extKey, trackKey, diff, bloom, sn, su, tags, item));
                                }
                            }
                            else if (bankType == "bughunt")
                            {
                                var item = JsonSerializer.Deserialize<BugHuntBankItem>(pl.GetRawText(), JsonReadOpts);
                                if (item != null && item.Options.Count >= 4)
                                {
                                    item.Id = extKey;
                                    bh.Add(new BankEntry<BugHuntBankItem>(null, extKey, trackKey, diff, bloom, sn, su, tags, item));
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[InterviewBank] Lỗi đọc seed_expansion_p2.json ở chế độ fallback.");
                }
            }

            return new BankSnapshot
            {
                Mcq = mcq,
                CodeJs = js,
                CodePy = py,
                CodeSql = sql,
                BugHunt = bh,
                CaseStudy = cs,
                FromDatabase = false,
                LoadedAtUtc = DateTime.UtcNow
            };
        }

        /// <summary>
        /// Nạp lại toàn bộ kho câu hỏi ĐÃ DUYỆT (Status == "approved") từ SQL Server vào snapshot bất biến trong RAM.
        /// Tuyệt đối chặn câu draft / rejected / needs_review khỏi phòng thi.
        /// </summary>
        public async Task ReloadFromDatabaseAsync(AppDbContext db, CancellationToken ct = default)
        {
            try
            {
                var approvedRows = await db.QuestionBankItems.AsNoTracking()
                    .Where(x => x.Status == QuestionBankItem.StatusApproved)
                    .OrderBy(x => x.Id)
                    .ToListAsync(ct);

                if (approvedRows.Count == 0)
                {
                    _logger.LogWarning("[InterviewBank] QuestionBankItems chưa có câu hỏi approved, giữ nguyên snapshot JSON fallback.");
                    return;
                }

                var mcq = new List<BankEntry<McqBankItem>>();
                var js = new List<BankEntry<CodeJsBankItem>>();
                var py = new List<BankEntry<CodeJsBankItem>>();
                var sql = new List<BankEntry<CodeSqlBankItem>>();
                var bh = new List<BankEntry<BugHuntBankItem>>();
                var cs = new List<BankEntry<CaseStudyBankItem>>();

                foreach (var row in approvedRows)
                {
                    var tags = ParseTags(row.TagsJson);
                    byte diff = Math.Clamp(row.Difficulty, (byte)1, (byte)3);
                    string bloom = string.IsNullOrWhiteSpace(row.BloomLevel)
                        ? AdaptiveLevelService.DefaultBloomForDifficulty(diff)
                        : row.BloomLevel;

                    try
                    {
                        switch (row.BankType)
                        {
                            case "mcq":
                            {
                                var item = JsonSerializer.Deserialize<McqBankItem>(row.PayloadJson, JsonReadOpts);
                                if (item == null || string.IsNullOrWhiteSpace(item.Question) || item.Options.Count < 4) continue;
                                item.Id = string.IsNullOrWhiteSpace(item.Id) ? row.ExternalKey : item.Id;
                                item.Track = row.TrackKey;
                                item.Topic = row.Topic;
                                item.Difficulty = AdaptiveLevelService.DifficultyToBankCode(diff);
                                if (tags.Count > 0) item.Tags = tags;
                                mcq.Add(new BankEntry<McqBankItem>(row.Id, row.ExternalKey, row.TrackKey, diff, bloom, row.SourceName, row.SourceUrl, item.Tags ?? tags, item));
                                break;
                            }
                            case "code_js":
                            {
                                var item = JsonSerializer.Deserialize<CodeJsBankItem>(row.PayloadJson, JsonReadOpts);
                                if (item == null || string.IsNullOrWhiteSpace(item.Title)) continue;
                                item.Id = string.IsNullOrWhiteSpace(item.Id) ? row.ExternalKey : item.Id;
                                item.Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(diff);
                                if (tags.Count > 0) item.Tags = tags;
                                js.Add(new BankEntry<CodeJsBankItem>(row.Id, row.ExternalKey, row.TrackKey, diff, bloom, row.SourceName, row.SourceUrl, item.Tags ?? tags, item));
                                break;
                            }
                            case "code_python":
                            {
                                var item = JsonSerializer.Deserialize<CodeJsBankItem>(row.PayloadJson, JsonReadOpts);
                                if (item == null || string.IsNullOrWhiteSpace(item.Title)) continue;
                                item.Id = string.IsNullOrWhiteSpace(item.Id) ? row.ExternalKey : item.Id;
                                item.Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(diff);
                                if (tags.Count > 0) item.Tags = tags;
                                py.Add(new BankEntry<CodeJsBankItem>(row.Id, row.ExternalKey, row.TrackKey, diff, bloom, row.SourceName, row.SourceUrl, item.Tags ?? tags, item));
                                break;
                            }
                            case "code_sql":
                            {
                                var item = JsonSerializer.Deserialize<CodeSqlBankItem>(row.PayloadJson, JsonReadOpts);
                                if (item == null || string.IsNullOrWhiteSpace(item.Title)) continue;
                                item.Id = string.IsNullOrWhiteSpace(item.Id) ? row.ExternalKey : item.Id;
                                item.Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(diff);
                                if (tags.Count > 0) item.Tags = tags;
                                sql.Add(new BankEntry<CodeSqlBankItem>(row.Id, row.ExternalKey, row.TrackKey, diff, bloom, row.SourceName, row.SourceUrl, item.Tags ?? tags, item));
                                break;
                            }
                            case "bughunt":
                            {
                                var item = JsonSerializer.Deserialize<BugHuntBankItem>(row.PayloadJson, JsonReadOpts);
                                if (item == null || string.IsNullOrWhiteSpace(item.Title) || item.Options.Count < 4) continue;
                                item.Id = string.IsNullOrWhiteSpace(item.Id) ? row.ExternalKey : item.Id;
                                item.Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(diff);
                                if (tags.Count > 0) item.Tags = tags;
                                bh.Add(new BankEntry<BugHuntBankItem>(row.Id, row.ExternalKey, row.TrackKey, diff, bloom, row.SourceName, row.SourceUrl, item.Tags ?? tags, item));
                                break;
                            }
                            case "casestudy":
                            {
                                using var pDoc = JsonDocument.Parse(row.PayloadJson);
                                string normJson = QuestionBankDatabaseInitializer.NormalizeCaseStudyPayloadJson(pDoc.RootElement, row.ExternalKey, row.Topic, diff, tags);
                                var item = JsonSerializer.Deserialize<CaseStudyBankItem>(normJson, JsonReadOpts);
                                if (item == null || string.IsNullOrWhiteSpace(item.Title) || item.Steps.Count == 0) continue;
                                item.Id = string.IsNullOrWhiteSpace(item.Id) ? row.ExternalKey : item.Id;
                                item.Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(diff);
                                item.QuestionItemId = row.Id;
                                item.SourceName = row.SourceName;
                                item.SourceUrl = row.SourceUrl;
                                item.BloomLevel = bloom;
                                if (tags.Count > 0) item.Tags = tags;
                                cs.Add(new BankEntry<CaseStudyBankItem>(row.Id, row.ExternalKey, row.TrackKey, diff, bloom, row.SourceName, row.SourceUrl, item.Tags ?? tags, item));
                                break;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "[InterviewBank] Bỏ qua bản ghi lỗi JSON Id={Id} Key={Key}", row.Id, row.ExternalKey);
                    }
                }

                _snapshot = new BankSnapshot
                {
                    Mcq = mcq,
                    CodeJs = js,
                    CodePy = py,
                    CodeSql = sql,
                    BugHunt = bh,
                    CaseStudy = cs,
                    FromDatabase = true,
                    LoadedAtUtc = DateTime.UtcNow
                };

                _logger.LogInformation(
                    "[InterviewBank] Đồng bộ kho APPROVED từ SQL Server: MCQ={Mcq}, JS={Js}, Py={Py}, SQL={Sql}, BugHunt={Bh}, CaseStudy={Cs} (Tổng {Total}).",
                    mcq.Count, js.Count, py.Count, sql.Count, bh.Count, cs.Count, TotalPoolCount);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[InterviewBank] Lỗi đồng bộ kho đề từ SQL Server, giữ snapshot hiện tại.");
            }
        }

        private static List<string> ParseTags(string? tagsJson)
        {
            if (string.IsNullOrWhiteSpace(tagsJson)) return new List<string>();
            try { return JsonSerializer.Deserialize<List<string>>(tagsJson, JsonReadOpts) ?? new List<string>(); }
            catch { return new List<string>(); }
        }

        private List<T> LoadBank<T>(string filePath)
        {
            try
            {
                if (!File.Exists(filePath)) return new List<T>();
                string json = File.ReadAllText(filePath);
                return JsonSerializer.Deserialize<List<T>>(json, JsonReadOpts) ?? new List<T>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi nạp file ngân hàng đề {FilePath}", filePath);
                return new List<T>();
            }
        }

        public List<string> ExtractRelevantTags(string contextText)
        {
            var matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(contextText)) return matched.ToList();

            string normalized = contextText.ToLowerInvariant();
            foreach (var kv in KeywordTagMap)
            {
                string pattern = $@"(?<![a-z0-9_]){Regex.Escape(kv.Key.ToLowerInvariant())}(?![a-z0-9_#+])";
                if (Regex.IsMatch(normalized, pattern, RegexOptions.CultureInvariant))
                {
                    foreach (var tag in kv.Value) matched.Add(tag);
                }
            }
            return matched.ToList();
        }

        // =========================================================================
        // 1. CHỌN ĐỀ TRẮC NGHIỆM IT (CÓ THÍCH ỨNG 3 CẤP & ÔN NHANH CHỦ ĐỀ YẾU)
        // =========================================================================

        public List<QuizQuestionDto> SelectQuizQuestions(int count, string contextText, out List<string> detectedTags)
            => SelectQuizQuestions(count, contextText, out detectedTags, targetLevel: 1, trackKey: null);

        public List<QuizQuestionDto> SelectQuizQuestions(int count, string contextText, out List<string> detectedTags, byte targetLevel, string? trackKey = null)
        {
            var snap = _snapshot;
            detectedTags = ExtractRelevantTags(contextText);
            if (snap.Mcq.Count == 0) return new List<QuizQuestionDto>();

            int safeCount = Math.Clamp(count, 1, Math.Min(50, snap.Mcq.Count));
            var tagSet = new HashSet<string>(detectedTags, StringComparer.OrdinalIgnoreCase);
            string? resolvedTrack = string.IsNullOrWhiteSpace(trackKey)
                ? AdaptiveLevelService.ResolveTrackKey(null, detectedTags, contextText)
                : trackKey;

            var pickedEntries = PickEntriesByAdaptiveDistribution(snap.Mcq, tagSet, resolvedTrack, safeCount, targetLevel);
            ShuffleInPlace(pickedEntries);

            return pickedEntries.Select(BuildQuizDto).ToList();
        }

        /// <summary>
        /// Chọn bộ câu Trắc nghiệm Ôn tập nhanh (5 câu) bám sát đúng các chủ đề vừa làm sai,
        /// né câu vừa thi và điều chỉnh độ khó theo bậc năng lực 1..3 (SMARTCV-81).
        /// </summary>
        public List<QuizQuestionDto> SelectWeakTopicDrillQuestions(
            List<string> weakTopics,
            string? trackKey,
            HashSet<string>? excludeBankIds,
            int count,
            byte targetLevel = 1)
        {
            var snap = _snapshot;
            if (snap.Mcq.Count == 0) return new List<QuizQuestionDto>();

            int safeCount = Math.Clamp(count, 3, Math.Min(10, snap.Mcq.Count));
            var excluded = excludeBankIds ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var topicKeywords = (weakTopics ?? new List<string>())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim().ToLowerInvariant())
                .Distinct()
                .ToList();

            var subTokens = topicKeywords
                .SelectMany(t => Regex.Matches(t, @"[\p{L}\p{N}_#+\.]{3,}").Select(m => m.Value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            byte lvl = Math.Clamp(targetLevel, AdaptiveLevelService.LevelBasic, AdaptiveLevelService.LevelAdvanced);

            double ScoreDrill(BankEntry<McqBankItem> e)
            {
                double score = 0;
                if (!excluded.Contains(e.ExternalKey) && !excluded.Contains(e.Item.Id))
                    score += 18.0;

                string topicLower = (e.Item.Topic ?? string.Empty).ToLowerInvariant();
                string qLower = (e.Item.Question ?? string.Empty).ToLowerInvariant();

                if (topicKeywords.Any(tk => topicLower.Contains(tk) || tk.Contains(topicLower)))
                    score += 24.0;
                else if (subTokens.Any(tok => topicLower.Contains(tok) || e.Tags.Any(tg => tg.Contains(tok, StringComparison.OrdinalIgnoreCase)) || qLower.Contains(tok)))
                    score += 12.0;

                if (!string.IsNullOrWhiteSpace(trackKey) && string.Equals(e.TrackKey, trackKey, StringComparison.OrdinalIgnoreCase))
                    score += 8.0;

                if (lvl == 1) score += e.Difficulty == 1 ? 6.0 : (e.Difficulty == 2 ? 3.0 : -4.0);
                else if (lvl == 2) score += e.Difficulty == 2 ? 6.0 : (e.Difficulty == 1 ? 4.0 : 1.0);
                else score += e.Difficulty >= 2 ? 6.0 : 0.0;

                return score + Random.Shared.NextDouble() * 3.5;
            }

            var pickedEntries = snap.Mcq
                .Select(e => (Entry: e, Rank: ScoreDrill(e)))
                .OrderByDescending(x => x.Rank)
                .Take(safeCount)
                .Select(x => x.Entry)
                .ToList();

            ShuffleInPlace(pickedEntries);
            return pickedEntries.Select(BuildQuizDto).ToList();
        }

        private static QuizQuestionDto BuildQuizDto(BankEntry<McqBankItem> entry)
        {
            var raw = entry.Item;
            string[] letters = { "A", "B", "C", "D" };
            var indexed = raw.Options
                .Select((text, idx) => (Text: text, IsCorrect: idx == raw.CorrectIndex))
                .ToList();
            ShuffleInPlace(indexed);

            var formattedOptions = new List<string>(4);
            string correctLetter = "A";
            for (int i = 0; i < indexed.Count && i < letters.Length; i++)
            {
                formattedOptions.Add($"{letters[i]}. {indexed[i].Text}");
                if (indexed[i].IsCorrect) correctLetter = letters[i];
            }

            string fullQuestion = string.IsNullOrWhiteSpace(raw.CodeSnippet)
                ? raw.Question.Trim()
                : $"{raw.Question.Trim()}\n```\n{raw.CodeSnippet.Trim()}\n```";

            return new QuizQuestionDto
            {
                Question = fullQuestion,
                Options = formattedOptions,
                CorrectAnswer = correctLetter,
                Topic = !string.IsNullOrWhiteSpace(raw.Topic) ? raw.Topic.Trim() : "Kiến thức IT",
                Explanation = !string.IsNullOrWhiteSpace(raw.Explanation) ? raw.Explanation.Trim() : "Đáp án đúng theo chuẩn kỹ thuật chuyên ngành.",
                QuestionItemId = entry.DbItemId,
                BankId = entry.ExternalKey,
                SourceName = entry.SourceName,
                SourceUrl = entry.SourceUrl,
                BloomLevel = entry.BloomLevel,
                DifficultyLevel = entry.Difficulty
            };
        }

        // =========================================================================
        // 2. CHỌN ĐỀ CODE & BUG HUNT (THÍCH ỨNG 3 CẤP + GẮN NGUỒN THAM KHẢO)
        // =========================================================================

        public List<CodeChallengeStoredItem> SelectCodeAndBugHuntItems(int count, string contextText, out List<string> detectedTags)
            => SelectCodeAndBugHuntItems(count, contextText, out detectedTags, targetLevel: 1, trackKey: null);

        public List<CodeChallengeStoredItem> SelectCodeAndBugHuntItems(int count, string contextText, out List<string> detectedTags, byte targetLevel, string? trackKey = null)
        {
            var snap = _snapshot;
            detectedTags = ExtractRelevantTags(contextText);
            var tagSet = new HashSet<string>(detectedTags, StringComparer.OrdinalIgnoreCase);

            int totalAvailable = CodeAndBugHuntPoolCount;
            int targetCount = Math.Clamp(count, 1, Math.Min(30, Math.Max(1, totalAvailable)));

            bool isFrontendBias = tagSet.Contains("Frontend") || tagSet.Contains("Vue") || tagSet.Contains("React") || tagSet.Contains("TypeScript") || trackKey is "frontend" or "js-ts";
            bool isPythonAiBias = tagSet.Contains("Python") || tagSet.Contains("AI") || tagSet.Contains("ML") || tagSet.Contains("FastAPI") || trackKey is "python" or "ai-qa-mobile";
            bool isDataSqlBias = tagSet.Contains("SQL") || tagSet.Contains("Database") || tagSet.Contains("Data") || trackKey == "sql-db";
            bool isSystemLangBias = tagSet.Contains("C#") || tagSet.Contains("Java") || tagSet.Contains("C++") || tagSet.Contains("DevOps") || trackKey is "dotnet" or "java" or "devops-git";

            double bugRatio = 0.40, pyRatio = 0.20, jsRatio = 0.20;
            if (isPythonAiBias && !isFrontendBias) { bugRatio = 0.30; pyRatio = 0.50; jsRatio = 0.00; }
            else if (isFrontendBias && !isPythonAiBias && !isSystemLangBias) { bugRatio = 0.40; pyRatio = 0.00; jsRatio = 0.55; }
            else if (isSystemLangBias && !isFrontendBias && !isPythonAiBias) { bugRatio = 0.65; pyRatio = 0.10; jsRatio = 0.00; }
            else if (isDataSqlBias && !isFrontendBias) { bugRatio = 0.20; pyRatio = 0.25; jsRatio = 0.00; }

            int wantBug = Math.Min(snap.BugHunt.Count, (int)Math.Round(targetCount * bugRatio));
            int wantPy = Math.Min(snap.CodePy.Count, (int)Math.Round(targetCount * pyRatio));
            int wantJs = Math.Min(snap.CodeJs.Count, (int)Math.Round(targetCount * jsRatio));
            int wantSql = Math.Min(snap.CodeSql.Count, Math.Max(0, targetCount - wantBug - wantPy - wantJs));

            while (wantBug + wantPy + wantJs + wantSql > targetCount)
            {
                if (wantBug >= wantPy && wantBug >= wantJs && wantBug >= wantSql && wantBug > 0) wantBug--;
                else if (wantPy >= wantJs && wantPy >= wantSql && wantPy > 0) wantPy--;
                else if (wantJs >= wantSql && wantJs > 0) wantJs--;
                else if (wantSql > 0) wantSql--;
                else break;
            }
            while (wantBug + wantPy + wantJs + wantSql < targetCount)
            {
                if (wantBug < snap.BugHunt.Count) wantBug++;
                else if (wantPy < snap.CodePy.Count) wantPy++;
                else if (wantJs < snap.CodeJs.Count) wantJs++;
                else if (wantSql < snap.CodeSql.Count) wantSql++;
                else break;
            }

            var pickedBug = PickEntriesByAdaptiveDistribution(snap.BugHunt, tagSet, trackKey, wantBug, targetLevel);
            var pickedPy = PickEntriesByAdaptiveDistribution(snap.CodePy, tagSet, trackKey, wantPy, targetLevel);
            var pickedJs = PickEntriesByAdaptiveDistribution(snap.CodeJs, tagSet, trackKey, wantJs, targetLevel);
            var pickedSql = PickEntriesByAdaptiveDistribution(snap.CodeSql, tagSet, trackKey, wantSql, targetLevel);

            var results = new List<CodeChallengeStoredItem>(targetCount);

            foreach (var entry in pickedBug)
            {
                var cloned = CloneAndShuffleBugHunt(entry.Item);
                results.Add(new CodeChallengeStoredItem
                {
                    Kind = "bughunt",
                    BankId = entry.ExternalKey,
                    QuestionItemId = entry.DbItemId,
                    Title = cloned.Title,
                    Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(entry.Difficulty),
                    Language = cloned.Language,
                    SourceName = entry.SourceName,
                    SourceUrl = entry.SourceUrl,
                    BloomLevel = entry.BloomLevel,
                    Tags = new List<string>(cloned.Tags),
                    BugHunt = cloned
                });
            }

            foreach (var entry in pickedPy)
            {
                var p = entry.Item;
                results.Add(new CodeChallengeStoredItem
                {
                    Kind = "code_python",
                    BankId = entry.ExternalKey,
                    QuestionItemId = entry.DbItemId,
                    Title = p.Title,
                    Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(entry.Difficulty),
                    Language = "python",
                    SourceName = entry.SourceName,
                    SourceUrl = entry.SourceUrl,
                    BloomLevel = entry.BloomLevel,
                    Tags = new List<string>(p.Tags),
                    CodePython = p
                });
            }

            foreach (var entry in pickedJs)
            {
                var j = entry.Item;
                results.Add(new CodeChallengeStoredItem
                {
                    Kind = "code_js",
                    BankId = entry.ExternalKey,
                    QuestionItemId = entry.DbItemId,
                    Title = j.Title,
                    Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(entry.Difficulty),
                    Language = "javascript",
                    SourceName = entry.SourceName,
                    SourceUrl = entry.SourceUrl,
                    BloomLevel = entry.BloomLevel,
                    Tags = new List<string>(j.Tags),
                    CodeJs = j
                });
            }

            foreach (var entry in pickedSql)
            {
                var s = entry.Item;
                results.Add(new CodeChallengeStoredItem
                {
                    Kind = "code_sql",
                    BankId = entry.ExternalKey,
                    QuestionItemId = entry.DbItemId,
                    Title = s.Title,
                    Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(entry.Difficulty),
                    Language = "sql",
                    SourceName = entry.SourceName,
                    SourceUrl = entry.SourceUrl,
                    BloomLevel = entry.BloomLevel,
                    Tags = new List<string>(s.Tags),
                    CodeSql = s
                });
            }

            ShuffleInPlace(results);
            return results;
        }

        // =========================================================================
        // 3. CHỌN ĐỀ CASE STUDY (THÍCH ỨNG 3 CẤP + GẮN NGUỒN THAM KHẢO)
        // =========================================================================

        public List<CaseStudyBankItem> SelectCaseStudyItems(int count, string contextText, out List<string> detectedTags)
            => SelectCaseStudyItems(count, contextText, out detectedTags, targetLevel: 1, trackKey: null);

        public List<CaseStudyBankItem> SelectCaseStudyItems(int count, string contextText, out List<string> detectedTags, byte targetLevel, string? trackKey = null)
        {
            var snap = _snapshot;
            detectedTags = ExtractRelevantTags(contextText);
            var tagSet = new HashSet<string>(detectedTags, StringComparer.OrdinalIgnoreCase);

            int targetCount = Math.Clamp(count, 1, Math.Min(30, Math.Max(1, snap.CaseStudy.Count)));
            var picked = PickEntriesByAdaptiveDistribution(snap.CaseStudy, tagSet, trackKey, targetCount, targetLevel);

            var results = picked.Select(entry =>
            {
                var cloned = CloneAndShuffleCaseStudy(entry.Item);
                cloned.QuestionItemId = entry.DbItemId;
                cloned.SourceName = entry.SourceName;
                cloned.SourceUrl = entry.SourceUrl;
                cloned.BloomLevel = entry.BloomLevel;
                cloned.Difficulty = AdaptiveLevelService.GetDifficultyBadgeLabel(entry.Difficulty);
                return cloned;
            }).ToList();

            ShuffleInPlace(results);
            return results;
        }

        // =========================================================================
        // 4. CHẤM ĐIỂM CODE (BẢO TOÀN 100% SQL HIDDEN DATASET SMARTCV-86) & CASE STUDY
        // =========================================================================

        public (int score, string feedback) GradeCodeChallenge(CodeChallengeStoredItem stored, CodeSubmissionItemDto? submission)
        {
            if (submission == null)
                return (0, "Chưa nộp lời giải cho câu này.");

            if (stored.Kind == "bughunt" && stored.BugHunt != null)
            {
                int score = 0;
                bool lineOk = submission.SelectedLine.HasValue && submission.SelectedLine.Value == stored.BugHunt.BugLine;
                bool optOk = submission.SelectedOptionIndex.HasValue && submission.SelectedOptionIndex.Value == stored.BugHunt.CorrectOptionIndex;

                if (lineOk) score += 50;
                if (optOk) score += 50;

                string feedback = (lineOk, optOk) switch
                {
                    (true, true) => $"Xuất sắc! Bạn xác định đúng dòng lỗi (#{stored.BugHunt.BugLine}) và chọn đúng phương án khắc phục.",
                    (true, false) => $"Bạn tìm đúng dòng lỗi (#{stored.BugHunt.BugLine}) (+50đ) nhưng phương án sửa chưa tối ưu.",
                    (false, true) => $"Bạn hiểu đúng cách sửa (+50đ) nhưng chọn nhầm vị trí dòng lỗi (đúng là dòng #{stored.BugHunt.BugLine}).",
                    _ => $"Chưa chính xác. Lỗi thực tế nằm ở dòng #{stored.BugHunt.BugLine}."
                };
                return (score, feedback);
            }

            if ((stored.Kind == "code_js" && stored.CodeJs != null) ||
                (stored.Kind == "code_python" && stored.CodePython != null))
            {
                var codeItem = stored.Kind == "code_python" ? stored.CodePython! : stored.CodeJs!;
                int total = Math.Max(1, codeItem.TestCases.Count);
                int passed = Math.Clamp(submission.PassedTests, 0, total);
                bool hasCode = !string.IsNullOrWhiteSpace(submission.SubmittedCode)
                    && submission.SubmittedCode.Trim() != codeItem.StarterCode.Trim();

                if (!hasCode && passed == 0)
                    return (0, "Bạn chưa viết mã lời giải hoặc chưa chạy kiểm thử.");

                int score = (int)Math.Round((double)passed / total * 100.0);
                string feedback = passed == total
                    ? $"Hoàn hảo! Vượt qua toàn bộ {passed}/{total} test cases (bao gồm test ẩn)."
                    : $"Vượt qua {passed}/{total} test cases. Hãy so sánh với lời giải chuẩn bên dưới để tối ưu các trường hợp biên.";
                return (score, feedback);
            }

            if (stored.Kind == "code_sql" && stored.CodeSql != null)
            {
                bool hasHidden = !string.IsNullOrWhiteSpace(stored.CodeSql.HiddenSetupSql)
                    && stored.CodeSql.HiddenExpectedRows != null;
                int total = hasHidden ? 2 : 1;
                int passed = Math.Clamp(submission.PassedTests, 0, total);
                bool hasSql = !string.IsNullOrWhiteSpace(submission.SubmittedCode)
                    && submission.SubmittedCode.Trim() != stored.CodeSql.StarterSql.Trim();

                if (!hasSql && passed == 0)
                    return (0, "Bạn chưa viết câu truy vấn SQL hoặc chưa chạy kiểm thử.");

                int score = (int)Math.Round((double)passed / total * 100.0);
                string feedback = passed == total
                    ? (hasHidden
                        ? $"Truy vấn SQL chính xác 100%, vượt qua toàn bộ {passed}/{total} bộ dữ liệu (bao gồm bộ dữ liệu ẩn)."
                        : "Truy vấn SQL chính xác 100%, khớp hoàn toàn cột và dữ liệu kỳ vọng.")
                    : (hasHidden
                        ? $"Vượt qua {passed}/{total} bộ dữ liệu SQL. Hãy kiểm tra lại điều kiện lọc/JOIN/GROUP BY để khớp cả bộ dữ liệu ẩn."
                        : "Kết quả truy vấn chưa khớp hoàn toàn với bảng dữ liệu kỳ vọng. Xem lại câu SQL chuẩn bên dưới.");
                return (score, feedback);
            }

            return (0, "Không xác định được loại bài thi.");
        }

        public (int score, string feedback, CaseStudyOptionScore avgPillars) GradeCaseStudy(CaseStudyBankItem stored, CaseStudyAnswerItemDto? submission)
        {
            if (stored.Steps == null || stored.Steps.Count == 0)
                return (0, "Tình huống không có bước đánh giá.", new CaseStudyOptionScore());

            int sumA = 0, sumF = 0, sumR = 0, sumI = 0;
            int sumNormalizedStepScores = 0;
            int stepCount = stored.Steps.Count;
            int answeredSteps = 0;

            for (int i = 0; i < stepCount; i++)
            {
                int chosenIdx = (submission?.SelectedOptions != null && i < submission.SelectedOptions.Count)
                    ? submission.SelectedOptions[i]
                    : -1;

                var step = stored.Steps[i];
                int bestAvg = step.Options.Count > 0 ? step.Options.Max(o => o.Scores.Average) : 100;
                int bestIdx = step.Options.FindIndex(o => o.Scores.Average == bestAvg);

                if (chosenIdx >= 0 && chosenIdx < step.Options.Count)
                {
                    answeredSteps++;
                    var sc = step.Options[chosenIdx].Scores;
                    sumA += sc.Analysis;
                    sumF += sc.Feasibility;
                    sumR += sc.Risk;
                    sumI += sc.Impact;

                    int normStep = chosenIdx == bestIdx
                        ? 100
                        : (bestAvg > 0 ? Math.Clamp((int)Math.Round(sc.Average * 100.0 / bestAvg), 0, 95) : sc.Average);
                    sumNormalizedStepScores += normStep;
                }
            }

            var avgPillars = new CaseStudyOptionScore
            {
                Analysis = (int)Math.Round((double)sumA / stepCount),
                Feasibility = (int)Math.Round((double)sumF / stepCount),
                Risk = (int)Math.Round((double)sumR / stepCount),
                Impact = (int)Math.Round((double)sumI / stepCount)
            };

            int overall = (int)Math.Round((double)sumNormalizedStepScores / stepCount);
            string feedback = answeredSteps == 0
                ? "Bạn chưa chọn phương án xử lý cho tình huống này."
                : overall >= 80
                    ? "Tư duy xử lý sắc bén, cân bằng tốt giữa phân tích gốc rễ, tính khả thi và kiểm soát rủi ro."
                    : overall >= 55
                        ? "Hướng xử lý hợp lý ở mức cơ bản nhưng còn vài bước có thể tối ưu hơn về rủi ro hoặc tác động dài hạn."
                        : "Quyết định còn mang tính đối phó hoặc bỏ sót ràng buộc quan trọng. Hãy xem phần phân tích hệ quả từng bước.";

            return (overall, feedback, avgPillars);
        }

        // =========================================================================
        // 5. TÀI LIỆU ÔN TẬP & LỘ TRÌNH 7 NGÀY (0MS INSTANT CURATED — SMARTCV-81)
        // =========================================================================

        public List<StudyResourceItem> GetStudyResourcesForTopics(
            IEnumerable<string> weakTopics,
            int maxResults = 6,
            string? targetRole = null,
            string? trackKey = null)
        {
            var result = new List<StudyResourceItem>();
            if (_studyResources.Count == 0) return result;

            var topicList = (weakTopics ?? Enumerable.Empty<string>())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim().ToLowerInvariant())
                .Distinct()
                .ToList();

            void AddIfNotExists(StudyResourceItem res)
            {
                if (result.Count < maxResults && !result.Any(x => string.Equals(x.Url, res.Url, StringComparison.OrdinalIgnoreCase)))
                    result.Add(res);
            }

            foreach (var res in _studyResources)
            {
                bool matched = topicList.Any(t =>
                    res.Keywords.Any(kw => t.Contains(kw, StringComparison.OrdinalIgnoreCase) || kw.Contains(t, StringComparison.OrdinalIgnoreCase)));
                if (matched) AddIfNotExists(res);
                if (result.Count >= maxResults) break;
            }

            if (result.Count < Math.Min(3, maxResults))
            {
                string resolvedTrack = AdaptiveLevelService.ResolveTrackKey(trackKey, null, targetRole);
                string[] trackHints = resolvedTrack switch
                {
                    "ai-qa-mobile" => new[] { "python", "ai", "sql", "thuật toán", "star" },
                    "python" => new[] { "python", "sql", "mạng", "docker", "star" },
                    "frontend" or "js-ts" or "nodejs" => new[] { "javascript", "mạng", "bảo mật", "star" },
                    "sql-db" => new[] { "sql", "oop", "mạng", "star" },
                    "devops-git" => new[] { "docker", "bảo mật", "mạng", "star" },
                    "network-sec" => new[] { "bảo mật", "mạng", "docker", "star" },
                    "dsa" => new[] { "thuật toán", "oop", "sql", "star" },
                    "oop-solid" or "java" => new[] { "oop", "sql", "mạng", "star" },
                    _ => new[] { "c#", "sql", "oop", "star" }
                };

                string roleLower = (targetRole ?? string.Empty).ToLowerInvariant();
                foreach (var hint in trackHints)
                {
                    foreach (var res in _studyResources)
                    {
                        if (res.Keywords.Any(kw => kw.Equals(hint, StringComparison.OrdinalIgnoreCase)
                            || (!string.IsNullOrEmpty(roleLower) && roleLower.Contains(kw, StringComparison.OrdinalIgnoreCase))))
                        {
                            AddIfNotExists(res);
                        }
                    }
                    if (result.Count >= maxResults) break;
                }
            }

            if (result.Count == 0) result.AddRange(_studyResources.Take(2));
            return result;
        }

        public StudyRoadmapPayload BuildSevenDayRoadmap(
            List<string> weakTopics,
            List<StudyResourceItem> resources,
            byte targetLevel,
            string targetRole,
            int promoteThreshold = 70)
        {
            string levelName = AdaptiveLevelService.GetLevelLabel(targetLevel);
            var topics = (weakTopics ?? new List<string>())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var resList = resources ?? new List<StudyResourceItem>();

            string t1 = topics.ElementAtOrDefault(0) ?? "Nền tảng chuyên ngành cốt lõi";
            string t2 = topics.ElementAtOrDefault(1) ?? (topics.ElementAtOrDefault(0) ?? "Tối ưu truy vấn & Cấu trúc dữ liệu");
            string t3 = topics.ElementAtOrDefault(2) ?? "Xử lý lỗi & Thực hành Code";
            string roleText = string.IsNullOrWhiteSpace(targetRole) ? "vị trí IT mục tiêu" : targetRole;

            StudyResourceItem? PickRes(int idx) => resList.Count > 0 ? resList[idx % resList.Count] : null;
            var r0 = PickRes(0);
            var r1 = PickRes(1);
            var r2 = PickRes(2);
            var r3 = PickRes(3);

            string depthHint = targetLevel switch
            {
                3 => "tập trung System Design, trade-off hiệu năng & xử lý sự cố Production",
                2 => "tập trung tối ưu hóa, debug thực tế & kiến trúc sạch",
                _ => "tập trung nắm chắc khái niệm gốc, cú pháp chuẩn & ví dụ dễ hiểu"
            };

            return new StudyRoadmapPayload
            {
                Source = "instant_curated",
                Provider = "curated_engine",
                Summary = topics.Count > 0
                    ? $"Lộ trình 7 ngày bậc {levelName} tập trung vá {topics.Count} mảng kiến thức còn yếu ({string.Join(", ", topics.Take(3))}) cho {roleText}."
                    : $"Lộ trình 7 ngày bậc {levelName} củng cố kỹ năng và bứt phá điểm số cho {roleText}.",
                Days = new List<StudyRoadmapDayItem>
                {
                    new()
                    {
                        DayNumber = 1,
                        Title = "Hệ thống hóa lại lỗ hổng trọng tâm #1",
                        FocusTopic = t1,
                        EstimatedMinutes = 35,
                        ResourceTitle = r0?.Title,
                        ResourceUrl = r0?.Url,
                        Tasks = new()
                        {
                            $"Đọc lại giải thích kỹ thuật các câu sai thuộc mảng {t1} và ghi chú 3 điểm dễ nhầm nhất.",
                            $"Ôn tài liệu chuẩn ({r0?.Title ?? "tài liệu chính thống"}) theo hướng {depthHint}."
                        }
                    },
                    new()
                    {
                        DayNumber = 2,
                        Title = "Củng cố lỗ hổng trọng tâm #2",
                        FocusTopic = t2,
                        EstimatedMinutes = 35,
                        ResourceTitle = r1?.Title,
                        ResourceUrl = r1?.Url,
                        Tasks = new()
                        {
                            $"Xem kỹ nguyên lý và ví dụ thực tế của mảng {t2}.",
                            "Tự tóm tắt lại bằng 5 gạch đầu dòng theo cách hiểu của bản thân (không học vẹt)."
                        }
                    },
                    new()
                    {
                        DayNumber = 3,
                        Title = "Thực hành Code & Săn lỗi trọng tâm",
                        FocusTopic = t3,
                        EstimatedMinutes = 45,
                        ResourceTitle = r2?.Title,
                        ResourceUrl = r2?.Url,
                        Tasks = new()
                        {
                            $"Viết lại từ đầu các bài Code/SQL hoặc phân tích lỗi BugHunt ở mức {levelName}.",
                            "Tự kiểm tra biên dữ liệu (mảng rỗng, giá trị NULL, trùng lặp, độ phức tạp O(n))."
                        }
                    },
                    new()
                    {
                        DayNumber = 4,
                        Title = "Luyện giải nhanh chủ đề yếu",
                        FocusTopic = string.Join(" · ", topics.Take(2).DefaultIfEmpty(t1)),
                        EstimatedMinutes = 30,
                        ResourceTitle = r0?.Title,
                        ResourceUrl = r0?.Url,
                        Tasks = new()
                        {
                            "Bấm nút 'Ôn nhanh 5 câu chủ đề yếu' ngay trên hệ thống (không trừ lượt ngày) tới khi đạt ≥ 80%.",
                            "Với mỗi câu còn phân vân, mở link nguồn tham khảo để hiểu tận gốc lý do đáp án đúng."
                        }
                    },
                    new()
                    {
                        DayNumber = 5,
                        Title = "Thực chiến Tình huống IT & Phân tích 4 trụ cột",
                        FocusTopic = "Case Study & Quyết định kỹ thuật",
                        EstimatedMinutes = 40,
                        ResourceTitle = r3?.Title,
                        ResourceUrl = r3?.Url,
                        Tasks = new()
                        {
                            "Ôn tư duy xử lý sự cố theo 4 bước: Khoanh vùng nguyên nhân → Khả thi triển khai → Quản trị rủi ro → Tác động hệ thống.",
                            $"Đặt câu hỏi 'Nếu lưu lượng tăng gấp 5 lần ở {roleText} thì nút thắt nằm ở đâu?'."
                        }
                    },
                    new()
                    {
                        DayNumber = 6,
                        Title = "Chuẩn hóa trả lời Tự luận 1-1 STAR & Phong thái",
                        FocusTopic = "Phỏng vấn 1-1 STAR + Webcam/Micro",
                        EstimatedMinutes = 35,
                        ResourceTitle = r1?.Title,
                        ResourceUrl = r1?.Url,
                        Tasks = new()
                        {
                            "Chuẩn bị trước 2 câu chuyện dự án trong CV theo đúng khung STAR (nêu rõ công nghệ & con số kết quả).",
                            "Tập nói thành tiếng 60–90 giây/câu nhìn thẳng camera, giữ tốc độ 120–150 từ/phút và tránh đọc giấy."
                        }
                    },
                    new()
                    {
                        DayNumber = 7,
                        Title = "Thi thử lại Phiên 2 Vòng mục tiêu thăng bậc",
                        FocusTopic = $"Tổng ôn & Mục tiêu ≥ {promoteThreshold}đ",
                        EstimatedMinutes = 45,
                        ResourceTitle = r0?.Title,
                        ResourceUrl = r0?.Url,
                        Tasks = new()
                        {
                            $"Làm lại trọn vẹn 1 Phiên Phỏng vấn 2 Vòng ở bậc {levelName} với mục tiêu đạt ≥ {promoteThreshold} điểm và không bài nào dưới 40đ.",
                            "So sánh điểm mới trên Biểu đồ tiến bộ tại Sảnh Phỏng vấn để kiểm chứng mức cải thiện."
                        }
                    }
                }
            };
        }

        // =========================================================================
        // HELPER PRIVATE: PHÂN BỔ ĐỘ KHÓ THÍCH ỨNG 3 CẤP & SHUFFLE
        // =========================================================================

        private static List<BankEntry<T>> PickEntriesByAdaptiveDistribution<T>(
            List<BankEntry<T>> source,
            HashSet<string> targetTags,
            string? trackKey,
            int count,
            byte targetLevel)
        {
            if (count <= 0 || source.Count == 0) return new List<BankEntry<T>>();
            int safeCount = Math.Min(count, source.Count);
            var (needEasy, needMed, needHard) = AdaptiveLevelService.GetDifficultyDistribution(targetLevel, safeCount);

            double ScoreEntry(BankEntry<T> entry)
            {
                double w = 0;
                if (!string.IsNullOrWhiteSpace(trackKey) && string.Equals(entry.TrackKey, trackKey, StringComparison.OrdinalIgnoreCase))
                    w += 10.0;
                w += entry.Tags.Count(t => targetTags.Contains(t)) * 3.0;
                return w + Random.Shared.NextDouble() * 4.5;
            }

            var scored = source
                .Select(e => (Entry: e, Score: ScoreEntry(e)))
                .OrderByDescending(x => x.Score)
                .ToList();

            var chosenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var picked = new List<BankEntry<T>>(safeCount);

            void TakeFromTier(byte tier, int quota)
            {
                if (quota <= 0) return;
                foreach (var item in scored.Where(x => x.Entry.Difficulty == tier))
                {
                    if (quota <= 0) break;
                    if (chosenKeys.Add(item.Entry.ExternalKey))
                    {
                        picked.Add(item.Entry);
                        quota--;
                    }
                }
            }

            TakeFromTier(1, needEasy);
            TakeFromTier(2, needMed);
            TakeFromTier(3, needHard);

            if (picked.Count < safeCount)
            {
                byte prefTier = Math.Clamp(targetLevel, (byte)1, (byte)3);
                foreach (var item in scored.OrderBy(x => Math.Abs(x.Entry.Difficulty - prefTier)).ThenByDescending(x => x.Score))
                {
                    if (picked.Count >= safeCount) break;
                    if (chosenKeys.Add(item.Entry.ExternalKey))
                        picked.Add(item.Entry);
                }
            }

            return picked;
        }

        private static BugHuntBankItem CloneAndShuffleBugHunt(BugHuntBankItem src)
        {
            var indexed = src.Options.Select((text, idx) => (text, isCorrect: idx == src.CorrectOptionIndex)).ToList();
            ShuffleInPlace(indexed);
            int newCorrectIdx = indexed.FindIndex(x => x.isCorrect);

            return new BugHuntBankItem
            {
                Id = src.Id,
                Language = src.Language,
                Title = src.Title,
                Difficulty = src.Difficulty,
                Tags = new List<string>(src.Tags),
                Prompt = src.Prompt,
                CodeLines = new List<string>(src.CodeLines),
                BugLine = src.BugLine,
                Options = indexed.Select(x => x.text).ToList(),
                CorrectOptionIndex = newCorrectIdx >= 0 ? newCorrectIdx : 0,
                FixedCode = src.FixedCode,
                Explanation = src.Explanation
            };
        }

        private static CaseStudyBankItem CloneAndShuffleCaseStudy(CaseStudyBankItem src)
        {
            var steps = new List<CaseStudyStepItem>(src.Steps.Count);
            foreach (var st in src.Steps)
            {
                var opts = st.Options.Select(o => new CaseStudyOptionItem
                {
                    Text = o.Text,
                    Consequence = o.Consequence,
                    Scores = new CaseStudyOptionScore
                    {
                        Analysis = o.Scores.Analysis,
                        Feasibility = o.Scores.Feasibility,
                        Risk = o.Scores.Risk,
                        Impact = o.Scores.Impact
                    }
                }).ToList();

                ShuffleInPlace(opts);
                steps.Add(new CaseStudyStepItem
                {
                    Question = st.Question,
                    Options = opts
                });
            }

            return new CaseStudyBankItem
            {
                Id = src.Id,
                Title = src.Title,
                Domain = src.Domain,
                Difficulty = src.Difficulty,
                Tags = new List<string>(src.Tags),
                Context = src.Context,
                Constraints = new List<string>(src.Constraints),
                Steps = steps,
                BestSummary = src.BestSummary,
                QuestionItemId = src.QuestionItemId,
                SourceName = src.SourceName,
                SourceUrl = src.SourceUrl,
                BloomLevel = src.BloomLevel
            };
        }

        private static void ShuffleInPlace<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Shared.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
