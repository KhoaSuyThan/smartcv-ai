using System.Collections.Generic;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;

namespace DoAnCS.Models.ViewModels
{
    /// <summary>
    /// Request khởi tạo một phiên phỏng vấn 2 vòng từ /Interview/Practice.
    /// </summary>
    public sealed class StartMultiRoundRequest
    {
        public int? ResumeId { get; set; }
        public int? JobId { get; set; }
        public string TargetMode { get; set; } = "cv";
        public string? TrackKey { get; set; }
        public byte? TargetLevel { get; set; }
        public int QuizCount { get; set; } = 10;
        public int CodeCount { get; set; } = 3;
        public int CaseCount { get; set; } = 2;
        public int StarCount { get; set; } = 3;
    }

    /// <summary>
    /// ViewModel cho trang bảng điều khiển phiên phỏng vấn 2 vòng (/Interview/Run/{id}).
    /// </summary>
    public sealed class InterviewRunDetailViewModel
    {
        public InterviewRun Run { get; set; } = new();
        public InterviewSession? QuizSession { get; set; }
        public InterviewSession? CodeSession { get; set; }
        public InterviewSession? CaseSession { get; set; }
        public InterviewSession? StarSession { get; set; }
        public List<string> WeakTopics { get; set; } = new();
        public EmotionSessionSummary? EmotionSummary { get; set; }
        public InterviewConfig AdminConfig { get; set; } = new();

        // SMARTCV-81: Phân bậc năng lực 3 cấp, ôn nhanh 30s & tài liệu gợi ý
        public string TrackKey { get; set; } = "dotnet";
        public string TrackLabel { get; set; } = string.Empty;
        public byte DifficultyLevel { get; set; } = 1;
        public string DifficultyLevelLabel { get; set; } = "Cơ bản";
        public LevelOutcomePayload? LevelOutcome { get; set; }
        public StudentTrackLevelDto? CurrentTrackLevel { get; set; }
        public List<WeakStudyNoteItem> WeakStudyNotes { get; set; } = new();
        public List<StudyResourceItem> StudyResources { get; set; } = new();

        // Thống kê mức độ tập trung tổng phiên (chỉ tham khảo tự luyện, không trừ điểm)
        public int FocusTrackedSessions { get; set; }
        public int TotalFsExits { get; set; }
        public int TotalTabSwitches { get; set; }
        public int TotalAwaySecs { get; set; }
        public int TotalElapsedSecs { get; set; }
    }
}
