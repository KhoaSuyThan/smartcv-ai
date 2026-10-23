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
    }
}
