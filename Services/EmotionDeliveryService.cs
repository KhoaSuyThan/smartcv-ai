using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;

namespace DoAnCS.Services
{
    public interface IEmotionDeliveryService
    {
        EmotionMetricsPayload? SanitizeClientMetrics(
            string? rawJson,
            int questionIndex,
            SpeechWpmMetricsDto? normalizedSpeech,
            int? fillerCount);

        string? MergeIntoSpeechMetricsJson(
            string? existingSpeechMetricsJson,
            EmotionMetricsPayload? emotion,
            string transcript);

        EmotionSessionSummary BuildSessionSummary(IEnumerable<InterviewMessage>? messages);
    }

    /// <summary>
    /// Chuẩn hóa, nhúng và tổng hợp chỉ số phong thái đa phương thức (FACS 52 chiều + Giọng nói)
    /// trực tiếp trong cột InterviewMessages.SpeechMetricsJson sẵn có (0 thay đổi schema DB).
    /// </summary>
    public class EmotionDeliveryService : IEmotionDeliveryService
    {
        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        public EmotionMetricsPayload? SanitizeClientMetrics(
            string? rawJson,
            int questionIndex,
            SpeechWpmMetricsDto? normalizedSpeech,
            int? fillerCount)
        {
            if (string.IsNullOrWhiteSpace(rawJson)) return null;

            EmotionMetricsPayload? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<EmotionMetricsPayload>(rawJson, JsonOpts);
            }
            catch
            {
                return null;
            }

            if (parsed == null || parsed.TotalSamples <= 0) return null;

            int? verifiedWpm = normalizedSpeech != null && normalizedSpeech.Status == "ok" && normalizedSpeech.Wpm.HasValue && normalizedSpeech.Wpm.Value > 0
                ? (int)Math.Round(normalizedSpeech.Wpm.Value)
                : (parsed.Wpm.HasValue && parsed.Wpm.Value > 0 ? Math.Clamp(parsed.Wpm.Value, 20, 400) : null);

            int? verifiedFillers = fillerCount.HasValue
                ? Math.Clamp(fillerCount.Value, 0, 200)
                : (parsed.FillerCount.HasValue ? Math.Clamp(parsed.FillerCount.Value, 0, 200) : null);

            bool hasVoice = parsed.VoiceIncluded || verifiedWpm.HasValue;

            return new EmotionMetricsPayload
            {
                QuestionIndex = Math.Max(1, questionIndex),
                EyeContactPct = Math.Clamp(parsed.EyeContactPct, 0, 100),
                ConfidenceScore = Math.Clamp(parsed.ConfidenceScore, 0, 100),
                PositivityScore = Math.Clamp(parsed.PositivityScore, 0, 100),
                FramingPct = Math.Clamp(parsed.FramingPct, 0, 100),
                DeliveryScore = Math.Clamp(parsed.DeliveryScore, 0, 100),
                FaceVisiblePct = Math.Clamp(parsed.FaceVisiblePct > 0 ? parsed.FaceVisiblePct : 100, 0, 100),
                ReadingCuePct = Math.Clamp(parsed.ReadingCuePct, 0, 100),
                SpeakingSamples = Math.Clamp(parsed.SpeakingSamples, 0, 1000),
                TotalSamples = Math.Clamp(parsed.TotalSamples, 1, 1000),
                VoiceIncluded = hasVoice,
                Wpm = verifiedWpm,
                FillerCount = verifiedFillers,
                DominantLabel = SanitizeLabel(parsed.DominantLabel, "Ổn định & Tập trung", 120),
                CoachingHint = string.IsNullOrWhiteSpace(parsed.CoachingHint)
                    ? null
                    : SanitizeLabel(parsed.CoachingHint, string.Empty, 320)
            };
        }

        public string? MergeIntoSpeechMetricsJson(
            string? existingSpeechMetricsJson,
            EmotionMetricsPayload? emotion,
            string transcript)
        {
            if (emotion == null) return existingSpeechMetricsJson;

            SpeechWpmMetricsDto? dto = null;
            if (!string.IsNullOrWhiteSpace(existingSpeechMetricsJson))
            {
                try
                {
                    dto = JsonSerializer.Deserialize<SpeechWpmMetricsDto>(existingSpeechMetricsJson, JsonOpts);
                }
                catch
                {
                    dto = null;
                }
            }

            if (dto == null)
            {
                // Khi người dùng chỉ gõ bàn phím (không bật Micro), lưu emotion trong container keyboard_only
                dto = new SpeechWpmMetricsDto
                {
                    Status = "keyboard_only",
                    MeasurementMode = "keyboard_only",
                    MeasurementLabel = "Nhập bằng bàn phím (có Webcam tự luyện)",
                    IsAcousticMeasured = false,
                    WordCount = string.IsNullOrWhiteSpace(transcript)
                        ? 0
                        : transcript.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length
                };
            }

            dto.EmotionMetrics = emotion;
            return JsonSerializer.Serialize(dto, JsonOpts);
        }

        public EmotionSessionSummary BuildSessionSummary(IEnumerable<InterviewMessage>? messages)
        {
            if (messages == null) return new EmotionSessionSummary();

            var candidateMsgs = messages
                .Where(m => string.Equals(m.Role, "candidate", StringComparison.OrdinalIgnoreCase))
                .OrderBy(m => m.CreatedAt)
                .ToList();

            var entries = new List<EmotionMetricsPayload>();
            int qIdx = 0;

            foreach (var msg in candidateMsgs)
            {
                qIdx++;
                if (string.IsNullOrWhiteSpace(msg.SpeechMetricsJson)) continue;
                try
                {
                    var dto = JsonSerializer.Deserialize<SpeechWpmMetricsDto>(msg.SpeechMetricsJson, JsonOpts);
                    var em = dto?.EmotionMetrics;
                    if (em == null || em.TotalSamples <= 0) continue;

                    // Đảm bảo QuestionIndex tuần tự theo phiên khi tổng hợp timeline
                    em.QuestionIndex = qIdx;
                    if (!em.Wpm.HasValue && dto?.Status == "ok" && dto.Wpm.HasValue && dto.Wpm.Value > 0)
                    {
                        em.Wpm = (int)Math.Round(dto.Wpm.Value);
                        em.VoiceIncluded = true;
                    }
                    entries.Add(em);
                }
                catch
                {
                    // Bỏ qua JSON hỏng của từng câu lẻ để không ảnh hưởng toàn bộ báo cáo
                }
            }

            return EmotionSessionSummary.Build(entries);
        }

        private static string SanitizeLabel(string? raw, string fallback, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            string cleaned = raw.Trim();
            // Bảo đảm tuân thủ nguyên tắc tự luyện: không gắn nhãn gian lận
            if (cleaned.Contains("gian lận", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = "Cần tập trung hơn vào camera";
            }
            return cleaned.Length > maxLen ? cleaned[..maxLen] : cleaned;
        }
    }
}
