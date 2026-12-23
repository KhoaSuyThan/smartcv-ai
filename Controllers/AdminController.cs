using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.AspNetCore.Authorization;
using DoAnCS.Models.ViewModels;
using System.Text.Json;
using System.IO;
using System.Text.RegularExpressions;
using DoAnCS.Services;
using Microsoft.Extensions.Caching.Memory;
using X.PagedList;
using X.PagedList.Extensions;

namespace DoAnCS.Controllers
{
    // Chỉ những người có Role là Admin mới được vào Controller này
    [Authorize(Roles = "Admin")] 
    public class AdminController : BaseController
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _webHost;
        private readonly IAIService _aiService;
        private readonly IConfiguration _config;
        private readonly IMemoryCache _cache;
        private readonly IAutomationTestRunner _testRunner;
        private readonly IEncryptionService _encryptionService; // Thêm dịch vụ mã hóa
        private readonly IInterviewEmotionConfigService _emotionConfigService;
        private readonly ISystemTelemetryService _telemetryService;
        private readonly IInterviewConfigService _interviewConfigService;

        public AdminController(
            AppDbContext context, 
            IWebHostEnvironment webHost, 
            IAIService aiService, 
            IConfiguration config, 
            IMemoryCache cache,
            IAutomationTestRunner testRunner,
            IEncryptionService encryptionService,
            IInterviewEmotionConfigService emotionConfigService,
            ISystemTelemetryService telemetryService,
            IInterviewConfigService interviewConfigService) // Inject dịch vụ mã hóa, telemetry & cấu hình phỏng vấn động
        {
            _context = context;
            _webHost = webHost;
            _aiService = aiService;
            _config = config;
            _cache = cache;
            _testRunner = testRunner;
            _encryptionService = encryptionService;
            _emotionConfigService = emotionConfigService;
            _telemetryService = telemetryService;
            _interviewConfigService = interviewConfigService;
        }

