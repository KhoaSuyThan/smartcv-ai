using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Lưu cấu hình luật chuyển trạng thái bảng Kanban của từng người dùng (Flexible | Strict | Custom).
    /// </summary>
    public class UserKanbanConfig
    {
        [Key]
        public int ConfigID { get; set; }

        [Required]
        public int UserID { get; set; }

        [ForeignKey("UserID")]
        public virtual User User { get; set; } = null!;

        /// <summary>
        /// Chế độ chuyển cột: Flexible | Strict | Custom
        /// </summary>
        [Required]
        [MaxLength(30)]
        public string TransitionMode { get; set; } = "Flexible";

        /// <summary>
        /// Ma trận JSON ánh xạ trạng thái nguồn -> danh sách trạng thái đích được phép
        /// </summary>
        [Required]
        public string AllowedTransitionsJson { get; set; } = "{}";

        public bool RequireConfirmOnClosed { get; set; } = true;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
