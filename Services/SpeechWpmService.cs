using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using Microsoft.Extensions.Options;

namespace DoAnCS.Services
{
    public interface ISpeechWpmService
    {
        VoiceWpmOptions GetDefaultOptions();
        int CountWords(string? transcript);
        SpeechWpmMetricsDto ComputeFromAcousticSegments(
            string? transcript,
            double totalRecordingSeconds,
            IReadOnlyList<SpeechTimingSegmentDto>? segments,
            string language = "vi",
            VoiceWpmOptions? overrideOptions = null);
        string? NormalizeClientSubmittedMetrics(string? transcript, string? rawJson);
        string? RecalculateForEditedTranscript(string? newTranscript, string? existingMetricsJson);
        SpeechWpmMetricsDto? ParseStoredMetrics(string? metricsJson);
        SessionWpmSummaryDto AnalyzeSession(IEnumerable<InterviewMessage>? messages);
    }

    /// <summary>
    /// Dịch vụ đo tốc độ nói (WPM) theo thời lượng nói thực, loại khoảng dừng dài và phân biệt đo âm học với ước lượng (SMARTCV-24).
    /// </summary>
    public class SpeechWpmService : ISpeechWpmService
    {
        public const string DefaultWpmDisclaimer =
            "Gợi ý luyện tập (mang tính tham khảo, không phải đánh giá năng lực tuyệt đối): Ngưỡng chậm/vừa/nhanh có thể cấu hình theo thói quen trình bày. Độ chính xác WPM phụ thuộc chất lượng micro, phân đoạn VAD và sai số transcript STT.";

        private static readonly Regex WordRegex = new(@"[\p{L}\p{N}]+", RegexOptions.Compiled);
        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        private readonly VoiceWpmOptions _defaultOptions;

        public SpeechWpmService(IOptions<VoiceWpmOptions> options)
        {
            _defaultOptions = SanitizeOptions(options?.Value);
        }

        public VoiceWpmOptions GetDefaultOptions()
        {
            return new VoiceWpmOptions
            {
                LongPauseThresholdSeconds = _defaultOptions.LongPauseThresholdSeconds,
                MinSpeakingSeconds = _defaultOptions.MinSpeakingSeconds,
                MinWordCount = _defaultOptions.MinWordCount,
                VietnameseSlowMaxWpm = _defaultOptions.VietnameseSlowMaxWpm,
                VietnameseFastMinWpm = _defaultOptions.VietnameseFastMinWpm,
                EnglishSlowMaxWpm = _defaultOptions.EnglishSlowMaxWpm,
                EnglishFastMinWpm = _defaultOptions.EnglishFastMinWpm
            };
        }

        public int CountWords(string? transcript)
        {
            if (string.IsNullOrWhiteSpace(transcript)) return 0;
            return WordRegex.Matches(transcript.Normalize(NormalizationForm.FormC)).Count;
        }

