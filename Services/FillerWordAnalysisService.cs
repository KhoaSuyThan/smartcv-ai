using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;

namespace DoAnCS.Services
{
    public interface IFillerWordAnalysisService
    {
        FillerAnalysisResultDto AnalyzeText(string? transcript, IReadOnlyList<SpeechWordTimingDto>? wordTimings = null);
        SessionFillerSummaryDto AnalyzeSession(IEnumerable<InterviewMessage>? messages);
    }

    /// <summary>
    /// Dịch vụ phân tích từ đệm / từ ngập ngừng song ngữ (Tiếng Việt & Tiếng Anh) trên transcript cuối.
    /// Hỗ trợ chuẩn hóa biến thể kéo dài, tránh đếm nhầm từ nằm trong từ khác/ngữ cảnh kỹ thuật,
    /// và gộp lặp do cơ chế nhận dạng giọng nói (STT).
    /// </summary>
    public class FillerWordAnalysisService : IFillerWordAnalysisService
    {
        public const string DefaultRecognitionDisclaimer =
            "Lưu ý: Số liệu chỉ mang tính gợi ý luyện tập dựa trên transcript. Sai số nhận dạng giọng nói (STT) do nhiễu nền, tốc độ nói, ngắt nghỉ hoặc nhận nhầm/lặp từ có thể ảnh hưởng kết quả — bạn nên kiểm tra và chỉnh sửa transcript trước khi đối chiếu.";

        private static readonly Regex WordRegex = new(@"[\p{L}\p{N}]+", RegexOptions.Compiled);

        private sealed record TokenInfo(int Index, int Start, int Length, string RawLower);

        private sealed record PhraseRule(string[] Tokens, string Canonical, string Language);

        // Sắp xếp từ dài đến ngắn để ưu tiên khớp cụm từ dài nhất trước (Longest-Match)
        private static readonly PhraseRule[] MultiWordRules = new[]
        {
            new PhraseRule(new[] { "at", "the", "end", "of", "the", "day" }, "at the end of the day", "en"),
            new PhraseRule(new[] { "về", "cơ", "bản", "thì" }, "về cơ bản thì", "vi"),
            new PhraseRule(new[] { "nói", "chung", "là" }, "nói chung là", "vi"),
            new PhraseRule(new[] { "thật", "ra", "thì" }, "thật ra thì", "vi"),
            new PhraseRule(new[] { "thực", "ra", "thì" }, "thực ra thì", "vi"),
            new PhraseRule(new[] { "đại", "khái", "là" }, "đại khái là", "vi"),
            new PhraseRule(new[] { "chính", "xác", "là" }, "chính xác là", "vi"),
            new PhraseRule(new[] { "to", "be", "honest" }, "to be honest", "en"),
            new PhraseRule(new[] { "về", "cơ", "bản" }, "về cơ bản", "vi"),
            new PhraseRule(new[] { "cơ", "bản", "là" }, "cơ bản là", "vi"),
            new PhraseRule(new[] { "kiểu", "như" }, "kiểu như", "vi"),
            new PhraseRule(new[] { "kiểu", "là" }, "kiểu là", "vi"),
            new PhraseRule(new[] { "nói", "chung" }, "nói chung", "vi"),
            new PhraseRule(new[] { "thật", "ra" }, "thật ra", "vi"),
            new PhraseRule(new[] { "thực", "ra" }, "thực ra", "vi"),
            new PhraseRule(new[] { "tức", "là" }, "tức là", "vi"),
            new PhraseRule(new[] { "nghĩa", "là" }, "nghĩa là", "vi"),
            new PhraseRule(new[] { "thì", "là" }, "thì là", "vi"),
            new PhraseRule(new[] { "gọi", "là" }, "gọi là", "vi"),
            new PhraseRule(new[] { "cái", "kiểu" }, "cái kiểu", "vi"),
            new PhraseRule(new[] { "đại", "khái" }, "đại khái", "vi"),
            new PhraseRule(new[] { "you", "know" }, "you know", "en"),
            new PhraseRule(new[] { "i", "mean" }, "i mean", "en"),
            new PhraseRule(new[] { "sort", "of" }, "sort of", "en"),
            new PhraseRule(new[] { "kind", "of" }, "kind of", "en")
        };

