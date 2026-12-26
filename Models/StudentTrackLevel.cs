using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Bậc năng lực thích ứng 3 cấp độ (1 = Cơ bản | 2 = Khá | 3 = Giỏi) theo từng chuyên ngành IT của ứng viên (SMARTCV-81).
    /// </summary>
    [Table("StudentTrackLevels")]
    public class StudentTrackLevel
    {
        [Key]
        public long Id { get; set; }

        [Required]
        public int UserID { get; set; }

        [ForeignKey(nameof(UserID))]
        public User? User { get; set; }

        [Required]
        [MaxLength(40)]
        public string TrackKey { get; set; } = "dotnet";

        public byte CurrentLevel { get; set; } = 1; // 1 = Cơ bản | 2 = Khá | 3 = Giỏi
        public byte PassStreak { get; set; } = 0;
        public byte FailStreak { get; set; } = 0;
        public int TotalRuns { get; set; } = 0;
        public int BestScore { get; set; } = 0;
        public int? LastRunId { get; set; }

        [MaxLength(20)]
        public string? LastLevelChange { get; set; } // promoted | demoted | unchanged

        public DateTime? LastLevelChangeAt { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    public sealed class InterviewTrackOption
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string ShortDesc { get; set; } = string.Empty;
        public List<string> Tags { get; set; } = new();
    }

    public sealed class StudentTrackLevelDto
    {
        public string TrackKey { get; set; } = string.Empty;
        public string TrackLabel { get; set; } = string.Empty;
        public byte CurrentLevel { get; set; } = 1;
        public string LevelLabel { get; set; } = "Cơ bản";
        public byte PassStreak { get; set; }
        public byte FailStreak { get; set; }
        public int TotalRuns { get; set; }
        public int BestScore { get; set; }
        public string? LastLevelChange { get; set; }
    }

    public sealed class LevelOutcomePayload
    {
        public string TrackKey { get; set; } = string.Empty;
        public string TrackLabel { get; set; } = string.Empty;
        public byte PreviousLevel { get; set; } = 1;
        public byte NewLevel { get; set; } = 1;
        public byte TargetLevelUsed { get; set; } = 1;
        public byte PassStreak { get; set; }
        public byte FailStreak { get; set; }
        public string Action { get; set; } = "unchanged"; // promoted | demoted | unchanged | practice_lower
        public string Message { get; set; } = string.Empty;
    }

    public sealed class StudyResourceItem
    {
        public List<string> Keywords { get; set; } = new();
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
    }

    public sealed class StudyRoadmapDayItem
    {
        public int DayNumber { get; set; }
        public string Title { get; set; } = string.Empty;
        public string FocusTopic { get; set; } = string.Empty;
        public int EstimatedMinutes { get; set; } = 35;
        public List<string> Tasks { get; set; } = new();
        public string? ResourceTitle { get; set; }
        public string? ResourceUrl { get; set; }
    }

    public sealed class StudyRoadmapPayload
    {
        public string Source { get; set; } = "instant_curated"; // instant_curated | ai_personalized
        public string Provider { get; set; } = "curated_engine";
        public string Summary { get; set; } = string.Empty;
        public List<StudyRoadmapDayItem> Days { get; set; } = new();
    }

    /// <summary>
    /// Tổng hợp 1 lộ trình ôn tập 7 ngày duy nhất tự tiến hóa qua tất cả các Phiên 2 Vòng của ứng viên (SMARTCV-81).
    /// </summary>
    public sealed class UnifiedRoadmapSummaryDto
    {
        public int? LatestRunId { get; set; }
        public string TargetRole { get; set; } = string.Empty;
        public string TrackKey { get; set; } = "dotnet";
        public byte TargetLevel { get; set; } = 1;
        public string LevelLabel { get; set; } = "Cơ bản";
        public int TotalRunsAnalyzed { get; set; }
        public List<string> ActiveWeakTopics { get; set; } = new();
        public List<string> ResolvedTopics { get; set; } = new();
        public List<StudyResourceItem> Resources { get; set; } = new();
        public StudyRoadmapPayload Roadmap { get; set; } = new();
    }

    public sealed class WeakStudyNoteItem
    {
        public string Topic { get; set; } = string.Empty;
        public string QuestionSnippet { get; set; } = string.Empty;
        public string Explanation { get; set; } = string.Empty;
        public string? SourceName { get; set; }
        public string? SourceUrl { get; set; }
    }

    public sealed class StudentProgressPointDto
    {
        public string Label { get; set; } = string.Empty;
        public string DateLabel { get; set; } = string.Empty;
        public int Score { get; set; }
        public string Kind { get; set; } = "multi_round"; // multi_round | standalone
    }
}