        public SpeechWpmMetricsDto ComputeFromAcousticSegments(
            string? transcript,
            double totalRecordingSeconds,
            IReadOnlyList<SpeechTimingSegmentDto>? segments,
            string language = "vi",
            VoiceWpmOptions? overrideOptions = null)
        {
            var opts = SanitizeOptions(overrideOptions ?? _defaultOptions);
            string lang = NormalizeLang(language);
            int wordCount = CountWords(transcript);
            var (slowMax, fastMin) = GetThresholds(lang, opts);
            double threshold = opts.LongPauseThresholdSeconds;

            double safeTotal = double.IsFinite(totalRecordingSeconds) && totalRecordingSeconds > 0
                ? Math.Round(totalRecordingSeconds, 2)
                : 0.0;

            var validSegments = (segments ?? Array.Empty<SpeechTimingSegmentDto>())
                .Where(s => s != null && double.IsFinite(s.Start) && double.IsFinite(s.End) && s.End > Math.Max(0, s.Start))
                .Select(s => new SpeechTimingSegmentDto { Start = Math.Max(0, s.Start), End = s.End, Text = s.Text })
                .OrderBy(s => s.Start)
                .ToList();

            // Trường hợp transcript rỗng hoàn toàn
            if (wordCount == 0)
            {
                return BuildUnavailableMetrics(
                    status: "empty_transcript",
                    mode: validSegments.Count > 0 ? "acoustic_vad" : "none",
                    isAcoustic: validSegments.Count > 0,
                    language: lang,
                    wordCount: 0,
                    totalRecordingSeconds: safeTotal,
                    effectiveSpeakingSeconds: 0,
                    longPauseSeconds: 0,
                    longPauseCount: 0,
                    silenceSeconds: safeTotal,
                    slowMax: slowMax,
                    fastMin: fastMin,
                    threshold: threshold,
                    guidance: "Transcript rỗng hoặc chưa bắt được từ rõ ràng nên chưa thể đo tốc độ nói. Bạn hãy kiểm tra micro hoặc nói rõ hơn.",
                    errorMessage: "Không phát hiện nội dung lời nói hợp lệ từ audio.");
            }

            // Nếu thiếu segments từ backend VAD (fallback hiếm gặp) -> dùng đồng hồ ước lượng thay vì gắn nhãn âm học giả
            if (validSegments.Count == 0)
            {
                if (safeTotal < opts.MinSpeakingSeconds || wordCount < opts.MinWordCount)
                {
                    return BuildUnavailableMetrics(
                        status: "insufficient_data",
                        mode: "estimated_timer",
                        isAcoustic: false,
                        language: lang,
                        wordCount: wordCount,
                        totalRecordingSeconds: safeTotal,
                        effectiveSpeakingSeconds: safeTotal,
                        longPauseSeconds: 0,
                        longPauseCount: 0,
                        silenceSeconds: 0,
                        slowMax: slowMax,
                        fastMin: fastMin,
                        threshold: threshold,
                        guidance: $"Dữ liệu quá ngắn ({wordCount} từ / {safeTotal:F1}s, cần tối thiểu {opts.MinWordCount} từ và {opts.MinSpeakingSeconds:F1}s) nên không phân loại nhịp độ.",
                        errorMessage: null);
                }

                double estWpm = Math.Round(wordCount * 60.0 / safeTotal, 1);
                return FinalizeValidMetrics(
                    mode: "estimated_timer",
                    isAcoustic: false,
                    language: lang,
                    wordCount: wordCount,
                    totalRecordingSeconds: safeTotal,
                    effectiveSpeakingSeconds: safeTotal,
                    longPauseSeconds: 0,
                    longPauseCount: 0,
                    silenceSeconds: 0,
                    wpm: estWpm,
                    slowMax: slowMax,
                    fastMin: fastMin,
                    threshold: threshold);
            }

            // Gộp các phân đoạn giao nhau
            var merged = new List<SpeechTimingSegmentDto> { validSegments[0] };
            for (int i = 1; i < validSegments.Count; i++)
            {
                var cur = merged[^1];
                var next = validSegments[i];
                if (next.Start <= cur.End)
                {
                    cur.End = Math.Max(cur.End, next.End);
                }
                else
                {
                    merged.Add(next);
                }
            }

            if (safeTotal <= 0)
            {
                safeTotal = Math.Round(merged[^1].End, 2);
            }

            double speechSum = 0;
            foreach (var seg in merged)
            {
                speechSum += (seg.End - seg.Start);
            }

            double shortPauseSum = 0;
            double longPauseSum = 0;
            int longPauseCount = 0;

            for (int i = 1; i < merged.Count; i++)
            {
                double gap = merged[i].Start - merged[i - 1].End;
                if (gap <= 0) continue;

                if (gap >= threshold)
                {
                    longPauseSum += gap;
                    longPauseCount++;
                }
                else
                {
                    shortPauseSum += gap;
                }
            }

            double leadingSilence = merged[0].Start;
            double trailingSilence = Math.Max(0, safeTotal - merged[^1].End);
            double edgeSilence = Math.Round(leadingSilence + trailingSilence, 2);
            double effectiveSeconds = Math.Round(Math.Max(0.1, speechSum + shortPauseSum), 2);
            longPauseSum = Math.Round(longPauseSum, 2);

            if (effectiveSeconds < opts.MinSpeakingSeconds || wordCount < opts.MinWordCount)
            {
                return BuildUnavailableMetrics(
                    status: "insufficient_data",
                    mode: "acoustic_vad",
                    isAcoustic: true,
                    language: lang,
                    wordCount: wordCount,
                    totalRecordingSeconds: safeTotal,
                    effectiveSpeakingSeconds: effectiveSeconds,
                    longPauseSeconds: longPauseSum,
                    longPauseCount: longPauseCount,
                    silenceSeconds: edgeSilence,
                    slowMax: slowMax,
                    fastMin: fastMin,
                    threshold: threshold,
                    guidance: $"Đoạn nói thực quá ngắn ({wordCount} từ / {effectiveSeconds:F1}s, cần tối thiểu {opts.MinWordCount} từ và {opts.MinSpeakingSeconds:F1}s) nên hệ thống không gắn nhãn chậm/vừa/nhanh.",
                    errorMessage: null);
            }

            double wpm = Math.Round(wordCount * 60.0 / effectiveSeconds, 1);
            return FinalizeValidMetrics(
                mode: "acoustic_vad",
                isAcoustic: true,
                language: lang,
                wordCount: wordCount,
                totalRecordingSeconds: safeTotal,
                effectiveSpeakingSeconds: effectiveSeconds,
                longPauseSeconds: longPauseSum,
                longPauseCount: longPauseCount,
                silenceSeconds: edgeSilence,
                wpm: wpm,
                slowMax: slowMax,
                fastMin: fastMin,
                threshold: threshold);
        }

