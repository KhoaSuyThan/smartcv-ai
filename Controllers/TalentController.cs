using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Services;
using X.PagedList;
using X.PagedList.Extensions;

namespace DoAnCS.Controllers
{
    [Authorize(Roles = "Recruiter,Admin")]
    public class TalentController : BaseController
    {
        private readonly AppDbContext _context;
        private readonly ICvViewAnalyticsService _viewAnalytics;

        public TalentController(AppDbContext context, ICvViewAnalyticsService viewAnalytics)
        {
            _context = context;
            _viewAnalytics = viewAnalytics;
        }

        public async Task<IActionResult> Index(string searchTerm, string jobTitle, string location, string district, int? minSalary, int? maxSalary, bool? openToWorkOnly = null, int page = 1)
        {
            var query = _context.Resumes
                .Include(r => r.User)
                .Where(r => r.IsPublic)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                searchTerm = searchTerm.ToLower();
                query = query.Where(r => 
                    (r.FullName != null && r.FullName.ToLower().Contains(searchTerm)) ||
                    (r.User != null && r.User.FullName != null && r.User.FullName.ToLower().Contains(searchTerm)) ||
                    (r.Summary != null && r.Summary.ToLower().Contains(searchTerm)) ||
                    (r.JobTitle != null && r.JobTitle.ToLower().Contains(searchTerm)) ||
                    (r.User != null && r.User.Summary != null && r.User.Summary.ToLower().Contains(searchTerm)) ||
                    (r.User != null && r.User.Skills != null && r.User.Skills.ToLower().Contains(searchTerm))
                );
            }

            if (!string.IsNullOrWhiteSpace(jobTitle))
            {
                jobTitle = jobTitle.ToLower();
                query = query.Where(r => r.JobTitle != null && r.JobTitle.ToLower().Contains(jobTitle));
            }

            if (!string.IsNullOrWhiteSpace(location) || !string.IsNullOrWhiteSpace(district))
            {
                // Tìm kiếm theo địa điểm: có thể tìm theo ExpectedLocation của User
                // hoặc Address của User, kết hợp cả Tỉnh (location) và Quận (district)
                query = query.Where(r => r.User != null && (
                    (r.User.ExpectedLocation != null && 
                        (string.IsNullOrWhiteSpace(location) || r.User.ExpectedLocation.Contains(location)) &&
                        (string.IsNullOrWhiteSpace(district) || r.User.ExpectedLocation.Contains(district))
                    ) ||
                    (r.User.Address != null && 
                        (string.IsNullOrWhiteSpace(location) || r.User.Address.Contains(location)) &&
                        (string.IsNullOrWhiteSpace(district) || r.User.Address.Contains(district))
                    )
                ));
            }
            // Lọc theo Mức lương mong muốn (ExpectedSalary)
            if (minSalary.HasValue)
            {
                query = query.Where(r => r.User != null && r.User.ExpectedSalary >= minSalary.Value);
            }
            if (maxSalary.HasValue)
            {
                query = query.Where(r => r.User != null && r.User.ExpectedSalary <= maxSalary.Value);
            }

            // Lọc theo Trạng thái đang tìm việc (#OpenToWork)
            if (openToWorkOnly == true)
            {
                query = query.Where(r => r.User != null && r.User.IsOpenToWork);
            }

            // Nhóm theo UserID để mỗi người chỉ xuất hiện 1 lần và phân trang trực tiếp từ Database
            var userGroupQuery = query.GroupBy(r => r.UserID);
            int totalCandidates = await userGroupQuery.CountAsync();

