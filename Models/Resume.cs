namespace DoAnCS.Models
{
    public class Resume
    {
        public int ResumeID { get; set; }
        public int UserID { get; set; }
        public int? TemplateID { get; set; }
        public string Title { get; set; }
        
        // Các trường thông tin cá nhân mới
        public string? FullName { get; set; }
        public string? JobTitle { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public DateTime? BirthDate { get; set; }
        public string? AvatarUrl { get; set; }
        
        public string? Summary { get; set; }
        public string? ThemeColor { get; set; }
        public bool IsDraft { get; set; } = true;
        public int Version { get; set; } = 1;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        // Trường lưu trữ upload file PDF thay vì tạo bằng Builder
        public string? FileUploadUrl { get; set; }

        // Các trường tính năng kết nối & chia sẻ (Job Search Ecosystem)
        public bool IsPublic { get; set; } = false;
        public string? Slug { get; set; }
        public int ViewCount { get; set; } = 0;

        // Trường lưu trữ toàn bộ cấu trúc CV định dạng JSON từ Vue Builder
        public string? JsonContent { get; set; }

        // SMARTCV-7: Quản lý phiên bản CV theo vị trí ứng tuyển & nhà tuyển dụng
        public int? ParentResumeID { get; set; }
        public int? TargetJobID { get; set; }
        public string? TargetCompanyName { get; set; }

        public virtual User User { get; set; } 
        public virtual Template Template { get; set; }
        public virtual Resume? ParentResume { get; set; }
        public virtual ICollection<Resume> ChildVersions { get; set; } = new List<Resume>();
        public virtual Job? TargetJob { get; set; }
        public virtual ICollection<ResumeSection> ResumeSections { get; set; } = new List<ResumeSection>();

    }
}