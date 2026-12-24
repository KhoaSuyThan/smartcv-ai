using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using DoAnCS.Models;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    public interface IInterviewQuestionBankService
    {
        int McqPoolCount { get; }
        int CodeAndBugHuntPoolCount { get; }
        int CaseStudyPoolCount { get; }
        List<string> ExtractRelevantTags(string contextText);
        List<QuizQuestionDto> SelectQuizQuestions(int count, string contextText, out List<string> detectedTags);
        List<CodeChallengeStoredItem> SelectCodeAndBugHuntItems(int count, string contextText, out List<string> detectedTags);
        List<CaseStudyBankItem> SelectCaseStudyItems(int count, string contextText, out List<string> detectedTags);
        (int score, string feedback) GradeCodeChallenge(CodeChallengeStoredItem stored, CodeSubmissionItemDto? submission);
        (int score, string feedback, CaseStudyOptionScore avgPillars) GradeCaseStudy(CaseStudyBankItem stored, CaseStudyAnswerItemDto? submission);
    }

    /// <summary>
    /// Singleton quản lý 6 ngân hàng đề luyện phỏng vấn (300 câu Trắc nghiệm IT + Code JS/Python/SQL + BugHunt + Case Study).
    /// Nạp JSON 1 lần vào RAM khi khởi động, chọn đề theo kỹ năng CV/JD không trùng lặp.
    /// </summary>
    public class InterviewQuestionBankService : IInterviewQuestionBankService
    {
        private readonly ILogger<InterviewQuestionBankService> _logger;
        private readonly List<McqBankItem> _mcqBank;
        private readonly List<CodeJsBankItem> _jsBank;
        private readonly List<CodeJsBankItem> _pythonBank;
        private readonly List<CodeSqlBankItem> _sqlBank;
        private readonly List<BugHuntBankItem> _bugHuntBank;
        private readonly List<CaseStudyBankItem> _caseStudyBank;

        // Bản đồ từ khóa đồng nghĩa trong CV/JD -> các tag chuẩn của ngân hàng đề
        private static readonly Dictionary<string, string[]> KeywordTagMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["c#"] = new[] { "C#", ".NET", "ASP.NET", "Backend" },
            ["csharp"] = new[] { "C#", ".NET", "ASP.NET", "Backend" },
            [".net"] = new[] { "C#", ".NET", "ASP.NET", "EF Core", "Backend" },
            ["asp.net"] = new[] { "C#", ".NET", "ASP.NET", "EF Core", "Backend" },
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
            ["node"] = new[] { "JavaScript", "TypeScript", "Backend", "Full-Stack" },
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
            ["product"] = new[] { "Product", "BA", "UX", "Prioritization" },
            ["business analyst"] = new[] { "BA", "Product", "Requirements", "Data" },
            ["ba"] = new[] { "BA", "Product", "Requirements" },
            ["marketing"] = new[] { "Marketing", "Growth", "SEO", "Branding", "Ads" },
            ["seo"] = new[] { "Marketing", "SEO", "Content" },
            ["digital marketing"] = new[] { "Marketing", "Ads", "Growth", "Analytics" },
            ["sales"] = new[] { "Business", "Sales", "CRM", "Negotiation" },
            ["kinh doanh"] = new[] { "Business", "Sales", "Operations" },
            ["finance"] = new[] { "Finance", "Business", "Risk", "Operations" },
            ["kế toán"] = new[] { "Finance", "Business", "Risk" },
            ["tài chính"] = new[] { "Finance", "Business", "Risk" },
            ["hr"] = new[] { "HR", "Business", "People", "Operations" },
            ["nhân sự"] = new[] { "HR", "Business", "People" },
            ["vận hành"] = new[] { "Operations", "Business", "Supply Chain" }
        };

        public InterviewQuestionBankService(ILogger<InterviewQuestionBankService> logger)
        {
            _logger = logger;
            var bankDir = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "InterviewBanks");

            _mcqBank = LoadBank<McqBankItem>(Path.Combine(bankDir, "mcq_it_bank.json"));
            _jsBank = LoadBank<CodeJsBankItem>(Path.Combine(bankDir, "code_js_bank.json"));
            _pythonBank = LoadBank<CodeJsBankItem>(Path.Combine(bankDir, "code_python_bank.json"));
            _sqlBank = LoadBank<CodeSqlBankItem>(Path.Combine(bankDir, "code_sql_bank.json"));
            _bugHuntBank = LoadBank<BugHuntBankItem>(Path.Combine(bankDir, "bughunt_bank.json"));
            _caseStudyBank = LoadBank<CaseStudyBankItem>(Path.Combine(bankDir, "casestudy_bank.json"));

            _logger.LogInformation(
                "InterviewQuestionBankService loaded: MCQ={McqCount}, JS={JsCount}, Python={PyCount}, SQL={SqlCount}, BugHunt={BugCount}, CaseStudy={CaseCount}",
                _mcqBank.Count, _jsBank.Count, _pythonBank.Count, _sqlBank.Count, _bugHuntBank.Count, _caseStudyBank.Count);
        }

        public int McqPoolCount => _mcqBank.Count;
        public int CodeAndBugHuntPoolCount => _jsBank.Count + _pythonBank.Count + _sqlBank.Count + _bugHuntBank.Count;
        public int CaseStudyPoolCount => _caseStudyBank.Count;

        private List<T> LoadBank<T>(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    _logger.LogWarning("Không tìm thấy file ngân hàng đề: {FilePath}", filePath);
                    return new List<T>();
                }

                string json = File.ReadAllText(filePath);
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                return JsonSerializer.Deserialize<List<T>>(json, options) ?? new List<T>();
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
            if (string.IsNullOrWhiteSpace(contextText))
            {
                return matched.ToList();
            }

            string normalized = contextText.ToLowerInvariant();
            foreach (var kv in KeywordTagMap)
            {
                // Kiểm tra biên từ an toàn (hỗ trợ cả C#, .NET, front-end)
                string pattern = $@"(?<![a-z0-9_]){Regex.Escape(kv.Key.ToLowerInvariant())}(?![a-z0-9_#+])";
                if (Regex.IsMatch(normalized, pattern, RegexOptions.CultureInvariant))
                {
                    foreach (var tag in kv.Value)
                    {
                        matched.Add(tag);
                    }
                }
            }

            return matched.ToList();
        }

        /// <summary>
        /// Chọn câu Trắc nghiệm IT theo trọng số kỹ năng CV/JD (có nhiễu nhẹ đa dạng hóa đề) và trộn đáp án A/B/C/D Fisher-Yates.
        /// </summary>
        public List<QuizQuestionDto> SelectQuizQuestions(int count, string contextText, out List<string> detectedTags)
        {
            detectedTags = ExtractRelevantTags(contextText);
            if (_mcqBank.Count == 0)
            {
                return new List<QuizQuestionDto>();
            }

            int safeCount = Math.Clamp(count, 1, Math.Min(50, _mcqBank.Count));
            var tagSet = new HashSet<string>(detectedTags, StringComparer.OrdinalIgnoreCase);

            var picked = _mcqBank
                .Select(item =>
                {
                    int matchScore = ScoreTags(item.Tags, tagSet);
                    double jitter = Random.Shared.NextDouble() * 4.5;
                    return (Item: item, Rank: matchScore * 3.0 + jitter);
                })
                .OrderByDescending(x => x.Rank)
                .Take(safeCount)
                .Select(x => x.Item)
                .ToList();

            ShuffleInPlace(picked);

            string[] letters = { "A", "B", "C", "D" };
            var results = new List<QuizQuestionDto>(picked.Count);
            foreach (var raw in picked)
            {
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

                results.Add(new QuizQuestionDto
                {
                    Question = fullQuestion,
                    Options = formattedOptions,
                    CorrectAnswer = correctLetter,
                    Topic = !string.IsNullOrWhiteSpace(raw.Topic) ? raw.Topic.Trim() : "Kiến thức IT",
                    Explanation = !string.IsNullOrWhiteSpace(raw.Explanation) ? raw.Explanation.Trim() : "Đáp án đúng theo chuẩn kỹ thuật chuyên ngành."
                });
            }

            return results;
        }

        public List<CodeChallengeStoredItem> SelectCodeAndBugHuntItems(int count, string contextText, out List<string> detectedTags)
        {
            detectedTags = ExtractRelevantTags(contextText);
            var tagSet = new HashSet<string>(detectedTags, StringComparer.OrdinalIgnoreCase);

            int totalAvailable = CodeAndBugHuntPoolCount;
            int targetCount = Math.Clamp(count, 1, Math.Min(30, Math.Max(1, totalAvailable)));

            // Tính tỷ lệ tự động cân bằng giữa Săn lỗi đa ngôn ngữ, Code Python, Code JS và Code SQL theo hồ sơ CV/JD
            bool isFrontendBias = tagSet.Contains("Frontend") || tagSet.Contains("Vue") || tagSet.Contains("React") || tagSet.Contains("TypeScript");
            bool isPythonAiBias = tagSet.Contains("Python") || tagSet.Contains("AI") || tagSet.Contains("ML") || tagSet.Contains("FastAPI");
            bool isDataSqlBias = tagSet.Contains("SQL") || tagSet.Contains("Database") || tagSet.Contains("Data");
            bool isSystemLangBias = tagSet.Contains("C#") || tagSet.Contains("Java") || tagSet.Contains("C++") || tagSet.Contains("DevOps");

            double bugRatio = 0.40;
            double pyRatio = 0.20;
            double jsRatio = 0.20;

            if (isPythonAiBias && !isFrontendBias)
            {
                // Hồ sơ Python / AI: tập trung Python, Săn lỗi & SQL, không ép JS
                bugRatio = 0.30;
                pyRatio = 0.50;
                jsRatio = 0.00;
            }
            else if (isFrontendBias && !isPythonAiBias && !isSystemLangBias)
            {
                // Hồ sơ thuần Frontend: tập trung JS & Săn lỗi JS/Vue/React/TS, không ép Python
                bugRatio = 0.40;
                pyRatio = 0.00;
                jsRatio = 0.55;
            }
            else if (isSystemLangBias && !isFrontendBias && !isPythonAiBias)
            {
                // Hồ sơ C# / Java / C++ / DevOps: tập trung Săn lỗi đa ngôn ngữ & SQL
                bugRatio = 0.65;
                pyRatio = 0.10;
                jsRatio = 0.00;
            }
            else if (isDataSqlBias && !isFrontendBias)
            {
                // Hồ sơ Data / SQL: tập trung SQL, Python & Săn lỗi SQL/Python
                bugRatio = 0.20;
                pyRatio = 0.25;
                jsRatio = 0.00;
            }

            int wantBug = Math.Min(_bugHuntBank.Count, (int)Math.Round(targetCount * bugRatio));
            int wantPy = Math.Min(_pythonBank.Count, (int)Math.Round(targetCount * pyRatio));
            int wantJs = Math.Min(_jsBank.Count, (int)Math.Round(targetCount * jsRatio));
            int wantSql = Math.Min(_sqlBank.Count, Math.Max(0, targetCount - wantBug - wantPy - wantJs));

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
                if (wantBug < _bugHuntBank.Count) wantBug++;
                else if (wantPy < _pythonBank.Count) wantPy++;
                else if (wantJs < _jsBank.Count) wantJs++;
                else if (wantSql < _sqlBank.Count) wantSql++;
                else break;
            }

            var pickedBug = PickWeighted(_bugHuntBank, wantBug, x => ScoreTags(x.Tags, tagSet));
            var pickedPy = PickWeighted(_pythonBank, wantPy, x => ScoreTags(x.Tags, tagSet));
            var pickedJs = PickWeighted(_jsBank, wantJs, x => ScoreTags(x.Tags, tagSet));
            var pickedSql = PickWeighted(_sqlBank, wantSql, x => ScoreTags(x.Tags, tagSet));

            var results = new List<CodeChallengeStoredItem>(targetCount);

            foreach (var b in pickedBug)
            {
                var cloned = CloneAndShuffleBugHunt(b);
                results.Add(new CodeChallengeStoredItem
                {
                    Kind = "bughunt",
                    BankId = cloned.Id,
                    Title = cloned.Title,
                    Difficulty = cloned.Difficulty,
                    Language = cloned.Language,
                    Tags = new List<string>(cloned.Tags),
                    BugHunt = cloned
                });
            }

            foreach (var p in pickedPy)
            {
                results.Add(new CodeChallengeStoredItem
                {
                    Kind = "code_python",
                    BankId = p.Id,
                    Title = p.Title,
                    Difficulty = p.Difficulty,
                    Language = "python",
                    Tags = new List<string>(p.Tags),
                    CodePython = p
                });
            }

            foreach (var j in pickedJs)
            {
                results.Add(new CodeChallengeStoredItem
                {
                    Kind = "code_js",
                    BankId = j.Id,
                    Title = j.Title,
                    Difficulty = j.Difficulty,
                    Language = "javascript",
                    Tags = new List<string>(j.Tags),
                    CodeJs = j
                });
            }

            foreach (var s in pickedSql)
            {
                results.Add(new CodeChallengeStoredItem
                {
                    Kind = "code_sql",
                    BankId = s.Id,
                    Title = s.Title,
                    Difficulty = s.Difficulty,
                    Language = "sql",
                    Tags = new List<string>(s.Tags),
                    CodeSql = s
                });
            }

            ShuffleInPlace(results);
            return results;
        }

        public List<CaseStudyBankItem> SelectCaseStudyItems(int count, string contextText, out List<string> detectedTags)
        {
            detectedTags = ExtractRelevantTags(contextText);
            var tagSet = new HashSet<string>(detectedTags, StringComparer.OrdinalIgnoreCase);

            int targetCount = Math.Clamp(count, 1, Math.Min(30, Math.Max(1, _caseStudyBank.Count)));

            var picked = PickWeighted(_caseStudyBank, targetCount, x =>
            {
                int score = ScoreTags(x.Tags, tagSet);
                // Kiểm tra khớp linh hoạt theo từng phân mảnh của Domain (VD: "IT / Frontend", "Kinh doanh / B2B Sales")
                if (!string.IsNullOrWhiteSpace(x.Domain))
                {
                    var domainParts = x.Domain.Split(new[] { '/', ',', '-', '&', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (domainParts.Any(p => tagSet.Contains(p))) score += 3;
                }
                return score;
            });

            // Clone & xáo trộn 4 phương án ở từng bước cho mỗi phiên thi
            var results = picked.Select(CloneAndShuffleCaseStudy).ToList();
            ShuffleInPlace(results);
            return results;
        }

        public (int score, string feedback) GradeCodeChallenge(CodeChallengeStoredItem stored, CodeSubmissionItemDto? submission)
        {
            if (submission == null)
            {
                return (0, "Chưa nộp lời giải cho câu này.");
            }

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
                {
                    return (0, "Bạn chưa viết mã lời giải hoặc chưa chạy kiểm thử.");
                }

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
                {
                    return (0, "Bạn chưa viết câu truy vấn SQL hoặc chưa chạy kiểm thử.");
                }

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
            {
                return (0, "Tình huống không có bước đánh giá.", new CaseStudyOptionScore());
            }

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

                    // Chọn đúng phương án tối ưu nhất đạt tròn 100/100; các phương án khác chuẩn hóa theo tỷ lệ so với phương án tối ưu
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
        // HELPER PRIVATE: CHẤM TAG, CHỌN 70/30 VÀ SHUFFLE KHÔNG TRÙNG
        // =========================================================================

        private static int ScoreTags(List<string>? itemTags, HashSet<string> targetTags)
        {
            if (itemTags == null || itemTags.Count == 0 || targetTags.Count == 0) return 0;
            int score = 0;
            foreach (var t in itemTags)
            {
                if (targetTags.Contains(t)) score += 2;
            }
            return score;
        }

        private static List<T> PickWeighted<T>(List<T> source, int count, Func<T, int> scoreSelector)
        {
            if (count <= 0 || source.Count == 0) return new List<T>();
            if (count >= source.Count)
            {
                var all = new List<T>(source);
                ShuffleInPlace(all);
                return all;
            }

            // Ưu tiên 100% câu khớp kỹ năng/ngành từ CV hoặc JD (vẫn xáo trộn các câu cùng điểm khớp), chỉ bù ngẫu nhiên khi hết câu khớp
            var scored = source
                .Select(item => (Item: item, Score: scoreSelector(item), TieBreak: Random.Shared.Next()))
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.TieBreak)
                .ToList();

            var matchedCandidates = scored.Where(x => x.Score > 0).Select(x => x.Item).ToList();
            var selected = new List<T>(count);
            var selectedSet = new HashSet<T>();

            foreach (var item in matchedCandidates.Take(count))
            {
                if (selectedSet.Add(item)) selected.Add(item);
            }

            var remaining = source.Where(x => !selectedSet.Contains(x)).ToList();
            ShuffleInPlace(remaining);

            foreach (var item in remaining)
            {
                if (selected.Count >= count) break;
                if (selectedSet.Add(item)) selected.Add(item);
            }

            return selected;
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
                BestSummary = src.BestSummary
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