            int pageSize = 8;
            int totalPages = (int)Math.Ceiling((double)totalCandidates / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            else if (page > totalPages) page = totalPages;

            var aggregatedResumes = await userGroupQuery
                .Select(g => new
                {
                    UserID = g.Key,
                    MaxUpdated = g.Max(r => r.UpdatedAt),
                    LatestResume = g.OrderByDescending(r => r.UpdatedAt).First(),
                    JobTitles = g.Select(r => r.JobTitle).Where(t => t != null).Distinct().ToList()
                })
                .OrderByDescending(x => x.MaxUpdated)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var resumes = aggregatedResumes.Select(a =>
            {
                var r = a.LatestResume;
                // Ưu tiên hiển thị tên thật của User thay vì tên tùy biến trong từng CV
                if (r.User != null && !string.IsNullOrEmpty(r.User.FullName))
                {
                    r.FullName = r.User.FullName;
                }
                // Gộp tất cả các vị trí từ các CV công khai khác nhau
                if (a.JobTitles.Any())
                {
                    r.JobTitle = string.Join("|", a.JobTitles);
                }
                return r;
            }).ToList();

            // Lấy danh sách ứng viên đã lưu để hiển thị bên cánh phải
            int recruiterId = CurrentUserId;
            var savedCandidates = await _context.SavedCandidates
                .Include(s => s.Resume)
                .ThenInclude(r => r.User)
                .Where(s => s.RecruiterId == recruiterId)
                .OrderByDescending(s => s.SavedAt)
                .ToListAsync();

            ViewBag.SavedCandidates = savedCandidates;
            
            // Lấy danh sách ứng viên AI Benchmark đã lưu
            var savedBenchmarkCandidates = SmartMatchController.GetSavedBenchmarkCandidates(recruiterId);
            ViewBag.SavedBenchmarkCandidates = savedBenchmarkCandidates;
            var allSavedIds = savedCandidates.Select(s => s.ResumeId).Concat(savedBenchmarkCandidates.Select(b => b.ResumeId)).ToList();
            ViewBag.SavedResumeIds = allSavedIds;
            ViewBag.SearchTerm = searchTerm;
            ViewBag.JobTitleFilter = jobTitle;
            ViewBag.LocationFilter = location;
            ViewBag.DistrictFilter = district;
            ViewBag.MinSalaryFilter = minSalary;
            ViewBag.MaxSalaryFilter = maxSalary;
            ViewBag.OpenToWorkOnly = openToWorkOnly == true;

            var pagedResumes = new StaticPagedList<Resume>(resumes, page, pageSize, totalCandidates);
            return View(pagedResumes);
        }

        public async Task<IActionResult> Details(int id)
        {
            var user = await _context.Users
                .Include(u => u.Resumes)
                .FirstOrDefaultAsync(u => u.UserID == id);

            if (user == null) return NotFound();

            // Chỉ lấy những CV công khai và không phải nháp
            var publicResumes = user.Resumes
                .Where(r => r.IsPublic)
                .OrderByDescending(r => r.UpdatedAt)
                .ToList();

            // Lấy danh sách ID các CV mà nhà tuyển dụng này đã lưu
            int recruiterId = CurrentUserId;

            // SEC-03: Chặn dò quét hồ sơ ứng viên riêng tư khi user chưa có CV công khai nào
            if (!publicResumes.Any() && user.UserID != recruiterId && !User.IsInRole("Admin"))
            {
                return NotFound();
            }

            ViewBag.PublicResumes = publicResumes;

            // Ghi nhận lượt xem qua dịch vụ Analytics tập trung (lọc bot, lọc chính chủ, burst debounce 30s & unique/ngày)
            if (user.UserID != recruiterId)
            {
                foreach (var resume in publicResumes)
                {
                    await _viewAnalytics.RecordViewAsync(HttpContext, resume, CvViewAnalyticsService.ChannelTalentPool);
                }
            }

            ViewBag.SavedResumeIds = await _context.SavedCandidates
                .Where(s => s.RecruiterId == recruiterId)
                .Select(s => s.ResumeId)
                .ToListAsync();

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return PartialView("_DetailsPartial", user);
            }

            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleSave(int resumeId)
        {
            int recruiterId = CurrentUserId;
            if (recruiterId == 0) return Json(new { success = false, message = "Bạn cần đăng nhập." });

            // Kiểm tra an toàn: nếu là ứng viên Benchmark ngoài DB thì không ghi vào SQL Server để tránh lỗi Foreign Key
            bool isDbResume = await _context.Resumes.AnyAsync(r => r.ResumeID == resumeId);
            if (!isDbResume)
            {
                SmartMatchController.ToggleBenchmarkCandidate(recruiterId, resumeId, null, null, null, out bool isBmSaved);
                return Json(new
                {
                    success = true,
                    saved = isBmSaved,
                    message = isBmSaved ? "Đã lưu ứng viên vào danh sách tiềm năng." : "Đã bỏ lưu ứng viên."
                });
            }

            var existing = await _context.SavedCandidates
                .FirstOrDefaultAsync(s => s.RecruiterId == recruiterId && s.ResumeId == resumeId);

            if (existing != null)
            {
                _context.SavedCandidates.Remove(existing);
                await _context.SaveChangesAsync();
                return Json(new { success = true, saved = false, message = "Đã bỏ lưu ứng viên." });
            }
            else
            {
                var saved = new SavedCandidate
                {
                    RecruiterId = recruiterId,
                    ResumeId = resumeId
                };
                _context.SavedCandidates.Add(saved);
                await _context.SaveChangesAsync();
                return Json(new { success = true, saved = true, message = "Đã lưu ứng viên vào danh sách tiềm năng." });
            }
        }
    }
}
