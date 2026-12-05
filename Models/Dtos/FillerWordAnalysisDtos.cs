using System.Collections.Generic;

namespace DoAnCS.Models.Dtos
{
    /// <summary>
    /// Đại diện cho một vị trí từ đệm / từ ngập ngừng được phát hiện trong transcript.
    /// </summary>
    public class FillerMatchDto
    {
        public int Start { get; set; }
        public int Length { get; set; }
        public string MatchedText { get; set; } = string.Empty;
        public string Canonical { get; set; } = string.Empty;
        public string Language { get; set; } = "vi"; // "vi" | "en"
        public bool IsSttDuplicate { get; set; }
        public bool IsAcousticHesitation { get; set; }
        public double? PauseBeforeSeconds { get; set; }
    }

    /// <summary>
    /// Thống kê tần suất xuất hiện của từng từ đệm chuẩn hóa.
    /// </summary>
    public class FillerFrequencyDto
    {
        public string Canonical { get; set; } = string.Empty;
        public string Language { get; set; } = "vi";
        public int Count { get; set; }
    }

    /// <summary>
    /// Kết quả phân tích từ ngập ngừng cho một đoạn transcript hoặc một câu trả lời.
    /// </summary>
    public class FillerAnalysisResultDto
    {
        public int TotalWords { get; set; }
        public int FillerCount { get; set; }
        public int RawMatchCount { get; set; }
        public int SttDuplicatesCollapsed { get; set; }
        public int AcousticHesitationCount { get; set; }
        public double FillerRatePercent { get; set; }
        public int VietnameseCount { get; set; }
        public int EnglishCount { get; set; }
        public string GuidanceLevel { get; set; } = "none"; // "none" | "low" | "moderate" | "high"
        public string GuidanceText { get; set; } = string.Empty;
        public string Disclaimer { get; set; } = string.Empty;
        public List<FillerFrequencyDto> TopFillers { get; set; } = new();
        public List<FillerMatchDto> Matches { get; set; } = new();
    }

    /// <summary>
    /// Số liệu từ ngập ngừng của từng câu trả lời trong phiên phỏng vấn.
    /// </summary>
    public class AnswerFillerBreakdownDto
    {
        public int MessageId { get; set; }
        public int QuestionIndex { get; set; }
        public string Content { get; set; } = string.Empty;
        public int TotalWords { get; set; }
        public int FillerCount { get; set; }
        public double FillerRatePercent { get; set; }
        public int SttDuplicatesCollapsed { get; set; }
        public List<FillerFrequencyDto> TopFillers { get; set; } = new();
    }

    /// <summary>
    /// Tổng hợp số liệu phân tích từ ngập ngừng trên toàn bộ phiên phỏng vấn.
    /// </summary>
    public class SessionFillerSummaryDto
    {
        public int TotalAnswers { get; set; }
        public int TotalWords { get; set; }
        public int TotalFillerCount { get; set; }
        public int RawMatchCount { get; set; }
        public int SttDuplicatesCollapsed { get; set; }
        public int AcousticHesitationCount { get; set; }
        public double FillerRatePercent { get; set; }
        public int VietnameseCount { get; set; }
        public int EnglishCount { get; set; }
        public string GuidanceLevel { get; set; } = "none";
        public string GuidanceText { get; set; } = string.Empty;
        public string Disclaimer { get; set; } = string.Empty;
        public List<FillerFrequencyDto> TopFillers { get; set; } = new();
        public List<AnswerFillerBreakdownDto> Answers { get; set; } = new();
    }

    /// <summary>
    /// Payload cập nhật transcript câu trả lời sau khi người dùng kiểm tra/sửa lỗi STT.
    /// </summary>
    public class UpdateTranscriptRequestDto
    {
        public int SessionId { get; set; }
        public int MessageId { get; set; }
        public string Transcript { get; set; } = string.Empty;
    }
}
