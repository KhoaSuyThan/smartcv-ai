using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Lịch phỏng vấn và cấu hình nhắc hẹn cá nhân của ứng viên (SMARTCV-21).
    /// Đồng bộ tự động từ InterviewSchedules của nhà tuyển dụng hoặc do ứng viên tự tạo nhiều vòng.
    /// </summary>
    public class CandidateInterviewEvent
    {
        [Key]
        public int EventID { get; set; }

        [Required]
        public int UserID { get; set; }

        [ForeignKey("UserID")]
        public virtual User User { get; set; } = null!;

        public int? TrackerID { get; set; }

        [ForeignKey("TrackerID")]
        public virtual ApplicationTracker? Tracker { get; set; }

        [MaxLength(200)]
        public string? CustomJobTitle { get; set; }

        [MaxLength(200)]
        public string? CustomCompanyName { get; set; }

        public int? SourceScheduleID { get; set; }

        [ForeignKey("SourceScheduleID")]
        public virtual InterviewSchedule? SourceSchedule { get; set; }

        /// <summary>
        /// Nguồn tạo lịch: Personal | Recruiter
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string SourceType { get; set; } = "Personal";

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public int RoundNumber { get; set; } = 1;

        [Required]
        public DateTime ScheduledAtUtc { get; set; }

        public int DurationMinutes { get; set; } = 60;

        [Required]
        [MaxLength(100)]
        public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";

        /// <summary>
        /// Hình thức: Online | Offline | Phone
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string LocationType { get; set; } = "Online";

        [MaxLength(500)]
        public string? Location { get; set; }

        [MaxLength(30)]
        public string? ContactPhone { get; set; }

        [MaxLength(150)]
        public string? InterviewerName { get; set; }

        public string? PreparationNotes { get; set; }

        /// <summary>
        /// Trạng thái buổi phỏng vấn: Scheduled | Completed | Cancelled
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string Status { get; set; } = "Scheduled";

        public bool ReminderEnabled { get; set; } = true;

        /// <summary>
        /// Mốc nhắc trước tính bằng phút (mặc định 1440 = 1 ngày; hỗ trợ 60, 1440, 4320, 10080 hoặc tùy chọn)
        /// </summary>
        public int ReminderMinutesBefore { get; set; } = 1440;

        public DateTime? ReminderSentAtUtc { get; set; }

        /// <summary>
        /// Kênh nhắc ngoài ứng dụng: None | Email (chỉ bật khi có consent và cấu hình SMTP)
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string ExternalReminderChannel { get; set; } = "None";

        public bool ExternalReminderConsent { get; set; } = false;

        public DateTime? ExternalConsentAtUtc { get; set; }

        public DateTime? ExternalReminderSentAtUtc { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public virtual ICollection<RecruitmentNote> LinkedNotes { get; set; } = new List<RecruitmentNote>();
    }
}
