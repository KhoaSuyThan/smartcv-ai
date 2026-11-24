using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Ghi chú tuyển dụng có cấu trúc và riêng tư của ứng viên theo từng tin/vòng phỏng vấn (SMARTCV-21).
    /// </summary>
    public class RecruitmentNote
    {
        [Key]
        public int NoteID { get; set; }

        [Required]
        public int UserID { get; set; }

        [ForeignKey("UserID")]
        public virtual User User { get; set; } = null!;

        [Required]
        public int TrackerID { get; set; }

        [ForeignKey("TrackerID")]
        public virtual ApplicationTracker Tracker { get; set; } = null!;

        public int? EventID { get; set; }

        [ForeignKey("EventID")]
        public virtual CandidateInterviewEvent? InterviewEvent { get; set; }

        /// <summary>
        /// Phân loại ghi chú: General | Preparation | Questions | Feedback | Salary
        /// </summary>
        [Required]
        [MaxLength(30)]
        public string Category { get; set; } = "General";

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Content { get; set; } = string.Empty;

        public bool IsPinned { get; set; } = false;

        public bool IsPrivate { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
