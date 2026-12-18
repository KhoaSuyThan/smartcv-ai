using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    public interface ICareerInsightsService
    {
        Task<SalaryInsightsViewModel> BuildSalaryInsightsAsync(string? selectedLevel = null, string? selectedCity = null);
        ItOrientationQuizData LoadOrientationQuiz();
        OrientationEvaluationResult EvaluateOrientation(Dictionary<int, int> answers);
    }

    public class CareerInsightsService : ICareerInsightsService
    {
        private readonly AppDbContext _context;
        private readonly string _contentRootPath;
        private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

        public CareerInsightsService(AppDbContext context, IWebHostEnvironment env)
            : this(context, env.ContentRootPath)
        {
        }

        public CareerInsightsService(AppDbContext context, string contentRootPath)
        {
            _context = context;
            _contentRootPath = contentRootPath;
        }

        /// <summary>
        /// Tổng hợp Hybrid: parse mức lương & đếm nhu cầu tuyển dụng thật từ bảng Jobs kết hợp benchmark thị trường IT Việt Nam
        /// </summary>
        public async Task<SalaryInsightsViewModel> BuildSalaryInsightsAsync(string? selectedLevel = null, string? selectedCity = null)
        {
            var benchmark = LoadSalaryBenchmark();
            string normalizedLevel = string.IsNullOrWhiteSpace(selectedLevel) ? "Junior" : selectedLevel.Trim();
            var validLevels = new[] { "Intern", "Fresher", "Junior", "Middle", "Senior" };
            if (!validLevels.Contains(normalizedLevel, StringComparer.OrdinalIgnoreCase))
            {
                normalizedLevel = "Junior";
            }
            else
            {
                normalizedLevel = validLevels.First(l => l.Equals(normalizedLevel, StringComparison.OrdinalIgnoreCase));
            }

            IQueryable<Job> jobsQuery = _context.Jobs.AsNoTracking().Where(j => j.Status == 1);
            if (!string.IsNullOrWhiteSpace(selectedCity))
            {
                var cityLower = selectedCity.Trim().ToLower();
                jobsQuery = jobsQuery.Where(j =>
                    (j.Location != null && j.Location.ToLower().Contains(cityLower)) ||
                    (j.Company != null && j.Company.Address != null && j.Company.Address.ToLower().Contains(cityLower)));
            }

            var activeJobs = await jobsQuery
                .Select(j => new
                {
                    j.Title,
                    j.Requirements,
                    j.Salary,
                    Location = j.Location ?? (j.Company != null ? j.Company.Address : null)
                })
                .ToListAsync();

            var roleStats = new List<RoleSalaryInsightItem>();
            int totalParsedSalaryJobs = 0;

            foreach (var role in benchmark.Roles)
            {
                var matchedJobs = activeJobs
                    .Where(j => MatchesRole($"{j.Title} {j.Requirements}", role.Keywords))
                    .ToList();

                var parsedRanges = matchedJobs
                    .Select(j => ParseSalaryRangeMillionVnd(j.Salary))
                    .Where(r => r.HasValue)
                    .Select(r => r!.Value)
                    .ToList();

                totalParsedSalaryJobs += parsedRanges.Count;

                var benchLevel = role.Levels.TryGetValue(normalizedLevel, out var lv)
                    ? lv
                    : new SalaryBand { Min = 12, Median = 18, Max = 26 };

                double finalMin = benchLevel.Min;
                double finalMedian = benchLevel.Median;
                double finalMax = benchLevel.Max;
                string dataBadge = "Tham chiếu IT VN";

                // Nếu DB có >= 2 tin ghi lương rõ ràng cho nhóm vai trò này, hòa trộn nhẹ (Hybrid 35% DB + 65% Benchmark)
                if (parsedRanges.Count >= 2)
                {
                    double dbMin = parsedRanges.Average(x => x.MinMillion);
                    double dbMax = parsedRanges.Average(x => x.MaxMillion);
                    double dbMed = (dbMin + dbMax) / 2.0;

                    // Chỉ trộn khi mức lương DB nằm trong vùng hợp lý của cấp bậc để tránh tin Senior kéo lệch Intern
                    if (dbMed >= benchLevel.Min * 0.5 && dbMed <= benchLevel.Max * 1.6)
                    {
                        finalMin = Math.Round(benchLevel.Min * 0.65 + dbMin * 0.35, 1);
                        finalMedian = Math.Round(benchLevel.Median * 0.65 + dbMed * 0.35, 1);
                        finalMax = Math.Round(benchLevel.Max * 0.65 + dbMax * 0.35, 1);
                    }
                    dataBadge = $"Hybrid ({parsedRanges.Count} tin có lương + IT VN)";
                }
                else if (matchedJobs.Count > 0)
                {
                    dataBadge = $"IT VN ({matchedJobs.Count} tin đang tuyển)";
                }

                roleStats.Add(new RoleSalaryInsightItem
                {
                    Key = role.Key,
                    RoleName = role.Name,
                    SearchKeyword = role.SearchKeyword,
                    MinMillion = finalMin,
                    MedianMillion = finalMedian,
                    MaxMillion = finalMax,
                    ActiveJobsCount = matchedJobs.Count,
                    ParsedSalaryJobsCount = parsedRanges.Count,
                    SourceBadge = dataBadge,
                    AllLevels = role.Levels
                });
            }

            // Đếm nhu cầu theo Tech Stack phổ biến từ toàn bộ tin đang tuyển
            var topTechKeywords = new[] { "C#/.NET", "Java", "Python", "React", "Vue", "Node.js", "SQL", "Flutter", "Docker", "AWS/Azure", "AI/ML", "Tester/QA" };
            var techDemand = new List<TechDemandItem>();
            foreach (var tech in topTechKeywords)
            {
                var probes = tech switch
                {
                    "C#/.NET" => new[] { ".net", "c#", "asp.net" },
                    "AWS/Azure" => new[] { "aws", "azure", "cloud" },
                    "AI/ML" => new[] { " ai ", "machine learning", "deep learning", "nlp", "llm" },
                    "Tester/QA" => new[] { "tester", "qa", "qc", "automation" },
                    _ => new[] { tech.ToLowerInvariant() }
                };

                int count = activeJobs.Count(j =>
                {
                    var text = $" {j.Title} {j.Requirements} ".ToLowerInvariant();
                    return probes.Any(p => text.Contains(p));
                });

                techDemand.Add(new TechDemandItem { TechName = tech, JobCount = count });
            }

            return new SalaryInsightsViewModel
            {
                SelectedLevel = normalizedLevel,
                SelectedCity = selectedCity ?? string.Empty,
                AvailableLevels = validLevels.ToList(),
                AvailableCities = new List<string> { "Hồ Chí Minh", "Hà Nội", "Đà Nẵng" },
                SourceLabel = benchmark.SourceLabel,
                TotalActiveJobs = activeJobs.Count,
                TotalParsedSalaryJobs = totalParsedSalaryJobs,
                Roles = roleStats.OrderByDescending(r => r.MedianMillion).ToList(),
                TopTechDemand = techDemand.OrderByDescending(t => t.JobCount).Take(8).ToList()
            };
        }

        public ItOrientationQuizData LoadOrientationQuiz()
        {
            string path = Path.Combine(_contentRootPath, "Data", "CareerInsights", "it_orientation_quiz.json");
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var data = JsonSerializer.Deserialize<ItOrientationQuizData>(json, JsonOpts);
                if (data != null && data.Questions.Count > 0) return data;
            }
            return new ItOrientationQuizData();
        }

        /// <summary>
        /// Chấm điểm 18 câu trắc nghiệm (thang 1..5) ra điểm % cho 6 trục năng lực IT và Top 3 lộ trình phù hợp nhất
        /// </summary>
        public OrientationEvaluationResult EvaluateOrientation(Dictionary<int, int> answers)
        {
            var quiz = LoadOrientationQuiz();
            var axisTotals = new Dictionary<string, (int Sum, int Count)>(StringComparer.OrdinalIgnoreCase);

            foreach (var ax in quiz.Axes)
            {
                axisTotals[ax.Key] = (0, 0);
            }

            foreach (var q in quiz.Questions)
            {
                int val = answers.TryGetValue(q.Id, out var raw) ? Math.Clamp(raw, 1, 5) : 3;
                if (axisTotals.TryGetValue(q.Axis, out var cur))
                {
                    axisTotals[q.Axis] = (cur.Sum + val, cur.Count + 1);
                }
            }

            var axisScores = new List<OrientationAxisScore>();
            foreach (var ax in quiz.Axes)
            {
                var (sum, count) = axisTotals.TryGetValue(ax.Key, out var t) ? t : (0, 0);
                // Quy đổi thang 1..5 sang 0..100% (1->20%, 3->60%, 5->100%)
                int pct = count > 0 ? (int)Math.Round((sum / (double)(count * 5)) * 100.0) : 0;
                axisScores.Add(new OrientationAxisScore
                {
                    Key = ax.Key,
                    Name = ax.Name,
                    ShortName = ax.ShortName,
                    RoleTitle = ax.RoleTitle,
                    SearchKeyword = ax.SearchKeyword,
                    Description = ax.Description,
                    TechStack = ax.TechStack,
                    SalaryHint = ax.SalaryHint,
                    ScorePercent = Math.Clamp(pct, 0, 100)
                });
            }

            return new OrientationEvaluationResult
            {
                Axes = axisScores,
                TopRecommendations = axisScores.OrderByDescending(a => a.ScorePercent).Take(3).ToList()
            };
        }

        /// <summary>
        /// Bóc tách khoảng lương Min–Max (đơn vị triệu VNĐ/tháng) từ chuỗi lương tự do.
        /// Trả null nếu là "Thỏa thuận" / "Cạnh tranh" hoặc không có số hợp lệ.
        /// </summary>
        public static (double MinMillion, double MaxMillion)? ParseSalaryRangeMillionVnd(string? salary)
        {
            if (string.IsNullOrWhiteSpace(salary)) return null;

            string s = salary.Trim().ToLowerInvariant();
            if (s.Contains("thỏa thuận") || s.Contains("thoả thuận") || s.Contains("cạnh tranh") ||
                s.Contains("negotiable") || s.Contains("thương lượng"))
            {
                return null;
            }

            bool isUsd = s.Contains("usd") || s.Contains("$");
            bool isPerYear = s.Contains("/year") || s.Contains("/ year") || s.Contains("/năm") || s.Contains("per year");
            bool isTrieu = s.Contains("triệu") || s.Contains("trieu") || Regex.IsMatch(s, @"\btr\b");

            var matches = Regex.Matches(s, @"\d+(?:[.,]\d+)?");
            var nums = new List<double>();
            foreach (Match m in matches)
            {
                // Xử lý dấu ngăn cách nghìn dạng 15,000,000 hoặc 15.000.000
                string token = m.Value;
                if (Regex.IsMatch(token, @"^\d{1,3}([.,]\d{3})+$"))
                {
                    token = token.Replace(".", "").Replace(",", "");
                }
                else
                {
                    token = token.Replace(",", ".");
                }

                if (double.TryParse(token, NumberStyles.Any, CultureInfo.InvariantCulture, out double val) && val > 0)
                {
                    nums.Add(val);
                }
            }

            if (nums.Count == 0) return null;

            double minRaw = nums.Min();
            double maxRaw = nums.Max();

            double ToMillionPerMonth(double v)
            {
                if (isUsd)
                {
                    // VD: 1500 USD/tháng hoặc 80K/year
                    double usdMonthly = (isPerYear && s.Contains("k") && v < 1000)
                        ? (v * 1000.0) / 12.0
                        : (isPerYear ? v / 12.0 : v);
                    return (usdMonthly * 25400.0) / 1_000_000.0;
                }
                if (isTrieu)
                {
                    return isPerYear ? v / 12.0 : v;
                }
                if (v >= 1_000_000)
                {
                    return (isPerYear ? v / 12.0 : v) / 1_000_000.0;
                }
                // Mặc định hiểu là triệu VNĐ nếu nằm trong khoảng hợp lý 1..300
                return v <= 300 ? v : v / 1_000_000.0;
            }

            double minM = Math.Round(ToMillionPerMonth(minRaw), 1);
            double maxM = Math.Round(ToMillionPerMonth(maxRaw), 1);

            if (minM <= 0.5 || maxM > 300) return null;
            return (minM, maxM);
        }

        private static bool MatchesRole(string rawText, List<string> keywords)
        {
            if (string.IsNullOrWhiteSpace(rawText) || keywords == null || keywords.Count == 0) return false;
            string lowered = $" {rawText.ToLowerInvariant()} ";
            return keywords.Any(k => !string.IsNullOrWhiteSpace(k) && lowered.Contains(k.ToLowerInvariant()));
        }

        private SalaryBenchmarkRoot LoadSalaryBenchmark()
        {
            string path = Path.Combine(_contentRootPath, "Data", "CareerInsights", "it_salary_benchmark.json");
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var parsed = JsonSerializer.Deserialize<SalaryBenchmarkRoot>(json, JsonOpts);
                if (parsed != null && parsed.Roles.Count > 0) return parsed;
            }
            return new SalaryBenchmarkRoot();
        }
    }

    public class SalaryBenchmarkRoot
    {
        public string SourceLabel { get; set; } = "SmartCV + Báo cáo tham chiếu thị trường IT Việt Nam";
        public string Unit { get; set; } = "triệu VNĐ/tháng";
        public List<SalaryRoleDefinition> Roles { get; set; } = new();
    }

    public class SalaryRoleDefinition
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string SearchKeyword { get; set; } = string.Empty;
        public List<string> Keywords { get; set; } = new();
        public Dictionary<string, SalaryBand> Levels { get; set; } = new();
    }

    public class SalaryBand
    {
        public double Min { get; set; }
        public double Median { get; set; }
        public double Max { get; set; }
    }

    public class SalaryInsightsViewModel
    {
        public string SelectedLevel { get; set; } = "Junior";
        public string SelectedCity { get; set; } = string.Empty;
        public List<string> AvailableLevels { get; set; } = new();
        public List<string> AvailableCities { get; set; } = new();
        public string SourceLabel { get; set; } = string.Empty;
        public int TotalActiveJobs { get; set; }
        public int TotalParsedSalaryJobs { get; set; }
        public List<RoleSalaryInsightItem> Roles { get; set; } = new();
        public List<TechDemandItem> TopTechDemand { get; set; } = new();
    }

    public class RoleSalaryInsightItem
    {
        public string Key { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public string SearchKeyword { get; set; } = string.Empty;
        public double MinMillion { get; set; }
        public double MedianMillion { get; set; }
        public double MaxMillion { get; set; }
        public int ActiveJobsCount { get; set; }
        public int ParsedSalaryJobsCount { get; set; }
        public string SourceBadge { get; set; } = string.Empty;
        public Dictionary<string, SalaryBand> AllLevels { get; set; } = new();
    }

    public class TechDemandItem
    {
        public string TechName { get; set; } = string.Empty;
        public int JobCount { get; set; }
    }

    public class ItOrientationQuizData
    {
        public string Title { get; set; } = "Trắc nghiệm Định hướng Nghề nghiệp IT";
        public List<string> ScaleLabels { get; set; } = new();
        public List<OrientationAxisDefinition> Axes { get; set; } = new();
        public List<OrientationQuestionItem> Questions { get; set; } = new();
    }

    public class OrientationAxisDefinition
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ShortName { get; set; } = string.Empty;
        public string RoleTitle { get; set; } = string.Empty;
        public string SearchKeyword { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<string> TechStack { get; set; } = new();
        public string SalaryHint { get; set; } = string.Empty;
    }

    public class OrientationQuestionItem
    {
        public int Id { get; set; }
        public string Axis { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
    }

    public class OrientationAxisScore : OrientationAxisDefinition
    {
        public int ScorePercent { get; set; }
    }

    public class OrientationEvaluationResult
    {
        public List<OrientationAxisScore> Axes { get; set; } = new();
        public List<OrientationAxisScore> TopRecommendations { get; set; } = new();
    }
}