        public string? NormalizeClientSubmittedMetrics(string? transcript, string? rawJson)
        {
            if (string.IsNullOrWhiteSpace(rawJson)) return null;

            SpeechWpmMetricsDto? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<SpeechWpmMetricsDto>(rawJson, JsonOpts);
            }
            catch
            {
                return null;
            }

            if (parsed == null) return null;

            string lang = NormalizeLang(parsed.Language);
            var customOpts = BuildOptionsWithSafeOverrides(parsed.SlowMaxWpm, parsed.FastMinWpm, parsed.LongPauseThresholdSeconds, lang);
            var (slowMax, fastMin) = GetThresholds(lang, customOpts);
            double threshold = customOpts.LongPauseThresholdSeconds;

            string mode = parsed.MeasurementMode switch
            {
                "acoustic_vad" => "acoustic_vad",
                "estimated_client_vad" => "estimated_client_vad",
                "estimated_timer" => "estimated_timer",
                "keyboard_only" => "keyboard_only",
                _ => "none"
            };
            bool isAcoustic = mode == "acoustic_vad";

            int wordCount = CountWords(transcript);
            double totalSec = ClampSeconds(parsed.TotalRecordingSeconds);
            double effectiveSec = ClampSeconds(parsed.EffectiveSpeakingSeconds);
            double longPauseSec = ClampSeconds(parsed.LongPauseSeconds);
            int longPauseCount = Math.Clamp(parsed.LongPauseCount, 0, 500);
            double edgeSilenceSec = ClampSeconds(parsed.LeadingTrailingSilenceSeconds);

            if (effectiveSec > totalSec && totalSec > 0)
            {
                effectiveSec = totalSec;
            }

            SpeechWpmMetricsDto normalized;
            if (string.Equals(parsed.Status, "stt_error", StringComparison.OrdinalIgnoreCase))
            {
                normalized = BuildUnavailableMetrics(
                    status: "stt_error",
                    mode: mode,
                    isAcoustic: false,
                    language: lang,
                    wordCount: wordCount,
                    totalRecordingSeconds: totalSec,
                    effectiveSpeakingSeconds: effectiveSec,
                    longPauseSeconds: longPauseSec,
                    longPauseCount: longPauseCount,
                    silenceSeconds: edgeSilenceSec,
                    slowMax: slowMax,
                    fastMin: fastMin,
                    threshold: threshold,
                    guidance: "Gặp lỗi kết nối dịch vụ STT trong lượt nói này. Nội dung do bạn nhập/chỉnh sửa vẫn được giữ.",
                    errorMessage: parsed.ErrorMessage ?? "Dịch vụ STT không phản hồi.");
            }
            else if (wordCount == 0)
            {
                normalized = BuildUnavailableMetrics(
                    status: "empty_transcript",
                    mode: mode,
                    isAcoustic: isAcoustic,
                    language: lang,
                    wordCount: 0,
                    totalRecordingSeconds: totalSec,
                    effectiveSpeakingSeconds: effectiveSec,
                    longPauseSeconds: longPauseSec,
                    longPauseCount: longPauseCount,
                    silenceSeconds: edgeSilenceSec,
                    slowMax: slowMax,
                    fastMin: fastMin,
                    threshold: threshold,
                    guidance: "Transcript rỗng nên không tính WPM.",
                    errorMessage: null);
            }
            else if (effectiveSec < customOpts.MinSpeakingSeconds || wordCount < customOpts.MinWordCount)
            {
                normalized = BuildUnavailableMetrics(
                    status: "insufficient_data",
                    mode: mode,
                    isAcoustic: isAcoustic,
                    language: lang,
                    wordCount: wordCount,
                    totalRecordingSeconds: totalSec,
                    effectiveSpeakingSeconds: effectiveSec,
                    longPauseSeconds: longPauseSec,
                    longPauseCount: longPauseCount,
                    silenceSeconds: edgeSilenceSec,
                    slowMax: slowMax,
                    fastMin: fastMin,
                    threshold: threshold,
                    guidance: $"Dữ liệu quá ngắn ({wordCount} từ / {effectiveSec:F1}s) nên không đánh giá WPM.",
                    errorMessage: null);
            }
            else
            {
                double wpm = Math.Round(wordCount * 60.0 / effectiveSec, 1);
                normalized = FinalizeValidMetrics(
                    mode: mode,
                    isAcoustic: isAcoustic,
                    language: lang,
                    wordCount: wordCount,
                    totalRecordingSeconds: totalSec,
                    effectiveSpeakingSeconds: effectiveSec,
                    longPauseSeconds: longPauseSec,
                    longPauseCount: longPauseCount,
                    silenceSeconds: edgeSilenceSec,
                    wpm: wpm,
                    slowMax: slowMax,
                    fastMin: fastMin,
                    threshold: threshold);
            }

