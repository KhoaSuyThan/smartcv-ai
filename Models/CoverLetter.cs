using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DoAnCS.Models
{
    /// <summary>
    /// Thực thể quản lý Thư xin việc (Cover Letter) được sinh bởi AI hoặc do ứng viên tự biên soạn
    /// </summary>
    public class CoverLetter
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public int UserId { get; set; }

        public int? ResumeId { get; set; }

        public int? JobId { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? TargetJobTitle { get; set; }

        [MaxLength(200)]
        public string? CompanyName { get; set; }

        public string? JobDescription { get; set; }

        [Required]
        [MaxLength(50)]
        public string Tone { get; set; } = "Professional";

        [Required]
        public string Content { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        // Navigation Properties
        [ForeignKey("UserId")]
        public virtual User User { get; set; } = null!;

        [ForeignKey("ResumeId")]
        public virtual Resume? Resume { get; set; }

        [ForeignKey("JobId")]
        public virtual Job? Job { get; set; }
    }
}