        private static readonly HashSet<string> KieuPrevTechnicalWords = new(StringComparer.Ordinal)
        {
            "theo", "một", "các", "nhiều", "mọi", "đủ", "loại", "từng", "hai", "ba"
        };

        private static readonly HashSet<string> KieuNextTechnicalWords = new(StringComparer.Ordinal)
        {
            "dữ", "biến", "hàm", "lớp", "mẫu", "mới", "cũ", "này", "đó", "kia",
            "gì", "nào", "cách", "dáng", "tóc", "chữ", "kiến", "thiết"
        };

        private sealed class ExternalRulesPayload
        {
            public double AcousticHesitationPauseSeconds { get; set; } = 0.4;
            public double AcousticLowConfidenceThreshold { get; set; } = 0.65;
            public List<ExternalPhraseRule>? MultiWordRules { get; set; }
            public List<string>? KieuPrevTechnicalWords { get; set; }
            public List<string>? KieuNextTechnicalWords { get; set; }
            public List<string>? LikePrevVerbContextWords { get; set; }
            public List<string>? LikeNextPrepositionHints { get; set; }
        }

        private sealed class ExternalPhraseRule
        {
            public string[]? Tokens { get; set; }
            public string? Canonical { get; set; }
            public string? Language { get; set; }
        }

        private readonly PhraseRule[] _multiWordRules;
        private readonly HashSet<string> _kieuPrevTech;
        private readonly HashSet<string> _kieuNextTech;
        private readonly HashSet<string> _likePrevVerb;
        private readonly HashSet<string> _likeNextPrepHints;
        private readonly double _hesitationPauseSeconds;
        private readonly double _lowConfidenceThreshold;

