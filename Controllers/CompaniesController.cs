using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DoAnCS.Data;
using DoAnCS.Models;
using X.PagedList;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Text;

namespace DoAnCS.Controllers
{
    public class CompaniesController : Controller
    {
        private readonly AppDbContext _context;

        public CompaniesController(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Trang danh sách công ty: Tìm kiếm đa từ khóa không dấu, Lọc thành phố, Lọc việc làm, Sắp xếp và Phân trang tối ưu (Không over-fetching Jobs)
        /// </summary>
        public async Task<IActionResult> Index(string? searchQuery, string? location, bool? hasJobs, string? sortBy, int? page)
        {
            IQueryable<Company> query = _context.Companies.AsNoTracking();

            // 1. Tìm kiếm đa từ khóa bỏ dấu tiếng Việt (ưu tiên Index gốc, kết hợp Collation linh hoạt khi tìm kiếm không dấu)
            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                var rawTokens = searchQuery.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(5).ToList();
                foreach (var token in rawTokens)
                {
                    var tRaw = token.ToLower();
                    var tUnaccent = RemoveDiacritics(token).ToLower();

                    query = query.Where(c =>
                        c.Name.ToLower().Contains(tRaw) ||
                        (tUnaccent != tRaw && EF.Functions.Collate(c.Name, "SQL_Latin1_General_CP1_CI_AI").Contains(tUnaccent)) ||
                        (c.Industry != null && (c.Industry.ToLower().Contains(tRaw) || (tUnaccent != tRaw && EF.Functions.Collate(c.Industry, "SQL_Latin1_General_CP1_CI_AI").Contains(tUnaccent)))) ||
                        (c.Address != null && (c.Address.ToLower().Contains(tRaw) || (tUnaccent != tRaw && EF.Functions.Collate(c.Address, "SQL_Latin1_General_CP1_CI_AI").Contains(tUnaccent)))) ||
                        (c.Description != null && (c.Description.ToLower().Contains(tRaw) || (tUnaccent != tRaw && EF.Functions.Collate(c.Description, "SQL_Latin1_General_CP1_CI_AI").Contains(tUnaccent))))
                    );
                }
            }

            // 2. Lọc theo địa điểm (chuẩn hóa không phân biệt hoa thường theo thành phố hoặc địa chỉ)
            if (!string.IsNullOrWhiteSpace(location))
            {
                var loc = location.Trim().ToLower();
                var locUnaccent = RemoveDiacritics(location).ToLower();
                query = query.Where(c => c.Address != null && (
                    c.Address.ToLower().Contains(loc) ||
                    (locUnaccent != loc && EF.Functions.Collate(c.Address, "SQL_Latin1_General_CP1_CI_AI").Contains(locUnaccent))
                ));
            }

            // 3. Lọc chỉ lấy công ty đang có việc làm mở (Dịch sang EXISTS tại database, không tải Job entity)
            if (hasJobs == true)
            {
                query = query.Where(c => c.Jobs!.Any(j => j.Status == 1));
            }

            // 4. Sắp xếp trực tiếp trên Database
            if (sortBy == "jobs_desc")
            {
                query = query.OrderByDescending(c => c.Jobs!.Count(j => j.Status == 1)).ThenBy(c => c.Name);
            }
            else if (sortBy == "rating_desc")
            {
                query = query
                    .OrderByDescending(c => c.Reviews!.Any() ? c.Reviews!.Average(r => r.OverallRating) : 0)
                    .ThenByDescending(c => c.Reviews!.Count)
                    .ThenBy(c => c.Name);
            }
            else if (sortBy == "newest")
            {
                query = query.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Name);
            }
            else
            {
                query = query.OrderBy(c => c.Name); // Mặc định A - Z
            }

            // 5. Phân trang và chiếu sang ViewModel nhẹ (loại bỏ hoàn toàn Over-fetching Jobs)
            int pageSize = 12; // Lưới 4x3 cân đối (4 công ty mỗi hàng)
            int totalCount = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalCount / pageSize);
            if (totalPages < 1) totalPages = 1;

            int pageNumber = page ?? 1;
            if (pageNumber < 1) pageNumber = 1;
            else if (pageNumber > totalPages) pageNumber = totalPages;