            return JsonSerializer.Serialize(normalized, JsonOpts);
        }

        public string? RecalculateForEditedTranscript(string? newTranscript, string? existingMetricsJson)
        {
            if (string.IsNullOrWhiteSpace(existingMetricsJson)) return existingMetricsJson;
            return NormalizeClientSubmittedMetrics(newTranscript, existingMetricsJson);
        }

        public SpeechWpmMetricsDto? ParseStoredMetrics(string? metricsJson)
        {
            if (string.IsNullOrWhiteSpace(metricsJson)) return null;
            try
            {
                return JsonSerializer.Deserialize<SpeechWpmMetricsDto>(metricsJson, JsonOpts);
            }
            catch
            {
                return null;
            }
        }

        public SessionWpmSummaryDto AnalyzeSession(IEnumerable<InterviewMessage>? messages)
        {
            var summary = new SessionWpmSummaryDto
            {
                LongPauseThresholdSeconds = _defaultOptions.LongPauseThresholdSeconds,
                RuleSummary = BuildRuleSummary(_defaultOptions.LongPauseThresholdSeconds),
                Disclaimer = DefaultWpmDisclaimer
            };

            if (messages == null)
            {
                summary.PracticeGuidance = "Chưa có lượt trả lời bằng giọng nói nào trong phiên.";
                return summary;
            }

            var candidateMsgs = messages
                .Where(m => string.Equals(m.Role, "candidate", StringComparison.OrdinalIgnoreCase))
                .OrderBy(m => m.CreatedAt)
                .ToList();

            int qIdx = 0;
            int viWords = 0;
            int enWords = 0;

            foreach (var msg in candidateMsgs)
            {
                qIdx++;
                var parsed = ParseStoredMetrics(msg.SpeechMetricsJson);
                if (parsed == null) continue;

                summary.Answers.Add(new AnswerWpmBreakdownDto
                {
                    MessageId = msg.MessageID,
                    QuestionIndex = qIdx,
                    Metrics = parsed
                });

                summary.TotalVoiceAnswers++;
                if (parsed.IsAcousticMeasured) summary.AcousticAnswersCount++;
                else if (parsed.MeasurementMode == "estimated_client_vad" || parsed.MeasurementMode == "estimated_timer")
                    summary.EstimatedAnswersCount++;

                if (parsed.Status == "ok" && parsed.EffectiveSpeakingSeconds > 0 && parsed.Wpm.HasValue)
                {
                    summary.TotalWordsMeasured += parsed.WordCount;
                    summary.TotalEffectiveSpeakingSeconds += parsed.EffectiveSpeakingSeconds;
                    summary.TotalLongPauseSeconds += parsed.LongPauseSeconds;
                    summary.TotalLongPauseCount += parsed.LongPauseCount;

                    if (parsed.Language == "en") enWords += parsed.WordCount;
                    else viWords += parsed.WordCount;
                }
            }

            summary.TotalEffectiveSpeakingSeconds = Math.Round(summary.TotalEffectiveSpeakingSeconds, 2);
            summary.TotalLongPauseSeconds = Math.Round(summary.TotalLongPauseSeconds, 2);

            if (summary.TotalWordsMeasured > 0 && summary.TotalEffectiveSpeakingSeconds > 0)
            {
                double avgWpm = Math.Round(summary.TotalWordsMeasured * 60.0 / summary.TotalEffectiveSpeakingSeconds, 1);
                string dominantLang = enWords > viWords ? "en" : "vi";
                var (slowMax, fastMin) = GetThresholds(dominantLang, _defaultOptions);
                var (cat, label, guide) = ClassifyPace(avgWpm, slowMax, fastMin);

                summary.AverageWpm = avgWpm;
                summary.PaceCategory = cat;
                summary.PaceLabel = label;
                summary.PracticeGuidance = guide;
            }
            else if (summary.TotalVoiceAnswers > 0)
            {
                summary.PracticeGuidance = "Các lượt thu âm vừa qua chưa đủ dữ liệu hợp lệ để tổng hợp WPM trung bình.";
            }
            else
            {
                summary.PracticeGuidance = "Chưa có lượt trả lời bằng giọng nói nào (các câu hiện tại được nhập bằng bàn phím).";
            }

            return summary;
        }

