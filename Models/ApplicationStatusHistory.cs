using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Nhật ký chuyển đổi trạng thái của thẻ theo dõi ứng tuyển để kiểm tra lịch sử và hoàn tác (Undo/Rollback).
    /// </summary>
    public class ApplicationStatusHistory
    {
        [Key]
        public int HistoryID { get; set; }

        [Required]
        public int TrackerID { get; set; }

        [ForeignKey("TrackerID")]
        public virtual ApplicationTracker Tracker { get; set; } = null!;

        [Required]
        public int UserID { get; set; }

        [ForeignKey("UserID")]
        public virtual User User { get; set; } = null!;

        [MaxLength(30)]
        public string? FromStatus { get; set; }

        [Required]
        [MaxLength(30)]
        public string ToStatus { get; set; } = "Interested";

        /// <summary>
        /// Nguồn thay đổi: SystemSync | OfficialUpdate | KanbanDrag | KeyboardMove | DropdownMove | UndoRollback
        /// </summary>
        [Required]
        [MaxLength(30)]
        public string ChangeSource { get; set; } = "KanbanDrag";

        [MaxLength(500)]
        public string? Note { get; set; }

        public DateTime ChangedAt { get; set; } = DateTime.Now;
    }
}