        // 1. Trang Dashboard của Admin
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index(int page = 1)
        {
            // --- 1. THIẾT LẬP PHÂN TRANG CHO TEMPLATES (Sử dụng VueTemplates chính thức) ---
            int pageSize = 4; // Số lượng mẫu CV hiện trên 1 trang
            var totalTemplatesCount = await _context.VueTemplates.CountAsync();

            // --- 2. LẤY TẤT CẢ THỐNG KÊ TỪ DATABASE (BỎ JSON) ---
            // Sử dụng await đồng thời giúp code gọn và dữ liệu chuẩn 100%
            var totalUsers = await _context.Users.CountAsync();
            var totalResumes = await _context.Resumes.CountAsync();
            var totalJobs = await _context.Jobs.CountAsync();
            var totalCompanies = await _context.Companies.CountAsync();

            // Danh sách templates cũ không còn sử dụng trên Dashboard
            var templates = new List<Template>();

            // --- 4. LẤY DANH SÁCH 10 VIỆC LÀM MỚI NHẤT ĐỂ HIỂN THỊ ---
            // Nhớ .Include(j => j.Company) để không bị lỗi Null khi gọi tên công ty ở View
            var recentJobs = await _context.Jobs
                .Include(j => j.Company)
                .OrderBy(j => j.Status == 0 ? 0 : 1) // Ưu tiên tin chờ duyệt (0) lên đầu
                .ThenByDescending(j => j.CreatedAt)
                .Take(10) 
                .ToListAsync();

            // --- 4.5. LẤY DOANH THU ---
            var currentYear = DateTime.Now.Year;
            var today = DateTime.Today;
            // Tính ngày đầu tuần (Thứ 2)
            int diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
            var startOfWeek = today.AddDays(-1 * diff).Date;
            var endOfWeek = startOfWeek.AddDays(7);

            // Tính số ngày trong tháng hiện tại
            int daysInCurrentMonth = DateTime.DaysInMonth(currentYear, today.Month);

            var successfulUpgrades = await _context.UpgradeRequests
                .Where(r => r.Status == 1 && r.DecisionDate.HasValue)
                .ToListAsync();

            decimal totalRevenue = 0;
            var monthlyRevenue = new List<decimal>(new decimal[12]);
            var currentMonthRevenue = new List<decimal>(new decimal[daysInCurrentMonth]);
            var weeklyRevenue = new List<decimal>(new decimal[7]);
            var yearlyRevenueDict = new Dictionary<int, decimal>();

            foreach (var req in successfulUpgrades)
            {
                decimal amount = (req.Notes != null && req.Notes.Contains("RecruiterPro")) ? 100000 : 20000;
                totalRevenue += amount;
                
                if (!req.DecisionDate.HasValue) continue;
                var date = req.DecisionDate.Value;
                
                // Doanh thu theo năm hiện tại (Từng tháng)
                if (date.Year == currentYear)
                {
                    int monthIndex = date.Month - 1;
                    monthlyRevenue[monthIndex] += amount;

                    // Doanh thu theo tháng hiện tại (Từng ngày)
                    if (date.Month == today.Month)
                    {
                        int dayIndex = date.Day - 1;
                        currentMonthRevenue[dayIndex] += amount;
                    }
                }
                
                // Doanh thu theo tuần hiện tại (Thứ 2 - CN)
                if (date >= startOfWeek && date < endOfWeek)
                {
                    int dayIndex = (int)date.DayOfWeek - 1;
                    if (dayIndex == -1) dayIndex = 6; // Chủ nhật
                    weeklyRevenue[dayIndex] += amount;
                }
                
                // Doanh thu theo các năm
                if (!yearlyRevenueDict.ContainsKey(date.Year))
                    yearlyRevenueDict[date.Year] = 0;
                yearlyRevenueDict[date.Year] += amount;
            }

            var yearlyLabels = yearlyRevenueDict.Keys.OrderBy(k => k).ToList();
            if (yearlyLabels.Count == 0) yearlyLabels.Add(currentYear);
            var yearlyRevenue = yearlyLabels.Select(k => yearlyRevenueDict.ContainsKey(k) ? yearlyRevenueDict[k] : 0).ToList();

            // Lấy 4 giao dịch gần nhất
            var recentUpgrades = await _context.UpgradeRequests
                .Include(u => u.User)
                .Where(u => u.Status == 1)
                .OrderByDescending(u => u.DecisionDate ?? u.RequestDate)
                .Take(4)
                .ToListAsync();

            // --- 5. TÍNH TOÁN THỐNG KÊ TIN TUYỂN DỤNG VÀ ỨNG TUYỂN (PERF-05: SQL GroupBy thay vì ToListAsync toàn bảng) ---
            var statusCounts = await _context.Applications
                .AsNoTracking()
                .GroupBy(a => a.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync();

            int totalApps = statusCounts.Sum(x => x.Count);
            int pendingApps = statusCounts.FirstOrDefault(x => x.Status == "Pending")?.Count ?? 0;
            int reviewingApps = statusCounts.FirstOrDefault(x => x.Status == "Reviewing")?.Count ?? 0;
            int acceptedApps = statusCounts.FirstOrDefault(x => x.Status == "Accepted")?.Count ?? 0;
            int rejectedApps = statusCounts.FirstOrDefault(x => x.Status == "Rejected")?.Count ?? 0;

            var timelineLabels = new List<string>();
            var timelineValues = new List<int>();
            var timelineMonthLabels = new List<string>();
            var timelineMonthValues = new List<int>();

            if (totalApps > 0)
            {
                // Chỉ truy vấn ngày nộp đơn của 30 ngày gần nhất thay vì kéo toàn bộ bảng Applications vào RAM
                var thirtyDaysAgo = DateTime.Today.AddDays(-29);
                var recentAppDates = await _context.Applications
                    .AsNoTracking()
                    .Where(a => a.AppliedAt >= thirtyDaysAgo)
                    .Select(a => a.AppliedAt.Date)
                    .ToListAsync();

                // Timeline: last 7 days
                var last7Days = Enumerable.Range(0, 7)
                    .Select(i => DateTime.Today.AddDays(-i))
                    .OrderBy(d => d)
                    .ToList();

                var timelineCounts = recentAppDates
                    .Where(d => d >= last7Days.First())
                    .GroupBy(d => d)
                    .ToDictionary(g => g.Key, g => g.Count());

                timelineLabels = last7Days.Select(d => d.ToString("dd/MM")).ToList();
                timelineValues = last7Days.Select(d => timelineCounts.ContainsKey(d) ? timelineCounts[d] : 0).ToList();

                // Timeline: last 4 weeks (Month)
                var last4Weeks = new List<(DateTime Start, DateTime End, string Label)>();
                for (int i = 3; i >= 0; i--)
                {
                    DateTime start = DateTime.Today.AddDays(-((i + 1) * 7 - 1));
                    DateTime end = DateTime.Today.AddDays(-(i * 7));
                    if (i == 3) start = thirtyDaysAgo;
                    last4Weeks.Add((start, end, $"Tuần {(4 - i)} ({start:dd/MM}-{end:dd/MM})"));
                }

                foreach (var week in last4Weeks)
                {
                    timelineMonthLabels.Add(week.Label);
                    timelineMonthValues.Add(recentAppDates.Count(d => d >= week.Start && d <= week.End));
                }
            }

            // Top Skills feature has been removed as per user request

            // --- 6. ĐỔ DỮ LIỆU VÀO VIEWMODEL ---
            var stats = new AdminDashboardVM 
            {
                TotalUsers = totalUsers,
                TotalResumes = totalResumes,
                TotalJobs = totalJobs,
                TotalCompanies = totalCompanies,
                TotalRevenue = totalRevenue,
                MonthlyRevenue = monthlyRevenue,
                CurrentMonthRevenue = currentMonthRevenue,
                WeeklyRevenue = weeklyRevenue,
                YearlyRevenue = yearlyRevenue,
                YearlyLabels = yearlyLabels,
                RecentUpgrades = recentUpgrades,
                Templates = templates,
                VueTemplates = await _context.VueTemplates.ToListAsync(),
                Jobs = recentJobs,
                CurrentPage = page,
                TotalPages = (int)Math.Ceiling((double)totalTemplatesCount / pageSize),

                // Thống kê Tuyển dụng
                TotalApplications = totalApps,
                PendingApps = pendingApps,
                ReviewingApps = reviewingApps,
                AcceptedApps = acceptedApps,
                RejectedApps = rejectedApps,
                TimelineLabels = timelineLabels,
                TimelineValues = timelineValues,
                TimelineMonthLabels = timelineMonthLabels,
                TimelineMonthValues = timelineMonthValues
            };

            return View(stats);
        }

        // 2. Danh sách tất cả người dùng
        public async Task<IActionResult> Users(int page = 1)
        {
            int pageSize = 10;
            var query = _context.Users.Include(u => u.Company);

            int totalUsers = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalUsers / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            else if (page > totalPages) page = totalPages;

            var usersList = await query
                .OrderByDescending(u => u.UserID)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var users = new StaticPagedList<User>(usersList, page, pageSize, totalUsers);

            ViewBag.TotalUsersCount = totalUsers;
            ViewBag.Companies = await _context.Companies.ToListAsync(); // Nạp danh sách công ty phục vụ dropdown sửa User qua Modal
            return View(users);
        }

        // 3. Chỉnh sửa thông tin người dùng (Đoạn mã bạn hỏi)
        // [GET] Hiển thị form chỉnh sửa
        [HttpGet]
        public async Task<IActionResult> EditUser(int id)
        {
            var user = await _context.Users.Include(u => u.Company).FirstOrDefaultAsync(u => u.UserID == id);
            if (user == null) return NotFound();

            // Lấy danh sách công ty để Admin có thể gán User vào công ty nếu cần
            ViewBag.Companies = await _context.Companies.ToListAsync();
            return View(user);
        }

        // [POST] Lưu thay đổi
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditUser(int id, string FullName, string Role, int? CompanyID)
        {
            var userInDb = await _context.Users.FindAsync(id);
            if (userInDb == null) return NotFound();

            // Chỉ cập nhật các trường cần thiết, tuyệt đối không đụng vào PasswordHash
            userInDb.FullName = FullName;
            userInDb.Role = Role;
            
            bool isPro = Request.Form["IsPro"] == "true";
            userInDb.IsPro = isPro;
            if (isPro)
            {
                // Tự động thiết lập thời hạn Pro là 1 tháng sau kể từ hiện tại
                userInDb.ProExpirationDate = DateTime.Now.AddMonths(1);
            }
            else
            {
                // Xóa ngày hết hạn Pro nếu tắt chế độ Pro
                userInDb.ProExpirationDate = null;
            }

            userInDb.CompanyID = (Role == "Recruiter") ? CompanyID : null;

            try
            {
                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật người dùng thành công!";
                return RedirectToAction(nameof(Users));
            }
            catch (Exception)
            {
                ModelState.AddModelError("", "Có lỗi xảy ra khi lưu dữ liệu.");
                ViewBag.Companies = await _context.Companies.ToListAsync();
                return View(userInDb);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Feedbacks(int? page)
        {
            int pageSize = 10;
            int pageNumber = page ?? 1;

            var feedbacksQuery = await _context.SiteFeedbacks
                .Include(f => f.User)
                .OrderByDescending(f => f.UpdatedAt)
                .ToListAsync();

            var avgRating = feedbacksQuery.Any() ? feedbacksQuery.Average(f => f.Rating) : 0;
            var totalFeedbacks = feedbacksQuery.Count;

            ViewBag.AvgRating = Math.Round(avgRating, 1);
            ViewBag.TotalFeedbacks = totalFeedbacks;

            return View(feedbacksQuery.ToPagedList(pageNumber, pageSize));
        }

        public class JobJsonModel
        {
            public int job_id { get; set; }
            public string company_name { get; set; } = string.Empty;
        }



        // [GET] Danh sách việc làm
        public async Task<IActionResult> ManageJobs()
        {
            var jobs = await _context.Jobs
                .Include(j => j.Company)
                .OrderBy(j => j.Status == 0 ? 0 : 1) // Ưu tiên tin chờ duyệt lên đầu
                .ThenByDescending(j => j.CreatedAt)
                .ToListAsync();
            return View(jobs);
        }

        // [GET] Trang thêm việc làm mới
        [HttpGet]
        public async Task<IActionResult> CreateJob()
        {
            ViewBag.Companies = await _context.Companies.ToListAsync(); 
            
            return View();
        }

        // [POST] Xử lý thêm việc làm
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateJob(Job job)
        {
            if (ModelState.IsValid)
            {
                _context.Add(job);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đăng tin tuyển dụng mới thành công!";
                return RedirectToAction(nameof(ManageJobs));
            }
            ViewBag.Companies = await _context.Companies.ToListAsync();
            return View(job);
        }

        // [POST] Xóa việc làm an toàn trong Transaction, gỡ toàn bộ ràng buộc khóa ngoại (BIZ-04)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteJob(int id)
        {
            var job = await _context.Jobs.FindAsync(id);
            if (job == null) return Ok();

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                await DeleteJobsSafelyInTxAsync(new List<int> { id });
                await _context.SaveChangesAsync();
                await tx.CommitAsync();
                return Ok();
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                Console.WriteLine($"[Admin DeleteJob Error] JobID={id}: {ex.Message}");
                return StatusCode(500, new { success = false, message = "Không thể xóa tin tuyển dụng do lỗi ràng buộc dữ liệu." });
            }
        }

        /// <summary>
        /// BIZ-04: Xóa danh sách Jobs an toàn trong Transaction hiện tại:
        /// - Đặt NULL các tham chiếu trên dữ liệu cá nhân của ứng viên (Resumes, CoverLetters, InterviewSessions, CandidateInterviewEvents).
        /// - Xóa các bản ghi phụ thuộc trực tiếp vào Job (JobOffers, InterviewSchedules, Applications, Trackers, SavedJobs, CVMatchResults...).
        /// </summary>
        private async Task DeleteJobsSafelyInTxAsync(List<int> jobIds)
        {
            if (jobIds == null || jobIds.Count == 0) return;

            var applicationIds = await _context.Applications
                .Where(a => jobIds.Contains(a.JobID))
                .Select(a => a.ApplicationID)
                .ToListAsync();

            var trackerIds = await _context.ApplicationTrackers
                .Where(t => jobIds.Contains(t.JobID) || (t.ApplicationID.HasValue && applicationIds.Contains(t.ApplicationID.Value)))
                .Select(t => t.TrackerID)
                .ToListAsync();

            var scheduleIds = applicationIds.Count > 0
                ? await _context.InterviewSchedules
                    .Where(s => applicationIds.Contains(s.ApplicationID))
                    .Select(s => s.ScheduleID)
                    .ToListAsync()
                : new List<int>();

            // 1. Gỡ tham chiếu (= NULL) trên dữ liệu cá nhân của ứng viên để không mất dữ liệu của họ
            var linkedResumes = await _context.Resumes
                .Where(r => r.TargetJobID.HasValue && jobIds.Contains(r.TargetJobID.Value))
                .ToListAsync();
            foreach (var r in linkedResumes) r.TargetJobID = null;

            var linkedCoverLetters = await _context.CoverLetters
                .Where(cl => cl.JobId.HasValue && jobIds.Contains(cl.JobId.Value))
                .ToListAsync();
            foreach (var cl in linkedCoverLetters) cl.JobId = null;

            var linkedSessions = await _context.InterviewSessions
                .Where(s => s.JobID.HasValue && jobIds.Contains(s.JobID.Value))
                .ToListAsync();
            foreach (var s in linkedSessions) s.JobID = null;

            if (trackerIds.Count > 0 || scheduleIds.Count > 0)
            {
                var linkedEvents = await _context.CandidateInterviewEvents
                    .Where(e => (e.TrackerID.HasValue && trackerIds.Contains(e.TrackerID.Value))
                             || (e.SourceScheduleID.HasValue && scheduleIds.Contains(e.SourceScheduleID.Value)))
                    .ToListAsync();
                foreach (var ev in linkedEvents)
                {
                    if (ev.TrackerID.HasValue && trackerIds.Contains(ev.TrackerID.Value)) ev.TrackerID = null;
                    if (ev.SourceScheduleID.HasValue && scheduleIds.Contains(ev.SourceScheduleID.Value)) ev.SourceScheduleID = null;
                }
            }

            // 2. Xóa các bản ghi phụ thuộc trực tiếp theo thứ tự từ lá lên gốc
            if (trackerIds.Count > 0)
            {
                var notes = await _context.RecruitmentNotes.Where(n => trackerIds.Contains(n.TrackerID)).ToListAsync();
                if (notes.Count > 0) _context.RecruitmentNotes.RemoveRange(notes);

                var histories = await _context.ApplicationStatusHistories.Where(h => trackerIds.Contains(h.TrackerID)).ToListAsync();
                if (histories.Count > 0) _context.ApplicationStatusHistories.RemoveRange(histories);

                var trackers = await _context.ApplicationTrackers.Where(t => trackerIds.Contains(t.TrackerID)).ToListAsync();
                if (trackers.Count > 0) _context.ApplicationTrackers.RemoveRange(trackers);
            }

            if (applicationIds.Count > 0)
            {
                var offers = await _context.JobOffers.Where(o => applicationIds.Contains(o.ApplicationID)).ToListAsync();
                if (offers.Count > 0) _context.JobOffers.RemoveRange(offers);

                var schedules = await _context.InterviewSchedules.Where(s => applicationIds.Contains(s.ApplicationID)).ToListAsync();
                if (schedules.Count > 0) _context.InterviewSchedules.RemoveRange(schedules);

                var apps = await _context.Applications.Where(a => applicationIds.Contains(a.ApplicationID)).ToListAsync();
                if (apps.Count > 0) _context.Applications.RemoveRange(apps);
            }

            var savedJobs = await _context.SavedJobs.Where(s => jobIds.Contains(s.JobId)).ToListAsync();
            if (savedJobs.Count > 0) _context.SavedJobs.RemoveRange(savedJobs);

            var matchResults = await _context.CVMatchResults.Where(m => jobIds.Contains(m.JobID)).ToListAsync();
            if (matchResults.Count > 0) _context.CVMatchResults.RemoveRange(matchResults);

            var preps = await _context.RecruiterInterviewPreps.Where(p => jobIds.Contains(p.JobID)).ToListAsync();
            if (preps.Count > 0) _context.RecruiterInterviewPreps.RemoveRange(preps);

            var jobs = await _context.Jobs.Where(j => jobIds.Contains(j.JobID)).ToListAsync();
            if (jobs.Count > 0) _context.Jobs.RemoveRange(jobs);
        }
        
        // 1. Trang quản lý Jobs
        public async Task<IActionResult> Jobs(int page = 1)
        {
            int pageSize = 10;
            var query = _context.Jobs.Include(j => j.Company);

            int totalJobs = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalJobs / pageSize);

            var jobs = await query
                .OrderBy(j => j.Status == 0 ? 0 : 1) // Ưu tiên tin chờ duyệt lên đầu
                .ThenByDescending(j => j.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var vm = new AdminDashboardVM
            {
                Jobs = jobs,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalUsers = await _context.Users.CountAsync(),
                TotalCompanies = await _context.Companies.CountAsync(),
                TotalJobs = totalJobs,
                TotalResumes = await _context.Resumes.CountAsync()
            };

            ViewBag.Companies = await _context.Companies.ToListAsync();

            return View(vm);
        }

        // 2. Trang quản lý Mẫu CV (Chuyển hướng sang quản lý Mẫu CV Canvas chính thức)
        public IActionResult Templates()
        {
            return RedirectToAction(nameof(CanvasTemplates));
        }



        // --- QUẢN LÝ VUE CV ---

        public async Task<IActionResult> VueTemplates(int page = 1)
        {
            int pageSize = 5;
            var query = _context.VueTemplates.AsQueryable();

            int totalTemplates = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalTemplates / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            else if (page > totalPages) page = totalPages;

            var templates = await query
                .OrderByDescending(t => t.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var vm = new AdminDashboardVM
            {
                VueTemplates = templates,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalUsers = await _context.Users.CountAsync(),
                TotalCompanies = await _context.Companies.CountAsync(),
                TotalJobs = await _context.Jobs.CountAsync(),
                TotalResumes = await _context.Resumes.CountAsync()
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateVueCV(VueTemplate template, IFormFile? uploadImage, string[] selectedCategories)
        {
            if (selectedCategories != null && selectedCategories.Length > 0)
            {
                template.Category = string.Join(", ", selectedCategories);
            }

            if (ModelState.IsValid)
            {
                try
                {
                    // Kiểm tra xem file .vue có tồn tại trong thư mục templates không (Hỗ trợ Case-Insensitive cho Linux)
                    string componentName = template.ComponentName?.Trim() ?? "";
                    string componentFile = componentName.EndsWith(".vue", StringComparison.OrdinalIgnoreCase) ? componentName : componentName + ".vue";
                    string templateDir = Path.Combine(_webHost.ContentRootPath, "CVBuilderApp", "src", "templates");
                    string templatePath = Path.Combine(templateDir, componentFile);

                    bool fileExists = System.IO.File.Exists(templatePath);
                    if (!fileExists && Directory.Exists(templateDir))
                    {
                        var existingFiles = Directory.GetFiles(templateDir);
                        fileExists = existingFiles.Any(f => Path.GetFileName(f).Equals(componentFile, StringComparison.OrdinalIgnoreCase));
                    }

                    if (!fileExists)
                    {
                        TempData["Error"] = $"Cảnh báo: File component '{componentFile}' không tồn tại trong thư mục templates. Vui lòng tạo file trước!";
                        return RedirectToAction(nameof(VueTemplates));
                    }

                    if (uploadImage != null && uploadImage.Length > 0)
                    {
                        var imgCheck = FileSecurityHelper.ValidateImage(uploadImage, 2 * 1024 * 1024);
                        if (!imgCheck.IsValid)
                        {
                            TempData["Error"] = imgCheck.ErrorMessage;
                            return RedirectToAction(nameof(VueTemplates));
                        }

                        var baseUploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config, _webHost.ContentRootPath);
                        string folder = Path.Combine(baseUploadsFolder, "images", "templates");
                        if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

                        string fileName = "vue_" + Guid.NewGuid().ToString("N").Substring(0, 8) + imgCheck.SafeExtension;
                        string filePath = Path.Combine(folder, fileName);

                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await uploadImage.CopyToAsync(stream);
                        }

                        template.ThumbnailUrl = "/images/templates/" + fileName;
                    }

                    template.CreatedAt = DateTime.Now;
                    _context.VueTemplates.Add(template);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Thêm mẫu Vue CV mới thành công!";
                    return RedirectToAction(nameof(VueTemplates));
                }
                catch (Exception ex)
                {
                    TempData["Error"] = AppRuntimeHelper.FormatClientError("Đã xảy ra lỗi hệ thống.", ex, "AdminController");
                }
            }
            
            TempData["Error"] = "Dữ liệu không hợp lệ, vui lòng kiểm tra lại.";
            return RedirectToAction(nameof(VueTemplates));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleVueTemplateStatus(int id)
        {
            var template = await _context.VueTemplates.FindAsync(id);
            if (template == null) return NotFound();

            template.IsActive = !template.IsActive;
            await _context.SaveChangesAsync();
            return Ok();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteVueTemplate(int id)
        {
            var template = await _context.VueTemplates.FindAsync(id);
            if (template != null)
            {
                _context.VueTemplates.Remove(template);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã xóa mẫu Vue CV thành công!";
            }
            return RedirectToAction(nameof(VueTemplates));
        }

        [HttpGet]
        public async Task<IActionResult> EditVueCV(int id, string? returnUrl = null)
        {
            var template = await _context.VueTemplates.FindAsync(id);
            if (template == null) return NotFound();
            ViewBag.ReturnUrl = returnUrl;
            return View(template);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditVueCV(int id, VueTemplate template, IFormFile? uploadImage, string[] selectedCategories, string? returnUrl = null)
        {
            if (id != template.Id) return NotFound();

            if (selectedCategories != null && selectedCategories.Length > 0)
            {
                template.Category = string.Join(", ", selectedCategories);
            }
            else 
            {
                template.Category = ""; // Reset if none selected
            }

            if (ModelState.IsValid)
            {
                try
                {
                    // Kiểm tra file vật lý (Hỗ trợ Case-Insensitive cho Linux)
                    string componentName = template.ComponentName?.Trim() ?? "";
                    string componentFile = componentName.EndsWith(".vue", StringComparison.OrdinalIgnoreCase) ? componentName : componentName + ".vue";
                    string templateDir = Path.Combine(_webHost.ContentRootPath, "CVBuilderApp", "src", "templates");
                    string templatePath = Path.Combine(templateDir, componentFile);

                    bool fileExists = System.IO.File.Exists(templatePath);
                    if (!fileExists && Directory.Exists(templateDir))
                    {
                        var existingFiles = Directory.GetFiles(templateDir);
                        fileExists = existingFiles.Any(f => Path.GetFileName(f).Equals(componentFile, StringComparison.OrdinalIgnoreCase));
                    }

                    if (!fileExists)
                    {
                        ModelState.AddModelError("ComponentName", $"File '{componentFile}' không tồn tại trong source code.");
                        return View(template);
                    }

                    if (uploadImage != null && uploadImage.Length > 0)
                    {
                        var imgCheck = FileSecurityHelper.ValidateImage(uploadImage, 2 * 1024 * 1024);
                        if (!imgCheck.IsValid)
                        {
                            ModelState.AddModelError("", imgCheck.ErrorMessage ?? "Ảnh thumbnail không hợp lệ.");
                            return View(template);
                        }

                        var baseUploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config, _webHost.ContentRootPath);
                        string folder = Path.Combine(baseUploadsFolder, "images", "templates");
                        if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

                        string fileName = "vue_" + Guid.NewGuid().ToString("N").Substring(0, 8) + imgCheck.SafeExtension;
                        string filePath = Path.Combine(folder, fileName);

                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await uploadImage.CopyToAsync(stream);
                        }

                        template.ThumbnailUrl = "/images/templates/" + fileName;
                    }

                    _context.Update(template);
                    await _context.SaveChangesAsync();
                    
                    TempData["Success"] = "Cập nhật mẫu Vue CV thành công!";
                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
                    return RedirectToAction(nameof(VueTemplates));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", "Lỗi hệ thống: " + ex.Message);
                }
            }
            ViewBag.ReturnUrl = returnUrl;
            return View(template);
        }

        // --- KẾT THÚC QUẢN LÝ VUE CV ---

        // 1. Danh sách công ty
        public async Task<IActionResult> Companies(int page = 1)
        {
            int pageSize = 8;
            var query = _context.Companies.AsQueryable();

            int totalCompanies = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalCompanies / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            else if (page > totalPages) page = totalPages;

            var companies = await query
                .OrderByDescending(c => c.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var vm = new AdminDashboardVM
            {
                Companies = companies,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalUsers = await _context.Users.CountAsync(),
                TotalCompanies = totalCompanies,
                TotalJobs = await _context.Jobs.CountAsync(),
                TotalResumes = await _context.Resumes.CountAsync()
            };

            // Nạp thêm danh sách yêu cầu HR gia nhập công ty đang chờ duyệt (SEC-02)
            ViewBag.PendingCompanyJoinRequests = await _context.CompanyJoinRequests
                .Include(r => r.User)
                .Include(r => r.Company)
                .Where(r => r.Status == 0)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            return View(vm);
        }

        // 2. Thêm công ty (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCompany(Company company)
        {
            if (ModelState.IsValid)
            {
                _context.Add(company);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Thêm công ty thành công!";
            }
            return RedirectToAction(nameof(Companies));
        }

        // 3. Sửa công ty (POST) — BIZ-04: Dùng DTO whitelist chống Over-posting (giữ nguyên OwnerUserID)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCompany(AdminEditCompanyDto dto)
        {
            if (dto == null || dto.CompanyID <= 0 || string.IsNullOrWhiteSpace(dto.Name))
            {
                TempData["Error"] = "Thông tin công ty không hợp lệ.";
                return RedirectToAction(nameof(Companies));
            }

            var existing = await _context.Companies.FindAsync(dto.CompanyID);
            if (existing == null)
            {
                TempData["Error"] = "Không tìm thấy công ty cần cập nhật.";
                return RedirectToAction(nameof(Companies));
            }

            existing.Name = dto.Name.Trim();
            existing.Website = string.IsNullOrWhiteSpace(dto.Website) ? null : dto.Website.Trim();
            existing.LogoUrl = string.IsNullOrWhiteSpace(dto.LogoUrl) ? null : dto.LogoUrl.Trim();
            existing.Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim();
            existing.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();

            await _context.SaveChangesAsync();
            TempData["Success"] = "Cập nhật thông tin thành công!";
            return RedirectToAction(nameof(Companies));
        }

        // 4. Xóa công ty và gỡ toàn bộ khóa ngoại an toàn trong Transaction (BIZ-04)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCompany(int id)
        {
            var company = await _context.Companies.FindAsync(id);
            if (company == null)
            {
                return RedirectToAction(nameof(Companies));
            }

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Xóa an toàn tất cả Jobs và bản ghi phụ thuộc thuộc công ty này
                var companyJobIds = await _context.Jobs
                    .Where(j => j.CompanyID == id)
                    .Select(j => j.JobID)
                    .ToListAsync();
                await DeleteJobsSafelyInTxAsync(companyJobIds);

                // 2. Gỡ CompanyID khỏi tất cả User đang gắn với công ty (giữ nguyên tài khoản)
                var companyUsers = await _context.Users.Where(u => u.CompanyID == id).ToListAsync();
                foreach (var u in companyUsers)
                {
                    u.CompanyID = null;
                }

                // 3. Xóa các yêu cầu gia nhập công ty thuộc công ty này
                var joinReqs = await _context.CompanyJoinRequests.Where(r => r.CompanyID == id).ToListAsync();
                if (joinReqs.Count > 0) _context.CompanyJoinRequests.RemoveRange(joinReqs);

                // 4. Xóa công ty
                _context.Companies.Remove(company);
                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                TempData["Success"] = "Đã xóa công ty và gỡ liên kết toàn bộ dữ liệu liên quan!";
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                Console.WriteLine($"[Admin DeleteCompany Error] CompanyID={id}: {ex.Message}");
                TempData["Error"] = "Không thể xóa công ty do lỗi ràng buộc dữ liệu.";
            }

            return RedirectToAction(nameof(Companies));
        }

        // ==========================================
        //  Quản lý Cấu hình AI Gemini
        // ==========================================
        
        [HttpGet]
        public async Task<IActionResult> GeminiConfig()
        {
            var config = await _context.GeminiConfigs.FirstOrDefaultAsync(c => c.Id == 1);
            if (config == null) 
            {
                // Nếu chưa có, tạo mặc định (đề phòng Seed data chưa chạy)
                config = new GeminiConfig();
                _context.GeminiConfigs.Add(config);
                await _context.SaveChangesAsync();
            }
            else
            {
                // Tự động Migration: nếu API key cũ đang lưu dạng plain text, tự động mã hóa và lưu đè vào DB
                bool needsMigration = false;
                if (!string.IsNullOrEmpty(config.ApiKey) && !config.ApiKey.StartsWith("ENC:"))
                {
                    config.ApiKey = _encryptionService.Encrypt(config.ApiKey);
                    needsMigration = true;
                }
                if (!string.IsNullOrEmpty(config.GroqApiKey) && !config.GroqApiKey.StartsWith("ENC:"))
                {
                    config.GroqApiKey = _encryptionService.Encrypt(config.GroqApiKey);
                    needsMigration = true;
                }
                if (!string.IsNullOrEmpty(config.ChatbotApiKey) && !config.ChatbotApiKey.StartsWith("ENC:"))
                {
                    config.ChatbotApiKey = _encryptionService.Encrypt(config.ChatbotApiKey);
                    needsMigration = true;
                }
                if (!string.IsNullOrEmpty(config.DeepSeekApiKey) && !config.DeepSeekApiKey.StartsWith("ENC:"))
                {
                    config.DeepSeekApiKey = _encryptionService.Encrypt(config.DeepSeekApiKey);
                    needsMigration = true;
                }
                if (!string.IsNullOrEmpty(config.GrokApiKey) && !config.GrokApiKey.StartsWith("ENC:"))
                {
                    config.GrokApiKey = _encryptionService.Encrypt(config.GrokApiKey);
                    needsMigration = true;
                }
                if (!string.IsNullOrEmpty(config.ClaudeApiKey) && !config.ClaudeApiKey.StartsWith("ENC:"))
                {
                    config.ClaudeApiKey = _encryptionService.Encrypt(config.ClaudeApiKey);
                    needsMigration = true;
                }
                if (!string.IsNullOrEmpty(config.GitHubApiKey) && !config.GitHubApiKey.StartsWith("ENC:"))
                {
                    config.GitHubApiKey = _encryptionService.Encrypt(config.GitHubApiKey);
                    needsMigration = true;
                }
                
                if (needsMigration)
                {
                    await _context.SaveChangesAsync();
                }
            }

            // Giải mã trước khi hiển thị lên Form của Admin để sửa dễ dàng
            var displayConfig = new GeminiConfig
            {
                Id = config.Id,
                ApiKey = _encryptionService.Decrypt(config.ApiKey ?? string.Empty),
                GroqApiKey = _encryptionService.Decrypt(config.GroqApiKey ?? string.Empty),
                DeepSeekApiKey = _encryptionService.Decrypt(config.DeepSeekApiKey ?? string.Empty),
                GrokApiKey = _encryptionService.Decrypt(config.GrokApiKey ?? string.Empty),
                ClaudeApiKey = _encryptionService.Decrypt(config.ClaudeApiKey ?? string.Empty),
                GitHubApiKey = _encryptionService.Decrypt(config.GitHubApiKey ?? string.Empty),
                ChatbotApiKey = _encryptionService.Decrypt(config.ChatbotApiKey ?? string.Empty),
                ModelName = AiProviderCatalog.NormalizeForTier(config.ModelName, isPro: false),
                Temperature = config.Temperature,
                MaxOutputTokens = config.MaxOutputTokens,
                ProModelName = AiProviderCatalog.NormalizeForTier(config.ProModelName, isPro: true),
                ProTemperature = config.ProTemperature,
                ProMaxOutputTokens = config.ProMaxOutputTokens,
                EnableCloudFallback = config.EnableCloudFallback,
                SystemInstruction = config.SystemInstruction,
                ChatbotSystemInstruction = config.ChatbotSystemInstruction,
                SkillTemplate = config.SkillTemplate,
                SummaryTemplate = config.SummaryTemplate,
                GrammarTemplate = config.GrammarTemplate,
                UserRateLimit = config.UserRateLimit,
                ProUserRateLimit = config.ProUserRateLimit,
                TotalTokensUsed = config.TotalTokensUsed,
                TopCandidatesCount = config.TopCandidatesCount,
                FallbackOrderJson = LlmTelemetryContext.NormalizeFallbackOrderCsv(config.FallbackOrderJson)
            };

            // Lấy thêm Usage Tracker cho View
            var today = DateTime.Today;
            var tokensGemini = await _context.AILogs
                .Where(l => l.CreatedAt.Date == today && (l.ApiProvider == "Gemini" || l.ApiProvider == null))
                .SumAsync(l => (int?)l.UsedTokens) ?? 0;

            var tokensGroq = await _context.AILogs
                .Where(l => l.CreatedAt.Date == today && l.ApiProvider == "Groq")
                .SumAsync(l => (int?)l.UsedTokens) ?? 0;

            var tokensOther = await _context.AILogs
                .Where(l => l.CreatedAt.Date == today && l.ApiProvider != null && l.ApiProvider != "Gemini" && l.ApiProvider != "Groq")
                .SumAsync(l => (int?)l.UsedTokens) ?? 0;

            var callsToday = await _context.AILogs
                .Where(l => l.CreatedAt.Date == today)
                .CountAsync();

            ViewBag.TokensGemini = tokensGemini;
            ViewBag.TokensGroq = tokensGroq;
            ViewBag.TokensOther = tokensOther;
            ViewBag.CallsToday = callsToday;

            // Tổng token tích lũy toàn thời gian (lấy từ AILogs cho chính xác)
            var totalTokensAll = await _context.AILogs.SumAsync(l => (long?)l.UsedTokens) ?? 0L;
            var ivConfig = await _interviewConfigService.GetAsync();
            ViewBag.TotalTokensAll = totalTokensAll;
            ViewBag.InterviewConfig = ivConfig;

            return View(displayConfig);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateConfig(GeminiConfig model)
        {
            var config = await _context.GeminiConfigs.FirstOrDefaultAsync(c => c.Id == 1);
            if (config != null)
            {
                // Cập nhật giá trị và mã hóa AES toàn bộ API Keys nhạy cảm trước khi lưu
                config.ApiKey = _encryptionService.Encrypt(model.ApiKey ?? string.Empty);
                config.GroqApiKey = _encryptionService.Encrypt(model.GroqApiKey ?? string.Empty);
                config.DeepSeekApiKey = _encryptionService.Encrypt(model.DeepSeekApiKey ?? string.Empty);
                config.GrokApiKey = _encryptionService.Encrypt(model.GrokApiKey ?? string.Empty);
                config.ClaudeApiKey = _encryptionService.Encrypt(model.ClaudeApiKey ?? string.Empty);
                config.GitHubApiKey = _encryptionService.Encrypt(model.GitHubApiKey ?? string.Empty);
                config.ChatbotApiKey = _encryptionService.Encrypt(model.ChatbotApiKey ?? string.Empty); // Key riêng cho chatbox

                // Khóa cứng Tier FREE chỉ chấp nhận nhóm nhà cung cấp miễn phí (Local Ollama, Groq, Gemini)
                var rawFreeSpec = AiProviderCatalog.ParseModelSpec(model.ModelName, isPro: false);
                if (!AiProviderCatalog.IsAllowedForFreeTier(rawFreeSpec.Provider))
                {
                    TempData["Warning"] = "Tier FREE chỉ cho phép chọn nhóm miễn phí (Local Ollama, Groq, Google Gemini). Hệ thống đã tự chuẩn hóa cấu hình Tier FREE.";
                }

                // Chuẩn hóa định dạng provider::modelId cho cả FREE và PRO
                config.ModelName = AiProviderCatalog.NormalizeForTier(model.ModelName, isPro: false);
                config.Temperature = model.Temperature;
                config.MaxOutputTokens = model.MaxOutputTokens;
                
                // Cập nhật cấu hình Pro & chính sách dự phòng Cloud AI (Groq)
                config.ProModelName = AiProviderCatalog.NormalizeForTier(model.ProModelName, isPro: true);
                config.ProTemperature = model.ProTemperature;
                config.ProMaxOutputTokens = model.ProMaxOutputTokens;
                config.ProUserRateLimit = model.ProUserRateLimit;
                config.EnableCloudFallback = model.EnableCloudFallback;
                config.FallbackOrderJson = LlmTelemetryContext.NormalizeFallbackOrderCsv(model.FallbackOrderJson);

                config.SystemInstruction = model.SystemInstruction;
                config.ChatbotSystemInstruction = model.ChatbotSystemInstruction;
                config.SkillTemplate = model.SkillTemplate;
                config.SummaryTemplate = model.SummaryTemplate;
                config.GrammarTemplate = model.GrammarTemplate;
                config.UserRateLimit = model.UserRateLimit;
                if (model.TopCandidatesCount > 0)
                {
                    config.TopCandidatesCount = model.TopCandidatesCount;
                }

                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã lưu cài đặt AI đa nhà cung cấp và mã hóa API Key thành công!";
            }
            return RedirectToAction(nameof(GeminiConfig));
        }

        /// <summary>
        /// Quét danh sách model đã cài trên Ollama Local (/api/tags), bỏ qua model embedding nội bộ smartcv-ats*.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ScanOllamaModels()
        {
            string baseUrl = AppRuntimeHelper.GetOllamaBaseUrl(_config).TrimEnd('/');
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
                using var resp = await http.GetAsync($"{baseUrl}/api/tags");
                if (!resp.IsSuccessStatusCode)
                {
                    return Ok(new
                    {
                        success = true,
                        online = false,
                        models = Array.Empty<object>(),
                        errorMessage = $"Ollama trả về HTTP {(int)resp.StatusCode} tại {baseUrl}."
                    });
                }

                string raw = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(raw);
                var list = new List<object>();
                if (doc.RootElement.TryGetProperty("models", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var m in arr.EnumerateArray())
                    {
                        string name = m.TryGetProperty("name", out var nEl) ? (nEl.GetString() ?? "").Trim() : "";
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        // Bỏ qua model nhúng/nội bộ chuyên cho ATS matching
                        if (name.StartsWith("smartcv-ats", StringComparison.OrdinalIgnoreCase)) continue;
                        long bytes = m.TryGetProperty("size", out var sEl) && sEl.TryGetInt64(out var sv) ? sv : 0;
                        string sizeLabel = bytes > 0 ? $"{bytes / 1_073_741_824.0:0.0} GB" : "";
                        list.Add(new { name, sizeLabel });
                    }
                }

                return Ok(new { success = true, online = true, baseUrl, models = list, errorMessage = (string?)null });
            }
            catch (Exception ex)
            {
                return Ok(new
                {
                    success = true,
                    online = false,
                    baseUrl,
                    models = Array.Empty<object>(),
                    errorMessage = $"Không kết nối được Ollama tại {baseUrl}: {ex.Message}"
                });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetAIUsageStats()
        {
            var today = DateTime.Today;
            var tokensGemini = await _context.AILogs
                .Where(l => l.CreatedAt.Date == today && (l.ApiProvider == "Gemini" || l.ApiProvider == null))
                .SumAsync(l => (int?)l.UsedTokens) ?? 0;

            var tokensGroq = await _context.AILogs
                .Where(l => l.CreatedAt.Date == today && l.ApiProvider == "Groq")
                .SumAsync(l => (int?)l.UsedTokens) ?? 0;

            var tokensOther = await _context.AILogs
                .Where(l => l.CreatedAt.Date == today && l.ApiProvider != null && l.ApiProvider != "Gemini" && l.ApiProvider != "Groq")
                .SumAsync(l => (int?)l.UsedTokens) ?? 0;

            var callsToday = await _context.AILogs
                .Where(l => l.CreatedAt.Date == today)
                .CountAsync();

            var totalTokensAll = await _context.AILogs.SumAsync(l => (long?)l.UsedTokens) ?? 0L;

            return Json(new { 
                success = true, 
                callsToday = callsToday, 
                tokensGemini = tokensGemini, 
                tokensGroq = tokensGroq,
                tokensOther = tokensOther,
                totalTokensAll = totalTokensAll.ToString("N0") 
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TestGemini([FromBody] System.Text.Json.JsonElement payload)
        {
            try 
            {
                string? prompt = payload.TryGetProperty("prompt", out var pEl) ? pEl.GetString() : null;
                bool isPro = payload.TryGetProperty("isPro", out var proEl) && proEl.ValueKind == System.Text.Json.JsonValueKind.True;

                if (string.IsNullOrWhiteSpace(prompt))
                    return Json(new { success = false, answer = "Vui lòng nhập nội dung." });

                var aiResult = await _aiService.GenerateContentWithMetadataAsync(prompt, isPro: isPro);
                var snap = LlmTelemetryContext.TakeLastUsage();

                // Ghi nhận telemetry thật của lượt test Playground vào AILogs để phản ánh tức thì trên Tab 2 Giám sát
                try
                {
                    int pTok = aiResult.PromptTokens > 0 ? aiResult.PromptTokens : (snap?.PromptTokens ?? 0);
                    int cTok = aiResult.CompletionTokens > 0 ? aiResult.CompletionTokens : (snap?.CompletionTokens ?? 0);
                    int totalTok = pTok + cTok;
                    int? adminId = int.TryParse(User.FindFirst("UserID")?.Value, out int uid) && uid > 0 ? uid : null;
                    _context.AILogs.Add(new AILog
                    {
                        UserID = adminId,
                        RequestType = "admin_playground",
                        InputText = prompt.Length > 1000 ? prompt[..1000] : prompt,
                        OutputText = aiResult.IsError ? string.Empty : (aiResult.Content.Length > 2000 ? aiResult.Content[..2000] : aiResult.Content),
                        UsedTokens = totalTok,
                        ApiProvider = string.IsNullOrWhiteSpace(aiResult.Provider) ? (snap?.Provider ?? "AI") : aiResult.Provider,
                        ModelName = string.IsNullOrWhiteSpace(aiResult.ModelId) ? snap?.ModelName : aiResult.ModelId,
                        PromptTokens = pTok,
                        CompletionTokens = cTok,
                        LatencyMs = (int)aiResult.LatencyMs,
                        EstimatedCostUsd = aiResult.EstimatedCostUsd > 0 ? aiResult.EstimatedCostUsd : (snap?.EstimatedCostUsd ?? 0m),
                        IsSuccess = !aiResult.IsError,
                        ErrorMessage = aiResult.IsError ? (aiResult.Content.Length > 500 ? aiResult.Content[..500] : aiResult.Content) : null,
                        CreatedAt = DateTime.Now
                    });
                    if (!aiResult.IsError && totalTok > 0)
                    {
                        var cfgRow = await _context.GeminiConfigs.FirstOrDefaultAsync(c => c.Id == 1);
                        if (cfgRow != null) cfgRow.TotalTokensUsed += totalTok;
                    }
                    await _context.SaveChangesAsync();
                }
                catch { /* Không chặn kết quả Playground nếu lỗi ghi log */ }

                return Json(new
                {
                    success = !aiResult.IsError,
                    answer = aiResult.Content,
                    tier = isPro ? "PRO" : "FREE",
                    provider = aiResult.ProviderLabel,
                    latencyMs = aiResult.LatencyMs,
                    promptTokens = aiResult.PromptTokens,
                    completionTokens = aiResult.CompletionTokens
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, answer = AppRuntimeHelper.FormatClientError("Không thể kiểm thử kết nối AI lúc này.", ex, "Admin.TestGemini") });
            }
        }

        /// <summary>
        /// Kiểm tra trực tiếp kết nối & tính hợp lệ API Key của từng nhà cung cấp (Gemini, Groq, DeepSeek, Grok, Claude, Ollama)
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TestProviderKey([FromBody] System.Text.Json.JsonElement payload)
        {
            try
            {
                string provider = payload.TryGetProperty("provider", out var prEl) ? (prEl.GetString() ?? "") : "";
                string? apiKey = payload.TryGetProperty("apiKey", out var kEl) ? kEl.GetString() : null;
                string? modelId = payload.TryGetProperty("modelId", out var mEl) ? mEl.GetString() : null;

                var result = await _aiService.TestProviderConnectionAsync(provider, apiKey, modelId);
                return Json(new
                {
                    success = result.Success,
                    provider = result.Provider,
                    modelId = result.ModelId,
                    latencyMs = result.LatencyMs,
                    message = result.Message,
                    replyPreview = result.ReplyPreview
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi kiểm tra kết nối nhà cung cấp AI.", ex, "Admin.TestProvider") });
            }
        }

        /// <summary>
        /// Cung cấp số liệu giám sát Model AI & tài nguyên hệ thống (24h / 7d / 30d) cho Tab 2 trên /Admin/GeminiConfig.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> AiMonitorData(string range = "24h")
        {
            try
            {
                var data = await _telemetryService.GetDashboardAsync(range, HttpContext.RequestAborted);
                return Json(new { success = true, data });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Không thể tải số liệu giám sát AI.", ex, "Admin.AiMonitorData") });
            }
        }

        /// <summary>
        /// Lưu cấu hình phỏng vấn động từ Tab 3 trên /Admin/GeminiConfig (có hiệu lực tức thì ở /Interview/Practice).
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveInterviewConfig([FromBody] InterviewConfigUpdateRequest? request)
        {
            if (request == null)
            {
                return BadRequest(new { success = false, message = "Dữ liệu cấu hình không hợp lệ." });
            }

            if (request.LevelDemoteThreshold >= request.LevelPromoteThreshold)
            {
                return BadRequest(new { success = false, message = "Điểm lùi bậc phải nhỏ hơn điểm thăng bậc." });
            }

            try
            {
                int? adminUserId = int.TryParse(User.FindFirst("UserID")?.Value, out int uid) && uid > 0 ? uid : null;
                var saved = await _interviewConfigService.SaveAsync(request, adminUserId, HttpContext.RequestAborted);
                return Json(new
                {
                    success = true,
                    message = "Đã lưu cấu hình phỏng vấn động. Thay đổi có hiệu lực tức thì!",
                    config = saved
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi khi lưu cấu hình phỏng vấn.", ex, "Admin.SaveInterviewConfig") });
            }
        }

        // ==========================================
        //  Quản lý Yêu cầu Nâng cấp Pro
        // ==========================================

        [HttpGet]
        public async Task<IActionResult> UpgradeRequests(int page = 1)
        {
            int pageSize = 10;
            var query = _context.UpgradeRequests.Include(r => r.User);

            int totalRequests = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalRequests / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            else if (page > totalPages) page = totalPages;

            var requestsList = await query
                .OrderByDescending(r => r.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var requests = new StaticPagedList<UpgradeRequest>(requestsList, page, pageSize, totalRequests);

            ViewBag.PendingCount = await _context.UpgradeRequests.CountAsync(r => r.Status == 0);
            return View(requests);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveUpgrade(int id)
        {
            var request = await _context.UpgradeRequests.Include(r => r.User).FirstOrDefaultAsync(r => r.Id == id);
            if (request == null) return NotFound();

            if (request.Status == 0) // Chỉ xử lý nếu đang chờ duyệt
            {
                request.Status = 1; // Đã duyệt
                request.DecisionDate = DateTime.Now;
                
                if (request.User != null)
                {
                    request.User.IsPro = true;
                    // BIZ-04: Cộng dồn 1 tháng thời hạn Pro (giống PayOS) để ProExpirationService theo dõi chính xác
                    var baseDate = (request.User.ProExpirationDate.HasValue && request.User.ProExpirationDate.Value > DateTime.Now)
                        ? request.User.ProExpirationDate.Value
                        : DateTime.Now;
                    request.User.ProExpirationDate = baseDate.AddMonths(1);
                }

                await _context.SaveChangesAsync();
                if (request.User != null)
                {
                    // PERF-01: Cập nhật ngay cache IsPro để phiên của người dùng nhận quyền Pro lập tức
                    SessionTracker.UpdateProStatus(request.User.UserID, true);
                }
                TempData["Success"] = $"Đã phê duyệt nâng cấp Pro cho {request.User?.FullName}";
            }

            return RedirectToAction(nameof(UpgradeRequests));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectUpgrade(int id, string? reason)
        {
            var request = await _context.UpgradeRequests.Include(r => r.User).FirstOrDefaultAsync(r => r.Id == id);
            if (request == null) return NotFound();

            if (request.Status == 0)
            {
                request.Status = 2; // Từ chối
                request.DecisionDate = DateTime.Now;
                request.Notes = reason;

                await _context.SaveChangesAsync();
                TempData["Success"] = $"Đã từ chối nâng cấp Pro cho {request.User?.FullName}";
            }

            return RedirectToAction(nameof(UpgradeRequests));
        }

        // 17. Giao diện Testing Dashboard của Admin
        [HttpGet]
        public IActionResult TestingDashboard()
        {
            return View();
        }

        // API Endpoint chạy Suite Hệ thống (OPS-02: chỉ cho phép chạy ở môi trường Development)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RunSystemTestSuite()
        {
            if (!_webHost.IsDevelopment())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Chức năng kiểm thử tự động chỉ được phép chạy ở môi trường Development." });
            }

            try
            {
                string localBaseUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
                var health = await _testRunner.RunSystemHealthSuiteAsync();
                var api = await _testRunner.RunApiVerificationSuiteAsync(localBaseUrl);
                var perf = await _testRunner.RunPerformanceSuiteAsync(localBaseUrl);

                var combined = new TestSuiteResult
                {
                    SuiteName = "System Health & API Check",
                    TestCases = health.TestCases.Concat(api.TestCases).Concat(perf.TestCases).ToList()
                };

                await _testRunner.SaveTestRunToDbAsync(combined);
                return Json(new { success = true, suite = combined });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi khi chạy kiểm thử hệ thống.", ex, "Admin.RunSystemTestSuite") });
            }
        }

        // API Endpoint chạy Suite E2E Playwright (OPS-02: chỉ cho phép chạy ở môi trường Development)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RunE2ETestSuite()
        {
            if (!_webHost.IsDevelopment())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Chức năng chạy Playwright E2E chỉ được phép thực thi ở môi trường Development." });
            }

            try
            {
                string localBaseUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
                var e2eResult = await _testRunner.RunE2EFlowSuiteAsync(localBaseUrl);
                return Json(new { success = true, suite = e2eResult });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi khi chạy Suite E2E Playwright.", ex, "Admin.RunE2ETestSuite") });
            }
        }

        // API Endpoint chạy một kịch bản E2E đơn lẻ (OPS-02: chỉ cho phép chạy ở môi trường Development)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RunSingleE2ETest(string scenarioName)
        {
            if (!_webHost.IsDevelopment())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Chức năng chạy Playwright E2E chỉ được phép thực thi ở môi trường Development." });
            }

            try
            {
                string localBaseUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
                var result = await _testRunner.RunSingleE2EFlowAsync(scenarioName, localBaseUrl);
                return Json(new { success = true, testCase = result });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi khi chạy kịch bản E2E Playwright.", ex, "Admin.RunSingleE2ETest") });
            }
        }

        // API Endpoint lưu kết quả toàn bộ lượt chạy E2E vào database (OPS-02: chỉ cho phép chạy ở môi trường Development)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveE2ETestRun([FromBody] TestSuiteResult suiteResult)
        {
            if (!_webHost.IsDevelopment())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Chức năng lưu kết quả E2E chỉ được phép thực thi ở môi trường Development." });
            }

            try
            {
                if (suiteResult == null || suiteResult.TestCases.Count == 0)
                {
                    return Json(new { success = false, message = "Dữ liệu kết quả trống." });
                }
                
                await _testRunner.SaveTestRunToDbAsync(suiteResult);
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Đã xảy ra lỗi khi xử lý yêu cầu quản trị.", ex, "AdminController") });
            }
        }

        // API Endpoint lấy lịch sử kiểm thử từ database
        [HttpGet]
        public async Task<IActionResult> GetTestHistory()
        {
            try
            {
                var history = await _testRunner.GetTestHistoryAsync();
                
                // Tránh lỗi tham chiếu vòng (Circular Reference) bằng cách chiếu sang đối tượng sạch
                var cleanHistory = history.Select(tr => new {
                    tr.TestRunID,
                    tr.ExecutionTime,
                    tr.SuiteName,
                    tr.TotalCases,
                    tr.PassedCases,
                    tr.FailedCases,
                    tr.AvgResponseTimeMs,
                    Details = tr.Details.Select(td => new {
                        td.TestCaseID,
                        td.TestRunID,
                        td.Name,
                        td.Method,
                        td.Url,
                        td.Status,
                        td.ResponseTimeMs,
                        td.ExpectedResult,
                        td.ActualResult,
                        td.ErrorMessage
                    }).ToList()
                }).ToList();

                return Json(new { success = true, history = cleanHistory });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Đã xảy ra lỗi khi xử lý yêu cầu quản trị.", ex, "AdminController") });
            }
        }

        // API Endpoint xóa một bản ghi kiểm thử
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteTestRun(int id)
        {
            try
            {
                var deleted = await _testRunner.DeleteTestRunAsync(id);
                return Json(new { success = deleted });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Đã xảy ra lỗi khi xử lý yêu cầu quản trị.", ex, "AdminController") });
            }
        }

        // API Endpoint lấy danh sách các bước kịch bản kiểm thử động
        [HttpGet]
        public async Task<IActionResult> GetTestSteps(string scenarioName)
        {
            try
            {
                var steps = await _context.TestSteps
                    .Where(s => s.ScenarioName == scenarioName)
                    .OrderBy(s => s.StepOrder)
                    .ToListAsync();
                return Json(new { success = true, steps = steps });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Đã xảy ra lỗi khi xử lý yêu cầu quản trị.", ex, "AdminController") });
            }
        }

        // API Endpoint lưu danh sách các bước kịch bản đã chỉnh sửa
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveTestSteps([FromBody] List<TestStep> steps)
        {
            try
            {
                if (steps == null || !steps.Any())
                {
                    return Json(new { success = false, message = "Dữ liệu bước kiểm thử không hợp lệ." });
                }

                // Lấy tên kịch bản từ phần tử đầu tiên
                string scenarioName = steps.First().ScenarioName;

                // Xóa tất cả các bước cũ của kịch bản này
                var oldSteps = await _context.TestSteps
                    .Where(s => s.ScenarioName == scenarioName)
                    .ToListAsync();
                _context.TestSteps.RemoveRange(oldSteps);

                // Thêm các bước mới
                int order = 1;
                foreach (var step in steps)
                {
                    step.StepID = 0; // Để EF tự sinh ID mới
                    step.StepOrder = order++;
                    
                    step.TargetSelector = string.IsNullOrEmpty(step.TargetSelector) ? null : step.TargetSelector.Trim();
                    step.Value = string.IsNullOrEmpty(step.Value) ? null : step.Value.Trim();
                    step.Description = string.IsNullOrEmpty(step.Description) ? null : step.Description.Trim();
                    
                    _context.TestSteps.Add(step);
                }

                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Đã xảy ra lỗi khi xử lý yêu cầu quản trị.", ex, "AdminController") });
            }
        }

        // ==========================================
        // QUẢN LÝ KHO MẪU CV CANVAS STUDIO (SMARTCV)
        // ==========================================

        [HttpGet]
        public async Task<IActionResult> CanvasTemplates(int page = 1)
        {
            int pageSize = 5;
            var query = _context.CanvasTemplates
                .OrderBy(t => t.SortOrder)
                .ThenBy(t => t.Id);

            int totalCount = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalCount / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            else if (page > totalPages) page = totalPages;

            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var resumeCounts = await _context.Resumes
                .Where(r => r.EditorType == "canvas" && r.CanvasTemplateId != null)
                .GroupBy(r => r.CanvasTemplateId!.Value)
                .Select(g => new { TemplateId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.TemplateId, g => g.Count);

            ViewBag.ResumeCounts = resumeCounts;
            ViewBag.TotalCanvasTemplates = totalCount;
            ViewBag.ActiveCanvasTemplates = await _context.CanvasTemplates.CountAsync(t => t.IsActive);

            var paged = new StaticPagedList<CanvasTemplate>(items, page, pageSize, totalCount);
            return View(paged);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCanvasTemplate(
            string TemplateName,
            string TemplateKey,
            string LayoutType,
            string AccentColor,
            int SortOrder,
            string? ThumbnailUrl,
            string? Description,
            bool IsActive,
            bool IsPremium,
            IFormFile? uploadImage,
            string[]? selectedCategories)
        {
            string cleanKey = Regex.Replace((TemplateKey ?? "").Trim().ToLowerInvariant(), @"[^a-z0-9\-]", "-").Trim('-');
            if (string.IsNullOrWhiteSpace(cleanKey) || string.IsNullOrWhiteSpace(TemplateName))
            {
                TempData["Error"] = "Tên mẫu và Mã định danh (TemplateKey) không được để trống.";
                return RedirectToAction(nameof(CanvasTemplates));
            }

            bool exists = await _context.CanvasTemplates.AnyAsync(t => t.TemplateKey == cleanKey);
            if (exists)
            {
                TempData["Error"] = $"Mã mẫu '{cleanKey}' đã tồn tại trong hệ thống.";
                return RedirectToAction(nameof(CanvasTemplates));
            }

            string category = (selectedCategories != null && selectedCategories.Length > 0)
                ? string.Join(", ", selectedCategories)
                : "Đa ngành nghề";
            string safeLayout = LayoutType == "two-column" ? "two-column" : "single-column";
            string safeAccent = !string.IsNullOrWhiteSpace(AccentColor) && AccentColor.StartsWith("#") ? AccentColor.Trim() : "#2563eb";
            string? finalThumbUrl = string.IsNullOrWhiteSpace(ThumbnailUrl) ? null : ThumbnailUrl.Trim();

            if (uploadImage != null && uploadImage.Length > 0)
            {
                string ext = Path.GetExtension(uploadImage.FileName).ToLowerInvariant();
                string[] allowedExts = { ".png", ".jpg", ".jpeg", ".webp" };
                if (!allowedExts.Contains(ext))
                {
                    TempData["Error"] = "Chỉ chấp nhận ảnh đại diện định dạng PNG, JPG hoặc WEBP.";
                    return RedirectToAction(nameof(CanvasTemplates));
                }

                string folder = Path.Combine(_webHost.WebRootPath, "images", "canvas-templates");
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

                string fileName = $"{cleanKey}_{Guid.NewGuid().ToString("N")[..6]}{ext}";
                string filePath = Path.Combine(folder, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await uploadImage.CopyToAsync(stream);
                }
                finalThumbUrl = $"/images/canvas-templates/{fileName}";
            }

            // Sao chép khung Blueprint chuẩn từ modern-minimalist.json (hoặc professional-two-column.json) để mẫu mới mở được ngay trong Studio
            string baseFile = safeLayout == "two-column" ? "professional-two-column.json" : "modern-minimalist.json";
            string basePath = Path.Combine(_webHost.ContentRootPath, "Data", "CanvasTemplates", baseFile);
            Newtonsoft.Json.Linq.JObject rootObj = System.IO.File.Exists(basePath)
                ? Newtonsoft.Json.Linq.JObject.Parse(await System.IO.File.ReadAllTextAsync(basePath))
                : new Newtonsoft.Json.Linq.JObject { ["schemaVersion"] = 2 };

            var metaObj = (rootObj["metadata"] as Newtonsoft.Json.Linq.JObject) ?? new Newtonsoft.Json.Linq.JObject();
            metaObj["templateKey"] = cleanKey;
            metaObj["templateName"] = TemplateName.Trim();
            metaObj["industryCategory"] = category;
            metaObj["layoutType"] = safeLayout;
            metaObj["accentColor"] = safeAccent;
            metaObj["description"] = Description?.Trim() ?? "";
            metaObj["isPremium"] = IsPremium;
            metaObj["sortOrder"] = SortOrder;
            if (!string.IsNullOrEmpty(finalThumbUrl)) metaObj["thumbnailUrl"] = finalThumbUrl;
            metaObj.Remove("isDeleted");
            rootObj["metadata"] = metaObj;

            if (rootObj["theme"] is Newtonsoft.Json.Linq.JObject themeObj)
            {
                themeObj["primaryColor"] = safeAccent;
            }

            string targetJsonPath = Path.Combine(_webHost.ContentRootPath, "Data", "CanvasTemplates", $"{cleanKey}.json");
            await System.IO.File.WriteAllTextAsync(targetJsonPath, rootObj.ToString(Newtonsoft.Json.Formatting.Indented));

            var entity = new CanvasTemplate
            {
                TemplateKey = cleanKey,
                TemplateName = TemplateName.Trim(),
                IndustryCategory = category,
                LayoutType = safeLayout,
                Badge = "Chuẩn ATS",
                Description = Description?.Trim(),
                PrimaryFont = metaObj["primaryFont"]?.ToString() ?? "Inter, sans-serif",
                AccentColor = safeAccent,
                ThumbnailSvg = metaObj["thumbnailSvg"]?.ToString(),
                ThumbnailUrl = finalThumbUrl,
                FeaturesJson = metaObj["features"]?.ToString(Newtonsoft.Json.Formatting.None),
                ThemeJson = rootObj["theme"]?.ToString(Newtonsoft.Json.Formatting.None),
                SampleDataJson = rootObj["sampleData"]?.ToString(Newtonsoft.Json.Formatting.None),
                BlueprintJson = rootObj["blueprint"]?.ToString(Newtonsoft.Json.Formatting.None),
                IsPremium = IsPremium,
                IsActive = IsActive,
                SortOrder = SortOrder,
                UsageCount = 0,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

            _context.CanvasTemplates.Add(entity);
            await _context.SaveChangesAsync();
            CanvasTemplateService.InvalidateCache();

            TempData["Success"] = $"Đã tạo mẫu CV Canvas '{TemplateName}' thành công! Bạn có thể mở mẫu trong Studio để tinh chỉnh bố cục và bấm Lưu Mẫu JSON.";
            return RedirectToAction(nameof(CanvasTemplates));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCanvasTemplate(
            int id,
            string TemplateName,
            string LayoutType,
            string AccentColor,
            int SortOrder,
            string? ThumbnailUrl,
            string? Description,
            bool IsActive,
            bool IsPremium,
            IFormFile? uploadImage,
            string[]? selectedCategories,
            string? returnUrl)
        {
            var tpl = await _context.CanvasTemplates.FindAsync(id);
            if (tpl == null) return NotFound();

            tpl.TemplateName = string.IsNullOrWhiteSpace(TemplateName) ? tpl.TemplateName : TemplateName.Trim();
            tpl.IndustryCategory = (selectedCategories != null && selectedCategories.Length > 0)
                ? string.Join(", ", selectedCategories)
                : "Đa ngành nghề";
            tpl.LayoutType = LayoutType == "two-column" ? "two-column" : "single-column";
            if (!string.IsNullOrWhiteSpace(AccentColor) && AccentColor.StartsWith("#"))
            {
                tpl.AccentColor = AccentColor.Trim();
            }
            tpl.Description = Description?.Trim();
            tpl.SortOrder = SortOrder;
            tpl.IsActive = IsActive;
            tpl.IsPremium = IsPremium;

            if (!string.IsNullOrWhiteSpace(ThumbnailUrl))
            {
                tpl.ThumbnailUrl = ThumbnailUrl.Trim();
            }

            if (uploadImage != null && uploadImage.Length > 0)
            {
                string ext = Path.GetExtension(uploadImage.FileName).ToLowerInvariant();
                string[] allowedExts = { ".png", ".jpg", ".jpeg", ".webp" };
                if (allowedExts.Contains(ext))
                {
                    string folder = Path.Combine(_webHost.WebRootPath, "images", "canvas-templates");
                    if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

                    string fileName = $"{tpl.TemplateKey}_{Guid.NewGuid().ToString("N")[..6]}{ext}";
                    string filePath = Path.Combine(folder, fileName);
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await uploadImage.CopyToAsync(stream);
                    }
                    tpl.ThumbnailUrl = $"/images/canvas-templates/{fileName}";
                }
            }

            tpl.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            CanvasTemplateService.InvalidateCache();

            // Đồng bộ ngược metadata sang file Data/CanvasTemplates/{key}.json để bền vững qua các lần khởi động lại
            await SyncCanvasTemplateMetadataToJsonAsync(tpl, isDeleted: false);

            TempData["Success"] = $"Đã cập nhật mẫu '{tpl.TemplateName}' thành công!";
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return RedirectToAction(nameof(CanvasTemplates));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleCanvasTemplateStatus(int id)
        {
            var tpl = await _context.CanvasTemplates.FindAsync(id);
            if (tpl == null) return NotFound();

            tpl.IsActive = !tpl.IsActive;
            tpl.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            CanvasTemplateService.InvalidateCache();
            return Ok(new { success = true, isActive = tpl.IsActive });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCanvasTemplate(int id)
        {
            var tpl = await _context.CanvasTemplates.FindAsync(id);
            if (tpl != null)
            {
                await SyncCanvasTemplateMetadataToJsonAsync(tpl, isDeleted: true);
                _context.CanvasTemplates.Remove(tpl);
                await _context.SaveChangesAsync();
                CanvasTemplateService.InvalidateCache();
                TempData["Success"] = $"Đã xóa mẫu CV Canvas '{tpl.TemplateName}' khỏi danh mục!";
            }
            return RedirectToAction(nameof(CanvasTemplates));
        }

        private async Task SyncCanvasTemplateMetadataToJsonAsync(CanvasTemplate tpl, bool isDeleted)
        {
            try
            {
                string jsonPath = Path.Combine(_webHost.ContentRootPath, "Data", "CanvasTemplates", $"{tpl.TemplateKey}.json");
                if (!System.IO.File.Exists(jsonPath)) return;

                var root = Newtonsoft.Json.Linq.JObject.Parse(await System.IO.File.ReadAllTextAsync(jsonPath));
                var meta = (root["metadata"] as Newtonsoft.Json.Linq.JObject) ?? new Newtonsoft.Json.Linq.JObject();
                meta["templateName"] = tpl.TemplateName;
                meta["industryCategory"] = tpl.IndustryCategory;
                meta["layoutType"] = tpl.LayoutType;
                meta["accentColor"] = tpl.AccentColor;
                meta["description"] = tpl.Description ?? "";
                meta["isPremium"] = tpl.IsPremium;
                meta["sortOrder"] = tpl.SortOrder;
                if (!string.IsNullOrWhiteSpace(tpl.ThumbnailUrl))
                {
                    meta["thumbnailUrl"] = tpl.ThumbnailUrl;
                }
                if (isDeleted)
                {
                    meta["isDeleted"] = true;
                }
                else
                {
                    meta.Remove("isDeleted");
                }
                root["metadata"] = meta;
                await System.IO.File.WriteAllTextAsync(jsonPath, root.ToString(Newtonsoft.Json.Formatting.Indented));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AdminController] Không thể đồng bộ metadata mẫu '{tpl.TemplateKey}': {ex.Message}");
            }
        }
    }

    /// <summary>
    /// DTO cập nhật thông tin Công ty cho Admin (BIZ-04: chống Over-posting ghi đè OwnerUserID).
    /// </summary>
    public class AdminEditCompanyDto
    {
        public int CompanyID { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Website { get; set; }
        public string? LogoUrl { get; set; }
        public string? Address { get; set; }
        public string? Description { get; set; }
    }
}