using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Bảng lưu riêng cấu trúc thiết kế đồ họa A4 (1-1 với Resumes).
    /// Giúp tách phần dữ liệu tọa độ/trang nặng ra khỏi bảng Resumes chính.
    /// </summary>
    [Table("ResumeCanvasDocuments")]
    public class ResumeCanvasDocument
    {
        [Key]
        [ForeignKey(nameof(Resume))]
        public int ResumeID { get; set; }

        public int SchemaVersion { get; set; } = 1;

        /// <summary>
        /// Cấu hình Theme hiện tại của CV (font, màu chủ đạo, khổ giấy)
        /// </summary>
        public string? ThemeConfigJson { get; set; }

        /// <summary>
        /// Toàn bộ cấu trúc designDocument (pageSize, pages, elements)
        /// </summary>
        [Required]
        public string PagesJson { get; set; } = "{}";

        /// <summary>
        /// Danh sách các mục dữ liệu chưa đặt lên trang (nếu có)
        /// </summary>
        public string? UnplacedItemsJson { get; set; }

        public int PageCount { get; set; } = 1;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public virtual Resume Resume { get; set; } = null!;
    }
}