        public FillerWordAnalysisService()
        {
            // Nạp bộ luật duy nhất từ wwwroot/data/filler-word-rules.json (tự fallback về bộ mặc định nếu chưa có file)
            _multiWordRules = MultiWordRules;
            _kieuPrevTech = new HashSet<string>(KieuPrevTechnicalWords, StringComparer.Ordinal);
            _kieuNextTech = new HashSet<string>(KieuNextTechnicalWords, StringComparer.Ordinal);
            _likePrevVerb = new HashSet<string>(LikePrevVerbContextWords, StringComparer.Ordinal);
            _likeNextPrepHints = new HashSet<string>(DefaultLikeNextPrepositionHints, StringComparer.Ordinal);
            _hesitationPauseSeconds = 0.4;
            _lowConfidenceThreshold = 0.65;

            try
            {
                string rulesPath = Path.Combine(AppRuntimeHelper.ContentRootPath, "wwwroot", "data", "filler-word-rules.json");
                if (File.Exists(rulesPath))
                {
                    var loaded = JsonSerializer.Deserialize<ExternalRulesPayload>(
                        File.ReadAllText(rulesPath),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (loaded != null)
                    {
                        if (loaded.AcousticHesitationPauseSeconds >= 0.15 && loaded.AcousticHesitationPauseSeconds <= 2.0)
                            _hesitationPauseSeconds = loaded.AcousticHesitationPauseSeconds;
                        if (loaded.AcousticLowConfidenceThreshold >= 0.2 && loaded.AcousticLowConfidenceThreshold <= 0.95)
                            _lowConfidenceThreshold = loaded.AcousticLowConfidenceThreshold;
                        if (loaded.MultiWordRules != null && loaded.MultiWordRules.Count > 0)
                        {
                            _multiWordRules = loaded.MultiWordRules
                                .Where(r => r.Tokens != null && r.Tokens.Length > 0 && !string.IsNullOrWhiteSpace(r.Canonical))
                                .Select(r => new PhraseRule(
                                    r.Tokens!.Select(t => t.ToLowerInvariant()).ToArray(),
                                    r.Canonical!,
                                    string.IsNullOrWhiteSpace(r.Language) ? "vi" : r.Language!))
                                .OrderByDescending(r => r.Tokens.Length)
                                .ToArray();
                        }
                        if (loaded.KieuPrevTechnicalWords != null && loaded.KieuPrevTechnicalWords.Count > 0)
                            _kieuPrevTech = new HashSet<string>(loaded.KieuPrevTechnicalWords.Select(x => x.ToLowerInvariant()), StringComparer.Ordinal);
                        if (loaded.KieuNextTechnicalWords != null && loaded.KieuNextTechnicalWords.Count > 0)
                            _kieuNextTech = new HashSet<string>(loaded.KieuNextTechnicalWords.Select(x => x.ToLowerInvariant()), StringComparer.Ordinal);
                        if (loaded.LikePrevVerbContextWords != null && loaded.LikePrevVerbContextWords.Count > 0)
                            _likePrevVerb = new HashSet<string>(loaded.LikePrevVerbContextWords.Select(x => x.ToLowerInvariant()), StringComparer.Ordinal);
                        if (loaded.LikeNextPrepositionHints != null && loaded.LikeNextPrepositionHints.Count > 0)
                            _likeNextPrepHints = new HashSet<string>(loaded.LikeNextPrepositionHints.Select(x => x.ToLowerInvariant()), StringComparer.Ordinal);
                    }
                }
            }
            catch
            {
                // Giữ bộ luật mặc định tích hợp sẵn
            }
        }

        private static readonly HashSet<string> LikePrevVerbContextWords = new(StringComparer.Ordinal)
        {
            "would", "looks", "look", "looked", "feel", "feels", "felt", "sounds", "sound",
            "something", "anything", "nothing", "more", "most", "really", "dont", "didnt",
            "to", "i", "we", "they", "you", "users", "customers", "people", "seem", "seems",
            "such", "also", "just",
            "act", "acts", "work", "works", "behave", "behaves",
            "tool", "tools", "framework", "frameworks", "library", "libraries",
            "technology", "technologies", "database", "databases", "service", "services",
            "platform", "platforms", "language", "languages", "system", "systems",
            "pattern", "patterns", "feature", "features", "stack", "stacks", "model", "models"
        };

        private static readonly HashSet<string> DefaultLikeNextPrepositionHints = new(StringComparer.Ordinal)
        {
            "docker", "redis", "react", "reactjs", "vue", "vuejs", "angular", "kubernetes", "k8s",
            "sql", "postgresql", "mysql", "mongodb", "kafka", "aws", "azure", "gcp", "python",
            "fastapi", "java", "spring", "dotnet", "asp", "typescript", "javascript", "node",
            "nodejs", "git", "github", "jwt", "microservices", "ollama", "qlora", "mediapipe",
            "a", "an", "this", "that", "these", "those"
        };

        private static readonly Regex RegexViA = new(@"^à+$", RegexOptions.Compiled);
        private static readonly Regex RegexEnALong = new(@"^a{2,}$", RegexOptions.Compiled);
        private static readonly Regex RegexViU = new(@"^ừ+$", RegexOptions.Compiled);
        private static readonly Regex RegexViO = new(@"^ờ+$", RegexOptions.Compiled);
        private static readonly Regex RegexViOLong = new(@"^ơ{2,}$", RegexOptions.Compiled);
        private static readonly Regex RegexViUm = new(@"^[ừư]+m+$", RegexOptions.Compiled);
        private static readonly Regex RegexViOm = new(@"^[ờơ]+m+$", RegexOptions.Compiled);
        private static readonly Regex RegexViHum = new(@"^h[ừườơ]+m+$", RegexOptions.Compiled);
        private static readonly Regex RegexEnUm = new(@"^u+h*m+$", RegexOptions.Compiled);
        private static readonly Regex RegexEnUh = new(@"^u+h+$", RegexOptions.Compiled);
        private static readonly Regex RegexEnErm = new(@"^e+r+m+$", RegexOptions.Compiled);
        private static readonly Regex RegexEnEr = new(@"^e+r+$", RegexOptions.Compiled);
        private static readonly Regex RegexEnAh = new(@"^a+h+$", RegexOptions.Compiled);
        private static readonly Regex RegexEnHmm = new(@"^h+m+$", RegexOptions.Compiled);

        public FillerAnalysisResultDto AnalyzeText(string? transcript, IReadOnlyList<SpeechWordTimingDto>? wordTimings = null)
        {
            var result = new FillerAnalysisResultDto
            {
                Disclaimer = DefaultRecognitionDisclaimer
            };

            if (string.IsNullOrWhiteSpace(transcript))
            {
                var emptyGuidance = ComputeGuidance(0, 0);
                result.GuidanceLevel = emptyGuidance.Level;
                result.GuidanceText = emptyGuidance.Text;
                return result;
            }

            string normalizedText = transcript.Normalize(NormalizationForm.FormC);
            var matches = WordRegex.Matches(normalizedText);
            if (matches.Count == 0)
            {
                var emptyGuidance = ComputeGuidance(0, 0);
                result.GuidanceLevel = emptyGuidance.Level;
                result.GuidanceText = emptyGuidance.Text;
                return result;
            }

            var tokens = new List<TokenInfo>(matches.Count);
            for (int i = 0; i < matches.Count; i++)
            {
                Match m = matches[i];
                tokens.Add(new TokenInfo(i, m.Index, m.Length, m.Value.ToLowerInvariant()));
            }

            result.TotalWords = tokens.Count;

            var rawMatches = new List<(FillerMatchDto Match, int StartTok, int EndTok)>();
            int idx = 0;

            while (idx < tokens.Count)
            {
                PhraseRule? matchedRule = null;
                foreach (var rule in _multiWordRules)
                {
                    if (idx + rule.Tokens.Length > tokens.Count) continue;

                    bool allMatch = true;
                    for (int k = 0; k < rule.Tokens.Length; k++)
                    {
                        if (!string.Equals(tokens[idx + k].RawLower, rule.Tokens[k], StringComparison.Ordinal))
                        {
                            allMatch = false;
                            break;
                        }
                    }

                    if (allMatch)
                    {
                        matchedRule = rule;
                        break;
                    }
                }

                if (matchedRule != null)
                {
                    int startTok = idx;
                    int endTok = idx + matchedRule.Tokens.Length - 1;
                    int charStart = tokens[startTok].Start;
                    int charEnd = tokens[endTok].Start + tokens[endTok].Length;

                    rawMatches.Add((new FillerMatchDto
                    {
                        Start = charStart,
                        Length = charEnd - charStart,
                        MatchedText = normalizedText.Substring(charStart, charEnd - charStart),
                        Canonical = matchedRule.Canonical,
                        Language = matchedRule.Language,
                        IsSttDuplicate = false
                    }, startTok, endTok));

                    idx = endTok + 1;
                    continue;
                }

                if (TryMatchSingleToken(normalizedText, tokens, idx, out string canonical, out string language))
                {
                    TokenInfo tok = tokens[idx];
                    rawMatches.Add((new FillerMatchDto
                    {
                        Start = tok.Start,
                        Length = tok.Length,
                        MatchedText = normalizedText.Substring(tok.Start, tok.Length),
                        Canonical = canonical,
                        Language = language,
                        IsSttDuplicate = false
                    }, idx, idx));
                }

                idx++;
            }

            // Đánh dấu các bản lặp liên tiếp hoặc cụm STT restart lặp (2..5 token liền kề)
            MarkSttDuplicates(tokens, rawMatches);

            // Gắn tín hiệu ngập ngừng âm học (Acoustic Hesitation) từ word_timestamps của Faster-Whisper
            EnrichAcousticHesitations(tokens, rawMatches, wordTimings);

            var freqMap = new Dictionary<(string Canonical, string Language), int>();
            int effectiveCount = 0;
            int sttCollapsed = 0;
            int acousticHesitationCount = 0;
            int viCount = 0;
            int enCount = 0;

            foreach (var (m, _, _) in rawMatches)
            {
                result.Matches.Add(m);
                if (m.IsSttDuplicate)
                {
                    sttCollapsed++;
                    continue;
                }

                effectiveCount++;
                if (m.IsAcousticHesitation) acousticHesitationCount++;
                if (string.Equals(m.Language, "en", StringComparison.Ordinal))
                    enCount++;
                else
                    viCount++;

                var key = (m.Canonical, m.Language);
                freqMap[key] = freqMap.TryGetValue(key, out int prev) ? prev + 1 : 1;
            }

            result.RawMatchCount = rawMatches.Count;
            result.FillerCount = effectiveCount;
            result.SttDuplicatesCollapsed = sttCollapsed;
            result.AcousticHesitationCount = acousticHesitationCount;
            result.VietnameseCount = viCount;
            result.EnglishCount = enCount;
            result.FillerRatePercent = result.TotalWords > 0
                ? Math.Round(effectiveCount * 100.0 / result.TotalWords, 1)
                : 0.0;

            result.TopFillers = freqMap
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key.Canonical, StringComparer.Ordinal)
                .Select(kv => new FillerFrequencyDto
                {
                    Canonical = kv.Key.Canonical,
                    Language = kv.Key.Language,
                    Count = kv.Value
                })
                .ToList();

            var guidance = ComputeGuidance(result.TotalWords, result.FillerRatePercent);
            result.GuidanceLevel = guidance.Level;
            result.GuidanceText = guidance.Text;

            return result;
        }

