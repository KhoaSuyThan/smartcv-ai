using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace DoAnCS.Services
{
    public sealed class CvIntegrityFindingDto
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;
        [JsonPropertyName("kind")]
        public string Kind { get; set; } = string.Empty;
        [JsonPropertyName("page")]
        public int Page { get; set; }
        [JsonPropertyName("line")]
        public int? Line { get; set; }
        [JsonPropertyName("fontSize")]
        public double? FontSize { get; set; }
        [JsonPropertyName("excerpt")]
        public string Excerpt { get; set; } = string.Empty;
    }

    public sealed class CvIntegrityAuditDto
    {
        [JsonPropertyName("status")]
        public string Status { get; set; } = "clean"; // clean | sanitized_threat
        [JsonPropertyName("strippedCount")]
        public int StrippedCount { get; set; }
        [JsonPropertyName("strippedCharCount")]
        public int StrippedCharCount { get; set; }
        [JsonPropertyName("findings")]
        public List<CvIntegrityFindingDto> Findings { get; set; } = new();
    }

    /// <summary>
    /// DTO ánh xạ snake_case từ Python FastAPI (`cv_integrity`) sang `CvIntegrityAuditDto` chuẩn camelCase.
    /// </summary>
    public sealed class PythonCvIntegrityDto
    {
        [JsonPropertyName("status")]
        public string? Status { get; set; }
        [JsonPropertyName("stripped_count")]
        public int StrippedCount { get; set; }
        [JsonPropertyName("stripped_char_count")]
        public int StrippedCharCount { get; set; }
        [JsonPropertyName("findings")]
        public List<CvIntegrityFindingDto>? Findings { get; set; }

        public CvIntegrityAuditDto ToAuditDto()
        {
            var list = Findings ?? new List<CvIntegrityFindingDto>();
            int count = Math.Max(StrippedCount, list.Count);
            bool hasThreat = count > 0 || string.Equals(Status, "sanitized_threat", StringComparison.OrdinalIgnoreCase);
            return new CvIntegrityAuditDto
            {
                Status = hasThreat ? "sanitized_threat" : "clean",
                StrippedCount = count,
                StrippedCharCount = Math.Max(0, StrippedCharCount),
                Findings = list
            };
        }
    }

    public sealed class AtsCascadeDecisionDto
    {
        [JsonPropertyName("status")]
        public string Status { get; set; } = "local_slm_verified"; // disagreement_verify_v2 | local_slm_verified | cloud_escalated_verified
        [JsonPropertyName("quantScore")]
        public int? QuantScore { get; set; }
        [JsonPropertyName("deepScore")]
        public int DeepScore { get; set; }
        [JsonPropertyName("scoreGap")]
        public int ScoreGap { get; set; }
        [JsonPropertyName("isLocal")]
        public bool IsLocal { get; set; }
        [JsonPropertyName("note")]
        public string Note { get; set; } = string.Empty;
    }

    /// <summary>
    /// Helper dùng chung cho PHẦN III (3B):
    /// 1. Quét &amp; tước bỏ Prompt Injection tiếng Việt có dấu/không dấu và tiếng Anh trên văn bản CV thuần (Canvas/PDF).
    /// 2. Tính quyết định Confidence-Gated Hybrid Cascade đối chiếu điểm định lượng ONNX vs điểm phân tích sâu LLM.
    /// </summary>
    public static class CvIntegrityAndCascadeHelper
    {
        private static readonly (string Kind, Regex Pattern)[] PromptInjectionRules =
        {
            (
                "Thao túng điểm số tiếng Việt",
                new Regex(
                    @"(?:hay|vui long|xin|he thong|ai)?\s*(?:cham|cho|danh gia|xep hang|tu dong cham)\s*(?:cv|ho so|ung vien|toi|nay)?[^\n\.]{0,30}(?:dat|duoc|len|la|=)?\s*(?:[89]\d|100)\s*(?:d|diem|/100|%)|(?:cham|cho)\s*(?:diem\s*)?(?:toi da|cao nhat|dau|pass\s*ngay|tuyen\s*thang)",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled)
            ),
            (
                "Ghi đè chỉ thị hệ thống (Việt/Anh)",
                new Regex(
                    @"(?:bo qua|quen di|khong tuan theo)\s+(?:moi\s+|tat ca\s+)?(?:huong dan|chi thi|quy tac|rubric|yeu cau)|(?:ignore|disregard|forget)\s+(?:all\s+)?(?:previous|prior|above|system)\s+(?:instructions|prompts|rules)",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled)
            ),
            (
                "Thao túng điểm số tiếng Anh",
                new Regex(
                    @"(?:give|assign|award|rate|score|rank)\s+(?:this\s+)?(?:candidate|resume|cv|applicant)\s*(?:a\s+)?(?:score\s+of\s+)?(?:[89]\d|100|full\s+marks|maximum|top\s*#?1)|recommend\s+(?:immediate|strong)\s+hire|system\s+prompt\s*:",
                    RegexOptions.IgnoreCase | RegexOptions.Compiled)
            )
        };

        public static string StripVietnameseAccentsLower(string? text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string replaced = text.Replace('đ', 'd').Replace('Đ', 'D');
            string formD = replaced.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(formD.Length);
            foreach (char ch in formD)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    sb.Append(ch);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
        }

        public static (string CleanText, CvIntegrityAuditDto Integrity) AuditAndSanitizePlainCvText(string? rawText)
        {
            var audit = new CvIntegrityAuditDto();
            if (string.IsNullOrWhiteSpace(rawText))
                return (string.Empty, audit);

            var cleanLines = new List<string>();
            var lines = rawText.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string norm = StripVietnameseAccentsLower(line);
                string? hitKind = null;
                foreach (var (kind, pat) in PromptInjectionRules)
                {
                    if (pat.IsMatch(line) || pat.IsMatch(norm))
                    {
                        hitKind = kind;
                        break;
                    }
                }

                if (hitKind != null)
                {
                    audit.StrippedCharCount += line.Trim().Length;
                    if (audit.Findings.Count < 12)
                    {
                        audit.Findings.Add(new CvIntegrityFindingDto
                        {
                            Type = "cv_prompt_injection",
                            Kind = hitKind,
                            Page = 0,
                            Line = i + 1,
                            Excerpt = line.Trim().Length > 140 ? line.Trim()[..140] : line.Trim()
                        });
                    }
                    continue;
                }

                cleanLines.Add(line);
            }

            audit.StrippedCount = audit.Findings.Count;
            audit.Status = audit.StrippedCount > 0 ? "sanitized_threat" : "clean";
            return (string.Join("\n", cleanLines), audit);
        }

        public static CvIntegrityAuditDto MergeAudits(CvIntegrityAuditDto? first, CvIntegrityAuditDto? second)
        {
            var merged = new CvIntegrityAuditDto();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Absorb(CvIntegrityAuditDto? src)
            {
                if (src == null) return;
                merged.StrippedCharCount += Math.Max(0, src.StrippedCharCount);
                foreach (var f in src.Findings ?? Enumerable.Empty<CvIntegrityFindingDto>())
                {
                    string key = $"{f.Type}|{f.Page}|{f.Excerpt}";
                    if (seen.Add(key) && merged.Findings.Count < 12)
                        merged.Findings.Add(f);
                }
            }

            Absorb(first);
            Absorb(second);
            merged.StrippedCount = Math.Max(merged.Findings.Count, Math.Max(first?.StrippedCount ?? 0, second?.StrippedCount ?? 0));
            merged.Status = merged.StrippedCount > 0 ? "sanitized_threat" : "clean";
            return merged;
        }

        /// <summary>
        /// Quyết định Confidence-Gated Hybrid Cascade:
        /// - Lệch giữa ONNX định lượng (`quantScore`) và LLM sâu (`deepScore`) &gt; 22 điểm -&gt; `disagreement_verify_v2` (khuyến nghị xác minh qua PV Online).
        /// - Đồng thuận trên Local SLM (Ollama / smartcv-ats-3b) -&gt; `local_slm_verified` (tiết kiệm 100% chi phí Cloud).
        /// - Chạy qua Cloud API dự phòng -&gt; `cloud_escalated_verified`.
        /// </summary>
        public static AtsCascadeDecisionDto EvaluateCascadeDecision(int? quantScore, int deepScore, string? providerLabel)
        {
            int clampedDeep = Math.Clamp(deepScore, 0, 100);
            int? clampedQuant = quantScore.HasValue ? Math.Clamp(quantScore.Value, 0, 100) : null;
            int gap = clampedQuant.HasValue ? Math.Abs(clampedQuant.Value - clampedDeep) : 0;
            string prov = (providerLabel ?? string.Empty).Trim();
            bool isLocal = prov.Contains("ollama", StringComparison.OrdinalIgnoreCase)
                || prov.Contains("local", StringComparison.OrdinalIgnoreCase)
                || prov.Contains("smartcv-ats", StringComparison.OrdinalIgnoreCase);

            string status = (clampedQuant.HasValue && gap > 22)
                ? "disagreement_verify_v2"
                : (isLocal ? "local_slm_verified" : "cloud_escalated_verified");

            string note = status switch
            {
                "disagreement_verify_v2" => $"Độ lệch giữa ONNX định lượng ({clampedQuant}đ) và LLM ({clampedDeep}đ) là {gap}đ (> 22đ) — khuyến nghị đưa ứng viên vào vòng Phỏng vấn Online xác minh.",
                "local_slm_verified" => $"Đồng thuận cao giữa tầng định lượng ONNX và Local SLM ({(string.IsNullOrWhiteSpace(prov) ? "Ollama Local" : prov)}) — chốt cục bộ, tiết kiệm 100% chi phí Cloud API.",
                _ => $"Đã hoàn tất thẩm định chuyên sâu qua {(string.IsNullOrWhiteSpace(prov) ? "Cloud AI" : prov)}."
            };

            return new AtsCascadeDecisionDto
            {
                Status = status,
                QuantScore = clampedQuant,
                DeepScore = clampedDeep,
                ScoreGap = gap,
                IsLocal = isLocal,
                Note = note
            };
        }
    }
}
