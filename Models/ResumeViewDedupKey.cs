using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Khóa băm ẩn danh ngắn hạn theo ngày (HMAC-SHA256 + Daily Salt) dùng xác định Unique View và chống spam.
    /// Tuyệt đối không lưu IP thô hay định danh xuyên ngày; tự động xóa sau 48 giờ.
    /// </summary>
    public class ResumeViewDedupKey
    {
        [Key]
        public long DedupID { get; set; }

        [Required]
        public int ResumeID { get; set; }

        [Required]
        [Column(TypeName = "date")]
        public DateTime ViewDateUtc { get; set; }

        [Required]
        [MaxLength(64)]
        public string VisitorHash { get; set; } = string.Empty;

        public DateTime LastHitUtc { get; set; } = DateTime.UtcNow;

        [ForeignKey(nameof(ResumeID))]
        public virtual Resume Resume { get; set; } = null!;
    }
}
