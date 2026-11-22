using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Bảng quản lý tệp hình ảnh tải lên trong trình thiết kế Canvas Studio.
    /// Hỗ trợ kiểm soát dung lượng và tự động dọn tệp vật lý khi xóa CV.
    /// </summary>
    [Table("ResumeCanvasAssets")]
    public class ResumeCanvasAsset
    {
        [Key]
        public int AssetId { get; set; }

        public int ResumeID { get; set; }

        public int UserID { get; set; }

        [Required]
        [StringLength(255)]
        public string OriginalFileName { get; set; } = string.Empty;

        [Required]
        [StringLength(255)]
        public string StoredFileName { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string RelativePath { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string MimeType { get; set; } = "image/png";

        public long FileSizeBytes { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public virtual Resume Resume { get; set; } = null!;

        public virtual User User { get; set; } = null!;
    }
}
