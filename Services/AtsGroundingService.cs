using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    public class AtsSubScoresDto
    {
        public int HardSkills40 { get; set; }
        public int ExperienceProjects30 { get; set; }
        public int RoleSeniorityFit20 { get; set; }
        public int PresentationEvidence10 { get; set; }
        public int ComputedTotal => HardSkills40 + ExperienceProjects30 + RoleSeniorityFit20 + PresentationEvidence10;
    }

    public class AtsGroundedSkillDto
    {
        public string Skill { get; set; } = string.Empty;
        public string EvidenceQuote { get; set; } = string.Empty;
        public bool IsQuoteVerified { get; set; }
        public bool IsSkillVerified { get; set; }
        public bool IsFullyGrounded => IsQuoteVerified && IsSkillVerified;
    }

    public class AtsGroundingSummaryDto
    {
        public bool StrictRawJsonValid { get; set; }
        public bool SchemaValid { get; set; }
        public int TotalSkillClaims { get; set; }
        public int VerifiedSkillClaims { get; set; }
        public int HallucinatedClaims { get; set; }
        public double GroundingRatePct { get; set; }
        public bool ScoreAdjustedToSubScores { get; set; }
        public List<string> Warnings { get; set; } = new();
    }

    public class AtsDeepVerificationResult
    {
        public bool Success { get; set; }
        public int MatchScore { get; set; }
        public AtsSubScoresDto SubScores { get; set; } = new();
        public List<AtsGroundedSkillDto> MatchedSkills { get; set; } = new();
        public List<string> MissingSkills { get; set; } = new();
        public List<string> Strengths { get; set; } = new();
        public List<string> GapsAndSuggestions { get; set; } = new();
        public string Recommendation { get; set; } = "Potential Fit";
        public AtsGroundingSummaryDto GroundingSummary { get; set; } = new();
        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// Hậu kiểm đầu ra JSON và xác minh bằng chứng nguyên văn (Anti-Hallucination Grounding)
    /// cho mô hình Local QLoRA smartcv-ats-3b, đồng bộ thuật toán từ tests/ats_grounding_validator.py.
    /// </summary>
    public interface IAtsGroundingService
    {
        AtsDeepVerificationResult ValidateAndVerify(string rawModelOutput, string sourceCvText);
    }

    public class AtsGroundingService : IAtsGroundingService
    {
        private static readonly Regex BulletRegex = new(@"[•●▪■►◆◦]", RegexOptions.Compiled);
        private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);
        private static readonly Regex TokenRegex = new(
            @"[a-z0-9àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ#+./-]+",
            RegexOptions.Compiled);
        private static readonly Regex MarkdownFenceRegex = new(
            @"^```(?:json)?\s*|\s*```$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Bản đồ đồng nghĩa chuẩn cho kiểm tra hiện diện kỹ năng trong CV (đồng bộ với candidate_job_matcher.py)
        private static readonly Dictionary<string, string[]> SkillSynonyms = new(StringComparer.OrdinalIgnoreCase)
        {
            ["asp.net core"] = new[] { "asp.net", ".net core", "dotnet", "c#" },
            [".net core"] = new[] { "asp.net core", "dotnet", ".net", "c#" },
            ["c#"] = new[] { "csharp", ".net", "asp.net" },
            ["sql server"] = new[] { "mssql", "ms sql", "t-sql", "sql" },
            ["postgresql"] = new[] { "postgres", "psql" },
            ["reactjs"] = new[] { "react", "react.js" },
            ["react"] = new[] { "reactjs", "react.js" },
            ["vuejs"] = new[] { "vue", "vue.js", "vue 3" },
            ["vue"] = new[] { "vuejs", "vue.js", "vue 3" },
            ["nodejs"] = new[] { "node", "node.js" },
            ["node.js"] = new[] { "nodejs", "node" },
            ["typescript"] = new[] { "ts" },
            ["javascript"] = new[] { "js", "es6" },
            ["tailwindcss"] = new[] { "tailwind", "tailwind css" },
            ["tailwind"] = new[] { "tailwindcss", "tailwind css" },
            ["kubernetes"] = new[] { "k8s" },
            ["restful api"] = new[] { "rest api", "restful", "web api" },
            ["rest api"] = new[] { "restful api", "restful", "web api" },
            ["entity framework"] = new[] { "ef core", "entity framework core" },
            ["ef core"] = new[] { "entity framework", "entity framework core" },
            ["ci/cd"] = new[] { "github actions", "gitlab ci", "jenkins", "cicd" },
            ["machine learning"] = new[] { "ml", "scikit-learn", "sklearn" },
            ["deep learning"] = new[] { "dl", "pytorch", "tensorflow" },
            ["natural language processing"] = new[] { "nlp" }
        };

        public AtsDeepVerificationResult ValidateAndVerify(string rawModelOutput, string sourceCvText)
        {
            var result = new AtsDeepVerificationResult();
            if (string.IsNullOrWhiteSpace(rawModelOutput))
            {
                result.Success = false;
                result.ErrorMessage = "Mô hình trả về chuỗi rỗng.";
                result.GroundingSummary.Warnings.Add(result.ErrorMessage);
                return result;
            }

            // 1. Parse JSON (ưu tiên strict raw JSON; fallback gỡ Markdown fence nếu mô hình bọc ```json)
            JObject? parsedObj = null;
            string trimmed = rawModelOutput.Trim();
            try
            {
                parsedObj = JObject.Parse(trimmed);
                result.GroundingSummary.StrictRawJsonValid = true;
            }
            catch
            {
                string stripped = MarkdownFenceRegex.Replace(trimmed, string.Empty).Trim();
                int firstBrace = stripped.IndexOf('{');
                int lastBrace = stripped.LastIndexOf('}');
                if (firstBrace >= 0 && lastBrace > firstBrace)
                {
                    stripped = stripped.Substring(firstBrace, lastBrace - firstBrace + 1);
                }

                try
                {
                    parsedObj = JObject.Parse(stripped);
                    result.GroundingSummary.StrictRawJsonValid = false;
                    result.GroundingSummary.Warnings.Add("Đầu ra có chứa ký tự ngoài JSON đã được Guardrail làm sạch tự động.");
                }
                catch (Exception ex)
                {
                    result.Success = false;
                    result.ErrorMessage = $"Không thể phân tích JSON từ mô hình cục bộ: {ex.Message}";
                    result.GroundingSummary.Warnings.Add(result.ErrorMessage);
                    return result;
                }
            }

            // 2. Trích xuất và kẹp biên (clamp) 4 tiêu chí Rubric (40 / 30 / 20 / 10)
            var subObj = parsedObj["sub_scores"] as JObject;
            bool hasAllSubScores = subObj != null
                && subObj["hard_skills_40"] != null
                && subObj["experience_projects_30"] != null
                && subObj["role_seniority_fit_20"] != null
                && subObj["presentation_evidence_10"] != null;

            result.SubScores = new AtsSubScoresDto
            {
                HardSkills40 = ClampInt(subObj?["hard_skills_40"], 0, 40),
                ExperienceProjects30 = ClampInt(subObj?["experience_projects_30"], 0, 30),
                RoleSeniorityFit20 = ClampInt(subObj?["role_seniority_fit_20"], 0, 20),
                PresentationEvidence10 = ClampInt(subObj?["presentation_evidence_10"], 0, 10)
            };

            int rawMatchScore = ClampInt(parsedObj["match_score"], 0, 100);
            int subSum = result.SubScores.ComputedTotal;

            // Hậu kiểm nhất quán toán học tuyệt đối giữa match_score và tổng 4 tiêu chí Rubric (0 sai số)
            if (hasAllSubScores && rawMatchScore != subSum)
            {
                result.MatchScore = Math.Clamp(subSum, 0, 100);
                result.GroundingSummary.ScoreAdjustedToSubScores = true;
                result.GroundingSummary.Warnings.Add(
                    $"Đã tự động hiệu chỉnh tổng điểm từ {rawMatchScore} về {result.MatchScore} để khớp chính xác tổng 4 tiêu chí Rubric.");
            }
            else
            {
                result.MatchScore = hasAllSubScores ? Math.Clamp(subSum, 0, 100) : rawMatchScore;
            }

            // 3. Chuẩn hóa recommendation khớp tuyệt đối với ngưỡng điểm Rubric (>=75 Strong Fit, 45-74 Potential Fit, <45 Weak Fit)
            string expectedRec = result.MatchScore >= 75
                ? "Strong Fit"
                : (result.MatchScore >= 45 ? "Potential Fit" : "Weak Fit");
            string rawRec = (parsedObj["recommendation"]?.ToString() ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(rawRec) && !rawRec.Equals(expectedRec, StringComparison.OrdinalIgnoreCase))
            {
                result.GroundingSummary.Warnings.Add(
                    $"Đã chuẩn hóa nhãn khuyến nghị từ \"{rawRec}\" sang \"{expectedRec}\" theo ngưỡng điểm Rubric ({result.MatchScore}/100).");
            }
            result.Recommendation = expectedRec;

            // 4. Xác minh Grounding từng kỹ năng + trích dẫn nguyên văn từ CV nguồn
            string normCv = NormalizeTextForGrounding(sourceCvText);
            var cvTokens = TokenizeGrounding(normCv);

            if (parsedObj["matched_skills"] is JArray matchedArr)
            {
                foreach (var item in matchedArr)
                {
                    string skill = string.Empty;
                    string quote = string.Empty;

                    if (item is JObject objItem)
                    {
                        skill = (objItem["skill"]?.ToString() ?? string.Empty).Trim();
                        quote = (objItem["evidence_quote"]?.ToString() ?? string.Empty).Trim();
                    }
                    else if (item.Type == JTokenType.String)
                    {
                        skill = item.ToString().Trim();
                    }

                    if (string.IsNullOrWhiteSpace(skill)) continue;

                    bool quoteOk = QuoteExistsInCv(quote, normCv, cvTokens);
                    bool skillOk = SkillExistsInCv(skill, normCv);

                    result.MatchedSkills.Add(new AtsGroundedSkillDto
                    {
                        Skill = skill,
                        EvidenceQuote = quote,
                        IsQuoteVerified = quoteOk,
                        IsSkillVerified = skillOk
                    });
                }
            }

            result.MissingSkills = ReadStringArray(parsedObj["missing_skills"]);
            result.Strengths = ReadStringArray(parsedObj["strengths"]);
            result.GapsAndSuggestions = ReadStringArray(parsedObj["gaps_and_suggestions"]);

            // 5. Tổng hợp chỉ số Grounding & phát hiện Hallucination
            int totalClaims = result.MatchedSkills.Count;
            int verifiedClaims = result.MatchedSkills.Count(s => s.IsFullyGrounded);
            int hallucinated = totalClaims - verifiedClaims;

            result.GroundingSummary.SchemaValid = hasAllSubScores && parsedObj["match_score"] != null;
            result.GroundingSummary.TotalSkillClaims = totalClaims;
            result.GroundingSummary.VerifiedSkillClaims = verifiedClaims;
            result.GroundingSummary.HallucinatedClaims = hallucinated;
            result.GroundingSummary.GroundingRatePct = totalClaims == 0
                ? 100.0
                : Math.Round((double)verifiedClaims / totalClaims * 100.0, 1);

            if (hallucinated > 0)
            {
                result.GroundingSummary.Warnings.Add(
                    $"Phát hiện {hallucinated}/{totalClaims} mục kỹ năng chưa khớp nguyên văn trích dẫn CV (đã gắn nhãn cảnh báo).");
            }

            result.Success = true;
            return result;
        }

        public static string NormalizeTextForGrounding(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string s = text.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
            s = s.Replace('\u00A0', ' ')
                 .Replace('–', '-')
                 .Replace('—', '-')
                 .Replace('’', '\'')
                 .Replace('“', '"')
                 .Replace('”', '"');
            s = BulletRegex.Replace(s, " ");
            s = WhitespaceRegex.Replace(s, " ").Trim();
            return s;
        }

        private static List<string> TokenizeGrounding(string normalizedText)
        {
            if (string.IsNullOrEmpty(normalizedText)) return new List<string>();
            return TokenRegex.Matches(normalizedText).Select(m => m.Value).ToList();
        }

        /// <summary>
        /// Đối chiếu trích dẫn evidence_quote với văn bản CV nguồn:
        /// 1. Khớp chính xác chuỗi con sau khi chuẩn hóa Unicode/khoảng trắng.
        /// 2. Hoặc khớp trượt cửa sổ (contiguous window token overlap >= 0.85) cho câu trích >= 4 từ.
        /// </summary>
        private static bool QuoteExistsInCv(string quote, string normCv, List<string> cvTokens)
        {
            string normQ = NormalizeTextForGrounding(quote);
            if (normQ.Length < 2 || string.IsNullOrEmpty(normCv)) return false;

            if (normCv.Contains(normQ, StringComparison.Ordinal))
            {
                return true;
            }

            var qTokens = TokenizeGrounding(normQ);
            if (qTokens.Count < 4 || cvTokens.Count < qTokens.Count)
            {
                return false;
            }

            int winLen = qTokens.Count;
            var qSet = new HashSet<string>(qTokens, StringComparer.Ordinal);
            if (qSet.Count == 0) return false;

            for (int i = 0; i <= cvTokens.Count - winLen; i++)
            {
                int matched = 0;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int j = 0; j < winLen; j++)
                {
                    string tok = cvTokens[i + j];
                    if (qSet.Contains(tok) && seen.Add(tok))
                    {
                        matched++;
                    }
                }

                double overlap = (double)matched / qSet.Count;
                if (overlap >= 0.85)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool SkillExistsInCv(string skill, string normCv)
        {
            string normSkill = NormalizeTextForGrounding(skill);
            if (normSkill.Length < 1 || string.IsNullOrEmpty(normCv)) return false;

            if (ContainsTermBoundarySafe(normCv, normSkill))
            {
                return true;
            }

            if (SkillSynonyms.TryGetValue(normSkill, out var synonyms))
            {
                foreach (var syn in synonyms)
                {
                    string normSyn = NormalizeTextForGrounding(syn);
                    if (ContainsTermBoundarySafe(normCv, normSyn))
                    {
                        return true;
                    }
                }
            }

            return normSkill.Length >= 3 && normCv.Contains(normSkill, StringComparison.Ordinal);
        }

        private static bool ContainsTermBoundarySafe(string normText, string normTerm)
        {
            if (string.IsNullOrEmpty(normTerm)) return false;
            // Với các thuật ngữ chứa ký tự đặc biệt như C#, C++, .NET, dùng lookaround chống bám chữ
            string pattern = $@"(?<![a-z0-9]){Regex.Escape(normTerm)}(?![a-z0-9])";
            return Regex.IsMatch(normText, pattern, RegexOptions.IgnoreCase);
        }

        private static int ClampInt(JToken? token, int min, int max)
        {
            if (token == null) return min;
            if (int.TryParse(token.ToString(), out int val))
            {
                return Math.Clamp(val, min, max);
            }
            if (double.TryParse(token.ToString(), out double dVal))
            {
                return Math.Clamp((int)Math.Round(dVal), min, max);
            }
            return min;
        }

        private static string NormalizeRecommendationCasing(string rec)
        {
            if (rec.Equals("Strong Fit", StringComparison.OrdinalIgnoreCase)) return "Strong Fit";
            if (rec.Equals("Weak Fit", StringComparison.OrdinalIgnoreCase)) return "Weak Fit";
            return "Potential Fit";
        }

        private static List<string> ReadStringArray(JToken? token)
        {
            if (token is not JArray arr) return new List<string>();
            return arr
                .Select(x => (x?.ToString() ?? string.Empty).Trim())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