        public SessionFillerSummaryDto AnalyzeSession(IEnumerable<InterviewMessage>? messages)
        {
            var summary = new SessionFillerSummaryDto
            {
                Disclaimer = DefaultRecognitionDisclaimer
            };

            if (messages == null)
            {
                var empty = ComputeGuidance(0, 0);
                summary.GuidanceLevel = empty.Level;
                summary.GuidanceText = empty.Text;
                return summary;
            }

            var ordered = messages.OrderBy(m => m.CreatedAt).ToList();
            var candidateMessages = ordered.Where(m => string.Equals(m.Role, "candidate", StringComparison.OrdinalIgnoreCase)).ToList();

            var totalFreq = new Dictionary<(string Canonical, string Language), int>();
            int questionIdx = 0;

            foreach (var msg in candidateMessages)
            {
                questionIdx++;
                var analysis = AnalyzeText(msg.Content);

                summary.TotalAnswers++;
                summary.TotalWords += analysis.TotalWords;
                summary.TotalFillerCount += analysis.FillerCount;
                summary.RawMatchCount += analysis.RawMatchCount;
                summary.SttDuplicatesCollapsed += analysis.SttDuplicatesCollapsed;
                summary.VietnameseCount += analysis.VietnameseCount;
                summary.EnglishCount += analysis.EnglishCount;

                foreach (var tf in analysis.TopFillers)
                {
                    var key = (tf.Canonical, tf.Language);
                    totalFreq[key] = totalFreq.TryGetValue(key, out int prev) ? prev + tf.Count : tf.Count;
                }

                summary.Answers.Add(new AnswerFillerBreakdownDto
                {
                    MessageId = msg.MessageID,
                    QuestionIndex = questionIdx,
                    Content = msg.Content ?? string.Empty,
                    TotalWords = analysis.TotalWords,
                    FillerCount = analysis.FillerCount,
                    FillerRatePercent = analysis.FillerRatePercent,
                    SttDuplicatesCollapsed = analysis.SttDuplicatesCollapsed,
                    TopFillers = analysis.TopFillers
                });
            }

            summary.FillerRatePercent = summary.TotalWords > 0
                ? Math.Round(summary.TotalFillerCount * 100.0 / summary.TotalWords, 1)
                : 0.0;

            summary.TopFillers = totalFreq
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key.Canonical, StringComparer.Ordinal)
                .Select(kv => new FillerFrequencyDto
                {
                    Canonical = kv.Key.Canonical,
                    Language = kv.Key.Language,
                    Count = kv.Value
                })
                .ToList();

