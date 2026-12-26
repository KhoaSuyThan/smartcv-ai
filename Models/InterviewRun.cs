using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Phiên luyện phỏng vấn 2 vòng (gom Vòng 1 OA: Trắc nghiệm + Code & Săn lỗi;
    /// Vòng 2 Thực chiến: Tình huống IT + Tự luận AI 1-1 STAR).
    /// Ánh xạ từ bảng scv_interview_runs của hutech-it-open-day.
    /// </summary>
    [Table("InterviewRuns")]
    public class InterviewRun
    {
        public const string StatusInProgress = "in_progress";
        public const string StatusPassed = "passed";
        public const string StatusFailed = "failed";

        [Key]
        public int Id { get; set; }

        [Required]
        public int UserID { get; set; }

        [ForeignKey(nameof(UserID))]
        public User? User { get; set; }

        public int? ResumeID { get; set; }
        public int? JobID { get; set; }

        [MaxLength(200)]
        public string SourceCvLabel { get; set; } = string.Empty;

        [MaxLength(200)]
        public string TargetRole { get; set; } = string.Empty;

        public int CurrentRound { get; set; } = 1;

        [MaxLength(25)]
        public string Status { get; set; } = StatusInProgress;

        public int RetriesUsed { get; set; } = 0;
        public int MaxRetries { get; set; } = 1;
        public int PassThreshold { get; set; } = 70;

        public int? Round1Score { get; set; }
        public int? Round2Score { get; set; }
        public int? FinalScore { get; set; }

        public string? WeakTopicsJson { get; set; }
        public string? EmotionSummaryJson { get; set; }

        // SMARTCV-81: Bậc năng lực thích ứng 3 cấp & kết quả chuyển bậc sau khi hoàn tất phiên
        [MaxLength(40)]
        public string? TargetTrackKey { get; set; }
        public byte DifficultyLevel { get; set; } = 1; // 1 = Cơ bản | 2 = Khá | 3 = Giỏi
        public string? LevelOutcomeJson { get; set; }

        public DateTime StartedAt { get; set; } = DateTime.Now;
        public DateTime? CompletedAt { get; set; }
    }
}
