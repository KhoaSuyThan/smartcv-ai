using System;

namespace DoAnCS.Models
{
    /// <summary>
    /// Model dữ liệu dùng cho Component phân trang tái sử dụng (Shared/_Pagination.cshtml)
    /// Hỗ trợ thuật toán cửa sổ trượt (Sliding Window) và Quick Page Jump
    /// </summary>
    public class PaginationModel
    {
        /// <summary>
        /// Trang hiện tại (1-indexed)
        /// </summary>
        public int CurrentPage { get; set; } = 1;

        /// <summary>
        /// Tổng số trang
        /// </summary>
        public int TotalPages { get; set; } = 1;

        /// <summary>
        /// Tổng số bản ghi (tùy chọn hiển thị)
        /// </summary>
        public int TotalItems { get; set; } = 0;

        /// <summary>
        /// Số bản ghi mỗi trang
        /// </summary>
        public int PageSize { get; set; } = 10;

        /// <summary>
        /// Chuỗi URL mẫu chứa placeholder {page} để Javascript và thẻ <a> sử dụng.
        /// Ví dụ: "/Home/Jobs?page={page}&searchQuery=dev"
        /// </summary>
        public string PageUrlTemplate { get; set; } = string.Empty;

        /// <summary>
        /// Hàm tạo URL trực tiếp trên Razor cho từng số trang
        /// </summary>
        public Func<int, string>? GenerateUrl { get; set; }

        /// <summary>
        /// Hàm hỗ trợ sinh URL an toàn cho từng số trang
        /// </summary>
        public string GetUrlForPage(int page)
        {
            if (GenerateUrl != null)
            {
                return GenerateUrl(page);
            }

            if (!string.IsNullOrEmpty(PageUrlTemplate))
            {
                return PageUrlTemplate.Replace("{page}", page.ToString());
            }

            return $"?page={page}";
        }
    }
}
