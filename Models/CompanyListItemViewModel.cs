namespace DoAnCS.Models
{
    /// <summary>
    /// ViewModel tối ưu cho danh sách công ty, loại bỏ Over-fetching bảng Jobs
    /// </summary>
    public class CompanyListItemViewModel
    {
        public int CompanyID { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? LogoUrl { get; set; }
        public string? Address { get; set; }
        public string? Industry { get; set; }
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; }
        public int ActiveJobsCount { get; set; }

        // Thống kê đánh giá Công ty IT 5 tiêu chí
        public double AverageRating { get; set; }
        public int ReviewCount { get; set; }
        public int RecommendPercent { get; set; }
    }

    /// <summary>
    /// Tổng hợp đánh giá 5 tiêu chí của 1 Công ty IT (hiển thị tại /Companies/Details và /Home/Details)
    /// </summary>
    public class CompanyReviewSummaryViewModel
    {
        public int CompanyID { get; set; }
        public int ReviewCount { get; set; }
        public double OverallAvg { get; set; }
        public double SalaryAvg { get; set; }
        public double CultureAvg { get; set; }
        public double OvertimeAvg { get; set; }
        public double TrainingAvg { get; set; }
        public double ManagementAvg { get; set; }
        public int RecommendPercent { get; set; }
        public List<CompanyReview> Reviews { get; set; } = new();
        public CompanyReview? CurrentUserReview { get; set; }
    }

    /// <summary>
    /// Payload gửi / cập nhật đánh giá Công ty IT 5 tiêu chí
    /// </summary>
    public class CompanyReviewInputModel
    {
        public int CompanyID { get; set; }
        public string? JobTitleRole { get; set; }
        public double SalaryRating { get; set; } = 4.0;
        public double CultureRating { get; set; } = 4.0;
        public double OvertimeRating { get; set; } = 4.0;
        public double TrainingRating { get; set; } = 4.0;
        public double ManagementRating { get; set; } = 4.0;
        public bool RecommendToFriend { get; set; } = true;
        public string Title { get; set; } = string.Empty;
        public string? Pros { get; set; }
        public string? Cons { get; set; }
    }
}
