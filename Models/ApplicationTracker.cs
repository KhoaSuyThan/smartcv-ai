using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Lưu thẻ theo dõi tiến trình ứng tuyển của ứng viên trên bảng Kanban (SMARTCV-19).
    /// Tách biệt hoàn toàn khỏi Applications.Status để không ảnh hưởng trạng thái duyệt của nhà tuyển dụng.
    /// </summary>
    public class ApplicationTracker
    {
        [Key]
        public int TrackerID { get; set; }

        [Required]
        public int UserID { get; set; }

        [ForeignKey("UserID")]
        public virtual User User { get; set; } = null!;

        [Required]
        public int JobID { get; set; }

        [ForeignKey("JobID")]
        public virtual Job Job { get; set; } = null!;

        public int? ResumeID { get; set; }

        [ForeignKey("ResumeID")]
        public virtual Resume? Resume { get; set; }

        public int? ApplicationID { get; set; }

        [ForeignKey("ApplicationID")]
        public virtual Application? Application { get; set; }

        /// <summary>
        /// Trạng thái Kanban cá nhân: Interested | Applied | Interview | Offer | Closed
        /// </summary>
        [Required]
        [MaxLength(30)]
        public string KanbanStatus { get; set; } = "Interested";

        /// <summary>
        /// Trạng thái chính thức gần nhất từ Applications.Status đã được đồng bộ vào Kanban
        /// </summary>
        [MaxLength(50)]
        public string? LastSyncedOfficialStatus { get; set; }

        public int SortOrder { get; set; } = 0;

        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        public virtual ICollection<ApplicationStatusHistory> StatusHistories { get; set; } = new List<ApplicationStatusHistory>();
    }
}
