using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Hubs;
using DoAnCS.Services;
using Microsoft.AspNetCore.Authorization;
using System.Collections.Concurrent;
using System.Net;
using X.PagedList;
using X.PagedList.Extensions;

namespace DoAnCS.Controllers
{
    public class JobsController : BaseController
    {
        // BIZ-04: Khóa đồng bộ theo cặp (userId:jobId) chống tạo đơn trùng khi bấm đúp ApplyOneClick
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> _applyOneClickLocks = new();
        private static readonly string[] InactiveApplicationStatuses = { "Rejected", "Withdrawn", "DeclinedOffer" };

        private readonly AppDbContext _context;
        private readonly IHubContext<UserSessionHub> _hubContext;
        private readonly IEmailService _emailService;
        private readonly IBackgroundEmailQueue _emailQueue;
        private readonly IWebHostEnvironment _env;

        public JobsController(AppDbContext context, IHubContext<UserSessionHub> hubContext, IEmailService emailService, IBackgroundEmailQueue emailQueue, IWebHostEnvironment env)
        {
            _context = context;
            _hubContext = hubContext;
            _emailService = emailService;
            _emailQueue = emailQueue;
            _env = env;
        }

        // ==========================================
        // 1. DÀNH CHO TẤT CẢ (Ứng viên xem tin — PERF-05: Phân trang SQL)
        // ==========================================
        [AllowAnonymous] // Cho phép khách xem danh sách việc làm
        public async Task<IActionResult> Index(int page = 1, int pageSize = 20)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 50);

            var query = _context.Jobs
                .AsNoTracking()
                .Include(j => j.Company)
                .Where(j => j.Status == 1)
                .OrderByDescending(j => j.CreatedAt);

            int totalCount = await query.CountAsync();
            var jobs = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalPages = Math.Max(1, (int)Math.Ceiling((double)totalCount / pageSize));
            ViewBag.TotalJobs = totalCount;

