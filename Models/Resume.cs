namespace DoAnCS.Models
{
    public class Resume
    {
        public int ResumeID { get; set; }
        public int UserID { get; set; }
        public int? TemplateID { get; set; }
        public string Title { get; set; } = string.Empty;
        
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
        public int UniqueViewCount { get; set; } = 0;
        public bool AllowViewAnalytics { get; set; } = true;
        public bool AllowRegionAggregation { get; set; } = false;

        // Bảo mật & Quản trị chia sẻ Portfolio/CV công khai
        public string? SharePasscodeHash { get; set; }
        public int ShareTokenVersion { get; set; } = 1;
        public bool AllowSearchIndexing { get; set; } = false;

        // Trường lưu trữ toàn bộ cấu trúc CV định dạng JSON từ Vue Builder
        public string? JsonContent { get; set; }

        // SMARTCV-7: Quản lý phiên bản CV theo vị trí ứng tuyển & nhà tuyển dụng
        public int? ParentResumeID { get; set; }
        public int? TargetJobID { get; set; }
        public string? TargetCompanyName { get; set; }

        // SMARTCV CANVAS STUDIO: Phân loại trình biên tập ('vue' | 'canvas' | 'pdf') & liên kết mẫu Canvas
        public string EditorType { get; set; } = "vue";
        public int? CanvasTemplateId { get; set; }

        public virtual User User { get; set; } = null!; 
        public virtual Template Template { get; set; } = null!;
        public virtual CanvasTemplate? CanvasTemplate { get; set; }
        public virtual ResumeCanvasDocument? CanvasDocument { get; set; }
        public virtual ICollection<ResumeCanvasAsset> CanvasAssets { get; set; } = new List<ResumeCanvasAsset>();
        public virtual Resume? ParentResume { get; set; }
        public virtual ICollection<Resume> ChildVersions { get; set; } = new List<Resume>();
        public virtual Job? TargetJob { get; set; }
        public virtual ICollection<ResumeSection> ResumeSections { get; set; } = new List<ResumeSection>();
        public virtual ICollection<ResumeViewDailyStat> ViewDailyStats { get; set; } = new List<ResumeViewDailyStat>();
        public virtual ICollection<ResumeViewDedupKey> ViewDedupKeys { get; set; } = new List<ResumeViewDedupKey>();

    }
}