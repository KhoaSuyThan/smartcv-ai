using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DoAnCS.Models
{
    /// <summary>
    /// Dữ liệu thống kê mức độ tập trung trong phiên tự luyện (chỉ tham khảo, tuyệt đối không trừ điểm / không khóa bài).
    /// </summary>
    public class FocusTelemetryPayload
    {
        [JsonPropertyName("fullscreenExitCount")]
        public int FullscreenExitCount { get; set; }

        [JsonPropertyName("tabSwitchCount")]
        public int TabSwitchCount { get; set; }

        [JsonPropertyName("windowBlurCount")]
        public int WindowBlurCount { get; set; }

        [JsonPropertyName("totalAwaySeconds")]
        public int TotalAwaySeconds { get; set; }

        [JsonPropertyName("actualDurationSeconds")]
        public int ActualDurationSeconds { get; set; }

        [JsonPropertyName("enteredFullscreen")]
        public bool EnteredFullscreen { get; set; }

        [JsonPropertyName("startedAtIso")]
        public string? StartedAtIso { get; set; }

        [JsonPropertyName("endedAtIso")]
        public string? EndedAtIso { get; set; }

        [JsonIgnore]
        public int TotalAwaySwitchCount => TabSwitchCount + WindowBlurCount;

        [JsonIgnore]
        public int TotalDistractionCount => FullscreenExitCount + TabSwitchCount + WindowBlurCount;

        [JsonIgnore]
        public string ActualDurationFormatted
        {
            get
            {
                int sec = Math.Max(0, ActualDurationSeconds);
                int hours = sec / 3600;
                int mins = (sec % 3600) / 60;
                int remSecs = sec % 60;
                return hours > 0
                    ? $"{hours:D2}:{mins:D2}:{remSecs:D2}"
                    : $"{mins:D2}:{remSecs:D2}";
            }
        }

        [JsonIgnore]
        public string TotalAwayFormatted
        {
            get
            {
                int sec = Math.Max(0, TotalAwaySeconds);
                if (sec < 60) return $"{sec}s";
                int mins = sec / 60;
                int remSecs = sec % 60;
                return $"{mins}p {remSecs:D2}s";
            }
        }

        [JsonIgnore]
        public string FocusLevelLabel => TotalDistractionCount switch
        {
            0 => "Tập trung cao",
            <= 2 => "Khá tập trung",
            _ => "Phân tâm nhẹ"
        };

        [JsonIgnore]
        public string FocusBadgeClass => TotalDistractionCount switch
        {
            0 => "bg-success-subtle text-success border-success-subtle",
            <= 2 => "bg-warning-subtle text-warning-emphasis border-warning-subtle",
            _ => "bg-info-subtle text-info-emphasis border-info-subtle"
        };
    }

    public record SessionTimingInfo(int TimeLimitSeconds, DateTime? StartedAt, DateTime? DeadlineAt, bool IsStarted);

    /// <summary>
    /// Helper quản lý mốc chốt giờ 1 lần và đóng/mở JSON FocusTelemetry trong cột AiEvaluation (0 thay đổi schema DB).
    /// </summary>
    public static class InterviewFocusHelper
    {
        public const string FocusMarkerStart = "\n<!--SCV_FOCUS:";
        public const string FocusMarkerEnd = "-->";

        private static readonly JsonSerializerOptions CamelJsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        public static SessionTimingInfo ParseTimingMetadata(string? aiEvaluation, int defaultTimeLimitSeconds)
        {
            int fallbackLimit = Math.Max(60, defaultTimeLimitSeconds);
            int timeLimit = 0;
            DateTime? startedAt = null;
            DateTime? deadlineAt = null;

            if (!string.IsNullOrWhiteSpace(aiEvaluation))
            {
                var segments = aiEvaluation.Split('|');
                foreach (var seg in segments)
                {
                    if (seg.StartsWith("TimeLimit:", StringComparison.OrdinalIgnoreCase))
                    {
                        string raw = seg.Substring("TimeLimit:".Length).Trim();
                        if (int.TryParse(raw, out int parsedLimit) && parsedLimit > 0)
                        {
                            timeLimit = parsedLimit;
                        }
                    }
                    else if (seg.StartsWith("StartedAt:", StringComparison.OrdinalIgnoreCase))
                    {
                        string raw = seg.Substring("StartedAt:".Length).Trim();
                        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime parsedStart))
                        {
                            startedAt = parsedStart;
                        }
                    }
                    else if (seg.StartsWith("Deadline:", StringComparison.OrdinalIgnoreCase))
                    {
                        string raw = seg.Substring("Deadline:".Length).Trim();
                        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime parsedDeadline))
                        {
                            deadlineAt = parsedDeadline;
                        }
                    }
                }
            }

            int effectiveLimit = timeLimit > 0 ? timeLimit : fallbackLimit;
            bool isStarted = deadlineAt.HasValue || startedAt.HasValue;
            return new SessionTimingInfo(effectiveLimit, startedAt, deadlineAt, isStarted);
        }

        /// <summary>
        /// Chốt StartedAt và DeadlineAt đúng 1 lần phía server. Nếu đã bắt đầu trước đó thì tuyệt đối không ghi đè để chống F5 cộng thêm giờ.
        /// </summary>
        public static (bool AlreadyStarted, DateTime StartedAt, DateTime DeadlineAt, int TimeLimitSeconds, int RemainingSeconds)
            EnsureStartedOnce(InterviewSession session, int defaultTimeLimitSeconds, DateTime? nowOverride = null)
        {
            DateTime now = nowOverride ?? DateTime.Now;
            var timing = ParseTimingMetadata(session.AiEvaluation, defaultTimeLimitSeconds);

            if (timing.IsStarted && timing.DeadlineAt.HasValue)
            {
                DateTime existingStart = timing.StartedAt ?? timing.DeadlineAt.Value.AddSeconds(-timing.TimeLimitSeconds);
                int remaining = Math.Max(0, (int)Math.Ceiling((timing.DeadlineAt.Value - now).TotalSeconds));
                return (true, existingStart, timing.DeadlineAt.Value, timing.TimeLimitSeconds, remaining);
            }

            DateTime startedAt = now;
            DateTime deadlineAt = now.AddSeconds(timing.TimeLimitSeconds);

            var segments = new List<string>();
            bool hasTimeLimitSegment = false;
            if (!string.IsNullOrWhiteSpace(session.AiEvaluation))
            {
                foreach (var seg in session.AiEvaluation.Split('|'))
                {
                    if (string.IsNullOrEmpty(seg)) continue;
                    if (seg.StartsWith("StartedAt:", StringComparison.OrdinalIgnoreCase) ||
                        seg.StartsWith("Deadline:", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (seg.StartsWith("TimeLimit:", StringComparison.OrdinalIgnoreCase))
                    {
                        hasTimeLimitSegment = true;
                    }
                    segments.Add(seg);
                }
            }

            if (!hasTimeLimitSegment)
            {
                segments.Add($"TimeLimit:{timing.TimeLimitSeconds}");
            }

            segments.Add($"StartedAt:{startedAt:O}");
            segments.Add($"Deadline:{deadlineAt:O}");
            session.AiEvaluation = string.Join("|", segments);

            return (false, startedAt, deadlineAt, timing.TimeLimitSeconds, timing.TimeLimitSeconds);
        }

        public static FocusTelemetryPayload? TryDeserialize(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return JsonSerializer.Deserialize<FocusTelemetryPayload>(json, CamelJsonOptions);
            }
            catch
            {
                return null;
            }
        }

        public static FocusTelemetryPayload? SanitizeTelemetry(
            FocusTelemetryPayload? raw,
            DateTime? startedAt,
            DateTime? completedAt,
            int timeLimitSeconds = 0)
        {
            if (raw == null && !startedAt.HasValue) return null;

            int actualDuration = 0;
            if (startedAt.HasValue && completedAt.HasValue && completedAt.Value >= startedAt.Value)
            {
                actualDuration = Math.Clamp((int)Math.Round((completedAt.Value - startedAt.Value).TotalSeconds), 0, 86400);
            }
            else if (raw != null)
            {
                actualDuration = Math.Clamp(raw.ActualDurationSeconds, 0, 86400);
            }

            if (actualDuration == 0 && raw != null && raw.ActualDurationSeconds > 0)
            {
                actualDuration = Math.Clamp(raw.ActualDurationSeconds, 0, 86400);
            }

            string? startIso = !string.IsNullOrWhiteSpace(raw?.StartedAtIso)
                ? raw!.StartedAtIso
                : (startedAt.HasValue ? startedAt.Value.ToString("O") : null);
            string? endIso = !string.IsNullOrWhiteSpace(raw?.EndedAtIso)
                ? raw!.EndedAtIso
                : (completedAt.HasValue ? completedAt.Value.ToString("O") : null);

            return new FocusTelemetryPayload
            {
                FullscreenExitCount = Math.Clamp(raw?.FullscreenExitCount ?? 0, 0, 999),
                TabSwitchCount = Math.Clamp(raw?.TabSwitchCount ?? 0, 0, 999),
                WindowBlurCount = Math.Clamp(raw?.WindowBlurCount ?? 0, 0, 999),
                TotalAwaySeconds = Math.Clamp(raw?.TotalAwaySeconds ?? 0, 0, 86400),
                ActualDurationSeconds = actualDuration,
                EnteredFullscreen = raw?.EnteredFullscreen ?? false,
                StartedAtIso = startIso,
                EndedAtIso = endIso
            };
        }

        public static string EmbedTelemetry(string? cleanEvaluation, FocusTelemetryPayload? telemetry)
        {
            string baseText = ExtractTelemetry(cleanEvaluation).CleanEvaluation;
            if (telemetry == null) return baseText;

            string json = JsonSerializer.Serialize(telemetry, CamelJsonOptions);
            return string.IsNullOrEmpty(baseText)
                ? $"{FocusMarkerStart.TrimStart('\n')}{json}{FocusMarkerEnd}"
                : $"{baseText}{FocusMarkerStart}{json}{FocusMarkerEnd}";
        }

        public static (string CleanEvaluation, FocusTelemetryPayload? Telemetry) ExtractTelemetry(string? rawAiEvaluation)
        {
            if (string.IsNullOrEmpty(rawAiEvaluation))
            {
                return (string.Empty, null);
            }

            const string token = "<!--SCV_FOCUS:";
            int startIdx = rawAiEvaluation.IndexOf(token, StringComparison.Ordinal);
            if (startIdx < 0)
            {
                return (rawAiEvaluation, null);
            }

            int jsonStart = startIdx + token.Length;
            int endIdx = rawAiEvaluation.IndexOf(FocusMarkerEnd, jsonStart, StringComparison.Ordinal);
            if (endIdx < 0)
            {
                return (rawAiEvaluation, null);
            }

            string json = rawAiEvaluation.Substring(jsonStart, endIdx - jsonStart).Trim();
            string cleanBefore = rawAiEvaluation.Substring(0, startIdx).TrimEnd('\r', '\n');
            string cleanAfter = rawAiEvaluation.Substring(endIdx + FocusMarkerEnd.Length).TrimStart('\r', '\n');
            string combined = string.IsNullOrEmpty(cleanAfter)
                ? cleanBefore
                : (string.IsNullOrEmpty(cleanBefore) ? cleanAfter : $"{cleanBefore}\n{cleanAfter}");

            var telemetry = TryDeserialize(json);
            return (combined, telemetry);
        }
    }
}