            return View(jobs);
        }

        // ==========================================
        // 2. DÀNH CHO NHÀ TUYỂN DỤNG & ADMIN (Quản lý tin)
        // ==========================================
        [Authorize(Roles = "Recruiter,Admin")]
        public async Task<IActionResult> Manage(int page = 1)
        {
            // 1. Khởi tạo Query lấy kèm thông tin Công ty
            IQueryable<Job> query = _context.Jobs.Include(j => j.Company).Include(j => j.Applications);

            // 2. Kiểm tra quyền của người dùng đang đăng nhập
            if (User.IsInRole("Recruiter"))
            {
                // Lấy CompanyID từ Claim (đã lưu lúc đăng nhập)
                var companyIdClaim = User.FindFirst("CompanyID")?.Value;

                if (!string.IsNullOrEmpty(companyIdClaim))
                {
                    int currentCompanyId = int.Parse(companyIdClaim);
                    // CHỈ LẤY các tin thuộc công ty này
                    query = query.Where(j => j.CompanyID == currentCompanyId);
                }
                else
                {
                    // Nếu không tìm thấy CompanyID, trả về danh sách rỗng để bảo mật
                    return View(new StaticPagedList<Job>(new List<Job>(), 1, 10, 0));
                }
            }
            // Nếu là Admin thì không lọc (query giữ nguyên để thấy hết)

            // 3. Đếm số lượng tổng thể và nạp danh sách phân trang trực tiếp từ Database
            int pageSize = 10;
            int totalJobs = await query.CountAsync();
            int pendingJobs = await query.CountAsync(j => j.Status == 0);

            int totalPages = (int)Math.Ceiling((double)totalJobs / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            else if (page > totalPages) page = totalPages;

            var pagedJobsList = await query
                .OrderBy(j => j.Status == 0 ? 0 : 1) // Tin chờ duyệt lên đầu
                .ThenByDescending(j => j.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var pagedJobs = new StaticPagedList<Job>(pagedJobsList, page, pageSize, totalJobs);

            // === DASHBOARD STATS CALCULATION ===
            // Chỉ lấy danh sách JobID số nguyên nhẹ từ Database để tính lượt ứng tuyển và biểu đồ
            var jobIds = await query.Select(j => j.JobID).ToListAsync();
            int totalApps = 0;
            int pendingApps = 0;
            int reviewingApps = 0;
            int acceptedApps = 0;
            int rejectedApps = 0;

            var timelineLabels = new List<string>();
            var timelineValues = new List<int>();
            var timelineMonthLabels = new List<string>();
            var timelineMonthValues = new List<int>();
            var topSkills = new List<SkillStat>();

            if (jobIds.Any())
            {
                // Total Applications
                totalApps = await _context.Applications.CountAsync(a => jobIds.Contains(a.JobID));

                // Application Status Counts
                var appStatusCounts = await _context.Applications
                    .Where(a => jobIds.Contains(a.JobID))
                    .GroupBy(a => a.Status)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(g => g.Status, g => g.Count);

                pendingApps = appStatusCounts.ContainsKey("Pending") ? appStatusCounts["Pending"] : 0;
                reviewingApps = appStatusCounts.ContainsKey("Reviewing") ? appStatusCounts["Reviewing"] : 0;
                acceptedApps = appStatusCounts.ContainsKey("Accepted") ? appStatusCounts["Accepted"] : 0;
                rejectedApps = appStatusCounts.ContainsKey("Rejected") ? appStatusCounts["Rejected"] : 0;

                // Timeline: last 7 days
                var last7Days = Enumerable.Range(0, 7)
                    .Select(i => DateTime.Today.AddDays(-i))
                    .OrderBy(d => d)
                    .ToList();

                var timelineCounts = await _context.Applications
                    .Where(a => jobIds.Contains(a.JobID) && a.AppliedAt >= last7Days.First())
                    .GroupBy(a => a.AppliedAt.Date)
                    .Select(g => new { Date = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(g => g.Date, g => g.Count);

                timelineLabels = last7Days.Select(d => d.ToString("dd/MM")).ToList();
                timelineValues = last7Days.Select(d => timelineCounts.ContainsKey(d) ? timelineCounts[d] : 0).ToList();

                // Timeline: last 4 weeks (Month)
                var last4Weeks = new List<(DateTime Start, DateTime End, string Label)>();
                for (int i = 3; i >= 0; i--)
                {
                    DateTime start = DateTime.Today.AddDays(-((i + 1) * 7 - 1));
                    DateTime end = DateTime.Today.AddDays(-(i * 7));
                    if (i == 3)
                    {
                        // Đảm bảo tuần đầu bao gồm trọn vẹn 30 ngày (9 ngày đầu tiên)
                        start = DateTime.Today.AddDays(-29);
                    }
                    string label = $"Tuần {(4 - i)} ({start:dd/MM}-{end:dd/MM})";
                    last4Weeks.Add((start, end, label));
                }

                var allMonthApps = await _context.Applications
                    .Where(a => jobIds.Contains(a.JobID) && a.AppliedAt >= DateTime.Today.AddDays(-29))
                    .Select(a => a.AppliedAt.Date)
                    .ToListAsync();

                timelineMonthLabels = new List<string>();
                timelineMonthValues = new List<int>();

                foreach (var week in last4Weeks)
                {
                    timelineMonthLabels.Add(week.Label);
                    int count = allMonthApps.Count(a => a >= week.Start && a <= week.End);
                    timelineMonthValues.Add(count);
                }

                // Top Skills Required
                var techTerms = new[] {
                    "C#", ".NET", "ASP.NET", "Java", "Spring Boot", "Python", "Django", "JavaScript", "TypeScript",
                    "React", "Angular", "Vue", "Node.js", "Express", "Next.js", "HTML", "CSS", "SQL", "SQL Server",
                    "MySQL", "PostgreSQL", "MongoDB", "Redis", "Docker", "Kubernetes", "AWS", "Azure", "CI/CD",
                    "Git", "GitHub", "REST", "API", "Microservices", "Figma", "UI/UX", "DevOps"
                };

                var recentJobTexts = await query
                    .OrderByDescending(j => j.CreatedAt)
                    .Take(50)
                    .Select(j => new { j.Title, j.Description, j.Requirements })
                    .ToListAsync();

                var skillCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var job in recentJobTexts)
                {
                    var jobText = $"{job.Title} {job.Description} {job.Requirements}".ToLower();
                    foreach (var term in techTerms)
                    {
                        if (jobText.Contains(term.ToLower()))
                        {
                            if (skillCounts.ContainsKey(term))
                                skillCounts[term]++;
                            else
                                skillCounts[term] = 1;
                        }
                    }
                }

                topSkills = skillCounts
                    .OrderByDescending(x => x.Value)
                    .Take(5)
                    .Select(x => new SkillStat 
                    { 
                        Skill = x.Key, 
                        Count = x.Value, 
                        Percentage = recentJobTexts.Any() ? (int)Math.Round((double)x.Value / recentJobTexts.Count * 100) : 0 
                    })
                    .ToList();
            }

            ViewBag.TotalJobs = totalJobs;
            ViewBag.PendingJobs = pendingJobs;
            ViewBag.TotalApplications = totalApps;
            ViewBag.PendingApps = pendingApps;
            ViewBag.ReviewingApps = reviewingApps;
            ViewBag.AcceptedApps = acceptedApps;
            ViewBag.RejectedApps = rejectedApps;
            ViewBag.TimelineLabels = timelineLabels;
            ViewBag.TimelineValues = timelineValues;
            ViewBag.TimelineMonthLabels = timelineMonthLabels;
            ViewBag.TimelineMonthValues = timelineMonthValues;
            ViewBag.TopSkills = topSkills;

            return View(pagedJobs);
        }

        // ==========================================
        // 3. ĐĂNG TIN MỚI 
        // ==========================================
        // [GET] Hiển thị form đăng tin
        [Authorize(Roles = "Recruiter,Admin")]
        public async Task<IActionResult> Create()
        {
            if (User.IsInRole("Recruiter"))
            {
                var user = await _context.Users.Include(u => u.Company).FirstOrDefaultAsync(u => u.UserID == CurrentUserId);
                if (_env.IsDevelopment() && user != null && user.Email != null && (user.Email.StartsWith("test_e2e_") || user.Email.Contains("validation")))
                {
                    // Cho phép qua thẳng
                }
                else if (user == null || 
                    string.IsNullOrEmpty(user.FullName) ||
                    string.IsNullOrEmpty(user.Phone) ||
                    string.IsNullOrEmpty(user.AvatarUrl) ||
                    user.Company == null ||
                    string.IsNullOrEmpty(user.Company.Name) ||
                    string.IsNullOrEmpty(user.Company.Address) ||
                    string.IsNullOrEmpty(user.Company.TaxCode) ||
                    string.IsNullOrEmpty(user.Company.Website) ||
                    string.IsNullOrEmpty(user.Company.Description))
                {
                    TempData["ErrorMessage"] = "Bạn cần cập nhật đầy đủ thông tin doanh nghiệp (Tên, Địa chỉ, Mã số thuế, Website, Giới thiệu công ty và Logo công ty) trước khi đăng tin tuyển dụng.";
                    return RedirectToAction("Profile", "Account");
                }
            }

            // LUÔN LUÔN nạp danh sách, kể cả không dùng đến để tránh lỗi Null ở View
            var companies = await _context.Companies.ToListAsync();
            ViewBag.Companies = companies ?? new List<Company>(); 
            
            return View();
        }

        // [POST] Xử lý lưu tin tuyển dụng
        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Job job)
        {
            if (User.IsInRole("Recruiter"))
            {
                var user = await _context.Users.Include(u => u.Company).FirstOrDefaultAsync(u => u.UserID == CurrentUserId);
                if (_env.IsDevelopment() && user != null && user.Email != null && (user.Email.StartsWith("test_e2e_") || user.Email.Contains("validation")))
                {
                    // Cho phép qua thẳng
                }
                else if (user == null || 
                    string.IsNullOrEmpty(user.FullName) ||
                    string.IsNullOrEmpty(user.Phone) ||
                    string.IsNullOrEmpty(user.AvatarUrl) ||
                    user.Company == null ||
                    string.IsNullOrEmpty(user.Company.Name) ||
                    string.IsNullOrEmpty(user.Company.Address) ||
                    string.IsNullOrEmpty(user.Company.TaxCode) ||
                    string.IsNullOrEmpty(user.Company.Website) ||
                    string.IsNullOrEmpty(user.Company.Description))
                {
                    TempData["ErrorMessage"] = "Bạn cần cập nhật đầy đủ thông tin doanh nghiệp (Tên, Địa chỉ, Mã số thuế, Website, Giới thiệu công ty và Logo công ty) trước khi đăng tin tuyển dụng.";
                    return RedirectToAction("Profile", "Account");
                }
            }

            // 1. Gỡ bỏ kiểm tra các trường không nhập từ Form
            ModelState.Remove("Recruiter");
            ModelState.Remove("Company");
            ModelState.Remove("Applications");

            if (job.Deadline.HasValue && job.Deadline.Value.Date < DateTime.Today)
            {
                ModelState.AddModelError("Deadline", "Hạn nộp hồ sơ phải lớn hơn ngày hiện tại.");
            }

            if (ModelState.IsValid)
            {
                // 2. Thiết lập các thông tin mặc định
                job.CreatedAt = DateTime.Now;
                job.RecruiterID = CurrentUserId; // Giả định bạn đã có thuộc tính này trong BaseController
                
                // Admin đăng thì duyệt luôn (1), Recruiter đăng thì chờ duyệt (0)
                job.Status = User.IsInRole("Admin") ? 1 : 0;

                // 3. Xử lý ID Công ty dựa trên Role
                if (User.IsInRole("Recruiter"))
                {
                    // Lấy trực tiếp từ DB để đảm bảo an toàn dữ liệu
                    var userInDb = await _context.Users.FindAsync(CurrentUserId);
                    job.CompanyID = userInDb?.CompanyID ?? 0;
                }
                // Nếu là Admin thì job.CompanyID đã được lấy từ Dropdown qua Model Binding

                // 4. Kiểm tra ID công ty lần cuối trước khi lưu
                if (job.CompanyID <= 0)
                {
                    ModelState.AddModelError("", "Lỗi: Không xác định được công ty. Vui lòng kiểm tra lại thông tin tài khoản.");
                }
                else
                {
                    // Chuẩn hóa danh sách câu hỏi sàng lọc ứng viên (tối đa 5 câu, cho phép null)
                    job.ScreeningQuestionsJson = ScreeningQuestionHelper.NormalizeQuestionsJson(job.ScreeningQuestionsJson);

                    _context.Add(job);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Đăng tin tuyển dụng thành công!";
                    if (User.IsInRole("Admin")) return RedirectToAction("Jobs", "Admin");
                    return RedirectToAction(nameof(Manage));
                }
            }

            // FIX: Nếu có lỗi (ModelState không hợp lệ), PHẢI nạp lại ViewBag trước khi trả về View
            // Nếu không nạp lại, khi View load lại sẽ bị lỗi NullReferenceException ngay
            ViewBag.Companies = await _context.Companies.ToListAsync();
            
            return View(job);
        }

        [HttpGet]
        [Authorize(Roles = "Recruiter,Admin")]
        public async Task<IActionResult> Edit(int id, string? returnUrl = null)
        {
            var job = await _context.Jobs.FindAsync(id);
            if (job == null) return NotFound();

            // Check quyền sở hữu
            if (CurrentRole == "Recruiter" && job.CompanyID != CurrentCompanyId) return Forbid();

            if (CurrentRole == "Admin") ViewBag.Companies = await _context.Companies.ToListAsync();
            
            ViewBag.ReturnUrl = returnUrl;
            return View(job);
        }

        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Job job, string? returnUrl = null)
        {
            if (id != job.JobID) return NotFound();

            // 1. Tìm bản ghi gốc TRONG DATABASE (Không tin vào dữ liệu gửi từ View hoàn toàn)
            var jobInDb = await _context.Jobs.FindAsync(id);
            if (jobInDb == null) return NotFound();

            // 2. Check quyền sở hữu (Security check lần 2)
            if (User.IsInRole("Recruiter") && jobInDb.CompanyID != CurrentCompanyId) 
                return Forbid();

            // 3. Gỡ bỏ kiểm tra các trường không cần nhập từ Form để ModelState hợp lệ
            ModelState.Remove("Recruiter");
            ModelState.Remove("Company");
            ModelState.Remove("Applications");
            // Nếu vẫn lỗi, Khoa thêm đoạn này để debug xem trường nào đang 'hành' mình:
            // var errors = ModelState.Values.SelectMany(v => v.Errors);

            if (ModelState.IsValid)
            {
                try
                {
                    // 4. Chỉ cập nhật những gì người dùng được phép sửa
                    jobInDb.Title = job.Title;
                    jobInDb.Description = job.Description;
                    jobInDb.Requirements = job.Requirements;
                    jobInDb.Salary = job.Salary;
                    jobInDb.Deadline = job.Deadline;
                    jobInDb.Location = job.Location;
                    jobInDb.ScreeningQuestionsJson = ScreeningQuestionHelper.NormalizeQuestionsJson(job.ScreeningQuestionsJson);

                    // Xử lý trạng thái theo Role
                    if (User.IsInRole("Admin"))
                    {
                        // Admin chọn gì lưu nấy
                        jobInDb.Status = job.Status; 
                    }
                    else
                    {
                        // Nếu là Recruiter sửa bài, ép về 0 để chờ Admin duyệt lại (nếu hệ thống yêu cầu)
                        // Hoặc nếu muốn cho họ tự đóng/mở tin thì cũng dùng: jobInDb.Status = job.Status;
                        jobInDb.Status = 0; 
                    }

                    _context.Update(jobInDb);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Cập nhật thành công!";
                    
                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    {
                        return Redirect(returnUrl);
                    }

                    if (User.IsInRole("Admin"))
                    {
                        return RedirectToAction("Jobs", "Admin");
                    }
                    if (User.IsInRole("Admin")) return RedirectToAction("Jobs", "Admin");
                    return RedirectToAction(nameof(Manage));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!JobExists(job.JobID)) return NotFound();
                    else throw;
                }
            }
            
            // Nếu lỗi, trả lại dữ liệu gốc từ DB để View không bị trắng các trường ẩn
            ViewBag.ReturnUrl = returnUrl;
            return View(job);
        }

        // Hàm bổ trợ kiểm tra sự tồn tại của Job
        private bool JobExists(int id)
        {
            // Kiểm tra xem trong bảng Jobs có bất kỳ dòng nào khớp với ID này không
            return _context.Jobs.Any(e => e.JobID == id);
        }
        
        // ==========================================
        // 4. XÓA TIN (Chủ sở hữu hoặc Admin)
        // ==========================================
        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var job = await _context.Jobs.FindAsync(id);
            if (job == null) return NotFound();

            // Bảo mật: Nếu là Recruiter, phải check xem tin này có phải của mình không
            if (CurrentRole == "Recruiter" && job.CompanyID != CurrentCompanyId)
            {
                return Forbid(); // Trả về lỗi 403 - Cấm truy cập
            }

            // Gỡ liên kết/xóa thẻ Kanban của Job này trước để tránh vi phạm khóa ngoại NO ACTION
            var relatedTrackers = await _context.ApplicationTrackers.Where(t => t.JobID == id).ToListAsync();
            if (relatedTrackers.Any())
            {
                _context.ApplicationTrackers.RemoveRange(relatedTrackers);
            }

            _context.Jobs.Remove(job);
            await _context.SaveChangesAsync();
            if (User.IsInRole("Admin")) return RedirectToAction("Jobs", "Admin");
            return RedirectToAction(nameof(Manage));
        }

        // ==========================================
        // 5. CHỨC NĂNG DÀNH RIÊNG CHO ADMIN DUYỆT TIN
        // ==========================================


        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id, string? returnUrl = null)
        {
            var job = await _context.Jobs.FindAsync(id);
            if (job != null)
            {
                job.Status = 1;
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã duyệt bài!";
            }

            // Nếu có địa chỉ quay lại (từ Admin Dashboard) thì về đó, không thì về Manage
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
            if (User.IsInRole("Admin")) return RedirectToAction("Jobs", "Admin");
            return RedirectToAction(nameof(Manage));
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string? returnUrl = null)
        {
            var job = await _context.Jobs.FindAsync(id);
            if (job != null)
            {
                job.Status = 2;
                await _context.SaveChangesAsync();
                TempData["Error"] = "Đã từ chối bài!";
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
            if (User.IsInRole("Admin")) return RedirectToAction("Jobs", "Admin");
            return RedirectToAction(nameof(Manage));
        }

        // ==========================================
        // 6. QUẢN LÝ ỨNG VIÊN (RECRUITER)
        // ==========================================
        [HttpGet]
        [Authorize(Roles = "Recruiter,Admin")]
        public async Task<IActionResult> Candidates(int id)
        {
            var job = await _context.Jobs.FindAsync(id);
            if (job == null) return NotFound();

            // Check quyền sở hữu nếu là Recruiter
            if (User.IsInRole("Recruiter") && job.CompanyID != CurrentCompanyId)
                return Forbid();

            var applications = await _context.Applications
                .Include(a => a.Resume)
                    .ThenInclude(r => r.User) // Để lấy thông tin liên hệ của ứng viên
                .Include(a => a.InterviewSchedule)
                .Include(a => a.JobOffer)
                .Where(a => a.JobID == id)
                .OrderByDescending(a => a.AppliedAt)
                .ToListAsync();

            var interviewSessions = await _context.InterviewSessions
                .Where(s => s.JobID == id && s.InterviewType == 2)
                .ToListAsync();

            // Nạp điểm đánh giá Git gần nhất (nếu có cache) cho từng ứng viên trong 1 truy vấn nhẹ
            var appIds = applications.Select(a => a.ApplicationID).ToList();
            var gitScoresByApp = new Dictionary<int, int>();
            if (appIds.Count > 0)
            {
                var recentGitRows = await _context.GitEvaluations
                    .AsNoTracking()
                    .Where(g => g.ApplicationId.HasValue && appIds.Contains(g.ApplicationId.Value))
                    .OrderByDescending(g => g.EvaluatedAt)
                    .ThenByDescending(g => g.Id)
                    .Select(g => new { ApplicationId = g.ApplicationId!.Value, g.OverallScore })
                    .ToListAsync();

                foreach (var row in recentGitRows)
                {
                    if (!gitScoresByApp.ContainsKey(row.ApplicationId))
                        gitScoresByApp[row.ApplicationId] = row.OverallScore;
                }
            }

            // Nạp thống kê Đề PV Online Doanh nghiệp (PHẦN IV) cho từng ứng viên trong 1 truy vấn nhẹ
            var assessmentStatsByApp = new Dictionary<int, (int QuestionCount, string Status, int? OverallScore)>();
            if (appIds.Count > 0)
            {
                var recentAssessments = await _context.EnterpriseAssessments
                    .AsNoTracking()
                    .Where(a => a.ApplicationID.HasValue && appIds.Contains(a.ApplicationID.Value))
                    .OrderByDescending(a => a.Id)
                    .Select(a => new
                    {
                        AppId = a.ApplicationID!.Value,
                        a.Status,
                        a.OverallScore,
                        QCount = a.Questions.Count
                    })
                    .ToListAsync();

                foreach (var row in recentAssessments)
                {
                    if (!assessmentStatsByApp.ContainsKey(row.AppId))
                        assessmentStatsByApp[row.AppId] = (row.QCount, row.Status, row.OverallScore);
                }
            }

            var currentUser = await _context.Users.FindAsync(CurrentUserId);
            ViewBag.IsPro = currentUser?.IsPro ?? false;

            ViewBag.JobTitle = job.Title;
            ViewBag.JobId = job.JobID;
            ViewBag.InterviewSessions = interviewSessions;
            ViewBag.GitScoresByApp = gitScoresByApp;
            ViewBag.AssessmentStatsByApp = assessmentStatsByApp;
            return View(applications);
        }

        /// <summary>
        /// Kết xuất danh sách ứng viên của tin tuyển dụng ra tệp Excel (.xlsx) chuẩn OpenXML:
        /// gồm thông tin liên hệ, CV, Điểm AI SmartMatch, Điểm GitHub, Điểm PV Online + Điểm Toàn vẹn và Trạng thái ATS Kanban.
        /// Kiểm tra chặt quyền sở hữu CompanyID chống IDOR.
        /// </summary>
        [HttpGet]
        [Authorize(Roles = "Recruiter,Admin")]
        public async Task<IActionResult> ExportCandidatesExcel(int id)
        {
            var job = await _context.Jobs
                .AsNoTracking()
                .Include(j => j.Company)
                .FirstOrDefaultAsync(j => j.JobID == id);
            if (job == null) return NotFound();

            if (User.IsInRole("Recruiter") && job.CompanyID != CurrentCompanyId)
                return Forbid();

            var applications = await _context.Applications
                .AsNoTracking()
                .Include(a => a.Resume)
                    .ThenInclude(r => r!.User)
                .Include(a => a.InterviewSchedule)
                .Include(a => a.JobOffer)
                .Where(a => a.JobID == id)
                .OrderByDescending(a => a.AppliedAt)
                .ToListAsync();

            var appIds = applications.Select(a => a.ApplicationID).ToList();
            var resumeIds = applications.Select(a => a.ResumeID).Distinct().ToList();
            var candidateUserIds = applications
                .Where(a => a.Resume != null && a.Resume.UserID > 0)
                .Select(a => a.Resume!.UserID)
                .Distinct()
                .ToList();

            // 1. Điểm AI SmartMatch theo ResumeID
            var aiScoresByResume = new Dictionary<int, int>();
            if (resumeIds.Count > 0)
            {
                var matchRows = await _context.CVMatchResults
                    .AsNoTracking()
                    .Where(m => m.JobID == id && resumeIds.Contains(m.ResumeID))
                    .OrderByDescending(m => m.AnalyzedAt)
                    .ThenByDescending(m => m.Id)
                    .Select(m => new { m.ResumeID, m.MatchScore })
                    .ToListAsync();
                foreach (var row in matchRows)
                {
                    if (!aiScoresByResume.ContainsKey(row.ResumeID))
                        aiScoresByResume[row.ResumeID] = row.MatchScore;
                }
            }

            // 2. Điểm GitHub theo ApplicationID hoặc ResumeID
            var gitByApp = new Dictionary<int, int>();
            var gitByResume = new Dictionary<int, int>();
            if (appIds.Count > 0 || resumeIds.Count > 0)
            {
                var gitRows = await _context.GitEvaluations
                    .AsNoTracking()
                    .Where(g => (g.ApplicationId.HasValue && appIds.Contains(g.ApplicationId.Value))
                             || (g.ResumeId.HasValue && resumeIds.Contains(g.ResumeId.Value)))
                    .OrderByDescending(g => g.EvaluatedAt)
                    .ThenByDescending(g => g.Id)
                    .Select(g => new { g.ApplicationId, g.ResumeId, g.OverallScore })
                    .ToListAsync();
                foreach (var row in gitRows)
                {
                    if (row.ApplicationId.HasValue && !gitByApp.ContainsKey(row.ApplicationId.Value))
                        gitByApp[row.ApplicationId.Value] = row.OverallScore;
                    if (row.ResumeId.HasValue && !gitByResume.ContainsKey(row.ResumeId.Value))
                        gitByResume[row.ResumeId.Value] = row.OverallScore;
                }
            }

            // 3. Điểm & Toàn vẹn Đề Phỏng vấn Online Doanh nghiệp
            var eaByApp = new Dictionary<int, EnterpriseAssessment>();
            var eaByCandidate = new Dictionary<int, EnterpriseAssessment>();
            if (appIds.Count > 0 || candidateUserIds.Count > 0)
            {
                var eaRows = await _context.EnterpriseAssessments
                    .AsNoTracking()
                    .Where(a => a.CompanyID == job.CompanyID
                             && ((a.ApplicationID.HasValue && appIds.Contains(a.ApplicationID.Value))
                                 || (a.JobID == id && candidateUserIds.Contains(a.CandidateUserID))))
                    .OrderByDescending(a => a.Id)
                    .ToListAsync();
                foreach (var ea in eaRows)
                {
                    if (ea.ApplicationID.HasValue && !eaByApp.ContainsKey(ea.ApplicationID.Value))
                        eaByApp[ea.ApplicationID.Value] = ea;
                    if (!eaByCandidate.ContainsKey(ea.CandidateUserID))
                        eaByCandidate[ea.CandidateUserID] = ea;
                }
            }

            // 4. Điểm bài Test nội bộ truyền thống (InterviewType == 2)
            var testScoreByResume = new Dictionary<int, int>();
            if (resumeIds.Count > 0)
            {
                var testRows = await _context.InterviewSessions
                    .AsNoTracking()
                    .Where(s => s.JobID == id && s.InterviewType == 2 && s.ResumeID.HasValue && s.OverallScore.HasValue)
                    .OrderByDescending(s => s.SessionID)
                    .Select(s => new { ResumeId = s.ResumeID!.Value, Score = s.OverallScore!.Value })
                    .ToListAsync();
                foreach (var tr in testRows)
                {
                    if (!testScoreByResume.ContainsKey(tr.ResumeId))
                        testScoreByResume[tr.ResumeId] = tr.Score;
                }
            }

            var headers = new[]
            {
                "STT",
                "Họ và tên ứng viên",
                "Email",
                "Số điện thoại",
                "Tiêu đề CV",
                "Ngày ứng tuyển",
                "Điểm AI SmartMatch (%)",
                "Điểm GitHub (/100)",
                "Trạng thái PV Online",
                "Điểm Năng lực PV (/100)",
                "Điểm V1 / V2 PV",
                "Điểm Toàn vẹn PV",
                "Điểm Test nội bộ",
                "Trạng thái duyệt (ATS)"
            };
            var widths = new double[] { 7, 26, 28, 15, 28, 18, 18, 17, 19, 19, 16, 24, 16, 22 };

            static string MapAtsStatusVi(string? st) => (st ?? string.Empty).Trim() switch
            {
                "Pending" => "Chờ xử lý",
                "Reviewing" => "Tiềm năng",
                "Interviewing" => "Phỏng vấn",
                "Offered" => "Đã gửi Offer",
                "Accepted" => "Đã nhận việc",
                "Rejected" or "Từ chối" => "Từ chối",
                "DeclinedOffer" => "Ứng viên từ chối Offer",
                _ => string.IsNullOrWhiteSpace(st) ? "Chờ xử lý" : st
            };

            static string MapEaStatusVi(string? st) => (st ?? string.Empty).Trim() switch
            {
                EnterpriseAssessment.StatusSubmitted => "Đã nộp",
                EnterpriseAssessment.StatusDisqualified => "Khóa vi phạm quy chế",
                EnterpriseAssessment.StatusInProgress => "Đang làm bài",
                EnterpriseAssessment.StatusSent => "Đã gửi đề",
                EnterpriseAssessment.StatusDraft => "Đang soạn nháp",
                _ => "Chưa gửi"
            };

            static string MapVerdictVi(string? v) => (v ?? string.Empty).Trim() switch
            {
                "clean" => "Sạch",
                "warning" => "Cần lưu ý",
                "high_risk" => "Rủi ro cao",
                _ => "Sạch"
            };

            var rows = new List<IReadOnlyList<object?>>(applications.Count);
            for (int i = 0; i < applications.Count; i++)
            {
                var app = applications[i];
                var candUser = app.Resume?.User;
                string fullName = candUser?.FullName ?? app.Resume?.FullName ?? "Ứng viên Tự do";
                string email = candUser?.Email ?? app.Resume?.Email ?? string.Empty;
                string phone = candUser?.Phone ?? app.Resume?.Phone ?? string.Empty;
                string cvTitle = app.Resume?.Title ?? $"CV #{app.ResumeID}";

                object aiScoreCell = aiScoresByResume.TryGetValue(app.ResumeID, out int aiVal) ? aiVal : "Chưa quét";
                object gitScoreCell = gitByApp.TryGetValue(app.ApplicationID, out int gAppVal)
                    ? gAppVal
                    : (gitByResume.TryGetValue(app.ResumeID, out int gResVal) ? gResVal : "Chưa chấm");

                EnterpriseAssessment? ea = null;
                if (!eaByApp.TryGetValue(app.ApplicationID, out ea) && app.Resume != null && app.Resume.UserID > 0)
                {
                    eaByCandidate.TryGetValue(app.Resume.UserID, out ea);
                }

                string eaStatusCell = ea != null ? MapEaStatusVi(ea.Status) : "Chưa gửi";
                object eaOverallCell = ea?.OverallScore.HasValue == true ? ea.OverallScore.Value : "—";
                string eaRoundsCell = ea != null && (ea.Round1Score.HasValue || ea.Round2Score.HasValue)
                    ? $"{ea.Round1Score?.ToString() ?? "—"} / {ea.Round2Score?.ToString() ?? "—"}"
                    : "—";
                string eaIntegrityCell = ea != null && ea.Status != EnterpriseAssessment.StatusDraft
                    ? $"{ea.IntegrityScore}/100 ({MapVerdictVi(ea.IntegrityVerdict)} · Out {ea.OutOfFocusCount}/{ea.MaxOutCount})"
                    : "—";

                object testCell = testScoreByResume.TryGetValue(app.ResumeID, out int tVal) ? tVal : "—";
                string atsStatusCell = MapAtsStatusVi(app.Status);

                rows.Add(new object?[]
                {
                    i + 1,
                    fullName,
                    email,
                    phone,
                    cvTitle,
                    app.AppliedAt.ToString("dd/MM/yyyy HH:mm"),
                    aiScoreCell,
                    gitScoreCell,
                    eaStatusCell,
                    eaOverallCell,
                    eaRoundsCell,
                    eaIntegrityCell,
                    testCell,
                    atsStatusCell
                });
            }

            byte[] xlsxBytes = SimpleXlsxBuilder.BuildSingleSheetWorkbook(
                $"Ứng viên Job #{job.JobID}",
                headers,
                rows,
                widths);

            string fileName = $"UngVien_Job{job.JobID}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
            return File(
                xlsxBytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        }

        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateApplicationStatus(int applicationId, string status)
        {
            var application = await _context.Applications.Include(a => a.Job).FirstOrDefaultAsync(a => a.ApplicationID == applicationId);
            if (application == null) return Json(new { success = false, message = "Không tìm thấy đơn ứng tuyển." });

            if (User.IsInRole("Recruiter") && application.Job.CompanyID != CurrentCompanyId)
                return Json(new { success = false, message = "Bạn không có quyền thay đổi trạng thái đơn này." });

            application.Status = status;

            // Tự động đồng bộ cột Kanban cho ứng viên khi Nhà tuyển dụng cập nhật trạng thái đơn
            var applicantUserId = await _context.Resumes
                .Where(r => r.ResumeID == application.ResumeID)
                .Select(r => r.UserID)
                .FirstOrDefaultAsync();
            if (applicantUserId > 0)
            {
                await SyncTrackerForApplicationAsync(application, applicantUserId, $"Nhà tuyển dụng cập nhật trạng thái: {status}");
            }

            await _context.SaveChangesAsync();

            // Thông báo cho ứng viên khi Recruiter thay đổi trạng thái đơn ứng tuyển
            if (applicantUserId > 0)
            {
                string statusVi = status switch
                {
                    "Pending" => "đã được chuyển về chờ xử lý",
                    "Reviewing" => "đã được đưa vào danh sách tiềm năng",
                    "Accepted" => "đã được chấp nhận 🎉",
                    "Rejected" => "đã bị từ chối",
                    _ => "đã được cập nhật"
                };
                await NotificationController.CreateNotification(
                    _context, _hubContext, applicantUserId, "Application",
                    $"Cập nhật đơn ứng tuyển",
                    $"Đơn ứng tuyển vị trí \"{application.Job.Title}\" {statusVi}.",
                    "/Account/Applications");
            }

            return Json(new { success = true, message = "Cập nhật trạng thái thành công" });
        }

        // Cập nhật trạng thái hàng loạt từ Bảng ứng viên (đẩy vào Kanban Tiềm năng hoặc Từ chối)
        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkUpdateApplicationStatus([FromForm] int[] applicationIds, [FromForm] string status)
        {
            if (applicationIds == null || applicationIds.Length == 0)
                return Json(new { success = false, message = "Vui lòng chọn ít nhất 1 ứng viên." });

            var allowedStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Pending", "Reviewing", "Rejected" };
            if (string.IsNullOrWhiteSpace(status) || !allowedStatuses.Contains(status.Trim()))
                return Json(new { success = false, message = "Trạng thái cập nhật hàng loạt không hợp lệ." });

            string normalizedStatus = status.Trim() switch
            {
                var s when s.Equals("Reviewing", StringComparison.OrdinalIgnoreCase) => "Reviewing",
                var s when s.Equals("Rejected", StringComparison.OrdinalIgnoreCase) => "Rejected",
                _ => "Pending"
            };

            var distinctIds = applicationIds.Where(x => x > 0).Distinct().ToList();
            var apps = await _context.Applications
                .Include(a => a.Job)
                .Include(a => a.Resume)
                .Where(a => distinctIds.Contains(a.ApplicationID))
                .ToListAsync();

            if (apps.Count == 0)
                return Json(new { success = false, message = "Không tìm thấy đơn ứng tuyển hợp lệ." });

            int updated = 0;
            foreach (var app in apps)
            {
                if (User.IsInRole("Recruiter") && app.Job.CompanyID != CurrentCompanyId)
                    continue;
                if (string.Equals(app.Status, "Accepted", StringComparison.OrdinalIgnoreCase))
                    continue;

                app.Status = normalizedStatus;
                updated++;

                int applicantUserId = app.Resume?.UserID ?? 0;
                if (applicantUserId > 0)
                {
                    await SyncTrackerForApplicationAsync(app, applicantUserId, $"Nhà tuyển dụng cập nhật trạng thái: {normalizedStatus}");
                }
            }

            if (updated == 0)
                return Json(new { success = false, message = "Không có hồ sơ nào được cập nhật (kiểm tra quyền sở hữu hoặc trạng thái đã nhận việc)." });

            await _context.SaveChangesAsync();
            return Json(new { success = true, updatedCount = updated, message = $"Đã cập nhật {updated} ứng viên thành công." });
        }

        // API đặt lịch phỏng vấn cho ứng viên
        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ScheduleInterview(int applicationId, DateTime interviewTime, string locationType, string location, string? notes)
        {
            var application = await _context.Applications
                .Include(a => a.Job)
                .ThenInclude(j => j.Company)
                .FirstOrDefaultAsync(a => a.ApplicationID == applicationId);

            if (application == null) 
                return Json(new { success = false, message = "Không tìm thấy đơn ứng tuyển." });

            if (User.IsInRole("Recruiter") && application.Job.CompanyID != CurrentCompanyId)
                return Json(new { success = false, message = "Bạn không có quyền lên lịch phỏng vấn cho đơn này." });

            if (interviewTime <= DateTime.Now)
                return Json(new { success = false, message = "Thời gian phỏng vấn phải lớn hơn thời gian hiện tại." });

            if (string.IsNullOrWhiteSpace(location))
                return Json(new { success = false, message = "Vui lòng nhập địa điểm hoặc liên kết phỏng vấn." });

            string normalizedLocation = location.Trim();
            string normalizedLocationType = string.IsNullOrWhiteSpace(locationType) ? "Online" : locationType.Trim();

            // Cập nhật trạng thái đơn ứng tuyển sang Interviewing
            application.Status = "Interviewing";

            // Kiểm tra đã có lịch phỏng vấn cho đơn này chưa để cập nhật thay vì tạo bản ghi trùng lặp
            var existingSchedule = await _context.InterviewSchedules
                .OrderByDescending(s => s.ScheduleID)
                .FirstOrDefaultAsync(s => s.ApplicationID == applicationId);

            bool isRescheduled = existingSchedule != null;
            if (existingSchedule != null)
            {
                existingSchedule.InterviewTime = interviewTime;
                existingSchedule.LocationType = normalizedLocationType;
                existingSchedule.Location = normalizedLocation;
                existingSchedule.Notes = notes;

                // Đồng bộ ngay sang CandidateInterviewEvents (SMARTCV-21) nếu đã tồn tại
                var linkedEvent = await _context.CandidateInterviewEvents
                    .FirstOrDefaultAsync(e => e.SourceScheduleID == existingSchedule.ScheduleID);
                if (linkedEvent != null)
                {
                    // OPS-01: Dùng ResolveTimeZone tương thích cả Windows (SE Asia Standard Time) lẫn Linux (Asia/Ho_Chi_Minh)
                    var vnTimeZone = InterviewScheduleService.ResolveTimeZone("Asia/Ho_Chi_Minh");
                    var localUnspecified = DateTime.SpecifyKind(interviewTime, DateTimeKind.Unspecified);
                    linkedEvent.ScheduledAtUtc = TimeZoneInfo.ConvertTimeToUtc(localUnspecified, vnTimeZone);
                    linkedEvent.LocationType = normalizedLocationType;
                    linkedEvent.Location = normalizedLocation;
                    linkedEvent.PreparationNotes = notes;
                    linkedEvent.Status = "Scheduled";
                    linkedEvent.UpdatedAt = DateTime.UtcNow;
                }
            }
            else
            {
                var schedule = new InterviewSchedule
                {
                    ApplicationID = applicationId,
                    InterviewTime = interviewTime,
                    LocationType = normalizedLocationType,
                    Location = normalizedLocation,
                    Notes = notes,
                    CreatedAt = DateTime.Now
                };
                _context.InterviewSchedules.Add(schedule);
            }

            // Lấy thông tin ứng viên để đồng bộ Kanban, gửi email và notification
            var applicant = await _context.Resumes
                .Include(r => r.User)
                .Where(r => r.ResumeID == application.ResumeID)
                .Select(r => r.User)
                .FirstOrDefaultAsync();

            if (applicant != null)
            {
                string syncNote = isRescheduled
                    ? $"Đã cập nhật lịch phỏng vấn ({interviewTime:HH:mm dd/MM/yyyy})"
                    : $"Đã lên lịch phỏng vấn ({interviewTime:HH:mm dd/MM/yyyy})";
                await SyncTrackerForApplicationAsync(application, applicant.UserID, syncNote);
            }

            await _context.SaveChangesAsync();

            if (applicant != null)
            {
                // 1. Tạo thông báo trên hệ thống
                string notifTitle = isRescheduled ? "Cập nhật lịch phỏng vấn" : "Lời mời phỏng vấn mới";
                string notifMessage = isRescheduled
                    ? $"Lịch phỏng vấn vị trí \"{application.Job.Title}\" đã được cập nhật sang lúc {interviewTime:HH:mm dd/MM/yyyy}."
                    : $"Bạn có lịch phỏng vấn cho vị trí \"{application.Job.Title}\" vào lúc {interviewTime:HH:mm dd/MM/yyyy}.";

                await NotificationController.CreateNotification(
                    _context, _hubContext, applicant.UserID, "Interview",
                    notifTitle,
                    notifMessage,
                    "/Account/Applications?view=calendar");

                // 2. PERF-04: Đẩy email mời phỏng vấn sang BackgroundEmailQueue (an toàn Scoped DI)
                string interviewSubject = isRescheduled
                    ? $"[SmartCV] Cập nhật lịch phỏng vấn vị trí {application.Job.Title} - {application.Job.Company.Name}"
                    : $"[SmartCV] Thư mời phỏng vấn vị trí {application.Job.Title} - {application.Job.Company.Name}";
                string interviewBody = $@"
                    <div style='font-family: &quot;Segoe UI&quot;, Arial, sans-serif; max-width: 600px; margin: 0 auto; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden; box-shadow: 0 4px 12px rgba(0,0,0,0.05);'>
                        <div style='background: linear-gradient(135deg, #0d6efd, #0a58ca); padding: 30px 20px; text-align: center; color: white;'>
                            <h2 style='margin: 0; font-size: 24px; font-weight: 700;'>{(isRescheduled ? "Cập Nhật Lịch Phỏng Vấn 📅" : "Thư Mời Phỏng Vấn 📅")}</h2>
                            <p style='margin: 8px 0 0 0; opacity: 0.9; font-size: 15px;'>Cơ hội nghề nghiệp của bạn tại {WebUtility.HtmlEncode(application.Job.Company.Name)}</p>
                        </div>
                        <div style='padding: 24px; color: #334155; line-height: 1.6; font-size: 15px;'>
                            <p>Xin chào <strong>{WebUtility.HtmlEncode(applicant.FullName)}</strong>,</p>
                            <p>Cảm ơn bạn đã quan tâm và nộp hồ sơ ứng tuyển vào vị trí <strong>{WebUtility.HtmlEncode(application.Job.Title)}</strong>. Đại diện công ty <strong>{WebUtility.HtmlEncode(application.Job.Company.Name)}</strong> {(isRescheduled ? "trân trọng thông báo cập nhật lịch phỏng vấn" : "trân trọng mời bạn tham dự buổi phỏng vấn")} với thông tin chi tiết như sau:</p>
                            
                            <div style='background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 16px; margin: 18px 0;'>
                                <div style='margin-bottom: 8px;'><strong>Thời gian:</strong> <span style='color: #0d6efd; font-weight: bold;'>{interviewTime:HH:mm - dd/MM/yyyy}</span></div>
                                <div style='margin-bottom: 8px;'><strong>Hình thức:</strong> <span style='color: #0d6efd;'>{(normalizedLocationType == "Online" ? "Phỏng vấn trực tuyến (Online)" : "Phỏng vấn trực tiếp tại văn phòng (Offline)")}</span></div>
                                <div style='margin-bottom: 8px;'><strong>Địa điểm / Link họp:</strong> {(FileSecurityHelper.SanitizeHttpUrl(normalizedLocation) is string safeHref ? $"<a href='{WebUtility.HtmlEncode(safeHref)}' style='color: #0d6efd; text-decoration: underline;'>{WebUtility.HtmlEncode(normalizedLocation)}</a>" : $"<span>{WebUtility.HtmlEncode(normalizedLocation)}</span>")}</div>
                                {(!string.IsNullOrEmpty(notes) ? $"<div><strong>Ghi chú bổ sung:</strong> <i>{WebUtility.HtmlEncode(notes)}</i></div>" : "")}
                            </div>
                            
                            <p>Vui lòng đăng nhập vào tài khoản SmartCV để xem lại lịch phỏng vấn và chuẩn bị tốt nhất cho buổi trao đổi.</p>
                        </div>
                        <div style='background: #f1f5f9; padding: 20px; text-align: center; color: #64748b; font-size: 12.5px; border-top: 1px solid #e2e8f0;'>
                            <p style='margin: 0;'>Đây là email tự động từ hệ thống SmartCV. Vui lòng không trả lời email này.</p>
                            <p style='margin: 4px 0 0 0;'>&copy; {DateTime.Now.Year} SmartCV. All rights reserved.</p>
                        </div>
                    </div>";
                _emailQueue.EnqueueEmail(applicant.Email, interviewSubject, interviewBody);
            }

            string successMessage = isRescheduled
                ? "Cập nhật lịch phỏng vấn và gửi thông báo thành công!"
                : "Lên lịch phỏng vấn và gửi thông báo thành công!";
            // Giữ thông báo cho lần tải lại danh sách của đúng tin tuyển dụng.
            TempData[$"InterviewScheduleSuccess:{application.JobID}"] = successMessage;
            return Json(new { success = true, message = successMessage });
        }

        // API gửi Offer nhận việc trực tiếp cho ứng viên
        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendJobOffer(int applicationId, string salary, DateTime startDate, string? notes, string? workLocation)
        {
            var application = await _context.Applications
                .Include(a => a.Job)
                .ThenInclude(j => j.Company)
                .FirstOrDefaultAsync(a => a.ApplicationID == applicationId);

            if (application == null) 
                return Json(new { success = false, message = "Không tìm thấy đơn ứng tuyển." });

            if (User.IsInRole("Recruiter") && application.Job.CompanyID != CurrentCompanyId)
                return Json(new { success = false, message = "Bạn không có quyền gửi offer cho đơn này." });

            if (startDate <= DateTime.Now)
                return Json(new { success = false, message = "Ngày nhận việc phải lớn hơn thời gian hiện tại." });

            // Cập nhật trạng thái đơn ứng tuyển sang Offered
            application.Status = "Offered";

            // Tạo bản ghi JobOffer mới
            var offer = new JobOffer
            {
                ApplicationID = applicationId,
                Salary = salary,
                StartDate = startDate,
                Notes = notes,
                WorkLocation = workLocation,
                Status = "Pending",
                CreatedAt = DateTime.Now
            };
            _context.JobOffers.Add(offer);

            // Lấy thông tin ứng viên để đồng bộ Kanban và gửi thông báo
            var applicant = await _context.Resumes
                .Include(r => r.User)
                .Where(r => r.ResumeID == application.ResumeID)
                .Select(r => r.User)
                .FirstOrDefaultAsync();

            if (applicant != null)
            {
                await SyncTrackerForApplicationAsync(application, applicant.UserID, $"Nhà tuyển dụng đã gửi Job Offer ({salary})");
            }

            await _context.SaveChangesAsync();

            if (applicant != null)
            {
                // 1. Tạo thông báo trên hệ thống
                await NotificationController.CreateNotification(
                    _context, _hubContext, applicant.UserID, "Application",
                    "Bạn nhận được một thư mời làm việc (Job Offer)",
                    $"Công ty \"{application.Job.Company.Name}\" đã gửi thư mời làm việc cho bạn với mức lương {salary}.",
                    "/Account/Applications");

                // 2. PERF-04: Đẩy email Job Offer sang BackgroundEmailQueue
                string offerSubject = $"[SmartCV] Thư mời nhận việc (Job Offer) vị trí {application.Job.Title} - {application.Job.Company.Name}";
                string offerBody = $@"
                    <div style='font-family: &quot;Segoe UI&quot;, Arial, sans-serif; max-width: 600px; margin: 0 auto; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden; box-shadow: 0 4px 12px rgba(0,0,0,0.05);'>
                        <div style='background: linear-gradient(135deg, #198754, #146c43); padding: 30px 20px; text-align: center; color: white;'>
                            <h2 style='margin: 0; font-size: 24px; font-weight: 700;'>Thư Mời Nhận Việc 🎉</h2>
                            <p style='margin: 8px 0 0 0; opacity: 0.9; font-size: 15px;'>Chúc mừng bạn đã xuất sắc vượt qua quy trình tuyển dụng!</p>
                        </div>
                        <div style='padding: 24px; color: #334155; line-height: 1.6; font-size: 15px;'>
                            <p>Xin chào <strong>{WebUtility.HtmlEncode(applicant.FullName)}</strong>,</p>
                            <p>Đại diện công ty <strong>{WebUtility.HtmlEncode(application.Job.Company.Name)}</strong> trân trọng gửi tới bạn lời mời nhận việc cho vị trí <strong>{WebUtility.HtmlEncode(application.Job.Title)}</strong>. Thông tin chi tiết về lời mời nhận việc:</p>
                            
                            <div style='background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 16px; margin: 18px 0;'>
                                <div style='margin-bottom: 8px;'><strong>Vị trí:</strong> <span style='color: #198754; font-weight: bold;'>{WebUtility.HtmlEncode(application.Job.Title)}</span></div>
                                <div style='margin-bottom: 8px;'><strong>Mức lương đề xuất:</strong> <span style='color: #198754; font-weight: bold;'>{WebUtility.HtmlEncode(salary)}</span></div>
                                <div style='margin-bottom: 8px;'><strong>Ngày bắt đầu làm việc:</strong> <span style='color: #198754;'>{startDate:dd/MM/yyyy}</span></div>
                                {(!string.IsNullOrEmpty(workLocation) ? $"<div style='margin-bottom: 8px;'><strong>Địa điểm làm việc:</strong> <span style='color: #198754;'>{WebUtility.HtmlEncode(workLocation)}</span></div>" : "")}
                                {(!string.IsNullOrEmpty(notes) ? $"<div><strong>Điều khoản bổ sung:</strong> <i>{WebUtility.HtmlEncode(notes)}</i></div>" : "")}
                            </div>
                            
                            <p>Vui lòng đăng nhập vào tài khoản SmartCV để xem chi tiết offer và nhấn <strong>Đồng ý nhận việc</strong> hoặc <strong>Từ chối</strong> trước thời hạn.</p>
                        </div>
                        <div style='background: #f1f5f9; padding: 20px; text-align: center; color: #64748b; font-size: 12.5px; border-top: 1px solid #e2e8f0;'>
                            <p style='margin: 0;'>Đây là email tự động từ hệ thống SmartCV. Vui lòng không trả lời email này.</p>
                            <p style='margin: 4px 0 0 0;'>&copy; {DateTime.Now.Year} SmartCV. All rights reserved.</p>
                        </div>
                    </div>";
                _emailQueue.EnqueueEmail(applicant.Email, offerSubject, offerBody);
            }

            return Json(new { success = true, message = "Gửi Offer thành công!" });
        }

        // API phản hồi Offer từ ứng viên
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RespondToOffer(int applicationId, string response)
        {
            var offer = await _context.JobOffers
                .Include(o => o.Application)
                    .ThenInclude(a => a.Job)
                        .ThenInclude(j => j.Company)
                .Include(o => o.Application)
                    .ThenInclude(a => a.Resume)
                .FirstOrDefaultAsync(o => o.ApplicationID == applicationId);

            if (offer == null)
                return Json(new { success = false, message = "Không tìm thấy thông tin Offer." });

            // Kiểm tra xem Offer này có phải của ứng viên hiện tại hay không
            var userIdClaim = User.FindFirst("UserID")?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId) || offer.Application.Resume.UserID != userId)
            {
                return Json(new { success = false, message = "Bạn không có quyền phản hồi Offer này." });
            }

            if (offer.Status != "Pending")
            {
                return Json(new { success = false, message = "Offer này đã được phản hồi trước đó." });
            }

            if (response != "Accepted" && response != "Declined")
            {
                return Json(new { success = false, message = "Trạng thái phản hồi không hợp lệ." });
            }

            // Cập nhật trạng thái của Offer
            offer.Status = response;

            // Cập nhật trạng thái của Application tương ứng
            if (response == "Accepted")
            {
                offer.Application.Status = "Accepted"; // Đồng ý nhận việc
            }
            else
            {
                offer.Application.Status = "DeclinedOffer"; // Từ chối nhận việc
            }

            await SyncTrackerForApplicationAsync(
                offer.Application,
                userId,
                response == "Accepted" ? "Ứng viên đã đồng ý nhận Offer" : "Ứng viên đã từ chối Offer");

            await _context.SaveChangesAsync();

            // Gửi thông báo cho Nhà tuyển dụng
            var recruiterId = offer.Application.Job.RecruiterID;
            var candidateName = User.Identity?.Name ?? "Ứng viên";
            string feedbackMsg = response == "Accepted" 
                ? $"Ứng viên \"{candidateName}\" đã ĐỒNG Ý nhận thư mời làm việc cho vị trí \"{offer.Application.Job.Title}\" 🎉."
                : $"Ứng viên \"{candidateName}\" đã TỪ CHỐI thư mời làm việc cho vị trí \"{offer.Application.Job.Title}\".";

            await NotificationController.CreateNotification(
                _context, _hubContext, recruiterId, "Application",
                $"Phản hồi Offer từ ứng viên",
                feedbackMsg,
                $"/Jobs/Candidates/{offer.Application.JobID}");

            // PERF-04: Đẩy email phản hồi Offer cho Nhà tuyển dụng sang BackgroundEmailQueue
            var recruiter = await _context.Users.FindAsync(recruiterId);
            if (recruiter != null)
            {
                string respSubject = $"[SmartCV] Phản hồi Job Offer vị trí {offer.Application.Job.Title} từ ứng viên";
                string respBody = $@"
                    <div style='font-family: &quot;Segoe UI&quot;, Arial, sans-serif; max-width: 600px; margin: 0 auto; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden; box-shadow: 0 4px 12px rgba(0,0,0,0.05);'>
                        <div style='background: linear-gradient(135deg, #0d6efd, #0a58ca); padding: 30px 20px; text-align: center; color: white;'>
                            <h2 style='margin: 0; font-size: 24px; font-weight: 700;'>Phản Hồi Thư Mời Nhận Việc 📧</h2>
                            <p style='margin: 8px 0 0 0; opacity: 0.9; font-size: 15px;'>Kết quả phản hồi của ứng viên tại {WebUtility.HtmlEncode(offer.Application.Job.Company.Name)}</p>
                        </div>
                        <div style='padding: 24px; color: #334155; line-height: 1.6; font-size: 15px;'>
                            <p>Xin chào <strong>{WebUtility.HtmlEncode(recruiter.FullName)}</strong>,</p>
                            <p>Hệ thống SmartCV xin thông báo kết quả phản hồi của ứng viên cho vị trí <strong>{WebUtility.HtmlEncode(offer.Application.Job.Title)}</strong>:</p>
                            
                            <div style='background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 16px; margin: 18px 0;'>
                                <div style='margin-bottom: 8px;'><strong>Ứng viên:</strong> <span>{WebUtility.HtmlEncode(User.Identity?.Name)}</span></div>
                                <div style='margin-bottom: 8px;'><strong>Vị trí:</strong> <span>{WebUtility.HtmlEncode(offer.Application.Job.Title)}</span></div>
                                <div style='margin-bottom: 8px;'><strong>Kết quả phản hồi:</strong> <span style='color: {(response == "Accepted" ? "#198754" : "#dc3545")}; font-weight: bold;'>{(response == "Accepted" ? "ĐỒNG Ý NHẬN VIỆC" : "TỪ CHỐI NHẬN VIỆC")}</span></div>
                            </div>
                            
                            <p>Vui lòng đăng nhập hệ thống để tiếp tục quy trình tuyển dụng và chuẩn bị các thủ tục Onboarding tiếp theo cho ứng viên nếu cần.</p>
                        </div>
                        <div style='background: #f1f5f9; padding: 20px; text-align: center; color: #64748b; font-size: 12.5px; border-top: 1px solid #e2e8f0;'>
                            <p style='margin: 0;'>Đây là email tự động từ hệ thống SmartCV. Vui lòng không trả lời email này.</p>
                            <p style='margin: 4px 0 0 0;'>&copy; {DateTime.Now.Year} SmartCV. All rights reserved.</p>
                        </div>
                    </div>";
                _emailQueue.EnqueueEmail(recruiter.Email, respSubject, respBody);
            }

            return Json(new { success = true, message = "Phản hồi Offer thành công!" });
        }

        [HttpGet]
        [Authorize(Roles = "Recruiter,Admin")]
        public async Task<IActionResult> PreviewCV(int applicationId)
        {
            var application = await _context.Applications
                .Include(a => a.Job)
                .Include(a => a.Resume)
                    .ThenInclude(r => r.CanvasDocument)
                .FirstOrDefaultAsync(a => a.ApplicationID == applicationId);

            if (application == null) return NotFound("Không tìm thấy đơn ứng tuyển.");

            // Kiểm tra quyền: Chỉ Admin hoặc Recruiter sở hữu Job này mới được xem
            var companyIdClaim = User.FindFirst("CompanyID")?.Value;
            int currentCompanyId = !string.IsNullOrEmpty(companyIdClaim) ? int.Parse(companyIdClaim) : 0;

            if (User.IsInRole("Recruiter") && application.Job.CompanyID != currentCompanyId)
            {
                return Forbid();
            }

            // Giữ nguyên trạng thái Pending khi HR chỉ mới mở xem CV;
            // HR chủ động bấm "+ Tiềm năng" trong Bảng ứng viên để chuyển sang Reviewing và đưa vào Kanban.

            if (application.Resume != null)
            {
                var candidateUser = await _context.Users.FirstOrDefaultAsync(u => u.UserID == application.Resume.UserID);
                ViewBag.IsOpenToWork = candidateUser?.IsOpenToWork ?? false;
                ViewBag.IsOwnerPro = candidateUser?.IsPro ?? false;
            }

            ViewBag.ResumeId = application.ResumeID;
            if (CanvasTemplateService.IsCanvasResume(application.Resume))
            {
                var canvasPayload = await CanvasTemplateService.BuildCanvasRenderPayloadAsync(_context, application.Resume!);
                ViewBag.TemplateDtoJson = canvasPayload.TemplateDtoJson;
                ViewBag.PagesJsonRaw = canvasPayload.PagesJsonRaw;
                ViewBag.GeneralJsonRaw = canvasPayload.GeneralJsonRaw;
                ViewBag.SectionsJsonRaw = canvasPayload.SectionsJsonRaw;
                ViewBag.MetadataJsonRaw = canvasPayload.MetadataJsonRaw;
                ViewBag.ThemeJsonRaw = canvasPayload.ThemeJsonRaw;
                ViewBag.BackUrl = $"/Jobs/Candidates/{application.JobID}";
                ViewBag.BackLabel = "Danh sách ứng viên";
                return View("~/Views/Resume/PublicViewerCanvas.cshtml", application.Resume);
            }

            return View("~/Views/Resume/PublicViewerCVVue.cshtml", application.Resume);
        }
        // ==========================================
        [HttpPost]
        [Authorize(Roles = "User,Admin,Recruiter")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApplyOneClick([FromBody] ApplyOneClickRequest request)
        {
            try
            {
                if (request == null || request.JobId <= 0 || request.ResumeId <= 0)
                    return Json(new { success = false, message = "Thông tin ứng tuyển không hợp lệ." });

                var userIdClaim = User.FindFirst("UserID")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(userIdClaim, out int userId))
                    return Json(new { success = false, message = "Bạn phải đăng nhập để ứng tuyển." });

                // BIZ-04: Khóa tuần tự theo cặp (userId:jobId) chống race condition khi double-click
                string lockKey = $"{userId}:{request.JobId}";
                var keyLock = _applyOneClickLocks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));
                await keyLock.WaitAsync();
                try
                {
                    // Validate Resume
                    var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == request.ResumeId && r.UserID == userId);
                    if (resume == null) return Json(new { success = false, message = "Lỗi: Không tìm thấy CV hoặc CV không thuộc về bạn." });

                    // Validate Job (chặn tin không còn mở hoặc đã quá hạn nộp hồ sơ)
                    var job = await _context.Jobs.FindAsync(request.JobId);
                    if (job == null) return Json(new { success = false, message = "Lỗi: Tin tuyển dụng không tồn tại hoặc đã bị xóa." });

                    if (job.Status != 1)
                        return Json(new { success = false, message = "Tin tuyển dụng này hiện không còn mở nhận hồ sơ." });

                    if (job.Deadline.HasValue && job.Deadline.Value.Date < DateTime.Today)
                        return Json(new { success = false, message = $"Tin tuyển dụng này đã hết hạn nộp hồ sơ (hạn nộp: {job.Deadline.Value:dd/MM/yyyy})." });

                    // Kiểm tra đơn đang hoạt động (chặn mọi trạng thái trừ Rejected / Withdrawn / DeclinedOffer)
                    bool alreadyApplied = await _context.Applications
                        .Include(a => a.Resume)
                        .AnyAsync(a => a.JobID == request.JobId
                                    && a.Resume.UserID == userId
                                    && !InactiveApplicationStatuses.Contains(a.Status));

                    if (alreadyApplied)
                        return Json(new { success = false, message = "Bạn đã nộp đơn cho vị trí này rồi. Vui lòng chờ nhà tuyển dụng phản hồi." });

                    // Kiểm tra & chuẩn hóa câu trả lời sàng lọc nếu tin tuyển dụng có câu hỏi sàng lọc
                    var screeningValidation = ScreeningQuestionHelper.ValidateAndNormalizeAnswers(
                        job.ScreeningQuestionsJson,
                        request.ScreeningAnswersJson);
                    if (!screeningValidation.IsValid)
                    {
                        return Json(new { success = false, message = screeningValidation.ErrorMessage });
                    }

                    // Register Application
                    var application = new Application
                    {
                        JobID = request.JobId,
                        ResumeID = request.ResumeId,
                        AppliedAt = DateTime.Now,
                        Status = "Pending",
                        ScreeningAnswersJson = screeningValidation.NormalizedJson
                    };

                    _context.Applications.Add(application);
                    await _context.SaveChangesAsync();

                    // Đồng bộ ngay thẻ theo dõi Kanban của ứng viên sang cột "Đã nộp" (Applied)
                    var existingTracker = await _context.ApplicationTrackers
                        .FirstOrDefaultAsync(t => t.UserID == userId && t.JobID == request.JobId);
                    if (existingTracker == null)
                    {
                        var newTracker = new ApplicationTracker
                        {
                            UserID = userId,
                            JobID = request.JobId,
                            ResumeID = request.ResumeId,
                            ApplicationID = application.ApplicationID,
                            KanbanStatus = "Applied",
                            LastSyncedOfficialStatus = application.Status,
                            SortOrder = 0,
                            CreatedAt = application.AppliedAt,
                            UpdatedAt = application.AppliedAt
                        };
                        newTracker.StatusHistories.Add(new ApplicationStatusHistory
                        {
                            UserID = userId,
                            FromStatus = null,
                            ToStatus = "Applied",
                            ChangeSource = "SystemSync",
                            Note = "Ứng tuyển trực tuyến qua SmartCV",
                            ChangedAt = application.AppliedAt
                        });
                        _context.ApplicationTrackers.Add(newTracker);
                    }
                    else
                    {
                        string prevKanbanStatus = existingTracker.KanbanStatus;
                        existingTracker.ApplicationID = application.ApplicationID;
                        existingTracker.ResumeID = request.ResumeId;
                        existingTracker.LastSyncedOfficialStatus = application.Status;
                        if (prevKanbanStatus != "Applied")
                        {
                            existingTracker.KanbanStatus = "Applied";
                            _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                            {
                                TrackerID = existingTracker.TrackerID,
                                UserID = userId,
                                FromStatus = prevKanbanStatus,
                                ToStatus = "Applied",
                                ChangeSource = "SystemSync",
                                Note = "Đã nộp hồ sơ ứng tuyển chính thức",
                                ChangedAt = DateTime.Now
                            });
                        }
                        existingTracker.UpdatedAt = DateTime.Now;
                    }
                    await _context.SaveChangesAsync();

                    // Tạo thông báo cho ứng viên khi ứng tuyển thành công
                    await NotificationController.CreateNotification(
                        _context, _hubContext, userId, "Application",
                        $"Ứng tuyển thành công",
                        $"Bạn đã nộp đơn ứng tuyển vị trí \"{job.Title}\". Hãy chờ nhà tuyển dụng phản hồi.",
                        "/Account/Applications");

                    // Gửi thông báo realtime cho các Nhà tuyển dụng thuộc công ty đăng tin, click vào mở thẳng /Jobs/Candidates/{jobId}
                    var candidateName = await _context.Users
                        .Where(u => u.UserID == userId)
                        .Select(u => u.FullName)
                        .FirstOrDefaultAsync();
                    string displayCandidate = !string.IsNullOrWhiteSpace(candidateName) ? candidateName : "Một ứng viên";

                    var companyRecruiterIds = await _context.Users
                        .Where(u => u.CompanyID == job.CompanyID && u.Role == "Recruiter" && u.UserID != userId)
                        .Select(u => u.UserID)
                        .ToListAsync();

                    foreach (var recruiterId in companyRecruiterIds)
                    {
                        await NotificationController.CreateNotification(
                            _context, _hubContext, recruiterId, "Application",
                            "Ứng viên mới ứng tuyển",
                            $"{displayCandidate} vừa nộp hồ sơ vào vị trí \"{job.Title}\".",
                            $"/Jobs/Candidates/{job.JobID}");
                    }

                    return Json(new { success = true, message = "Ứng tuyển thành công!" });
                }
                finally
                {
                    keyLock.Release();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi ApplyOneClick: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống, hãy liên hệ admin để giải quyết" });
            }
        }

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> WithdrawApplication(int applicationId)
        {
            try
            {
                var userId = CurrentUserId;
                if (userId == 0) return Json(new { success = false, message = "Hết phiên đăng nhập." });

                var application = await _context.Applications
                    .Include(a => a.Resume)
                    .FirstOrDefaultAsync(a => a.ApplicationID == applicationId && a.Resume.UserID == userId);

                if (application == null)
                    return Json(new { success = false, message = "Không tìm thấy đơn ứng tuyển này." });

                // Chỉ cho phép hủy nếu đơn vẫn đang chờ hoặc đang xem
                if (application.Status != "Pending" && application.Status != "Reviewing")
                    return Json(new { success = false, message = "Không thể hủy đơn đã được xử lý (Đã chấp nhận hoặc Từ chối)." });

                // Ngắt liên kết thẻ Kanban (NO ACTION FK) và cập nhật lịch sử trước khi xóa đơn ứng tuyển
                var linkedTrackers = await _context.ApplicationTrackers
                    .Where(t => t.ApplicationID == applicationId)
                    .ToListAsync();
                foreach (var tracker in linkedTrackers)
                {
                    string prevStatus = tracker.KanbanStatus;
                    tracker.ApplicationID = null;
                    tracker.LastSyncedOfficialStatus = null;
                    if (tracker.KanbanStatus == "Applied")
                    {
                        tracker.KanbanStatus = "Closed";
                        _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                        {
                            TrackerID = tracker.TrackerID,
                            UserID = tracker.UserID,
                            FromStatus = prevStatus,
                            ToStatus = "Closed",
                            ChangeSource = "SystemSync",
                            Note = "Đã hủy đơn ứng tuyển chính thức",
                            ChangedAt = DateTime.Now
                        });
                    }
                    tracker.UpdatedAt = DateTime.Now;
                }

                // Ngắt liên kết CandidateInterviewEvents.SourceScheduleID (NO ACTION FK) nếu có trước khi xóa đơn ứng tuyển
                var linkedEvents = await _context.CandidateInterviewEvents
                    .Include(e => e.SourceSchedule)
                    .Where(e => e.SourceSchedule != null && e.SourceSchedule.ApplicationID == applicationId)
                    .ToListAsync();
                foreach (var ev in linkedEvents)
                {
                    ev.SourceScheduleID = null;
                    ev.SourceType = "Personal";
                }

                _context.Applications.Remove(application);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Đã hủy đơn ứng tuyển thành công." });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi WithdrawApplication: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống, hãy liên hệ admin để giải quyết" });
            }
        }

        private bool IsLocalDemoHost()
        {
            if (User.IsInRole("Admin")) return true;
            var host = Request?.Host.Host ?? string.Empty;
            return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Hủy / xóa nhanh đơn ứng tuyển (phục vụ nút Hủy nhanh trên /Home/Jobs và nút Xóa demo trên /Jobs/Candidates).
        /// Chỉ cho phép hủy đơn đã xử lý (Accepted/Rejected/Interviewing/Offered) trên Localhost hoặc tài khoản Admin.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "User,Recruiter,Admin")]
        public async Task<IActionResult> QuickCancelApplication([FromBody] QuickCancelApplicationRequest request)
        {
            try
            {
                var userId = CurrentUserId;
                if (userId == 0) return Json(new { success = false, message = "Hết phiên đăng nhập." });

                Application? application = null;
                if (request.ApplicationId.HasValue && request.ApplicationId.Value > 0)
                {
                    application = await _context.Applications
                        .Include(a => a.Resume)
                        .Include(a => a.Job)
                        .FirstOrDefaultAsync(a => a.ApplicationID == request.ApplicationId.Value);
                }
                else if (request.JobId.HasValue && request.JobId.Value > 0)
                {
                    application = await _context.Applications
                        .Include(a => a.Resume)
                        .Include(a => a.Job)
                        .Where(a => a.JobID == request.JobId.Value && a.Resume != null && a.Resume.UserID == userId)
                        .OrderByDescending(a => a.AppliedAt)
                        .FirstOrDefaultAsync();
                }

                if (application == null)
                    return Json(new { success = false, message = "Không tìm thấy đơn ứng tuyển." });

                bool isAdmin = User.IsInRole("Admin");
                bool isOwnerCandidate = application.Resume != null && application.Resume.UserID == userId;
                bool isOwnerRecruiter = false;
                if (User.IsInRole("Recruiter") && application.Job != null)
                {
                    var companyId = await _context.Users
                        .Where(u => u.UserID == userId)
                        .Select(u => u.CompanyID)
                        .FirstOrDefaultAsync();
                    isOwnerRecruiter = companyId.HasValue && application.Job.CompanyID == companyId.Value;
                }

                if (!isAdmin && !isOwnerCandidate && !isOwnerRecruiter)
                    return Json(new { success = false, message = "Bạn không có quyền hủy đơn ứng tuyển này." });

                bool isProcessed = application.Status != "Pending" && application.Status != "Reviewing";
                if (isProcessed && !IsLocalDemoHost())
                    return Json(new { success = false, message = "Không thể hủy đơn đã xử lý trên môi trường thật." });

                int appId = application.ApplicationID;

                // Ngắt liên kết các bảng có FK NO ACTION trỏ tới Applications
                var linkedTrackers = await _context.ApplicationTrackers
                    .Where(t => t.ApplicationID == appId)
                    .ToListAsync();
                foreach (var tracker in linkedTrackers)
                {
                    tracker.ApplicationID = null;
                    tracker.LastSyncedOfficialStatus = null;
                    tracker.UpdatedAt = DateTime.Now;
                }

                var linkedEvents = await _context.CandidateInterviewEvents
                    .Include(e => e.SourceSchedule)
                    .Where(e => e.SourceSchedule != null && e.SourceSchedule.ApplicationID == appId)
                    .ToListAsync();
                foreach (var ev in linkedEvents)
                {
                    ev.SourceScheduleID = null;
                    ev.SourceType = "Personal";
                }

                var linkedGit = await _context.GitEvaluations
                    .Where(g => g.ApplicationId == appId)
                    .ToListAsync();
                foreach (var g in linkedGit) g.ApplicationId = null;

                var linkedAssessments = await _context.EnterpriseAssessments
                    .Where(e => e.ApplicationID == appId)
                    .ToListAsync();
                foreach (var ea in linkedAssessments) ea.ApplicationID = null;

                var linkedSchedules = await _context.InterviewSchedules
                    .Where(s => s.ApplicationID == appId)
                    .ToListAsync();
                if (linkedSchedules.Count > 0) _context.InterviewSchedules.RemoveRange(linkedSchedules);

                var linkedOffers = await _context.JobOffers
                    .Where(o => o.ApplicationID == appId)
                    .ToListAsync();
                if (linkedOffers.Count > 0) _context.JobOffers.RemoveRange(linkedOffers);

                _context.Applications.Remove(application);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Đã hủy/xóa đơn ứng tuyển thành công." });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi QuickCancelApplication: " + ex.Message);
                return Json(new { success = false, message = "Không thể xóa đơn ứng tuyển: " + ex.Message });
            }
        }

        // Đồng bộ tự động thẻ Kanban của ứng viên khi trạng thái đơn ứng tuyển thay đổi
        private async Task SyncTrackerForApplicationAsync(Application application, int applicantUserId, string note)
        {
            string targetStatus = ApplicationKanbanService.MapOfficialStatusToKanban(application.Status);
            var tracker = await _context.ApplicationTrackers
                .FirstOrDefaultAsync(t => t.UserID == applicantUserId && t.JobID == application.JobID);

            if (tracker == null)
            {
                tracker = new ApplicationTracker
                {
                    UserID = applicantUserId,
                    JobID = application.JobID,
                    ResumeID = application.ResumeID,
                    ApplicationID = application.ApplicationID,
                    KanbanStatus = targetStatus,
                    LastSyncedOfficialStatus = application.Status,
                    SortOrder = 0,
                    CreatedAt = application.AppliedAt,
                    UpdatedAt = DateTime.Now
                };
                tracker.StatusHistories.Add(new ApplicationStatusHistory
                {
                    UserID = applicantUserId,
                    FromStatus = null,
                    ToStatus = targetStatus,
                    ChangeSource = "OfficialUpdate",
                    Note = note,
                    ChangedAt = DateTime.Now
                });
                _context.ApplicationTrackers.Add(tracker);
            }
            else
            {
                string prevStatus = tracker.KanbanStatus;
                tracker.ApplicationID = application.ApplicationID;
                tracker.ResumeID = application.ResumeID;
                tracker.LastSyncedOfficialStatus = application.Status;
                tracker.UpdatedAt = DateTime.Now;

                if (!string.Equals(prevStatus, targetStatus, StringComparison.OrdinalIgnoreCase))
                {
                    tracker.KanbanStatus = targetStatus;
                    _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                    {
                        TrackerID = tracker.TrackerID,
                        UserID = applicantUserId,
                        FromStatus = prevStatus,
                        ToStatus = targetStatus,
                        ChangeSource = "OfficialUpdate",
                        Note = note,
                        ChangedAt = DateTime.Now
                    });
                }
            }
        }
    }

    public class ApplyOneClickRequest
    {
        public int JobId { get; set; }
        public int ResumeId { get; set; }
        public string? ScreeningAnswersJson { get; set; }
    }

    public class QuickCancelApplicationRequest
    {
        public int? ApplicationId { get; set; }
        public int? JobId { get; set; }
    }

    public class SkillStat
    {
        public string Skill { get; set; } = string.Empty;
        public int Count { get; set; }
        public int Percentage { get; set; }
    }
}