        private VoiceWpmOptions BuildOptionsWithSafeOverrides(int slowMax, int fastMin, double threshold, string lang)
        {
            var baseOpts = GetDefaultOptions();
            double safeThreshold = double.IsFinite(threshold) && threshold >= 0.5 && threshold <= 5.0
                ? Math.Round(threshold, 2)
                : baseOpts.LongPauseThresholdSeconds;
            baseOpts.LongPauseThresholdSeconds = safeThreshold;

            if (slowMax >= 50 && slowMax <= 220 && fastMin >= slowMax + 15 && fastMin <= 320)
            {
                if (lang == "en")
                {
                    baseOpts.EnglishSlowMaxWpm = slowMax;
                    baseOpts.EnglishFastMinWpm = fastMin;
                }
                else
                {
                    baseOpts.VietnameseSlowMaxWpm = slowMax;
                    baseOpts.VietnameseFastMinWpm = fastMin;
                }
            }
            return baseOpts;
        }

        private static SpeechWpmMetricsDto FinalizeValidMetrics(
            string mode,
            bool isAcoustic,
            string language,
            int wordCount,
            double totalRecordingSeconds,
            double effectiveSpeakingSeconds,
            double longPauseSeconds,
            int longPauseCount,
            double silenceSeconds,
            double wpm,
            int slowMax,
            int fastMin,
            double threshold)
        {
            var (cat, label, guidance) = ClassifyPace(wpm, slowMax, fastMin);
            return new SpeechWpmMetricsDto
            {
                Status = "ok",
                MeasurementMode = mode,
                MeasurementLabel = GetMeasurementLabel(mode),
                IsAcousticMeasured = isAcoustic,
                Language = language,
                WordCount = wordCount,
                TotalRecordingSeconds = totalRecordingSeconds,
                EffectiveSpeakingSeconds = effectiveSpeakingSeconds,
                LongPauseSeconds = longPauseSeconds,
                LongPauseCount = longPauseCount,
                LeadingTrailingSilenceSeconds = silenceSeconds,
                LongPauseThresholdSeconds = threshold,
                Wpm = wpm,
                PaceCategory = cat,
                PaceLabel = label,
                SlowMaxWpm = slowMax,
                FastMinWpm = fastMin,
                PracticeGuidance = guidance,
                RuleSummary = BuildRuleSummary(threshold),
                Disclaimer = DefaultWpmDisclaimer,
                ErrorMessage = null
            };
        }

        private static SpeechWpmMetricsDto BuildUnavailableMetrics(
            string status,
            string mode,
            bool isAcoustic,
            string language,
            int wordCount,
            double totalRecordingSeconds,
            double effectiveSpeakingSeconds,
            double longPauseSeconds,
            int longPauseCount,
            double silenceSeconds,
            int slowMax,
            int fastMin,
            double threshold,
            string guidance,
            string? errorMessage)
        {
            return new SpeechWpmMetricsDto
            {
                Status = status,
                MeasurementMode = mode,
                MeasurementLabel = GetMeasurementLabel(mode),
                IsAcousticMeasured = isAcoustic,
                Language = language,
                WordCount = wordCount,
                TotalRecordingSeconds = totalRecordingSeconds,
                EffectiveSpeakingSeconds = effectiveSpeakingSeconds,
                LongPauseSeconds = longPauseSeconds,
                LongPauseCount = longPauseCount,
                LeadingTrailingSilenceSeconds = silenceSeconds,
                LongPauseThresholdSeconds = threshold,
                Wpm = null,
                PaceCategory = "unavailable",
                PaceLabel = status == "stt_error" ? "Lỗi nhận dạng STT" : "Chưa đủ dữ liệu",
                SlowMaxWpm = slowMax,
                FastMinWpm = fastMin,
                PracticeGuidance = guidance,
                RuleSummary = BuildRuleSummary(threshold),
                Disclaimer = DefaultWpmDisclaimer,
                ErrorMessage = errorMessage
            };
        }