            var guidance = ComputeGuidance(summary.TotalWords, summary.FillerRatePercent);
            summary.GuidanceLevel = guidance.Level;
            summary.GuidanceText = guidance.Text;

            return summary;
        }

        private bool TryMatchSingleToken(
            string normalizedText,
            List<TokenInfo> tokens,
            int idx,
            out string canonical,
            out string language)
        {
            string raw = tokens[idx].RawLower;
            canonical = string.Empty;
            language = "vi";

            if (RegexViUm.IsMatch(raw)) { canonical = "ừm"; return true; }
            if (RegexViOm.IsMatch(raw)) { canonical = "ờm"; return true; }
            if (RegexViHum.IsMatch(raw)) { canonical = "hừm"; return true; }
            if (RegexViU.IsMatch(raw)) { canonical = "ừ"; return true; }
            if (RegexViO.IsMatch(raw) || raw == "ơ" || RegexViOLong.IsMatch(raw)) { canonical = "ờ"; return true; }
            if (RegexViA.IsMatch(raw) || RegexEnALong.IsMatch(raw)) { canonical = "à"; return true; }

            if (RegexEnUm.IsMatch(raw)) { canonical = "um"; language = "en"; return true; }
            if (RegexEnUh.IsMatch(raw)) { canonical = "uh"; language = "en"; return true; }
            if (RegexEnErm.IsMatch(raw)) { canonical = "erm"; language = "en"; return true; }
            if (RegexEnEr.IsMatch(raw))
            {
                string nextTok = idx + 1 < tokens.Count ? tokens[idx + 1].RawLower : string.Empty;
                if (nextTok == "diagram" || nextTok == "model") return false;
                canonical = "er";
                language = "en";
                return true;
            }
            if (RegexEnAh.IsMatch(raw)) { canonical = "ah"; language = "en"; return true; }
            if (RegexEnHmm.IsMatch(raw)) { canonical = "hmm"; language = "en"; return true; }

            if (raw == "basically" || raw == "actually" || raw == "literally")
            {
                canonical = raw;
                language = "en";
                return true;
            }

            if (raw == "kiểu")
            {
                string prevTok = idx > 0 ? tokens[idx - 1].RawLower : string.Empty;
                string nextTok = idx + 1 < tokens.Count ? tokens[idx + 1].RawLower : string.Empty;
                if (_kieuPrevTech.Contains(prevTok) || _kieuNextTech.Contains(nextTok))
                {
                    return false;
                }
                canonical = "kiểu";
                language = "vi";
                return true;
            }

            if (raw == "like")
            {
                string prevTok = idx > 0 ? tokens[idx - 1].RawLower : string.Empty;
                string nextTok = idx + 1 < tokens.Count ? tokens[idx + 1].RawLower : string.Empty;
                // Kiểm tra dấu nháy đơn dạng don't / didn't ngay trước "like"
                if (idx >= 2 && prevTok == "t")
                {
                    var prevPrev = tokens[idx - 2];
                    int gapStart = prevPrev.Start + prevPrev.Length;
                    int gapLen = tokens[idx - 1].Start - gapStart;
                    if (gapLen == 1 && normalizedText[gapStart] == '\'' &&
                        (prevPrev.RawLower == "don" || prevPrev.RawLower == "didn"))
                    {
                        return false;
                    }
                }

                // Bỏ qua nếu "like" là động từ hoặc giới từ so sánh trong câu kỹ thuật IT (vd: "tools like Docker", "is like a library")
                if (_likePrevVerb.Contains(prevTok) || _likeNextPrepHints.Contains(nextTok))
                {
                    return false;
                }

                canonical = "like";
                language = "en";
                return true;
            }

            return false;
        }

