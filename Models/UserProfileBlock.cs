using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Lưu trữ các khối thông tin cá nhân tái sử dụng trong Kho cá nhân (Profile Vault - SMARTCV-72).
    /// Hỗ trợ 7 nhóm nội dung CV, tối đa 3 ảnh đại diện ưu tiên ('avatar') và 4 liên kết IT ('contact_links').
    /// </summary>
    [Table("UserProfileBlocks")]
    public class UserProfileBlock
    {
        [Key]
        public int Id { get; set; }

        public int UserID { get; set; }

        [Required]
        [MaxLength(32)]
        public string Category { get; set; } = string.Empty;

        [Required]
        [MaxLength(180)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(180)]
        public string? Organization { get; set; }

        [MaxLength(80)]
        public string? TimeRange { get; set; }

        public string? DescriptionHtml { get; set; }

        /// <summary>
        /// JSON mở rộng: chứa roleTags (cho 7 nhóm nội dung), fileName/mimeType (cho avatar),
        /// hoặc { github, portfolio, linkedin, address } (cho contact_links).
        /// </summary>
        public string? ContentJson { get; set; }

        public bool IsDefault { get; set; } = false;

        public int DisplayOrder { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey(nameof(UserID))]
        public virtual User? User { get; set; }
    }
}
