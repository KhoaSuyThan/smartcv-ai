using System.Collections.Generic;

namespace DoAnCS.Models.Dtos
{
    /// <summary>
    /// Cấu hình ngưỡng phân loại tốc độ nói (WPM) và quy tắc loại khoảng dừng dài (SMARTCV-24).
    /// </summary>
    public class VoiceWpmOptions
    {
        public double LongPauseThresholdSeconds { get; set; } = 1.5;
        public double MinSpeakingSeconds { get; set; } = 2.0;
        public int MinWordCount { get; set; } = 5;
        public int VietnameseSlowMaxWpm { get; set; } = 110;
        public int VietnameseFastMinWpm { get; set; } = 160;
        public int EnglishSlowMaxWpm { get; set; } = 115;
        public int EnglishFastMinWpm { get; set; } = 165;
    }

    /// <summary>
    /// Mốc thời gian cấp từng từ từ Faster-Whisper (word_timestamps=True) phục vụ Word-Level WPM & Acoustic Hesitation.
    /// </summary>
    public class SpeechWordTimingDto
    {
        public double Start { get; set; }
        public double End { get; set; }
        public string Word { get; set; } = string.Empty;
        public double Probability { get; set; } = 1.0;
    }

    /// <summary>
    /// Phân đoạn giọng nói có mốc thời gian từ VAD/Whisper (tính theo giây).
    /// </summary>
    public class SpeechTimingSegmentDto
    {
        public double Start { get; set; }
        public double End { get; set; }
        public string? Text { get; set; }
    }

    /// <summary>
    /// Kết quả đo tốc độ nói (WPM) cho một lượt trả lời phỏng vấn.
    /// </summary>
    public class SpeechWpmMetricsDto
    {
        public string Status { get; set; } = "ok"; // "ok" | "empty_transcript" | "insufficient_data" | "stt_error" | "keyboard_only"
        public string MeasurementMode { get; set; } = "acoustic_vad"; // "acoustic_vad" | "estimated_client_vad" | "estimated_timer" | "keyboard_only" | "none"
        public string MeasurementLabel { get; set; } = string.Empty;
        public bool IsAcousticMeasured { get; set; }
        public string Language { get; set; } = "vi";

        public int WordCount { get; set; }
        public double TotalRecordingSeconds { get; set; }
        public double EffectiveSpeakingSeconds { get; set; }
        public double LongPauseSeconds { get; set; }
        public int LongPauseCount { get; set; }
        public double LeadingTrailingSilenceSeconds { get; set; }
        public double LongPauseThresholdSeconds { get; set; } = 1.5;

        public double? Wpm { get; set; }
        public string PaceCategory { get; set; } = "unavailable"; // "slow" | "optimal" | "fast" | "unavailable"
        public string PaceLabel { get; set; } = "Chưa đủ dữ liệu";
        public int SlowMaxWpm { get; set; } = 110;
        public int FastMinWpm { get; set; } = 160;

        public string PracticeGuidance { get; set; } = string.Empty;
        public string RuleSummary { get; set; } = string.Empty;
        public string Disclaimer { get; set; } = string.Empty;
        public string? ErrorMessage { get; set; }

        // Mở rộng nâng cao (SMARTCV-24 v2 — lưu trong SpeechMetricsJson, không đổi schema DB)
        public bool WordLevelAligned { get; set; }
        public int IntraSentenceLongPauseCount { get; set; }
        public double? PacingStabilityScore { get; set; }
        public string PacingStabilityLabel { get; set; } = string.Empty;
        public string DetectedLanguageMix { get; set; } = "vi"; // "vi" | "en" | "vi-en"
        public double EnglishWordRatioPercent { get; set; }

        // Chỉ số phong thái & biểu cảm đa phương thức (SMARTCV-83 — nhúng trong SpeechMetricsJson, 0 sửa DB)
        public EmotionMetricsPayload? EmotionMetrics { get; set; }
    }

    /// <summary>
    /// Chi tiết WPM của từng câu trả lời trong phiên phỏng vấn.
    /// </summary>
    public class AnswerWpmBreakdownDto
    {
        public int MessageId { get; set; }
        public int QuestionIndex { get; set; }
        public SpeechWpmMetricsDto Metrics { get; set; } = new();
    }

    /// <summary>
    /// Tổng hợp chỉ số tốc độ nói (WPM) toàn phiên phỏng vấn.
    /// </summary>
    public class SessionWpmSummaryDto
    {
        public int TotalVoiceAnswers { get; set; }
        public int AcousticAnswersCount { get; set; }
        public int EstimatedAnswersCount { get; set; }
        public int TotalWordsMeasured { get; set; }
        public double TotalEffectiveSpeakingSeconds { get; set; }
        public double TotalLongPauseSeconds { get; set; }
        public int TotalLongPauseCount { get; set; }
        public double LongPauseThresholdSeconds { get; set; } = 1.5;

        public double? AverageWpm { get; set; }
        public string PaceCategory { get; set; } = "unavailable";
        public string PaceLabel { get; set; } = "Chưa có dữ liệu giọng nói";
        public string PracticeGuidance { get; set; } = string.Empty;
        public string RuleSummary { get; set; } = string.Empty;
        public string Disclaimer { get; set; } = string.Empty;
        public List<AnswerWpmBreakdownDto> Answers { get; set; } = new();
    }
}
