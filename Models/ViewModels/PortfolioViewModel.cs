using System;
using System.Collections.Generic;

namespace DoAnCS.Models.ViewModels
{
    public class PortfolioViewModel
    {
        public int UserID { get; set; }
        public string FullName { get; set; } = string.Empty;
        
        // PII (Thông tin cá nhân nhạy cảm)
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? MaskedEmail { get; set; }
        public string? MaskedPhone { get; set; }
        
        // Chỉ lưu khu vực làm việc (Tỉnh/Thành phố), không phơi bày địa chỉ nhà riêng cụ thể
        public string? ExpectedLocation { get; set; }
        public int? ExpectedSalary { get; set; }
        public string? YearsOfExperience { get; set; }
        public string? AvatarUrl { get; set; }
        public string? ProfessionalTitle { get; set; }
        public string? Summary { get; set; }

        public bool IsOpenToWork { get; set; }
        public bool IsPro { get; set; }
        public int TotalViews { get; set; }
        public string PortfolioUrl { get; set; } = string.Empty;
        public string? ActiveSlug { get; set; }
        public bool HasPasscode { get; set; }
        public bool AllowSearchIndexing { get; set; }

        /// <summary>
        /// Cờ bảo mật: Người xem có được quyền xem đầy đủ số điện thoại và email hay không
        /// (Chỉ cho phép: Chủ sở hữu, Nhà tuyển dụng đã xác thực, Quản trị viên).
        /// Khách vãng lai chưa đăng nhập sẽ chỉ thấy thông tin đã che (Masked).
        /// </summary>
        public bool IsViewerAuthorized { get; set; }
        public bool IsOwner { get; set; }
        public bool IsGuestPreview { get; set; }

        public List<PortfolioSocialLink> SocialLinks { get; set; } = new();
        public List<string> Skills { get; set; } = new();
        public List<PortfolioAwardItem> Awards { get; set; } = new();
        public List<PortfolioResumeItem> PublicResumes { get; set; } = new();
        public PortfolioResumeItem? FeaturedResume { get; set; }
        public List<PortfolioTimelineItem> TimelineItems { get; set; } = new();
    }

    public class PortfolioSocialLink
    {
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string IconClass { get; set; } = "bi-link-45deg";
        public string BadgeClass { get; set; } = "bg-secondary";
    }

    public class PortfolioResumeItem
    {
        public int ResumeID { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? JobTitle { get; set; }
        public string? Slug { get; set; }
        public DateTime UpdatedAt { get; set; }
        public int ViewCount { get; set; }
        public string? FileUploadUrl { get; set; }
        public bool IsVueCV { get; set; }
        public bool HasPasscode { get; set; }
        public string PublicViewUrl => !string.IsNullOrEmpty(Slug) ? $"/cv/p/{Slug}" : "#";
    }

    public class SharePasscodeGateViewModel
    {
        public string Slug { get; set; } = string.Empty;
        public string TargetType { get; set; } = "portfolio"; // "portfolio" | "cv"
        public string ReturnUrl { get; set; } = "/";
        public string? ErrorMessage { get; set; }
        public bool IsRateLimited { get; set; }
    }

    public class PortfolioTimelineItem
    {
        /// <summary>
        /// "Experience", "Education", "Project"
        /// </summary>
        public string Category { get; set; } = "Experience";
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string? Time { get; set; }
        public string? Description { get; set; }
        public string IconClass { get; set; } = "bi-briefcase-fill";
        public string BadgeClass { get; set; } = "bg-primary";
    }

    public class PortfolioAwardItem
    {
        public string Title { get; set; } = string.Empty;
        public string? Year { get; set; }
        public string? Issuer { get; set; }
    }
}
