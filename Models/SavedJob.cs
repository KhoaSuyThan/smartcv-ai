using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Lưu trữ danh sách việc làm yêu thích của người tìm việc
    /// </summary>
    public class SavedJob
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }

        [ForeignKey("UserId")]
        public virtual User User { get; set; } = null!;

        public int JobId { get; set; }

        [ForeignKey("JobId")]
        public virtual Job Job { get; set; } = null!;

        public DateTime SavedAt { get; set; } = DateTime.Now;
    }
}
