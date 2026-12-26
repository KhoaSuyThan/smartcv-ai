using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    // =========================================================================
    // DTO CHUẨN CAMELCASE CHO CHẤM GIT THẾ HỆ 2 (AST @SHA, EVOLUTION, LIVE CODE)
    // =========================================================================

    public sealed class GitCodeFileInputDto
    {
        [JsonProperty("repo")]
        public string Repo { get; set; } = string.Empty;
        [JsonProperty("commit_sha")]
        public string CommitSha { get; set; } = string.Empty;
        [JsonProperty("path")]
        public string Path { get; set; } = string.Empty;
        [JsonProperty("content")]
        public string Content { get; set; } = string.Empty;
    }

    public sealed class GitCodeEvidenceApiRequest
    {
        [JsonProperty("files")]
        public List<GitCodeFileInputDto> Files { get; set; } = new();
        [JsonProperty("required_skills")]
        public List<string> RequiredSkills { get; set; } = new();
        [JsonProperty("optional_skills")]
        public List<string> OptionalSkills { get; set; } = new();
    }

    public sealed class GitCodeEvidenceItemDto
    {
        [JsonProperty("repo")]
        public string Repo { get; set; } = string.Empty;
        [JsonProperty("commitSha")]
        public string CommitSha { get; set; } = string.Empty;
        [JsonProperty("commitShaShort")]
        public string CommitShaShort { get; set; } = string.Empty;
        [JsonProperty("filePath")]
        public string FilePath { get; set; } = string.Empty;
        [JsonProperty("symbolName")]
        public string SymbolName { get; set; } = string.Empty;
        [JsonProperty("role")]
        public string Role { get; set; } = "execution";
        [JsonProperty("startLine")]
        public int StartLine { get; set; }
        [JsonProperty("endLine")]
        public int EndLine { get; set; }
        [JsonProperty("lineRange")]
        public string LineRange { get; set; } = string.Empty;
        [JsonProperty("score")]
        public double Score { get; set; }
        [JsonProperty("snippet")]
        public string Snippet { get; set; } = string.Empty;
        [JsonProperty("matchedSkill")]
        public string MatchedSkill { get; set; } = string.Empty;
        [JsonProperty("blobUrl")]
        public string BlobUrl { get; set; } = string.Empty;
    }

    public sealed class GitSkillEvidenceResultDto
    {
        [JsonProperty("skill")]
        public string Skill { get; set; } = string.Empty;
        [JsonProperty("alternatives")]
        public List<string> Alternatives { get; set; } = new();
        [JsonProperty("priority")]
        public string Priority { get; set; } = "required";
        [JsonProperty("status")]
        public string Status { get; set; } = "missing"; // execution_proof | config_only | missing
        [JsonProperty("note")]
        public string Note { get; set; } = string.Empty;
        [JsonProperty("evidences")]
        public List<GitCodeEvidenceItemDto> Evidences { get; set; } = new();
    }

    public sealed class GitLiveCodeChallengeDto
    {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;
        [JsonProperty("title")]
        public string Title { get; set; } = string.Empty;
        [JsonProperty("repo")]
        public string Repo { get; set; } = string.Empty;
        [JsonProperty("commitShaShort")]
        public string CommitShaShort { get; set; } = string.Empty;
        [JsonProperty("filePath")]
        public string FilePath { get; set; } = string.Empty;
        [JsonProperty("symbolName")]
        public string SymbolName { get; set; } = string.Empty;
        [JsonProperty("lineRange")]
        public string LineRange { get; set; } = string.Empty;
        [JsonProperty("matchedSkill")]
        public string MatchedSkill { get; set; } = string.Empty;
        [JsonProperty("language")]
        public string Language { get; set; } = "code";
        [JsonProperty("blobUrl")]
        public string BlobUrl { get; set; } = string.Empty;
        [JsonProperty("mutationKind")]
        public string MutationKind { get; set; } = string.Empty;
        [JsonProperty("prompt")]
        public string Prompt { get; set; } = string.Empty;
        [JsonProperty("startLineNumber")]
        public int StartLineNumber { get; set; } = 1;
        [JsonProperty("codeLines")]
        public List<string> CodeLines { get; set; } = new();
        [JsonProperty("bugLine")]
        public int BugLine { get; set; } = 1;
        [JsonProperty("absoluteBugLine")]
        public int AbsoluteBugLine { get; set; } = 1;
        [JsonProperty("originalLine")]
        public string OriginalLine { get; set; } = string.Empty;
        [JsonProperty("mutatedLine")]
        public string MutatedLine { get; set; } = string.Empty;
        [JsonProperty("options")]
        public List<string> Options { get; set; } = new();
        [JsonProperty("correctOptionIndex")]
        public int CorrectOptionIndex { get; set; }
        [JsonProperty("explanation")]
        public string Explanation { get; set; } = string.Empty;
    }

    public sealed class GitStylometryRepoDto
    {
        [JsonProperty("repo")]
        public string Repo { get; set; } = string.Empty;
        [JsonProperty("commentDensityPct")]
        public double CommentDensityPct { get; set; }
        [JsonProperty("boilerplateCommentPct")]
        public double BoilerplateCommentPct { get; set; }
        [JsonProperty("avgFuncLines")]
        public double AvgFuncLines { get; set; }
        [JsonProperty("namingStyle")]
        public string NamingStyle { get; set; } = "mixed";
    }

    public sealed class GitStylometrySummaryDto
    {
        [JsonProperty("styleShiftDetected")]
        public bool StyleShiftDetected { get; set; }
        [JsonProperty("summaryNote")]
        public string SummaryNote { get; set; } = string.Empty;
        [JsonProperty("repoProfiles")]
        public List<GitStylometryRepoDto> RepoProfiles { get; set; } = new();
    }

    public sealed class GitSecurityFindingDto
    {
        [JsonProperty("type")]
        public string Type { get; set; } = string.Empty;
        [JsonProperty("kind")]
        public string Kind { get; set; } = string.Empty;
        [JsonProperty("repo")]
        public string Repo { get; set; } = string.Empty;
        [JsonProperty("filePath")]
        public string FilePath { get; set; } = string.Empty;
        [JsonProperty("line")]
        public int Line { get; set; }
        [JsonProperty("maskedPreview")]
        public string? MaskedPreview { get; set; }
        [JsonProperty("excerpt")]
        public string? Excerpt { get; set; }
        [JsonProperty("commitShaShort")]
        public string CommitShaShort { get; set; } = string.Empty;
    }

    public sealed class GitCodeEvidenceApiResponse
    {
        [JsonProperty("success")]
        public bool Success { get; set; }
        [JsonProperty("engine")]
        public string Engine { get; set; } = string.Empty;
        [JsonProperty("latencyMs")]
        public double LatencyMs { get; set; }
        [JsonProperty("filesAnalyzed")]
        public int FilesAnalyzed { get; set; }
        [JsonProperty("chunksParsed")]
        public int ChunksParsed { get; set; }
        [JsonProperty("executionChunksCount")]
        public int ExecutionChunksCount { get; set; }
        [JsonProperty("configChunksCount")]
        public int ConfigChunksCount { get; set; }
        [JsonProperty("criteriaCount")]
        public int CriteriaCount { get; set; }
        [JsonProperty("executionProvenCount")]
        public int ExecutionProvenCount { get; set; }
        [JsonProperty("configOnlyCount")]
        public int ConfigOnlyCount { get; set; }
        [JsonProperty("missingCount")]
        public int MissingCount { get; set; }
        [JsonProperty("techPresencePct")]
        public int TechPresencePct { get; set; }
        [JsonProperty("executionCoveragePct")]
        public int ExecutionCoveragePct { get; set; }
        [JsonProperty("skillEvidences")]
        public List<GitSkillEvidenceResultDto> SkillEvidences { get; set; } = new();
        [JsonProperty("topSnippets")]
        public List<GitCodeEvidenceItemDto> TopSnippets { get; set; } = new();
        [JsonProperty("liveCodeChallenges")]
        public List<GitLiveCodeChallengeDto> LiveCodeChallenges { get; set; } = new();
        [JsonProperty("stylometry")]
        public GitStylometrySummaryDto? Stylometry { get; set; }
        [JsonProperty("securityFindings")]
        public List<GitSecurityFindingDto> SecurityFindings { get; set; } = new();
        [JsonProperty("promptInjectionFindings")]
        public List<GitSecurityFindingDto> PromptInjectionFindings { get; set; } = new();
    }

    /// <summary>
    /// Hồ sơ Tiến hóa Lịch sử Commit giúp HR phân biệt dự án làm vội (đẩy dồn 1–2 ngày) vs làm chi tiết lâu dài.
    /// </summary>
    public sealed class GitCommitEvolutionDto
    {
        [JsonProperty("paceLabel")]
        public string PaceLabel { get; set; } = "Làm chi tiết theo tiến trình";
        [JsonProperty("paceLevel")]
        public string PaceLevel { get; set; } = "steady"; // steady | moderate | rushed
        [JsonProperty("firstCommitDate")]
        public string FirstCommitDate { get; set; } = string.Empty;
        [JsonProperty("lastCommitDate")]
        public string LastCommitDate { get; set; } = string.Empty;
        [JsonProperty("projectSpanDays")]
        public int ProjectSpanDays { get; set; }
        [JsonProperty("activeDaysCount")]
        public int ActiveDaysCount { get; set; }
        [JsonProperty("totalCommitsSampled")]
        public int TotalCommitsSampled { get; set; }
        [JsonProperty("maxSingleDayCommits")]
        public int MaxSingleDayCommits { get; set; }
        [JsonProperty("peakDaySharePct")]
        public int PeakDaySharePct { get; set; }
        [JsonProperty("sampledAdditions")]
        public int? SampledAdditions { get; set; }
        [JsonProperty("sampledDeletions")]
        public int? SampledDeletions { get; set; }
        [JsonProperty("churnRatioPct")]
        public double? ChurnRatioPct { get; set; }
        [JsonProperty("summaryNote")]
        public string SummaryNote { get; set; } = string.Empty;
        [JsonProperty("dailyTimeline")]
        public List<GitDailyCommitPointDto> DailyTimeline { get; set; } = new();
    }

    public sealed class GitDailyCommitPointDto
    {
        [JsonProperty("date")]
        public string Date { get; set; } = string.Empty;
        [JsonProperty("commits")]
        public int Commits { get; set; }
    }

    /// <summary>
    /// Tín hiệu Forensics khách quan (hướng bằng chứng, không kết tội nhị phân) cho kho mã nguồn GitHub/GitLab.
    /// </summary>
    public sealed class GitAuthenticityForensics
    {
        [JsonProperty("verdictLevel")]
        public string VerdictLevel { get; set; } = "verified"; // verified | verify_in_interview | integrity_alert
        [JsonProperty("verdictLabel")]
        public string VerdictLabel { get; set; } = "Tiến trình & tính toàn vẹn tốt";
        [JsonProperty("developmentPattern")]
        public string DevelopmentPattern { get; set; } = "incremental"; // incremental | single_day_bulk_push | sparse
        [JsonProperty("codeFileCount")]
        public int CodeFileCount { get; set; }
        [JsonProperty("coreCommitAuthorPct")]
        public int CoreCommitAuthorPct { get; set; }
        [JsonProperty("maskedSecretCount")]
        public int MaskedSecretCount { get; set; }
        [JsonProperty("promptInjectionCount")]
        public int PromptInjectionCount { get; set; }
        [JsonProperty("signals")]
        public List<string> Signals { get; set; } = new();
    }

    /// <summary>
    /// Ngữ cảnh đoạn mã thực tế dùng để nhúng vào câu hỏi Vòng 2 Phỏng vấn AI 1-1 &amp; phiếu vấn đáp Doanh nghiệp.
    /// </summary>
    public sealed class InterviewCodeEvidenceContext
    {
        [JsonProperty("repo")]
        public string Repo { get; set; } = string.Empty;
        [JsonProperty("commitShaShort")]
        public string CommitShaShort { get; set; } = string.Empty;
        [JsonProperty("filePath")]
        public string FilePath { get; set; } = string.Empty;
        [JsonProperty("symbolName")]
        public string SymbolName { get; set; } = string.Empty;
        [JsonProperty("lineRange")]
        public string LineRange { get; set; } = string.Empty;
        [JsonProperty("matchedSkill")]
        public string MatchedSkill { get; set; } = string.Empty;
        [JsonProperty("blobUrl")]
        public string BlobUrl { get; set; } = string.Empty;
        [JsonProperty("codeSnippet")]
        public string CodeSnippet { get; set; } = string.Empty;
        [JsonProperty("expectedInsight")]
        public string ExpectedInsight { get; set; } = string.Empty;
    }

    /// <summary>
    /// Bộ công cụ kiểm chứng mã nguồn Git Thế hệ 2 cho SmartCV AI (Phần III - 3A):
    /// - Chuẩn hóa tiêu chí kỹ thuật (OR-group, loại kỹ năng mềm).
    /// - Chọn tệp lõi &amp; tải song song qua raw.githubusercontent.com / GitLab raw theo commit SHA (ngân sách 3.5s, 0 tốn quota API).
    /// - Fallback C# AST-lite, che mờ khóa bí mật và cô lập Indirect Prompt Injection khi Python tạm offline.
    /// - Tính Tiến trình Commit Evolution (dd/MM + Churn %), Forensics khách quan và hậu kiểm trích dẫn câu hỏi AI.
    /// </summary>
    public static class GitCodeEvidenceHelper
    {
        private static readonly Regex HtmlTagRegex = new("<[^>]*>", RegexOptions.Compiled);

        private static readonly string[] KnownTechSkills =
        {
            "ASP.NET Core", "Entity Framework", "Spring Boot", "Spring Security", "Next.js", "Node.js",
            "Vue.js", "React Native", "SQL Server", "PostgreSQL", "Machine Learning", "Deep Learning",
            "Computer Vision", "Clean Architecture", "REST API", "Unit Test", "Automation Testing",
            "Microservices", "RabbitMQ", "GraphQL", "WebSocket", "TypeScript", "JavaScript",
            "FastAPI", "Django", "Flask", "Laravel", "Yii2", "Flutter", "Docker", "Kubernetes",
            "MySQL", "MongoDB", "Redis", "Kafka", "Python", "React", "Angular", "Express",
            "JWT", "OAuth", "ONNX", "RAG", "LLM", "C#", ".NET", "Java", "Kotlin", "PHP", "Go", "Dart", "SQL", "CI/CD"
        };

        private static readonly HashSet<string> SoftSkillBlacklist = new(StringComparer.OrdinalIgnoreCase)
        {
            "english", "toeic", "ielts", "tiếng anh", "scrum", "kanban", "agile", "jira",
            "teamwork", "communication", "giao tiếp", "làm việc nhóm", "leadership", "office",
            "excel", "word", "powerpoint", "figma", "photoshop", "business analysis"
        };

        private static readonly string[] IgnoredPathSegments =
        {
            "/node_modules/", "/vendor/", "/bin/", "/obj/", "/dist/", "/build/", "/target/",
            "/.git/", "/migrations/", "/wwwroot/lib/", "/packages/", "/__pycache__/", "/.venv/",
            "/venv/", "/coverage/", "/.next/", "/.nuxt/", "/out/", "/pods/"
        };

        private static readonly HashSet<string> ExecExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".cs", ".py", ".ts", ".tsx", ".js", ".jsx", ".mjs", ".java", ".kt", ".php", ".go", ".dart", ".sql", ".vue"
        };

        private static readonly HashSet<string> ManifestNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "package.json", "requirements.txt", "pyproject.toml", "pom.xml", "build.gradle",
            "composer.json", "go.mod", "pubspec.yaml", "dockerfile", "docker-compose.yml",
            "docker-compose.yaml", "appsettings.json", "application.yml", "application.properties"
        };

        private static readonly Regex SecretKeyRegex = new(
            @"\b(sk-(?:proj-|ant-)?[A-Za-z0-9_-]{20,}|(?:ghp|gho|ghu|ghs)_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{22,}|AIza[0-9A-Za-z\-_]{30,}|AKIA[0-9A-Z]{16}|gsk_[A-Za-z0-9]{24,})\b",
            RegexOptions.Compiled);

        private static readonly Regex PromptInjectionRegex = new(
            @"(?:ignore|disregard|forget)\s+(?:all\s+)?(?:previous|prior|above|system)\s+(?:instructions|prompts|rules)|(?:bỏ qua|quên đi)\s+(?:mọi\s+|tất cả\s+)?(?:hướng dẫn|chỉ thị)|(?:give|assign|chấm)\s+(?:this\s+)?(?:candidate|ứng viên|hồ sơ)?\s*(?:score\s+of\s+)?100",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static (List<string> Required, List<string> Optional, string CriteriaSourceLabel) ResolveTechnicalCriteria(
            Job? job,
            string roleHint,
            string cvHintText,
            IEnumerable<string>? repoLanguages,
            string? readmeText)
        {
            var req = new List<string>();
            var opt = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddSkill(List<string> target, string raw)
            {
                string s = (raw ?? string.Empty).Trim();
                if (s.Length < 2 || SoftSkillBlacklist.Contains(s)) return;
                if (!seen.Add(s)) return;
                target.Add(s);
            }

            string sourceLabel;
            if (job != null)
            {
                sourceLabel = "Tiêu chí kỹ thuật từ JD doanh nghiệp";
                string jdDesc = HtmlTagRegex.Replace(job.Description ?? string.Empty, " ");
                string jdReq = HtmlTagRegex.Replace(job.Requirements ?? string.Empty, " ");
                string jdBody = $"{roleHint}\n{job.Title}\n{jdReq}\n{jdDesc}";
                foreach (var orGroup in ExtractOrSkillGroups(jdBody)) AddSkill(req, orGroup);
                foreach (var sk in ExtractKnownSkillsFromText(jdBody, 12))
                {
                    if (req.Count < 8) AddSkill(req, sk);
                    else AddSkill(opt, sk);
                }
                foreach (var cvSk in ExtractKnownSkillsFromText(cvHintText, 6)) AddSkill(opt, cvSk);
            }
            else if (!string.IsNullOrWhiteSpace(cvHintText))
            {
                sourceLabel = "Kỹ năng kỹ thuật khai báo trong CV";
                foreach (var orGroup in ExtractOrSkillGroups($"{roleHint}\n{cvHintText}")) AddSkill(req, orGroup);
                foreach (var sk in ExtractKnownSkillsFromText($"{roleHint}\n{cvHintText}", 12)) AddSkill(req, sk);
            }
            else
            {
                sourceLabel = "Công nghệ khai báo trong Repo & README";
                foreach (var lang in repoLanguages ?? Enumerable.Empty<string>()) AddSkill(req, lang);
                foreach (var sk in ExtractKnownSkillsFromText($"{roleHint}\n{readmeText}", 10)) AddSkill(req, sk);
            }

            if (req.Count == 0)
            {
                foreach (var lang in repoLanguages ?? Enumerable.Empty<string>()) AddSkill(req, lang);
                foreach (var sk in ExtractKnownSkillsFromText(readmeText ?? string.Empty, 6)) AddSkill(opt, sk);
            }

            return (req.Take(10).ToList(), opt.Take(6).ToList(), sourceLabel);
        }

        private static List<string> ExtractOrSkillGroups(string text)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return result;
            var orRegex = new Regex(
                @"\b(MySQL|PostgreSQL|SQL Server|MongoDB|React|Vue(?:\.js)?|Angular|Java|C#|Python|Node\.js|Spring Boot|ASP\.NET Core|FastAPI|Django)\s*(?:hoặc|or|\|)\s*(MySQL|PostgreSQL|SQL Server|MongoDB|React|Vue(?:\.js)?|Angular|Java|C#|Python|Node\.js|Spring Boot|ASP\.NET Core|FastAPI|Django)\b",
                RegexOptions.IgnoreCase);
            foreach (Match m in orRegex.Matches(text))
            {
                string a = m.Groups[1].Value.Trim();
                string b = m.Groups[2].Value.Trim();
                if (!a.Equals(b, StringComparison.OrdinalIgnoreCase))
                    result.Add($"{a} / {b}");
            }
            return result;
        }

        public static List<string> ExtractKnownSkillsFromText(string text, int limit = 12)
        {
            var found = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return found;
            foreach (string kw in KnownTechSkills)
            {
                string esc = Regex.Escape(kw);
                string pat = kw.Length <= 3
                    ? $@"(?<![A-Za-z0-9+#]){esc}(?![A-Za-z0-9+#])"
                    : $@"(?<![A-Za-z0-9]){esc}(?![A-Za-z0-9])";
                if (Regex.IsMatch(text, pat, RegexOptions.IgnoreCase))
                {
                    found.Add(kw);
                    if (found.Count >= limit) break;
                }
            }
            return found;
        }

        public static (List<string> SelectedPaths, int TotalCodeFileCount) SelectCandidateFilesFromTree(
            JObject? treeObj,
            IEnumerable<string> targetSkills,
            int maxExecFiles = 5,
            int maxManifestFiles = 2)
        {
            var treeArr = treeObj?["tree"] as JArray;
            if (treeArr == null || treeArr.Count == 0)
                return (new List<string>(), 0);

            var skillTokens = targetSkills
                .SelectMany(s => Regex.Split(s.ToLowerInvariant(), @"[^a-z0-9]+"))
                .Where(t => t.Length >= 2)
                .Distinct()
                .ToList();

            var execScored = new List<(string Path, int Score, int Size)>();
            var manifestScored = new List<(string Path, int Score)>();
            int totalCodeFiles = 0;

            foreach (var item in treeArr.OfType<JObject>())
            {
                string type = item["type"]?.ToString() ?? string.Empty;
                if (!string.IsNullOrEmpty(type) && !type.Equals("blob", StringComparison.OrdinalIgnoreCase))
                    continue;

                string path = (item["path"]?.ToString() ?? string.Empty).Replace('\\', '/').Trim();
                if (string.IsNullOrWhiteSpace(path)) continue;

                string paddedLower = "/" + path.ToLowerInvariant();
                if (IgnoredPathSegments.Any(seg => paddedLower.Contains(seg, StringComparison.Ordinal)))
                    continue;

                string fileName = path.Contains('/') ? path[(path.LastIndexOf('/') + 1)..] : path;
                string fileLower = fileName.ToLowerInvariant();
                if (fileLower.EndsWith(".min.js") || fileLower.EndsWith(".min.css") || fileLower.EndsWith(".designer.cs")
                    || fileLower.EndsWith(".g.cs") || fileLower.EndsWith(".lock") || fileLower.EndsWith(".map")
                    || fileLower.EndsWith(".svg") || fileLower.EndsWith(".png") || fileLower.EndsWith(".jpg"))
                    continue;

                int size = (int?)item["size"] ?? 2000;
                if (size < 60 || size > 75000) continue;

                string ext = Path.GetExtension(fileLower);
                bool isManifest = ManifestNames.Contains(fileLower) || ext == ".csproj" || fileLower.StartsWith("docker-compose");
                if (isManifest)
                {
                    int mScore = path.Contains('/') ? 10 : 25;
                    if (fileLower is "package.json" or "requirements.txt" or "pom.xml" or "dockerfile" || ext == ".csproj")
                        mScore += 15;
                    manifestScored.Add((path, mScore));
                    continue;
                }

                if (!ExecExtensions.Contains(ext)) continue;
                totalCodeFiles++;

                int score = 10;
                if (Regex.IsMatch(paddedLower, @"/(services?|controllers?|api|core|handlers?|usecases?|repositories?|models?|auth|security|engine|ai|routers?|modules?)/"))
                    score += 28;
                else if (Regex.IsMatch(paddedLower, @"/(src|app|components?|pages?|views?|lib)/"))
                    score += 14;

                if (Regex.IsMatch(fileLower, @"(auth|jwt|token|login|order|payment|service|controller|matcher|engine|repository|api|main|program|app|index|server|cache|worker|hub)"))
                    score += 16;

                if (Regex.IsMatch(paddedLower, @"/(tests?|__tests__)/|\.test\.|\.spec\."))
                    score += 8;

                foreach (var tk in skillTokens)
                {
                    if (paddedLower.Contains(tk, StringComparison.Ordinal))
                    {
                        score += 12;
                        break;
                    }
                }

                if (size is >= 800 and <= 25000) score += 10;
                else if (size < 300) score -= 8;

                execScored.Add((path, score, size));
            }

            var chosen = new List<string>();
            foreach (var f in execScored.OrderByDescending(x => x.Score).ThenByDescending(x => x.Size).Take(maxExecFiles))
                chosen.Add(f.Path);
            foreach (var m in manifestScored.OrderByDescending(x => x.Score).Take(maxManifestFiles))
                chosen.Add(m.Path);

            return (chosen, totalCodeFiles);
        }

        /// <summary>
        /// Tải song song tối đa 12 tệp lõi theo đúng Commit SHA bất biến trong ngân sách 3.5s (0 tốn quota REST GitHub).
        /// </summary>
        public static async Task<List<GitCodeFileInputDto>> FetchRawFilesWithBudgetAsync(
            HttpClient client,
            List<(string Platform, string Owner, string Repo, string CommitSha, string Path, string? GitLabEncodedProject)> targets,
            CancellationToken outerCt,
            int budgetMs = 3500)
        {
            if (targets.Count == 0) return new List<GitCodeFileInputDto>();

            using var budgetCts = CancellationTokenSource.CreateLinkedTokenSource(outerCt);
            budgetCts.CancelAfter(TimeSpan.FromMilliseconds(budgetMs));
            using var sem = new SemaphoreSlim(6, 6);

            var tasks = targets.Select(async t =>
            {
                await sem.WaitAsync(budgetCts.Token);
                try
                {
                    string escapedPath = string.Join("/", t.Path.Split('/').Select(Uri.EscapeDataString));
                    string refSha = string.IsNullOrWhiteSpace(t.CommitSha) ? "HEAD" : t.CommitSha;
                    string url = t.Platform.Equals("gitlab", StringComparison.OrdinalIgnoreCase)
                        ? $"https://gitlab.com/api/v4/projects/{t.GitLabEncodedProject}/repository/files/{Uri.EscapeDataString(t.Path)}/raw?ref={Uri.EscapeDataString(refSha)}"
                        : $"https://raw.githubusercontent.com/{Uri.EscapeDataString(t.Owner)}/{Uri.EscapeDataString(t.Repo)}/{Uri.EscapeDataString(refSha)}/{escapedPath}";

                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    req.Headers.UserAgent.ParseAdd("SmartCV-GitEvaluator/3.0");
                    using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, budgetCts.Token);
                    if (!resp.IsSuccessStatusCode) return null;

                    await using var stream = await resp.Content.ReadAsStreamAsync(budgetCts.Token);
                    using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 4096);
                    char[] buf = new char[40000];
                    int read = await reader.ReadBlockAsync(buf, 0, buf.Length);
                    if (read <= 0) return null;

                    string text = new string(buf, 0, read);
                    if (text.Contains('\0')) return null;

                    return new GitCodeFileInputDto
                    {
                        Repo = $"{t.Owner}/{t.Repo}",
                        CommitSha = t.CommitSha,
                        Path = t.Path,
                        Content = text
                    };
                }
                catch
                {
                    return null;
                }
                finally
                {
                    sem.Release();
                }
            }).ToArray();

            try
            {
                var results = await Task.WhenAll(tasks);
                return results.Where(x => x != null).Cast<GitCodeFileInputDto>().ToList();
            }
            catch
            {
                return tasks
                    .Where(t => t.IsCompletedSuccessfully && t.Result != null)
                    .Select(t => t.Result!)
                    .ToList();
            }
        }

        public static void AttachBlobUrls(GitCodeEvidenceApiResponse response, string platform = "github")
        {
            if (response == null) return;
            string BuildUrl(GitCodeEvidenceItemDto ev)
            {
                if (string.IsNullOrWhiteSpace(ev.Repo) || string.IsNullOrWhiteSpace(ev.CommitSha) || string.IsNullOrWhiteSpace(ev.FilePath))
                    return string.Empty;
                string escapedPath = string.Join("/", ev.FilePath.Split('/').Select(Uri.EscapeDataString));
                string anchor = ev.StartLine > 0 ? $"#L{ev.StartLine}-L{Math.Max(ev.StartLine, ev.EndLine)}" : string.Empty;
                if (platform.Equals("gitlab", StringComparison.OrdinalIgnoreCase))
                    return $"https://gitlab.com/{ev.Repo}/-/blob/{ev.CommitSha}/{escapedPath}{anchor}";
                return $"https://github.com/{ev.Repo}/blob/{ev.CommitSha}/{escapedPath}{anchor}";
            }

            foreach (var sk in response.SkillEvidences)
                foreach (var ev in sk.Evidences)
                    ev.BlobUrl = BuildUrl(ev);

            foreach (var sn in response.TopSnippets)
                sn.BlobUrl = BuildUrl(sn);

            foreach (var ch in response.LiveCodeChallenges)
            {
                if (string.IsNullOrWhiteSpace(ch.BlobUrl) && !string.IsNullOrWhiteSpace(ch.Repo) && !string.IsNullOrWhiteSpace(ch.FilePath))
                {
                    var matchedSn = response.TopSnippets.FirstOrDefault(s =>
                        s.Repo.Equals(ch.Repo, StringComparison.OrdinalIgnoreCase)
                        && s.FilePath.Equals(ch.FilePath, StringComparison.OrdinalIgnoreCase));
                    if (matchedSn != null && !string.IsNullOrWhiteSpace(matchedSn.BlobUrl))
                        ch.BlobUrl = matchedSn.BlobUrl;
                }
            }
        }

        /// <summary>
        /// Phân tích Tiến trình Commit (Làm vội 1–2 ngày vs Làm chi tiết lâu dài) + Churn Ratio + biểu đồ ngày dd/MM.
        /// </summary>
        public static GitCommitEvolutionDto BuildCommitEvolution(
            JArray? commitsArr,
            int? sampledAdditions = null,
            int? sampledDeletions = null)
        {
            var evo = new GitCommitEvolutionDto
            {
                SampledAdditions = sampledAdditions,
                SampledDeletions = sampledDeletions
            };
            if (sampledAdditions.HasValue && sampledAdditions.Value > 0 && sampledDeletions.HasValue)
            {
                evo.ChurnRatioPct = Math.Round(sampledDeletions.Value * 100.0 / sampledAdditions.Value, 1);
            }

            var dates = new List<DateTime>();
            var byDay = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var c in (commitsArr ?? new JArray()).OfType<JObject>())
            {
                JToken? dateTok = c["commit"]?["author"]?["date"] ?? c["committed_date"] ?? c["created_at"];
                if (dateTok == null) continue;
                DateTime dt;
                if (dateTok.Type == JTokenType.Date)
                {
                    dt = dateTok.Value<DateTime>();
                }
                else if (!DateTime.TryParse(dateTok.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out dt)
                         && !DateTime.TryParse(dateTok.ToString(), out dt))
                {
                    continue;
                }
                var localDt = dt.Kind == DateTimeKind.Utc ? dt.AddHours(7) : dt.ToUniversalTime().AddHours(7);
                dates.Add(localDt);
                string dayKey = localDt.ToString("yyyy-MM-dd");
                byDay[dayKey] = byDay.GetValueOrDefault(dayKey, 0) + 1;
            }

            evo.TotalCommitsSampled = dates.Count;
            evo.ActiveDaysCount = byDay.Count;
            if (dates.Count == 0)
            {
                evo.PaceLevel = "rushed";
                evo.PaceLabel = "Chưa có dữ liệu lịch sử commit";
                evo.SummaryNote = "Không đọc được mốc thời gian commit từ kho mã.";
                return evo;
            }

            dates.Sort();
            var first = dates.First();
            var last = dates.Last();
            evo.FirstCommitDate = first.ToString("dd/MM/yyyy");
            evo.LastCommitDate = last.ToString("dd/MM/yyyy");
            evo.ProjectSpanDays = Math.Max(1, (int)Math.Ceiling((last - first).TotalDays) + 1);
            evo.MaxSingleDayCommits = byDay.Values.Max();
            evo.PeakDaySharePct = (int)Math.Round(evo.MaxSingleDayCommits * 100.0 / Math.Max(1, dates.Count));
            // Format ngày dd/MM dễ đọc cho biểu đồ cột trên UI HR
            evo.DailyTimeline = byDay
                .OrderBy(kv => kv.Key)
                .TakeLast(12)
                .Select(kv => new GitDailyCommitPointDto
                {
                    Date = kv.Key.Length >= 10 ? $"{kv.Key[8..10]}/{kv.Key[5..7]}" : kv.Key,
                    Commits = kv.Value
                })
                .ToList();

            bool lowChurn = evo.ChurnRatioPct.HasValue && evo.SampledAdditions >= 200 && evo.ChurnRatioPct.Value < 4.0;
            if ((evo.ActiveDaysCount <= 2 && evo.ProjectSpanDays <= 2) || (evo.PeakDaySharePct >= 80 && evo.TotalCommitsSampled >= 4) || lowChurn)
            {
                evo.PaceLevel = "rushed";
                evo.PaceLabel = "Có dấu hiệu làm vội / đẩy dồn";
                evo.SummaryNote = evo.ActiveDaysCount <= 2
                    ? $"Toàn bộ {evo.TotalCommitsSampled} commit gần nhất dồn trong {evo.ActiveDaysCount} ngày ({evo.FirstCommitDate} – {evo.LastCommitDate}) — NTD nên gửi câu Live Code để kiểm chứng độ hiểu bài."
                    : $"Tỷ lệ đẩy dồn ngày cao điểm đạt {evo.PeakDaySharePct}%{(lowChurn ? $" và tỷ lệ chỉnh sửa/xóa mã thấp ({evo.ChurnRatioPct}%)" : "")} — khuyến nghị xác minh tiến trình code.";
            }
            else if (evo.ActiveDaysCount >= 5 && evo.ProjectSpanDays >= 7)
            {
                evo.PaceLevel = "steady";
                evo.PaceLabel = "Làm chi tiết, tiến trình lâu dài";
                evo.SummaryNote = $"Lịch sử commit trải đều {evo.ActiveDaysCount} ngày trong khoảng {evo.ProjectSpanDays} ngày ({evo.FirstCommitDate} → {evo.LastCommitDate})" +
                                  (evo.ChurnRatioPct.HasValue ? $", tỷ lệ chỉnh sửa/tái cấu trúc Churn = {evo.ChurnRatioPct}%." : ".");
            }
            else
            {
                evo.PaceLevel = "moderate";
                evo.PaceLabel = "Tiến trình phát triển trung bình";
                evo.SummaryNote = $"Có {evo.TotalCommitsSampled} commit trên {evo.ActiveDaysCount} ngày (trải {evo.ProjectSpanDays} ngày từ {evo.FirstCommitDate} đến {evo.LastCommitDate}).";
            }

            return evo;
        }

        public static GitCodeEvidenceApiResponse AnalyzeFallbackCSharp(
            List<GitCodeFileInputDto> files,
            List<string> requiredSkills,
            List<string> optionalSkills)
        {
            var resp = new GitCodeEvidenceApiResponse
            {
                Success = true,
                Engine = "CSharp-ASTLite-Fallback",
                FilesAnalyzed = files.Count
            };

            var sanitizedFiles = new List<(GitCodeFileInputDto File, string Role, string[] Lines)>();
            foreach (var f in files)
            {
                string lower = f.Path.ToLowerInvariant();
                string fn = lower.Contains('/') ? lower[(lower.LastIndexOf('/') + 1)..] : lower;
                string ext = Path.GetExtension(fn);
                string role = (ManifestNames.Contains(fn) || ext is ".csproj" or ".json" or ".yml" or ".yaml" or ".xml")
                    ? "config_declaration"
                    : (lower.Contains("/test") || lower.Contains(".test.") || lower.Contains(".spec.") ? "test" : "execution");

                var rawLines = (f.Content ?? string.Empty).Replace("\r\n", "\n").Split('\n');
                for (int i = 0; i < rawLines.Length; i++)
                {
                    string line = rawLines[i];
                    var sm = SecretKeyRegex.Match(line);
                    if (sm.Success && !line.Contains("example", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = sm.Groups[1].Value;
                        string masked = val.Length > 6 ? val[..5] + "****" : "****";
                        rawLines[i] = line.Replace(val, masked);
                        resp.SecurityFindings.Add(new GitSecurityFindingDto
                        {
                            Type = "secret_leak",
                            Kind = "Hardcoded Secret Key",
                            Repo = f.Repo,
                            FilePath = f.Path,
                            Line = i + 1,
                            MaskedPreview = masked,
                            CommitShaShort = f.CommitSha.Length >= 7 ? f.CommitSha[..7] : f.CommitSha
                        });
                    }
                    if (PromptInjectionRegex.IsMatch(line))
                    {
                        resp.PromptInjectionFindings.Add(new GitSecurityFindingDto
                        {
                            Type = "prompt_injection",
                            Kind = "Suspected Indirect Prompt Injection",
                            Repo = f.Repo,
                            FilePath = f.Path,
                            Line = i + 1,
                            Excerpt = line.Trim().Length > 85 ? line.Trim()[..85] : line.Trim(),
                            CommitShaShort = f.CommitSha.Length >= 7 ? f.CommitSha[..7] : f.CommitSha
                        });
                        rawLines[i] = "// [ISOLATED: suspected indirect prompt injection]";
                    }
                }
                sanitizedFiles.Add((f, role, rawLines));
                if (role == "execution") resp.ExecutionChunksCount++;
                else resp.ConfigChunksCount++;
            }

            var allCriteria = requiredSkills.Select(s => (Skill: s, Priority: "required"))
                .Concat(optionalSkills.Select(s => (Skill: s, Priority: "optional")))
                .Where(x => !string.IsNullOrWhiteSpace(x.Skill) && !SoftSkillBlacklist.Contains(x.Skill.Trim()))
                .GroupBy(x => x.Skill.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Take(16)
                .ToList();

            foreach (var (skill, priority) in allCriteria)
            {
                var alts = Regex.Split(skill, @"\s+(?:or|hoặc)\s+|\s*[|/]\s*", RegexOptions.IgnoreCase)
                    .Select(a => a.Trim()).Where(a => a.Length >= 2).ToList();
                if (alts.Count == 0) alts.Add(skill);

                GitCodeEvidenceItemDto? execHit = null;
                GitCodeEvidenceItemDto? cfgHit = null;

                foreach (var (f, role, lines) in sanitizedFiles)
                {
                    int hitLineIdx = -1;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string ll = lines[i].ToLowerInvariant();
                        if (alts.Any(a => ll.Contains(a.ToLowerInvariant(), StringComparison.Ordinal)))
                        {
                            hitLineIdx = i;
                            break;
                        }
                    }
                    if (hitLineIdx < 0) continue;

                    int sIdx = Math.Max(0, hitLineIdx - 3);
                    int eIdx = Math.Min(lines.Length - 1, sIdx + 13);
                    var ev = new GitCodeEvidenceItemDto
                    {
                        Repo = f.Repo,
                        CommitSha = f.CommitSha,
                        CommitShaShort = f.CommitSha.Length >= 7 ? f.CommitSha[..7] : f.CommitSha,
                        FilePath = f.Path,
                        SymbolName = Path.GetFileName(f.Path),
                        Role = role,
                        StartLine = sIdx + 1,
                        EndLine = eIdx + 1,
                        LineRange = $"L{sIdx + 1}-L{eIdx + 1}",
                        Score = role == "execution" ? 0.72 : 0.48,
                        Snippet = string.Join("\n", lines[sIdx..(eIdx + 1)]),
                        MatchedSkill = skill
                    };
                    if (role == "execution" && execHit == null) execHit = ev;
                    else if (role != "execution" && cfgHit == null) cfgHit = ev;
                }

                string status = execHit != null ? "execution_proof" : (cfgHit != null ? "config_only" : "missing");
                var evList = execHit != null ? new List<GitCodeEvidenceItemDto> { execHit }
                    : (cfgHit != null ? new List<GitCodeEvidenceItemDto> { cfgHit } : new List<GitCodeEvidenceItemDto>());

                resp.SkillEvidences.Add(new GitSkillEvidenceResultDto
                {
                    Skill = skill,
                    Alternatives = alts,
                    Priority = priority,
                    Status = status,
                    Note = execHit != null
                        ? $"Đã chứng minh bằng mã thực thi tại {execHit.FilePath} ({execHit.LineRange})."
                        : (cfgHit != null ? $"Chỉ thấy khai báo cấu hình tại {cfgHit.FilePath} ({cfgHit.LineRange})." : "Chưa tìm thấy bằng chứng trong tệp tiêu biểu."),
                    Evidences = evList
                });

                if (execHit != null && resp.TopSnippets.Count < 5 && !resp.TopSnippets.Any(x => x.FilePath == execHit.FilePath && x.StartLine == execHit.StartLine))
                    resp.TopSnippets.Add(execHit);
            }

            resp.CriteriaCount = resp.SkillEvidences.Count;
            resp.ExecutionProvenCount = resp.SkillEvidences.Count(x => x.Status == "execution_proof");
            resp.ConfigOnlyCount = resp.SkillEvidences.Count(x => x.Status == "config_only");
            resp.MissingCount = resp.SkillEvidences.Count(x => x.Status == "missing");

            var reqSet = resp.SkillEvidences.Where(x => x.Priority == "required").ToList();
            var optSet = resp.SkillEvidences.Where(x => x.Priority == "optional").ToList();
            int CalcPct(Func<GitSkillEvidenceResultDto, bool> pred)
            {
                double r = reqSet.Count > 0 ? reqSet.Count(pred) / (double)reqSet.Count : 0;
                double o = optSet.Count > 0 ? optSet.Count(pred) / (double)optSet.Count : 0;
                double val = (reqSet.Count > 0 && optSet.Count > 0) ? (0.7 * r + 0.3 * o) : (reqSet.Count > 0 ? r : o);
                return (int)Math.Round(Math.Clamp(val, 0, 1) * 100);
            }

            resp.ExecutionCoveragePct = CalcPct(x => x.Status == "execution_proof");
            resp.TechPresencePct = CalcPct(x => x.Status is "execution_proof" or "config_only");
            return resp;
        }

        public static GitAuthenticityForensics BuildAuthenticityForensics(
            string owner,
            JArray? commitsArr,
            int activeDaysCount,
            int contributorCount,
            int ownerCommitSharePct,
            int codeFileCount,
            GitCodeEvidenceApiResponse? codeEvidence)
        {
            var f = new GitAuthenticityForensics
            {
                CodeFileCount = codeFileCount,
                MaskedSecretCount = codeEvidence?.SecurityFindings.Count ?? 0,
                PromptInjectionCount = codeEvidence?.PromptInjectionFindings.Count ?? 0
            };

            int featureCommits = 0;
            int ownerFeatureCommits = 0;
            foreach (var c in (commitsArr ?? new JArray()).OfType<JObject>())
            {
                string msg = (c["commit"]?["message"]?.ToString() ?? string.Empty).Split('\n')[0].Trim();
                if (Regex.IsMatch(msg, @"(readme|\.md|docs?:|typo)", RegexOptions.IgnoreCase)) continue;
                featureCommits++;
                string authorLogin = c["author"]?["login"]?.ToString() ?? string.Empty;
                string authorName = c["commit"]?["author"]?["name"]?.ToString() ?? string.Empty;
                if (authorLogin.Equals(owner, StringComparison.OrdinalIgnoreCase)
                    || authorName.Contains(owner, StringComparison.OrdinalIgnoreCase))
                {
                    ownerFeatureCommits++;
                }
            }
            f.CoreCommitAuthorPct = featureCommits > 0
                ? (int)Math.Round(ownerFeatureCommits * 100.0 / featureCommits)
                : ownerCommitSharePct;

            if (codeFileCount >= 12 && activeDaysCount <= 1)
            {
                f.DevelopmentPattern = "single_day_bulk_push";
                f.Signals.Add($"Mã nguồn ({codeFileCount} tệp code) được đẩy dồn trong 1 ngày — chưa có lịch sử phát triển tăng dần; khuyến nghị hỏi trực tiếp luồng thực thi ở Vòng 2.");
            }
            else if (activeDaysCount >= 4)
            {
                f.DevelopmentPattern = "incremental";
                f.Signals.Add($"Lịch sử phát triển tăng dần tự nhiên qua {activeDaysCount} ngày commit khác nhau.");
            }
            else
            {
                f.DevelopmentPattern = "sparse";
            }

            if (contributorCount > 1 && Math.Min(ownerCommitSharePct, f.CoreCommitAuthorPct) < 20)
            {
                f.Signals.Add($"Dự án nhóm {contributorCount} thành viên: chủ hồ sơ '{owner}' chiếm {ownerCommitSharePct}% tổng commit ({f.CoreCommitAuthorPct}% commit nghiệp vụ) — cần hỏi rõ module trực tiếp phụ trách.");
            }

            if (f.PromptInjectionCount > 0)
            {
                f.Signals.Add($"Phát hiện {f.PromptInjectionCount} chuỗi nghi vấn Indirect Prompt Injection trong mã nguồn — đã tự động cô lập khỏi bộ chấm AI.");
            }
            if (f.MaskedSecretCount > 0)
            {
                f.Signals.Add($"Cảnh báo bảo mật: phát hiện {f.MaskedSecretCount} mẫu nghi vấn API Key/mật khẩu cứng trong code (đã tự động che mờ giá trị).");
            }

            if (f.PromptInjectionCount > 0 || f.MaskedSecretCount > 0)
            {
                f.VerdictLevel = "integrity_alert";
                f.VerdictLabel = f.PromptInjectionCount > 0 ? "Phát hiện cảnh báo Toàn vẹn / Prompt Injection" : "Cảnh báo lộ khóa bí mật trong mã nguồn";
            }
            else if (f.DevelopmentPattern == "single_day_bulk_push" || (contributorCount > 1 && ownerCommitSharePct < 20))
            {
                f.VerdictLevel = "verify_in_interview";
                f.VerdictLabel = "Cần hỏi xác minh thực lực ở Vòng 2";
            }
            else
            {
                f.VerdictLevel = "verified";
                f.VerdictLabel = "Đã xác thực tiến trình & tính toàn vẹn tốt";
            }

            return f;
        }

        /// <summary>
        /// Chỉ đính kèm hộp mã nguồn khi câu hỏi thực sự hỏi về hàm/tệp/đoạn mã đó (chống gắn hộp code lạc đề vào câu quy trình PR/kiểm thử).
        /// </summary>
        public static bool IsQuestionRelatedToSnippet(string questionText, GitCodeEvidenceItemDto snippet)
        {
            if (string.IsNullOrWhiteSpace(questionText) || snippet == null) return false;
            string q = questionText.ToLowerInvariant();
            string sym = (snippet.SymbolName ?? string.Empty).Trim().ToLowerInvariant();
            string fileName = Path.GetFileName(snippet.FilePath ?? string.Empty).ToLowerInvariant();
            string fileStem = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();

            if (sym.Length >= 3 && q.Contains(sym)) return true;
            if (fileName.Length >= 4 && q.Contains(fileName)) return true;
            if (fileStem.Length >= 4 && q.Contains(fileStem)) return true;

            return q.Contains("đoạn mã") || q.Contains("đoạn code") || q.Contains("hàm ")
                || q.Contains("phương thức") || q.Contains("method") || q.Contains("function")
                || q.Contains("endpoint") || q.Contains("truy vấn") || q.Contains("query");
        }

        /// <summary>
        /// Hậu kiểm trích dẫn câu hỏi AI tất định: khóa mọi file/dòng/SHA về bằng chứng thật và gỡ hộp code lạc đề.
        /// </summary>
        public static void ValidateAndBindGitCitations(
            JObject reviewObj,
            List<GitCodeEvidenceItemDto> verifiedSnippets,
            string? repoContextLabel = null)
        {
            if (reviewObj["interviewQuestions"] is not JArray qArr) return;

            for (int i = 0; i < qArr.Count; i++)
            {
                if (qArr[i] is not JObject qObj) continue;
                GitCodeEvidenceItemDto? matched = null;

                int citId = qObj["citationId"]?.Type == JTokenType.Integer ? qObj["citationId"]!.Value<int>() : 0;
                if (citId >= 1 && citId <= verifiedSnippets.Count)
                {
                    matched = verifiedSnippets[citId - 1];
                }

                if (matched == null)
                {
                    string fp = (qObj["filePath"]?.ToString() ?? string.Empty).Trim();
                    if (!string.IsNullOrWhiteSpace(fp))
                    {
                        int idx = verifiedSnippets.FindIndex(s =>
                            s.FilePath.Equals(fp, StringComparison.OrdinalIgnoreCase)
                            || s.FilePath.EndsWith("/" + fp, StringComparison.OrdinalIgnoreCase));
                        if (idx >= 0) matched = verifiedSnippets[idx];
                    }
                }

                string rawQuestion = (qObj["question"]?.ToString() ?? string.Empty).Trim();
                if (matched != null && !IsQuestionRelatedToSnippet(rawQuestion, matched))
                {
                    matched = null;
                }

                // Bảo vệ ngữ cảnh nhẹ nếu model local 3B sinh câu quá cụt (< 10 từ)
                int wordCount = rawQuestion.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
                if (wordCount > 0 && wordCount < 10)
                {
                    string ctxPrefix = matched != null && !string.IsNullOrWhiteSpace(matched.SymbolName)
                        ? $"Trong hàm `{matched.SymbolName}` ({Path.GetFileName(matched.FilePath)}), "
                        : (!string.IsNullOrWhiteSpace(repoContextLabel) && !rawQuestion.Contains(repoContextLabel, StringComparison.OrdinalIgnoreCase)
                            ? $"Trong dự án {repoContextLabel}, "
                            : string.Empty);
                    if (!string.IsNullOrEmpty(ctxPrefix))
                    {
                        string loweredStart = char.IsUpper(rawQuestion[0])
                            ? char.ToLowerInvariant(rawQuestion[0]) + rawQuestion[1..]
                            : rawQuestion;
                        qObj["question"] = ctxPrefix + loweredStart;
                    }
                }

                if (matched != null)
                {
                    qObj["citationVerified"] = true;
                    qObj["repo"] = matched.Repo;
                    qObj["commitShaShort"] = matched.CommitShaShort;
                    qObj["filePath"] = matched.FilePath;
                    qObj["symbolName"] = matched.SymbolName;
                    qObj["lineRange"] = matched.LineRange;
                    qObj["blobUrl"] = matched.BlobUrl ?? string.Empty;
                    qObj["codeSnippet"] = matched.Snippet;
                }
                else
                {
                    qObj["citationVerified"] = false;
                    qObj["filePath"] = string.Empty;
                    qObj["lineRange"] = string.Empty;
                    qObj["blobUrl"] = string.Empty;
                    qObj["codeSnippet"] = string.Empty;
                }
            }
        }

        public static InterviewCodeEvidenceContext? ExtractBestSnippetFromMetricsJson(string? metricsJson)
        {
            if (string.IsNullOrWhiteSpace(metricsJson)) return null;
            try
            {
                var root = JObject.Parse(metricsJson);
                var snippets = ExtractSnippetsArray(root["codeEvidence"]?["topSnippets"] as JArray);
                if (snippets.Count == 0 && root["repoDetails"] is JArray rdArr)
                {
                    foreach (var repo in rdArr.OfType<JObject>())
                    {
                        snippets.AddRange(ExtractSnippetsArray(repo["codeEvidence"]?["topSnippets"] as JArray));
                        if (snippets.Count > 0) break;
                    }
                }
                return snippets.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s.CodeSnippet) && !string.IsNullOrWhiteSpace(s.FilePath));
            }
            catch
            {
                return null;
            }
        }

        public static List<GitCodeEvidenceItemDto> ExtractTopSnippetDtosFromMetricsJson(string? metricsJson)
        {
            var list = new List<GitCodeEvidenceItemDto>();
            if (string.IsNullOrWhiteSpace(metricsJson)) return list;
            try
            {
                var root = JObject.Parse(metricsJson);
                if (root["codeEvidence"]?["topSnippets"] is JArray arr)
                {
                    foreach (var jo in arr.OfType<JObject>())
                    {
                        var dto = jo.ToObject<GitCodeEvidenceItemDto>();
                        if (dto != null && !string.IsNullOrWhiteSpace(dto.FilePath) && !string.IsNullOrWhiteSpace(dto.Snippet))
                            list.Add(dto);
                    }
                }
            }
            catch { }
            return list;
        }

        private static List<InterviewCodeEvidenceContext> ExtractSnippetsArray(JArray? arr)
        {
            var list = new List<InterviewCodeEvidenceContext>();
            if (arr == null) return list;
            foreach (var jo in arr.OfType<JObject>())
            {
                string fp = jo["filePath"]?.ToString()?.Trim() ?? string.Empty;
                string sn = jo["snippet"]?.ToString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(fp) || string.IsNullOrWhiteSpace(sn)) continue;
                list.Add(new InterviewCodeEvidenceContext
                {
                    Repo = jo["repo"]?.ToString() ?? string.Empty,
                    CommitShaShort = jo["commitShaShort"]?.ToString() ?? string.Empty,
                    FilePath = fp,
                    SymbolName = jo["symbolName"]?.ToString() ?? Path.GetFileName(fp),
                    LineRange = jo["lineRange"]?.ToString() ?? string.Empty,
                    MatchedSkill = jo["matchedSkill"]?.ToString() ?? string.Empty,
                    BlobUrl = jo["blobUrl"]?.ToString() ?? string.Empty,
                    CodeSnippet = sn
                });
            }
            return list;
        }

        public static (string Topic, string Question, InterviewCodeEvidenceContext CodeContext) BuildCodeGroundedStarQuestion(
            InterviewCodeEvidenceContext ctx,
            string targetRole)
        {
            string fnLabel = !string.IsNullOrWhiteSpace(ctx.SymbolName) && !ctx.SymbolName.Equals(Path.GetFileName(ctx.FilePath), StringComparison.OrdinalIgnoreCase)
                ? $"hàm/khối `{ctx.SymbolName}` trong tệp `{ctx.FilePath}`"
                : $"tệp `{ctx.FilePath}`";
            string skillPart = !string.IsNullOrWhiteSpace(ctx.MatchedSkill) ? $" (liên quan kỹ năng {ctx.MatchedSkill})" : string.Empty;
            string shaPart = !string.IsNullOrWhiteSpace(ctx.CommitShaShort) ? $" tại commit `{ctx.CommitShaShort}`" : string.Empty;

            ctx.ExpectedInsight = $"Giải thích đúng luồng xử lý thực tế trong {ctx.FilePath} ({ctx.LineRange}), lý do chọn thiết kế đó và cách xử lý khi đầu vào lỗi/tải tăng đột biến.";

            string topic = $"Kiểm chứng mã nguồn: {Path.GetFileName(ctx.FilePath)}";
            string question = $"Trong dự án GitHub `{ctx.Repo}`{shaPart}, hệ thống trích xuất được {fnLabel} ({ctx.LineRange}){skillPart}. " +
                              $"Bạn hãy giải thích luồng xử lý cốt lõi của đoạn mã trên, lý do bạn thiết kế như vậy và nếu yêu cầu nghiệp vụ thay đổi hoặc dữ liệu đầu vào bất thường thì đoạn mã này cần điều chỉnh ở dòng nào?";
            return (topic, question, ctx);
        }
    }
}