        private static (string Category, string Label, string Guidance) ClassifyPace(double wpm, int slowMax, int fastMin)
        {
            if (wpm < slowMax)
            {
                return ("slow", "Chậm", $"Gợi ý luyện tập: Nhịp nói hiện dưới {slowMax} WPM — bạn có thể rút ngắn các khoảng ngập ngừng giữa ý để câu trả lời liền mạch hơn.");
            }
            if (wpm > fastMin)
            {
                return ("fast", "Nhanh", $"Gợi ý luyện tập: Nhịp nói trên {fastMin} WPM — nên ngắt nhịp nhẹ ở các điểm nhấn kỹ thuật/số liệu để người nghe dễ theo dõi.");
            }
            return ("optimal", "Vừa", $"Gợi ý luyện tập: Nhịp nói nằm trong vùng gợi ý ({slowMax}–{fastMin} WPM), độ rõ ý tương đối cân bằng.");
        }

        private static string GetMeasurementLabel(string mode) => mode switch
        {
            "acoustic_vad" => "Đo âm học (Faster-Whisper VAD)",
            "estimated_client_vad" => "Ước lượng (Web Audio VAD)",
            "estimated_timer" => "Ước lượng (Đồng hồ thu âm)",
            "keyboard_only" => "Nhập bàn phím",
            _ => "Không có dữ liệu âm thanh"
        };

        private static string BuildRuleSummary(double threshold) =>
            $"Loại khoảng lặng đầu/cuối và các khoảng dừng dài >= {threshold:F1}s; chỉ tính thời lượng phát âm và nhịp nghỉ tự nhiên < {threshold:F1}s.";

        private static (int SlowMax, int FastMin) GetThresholds(string language, VoiceWpmOptions opts)
        {
            return language == "en"
                ? (opts.EnglishSlowMaxWpm, opts.EnglishFastMinWpm)
                : (opts.VietnameseSlowMaxWpm, opts.VietnameseFastMinWpm);
        }

        private static string NormalizeLang(string? language) =>
            string.Equals(language, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";

        private static double ClampSeconds(double v) =>
            double.IsFinite(v) && v >= 0 ? Math.Round(Math.Min(v, 3600.0), 2) : 0.0;

        private static VoiceWpmOptions SanitizeOptions(VoiceWpmOptions? raw)
        {
            var opts = new VoiceWpmOptions();
            if (raw == null) return opts;

            if (double.IsFinite(raw.LongPauseThresholdSeconds) && raw.LongPauseThresholdSeconds >= 0.5 && raw.LongPauseThresholdSeconds <= 5.0)
                opts.LongPauseThresholdSeconds = Math.Round(raw.LongPauseThresholdSeconds, 2);

            if (double.IsFinite(raw.MinSpeakingSeconds) && raw.MinSpeakingSeconds >= 0.5 && raw.MinSpeakingSeconds <= 15.0)
                opts.MinSpeakingSeconds = Math.Round(raw.MinSpeakingSeconds, 2);

            if (raw.MinWordCount >= 1 && raw.MinWordCount <= 50)
                opts.MinWordCount = raw.MinWordCount;

            if (raw.VietnameseSlowMaxWpm >= 50 && raw.VietnameseSlowMaxWpm <= 220)
                opts.VietnameseSlowMaxWpm = raw.VietnameseSlowMaxWpm;

            if (raw.VietnameseFastMinWpm >= opts.VietnameseSlowMaxWpm + 15 && raw.VietnameseFastMinWpm <= 320)
                opts.VietnameseFastMinWpm = raw.VietnameseFastMinWpm;

            if (raw.EnglishSlowMaxWpm >= 50 && raw.EnglishSlowMaxWpm <= 220)
                opts.EnglishSlowMaxWpm = raw.EnglishSlowMaxWpm;

            if (raw.EnglishFastMinWpm >= opts.EnglishSlowMaxWpm + 15 && raw.EnglishFastMinWpm <= 320)
                opts.EnglishFastMinWpm = raw.EnglishFastMinWpm;

            return opts;
        }
    }
}