            var companies = await query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new CompanyListItemViewModel
                {
                    CompanyID = c.CompanyID,
                    Name = c.Name,
                    LogoUrl = c.LogoUrl,
                    Address = c.Address,
                    Industry = c.Industry,
                    Description = c.Description,
                    CreatedAt = c.CreatedAt,
                    ActiveJobsCount = c.Jobs!.Count(j => j.Status == 1)
                })
                .ToListAsync();

            // Nạp thống kê đánh giá theo batch cho đúng 12 công ty trên trang hiện tại (tránh N+1)
            var pageCompanyIds = companies.Select(c => c.CompanyID).ToList();
            if (pageCompanyIds.Count > 0)
            {
                var reviewAggs = await _context.CompanyReviews
                    .AsNoTracking()
                    .Where(r => pageCompanyIds.Contains(r.CompanyID))
                    .GroupBy(r => r.CompanyID)
                    .Select(g => new
                    {
                        CompanyID = g.Key,
                        Count = g.Count(),
                        Avg = g.Average(x => x.OverallRating),
                        RecommendCount = g.Count(x => x.RecommendToFriend)
                    })
                    .ToDictionaryAsync(x => x.CompanyID);

                foreach (var comp in companies)
                {
                    if (reviewAggs.TryGetValue(comp.CompanyID, out var stat) && stat.Count > 0)
                    {
                        comp.ReviewCount = stat.Count;
                        comp.AverageRating = Math.Round(stat.Avg, 1);
                        comp.RecommendPercent = (int)Math.Round(stat.RecommendCount * 100.0 / stat.Count);
                    }
                }
            }

            var pagedList = new StaticPagedList<CompanyListItemViewModel>(companies, pageNumber, pageSize, totalCount);

            // 6. Dữ liệu phục vụ bộ lọc trên giao diện
            ViewBag.SearchQuery = searchQuery;
            ViewBag.SelectedLocation = location;
            ViewBag.HasJobs = hasJobs;
            ViewBag.SortBy = sortBy;

            // Thống kê toàn hệ thống
            ViewBag.TotalCompanies = await _context.Companies.CountAsync();
            ViewBag.TotalActiveJobs = await _context.Jobs.CountAsync(j => j.Status == 1);

            // 7. Lấy danh sách địa điểm và chuẩn hóa / nhóm theo thành phố
            var rawAddresses = await _context.Companies
                .AsNoTracking()
                .Where(c => !string.IsNullOrEmpty(c.Address))
                .Select(c => c.Address!.Trim())
                .Distinct()
                .ToListAsync();

            var cities = rawAddresses
                .Select(ExtractCity)
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();

            ViewBag.Locations = cities;

            return View(pagedList);
        }

        /// <summary>
        /// API gợi ý tìm kiếm tức thì (Autocomplete Suggestions) - Trả tối đa 6 kết quả, hỗ trợ tìm kiếm không dấu
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetSuggestions(string? term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return Json(new List<object>());
            }

            var tRaw = term.Trim().ToLower();
            var tUnaccent = RemoveDiacritics(term).ToLower();

            var suggestions = await _context.Companies
                .AsNoTracking()
                .Where(c => c.Name.ToLower().Contains(tRaw) ||
                            (tUnaccent != tRaw && EF.Functions.Collate(c.Name, "SQL_Latin1_General_CP1_CI_AI").Contains(tUnaccent)) ||
                            (c.Industry != null && (c.Industry.ToLower().Contains(tRaw) || (tUnaccent != tRaw && EF.Functions.Collate(c.Industry, "SQL_Latin1_General_CP1_CI_AI").Contains(tUnaccent)))) ||
                            (c.Address != null && (c.Address.ToLower().Contains(tRaw) || (tUnaccent != tRaw && EF.Functions.Collate(c.Address, "SQL_Latin1_General_CP1_CI_AI").Contains(tUnaccent)))))
                .OrderBy(c => c.Name)
                .Take(6)
                .Select(c => new
                {
                    id = c.CompanyID,
                    name = c.Name,
                    logoUrl = SanitizeUrl(c.LogoUrl),
                    industry = c.Industry,
                    address = c.Address,
                    activeJobsCount = c.Jobs!.Count(j => j.Status == 1)
                })
                .ToListAsync();

            return Json(suggestions);
        }

        /// <summary>
        /// Trang chi tiết công ty kèm danh sách việc làm đang tuyển dụng
        /// </summary>
        public async Task<IActionResult> Details(int id)
        {
            var company = await _context.Companies
                .AsNoTracking()
                .Include(c => c.Users)
                .FirstOrDefaultAsync(m => m.CompanyID == id);

            if (company == null)
            {
                return NotFound();
            }

            var jobs = await _context.Jobs
                .AsNoTracking()
                .Where(j => j.CompanyID == id && j.Status == 1)
                .OrderByDescending(j => j.CreatedAt)
                .ToListAsync();

            int currentUserId = GetCurrentUserId();
            var reviewSummary = await BuildReviewSummaryAsync(id, currentUserId);

            ViewBag.Jobs = jobs;
            ViewBag.SafeDescription = GetSafeDescription(company.Description, company.Name, company.Industry);
            ViewBag.ReviewSummary = reviewSummary;

            return View(company);
        }

        /// <summary>
        /// Gửi hoặc cập nhật đánh giá Công ty IT ẩn danh theo 5 tiêu chí (mỗi User tối đa 1 đánh giá / công ty)
        /// </summary>
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitReview(CompanyReviewInputModel input)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                return Unauthorized();
            }

            bool companyExists = await _context.Companies.AsNoTracking().AnyAsync(c => c.CompanyID == input.CompanyID);
            if (!companyExists)
            {
                return NotFound();
            }

            string cleanTitle = SanitizeText(input.Title);
            if (string.IsNullOrWhiteSpace(cleanTitle) || cleanTitle.Length < 5)
            {
                TempData["ReviewError"] = "Tiêu đề đánh giá cần tối thiểu 5 ký tự.";
                return Redirect($"/Companies/Details/{input.CompanyID}#company-reviews");
            }
            if (cleanTitle.Length > 200) cleanTitle = cleanTitle.Substring(0, 200);

            string cleanRole = SanitizeText(input.JobTitleRole);
            if (string.IsNullOrWhiteSpace(cleanRole)) cleanRole = "Nhân sự IT";
            if (cleanRole.Length > 120) cleanRole = cleanRole.Substring(0, 120);

            string? cleanPros = string.IsNullOrWhiteSpace(input.Pros) ? null : SanitizeText(input.Pros);
            string? cleanCons = string.IsNullOrWhiteSpace(input.Cons) ? null : SanitizeText(input.Cons);
            if (cleanPros?.Length > 2000) cleanPros = cleanPros.Substring(0, 2000);
            if (cleanCons?.Length > 2000) cleanCons = cleanCons.Substring(0, 2000);

            // Chuẩn hóa điểm lẻ theo bước 0.5 trong khoảng 1.0..5.0
            static double NormalizeHalfStar(double val) => Math.Round(Math.Clamp(val, 1.0, 5.0) * 2.0, MidpointRounding.AwayFromZero) / 2.0;

            double salary = NormalizeHalfStar(input.SalaryRating);
            double culture = NormalizeHalfStar(input.CultureRating);
            double ot = NormalizeHalfStar(input.OvertimeRating);
            double training = NormalizeHalfStar(input.TrainingRating);
            double mgmt = NormalizeHalfStar(input.ManagementRating);
            double overall = Math.Round((salary + culture + ot + training + mgmt) / 5.0, 1);

            var existing = await _context.CompanyReviews
                .FirstOrDefaultAsync(r => r.CompanyID == input.CompanyID && r.UserID == userId);

            if (existing == null)
            {
                _context.CompanyReviews.Add(new CompanyReview
                {
                    CompanyID = input.CompanyID,
                    UserID = userId,
                    JobTitleRole = cleanRole,
                    SalaryRating = salary,
                    CultureRating = culture,
                    OvertimeRating = ot,
                    TrainingRating = training,
                    ManagementRating = mgmt,
                    OverallRating = overall,
                    RecommendToFriend = input.RecommendToFriend,
                    Title = cleanTitle,
                    Pros = cleanPros,
                    Cons = cleanCons,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                });
                TempData["ReviewSuccess"] = "Đã gửi đánh giá ẩn danh thành công! Cảm ơn bạn đã chia sẻ với cộng đồng IT.";
            }
            else
            {
                existing.JobTitleRole = cleanRole;
                existing.SalaryRating = salary;
                existing.CultureRating = culture;
                existing.OvertimeRating = ot;
                existing.TrainingRating = training;
                existing.ManagementRating = mgmt;
                existing.OverallRating = overall;
                existing.RecommendToFriend = input.RecommendToFriend;
                existing.Title = cleanTitle;
                existing.Pros = cleanPros;
                existing.Cons = cleanCons;
                existing.UpdatedAt = DateTime.Now;
                TempData["ReviewSuccess"] = "Đã cập nhật đánh giá công ty của bạn thành công.";
            }

            await _context.SaveChangesAsync();
            return Redirect($"/Companies/Details/{input.CompanyID}#company-reviews");
        }

        /// <summary>
        /// Xóa đánh giá công ty (chỉ chủ sở hữu đánh giá hoặc Admin mới được phép - chống IDOR)
        /// </summary>
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteReview(int reviewId)
        {
            int userId = GetCurrentUserId();
            bool isAdmin = User.IsInRole("Admin");

            var review = await _context.CompanyReviews.FirstOrDefaultAsync(r => r.ReviewID == reviewId);
            if (review == null)
            {
                return NotFound();
            }

            if (review.UserID != userId && !isAdmin)
            {
                return Forbid();
            }

            int companyId = review.CompanyID;
            _context.CompanyReviews.Remove(review);
            await _context.SaveChangesAsync();

            TempData["ReviewSuccess"] = "Đã xóa đánh giá công ty.";
            return Redirect($"/Companies/Details/{companyId}#company-reviews");
        }

        private int GetCurrentUserId()
        {
            var claim = User.FindFirstValue("UserID") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(claim, out int id) ? id : 0;
        }

        private async Task<CompanyReviewSummaryViewModel> BuildReviewSummaryAsync(int companyId, int currentUserId)
        {
            var reviews = await _context.CompanyReviews
                .AsNoTracking()
                .Where(r => r.CompanyID == companyId)
                .OrderByDescending(r => r.UpdatedAt)
                .ToListAsync();

            var summary = new CompanyReviewSummaryViewModel
            {
                CompanyID = companyId,
                ReviewCount = reviews.Count,
                Reviews = reviews,
                CurrentUserReview = currentUserId > 0 ? reviews.FirstOrDefault(r => r.UserID == currentUserId) : null
            };

            if (reviews.Count > 0)
            {
                summary.OverallAvg = Math.Round(reviews.Average(r => r.OverallRating), 1);
                summary.SalaryAvg = Math.Round(reviews.Average(r => r.SalaryRating), 1);
                summary.CultureAvg = Math.Round(reviews.Average(r => r.CultureRating), 1);
                summary.OvertimeAvg = Math.Round(reviews.Average(r => r.OvertimeRating), 1);
                summary.TrainingAvg = Math.Round(reviews.Average(r => r.TrainingRating), 1);
                summary.ManagementAvg = Math.Round(reviews.Average(r => r.ManagementRating), 1);
                summary.RecommendPercent = (int)Math.Round(reviews.Count(r => r.RecommendToFriend) * 100.0 / reviews.Count);
            }

            return summary;
        }

        /// <summary>
        /// Chuẩn hóa bỏ dấu tiếng Việt phục vụ tìm kiếm không phân biệt dấu
        /// </summary>
        public static string RemoveDiacritics(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var normalizedString = text.Normalize(NormalizationForm.FormD);
            var stringBuilder = new StringBuilder();

            foreach (var c in normalizedString)
            {
                var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            return stringBuilder.ToString()
                .Normalize(NormalizationForm.FormC)
                .Replace("đ", "d")
                .Replace("Đ", "D");
        }

        /// <summary>
        /// Trích xuất và chuẩn hóa tên thành phố từ chuỗi địa chỉ
        /// </summary>
        public static string ExtractCity(string address)
        {
            if (string.IsNullOrWhiteSpace(address)) return string.Empty;
            var clean = address.Trim();

            var parts = clean.Split(new[] { ',', '-' }, StringSplitOptions.RemoveEmptyEntries)
                             .Select(p => p.Trim())
                             .Where(p => !string.IsNullOrEmpty(p))
                             .ToArray();

            if (parts.Length == 0) return string.Empty;
            if (parts.Length == 1) return parts[0];

            // Dạng "Chicago, IL": parts[1] là mã bang 2 ký tự -> City là parts[0]
            if (parts.Length == 2 && parts[1].Length <= 3)
            {
                return parts[0];
            }

            // Dạng "123 Cầu Giấy, Hà Nội" -> City là phần cuối cùng
            var last = parts.Last();
            if (last.Length > 2) return last;

            return parts[parts.Length - 2];
        }

        /// <summary>
        /// Kiểm tra tính an toàn của URL (chặn javascript:, data:, ký tự HTML injection)
        /// </summary>
        public static string? SanitizeUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            var trimmed = url.Trim();

            // Chặn các scheme nguy hiểm
            if (Regex.IsMatch(trimmed, @"^(?i)(javascript|data|vbscript|file):")) return null;

            // Chặn ký tự đặc biệt nguy hiểm trong attribute HTML
            if (trimmed.IndexOfAny(new[] { '"', '\'', '<', '>', '`' }) >= 0) return null;

            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uriResult))
            {
                if (uriResult.Scheme == Uri.UriSchemeHttp || uriResult.Scheme == Uri.UriSchemeHttps)
                {
                    return trimmed;
                }
                return null;
            }

            if (trimmed.StartsWith("/"))
            {
                return trimmed;
            }

            return null;
        }

        /// <summary>
        /// Khử bỏ triệt để các thẻ HTML và đoạn mã script nguy hiểm
        /// </summary>
        public static string SanitizeText(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            var stripped = Regex.Replace(input, @"<[^>]*>", string.Empty);
            stripped = Regex.Replace(stripped, @"(?i)(javascript:|on\w+\s*=)", string.Empty);
            return stripped.Trim();
        }

        /// <summary>
        /// Kiểm tra tính hợp lệ của mô tả công ty (khử rác, spam và ngăn chặn mã độc XSS)
        /// </summary>
        public static bool IsValidDescription(string? desc)
        {
            if (string.IsNullOrWhiteSpace(desc)) return false;
            var trimmed = desc.Trim();

            // Kiểm tra rủi ro XSS: nếu chứa thẻ HTML hoặc đoạn mã độc hại -> không hợp lệ
            if (Regex.IsMatch(trimmed, @"(?i)(<\s*script|<\s*iframe|javascript:|onerror\s*=|onload\s*=|eval\s*\()")) return false;

            // Nếu quá ngắn thường là dữ liệu test
            if (trimmed.Length < 20) return false;

            // Kiểm tra nếu có bất kỳ từ nào dài hơn 20 ký tự không dấu cách -> chuỗi rác
            var words = trimmed.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Any(w => w.Length > 20)) return false;

            // Nếu chuỗi dài mà chỉ có 1-2 từ
            if (words.Length <= 2 && trimmed.Length > 15) return false;

            // Kiểm tra lặp ký tự liên tiếp (ví dụ 'aaaaa', 'sssss')
            if (Regex.IsMatch(trimmed, @"(.)\1{4,}")) return false;

            // Kiểm tra chuỗi bắt đầu bằng tổ hợp phím ngẫu nhiên phổ biến
            if (Regex.IsMatch(trimmed, @"(?i)^(asdf|qwer|zxcv|test|ádas|asda|1234)")) return false;

            return true;
        }

        /// <summary>
        /// Tạo nội dung mô tả an toàn, đã khử HTML cho công ty nếu mô tả gốc rỗng hoặc là chuỗi rác
        /// </summary>
        public static string GetSafeDescription(string? desc, string companyName, string? industry)
        {
            if (IsValidDescription(desc))
            {
                return SanitizeText(desc);
            }

            var safeName = SanitizeText(companyName);
            var field = !string.IsNullOrWhiteSpace(industry) ? SanitizeText(industry) : "Công nghệ và Dịch vụ";
            return $"{safeName} là doanh nghiệp uy tín hoạt động trong lĩnh vực {field}, luôn hướng tới môi trường làm việc chuyên nghiệp, năng động cùng nhiều cơ hội phát triển nghề nghiệp hấp dẫn cho ứng viên.";
        }
    }
}