        /// <summary>
        /// Đối chiếu từ đệm với mốc thời gian cấp từng từ (word_timestamps) từ Whisper
        /// để nhận diện từ ngập ngừng kèm khoảng lặng thực sự (pauseBefore >= 0.4s hoặc độ tin cậy phát âm thấp).
        /// </summary>
        private void EnrichAcousticHesitations(
            List<TokenInfo> tokens,
            List<(FillerMatchDto Match, int StartTok, int EndTok)> rawMatches,
            IReadOnlyList<SpeechWordTimingDto>? wordTimings)
        {
            if (rawMatches.Count == 0 || wordTimings == null || wordTimings.Count == 0) return;

            var alignedWords = wordTimings
                .Where(w => w != null && !string.IsNullOrWhiteSpace(w.Word) && double.IsFinite(w.Start) && double.IsFinite(w.End))
                .Select(w => new
                {
                    Norm = WordRegex.Match(w.Word.Normalize(NormalizationForm.FormC).ToLowerInvariant()).Value,
                    w.Start,
                    w.End,
                    w.Probability
                })
                .Where(w => !string.IsNullOrEmpty(w.Norm))
                .ToList();

            if (alignedWords.Count == 0) return;

            int wCursor = 0;
            foreach (var (match, startTok, _) in rawMatches)
            {
                if (match.IsSttDuplicate || startTok < 0 || startTok >= tokens.Count) continue;
                string targetTok = tokens[startTok].RawLower;

                int foundIdx = -1;
                // Ưu tiên tìm gần chỉ số token tương ứng, sau đó quét rộng từ wCursor để không bỏ sót câu dài
                int nearStart = Math.Max(wCursor, startTok - 4);
                int nearEnd = Math.Min(alignedWords.Count, startTok + 8);
                for (int i = nearStart; i < nearEnd; i++)
                {
                    if (string.Equals(alignedWords[i].Norm, targetTok, StringComparison.Ordinal))
                    {
                        foundIdx = i;
                        break;
                    }
                }
                if (foundIdx < 0)
                {
                    for (int i = wCursor; i < alignedWords.Count; i++)
                    {
                        if (string.Equals(alignedWords[i].Norm, targetTok, StringComparison.Ordinal))
                        {
                            foundIdx = i;
                            break;
                        }
                    }
                }
                if (foundIdx < 0) continue;

                wCursor = foundIdx + 1;
                double pauseBefore = foundIdx > 0
                    ? Math.Max(0.0, Math.Round(alignedWords[foundIdx].Start - alignedWords[foundIdx - 1].End, 2))
                    : 0.0;

                match.PauseBeforeSeconds = pauseBefore;
                if (pauseBefore >= _hesitationPauseSeconds || alignedWords[foundIdx].Probability < _lowConfidenceThreshold)
                {
                    match.IsAcousticHesitation = true;
                }
            }
        }

