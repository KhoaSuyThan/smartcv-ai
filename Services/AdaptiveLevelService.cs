using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    public interface IAdaptiveLevelService
    {
        Task<List<StudentTrackLevelDto>> GetStudentTrackLevelsAsync(int userId, CancellationToken ct = default);
        Task<StudentTrackLevelDto> GetStudentTrackLevelAsync(int userId, string trackKey, CancellationToken ct = default);
        Task<(byte CurrentLevel, byte EffectiveLevel)> ResolveEffectiveLevelAsync(int userId, string trackKey, byte? requestedLevel, CancellationToken ct = default);
        Task<LevelOutcomePayload?> ApplyCompletedRunAsync(InterviewRun run, CancellationToken ct = default);
    }

    /// <summary>
    /// Dịch vụ quản lý Phân bậc Năng lực Thích ứng 3 Cấp độ (1 = Cơ bản | 2 = Khá | 3 = Giỏi)
    /// theo 12 chuyên ngành IT chuẩn (SMARTCV-81).
    /// - Ma trận phân bổ độ khó: Cơ bản (70/30/0) · Khá (20/60/20) · Giỏi (0/35/65).
    /// - Thăng/lùi bậc tự động theo chuỗi phiên liên tiếp (chống cộng đúp qua LastRunId), đọc mốc động từ InterviewConfigs.
    /// </summary>
    public sealed class AdaptiveLevelService : IAdaptiveLevelService
    {
        public const byte LevelBasic = 1;
        public const byte LevelIntermediate = 2;
        public const byte LevelAdvanced = 3;

        public const int DefaultPromoteThreshold = 70;
        public const int DefaultDemoteThreshold = 55;
        public const int DefaultStreakRequired = 2;

        private readonly AppDbContext _db;
        private readonly IInterviewQuestionBankService _bank;

        public AdaptiveLevelService(AppDbContext db, IInterviewQuestionBankService bank)
        {
            _db = db;
            _bank = bank;
        }

        public static string GetLevelLabel(byte level) => level switch
        {
            LevelIntermediate => "Khá",
            LevelAdvanced => "Giỏi",
            _ => "Cơ bản"
        };

        public static string GetDifficultyBadgeLabel(byte difficulty) => difficulty switch
        {
            1 => "Cơ bản",
            3 => "Nâng cao",
            _ => "Trung bình"
        };

        public static string DifficultyToBankCode(byte difficulty) => difficulty switch
        {
            1 => "easy",
            3 => "hard",
            _ => "medium"
        };

        public static byte NormalizeDifficulty(string? raw, byte fallback = 2)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            string s = raw.Trim().ToLowerInvariant();
            if (s is "1" or "easy" or "dễ" or "de" or "cơ bản" or "co ban" or "basic")
                return 1;
            if (s is "3" or "hard" or "khó" or "kho" or "nâng cao" or "nang cao" or "giỏi" or "gioi" or "advanced")
                return 3;
            if (s is "2" or "medium" or "trung bình" or "trung binh" or "vừa" or "vua" or "khá" or "kha" or "intermediate")
                return 2;
            return fallback;
        }

        public static string DefaultBloomForDifficulty(byte difficulty) => difficulty switch
        {
            1 => "Understand",
            3 => "Analyze",
            _ => "Apply"
        };

        public static (string SourceName, string SourceUrl) GetCanonicalSourceForTrack(string trackKey, string bankType = "mcq")
        {
            string tk = (trackKey ?? string.Empty).Trim().ToLowerInvariant();
            if (bankType == "code_sql")
                return ("SQL Server, MariaDB & SQL Standard Documentation", "https://learn.microsoft.com/en-us/sql/t-sql/language-reference");
            if (bankType == "code_python")
                return ("Python Official Documentation & FastAPI Docs", "https://docs.python.org/3/");
            if (bankType == "code_js")
                return ("MDN Web Docs — JavaScript Guide", "https://developer.mozilla.org/en-US/docs/Web/JavaScript");

            return tk switch
            {
                "dotnet" => ("Microsoft Learn — ASP.NET Core & .NET", "https://learn.microsoft.com/en-us/aspnet/core/"),
                "java" => ("Oracle Java & Spring Boot Official Docs", "https://docs.spring.io/spring-boot/index.html"),
                "frontend" => ("MDN Web Docs & React/Vue Official Docs", "https://developer.mozilla.org/en-US/docs/Learn"),
                "js-ts" => ("MDN Web Docs & TypeScript Handbook", "https://www.typescriptlang.org/docs/handbook/intro.html"),
                "nodejs" => ("Node.js & Express Official Documentation", "https://nodejs.org/docs/latest/api/"),
                "python" => ("Python 3 & FastAPI Official Documentation", "https://fastapi.tiangolo.com/"),
                "sql-db" => ("PostgreSQL & SQL Server Official Documentation", "https://www.postgresql.org/docs/current/"),
                "dsa" => ("Giáo trình CTDL & Giải thuật / VisuAlgo", "https://visualgo.net/en"),
                "oop-solid" => ("Refactoring.Guru — Design Patterns & SOLID", "https://refactoring.guru/design-patterns"),
                "devops-git" => ("Docker Docs & Pro Git Official Book", "https://docs.docker.com/get-started/"),
                "network-sec" => ("OWASP Top 10 & MDN Web Security", "https://owasp.org/www-project-top-ten/"),
                "ai-qa-mobile" => ("Scikit-learn, ISTQB & Flutter Official Docs", "https://scikit-learn.org/stable/user_guide.html"),
                _ => ("Tài liệu chuẩn CNTT & MDN Web Docs", "https://developer.mozilla.org/en-US/")
            };
        }

        /// <summary>
        /// Quy về đúng 1 trong 12 mã chuyên ngành IT chuẩn theo thứ tự ưu tiên:
        /// 1) explicitTrackKey -> 2) khớp nguyên từ theo targetRole (tránh tag phụ CV lấn át) -> 3) fallback chấm điểm tags.
        /// </summary>
        public static string ResolveTrackKey(string? explicitTrackKey, IEnumerable<string>? tags, string? fallbackText = null)
        {
            var canonicalTracks = new (string Key, string[] Keywords)[]
            {
                ("ai-qa-mobile", new[] { "ai engineer", "machine learning", "deep learning", "data science", "ai", "ml", "rag", "llm", "nlp", "qa", "qc", "tester", "testing", "istqb", "selenium", "mobile", "flutter", "android", "react native", "ios" }),
                ("dotnet", new[] { "c#", "csharp", ".net", "dotnet", "asp.net", "ef core", "blazor", "linq" }),
                ("java", new[] { "spring boot", "spring", "java", "jpa", "hibernate", "jvm", "maven" }),
                ("frontend", new[] { "frontend", "front-end", "react", "vue", "angular", "html", "css", "tailwind", "nextjs", "next.js", "dom", "web ui" }),
                ("nodejs", new[] { "node.js", "nodejs", "express", "nestjs", "fastify", "npm" }),
                ("js-ts", new[] { "full-stack", "fullstack", "full stack", "typescript", "javascript", "es6" }),
                ("python", new[] { "python", "fastapi", "django", "flask", "asyncio", "pydantic", "pandas" }),
                ("sql-db", new[] { "sql", "database", "mariadb", "mysql", "postgresql", "sql server", "redis", "nosql", "mongodb", "indexing", "acid", "data engineer" }),
                ("dsa", new[] { "dsa", "algorithm", "data structures", "graph", "big-o", "binary search" }),
                ("oop-solid", new[] { "oop", "solid", "design patterns", "clean code", "architecture", "ddd", "microservices" }),
                ("devops-git", new[] { "docker", "devops", "linux", "ci/cd", "git", "kubernetes", "nginx", "github actions", "cloud" }),
                ("network-sec", new[] { "security", "owasp", "pentest", "cyber", "networking", "http", "https", "jwt", "oauth", "xss", "csrf", "sql injection", "tls" })
            };

            if (!string.IsNullOrWhiteSpace(explicitTrackKey))
            {
                string norm = explicitTrackKey.Trim().ToLowerInvariant();
                if (canonicalTracks.Any(t => t.Key == norm))
                    return norm;
            }

            static bool MatchesKeyword(string source, string kw)
            {
                if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(kw)) return false;
                string escaped = Regex.Escape(kw);
                // Khớp nguyên từ để "java" không khớp nhầm "javascript", "ai" không khớp nhầm "mail/detail"
                string pattern = $@"(?<![a-z0-9_]){escaped}(?![a-z0-9_])";
                return Regex.IsMatch(source, pattern, RegexOptions.IgnoreCase);
            }

            // Bước 2: Ưu tiên nhận diện theo tên vị trí mục tiêu trước
            string text = (fallbackText ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(text))
            {
                string roleBestKey = string.Empty;
                int roleBestScore = 0;
                foreach (var (key, keywords) in canonicalTracks)
                {
                    int score = 0;
                    foreach (string kw in keywords)
                    {
                        if (MatchesKeyword(text, kw))
                            score += kw.Contains(' ') ? 6 : 4;
                    }
                    if (score > roleBestScore)
                    {
                        roleBestScore = score;
                        roleBestKey = key;
                    }
                }
                if (roleBestScore > 0)
                    return roleBestKey;
            }

            // Bước 3: Fallback chấm điểm theo tập tag trích xuất từ CV/JD
            var tagList = (tags ?? Enumerable.Empty<string>())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim().ToLowerInvariant())
                .ToList();

            string bestKey = "dotnet";
            int bestScore = 0;

            foreach (var (key, keywords) in canonicalTracks)
            {
                int score = 0;
                foreach (string kw in keywords)
                {
                    if (tagList.Any(t => t == kw || MatchesKeyword(t, kw)))
                        score += 4;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    bestKey = key;
                }
            }

            return bestKey;
        }

        /// <summary>
        /// Ma trận phân bổ số lượng câu hỏi (Dễ / Trung bình / Nâng cao) theo bậc năng lực mục tiêu:
        /// - Bậc 1 (Cơ bản): 70% Dễ · 30% Trung bình · 0% Nâng cao
        /// - Bậc 2 (Khá):    20% Dễ · 60% Trung bình · 20% Nâng cao
        /// - Bậc 3 (Giỏi):    0% Dễ · 35% Trung bình · 65% Nâng cao
        /// Luôn đảm bảo Easy + Medium + Hard == totalCount.
        /// </summary>
        public static (int Easy, int Medium, int Hard) GetDifficultyDistribution(byte targetLevel, int totalCount)
        {
            if (totalCount <= 0) return (0, 0, 0);
            byte lvl = Math.Clamp(targetLevel, LevelBasic, LevelAdvanced);

            if (totalCount == 1)
            {
                return lvl switch
                {
                    LevelBasic => (1, 0, 0),
                    LevelIntermediate => (0, 1, 0),
                    _ => (0, 0, 1)
                };
            }

            if (lvl == LevelBasic)
            {
                int easy = (int)Math.Round(totalCount * 0.70, MidpointRounding.AwayFromZero);
                int medium = Math.Max(0, totalCount - easy);
                if (medium == 0 && totalCount >= 2)
                {
                    easy = totalCount - 1;
                    medium = 1;
                }
                return (easy, medium, 0);
            }

            if (lvl == LevelIntermediate)
            {
                int easy = (int)Math.Round(totalCount * 0.20, MidpointRounding.AwayFromZero);
                int hard = (int)Math.Round(totalCount * 0.20, MidpointRounding.AwayFromZero);
                int medium = totalCount - easy - hard;
                if (medium < 1)
                {
                    medium = 1;
                    int remain = totalCount - medium;
                    easy = remain / 2;
                    hard = remain - easy;
                }
                return (easy, medium, hard);
            }

            // Bậc 3 (Giỏi): 0% Dễ · 35% Trung bình · 65% Nâng cao
            int hardCount = (int)Math.Round(totalCount * 0.65, MidpointRounding.AwayFromZero);
            int medCount = Math.Max(0, totalCount - hardCount);
            if (medCount == 0 && totalCount >= 2)
            {
                hardCount = totalCount - 1;
                medCount = 1;
            }
            return (0, medCount, hardCount);
        }

        /// <summary>
        /// Hàm thuần tính kết quả thăng/lùi bậc sau khi hoàn tất Phiên 2 Vòng.
        /// </summary>
        public static (byte NewLevel, byte NewPassStreak, byte NewFailStreak, LevelOutcomePayload Outcome) ComputeLevelTransition(
            byte currentLevel,
            byte targetLevelUsed,
            byte passStreak,
            byte failStreak,
            int finalScore,
            string trackKey,
            string trackLabel,
            int promoteThreshold = DefaultPromoteThreshold,
            int demoteThreshold = DefaultDemoteThreshold,
            int streakRequired = DefaultStreakRequired)
        {
            int promoteMin = Math.Clamp(promoteThreshold, 50, 95);
            int demoteMax = Math.Clamp(demoteThreshold, 20, Math.Min(65, promoteMin - 5));
            int reqStreak = Math.Clamp(streakRequired, 1, 5);

            byte cur = Math.Clamp(currentLevel, LevelBasic, LevelAdvanced);
            byte used = Math.Clamp(targetLevelUsed, LevelBasic, LevelAdvanced);
            byte newLvl = cur;
            byte newPass = passStreak;
            byte newFail = failStreak;
            string action;
            string msg;

            if (used < cur)
            {
                action = "practice_lower";
                msg = $"Bạn vừa ôn tập ở mức {GetLevelLabel(used)} (thấp hơn bậc hiện tại {GetLevelLabel(cur)}). Để tích lũy thăng bậc, hãy chọn thi đúng mức {GetLevelLabel(cur)}.";
            }
            else if (finalScore >= promoteMin)
            {
                newFail = 0;
                if (cur < LevelAdvanced)
                {
                    newPass = (byte)(passStreak + 1);
                    if (newPass >= reqStreak)
                    {
                        newLvl = (byte)(cur + 1);
                        newPass = 0;
                        action = "promoted";
                        msg = $"Chúc mừng! Bạn đạt ≥ {promoteMin} điểm trong {reqStreak} phiên liên tiếp và chính thức thăng từ bậc {GetLevelLabel(cur)} lên bậc {GetLevelLabel(newLvl)} chuyên ngành {trackLabel}.";
                    }
                    else
                    {
                        action = "unchanged";
                        msg = $"Kết quả tốt ({finalScore}đ)! Bạn đạt {newPass}/{reqStreak} phiên ≥ {promoteMin}đ ở bậc {GetLevelLabel(cur)} — thêm {reqStreak - newPass} phiên ≥ {promoteMin}đ nữa để lên bậc {GetLevelLabel((byte)(cur + 1))}.";
                    }
                }
                else
                {
                    newPass = (byte)Math.Min(reqStreak, passStreak + 1);
                    action = "unchanged";
                    msg = $"Phong độ xuất sắc ({finalScore}đ)! Bạn tiếp tục giữ vững bậc cao nhất — Giỏi (3/3) ở chuyên ngành {trackLabel}.";
                }
            }
            else if (finalScore < demoteMax)
            {
                newPass = 0;
                if (cur > LevelBasic)
                {
                    newFail = (byte)(failStreak + 1);
                    if (newFail >= reqStreak)
                    {
                        newLvl = (byte)(cur - 1);
                        newFail = 0;
                        action = "demoted";
                        msg = $"Hệ thống tạm điều chỉnh chuyên ngành {trackLabel} từ bậc {GetLevelLabel(cur)} về bậc {GetLevelLabel(newLvl)} sau {reqStreak} phiên liên tiếp dưới {demoteMax}đ để bạn củng cố chắc nền tảng.";
                    }
                    else
                    {
                        action = "unchanged";
                        msg = $"Điểm phiên này là {finalScore}đ (< {demoteMax}đ). Hãy xem kỹ phần kiến thức cần cải thiện; nếu tiếp tục dưới {demoteMax}đ thêm {reqStreak - newFail} phiên, hệ thống sẽ điều chỉnh về bậc {GetLevelLabel((byte)(cur - 1))}.";
                    }
                }
                else
                {
                    newFail = (byte)Math.Min(reqStreak, failStreak + 1);
                    action = "unchanged";
                    msg = "Bạn đang ở bậc Cơ bản (1/3). Xem kỹ lời giải thích và nguồn tài liệu gợi ý bên dưới để cải thiện điểm ở lượt sau.";
                }
            }
            else
            {
                newPass = 0;
                newFail = 0;
                action = "unchanged";
                msg = $"Bạn duy trì ổn định bậc {GetLevelLabel(cur)} ({finalScore}đ). Đạt ≥ {promoteMin}đ trong {reqStreak} phiên liên tiếp ở mức {GetLevelLabel(cur)} để mở khóa bậc tiếp theo.";
            }

            var outcome = new LevelOutcomePayload
            {
                TrackKey = trackKey,
                TrackLabel = trackLabel,
                PreviousLevel = cur,
                NewLevel = newLvl,
                TargetLevelUsed = used,
                PassStreak = newPass,
                FailStreak = newFail,
                Action = action,
                Message = msg
            };

            return (newLvl, newPass, newFail, outcome);
        }

        public async Task<List<StudentTrackLevelDto>> GetStudentTrackLevelsAsync(int userId, CancellationToken ct = default)
        {
            var saved = await _db.StudentTrackLevels.AsNoTracking()
                .Where(x => x.UserID == userId)
                .ToDictionaryAsync(x => x.TrackKey, StringComparer.OrdinalIgnoreCase, ct);

            return _bank.GetTrackOptions()
                .Select(track =>
                {
                    saved.TryGetValue(track.Key, out var row);
                    byte lvl = row != null ? Math.Clamp(row.CurrentLevel, LevelBasic, LevelAdvanced) : LevelBasic;
                    return new StudentTrackLevelDto
                    {
                        TrackKey = track.Key,
                        TrackLabel = track.Label,
                        CurrentLevel = lvl,
                        LevelLabel = GetLevelLabel(lvl),
                        PassStreak = row?.PassStreak ?? 0,
                        FailStreak = row?.FailStreak ?? 0,
                        TotalRuns = row?.TotalRuns ?? 0,
                        BestScore = row?.BestScore ?? 0,
                        LastLevelChange = row?.LastLevelChange
                    };
                })
                .ToList();
        }

        public async Task<StudentTrackLevelDto> GetStudentTrackLevelAsync(int userId, string trackKey, CancellationToken ct = default)
        {
            string tk = ResolveTrackKey(trackKey, null);
            var track = _bank.FindTrack(tk);
            var row = await _db.StudentTrackLevels.AsNoTracking()
                .FirstOrDefaultAsync(x => x.UserID == userId && x.TrackKey == tk, ct);

            byte lvl = row != null ? Math.Clamp(row.CurrentLevel, LevelBasic, LevelAdvanced) : LevelBasic;
            return new StudentTrackLevelDto
            {
                TrackKey = tk,
                TrackLabel = track?.Label ?? tk,
                CurrentLevel = lvl,
                LevelLabel = GetLevelLabel(lvl),
                PassStreak = row?.PassStreak ?? 0,
                FailStreak = row?.FailStreak ?? 0,
                TotalRuns = row?.TotalRuns ?? 0,
                BestScore = row?.BestScore ?? 0,
                LastLevelChange = row?.LastLevelChange
            };
        }

        public async Task<(byte CurrentLevel, byte EffectiveLevel)> ResolveEffectiveLevelAsync(
            int userId,
            string trackKey,
            byte? requestedLevel,
            CancellationToken ct = default)
        {
            string tk = ResolveTrackKey(trackKey, null);
            var row = await _db.StudentTrackLevels.AsNoTracking()
                .FirstOrDefaultAsync(x => x.UserID == userId && x.TrackKey == tk, ct);

            byte current = row != null ? Math.Clamp(row.CurrentLevel, LevelBasic, LevelAdvanced) : LevelBasic;
            byte effective = requestedLevel.HasValue
                ? Math.Clamp(requestedLevel.Value, LevelBasic, current)
                : current;

            return (current, effective);
        }

        /// <summary>
        /// Cập nhật bậc năng lực thích ứng khi 1 Phiên 2 Vòng kết thúc (idempotent chống cộng đúp qua LastRunId &amp; LevelOutcomeJson).
        /// </summary>
        public async Task<LevelOutcomePayload?> ApplyCompletedRunAsync(InterviewRun run, CancellationToken ct = default)
        {
            if (run.Status != InterviewRun.StatusPassed && run.Status != InterviewRun.StatusFailed)
                return null;
            if (!run.FinalScore.HasValue)
                return null;

            if (!string.IsNullOrWhiteSpace(run.LevelOutcomeJson))
            {
                try { return JsonSerializer.Deserialize<LevelOutcomePayload>(run.LevelOutcomeJson); } catch { }
            }

            string trackKey = ResolveTrackKey(run.TargetTrackKey, null, run.TargetRole);
            string trackLabel = _bank.FindTrack(trackKey)?.Label ?? trackKey;

            var row = await _db.StudentTrackLevels
                .FirstOrDefaultAsync(x => x.UserID == run.UserID && x.TrackKey == trackKey, ct);

            if (row != null && row.LastRunId == run.Id)
                return null;

            if (row == null)
            {
                row = new StudentTrackLevel
                {
                    UserID = run.UserID,
                    TrackKey = trackKey,
                    CurrentLevel = LevelBasic,
                    PassStreak = 0,
                    FailStreak = 0,
                    TotalRuns = 0,
                    BestScore = 0,
                    UpdatedAt = DateTime.UtcNow
                };
                _db.StudentTrackLevels.Add(row);
            }

            byte targetUsed = run.DifficultyLevel is >= LevelBasic and <= LevelAdvanced
                ? run.DifficultyLevel
                : row.CurrentLevel;

            var ivCfg = await _db.InterviewConfigs.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1, ct);
            int promoteMin = ivCfg?.LevelPromoteThreshold ?? DefaultPromoteThreshold;
            int demoteMax = ivCfg?.LevelDemoteThreshold ?? DefaultDemoteThreshold;
            int reqStreak = ivCfg?.LevelStreakRequired ?? DefaultStreakRequired;

            var (newLvl, newPass, newFail, outcome) = ComputeLevelTransition(
                row.CurrentLevel,
                targetUsed,
                row.PassStreak,
                row.FailStreak,
                run.FinalScore.Value,
                trackKey,
                trackLabel,
                promoteMin,
                demoteMax,
                reqStreak);

            row.CurrentLevel = newLvl;
            row.PassStreak = newPass;
            row.FailStreak = newFail;
            row.TotalRuns += 1;
            if (run.FinalScore.Value > row.BestScore)
                row.BestScore = run.FinalScore.Value;
            row.LastRunId = run.Id;
            if (outcome.Action is "promoted" or "demoted")
            {
                row.LastLevelChange = outcome.Action;
                row.LastLevelChangeAt = DateTime.UtcNow;
            }
            row.UpdatedAt = DateTime.UtcNow;

            run.TargetTrackKey = trackKey;
            run.LevelOutcomeJson = JsonSerializer.Serialize(outcome);
            await _db.SaveChangesAsync(ct);

            return outcome;
        }
    }
}