        private static void MarkSttDuplicates(
            List<TokenInfo> tokens,
            List<(FillerMatchDto Match, int StartTok, int EndTok)> rawMatches)
        {
            if (rawMatches.Count <= 1) return;

            // 1. Gộp các từ đệm liên tiếp cùng dạng chuẩn hóa không có từ nội dung xen giữa (vd: "ừm ừm ừm", "um, um")
            for (int i = 1; i < rawMatches.Count; i++)
            {
                var prev = rawMatches[i - 1];
                var curr = rawMatches[i];
                if (curr.StartTok == prev.EndTok + 1 &&
                    string.Equals(curr.Match.Canonical, prev.Match.Canonical, StringComparison.Ordinal))
                {
                    curr.Match.IsSttDuplicate = true;
                }
            }

            // 2. Gộp lặp cụm 2..5 token liền kề y hệt nhau do STT restart (vd: "ừm tôi làm ừm tôi làm backend")
            var duplicateTokenIndices = new HashSet<int>();
            int n = tokens.Count;
            int t = 0;
            while (t < n)
            {
                int foundLen = 0;
                int maxLen = Math.Min(5, (n - t) / 2);
                for (int len = maxLen; len >= 2; len--)
                {
                    bool exactRepeat = true;
                    for (int k = 0; k < len; k++)
                    {
                        if (!string.Equals(tokens[t + k].RawLower, tokens[t + len + k].RawLower, StringComparison.Ordinal))
                        {
                            exactRepeat = false;
                            break;
                        }
                    }

                    if (exactRepeat)
                    {
                        foundLen = len;
                        break;
                    }
                }

                if (foundLen > 0)
                {
                    for (int k = 0; k < foundLen; k++)
                    {
                        duplicateTokenIndices.Add(t + foundLen + k);
                    }
                    t += foundLen * 2;
                }
                else
                {
                    t++;
                }
            }

            if (duplicateTokenIndices.Count > 0)
            {
                foreach (var (match, startTok, endTok) in rawMatches)
                {
                    bool insideRepeatedWindow = true;
                    for (int tokIdx = startTok; tokIdx <= endTok; tokIdx++)
                    {
                        if (!duplicateTokenIndices.Contains(tokIdx))
                        {
                            insideRepeatedWindow = false;
                            break;
                        }
                    }

                    if (insideRepeatedWindow)
                    {
                        match.IsSttDuplicate = true;
                    }
                }
            }
        }

        private static (string Level, string Text) ComputeGuidance(int totalWords, double ratePercent)
        {
            if (totalWords == 0)
            {
                return ("none", "Chưa có dữ liệu transcript để phân tích.");
            }
            if (ratePercent == 0)
            {
                return ("none", "Không phát hiện từ ngập ngừng rõ rệt trong transcript hiện tại.");
            }
            if (ratePercent < 3.0)
            {
                return ("low", "Tần suất từ đệm thấp — diễn đạt khá mạch lạc.");
            }
            if (ratePercent < 7.0)
            {
                return ("moderate", "Tần suất từ đệm ở mức trung bình — nên thử ngắt nhịp ngắn bằng im lặng thay cho từ đệm.");
            }
            return ("high", "Tần suất từ đệm tương đối cao — nên đọc chậm lại và kiểm tra sai số nhận dạng nếu dùng micro.");
        }
    }
}
