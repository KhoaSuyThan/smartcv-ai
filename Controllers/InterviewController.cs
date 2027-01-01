using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using DoAnCS.Data;
using DoAnCS.Hubs;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Models.ViewModels;
using DoAnCS.Services;

namespace DoAnCS.Controllers
{
    [Authorize]
    public class InterviewController : BaseController
    {
        private readonly AppDbContext _context;
        private readonly IAIService _aiService;
        private readonly IOllamaService _ollamaService;
        private readonly IFillerWordAnalysisService _fillerAnalysisService;
        private readonly ISpeechWpmService _speechWpmService;
        private readonly IEmotionDeliveryService _emotionDeliveryService;
        private readonly IInterviewEmotionConfigService _emotionConfigService;
        private readonly IInterviewConfigService? _interviewConfigService;
        private readonly IAiQuotaService _aiQuotaService;
        private readonly IInterviewQuestionBankService _questionBankService;
        private readonly IHubContext<UserSessionHub> _hubContext;
        private readonly IResumeDataExtractor _resumeDataExtractor;
        private readonly ICvParsingService _cvParsingService;
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;
        private readonly IMemoryCache? _cache;
        private readonly InterviewAiBackgroundService? _interviewAiBg;
        private readonly IAdaptiveLevelService? _adaptiveLevelService;

        public InterviewController(
            AppDbContext context,
            IAIService aiService,
            IOllamaService ollamaService,
            IFillerWordAnalysisService fillerAnalysisService,
            ISpeechWpmService speechWpmService,
            IEmotionDeliveryService emotionDeliveryService,
            IInterviewEmotionConfigService emotionConfigService,
            IAiQuotaService aiQuotaService,
            IInterviewQuestionBankService questionBankService,
            IHubContext<UserSessionHub> hubContext,
            IResumeDataExtractor resumeDataExtractor,
            ICvParsingService cvParsingService,
            IWebHostEnvironment env,
            IConfiguration config,
            IInterviewConfigService? interviewConfigService = null,
            IMemoryCache? cache = null,
            InterviewAiBackgroundService? interviewAiBg = null,
            IAdaptiveLevelService? adaptiveLevelService = null)
        {
            _context = context;
            _aiService = aiService;
            _ollamaService = ollamaService;
            _fillerAnalysisService = fillerAnalysisService;
            _speechWpmService = speechWpmService;
            _emotionDeliveryService = emotionDeliveryService;
            _emotionConfigService = emotionConfigService;
            _interviewConfigService = interviewConfigService;
            _aiQuotaService = aiQuotaService;
            _questionBankService = questionBankService;
            _hubContext = hubContext;
            _resumeDataExtractor = resumeDataExtractor;
            _cvParsingService = cvParsingService;
            _env = env;
            _config = config;
            _cache = cache;
            _interviewAiBg = interviewAiBg;
            _adaptiveLevelService = adaptiveLevelService;
        }

        private async Task<InterviewConfig> GetInterviewConfigAsync()
        {
            if (_interviewConfigService != null)
            {
                return await _interviewConfigService.GetAsync();
            }
            return new InterviewConfig
            {
                Id = 1,
                EnableEmotionTracking = _emotionConfigService.IsEmotionTrackingEnabled()
            };
        }

        /// <summary>
        /// Trích xuất hồ sơ sạch (Vue, Canvas, PDF). Nếu CV PDF chưa có clean_text (tải lên khi Python AI tắt),
        /// tự động quét cứu hộ từ tệp PDF gốc trên đĩa và lưu lại vào DB để tái sử dụng cho phỏng vấn & so khớp.
        /// </summary>
        private async Task<CandidateMatchProfile> EnsureAndExtractResumeProfileAsync(Resume resume)
        {
            var profile = _resumeDataExtractor.ExtractProfile(resume);
            bool isPdfResume = string.Equals(resume.EditorType, "pdf", StringComparison.OrdinalIgnoreCase)
                || string.Equals(profile.InsufficientReason, "PDF_NOT_PARSED", StringComparison.OrdinalIgnoreCase);

            if (isPdfResume && !profile.HasSufficientData && !string.IsNullOrWhiteSpace(resume.FileUploadUrl))
            {
                try
                {
                    string relPath = resume.FileUploadUrl.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
                    string uploadsRoot = AppRuntimeHelper.GetUploadsFolder(_config, _env.ContentRootPath);
                    string physicalPath = Path.Combine(uploadsRoot, relPath);

                    if (!System.IO.File.Exists(physicalPath) && !string.IsNullOrWhiteSpace(_env.WebRootPath))
                    {
                        physicalPath = Path.Combine(_env.WebRootPath, relPath);
                    }

                    if (System.IO.File.Exists(physicalPath))
                    {
                        using var fs = new FileStream(physicalPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                        var extractRes = await _cvParsingService.ExtractRawTextFromPdfAsync(fs, Path.GetFileName(physicalPath));
                        if (extractRes.Success && !string.IsNullOrWhiteSpace(extractRes.RawText) && extractRes.RawText.Trim().Length >= 50)
                        {
                            var refreshedPayload = new
                            {
                                is_pdf_upload = true,
                                clean_text = extractRes.RawText.Trim(),
                                language = "auto",
                                word_count = extractRes.WordCount,
                                original_file_name = Path.GetFileName(physicalPath)
                            };
                            resume.JsonContent = JsonSerializer.Serialize(refreshedPayload);
                            if (string.IsNullOrWhiteSpace(resume.JobTitle) && !string.IsNullOrWhiteSpace(resume.Title))
                            {
                                resume.JobTitle = resume.Title.Length > 100 ? resume.Title.Substring(0, 100) : resume.Title;
                            }
                            resume.UpdatedAt = DateTime.Now;
                            await _context.SaveChangesAsync();

                            profile = _resumeDataExtractor.ExtractProfile(resume);
                        }
                        else
                        {
                            TempData["WarningMessage"] = "Không thể trích xuất nội dung chi tiết từ tệp CV PDF (có thể là file scan hoặc dịch vụ AI trích xuất PDF đang tắt). Hệ thống tạm dùng tiêu đề hồ sơ để tạo câu hỏi.";
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Interview PDF Auto-Extract Warning] {ex.Message}");
                }
            }

            return profile;
        }

        /// <summary>
        /// Trích xuất chẩn đoán kỹ năng từ SmartMatch Cache (Data/JobMatchResults/{jobId}.json)
        /// hoặc từ chính nội dung CV (hỗ trợ đồng nhất Vue, Canvas và PDF) nếu chưa từng quét qua Job cụ thể.
        /// </summary>
        private async Task<(List<string> unverifiedSkills, List<string> missingSkills, string seniority, string jobTitle)> ExtractSkillDiagnosticsAsync(Resume resume, int? jobId, Job? jobEntity = null, CandidateMatchProfile? preExtractedProfile = null)
        {
            var profile = preExtractedProfile ?? _resumeDataExtractor.ExtractProfile(resume);
            var unverifiedSkills = new List<string>();
            var missingSkills = new List<string>();
            string seniority = "Mid-level";
            string fallbackRoleTitle = !string.IsNullOrWhiteSpace(resume.JobTitle)
                ? resume.JobTitle.Trim()
                : (!string.IsNullOrWhiteSpace(profile.Title) ? profile.Title.Trim()
                : (!string.IsNullOrWhiteSpace(resume.Title) ? resume.Title.Trim() : "Kỹ sư phần mềm"));
            string jobTitle = fallbackRoleTitle;

            // 1. Thử lấy từ cache SmartMatch nếu có JobID
            if (jobId.HasValue && jobId.Value > 0)
            {
                try
                {
                    string cachePath = Path.Combine(AppRuntimeHelper.ContentRootPath, "Data", "JobMatchResults", $"{jobId.Value}.json");
                    if (System.IO.File.Exists(cachePath))
                    {
                        string jsonContent = await System.IO.File.ReadAllTextAsync(cachePath);
                        using (JsonDocument doc = JsonDocument.Parse(jsonContent))
                        {
                            var root = doc.RootElement;
                            if (root.TryGetProperty("jobTitle", out var jtProp) && !string.IsNullOrWhiteSpace(jtProp.GetString()))
                            {
                                jobTitle = jtProp.GetString()!;
                            }

                            if (root.TryGetProperty("candidates", out var candsProp) && candsProp.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var cand in candsProp.EnumerateArray())
                                {
                                    int cResumeId = 0;
                                    if (cand.TryGetProperty("resumeId", out var rIdProp))
                                    {
                                        cResumeId = rIdProp.ValueKind == JsonValueKind.Number ? rIdProp.GetInt32() : (int.TryParse(rIdProp.GetString(), out int p) ? p : 0);
                                    }

                                    if (cResumeId == resume.ResumeID)
                                    {
                                        if (cand.TryGetProperty("unverifiedSkills", out var unvProp) && unvProp.ValueKind == JsonValueKind.Array)
                                        {
                                            unverifiedSkills = unvProp.EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList()!;
                                        }
                                        if (cand.TryGetProperty("missingSkills", out var misProp) && misProp.ValueKind == JsonValueKind.Array)
                                        {
                                            missingSkills = misProp.EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList()!;
                                        }
                                        if (cand.TryGetProperty("seniorityFit", out var senProp) && !string.IsNullOrWhiteSpace(senProp.GetString()))
                                        {
                                            seniority = senProp.GetString()!;
                                        }
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Interview ExtractSkillDiagnostics Cache Error] {ex.Message}");
                }
            }

            // 2. Nếu có Job (từ database) và chưa có đủ chẩn đoán kỹ năng từ cache
            if (jobId.HasValue && jobId.Value > 0 && (!unverifiedSkills.Any() || string.IsNullOrWhiteSpace(jobTitle) || jobTitle == fallbackRoleTitle))
            {
                if (jobEntity == null)
                {
                    jobEntity = await _context.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.JobID == jobId.Value);
                }

                if (jobEntity != null)
                {
                    jobTitle = jobEntity.Title;

                    // Dùng bộ trích xuất chuẩn để lấy đủ kỹ năng từ cả CV Vue, CV Canvas và CV PDF tải lên
                    var cvSkillsList = profile.Skills
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    string jobContext = BuildJobProfessionalContext(jobEntity);
                    var diag = DiagnoseSkillGaps(cvSkillsList, jobContext);

                    if (!unverifiedSkills.Any())
                    {
                        unverifiedSkills = diag.MatchedSkills.Take(4).ToList();
                    }
                    if (!missingSkills.Any())
                    {
                        missingSkills = diag.GapSkills.Take(3).ToList();
                    }
                }
            }

            // 3. Nếu chưa có unverifiedSkills từ cache/JD, tự động trích xuất từ hồ sơ CV đã chuẩn hóa (Vue/Canvas/PDF)
            if (!unverifiedSkills.Any())
            {
                var cvSkills = profile.Skills
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (cvSkills.Any())
                {
                    // Các kỹ năng có trong CV cần được phỏng vấn chuyên sâu để kiểm chứng thực tế
                    unverifiedSkills = cvSkills.Take(4).ToList();
                    if (cvSkills.Count > 4)
                    {
                        missingSkills = cvSkills.Skip(4).Take(2).ToList();
                    }
                }
                else
                {
                    // Dự phòng các kỹ năng cốt lõi theo chuyên môn
                    unverifiedSkills = new List<string> { "Xử lý hiệu năng hệ thống", "Kiến trúc ứng dụng", "Giải quyết sự cố kỹ thuật" };
                    missingSkills = new List<string> { "Tối ưu hóa cơ sở dữ liệu", "CI/CD & DevOps" };
                }
            }

            return (unverifiedSkills, missingSkills, seniority, jobTitle);
        }

        #region 1. CHỨC NĂNG LUYỆN TẬP TỰ DO (ỨNG VIÊN)

        /// <summary>
        /// Trích xuất ngữ cảnh chuyên môn tối giản từ tin tuyển dụng (JD) phục vụ phỏng vấn AI.
        /// Giới hạn chặt chẽ ở chức danh, yêu cầu kỹ thuật và nhiệm vụ chuyên môn; loại bỏ hoàn toàn PII, mức lương, địa chỉ và thông tin nội bộ.
        /// Xử lý an toàn khi JD thiếu trường Yêu cầu (Requirements rỗng) bằng cách khai thác nhiệm vụ từ Mô tả (Description) hoặc chức danh.
        /// </summary>
        private static string BuildJobProfessionalContext(Job job)
        {
            string title = !string.IsNullOrWhiteSpace(job.Title) ? job.Title.Trim() : "Kỹ sư chuyên môn";
            string req = !string.IsNullOrWhiteSpace(job.Requirements) ? job.Requirements.Trim() : "";
            string desc = !string.IsNullOrWhiteSpace(job.Description) ? job.Description.Trim() : "";

            if (!string.IsNullOrWhiteSpace(req))
            {
                string sanitizedReq = MinimizeCvAndJobContext(req);
                if (sanitizedReq.Length > 600) sanitizedReq = sanitizedReq.Substring(0, 600) + "...";
                return $"Vị trí công việc: {title}. Yêu cầu chuyên môn: {sanitizedReq}";
            }

            if (!string.IsNullOrWhiteSpace(desc))
            {
                string sanitizedDesc = MinimizeCvAndJobContext(desc);
                if (sanitizedDesc.Length > 500) sanitizedDesc = sanitizedDesc.Substring(0, 500) + "...";
                return $"Vị trí công việc: {title}. Nhiệm vụ chuyên môn: {sanitizedDesc}";
            }

            return $"Vị trí công việc: {title}. Yêu cầu chuyên môn: Năng lực kỹ thuật, tư duy kiến trúc và kỹ năng giải quyết bài toán thực tế của vị trí {title}.";
        }

        // Trang chủ Luyện phỏng vấn tự do: Cho phép chọn CV và chế độ luyện tập
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> Practice(int? jobId = null, int? resumeId = null)
        {
            int userId = CurrentUserId;
            // Chỉ hiện mẫu CV đã có public trong Profile
            var resumes = await _context.Resumes
                .Where(r => r.UserID == userId && r.IsPublic == true)
                .OrderByDescending(r => r.UpdatedAt)
                .ToListAsync();

            int? selectedResumeId = null;
            if (resumeId.HasValue && resumeId.Value > 0)
            {
                var requestedResume = await _context.Resumes
                    .FirstOrDefaultAsync(r => r.ResumeID == resumeId.Value && r.UserID == userId);

                if (requestedResume != null)
                {
                    selectedResumeId = requestedResume.ResumeID;
                    if (!resumes.Any(r => r.ResumeID == requestedResume.ResumeID))
                    {
                        resumes.Insert(0, requestedResume);
                    }
                }
            }

            // Lấy thông tin user để kiểm tra Pro & cấu hình phỏng vấn động từ Admin Tab 3
            var user = await _context.Users.FindAsync(userId);
            bool isPro = user != null && user.IsPro;
            var ivCfg = await GetInterviewConfigAsync();
            int maxDailySessions = ivCfg.DailySessionLimit;

            // Đếm số lượt phỏng vấn tự do đã thực hiện trong ngày hôm nay (tổng cả 2 loại Tự luận và Trắc nghiệm)
            var today = DateTime.Today;
            var todaySessionsCount = await _context.InterviewSessions
                .CountAsync(s => s.UserID == userId && 
                                 (s.InterviewType == 0 || s.InterviewType == 1) && 
                                 s.CreatedAt >= today);

            // Lấy lịch sử các phiên phỏng vấn luyện tập
            var history = await _context.InterviewSessions
                .Include(s => s.Resume)
                .Where(s => s.UserID == userId && s.InterviewType != 2)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            // Lấy danh sách các tin tuyển dụng đang mở để ứng viên có thể chọn phỏng vấn theo Job mục tiêu
            var targetJobs = await _context.Jobs
                .Include(j => j.Company)
                .Where(j => j.Status == 1)
                .OrderByDescending(j => j.CreatedAt)
                .Take(20)
                .Select(j => new TargetJobOption { JobID = j.JobID, Title = j.Title, CompanyName = j.Company != null ? j.Company.Name : "Doanh nghiệp tuyển dụng" })
                .ToListAsync();

            ViewBag.Resumes = resumes;
            ViewBag.History = history;
            ViewBag.TodaySessionsCount = todaySessionsCount;
            ViewBag.MaxDailySessions = maxDailySessions;
            ViewBag.IsPro = isPro;
            int? selectedJobId = null;
            if (jobId.HasValue && jobId.Value > 0)
            {
                var requestedJob = await _context.Jobs
                    .Include(j => j.Company)
                    .FirstOrDefaultAsync(j => j.JobID == jobId.Value);

                if (requestedJob == null)
                {
                    TempData["ErrorMessage"] = "Tin tuyển dụng được yêu cầu không tồn tại hoặc đã bị xóa.";
                }
                else
                {
                    bool isPublic = requestedJob.Status == 1;
                    bool isApplied = await _context.Applications.AnyAsync(a => a.JobID == requestedJob.JobID && a.Resume.UserID == userId);
                    bool isTracked = await _context.ApplicationTrackers.AnyAsync(t => t.JobID == requestedJob.JobID && t.UserID == userId);
                    bool isAdmin = User.IsInRole("Admin");

                    if (!isPublic && !isApplied && !isTracked && !isAdmin)
                    {
                        TempData["ErrorMessage"] = "Tin tuyển dụng này hiện không công khai hoặc bạn không có quyền truy cập.";
                    }
                    else
                    {
                        selectedJobId = requestedJob.JobID;
                        if (!targetJobs.Any(j => j.JobID == requestedJob.JobID))
                        {
                            targetJobs.Insert(0, new TargetJobOption
                            {
                                JobID = requestedJob.JobID,
                                Title = requestedJob.Title,
                                CompanyName = requestedJob.Company != null ? requestedJob.Company.Name : "Doanh nghiệp tuyển dụng"
                            });
                        }
                    }
                }
            }

            ViewBag.TargetJobs = targetJobs;
            ViewBag.SelectedJobId = selectedJobId;
            ViewBag.SelectedResumeId = selectedResumeId;
            // Đồng bộ trạng thái mặc định công tắc Dự phòng Cloud AI (Groq) từ /Admin/GeminiConfig
            ViewBag.DefaultCloudFallback = await _aiService.IsCloudFallbackEnabledAsync();
            ViewBag.InterviewConfig = ivCfg;
            ViewBag.EnableEmotionTracking = ivCfg.EnableEmotionTracking;
            ViewBag.PassThresholdPercent = ivCfg.PassThresholdPercent;

            // Nạp lịch sử & bộ đếm Phiên phỏng vấn 2 vòng hôm nay (Multi-Round)
            var recentRuns = new List<InterviewRun>();
            int todayRunsCount = 0;
            try
            {
                recentRuns = await _context.InterviewRuns
                    .AsNoTracking()
                    .Where(r => r.UserID == userId)
                    .OrderByDescending(r => r.StartedAt)
                    .Take(10)
                    .ToListAsync();
                todayRunsCount = await _context.InterviewRuns
                    .CountAsync(r => r.UserID == userId && r.StartedAt >= today);
            }
            catch { }
            ViewBag.RecentRuns = recentRuns;
            ViewBag.TodayRunsCount = todayRunsCount;

            // SMARTCV-81 & SMARTCV-82: Bậc năng lực thích ứng 3 cấp, Lộ trình 7 ngày hợp nhất & Biểu đồ tiến bộ
            ViewBag.Tracks = _questionBankService.GetTrackOptions().ToList();
            ViewBag.TotalApprovedBankCount = _questionBankService.TotalPoolCount;

            var trackLevels = _adaptiveLevelService != null
                ? await _adaptiveLevelService.GetStudentTrackLevelsAsync(userId)
                : _questionBankService.GetTrackOptions().Select(t => new StudentTrackLevelDto
                {
                    TrackKey = t.Key,
                    TrackLabel = t.Label,
                    CurrentLevel = 1,
                    LevelLabel = "Cơ bản"
                }).ToList();
            ViewBag.TrackLevels = trackLevels;

            ViewBag.UnifiedRoadmap = await BuildUnifiedStudentRoadmapAsync(userId, recentRuns, ivCfg);
            ViewBag.ProgressChartPoints = BuildStudentProgressChartPoints(recentRuns, history);
            return View();
        }



        // Bắt đầu một phiên phỏng vấn luyện tập mới
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> StartPracticeSession(int? resumeId, int interviewType, int questionCount, int? jobId = null, string targetMode = "cv", bool enableCloudFallback = true, int? durationMinutes = null, string? trackKey = null, byte? targetLevel = null)
        {
            int userId = CurrentUserId;
            bool isZeroAiBankMode = interviewType == 3 || interviewType == 4;
            targetMode = (targetMode ?? "cv").Trim().ToLowerInvariant();
            if (targetMode != "cv" && targetMode != "jd" && targetMode != "track")
                targetMode = "cv";
            // User thường luôn dùng trạng thái công tắc tổng từ /Admin/GeminiConfig; Admin có thể ghi đè tạm ngay tại phòng phỏng vấn
            bool defaultCloudFallback = await _aiService.IsCloudFallbackEnabledAsync();
            bool effectiveCloudFallback = User.IsInRole("Admin") ? enableCloudFallback : defaultCloudFallback;

            if (interviewType != 0 && interviewType != 1 && interviewType != 3 && interviewType != 4)
            {
                TempData["ErrorMessage"] = "Hình thức phỏng vấn không hợp lệ.";
                return RedirectToAction(nameof(Practice));
            }

            // 1. Đọc cấu hình phỏng vấn động từ Admin Tab 3 (có hiệu lực tức thì)
            var ivCfg = await GetInterviewConfigAsync();
            var user = await _context.Users.FindAsync(userId);
            bool isPro = user != null && user.IsPro;

            if (!isZeroAiBankMode)
            {
                var aiQuota = await _aiQuotaService.CheckQuotaAsync(userId, User);
                if (!aiQuota.Allowed)
                {
                    TempData["ErrorMessage"] = aiQuota.Message;
                    return RedirectToAction(nameof(Practice));
                }

                int maxDailySessions = ivCfg.DailySessionLimit;
                var today = DateTime.Today;
                var todaySessionsCount = await _context.InterviewSessions
                    .CountAsync(s => s.UserID == userId &&
                                     (s.InterviewType == 0 || s.InterviewType == 1) &&
                                     s.CreatedAt >= today);

                if (todaySessionsCount >= maxDailySessions)
                {
                    TempData["ErrorMessage"] = $"Bạn đã đạt giới hạn tối đa {maxDailySessions} lượt phỏng vấn AI trong ngày hôm nay. Bạn vẫn có thể luyện không giới hạn ở mục Thực chiến Code & Tình huống Thực tế, hoặc nâng cấp Pro.";
                    return RedirectToAction(nameof(Practice));
                }
            }

            // 2. Xác thực CV khi chọn nguồn "Theo CV" hoặc "Theo CV + JD"; nguồn "Theo chuyên ngành" không bắt buộc có CV
            Resume? resume = null;
            if (targetMode != "track")
            {
                if (!resumeId.HasValue || resumeId.Value <= 0)
                {
                    TempData["ErrorMessage"] = "Vui lòng chọn hồ sơ CV hợp lệ hoặc chuyển sang chế độ Theo chuyên ngành.";
                    return RedirectToAction(nameof(Practice));
                }

                resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == resumeId.Value && r.UserID == userId);
                if (resume == null)
                {
                    TempData["ErrorMessage"] = "Không tìm thấy CV hợp lệ.";
                    return RedirectToAction(nameof(Practice));
                }
            }
            else
            {
                resumeId = null;
                jobId = null;
            }

            Job? targetJob = null;
            string jobProfessionalContext = "";

            // 3. Phân biệt rõ 3 nguồn phỏng vấn: "Theo CV" | "Theo CV + JD" | "Theo chuyên ngành"
            if (targetMode == "cv" || targetMode == "track")
            {
                // Tuyệt đối KHÔNG tự động gán JobID khi luyện theo CV hoặc theo Chuyên ngành
                jobId = null;
            }
            else if (targetMode == "jd")
            {
                // Người dùng chọn "Theo CV + JD": Bắt buộc phải chọn JD cụ thể và kiểm tra quyền truy cập
                if (!jobId.HasValue || jobId.Value <= 0)
                {
                    TempData["ErrorMessage"] = "Vui lòng chọn một tin tuyển dụng (JD) cụ thể để bắt đầu phỏng vấn.";
                    return RedirectToAction(nameof(Practice));
                }

                targetJob = await _context.Jobs
                    .Include(j => j.Company)
                    .FirstOrDefaultAsync(j => j.JobID == jobId.Value);

                if (targetJob == null)
                {
                    // Backend từ chối JD không tồn tại, tuyệt đối không tự thay bằng JD khác
                    TempData["ErrorMessage"] = "Tin tuyển dụng đã chọn không tồn tại hoặc đã bị xóa.";
                    return RedirectToAction(nameof(Practice));
                }

                bool isPublicJob = targetJob.Status == 1;
                bool isApplied = await _context.Applications.AnyAsync(a => a.JobID == targetJob.JobID && a.Resume.UserID == userId);
                bool isTracked = await _context.ApplicationTrackers.AnyAsync(t => t.JobID == targetJob.JobID && t.UserID == userId);
                bool isAdmin = User.IsInRole("Admin");

                if (!isPublicJob && !isApplied && !isTracked && !isAdmin)
                {
                    // Backend từ chối JD không có quyền truy cập, tuyệt đối không tự thay bằng JD khác
                    TempData["ErrorMessage"] = "Tin tuyển dụng này hiện không công khai hoặc bạn không có quyền truy cập.";
                    return RedirectToAction(nameof(Practice));
                }

                // Giới hạn ngữ cảnh gửi AI vào chức danh, yêu cầu và nhiệm vụ chuyên môn cần thiết
                jobProfessionalContext = BuildJobProfessionalContext(targetJob);
            }

            // 4. Giới hạn số câu hỏi hợp lệ theo cấu hình động Admin Tab 3 (phòng ngừa Client gửi sai lệch)
            if (interviewType == 0) // STAR
            {
                int minQ = 1;
                int maxQ = Math.Max(1, ivCfg.StarMaxQuestionCount);
                questionCount = Math.Clamp(questionCount, minQ, maxQ);
            }
            else if (interviewType == 1) // Trắc nghiệm
            {
                int minQ = 1;
                int maxQ = Math.Max(1, ivCfg.QuizMaxQuestionCount);
                questionCount = Math.Clamp(questionCount, minQ, maxQ);
            }
            else if (interviewType == 3) // Thực chiến Code & Săn lỗi (Zero-AI Bank)
            {
                int maxPool = Math.Min(Math.Max(1, ivCfg.CodeMaxQuestionCount), Math.Max(1, _questionBankService.CodeAndBugHuntPoolCount));
                questionCount = Math.Clamp(questionCount, 1, maxPool);
            }
            else if (interviewType == 4) // Tình huống Thực tế / Case Study (Zero-AI Bank)
            {
                int maxPool = Math.Min(Math.Max(1, ivCfg.CaseMaxQuestionCount), Math.Max(1, _questionBankService.CaseStudyPoolCount));
                questionCount = Math.Clamp(questionCount, 1, maxPool);
            }

            // Trích xuất ngữ cảnh chuyên môn từ CV (nếu có) hoặc từ Chuyên ngành IT đã chọn
            var allTracks = _questionBankService.GetTrackOptions();
            var selectedTrackOpt = allTracks.FirstOrDefault(t => string.Equals(t.Key, trackKey, StringComparison.OrdinalIgnoreCase))
                ?? allTracks.FirstOrDefault();

            CandidateMatchProfile? resumeProfile = null;
            string effectiveJobTitle;
            List<string> extractedSkills;
            string cvSummary = "";

            if (resume != null)
            {
                resumeProfile = await EnsureAndExtractResumeProfileAsync(resume);
                effectiveJobTitle = !string.IsNullOrWhiteSpace(resume.JobTitle)
                    ? resume.JobTitle.Trim()
                    : (!string.IsNullOrWhiteSpace(resumeProfile.Title) ? resumeProfile.Title.Trim()
                    : (!string.IsNullOrWhiteSpace(resume.Title) ? resume.Title.Trim() : "Ứng viên chuyên môn"));

                extractedSkills = resumeProfile.Skills
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (interviewType == 1)
                {
                    // CHẾ ĐỘ TRẮC NGHIỆM: Chỉ truyền Vị trí chuyên môn, Kỹ năng (và trích đoạn chuyên môn đã lọc PII với CV PDF/đa ngành)
                    cvSummary = $"Vị trí chuyên môn: {effectiveJobTitle}. Kỹ năng công nghệ: {string.Join(", ", extractedSkills)}.";
                    if (extractedSkills.Count < 3 && !string.IsNullOrWhiteSpace(resumeProfile.CleanTextForEmbedding))
                    {
                        string cleanExcerpt = resumeProfile.CleanTextForEmbedding.Length > 600
                            ? resumeProfile.CleanTextForEmbedding.Substring(0, 600)
                            : resumeProfile.CleanTextForEmbedding;
                        cvSummary += $" Nội dung chuyên môn (đã lọc PII): {cleanExcerpt}";
                    }
                }
                else
                {
                    // CHẾ ĐỘ CHAT TỰ LUẬN 1-1: Đầy đủ ngữ cảnh dự án/kinh nghiệm sạch cho cả Vue, Canvas và PDF
                    string summaryPart = !string.IsNullOrWhiteSpace(resumeProfile.Summary) ? resumeProfile.Summary : (resume.Summary ?? "");
                    cvSummary = $"Vị trí ứng tuyển: {effectiveJobTitle}.";
                    if (!string.IsNullOrWhiteSpace(summaryPart))
                    {
                        cvSummary += $" Giới thiệu: {summaryPart}.";
                    }
                    if (!string.IsNullOrWhiteSpace(resumeProfile.ExperienceSummary))
                    {
                        string expExcerpt = resumeProfile.ExperienceSummary.Length > 1500
                            ? resumeProfile.ExperienceSummary.Substring(0, 1500)
                            : resumeProfile.ExperienceSummary;
                        cvSummary += $" Kinh nghiệm & Dự án: {expExcerpt}.";
                    }
                    else if (!string.IsNullOrWhiteSpace(resumeProfile.CleanTextForEmbedding))
                    {
                        string cleanExcerpt = resumeProfile.CleanTextForEmbedding.Length > 1500
                            ? resumeProfile.CleanTextForEmbedding.Substring(0, 1500)
                            : resumeProfile.CleanTextForEmbedding;
                        cvSummary += $" Nội dung hồ sơ (đã lọc PII): {cleanExcerpt}.";
                    }
                    cvSummary += $" Kỹ năng chuyên môn: {string.Join(", ", extractedSkills)}.";
                }
            }
            else
            {
                // Chế độ "Theo chuyên ngành" (không cần CV): xây ngữ cảnh trực tiếp từ chuyên ngành IT mục tiêu
                effectiveJobTitle = selectedTrackOpt?.Label ?? "Kỹ sư Công nghệ Thông tin";
                string shortDesc = selectedTrackOpt?.ShortDesc ?? effectiveJobTitle;
                extractedSkills = shortDesc
                    .Split(new[] { ',', '/', '·', ';', '(', ')' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim())
                    .Where(x => x.Length >= 2)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (!extractedSkills.Any()) extractedSkills.Add(effectiveJobTitle);
                cvSummary = $"Chuyên ngành luyện tập: {effectiveJobTitle}. Kiến thức trọng tâm: {shortDesc}.";
            }

            // Bắt đầu Transaction bảo vệ toàn vẹn dữ liệu: Không bao giờ để lại session dở dang nếu có lỗi
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                string jobInfo = targetMode == "jd" ? jobProfessionalContext : "";
                SkillDiagnosticDto? diagnostic = null;

                if (interviewType == 1)
                {
                    if (targetMode == "jd" && jobId.HasValue && jobId.Value > 0)
                    {
                        if (targetJob == null)
                        {
                            targetJob = await _context.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.JobID == jobId.Value);
                        }
                        if (targetJob != null)
                        {
                            // CHẾ ĐỘ TRẮC NGHIỆM: Tuyệt đối KHÔNG truyền Description (chứa phần giới thiệu công ty, địa chỉ, phúc lợi...)
                            // Chỉ truyền Vị trí tuyển dụng và Yêu cầu chuyên môn kỹ thuật để bảo đảm Privacy by Design
                            jobInfo = !string.IsNullOrWhiteSpace(jobProfessionalContext) ? jobProfessionalContext : BuildJobProfessionalContext(targetJob);
                        }
                    }

                    // GIAI ĐOẠN 2: Chẩn đoán kỹ năng giữa hồ sơ CV và tin tuyển dụng JD
                    diagnostic = DiagnoseSkillGaps(extractedSkills, targetMode == "jd" ? jobInfo : null);
                }

                // Khóa thời gian làm bài 100% theo cấu hình phút/câu động từ Admin Tab 3 (không nhận sửa tay từ client)
                decimal minPerQ = interviewType switch
                {
                    0 => ivCfg.StarMinutesPerQuestion,
                    1 => ivCfg.QuizMinutesPerQuestion,
                    3 => ivCfg.CodeMinutesPerQuestion,
                    4 => ivCfg.CaseMinutesPerQuestion,
                    _ => 3.0m
                };
                int suggestedMinutes = Math.Max(1, (int)Math.Ceiling(questionCount * minPerQ));
                int effectiveDurationMinutes = Math.Clamp(suggestedMinutes, 1, 180);
                int timeLimitSec = effectiveDurationMinutes * 60;

                // Xác định chuyên ngành & bậc năng lực thích ứng 3 cấp (không cho nhảy cóc vượt bậc hiện tại)
                string resolvedTrackKey = targetMode == "track" && selectedTrackOpt != null
                    ? selectedTrackOpt.Key
                    : AdaptiveLevelService.ResolveTrackKey(trackKey, extractedSkills, targetJob?.Title ?? effectiveJobTitle);
                byte effectiveLevel = 1;
                if (_adaptiveLevelService != null)
                {
                    var (_, effLvl) = await _adaptiveLevelService.ResolveEffectiveLevelAsync(userId, resolvedTrackKey, targetLevel);
                    effectiveLevel = effLvl;
                }

                string diagJson = diagnostic != null ? JsonSerializer.Serialize(diagnostic) : "";
                // Không ghi Deadline tại lúc khởi tạo — chỉ chốt StartedAt/Deadline 1 lần qua POST /Interview/MarkStarted/{id}
                var session = new InterviewSession
                {
                    UserID = userId,
                    JobID = jobId,
                    ResumeID = resume?.ResumeID,
                    InterviewType = interviewType, // 0: Tự luận chat 1-1, 1: Trắc nghiệm, 3: Code & Săn lỗi, 4: Case Study
                    Status = 0, // Đang diễn ra
                    CreatedAt = DateTime.Now,
                    AiEvaluation = interviewType == 1
                        ? $"TimeLimit:{timeLimitSec}|Diagnostic:{diagJson}|Level:{effectiveLevel}|Track:{resolvedTrackKey}"
                        : $"MaxQuestions:{questionCount}|TimeLimit:{timeLimitSec}|Level:{effectiveLevel}|Track:{resolvedTrackKey}"
                };

                _context.InterviewSessions.Add(session);
                await _context.SaveChangesAsync();

                string bankContextBase = resume != null
                    ? BuildBankMatchingContext(resume, extractedSkills, jobInfo, resumeProfile)
                    : $"{effectiveJobTitle} {selectedTrackOpt?.ShortDesc} {resolvedTrackKey}";

                if (interviewType == 3)
                {
                    // CHẾ ĐỘ 3: THỰC CHIẾN CODE & SĂN LỖI (ZERO-AI BANK · THÍCH ỨNG 3 CẤP)
                    var selectedChallenges = _questionBankService.SelectCodeAndBugHuntItems(questionCount, bankContextBase, out var detectedTags, effectiveLevel, resolvedTrackKey);

                    session.AiEvaluation = $"TimeLimit:{timeLimitSec}|Tags:{string.Join(",", detectedTags)}|Level:{effectiveLevel}|Track:{resolvedTrackKey}";
                    await _context.SaveChangesAsync();

                    int idx = 1;
                    foreach (var item in selectedChallenges)
                    {
                        var msg = new InterviewMessage
                        {
                            SessionID = session.SessionID,
                            Role = "interviewer",
                            Content = item.Title,
                            ChoicesJson = JsonSerializer.Serialize(item),
                            AiProvider = "offline_bank",
                            CreatedAt = DateTime.Now.AddSeconds(idx)
                        };
                        _context.InterviewMessages.Add(msg);
                        idx++;
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    return RedirectToAction(nameof(PracticeCode), new { sessionId = session.SessionID });
                }
                else if (interviewType == 4)
                {
                    // CHẾ ĐỘ 4: TÌNH HUỐNG THỰC TẾ / CASE STUDY (ZERO-AI BANK · THÍCH ỨNG 3 CẤP)
                    var selectedScenarios = _questionBankService.SelectCaseStudyItems(questionCount, bankContextBase, out var detectedTags, effectiveLevel, resolvedTrackKey);

                    session.AiEvaluation = $"TimeLimit:{timeLimitSec}|Tags:{string.Join(",", detectedTags)}|Level:{effectiveLevel}|Track:{resolvedTrackKey}";
                    await _context.SaveChangesAsync();

                    int idx = 1;
                    foreach (var sc in selectedScenarios)
                    {
                        var msg = new InterviewMessage
                        {
                            SessionID = session.SessionID,
                            Role = "interviewer",
                            Content = sc.Title,
                            ChoicesJson = JsonSerializer.Serialize(sc),
                            AiProvider = "offline_bank",
                            CreatedAt = DateTime.Now.AddSeconds(idx)
                        };
                        _context.InterviewMessages.Add(msg);
                        idx++;
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    return RedirectToAction(nameof(PracticeCaseStudy), new { sessionId = session.SessionID });
                }
                else if (interviewType == 1)
                {
                    // Bộ 2 (Trắc nghiệm Chuyên môn): Ưu tiên Kho đề APPROVED chuẩn hóa (680+ bài) phân bổ theo bậc thích ứng 3 cấp
                    List<QuizQuestionDto> quizQuestions;
                    string aiProvider;
                    string? quizFallbackWarning = null;

                    if (_questionBankService.McqPoolCount > 0)
                    {
                        quizQuestions = _questionBankService.SelectQuizQuestions(questionCount, $"{cvSummary} {jobInfo}", out _, effectiveLevel, resolvedTrackKey);
                        aiProvider = $"IT MCQ Bank (Bậc {AdaptiveLevelService.GetLevelLabel(effectiveLevel)})";
                    }
                    else
                    {
                        (quizQuestions, aiProvider, quizFallbackWarning) = await GenerateQuizQuestionsWithFailoverAsync(
                            cvSummary,
                            questionCount,
                            jobInfo,
                            isPro: isPro,
                            enableCloudFallback: effectiveCloudFallback,
                            diagnostic: diagnostic);
                    }

                    if (!string.IsNullOrWhiteSpace(quizFallbackWarning))
                    {
                        TempData["WarningMessage"] = quizFallbackWarning;
                    }

                    int index = 1;
                    foreach (var q in quizQuestions)
                    {
                        // Đóng gói Explanation, Topic và Nguồn tham khảo + Bloom vào cột Feedback JSON (không sửa schema InterviewMessages)
                        string feedbackJson = JsonSerializer.Serialize(new QuizFeedbackMetadata
                        {
                            V = 1,
                            Topic = !string.IsNullOrWhiteSpace(q.Topic) ? q.Topic.Trim() : "Kiến thức chuyên môn",
                            Explanation = !string.IsNullOrWhiteSpace(q.Explanation) ? q.Explanation.Trim() : "Đáp án đúng theo chuẩn kỹ thuật chuyên ngành.",
                            QuestionItemId = q.QuestionItemId,
                            BankId = q.BankId,
                            SourceName = q.SourceName,
                            SourceUrl = q.SourceUrl,
                            BloomLevel = q.BloomLevel
                        });

                        var msg = new InterviewMessage
                        {
                            SessionID = session.SessionID,
                            Role = "interviewer",
                            Content = q.Question.Trim(),
                            ChoicesJson = JsonSerializer.Serialize(q.Options),
                            SelectedAnswer = q.CorrectAnswer.Trim().ToUpper(), // Lưu đáp án đúng phía server (được bảo vệ, không gửi xuống client khi làm bài)
                            Feedback = feedbackJson,
                            AiProvider = aiProvider,
                            CreatedAt = DateTime.Now.AddSeconds(index)
                        };
                        _context.InterviewMessages.Add(msg);
                        index++;
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return RedirectToAction(nameof(PracticeQuiz), new { sessionId = session.SessionID });
                }
                else
                {
                    // CHẾ ĐỘ CHAT TỰ LUẬN 1-1: Phỏng vấn chuyên sâu chuẩn STAR với Local AI (Qwen 2.5 3B)
                    var (unverifiedSkills, missingSkills, seniority, matchedJobTitle) = resume != null
                        ? await ExtractSkillDiagnosticsAsync(resume, jobId, targetJob, resumeProfile)
                        : (extractedSkills.Take(5).ToList(), new List<string>(), AdaptiveLevelService.GetLevelLabel(effectiveLevel), effectiveJobTitle);

                    // Tổng hợp danh sách kỹ năng mục tiêu (ưu tiên unverified -> missing -> technical skills)
                    var targetSkillsList = new List<string>();
                    targetSkillsList.AddRange(unverifiedSkills);
                    targetSkillsList.AddRange(missingSkills);
                    if (!targetSkillsList.Any())
                    {
                        targetSkillsList.Add("Kiến trúc ứng dụng và giải quyết bài toán kỹ thuật");
                    }

                    // Cập nhật cấu hình phiên vào AiEvaluation: MaxQuestions:X|Job:Title|Skills:...|TimeLimit:Y|CloudFallback:0/1|Level:L|Track:T
                    session.AiEvaluation = $"MaxQuestions:{questionCount}|Job:{matchedJobTitle}|Skills:{string.Join(",", targetSkillsList)}|TimeLimit:{timeLimitSec}|CloudFallback:{(effectiveCloudFallback ? 1 : 0)}|Level:{effectiveLevel}|Track:{resolvedTrackKey}";
                    await _context.SaveChangesAsync();

                    string primaryTarget = targetSkillsList.First();
                    string jdStarContext = !string.IsNullOrWhiteSpace(jobProfessionalContext) ? $"\n- Yêu cầu vị trí tuyển dụng (JD): {jobProfessionalContext}" : "";

                    string leadTechPrompt = $@"Bạn là Tech Lead phỏng vấn ứng viên cho vị trí {matchedJobTitle} (Cấp bậc: {seniority}).{jdStarContext}
Hồ sơ chẩn đoán kỹ năng của ứng viên:
- Kỹ năng cần kiểm chứng thực tế: {(unverifiedSkills.Any() ? string.Join(", ", unverifiedSkills) : "Chưa có bằng chứng dự án rõ ràng")}
- Lỗ hổng kỹ năng so với yêu cầu: {(missingSkills.Any() ? string.Join(", ", missingSkills) : "Cần hoàn thiện thêm")}

Nhiệm vụ: Hãy đặt MỘT câu hỏi tình huống kỹ thuật thực tế số 1/{questionCount} tập trung kiểm tra kỹ năng [{primaryTarget}]{(!string.IsNullOrWhiteSpace(jobProfessionalContext) ? $" bám sát yêu cầu nghiệp vụ của vị trí {matchedJobTitle}" : "")}.
Yêu cầu bắt buộc:
1. Đặt một câu hỏi tình huống thực tế mà kỹ sư thường gặp khi làm việc với [{primaryTarget}] và hỏi cách ứng viên giải quyết.
2. Bạn là người phỏng vấn. Tuyệt đối KHÔNG tự trả lời, KHÔNG viết bài luận mẫu, KHÔNG dùng các từ 'SITUATION', 'SITTING', 'TASK', 'ACTION', 'RESULT'.
3. Giọng điệu chuyên nghiệp, khắt khe, đi thẳng vào bản chất kỹ thuật, không vòng vo.
4. CHỈ TRẢ VỀ DUY NHẤT nội dung câu hỏi phỏng vấn bằng tiếng Việt (không thêm bất kỳ lời chào, lời dẫn hay ký tự phụ bên ngoài).";

                    // Đồng bộ qua AI Gateway trung tâm (/Admin/GeminiConfig: Ollama Local -> dự phòng Groq hoặc Cloud API đã chọn)
                    var firstRes = await _aiService.GenerateContentWithMetadataAsync(
                        prompt: leadTechPrompt,
                        isPro: isPro,
                        systemInstruction: "Bạn là Tech Lead phỏng vấn kỹ thuật. Chỉ trả về duy nhất 01 câu hỏi tình huống thực tế bằng tiếng Việt.",
                        temperature: 0.5,
                        responseJson: false,
                        allowCloudFallbackOverride: effectiveCloudFallback);

                    if (firstRes.IsError || string.IsNullOrWhiteSpace(firstRes.Content))
                    {
                        await transaction.RollbackAsync();
                        TempData["ErrorMessage"] = string.IsNullOrWhiteSpace(firstRes.Content)
                            ? "Hệ thống AI không thể khởi tạo câu hỏi phỏng vấn lúc này. Vui lòng kiểm tra cấu hình tại /Admin/GeminiConfig."
                            : firstRes.Content;
                        return RedirectToAction(nameof(Practice));
                    }

                    string firstQuestion = CleanAiQuestionContent(firstRes.Content);
                    string aiProvider = string.IsNullOrWhiteSpace(firstRes.ProviderLabel) ? "AI Gateway" : firstRes.ProviderLabel;

                    string skillType = unverifiedSkills.Contains(primaryTarget) ? "unverified" : (missingSkills.Contains(primaryTarget) ? "missing" : "technical");
                    string formattedFirstQuestion = $"[TARGET_SKILL:{primaryTarget}|TYPE:{skillType}]\n{firstQuestion}\n\n💡 Gợi ý trả lời theo STAR: Nêu rõ Bối cảnh (S), Nhiệm vụ (T), Hành động kỹ thuật đã làm (A), và Kết quả đo lường (R).";

                    var msg = new InterviewMessage
                    {
                        SessionID = session.SessionID,
                        Role = "interviewer",
                        Content = formattedFirstQuestion,
                        AiProvider = aiProvider,
                        CreatedAt = DateTime.Now
                    };
                    _context.InterviewMessages.Add(msg);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    // SMARTCV-79: Sinh ngầm sẵn các câu hỏi STAR 2..N trong nền để chuyển câu tức thì (< 50ms)
                    _interviewAiBg?.EnqueuePrefetchSessionQuestions(
                        session.SessionID,
                        userId,
                        matchedJobTitle,
                        cvSummary,
                        jobProfessionalContext,
                        questionCount,
                        isPro,
                        effectiveCloudFallback,
                        effectiveLevel,
                        firstQuestion);

                    return RedirectToAction(nameof(PracticeChat), new { sessionId = session.SessionID });
                }
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = AppRuntimeHelper.FormatClientError("Không thể khởi tạo phiên phỏng vấn lúc này.", ex, "Interview.StartPractice") ;
                return RedirectToAction(nameof(Practice));
            }
        }

        /// <summary>
        /// Chốt thời điểm bắt đầu (StartedAt) và hạn chót (Deadline) đúng 1 lần phía server cho cả 4 phòng thi (chống F5 cộng thêm giờ).
        /// </summary>
        [HttpPost("/Interview/MarkStarted/{id:int}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkStarted(int id)
        {
            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == id && s.UserID == userId);

            if (session == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy phiên làm bài hợp lệ." });
            }

            if (session.Status == 1)
            {
                return Ok(new
                {
                    success = true,
                    alreadyStarted = true,
                    alreadyCompleted = true,
                    remainingSeconds = 0
                });
            }

            int defaultLimitSec = 900;
            if (session.InterviewType == 0)
            {
                int maxQ = 3;
                if (!string.IsNullOrWhiteSpace(session.AiEvaluation))
                {
                    foreach (var seg in session.AiEvaluation.Split('|'))
                    {
                        if (seg.StartsWith("MaxQuestions:", StringComparison.OrdinalIgnoreCase) &&
                            int.TryParse(seg.Substring("MaxQuestions:".Length), out int parsedMax) && parsedMax > 0)
                        {
                            maxQ = parsedMax;
                            break;
                        }
                    }
                }
                defaultLimitSec = Math.Max(180, maxQ * 240);
            }
            else if (session.InterviewType == 1)
            {
                int qCount = session.Messages.Count(m => m.Role == "interviewer");
                defaultLimitSec = Math.Max(60, qCount * 60);
            }
            else if (session.InterviewType == 3)
            {
                defaultLimitSec = Math.Max(300, session.Messages.Count * 180);
            }
            else if (session.InterviewType == 4)
            {
                defaultLimitSec = Math.Max(300, session.Messages.Count * 240);
            }

            var started = InterviewFocusHelper.EnsureStartedOnce(session, defaultLimitSec);
            if (!started.AlreadyStarted)
            {
                await _context.SaveChangesAsync();
            }

            return Ok(new
            {
                success = true,
                alreadyStarted = started.AlreadyStarted,
                alreadyCompleted = false,
                startedAt = started.StartedAt.ToString("O"),
                deadlineAt = started.DeadlineAt.ToString("O"),
                timeLimitSeconds = started.TimeLimitSeconds,
                remainingSeconds = started.RemainingSeconds
            });
        }

        // Màn hình chat tự luận tương tác 1-1
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> PracticeChat(int sessionId)
        {
            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Resume)
                .Include(s => s.Job)
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId);

            if (session == null)
            {
                return NotFound("Không tìm thấy phiên phỏng vấn hợp lệ.");
            }

            // Sắp xếp các tin nhắn theo thời gian gửi tăng dần
            session.Messages = session.Messages.OrderBy(m => m.CreatedAt).ToList();

            // Đọc cấu hình số câu hỏi & giới hạn thời gian từ AiEvaluation (nếu phiên đang diễn ra)
            int maxQuestions = 3;
            if (session.Status == 0 && !string.IsNullOrWhiteSpace(session.AiEvaluation))
            {
                foreach (var seg in session.AiEvaluation.Split('|'))
                {
                    if (seg.StartsWith("MaxQuestions:", StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(seg.Substring("MaxQuestions:".Length), out int parsedMax) && parsedMax > 0)
                    {
                        maxQuestions = parsedMax;
                        break;
                    }
                }
            }
            var chatTiming = session.Status == 0
                ? InterviewFocusHelper.ParseTimingMetadata(session.AiEvaluation, maxQuestions * 240)
                : new SessionTimingInfo(0, null, null, true);
            int chatTimeLimitSec = session.Status == 0 ? chatTiming.TimeLimitSeconds : 0;
            int chatRemainingSec = session.Status == 0
                ? (chatTiming.IsStarted && chatTiming.DeadlineAt.HasValue
                    ? Math.Max(0, (int)Math.Ceiling((chatTiming.DeadlineAt.Value - DateTime.Now).TotalSeconds))
                    : chatTiming.TimeLimitSeconds)
                : 0;

            ViewBag.MaxQuestions = maxQuestions;
            ViewBag.TimeLimitSeconds = chatTimeLimitSec;
            ViewBag.RemainingSeconds = chatRemainingSec;
            ViewBag.IsStarted = chatTiming.IsStarted;
            ViewBag.StartedAtIso = chatTiming.StartedAt?.ToString("O");
            ViewBag.DeadlineAtIso = chatTiming.DeadlineAt?.ToString("O");

            if (session.Status == 1)
            {
                var (cleanEval, focusTel) = InterviewFocusHelper.ExtractTelemetry(session.AiEvaluation);
                ViewBag.CleanAiEvaluation = cleanEval;
                ViewBag.FocusTelemetry = focusTel;
            }

            // Tổng hợp số liệu phân tích từ ngập ngừng & tốc độ nói WPM trên các câu trả lời đã lưu (SMARTCV-25, SMARTCV-24)
            ViewBag.SessionFillerSummary = _fillerAnalysisService.AnalyzeSession(session.Messages);
            ViewBag.SessionWpmSummary = _speechWpmService.AnalyzeSession(session.Messages);
            ViewBag.VoiceWpmConfig = _speechWpmService.GetDefaultOptions();
            // Tổng hợp phong thái đa phương thức & đọc công tắc Admin (SMARTCV-83 / SMARTCV-84)
            ViewBag.EnableEmotionTracking = (await GetInterviewConfigAsync()).EnableEmotionTracking;
            ViewBag.EmotionSessionSummary = _emotionDeliveryService.BuildSessionSummary(session.Messages);

            // Cơ chế Pre-warm / Pre-load Model:
            // Chỉ preload VRAM khi Admin đang cấu hình Local Ollama (bỏ qua hoàn toàn nếu đang dùng Cloud API).
            // PERF-03: Không gọi UnloadModelAsync() khi 1 phiên kết thúc để tránh xả VRAM của các phiên đồng thời khác.
            if (session.Status == 0)
            {
                bool isProChat = User.IsInRole("Admin") || await _context.Users
                    .AsNoTracking()
                    .Where(u => u.UserID == userId)
                    .Select(u => u.IsPro)
                    .FirstOrDefaultAsync();
                var activeSel = await _aiService.GetActiveModelSelectionAsync(isProChat);
                if (activeSel.Provider == AiProviderCatalog.Ollama)
                {
                    string targetOllamaModel = activeSel.ModelId;
                    _ = Task.Run(async () => await _ollamaService.PreloadModelAsync("5m", targetOllamaModel));
                }
            }

            return View(session);
        }

        // Endpoint giữ tương thích sendBeacon khi rời phòng phỏng vấn (PERF-03: không xả VRAM toàn cục)
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [IgnoreAntiforgeryToken]
        public IActionResult ReleaseInterviewAi()
        {
            return Json(new { success = true, unloaded = false });
        }

        // Gửi câu trả lời trong chat tự luận 1-1
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> SubmitChatAnswer(int sessionId, string answer, string? speechMetricsJson = null, string? emotionMetricsJson = null, string? focusTelemetryJson = null)
        {
            int userId = CurrentUserId;

            // AI-02: Kiểm tra hạn mức gọi AI hằng ngày
            var aiQuota = await _aiQuotaService.CheckQuotaAsync(userId, User);
            if (!aiQuota.Allowed)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, message = aiQuota.Message });
                TempData["ErrorMessage"] = aiQuota.Message;
                return RedirectToAction(nameof(PracticeChat), new { sessionId });
            }
            var session = await _context.InterviewSessions
                .Include(s => s.Resume)
                .Include(s => s.Job)
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId);

            if (session == null || session.Status == 1)
            {
                return BadRequest("Phiên phỏng vấn không hợp lệ hoặc đã kết thúc.");
            }

            if (string.IsNullOrWhiteSpace(answer))
            {
                TempData["WarningMessage"] = "Vui lòng nhập câu trả lời của bạn.";
                return RedirectToAction(nameof(PracticeChat), new { sessionId = sessionId });
            }

            // Chống gửi lặp đúp (Double Submission) trong vòng 5 giây
            var recentCandidateMsg = session.Messages
                .Where(m => m.Role == "candidate")
                .OrderByDescending(m => m.CreatedAt)
                .FirstOrDefault();

            if (recentCandidateMsg != null && 
                recentCandidateMsg.Content == answer.Trim() && 
                (DateTime.Now - recentCandidateMsg.CreatedAt).TotalSeconds < 5)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return Json(new { success = true, isCompleted = session.Status == 1, duplicate = true });
                }
                return RedirectToAction(nameof(PracticeChat), new { sessionId = sessionId });
            }

            // 1. Chuẩn bị bản ghi câu trả lời ứng viên (chưa lưu DB trước khi AI chấm thành công để tránh chấm giả 70 điểm khi AI lỗi)
            string trimmedAnswer = answer.Trim();
            string? normalizedSpeechJson = _speechWpmService.NormalizeClientSubmittedMetrics(trimmedAnswer, speechMetricsJson);
            var normalizedSpeechDto = _speechWpmService.ParseStoredMetrics(normalizedSpeechJson);
            int nextQuestionIndex = session.Messages.Count(m => m.Role == "candidate") + 1;
            int? detectedFillerCount = null;
            if (normalizedSpeechDto != null && normalizedSpeechDto.Status == "ok")
            {
                var ansFiller = _fillerAnalysisService.AnalyzeText(trimmedAnswer);
                detectedFillerCount = ansFiller.FillerCount;
            }
            var sanitizedEmotion = _emotionConfigService.IsEmotionTrackingEnabled()
                ? _emotionDeliveryService.SanitizeClientMetrics(emotionMetricsJson, nextQuestionIndex, normalizedSpeechDto, detectedFillerCount)
                : null;
            string? mergedMetricsJson = _emotionDeliveryService.MergeIntoSpeechMetricsJson(normalizedSpeechJson, sanitizedEmotion, trimmedAnswer);

            var candidateMsg = new InterviewMessage
            {
                SessionID = sessionId,
                Role = "candidate",
                Content = trimmedAnswer,
                SpeechMetricsJson = mergedMetricsJson,
                CreatedAt = DateTime.Now
            };

            // Lấy câu hỏi tương ứng vừa đặt ra trước đó để chấm điểm
            var lastQuestionMsg = session.Messages
                .Where(m => m.Role == "interviewer")
                .OrderByDescending(m => m.CreatedAt)
                .FirstOrDefault();

            string lastQuestion = lastQuestionMsg != null ? lastQuestionMsg.Content : "Hãy chia sẻ kinh nghiệm dự án của bạn.";
            string cleanQuestion = lastQuestion;
            if (cleanQuestion.Contains("]\n"))
            {
                int endTagIdx = cleanQuestion.LastIndexOf("]\n");
                cleanQuestion = cleanQuestion.Substring(endTagIdx + 2).Trim();
            }
            if (cleanQuestion.Contains("\n\n💡"))
            {
                int hintIdx = cleanQuestion.IndexOf("\n\n💡");
                cleanQuestion = cleanQuestion.Substring(0, hintIdx).Trim();
            }

            string evalJobTitle = session.Job?.Title ?? session.Resume?.JobTitle ?? "Kỹ sư phần mềm";
            string jobProfessionalContext = session.Job != null ? BuildJobProfessionalContext(session.Job) : "";
            string evalJdLine = !string.IsNullOrWhiteSpace(jobProfessionalContext) ? $"\n- Yêu cầu vị trí tuyển dụng (JD): {jobProfessionalContext}" : "";
            bool? sessionCloudFallbackOverride = null;
            int maxQuestions = 3;
            var targetSkillsList = new List<string>();
            if (!string.IsNullOrEmpty(session.AiEvaluation))
            {
                var parts = session.AiEvaluation.Split('|');
                foreach (var part in parts)
                {
                    if (part.StartsWith("MaxQuestions:", StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(part.Substring("MaxQuestions:".Length), out int parsedMax) && parsedMax > 0)
                    {
                        maxQuestions = parsedMax;
                    }
                    else if (part.StartsWith("Job:", StringComparison.OrdinalIgnoreCase))
                    {
                        evalJobTitle = part.Substring("Job:".Length);
                    }
                    else if (part.StartsWith("Skills:", StringComparison.OrdinalIgnoreCase))
                    {
                        targetSkillsList = part.Substring("Skills:".Length)
                            .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .ToList();
                    }
                    else if (part.StartsWith("CloudFallback:", StringComparison.OrdinalIgnoreCase))
                    {
                        sessionCloudFallbackOverride = part.Substring("CloudFallback:".Length).Trim() == "1";
                    }
                }
            }
            bool sessionCloudFallback = sessionCloudFallbackOverride ?? await _aiService.IsCloudFallbackEnabledAsync();
            bool isProSession = aiQuota.IsPro;

            // Đọc bậc năng lực thích ứng nếu phiên gắn với Phiên 2 vòng
            byte sessionLevel = 1;
            if (session.RunId.HasValue)
            {
                var runLvl = await _context.InterviewRuns.AsNoTracking()
                    .Where(r => r.Id == session.RunId.Value)
                    .Select(r => r.DifficultyLevel)
                    .FirstOrDefaultAsync();
                if (runLvl is >= 1 and <= 3) sessionLevel = runLvl;
            }

            // SMARTCV-79: Khi InterviewAiBackgroundService khả dụng -> lưu câu trả lời & đẩy chấm STAR chạy ngầm
            // để trả về câu kế tiếp tức thì (< 50ms), không khóa mạch hội thoại chờ Ollama/Cloud LLM.
            if (_interviewAiBg != null)
            {
                int nextAnswerNumber = session.Messages.Count(m => m.Role == "candidate") + 1;
                bool isFinalAnswer = nextAnswerNumber >= maxQuestions;

                candidateMsg.Score = null;
                candidateMsg.Feedback = null;
                candidateMsg.AiProvider = "pending_grade";
                _context.InterviewMessages.Add(candidateMsg);

                // Lưu tạm FocusTelemetry vào AiEvaluation trước khi câu cuối tổng kết ngầm
                if (isFinalAnswer && !string.IsNullOrWhiteSpace(focusTelemetryJson))
                {
                    var timingSnap = InterviewFocusHelper.ParseTimingMetadata(session.AiEvaluation, maxQuestions * 240);
                    var ft = InterviewFocusHelper.SanitizeTelemetry(
                        InterviewFocusHelper.TryDeserialize(focusTelemetryJson),
                        timingSnap.StartedAt ?? session.CreatedAt,
                        DateTime.Now,
                        timingSnap.TimeLimitSeconds);
                    session.AiEvaluation = InterviewFocusHelper.EmbedTelemetry(session.AiEvaluation ?? string.Empty, ft);
                }

                // Trích xuất ngữ cảnh đoạn mã GitHub (nếu câu hỏi hiện tại là câu vấn đáp xoáy dòng code)
                string? activeCodeEvidenceText = null;
                if (!string.IsNullOrWhiteSpace(lastQuestionMsg?.ChoicesJson) && lastQuestionMsg.ChoicesJson.TrimStart().StartsWith("{"))
                {
                    try
                    {
                        var metaJo = Newtonsoft.Json.Linq.JObject.Parse(lastQuestionMsg.ChoicesJson);
                        var ce = metaJo["codeEvidence"];
                        if (ce != null && !string.IsNullOrWhiteSpace(ce["codeSnippet"]?.ToString()))
                        {
                            activeCodeEvidenceText =
                                $"Repo: {ce["repo"]} (@{ce["commitShaShort"]}) | File: {ce["filePath"]} ({ce["lineRange"]}) | Symbol: {ce["symbolName"]}\n{ce["codeSnippet"]}";
                        }
                    }
                    catch { }
                }

                string? nextQuestionContent = null;
                if (!isFinalAnswer)
                {
                    // Lấy ngay câu hỏi kế tiếp từ bộ đã sinh ngầm (hoặc fallback bám vị trí & bậc)
                    string nextTopic = "Kỹ thuật & Dự án IT";
                    string nextQText;
                    string nextProv;
                    InterviewCodeEvidenceContext? nextCodeCtx = null;

                    if (_interviewAiBg.TryGetPlannedQuestionForIndex(session.SessionID, nextAnswerNumber, out var plannedQ, out var planProv)
                        && plannedQ != null
                        && !string.IsNullOrWhiteSpace(plannedQ.Question))
                    {
                        nextTopic = plannedQ.Topic;
                        nextQText = plannedQ.Question;
                        nextProv = planProv;
                        nextCodeCtx = plannedQ.CodeContext;
                    }
                    else
                    {
                        var fbPool = StarEvaluationCalibrator.BuildFallbackInterviewQuestions(evalJobTitle, maxQuestions, sessionLevel);
                        var fbPick = fbPool[Math.Min(nextAnswerNumber, fbPool.Count - 1)];
                        nextTopic = targetSkillsList.Count > nextAnswerNumber ? targetSkillsList[nextAnswerNumber] : fbPick.Topic;
                        nextQText = fbPick.Question;
                        nextProv = "smart_fallback";
                    }

                    nextQuestionContent = $"[TARGET_SKILL:{nextTopic}|TYPE:technical]\n{nextQText}\n\n💡 Gợi ý trả lời theo STAR: Nêu rõ Bối cảnh (S), Nhiệm vụ (T), Hành động kỹ thuật đã làm (A), và Kết quả đo lường (R).";
                    _context.InterviewMessages.Add(new InterviewMessage
                    {
                        SessionID = session.SessionID,
                        Role = "interviewer",
                        Content = nextQuestionContent,
                        ChoicesJson = nextCodeCtx != null
                            ? Newtonsoft.Json.JsonConvert.SerializeObject(new { codeEvidence = nextCodeCtx })
                            : null,
                        AiProvider = nextProv,
                        CreatedAt = DateTime.Now.AddMilliseconds(250)
                    });
                }

                await _context.SaveChangesAsync();

                _interviewAiBg.EnqueueGradeStarAnswer(
                    sessionId: session.SessionID,
                    candidateMessageId: candidateMsg.MessageID,
                    userId: userId,
                    targetRole: evalJobTitle,
                    jdContext: jobProfessionalContext,
                    question: cleanQuestion,
                    candidateAnswer: trimmedAnswer,
                    maxQuestions: maxQuestions,
                    isPro: isProSession,
                    allowCloudFallback: sessionCloudFallback,
                    finalizeAfterGrade: isFinalAnswer,
                    focusTelemetryJson: focusTelemetryJson,
                    codeEvidenceContext: activeCodeEvidenceText);

                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return Json(new
                    {
                        success = true,
                        isCompleted = false,
                        gradingInBackground = true,
                        finalizingInBackground = isFinalAnswer,
                        pendingMessageId = candidateMsg.MessageID,
                        hasNextQuestion = !isFinalAnswer
                    });
                }

                return RedirectToAction(nameof(PracticeChat), new { sessionId = session.SessionID });
            }

            // 2. Luồng đồng bộ dự phòng (dùng khi không đăng ký BackgroundService) — vẫn áp dụng prompt & Calibrator chống chấm ảo
            string? syncCodeEvidenceText = null;
            if (!string.IsNullOrWhiteSpace(lastQuestionMsg?.ChoicesJson) && lastQuestionMsg.ChoicesJson.TrimStart().StartsWith("{"))
            {
                try
                {
                    var metaJo = Newtonsoft.Json.Linq.JObject.Parse(lastQuestionMsg.ChoicesJson);
                    var ce = metaJo["codeEvidence"];
                    if (ce != null && !string.IsNullOrWhiteSpace(ce["codeSnippet"]?.ToString()))
                    {
                        syncCodeEvidenceText =
                            $"Repo: {ce["repo"]} (@{ce["commitShaShort"]}) | File: {ce["filePath"]} ({ce["lineRange"]}) | Symbol: {ce["symbolName"]}\n{ce["codeSnippet"]}";
                    }
                }
                catch { }
            }
            string evaluationPrompt = StarEvaluationCalibrator.BuildStarEvaluationPrompt(
                evalJobTitle,
                jobProfessionalContext,
                cleanQuestion,
                answer,
                codeEvidenceContext: syncCodeEvidenceText);

            int situationScore = 15;
            int taskScore = 15;
            int actionScore = 28;
            int resultScore = 12;
            int totalScore = 70;
            string generalFeedback = "Đã ghi nhận câu trả lời kỹ thuật của bạn.";
            string englishFeedbackJson = "{}";

            // Gọi AI Gateway trung tâm chấm điểm STAR (Ollama Local -> dự phòng Groq hoặc Cloud API đã chọn)
            var evalRes = await _aiService.GenerateContentWithMetadataAsync(
                prompt: evaluationPrompt,
                isPro: isProSession,
                systemInstruction: "Bạn là Giám khảo Phỏng vấn Kỹ thuật Cấp cao. Bắt buộc trả về đúng 1 đối tượng JSON hợp lệ theo schema STAR được yêu cầu.",
                temperature: 0.2,
                responseJson: true,
                allowCloudFallbackOverride: sessionCloudFallback);

            if (evalRes.IsError || string.IsNullOrWhiteSpace(evalRes.Content))
            {
                string errMsg = string.IsNullOrWhiteSpace(evalRes.Content)
                    ? "Hệ thống AI không thể chấm điểm câu trả lời lúc này. Vui lòng thử gửi lại."
                    : evalRes.Content;

                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = errMsg });
                }

                TempData["ErrorMessage"] = errMsg;
                return RedirectToAction(nameof(PracticeChat), new { sessionId });
            }

            string evalResponse = CleanJson(evalRes.Content);
            string aiEvalProvider = string.IsNullOrWhiteSpace(evalRes.ProviderLabel) ? "AI Gateway" : evalRes.ProviderLabel;
            bool parsedSuccess = false;

            try
            {
                using (JsonDocument doc = JsonDocument.Parse(evalResponse))
                {
                    var root = doc.RootElement;
                    situationScore = root.TryGetProperty("situationScore", out var sProp) ? sProp.GetInt32() : 15;
                    taskScore = root.TryGetProperty("taskScore", out var tProp) ? tProp.GetInt32() : 15;
                    actionScore = root.TryGetProperty("actionScore", out var aProp) ? aProp.GetInt32() : 28;
                    resultScore = root.TryGetProperty("resultScore", out var rProp) ? rProp.GetInt32() : 12;

                    if (root.TryGetProperty("generalFeedback", out var fbProp) && !string.IsNullOrWhiteSpace(fbProp.GetString()))
                    {
                        generalFeedback = fbProp.GetString()!;
                    }
                    else if (root.TryGetProperty("feedback", out var fbProp2) && !string.IsNullOrWhiteSpace(fbProp2.GetString()))
                    {
                        generalFeedback = fbProp2.GetString()!;
                    }

                    englishFeedbackJson = evalResponse;
                    parsedSuccess = true;
                }
            }
            catch (Exception jsonEx)
            {
                Console.WriteLine($"[JSON Parse Soft Fail - Trích xuất cứu hộ Regex] {jsonEx.Message}");
            }

            // Nếu JSON bị cắt cụt do chạm trần token, dùng Regex trích xuất cứu hộ trực tiếp từ text
            if (!parsedSuccess)
            {
                var sMatch = Regex.Match(evalResponse, @"\""situationScore\""\s*:\s*(\d+)");
                if (sMatch.Success) int.TryParse(sMatch.Groups[1].Value, out situationScore);

                var tMatch = Regex.Match(evalResponse, @"\""taskScore\""\s*:\s*(\d+)");
                if (tMatch.Success) int.TryParse(tMatch.Groups[1].Value, out taskScore);

                var aMatch = Regex.Match(evalResponse, @"\""actionScore\""\s*:\s*(\d+)");
                if (aMatch.Success) int.TryParse(aMatch.Groups[1].Value, out actionScore);

                var rMatch = Regex.Match(evalResponse, @"\""resultScore\""\s*:\s*(\d+)");
                if (rMatch.Success) int.TryParse(rMatch.Groups[1].Value, out resultScore);

                var fbMatch = Regex.Match(evalResponse, @"\""generalFeedback\""\s*:\s*\""([^\""]+)\""");
                if (fbMatch.Success) generalFeedback = fbMatch.Groups[1].Value;

                englishFeedbackJson = evalResponse;
            }

            // Chuẩn hóa và áp dụng lớp hiệu chỉnh chống chấm ảo (SMARTCV-79)
            var calibrated = StarEvaluationCalibrator.Calibrate(cleanQuestion, answer, situationScore, taskScore, actionScore, resultScore, generalFeedback);
            situationScore = calibrated.S;
            taskScore = calibrated.T;
            actionScore = calibrated.A;
            resultScore = calibrated.R;
            totalScore = calibrated.Total;
            generalFeedback = calibrated.Feedback;

            candidateMsg.StarSituationScore = situationScore;
            candidateMsg.StarTaskScore = taskScore;
            candidateMsg.StarActionScore = actionScore;
            candidateMsg.StarResultScore = resultScore;
            candidateMsg.Score = totalScore;
            candidateMsg.Feedback = generalFeedback;
            candidateMsg.EnglishFeedback = englishFeedbackJson;
            candidateMsg.AiProvider = aiEvalProvider;

            // Tính số lượng câu trả lời sau khi tính thêm câu vừa chấm
            int answerCount = session.Messages.Count(m => m.Role == "candidate") + 1;

            if (answerCount >= maxQuestions) // Kết thúc phỏng vấn sau số lượng câu hỏi đã chọn
            {
                _context.InterviewMessages.Add(candidateMsg);
                await _context.SaveChangesAsync();

                session.Status = 1; // Đã hoàn thành
                session.CompletedAt = DateTime.Now;

                // Tính điểm trung bình cộng 4 trụ cột STAR
                var candidateMsgs = await _context.InterviewMessages
                    .Where(m => m.SessionID == sessionId && m.Role == "candidate")
                    .ToListAsync();
                
                double avgOverall = candidateMsgs.Any() ? candidateMsgs.Average(m => m.Score ?? 0) : 0;
                double avgS = candidateMsgs.Any() ? candidateMsgs.Average(m => m.StarSituationScore ?? 0) : 0;
                double avgT = candidateMsgs.Any() ? candidateMsgs.Average(m => m.StarTaskScore ?? 0) : 0;
                double avgA = candidateMsgs.Any() ? candidateMsgs.Average(m => m.StarActionScore ?? 0) : 0;
                double avgR = candidateMsgs.Any() ? candidateMsgs.Average(m => m.StarResultScore ?? 0) : 0;

                session.OverallScore = (int)Math.Round(avgOverall);

                // Tạo nhận xét tổng quan toàn diện từ AI
                string summaryPrompt = $@"Bạn là Giám khảo Phỏng vấn Cấp cao. Hãy tổng kết toàn diện buổi phỏng vấn vị trí {evalJobTitle} của ứng viên{(!string.IsNullOrWhiteSpace(jobProfessionalContext) ? $" đối chiếu với yêu cầu công việc (JD): {jobProfessionalContext}" : "")}.
Dữ liệu điểm STAR trung bình đạt được:
- Situation (Bối cảnh): {avgS:F1}/20 điểm
- Task (Nhiệm vụ): {avgT:F1}/20 điểm
- Action (Hành động kỹ thuật): {avgA:F1}/40 điểm
- Result (Kết quả & Đo lường): {avgR:F1}/20 điểm
- Tổng điểm chung cuộc: {avgOverall:F1}/100 điểm

Nội dung các câu hỏi & trả lời:
" + string.Join("\n", candidateMsgs.Select((m, i) => $"Câu {i+1} (S:{m.StarSituationScore}, T:{m.StarTaskScore}, A:{m.StarActionScore}, R:{m.StarResultScore} | Tổng: {m.Score}đ): {m.Content}")) + @"

Yêu cầu nhận xét:
1. Đánh giá thế mạnh kỹ thuật cốt lõi (Core Strengths).
2. Chỉ rõ điểm yếu trong cấu trúc trả lời hoặc lỗ hổng chuyên môn cần cải thiện.
3. Nhận xét về độ thâm niên thực tế (Junior / Middle / Senior fit).
4. Lời khuyên cụ thể để ứng viên chuẩn bị cho các đợt phỏng vấn thật.
QUY TẮC: Viết nhận xét cô đọng, súc tích trong khoảng 150 - 200 từ, đi thẳng vào bản chất kỹ thuật, không viết dài dòng.";

                var sumRes = await _aiService.GenerateContentWithMetadataAsync(
                    prompt: summaryPrompt,
                    isPro: isProSession,
                    systemInstruction: "Bạn là Giám khảo Phỏng vấn Cấp cao. Viết nhận xét tổng kết bằng tiếng Việt súc tích 150-200 từ.",
                    temperature: 0.4,
                    responseJson: false,
                    allowCloudFallbackOverride: sessionCloudFallback);

                // Nếu riêng bước tóm tắt cuối phiên bị lỗi, vẫn giữ trọn điểm trung bình đã chấm và ghi chú rõ nguyên nhân
                string finalEvaluation = (!sumRes.IsError && !string.IsNullOrWhiteSpace(sumRes.Content))
                    ? sumRes.Content.Trim()
                    : $"Ứng viên hoàn thành {candidateMsgs.Count} câu hỏi phỏng vấn{(session.Job != null ? $" cho vị trí {session.Job.Title}" : "")} với điểm trung bình {session.OverallScore}/100 (S: {avgS:F1}/20, T: {avgT:F1}/20, A: {avgA:F1}/40, R: {avgR:F1}/20). Lưu ý: Phần nhận xét tổng kết tự động từ AI tạm gián đoạn ({sumRes.Content}).";

                var chatSubmitTiming = InterviewFocusHelper.ParseTimingMetadata(session.AiEvaluation, maxQuestions * 240);
                var chatFocusTelemetry = InterviewFocusHelper.SanitizeTelemetry(
                    InterviewFocusHelper.TryDeserialize(focusTelemetryJson),
                    chatSubmitTiming.StartedAt ?? session.CreatedAt,
                    session.CompletedAt,
                    chatSubmitTiming.TimeLimitSeconds);
                session.AiEvaluation = InterviewFocusHelper.EmbedTelemetry(finalEvaluation, chatFocusTelemetry);
                await _context.SaveChangesAsync();
                if (session.RunId.HasValue)
                {
                    await UpdateRunProgressAsync(session.RunId.Value);
                }

                // PERF-03: Không xả VRAM Ollama toàn cục tại đây; Ollama tự quản lý keep_alive cho nhiều phiên đồng thời

                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return Json(new { success = true, isCompleted = true });
                }

                TempData["SuccessMessage"] = "Bạn đã hoàn thành buổi phỏng vấn luyện tập!";
                return RedirectToAction(nameof(PracticeChat), new { sessionId = sessionId });
            }
            else
            {
                // Sinh câu hỏi tiếp theo dựa trên danh sách lỗ hổng kỹ năng (SmartMatch Diagnostics)
                string jobTitle = evalJobTitle;

                // Nhận diện kỹ năng hiện tại từ câu hỏi trước đó
                string currentTargetSkill = "Kỹ năng chuyên môn";
                if (lastQuestionMsg != null && lastQuestionMsg.Content.Contains("[TARGET_SKILL:"))
                {
                    int sIdx = lastQuestionMsg.Content.IndexOf("[TARGET_SKILL:") + "[TARGET_SKILL:".Length;
                    int eIdx = lastQuestionMsg.Content.IndexOf("|", sIdx);
                    if (eIdx > sIdx)
                    {
                        currentTargetSkill = lastQuestionMsg.Content.Substring(sIdx, eIdx - sIdx).Trim();
                    }
                }

                int wordCount = answer.Trim().Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Length;
                bool isLastQuestionDrillDown = lastQuestionMsg != null && lastQuestionMsg.Content.Contains("[IS_DRILLDOWN]");

                // Cơ chế Hỏi dồn (Drill-down Follow-up) nếu ứng viên trả lời quá ngắn (< 20 từ) và chưa từng hỏi dồn câu trước
                if (wordCount < 20 && !isLastQuestionDrillDown && answerCount < maxQuestions)
                {
                    string drillDownPrompt = $@"Bạn là Tech Lead kiêm Trưởng ban phỏng vấn kỹ thuật cấp cao cho vị trí {jobTitle}.{(!string.IsNullOrWhiteSpace(jobProfessionalContext) ? $"\nNgữ cảnh yêu cầu công việc (JD): {jobProfessionalContext}" : "")}
Ứng viên vừa trả lời rất ngắn gọn ({wordCount} từ) cho câu hỏi về [{currentTargetSkill}].
Câu hỏi trước: ""{lastQuestion}""
Câu trả lời của ứng viên: ""{answer}""

Nhiệm vụ: Hãy đặt một câu hỏi đào sâu kỹ thuật (Follow-up drill-down) để xoáy tiếp vào kỹ năng [{currentTargetSkill}]{(!string.IsNullOrWhiteSpace(jobProfessionalContext) ? $" gắn với bài toán thực tế của vị trí {jobTitle}" : "")}.
Yêu cầu:
1. Nhận xét ngắn gọn rằng câu trả lời chưa làm rõ chi tiết kỹ thuật thực tế (Action) và kết quả (Result).
2. Yêu cầu ứng viên đi thẳng vào giải pháp kỹ thuật cụ thể: đã cấu hình/viết code ra sao, giải quyết bài toán/lỗi nào và kết quả đo lường được là gì.
3. Giọng điệu Tech Lead nghiêm khắc, đi thẳng vào bản chất, không vòng vo.
4. CHỈ TRẢ VỀ DUY NHẤT nội dung câu hỏi đào sâu bằng tiếng Việt.";

                    var drillRes = await _aiService.GenerateContentWithMetadataAsync(
                        prompt: drillDownPrompt,
                        isPro: isProSession,
                        systemInstruction: "Bạn là Tech Lead phỏng vấn kỹ thuật. Chỉ trả về duy nhất 01 câu hỏi đào sâu bằng tiếng Việt.",
                        temperature: 0.5,
                        responseJson: false,
                        allowCloudFallbackOverride: sessionCloudFallback);

                    if (drillRes.IsError || string.IsNullOrWhiteSpace(drillRes.Content))
                    {
                        string errMsg = string.IsNullOrWhiteSpace(drillRes.Content)
                            ? "Hệ thống AI không thể tạo câu hỏi đào sâu lúc này. Vui lòng thử gửi lại."
                            : drillRes.Content;

                        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                        {
                            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = errMsg });
                        }
                        TempData["ErrorMessage"] = errMsg;
                        return RedirectToAction(nameof(PracticeChat), new { sessionId });
                    }

                    string drillDownQuestion = drillRes.Content.Trim();
                    string drillDownProvider = string.IsNullOrWhiteSpace(drillRes.ProviderLabel) ? "AI Gateway" : drillRes.ProviderLabel;
                    string formattedDrillDown = $"[TARGET_SKILL:{currentTargetSkill}|TYPE:drilldown][IS_DRILLDOWN]\n{drillDownQuestion}\n\n💡 Nhắc nhở: Câu trả lời trước khá ngắn. Hãy trình bày rõ Hành động kỹ thuật (Action) và Kết quả (Result) đo lường được theo chuẩn STAR.";

                    var drillDownMsg = new InterviewMessage
                    {
                        SessionID = sessionId,
                        Role = "interviewer",
                        Content = formattedDrillDown,
                        AiProvider = drillDownProvider,
                        CreatedAt = DateTime.Now
                    };
                    // Lưu nguyên tử cả câu trả lời đã chấm và câu hỏi đào sâu cùng lúc
                    _context.InterviewMessages.Add(candidateMsg);
                    _context.InterviewMessages.Add(drillDownMsg);
                    await _context.SaveChangesAsync();

                    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    {
                        return Json(new { success = true, isCompleted = false });
                    }

                    return RedirectToAction(nameof(PracticeChat), new { sessionId = sessionId });
                }

                // Chọn kỹ năng tiếp theo theo vòng xoay vòng
                string nextTargetSkill = "Xử lý bài toán kỹ thuật chuyên sâu";
                if (targetSkillsList.Any())
                {
                    int skillIndex = answerCount % targetSkillsList.Count;
                    nextTargetSkill = targetSkillsList[skillIndex];
                }

                string cleanLastQuestion = lastQuestion;
                if (cleanLastQuestion.Contains("]\n"))
                {
                    int endTagIdx = cleanLastQuestion.LastIndexOf("]\n");
                    cleanLastQuestion = cleanLastQuestion.Substring(endTagIdx + 2).Trim();
                }
                if (cleanLastQuestion.Contains("\n\n💡"))
                {
                    int hintIdx = cleanLastQuestion.IndexOf("\n\n💡");
                    cleanLastQuestion = cleanLastQuestion.Substring(0, hintIdx).Trim();
                }
                if (cleanLastQuestion.Length > 250)
                {
                    cleanLastQuestion = cleanLastQuestion.Substring(0, 250) + "...";
                }

                string nextQuestionPrompt = $@"Bạn là Tech Lead phỏng vấn ứng viên cho vị trí {jobTitle}.{(!string.IsNullOrWhiteSpace(jobProfessionalContext) ? $"\nNgữ cảnh yêu cầu công việc (JD): {jobProfessionalContext}" : "")}
Nhiệm vụ: Hãy đặt MỘT câu hỏi tình huống kỹ thuật thực tế số {answerCount + 1}/{maxQuestions} để kiểm tra kỹ năng [{nextTargetSkill}]{(!string.IsNullOrWhiteSpace(jobProfessionalContext) ? $" bám sát yêu cầu nhiệm vụ của vị trí {jobTitle}" : "")}.
Yêu cầu bắt buộc:
1. Đặt một câu hỏi tình huống thực tế mà kỹ sư thường gặp khi làm việc với [{nextTargetSkill}] và hỏi cách ứng viên giải quyết.
2. Bạn là người phỏng vấn. Tuyệt đối KHÔNG tự trả lời, KHÔNG viết bài luận mẫu, KHÔNG dùng các từ 'SITUATION', 'SITTING', 'TASK', 'ACTION', 'RESULT', KHÔNG lặp lại câu hỏi trước.
3. Giọng điệu chuyên nghiệp, khắt khe, đi thẳng vào bản chất kỹ thuật, không vòng vo.
4. CHỈ TRẢ VỀ DUY NHẤT nội dung câu hỏi phỏng vấn bằng tiếng Việt (không thêm bất kỳ lời chào, lời dẫn hay ký tự phụ bên ngoài).";

                var nextRes = await _aiService.GenerateContentWithMetadataAsync(
                    prompt: nextQuestionPrompt,
                    isPro: isProSession,
                    systemInstruction: "Bạn là Tech Lead phỏng vấn kỹ thuật. Chỉ trả về duy nhất 01 câu hỏi tình huống thực tế bằng tiếng Việt.",
                    temperature: 0.5,
                    responseJson: false,
                    allowCloudFallbackOverride: sessionCloudFallback);

                if (nextRes.IsError || string.IsNullOrWhiteSpace(nextRes.Content))
                {
                    string errMsg = string.IsNullOrWhiteSpace(nextRes.Content)
                        ? "Hệ thống AI không thể tạo câu hỏi tiếp theo lúc này. Vui lòng thử gửi lại."
                        : nextRes.Content;

                    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    {
                        return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = errMsg });
                    }
                    TempData["ErrorMessage"] = errMsg;
                    return RedirectToAction(nameof(PracticeChat), new { sessionId });
                }

                string nextQuestion = CleanAiQuestionContent(nextRes.Content);
                string aiProvider = string.IsNullOrWhiteSpace(nextRes.ProviderLabel) ? "AI Gateway" : nextRes.ProviderLabel;

                string formattedNextQuestion = $"[TARGET_SKILL:{nextTargetSkill}|TYPE:target]\n{nextQuestion}\n\n💡 Gợi ý trả lời theo STAR: Nêu rõ Bối cảnh (S), Nhiệm vụ (T), Hành động kỹ thuật đã làm (A), và Kết quả đo lường (R).";

                var nextMsg = new InterviewMessage
                {
                    SessionID = sessionId,
                    Role = "interviewer",
                    Content = formattedNextQuestion,
                    AiProvider = aiProvider,
                    CreatedAt = DateTime.Now
                };
                // Lưu nguyên tử cả câu trả lời đã chấm và câu hỏi kế tiếp cùng lúc
                _context.InterviewMessages.Add(candidateMsg);
                _context.InterviewMessages.Add(nextMsg);
                await _context.SaveChangesAsync();

                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return Json(new { success = true, isCompleted = false });
                }

                return RedirectToAction(nameof(PracticeChat), new { sessionId = sessionId });
            }
        }

        /// <summary>
        /// Endpoint nhận dạng giọng nói phía máy chủ (Server-side STT qua faster-whisper CTranslate2 đa luồng).
        /// Tiếp nhận file WAV PCM 16kHz từ trình duyệt, kiểm tra quyền sở hữu phiên phỏng vấn và chuyển tiếp sang FastAPI.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> TranscribeAudio(int sessionId, IFormFile audioFile, string? lang = "vi")
        {
            int userId = CurrentUserId;

            // 1. Kiểm tra quyền sở hữu phiên phỏng vấn (Authorization Check)
            var session = await _context.InterviewSessions
                .Include(s => s.Job)
                .Include(s => s.Resume)
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId);

            if (session == null)
            {
                return Json(new { success = false, error = "Không tìm thấy phiên phỏng vấn hoặc bạn không có quyền truy cập." });
            }

            if (session.Status == 1)
            {
                return Json(new { success = false, error = "Phiên phỏng vấn này đã kết thúc." });
            }

            // 2. Kiểm tra tính hợp lệ của tệp âm thanh (Input Validation)
            if (audioFile == null || audioFile.Length == 0)
            {
                return Json(new { success = false, error = "Không nhận được dữ liệu âm thanh từ micro." });
            }

            var config = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            long maxSizeBytes = config.GetValue<long>("VoiceStt:MaxAudioSizeBytes", 10485760); // 10MB (tối đa ~3 phút WAV 16kHz)
            if (audioFile.Length > maxSizeBytes)
            {
                return Json(new { success = false, error = $"Tệp âm thanh vượt quá giới hạn cho phép ({maxSizeBytes / (1024 * 1024)}MB)." });
            }

            // 3. Gọi trực tiếp Groq Whisper (whisper-large-v3-turbo) từ ASP.NET Core — tiết kiệm ~400 MB RAM trên Python
            try
            {
                string targetLang = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";
                // Prompt ngắn gọn theo vị trí ứng tuyển để tránh Whisper tự chèn từ khóa kỹ thuật không có trong lời nói
                string roleContext = (session.Job?.Title ?? session.Resume?.JobTitle ?? "Công nghệ thông tin").Trim();
                if (string.IsNullOrWhiteSpace(roleContext)) roleContext = "Công nghệ thông tin";
                string techVoicePrompt = targetLang == "en"
                    ? $"Technical job interview answer in English for {roleContext}."
                    : $"Câu trả lời phỏng vấn bằng tiếng Việt cho vị trí {roleContext}.";

                await using var audioStream = audioFile.OpenReadStream();
                var sttResult = await _aiService.TranscribeAudioWithGroqAsync(
                    audioStream,
                    audioFile.FileName ?? "recording.wav",
                    targetLang,
                    techVoicePrompt,
                    HttpContext.RequestAborted);

                if (!sttResult.Success)
                {
                    return Json(new
                    {
                        success = false,
                        wpmStatus = "stt_error",
                        error = sttResult.ErrorMessage ?? "Dịch vụ Groq Whisper phản hồi lỗi. Vui lòng thử lại hoặc gõ bàn phím."
                    });
                }

                string cleanedTranscript = (sttResult.Transcript ?? string.Empty).Trim();
                double duration = sttResult.DurationSeconds;
                double latency = sttResult.LatencySeconds;
                var speechSegments = sttResult.Segments ?? new List<SpeechTimingSegmentDto>();
                var speechWords = sttResult.Words ?? new List<SpeechWordTimingDto>();

                var fillerAnalysis = _fillerAnalysisService.AnalyzeText(cleanedTranscript, speechWords);
                var wpmMetrics = _speechWpmService.ComputeFromAcousticSegments(cleanedTranscript, duration, speechSegments, targetLang, null, speechWords);

                return Json(new
                {
                    success = true,
                    transcript = cleanedTranscript,
                    durationSeconds = duration,
                    latencySeconds = latency,
                    language = targetLang,
                    provider = sttResult.Provider,
                    words = speechWords,
                    fillerAnalysis = fillerAnalysis,
                    wpmMetrics = wpmMetrics
                });
            }
            catch (TaskCanceledException)
            {
                return Json(new { success = false, wpmStatus = "stt_error", error = "Quá thời gian chờ Groq Whisper (Timeout). Vui lòng thử lại với đoạn âm thanh ngắn hơn hoặc gõ phím." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, wpmStatus = "stt_error", error = AppRuntimeHelper.FormatClientError("Lỗi xử lý tệp âm thanh qua Groq Whisper.", ex, "Interview.TranscribeAudio") });
            }
        }

        /// <summary>
        /// Cho phép ứng viên xem và chỉnh sửa transcript của câu trả lời đã lưu, sau đó tính lại số liệu từ ngập ngừng & WPM cho câu đó và cả phiên.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateAnswerTranscript([FromBody] UpdateTranscriptRequestDto request)
        {
            if (request == null || request.SessionId <= 0 || request.MessageId <= 0)
            {
                return BadRequest(new { success = false, error = "Thông tin cập nhật transcript không hợp lệ." });
            }

            string cleanedTranscript = (request.Transcript ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(cleanedTranscript))
            {
                return BadRequest(new { success = false, error = "Nội dung transcript không được để trống." });
            }

            if (cleanedTranscript.Length > 10000)
            {
                return BadRequest(new { success = false, error = "Transcript vượt quá độ dài tối đa 10.000 ký tự." });
            }

            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == request.SessionId && s.UserID == userId);

            if (session == null)
            {
                return NotFound(new { success = false, error = "Không tìm thấy phiên phỏng vấn hoặc bạn không có quyền chỉnh sửa." });
            }

            var targetMsg = session.Messages.FirstOrDefault(m =>
                m.MessageID == request.MessageId &&
                string.Equals(m.Role, "candidate", StringComparison.OrdinalIgnoreCase));

            if (targetMsg == null)
            {
                return NotFound(new { success = false, error = "Không tìm thấy câu trả lời của ứng viên cần cập nhật." });
            }

            targetMsg.Content = cleanedTranscript;
            if (!string.IsNullOrWhiteSpace(targetMsg.SpeechMetricsJson))
            {
                targetMsg.SpeechMetricsJson = _speechWpmService.RecalculateForEditedTranscript(cleanedTranscript, targetMsg.SpeechMetricsJson);
            }
            await _context.SaveChangesAsync();

            var answerAnalysis = _fillerAnalysisService.AnalyzeText(targetMsg.Content);
            var sessionSummary = _fillerAnalysisService.AnalyzeSession(session.Messages);
            var answerWpm = _speechWpmService.ParseStoredMetrics(targetMsg.SpeechMetricsJson);
            var sessionWpmSummary = _speechWpmService.AnalyzeSession(session.Messages);

            return Json(new
            {
                success = true,
                messageId = targetMsg.MessageID,
                transcript = targetMsg.Content,
                answerAnalysis = answerAnalysis,
                sessionSummary = sessionSummary,
                answerWpm = answerWpm,
                sessionWpmSummary = sessionWpmSummary
            });
        }

        /// <summary>
        /// Request DTO cho việc tổng hợp giọng nói qua Edge Neural TTS.
        /// </summary>
        public class TtsSynthesizeRequestDto
        {
            public string? Text { get; set; }
            public string? Voice { get; set; }
            public string? Rate { get; set; }
        }

        public class SpeakQuestionRequestDto
        {
            public string? Text { get; set; }
            public string? Gender { get; set; } = "female";
            public string? Rate { get; set; } = "+0%";
        }

        private static readonly HashSet<string> AllowedTtsVoices = new(StringComparer.OrdinalIgnoreCase)
        {
            "vi-VN-HoaiMyNeural",
            "vi-VN-NamMinhNeural",
            "en-US-JennyNeural",
            "en-US-AriaNeural",
            "en-US-GuyNeural"
        };

        private static readonly HashSet<string> AllowedTtsRates = new(StringComparer.OrdinalIgnoreCase)
        {
            "-20%", "-10%", "+0%", "+10%", "+15%", "+20%"
        };

        /// <summary>
        /// Proxy Neural TTS 2 tầng (/Interview/SpeakQuestion &amp; /Interview/SpeakText) tới FastAPI /api/tts/speak.
        /// Giữ bảo mật X-Internal-Api-Key phía server, hỗ trợ preload 0ms cho PracticeChat và phòng PV Online Doanh nghiệp.
        /// </summary>
        [HttpPost("/Interview/SpeakQuestion")]
        [HttpPost("/Interview/SpeakText")]
        [Authorize]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> SpeakQuestion([FromBody] SpeakQuestionRequestDto? request, CancellationToken ct)
        {
            string cleanText = (request?.Text ?? string.Empty).Trim();
            if (cleanText.Length < 2)
                return BadRequest(new { success = false, message = "Nội dung cần đọc quá ngắn." });
            if (cleanText.Length > 1200)
                cleanText = cleanText[..1200];

            string gender = string.Equals(request?.Gender?.Trim(), "male", StringComparison.OrdinalIgnoreCase) ? "male" : "female";
            string rate = (request?.Rate ?? "+0%").Trim();
            if (!AllowedTtsRates.Contains(rate)) rate = "+0%";

            var config = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            string baseUrl = (config["PythonAI:BaseUrl"] ?? "http://127.0.0.1:8000").TrimEnd('/');
            string speakUrl = $"{baseUrl}/api/tts/speak";

            try
            {
                var clientFactory = HttpContext.RequestServices.GetRequiredService<IHttpClientFactory>();
                var httpClient = clientFactory.CreateClient("VoiceTtsClient");

                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(18));

                using var reqMsg = new HttpRequestMessage(HttpMethod.Post, speakUrl)
                {
                    Content = new StringContent(
                        JsonSerializer.Serialize(new { text = cleanText, gender, rate }),
                        System.Text.Encoding.UTF8,
                        "application/json"
                    )
                };
                PythonAiAuthHelper.ApplyInternalApiKey(reqMsg, config);

                using var response = await httpClient.SendAsync(reqMsg, timeoutCts.Token);
                if (!response.IsSuccessStatusCode)
                {
                    return StatusCode(StatusCodes.Status502BadGateway, new
                    {
                        success = false,
                        message = "Dịch vụ đọc giọng nói trực tuyến tạm thời không khả dụng."
                    });
                }

                if (response.Headers.TryGetValues("X-TTS-Engine", out var engVals))
                    Response.Headers["X-TTS-Engine"] = string.Join(",", engVals);
                if (response.Headers.TryGetValues("X-TTS-Voice", out var voiceVals))
                    Response.Headers["X-TTS-Voice"] = string.Join(",", voiceVals);
                if (response.Headers.TryGetValues("X-Cache", out var cacheVals))
                    Response.Headers["X-Cache"] = string.Join(",", cacheVals);

                var audioBytes = await response.Content.ReadAsByteArrayAsync(timeoutCts.Token);
                if (audioBytes == null || audioBytes.Length < 200)
                {
                    return StatusCode(StatusCodes.Status502BadGateway, new
                    {
                        success = false,
                        message = "Không nhận được dữ liệu âm thanh hợp lệ từ máy chủ AI."
                    });
                }

                return File(audioBytes, "audio/mpeg");
            }
            catch (OperationCanceledException)
            {
                return StatusCode(StatusCodes.Status504GatewayTimeout, new
                {
                    success = false,
                    message = "Hết thời gian chờ tổng hợp giọng nói."
                });
            }
            catch (Exception)
            {
                return StatusCode(StatusCodes.Status502BadGateway, new
                {
                    success = false,
                    message = "Không thể kết nối tới dịch vụ giọng nói AI."
                });
            }
        }

        /// <summary>
        /// Endpoint tổng hợp giọng nói Neural TTS phía máy chủ (Microsoft Edge Neural TTS qua FastAPI).
        /// Tiếp nhận yêu cầu đọc câu hỏi, xác thực session/CSRF và stream file MP3 về trình duyệt.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> SynthesizeSpeech(int sessionId, [FromBody] TtsSynthesizeRequestDto request)
        {
            int userId = CurrentUserId;

            // 1. Xác thực quyền sở hữu phiên phỏng vấn
            var session = await _context.InterviewSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId);

            if (session == null)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Không tìm thấy phiên phỏng vấn hoặc bạn không có quyền truy cập." });
            }

            if (session.Status == 1)
            {
                return StatusCode(StatusCodes.Status400BadRequest, new { success = false, message = "Phiên phỏng vấn này đã kết thúc." });
            }

            // 2. Kiểm tra tính hợp lệ của dữ liệu đầu vào (Input Validation & Sanitization)
            if (request == null || string.IsNullOrWhiteSpace(request.Text))
            {
                return StatusCode(StatusCodes.Status400BadRequest, new { success = false, message = "Văn bản cần đọc không được để trống." });
            }

            string cleanText = request.Text.Trim();
            var config = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            int maxTextLength = config.GetValue<int>("VoiceTts:MaxTextLength", 1500);
            if (cleanText.Length > maxTextLength)
            {
                return StatusCode(StatusCodes.Status400BadRequest, new { success = false, message = $"Văn bản vượt quá giới hạn {maxTextLength} ký tự." });
            }

            string defaultVoice = config.GetValue<string>("VoiceTts:DefaultVoice") ?? "vi-VN-HoaiMyNeural";
            string requestedVoice = string.IsNullOrWhiteSpace(request.Voice) ? defaultVoice : request.Voice.Trim();
            if (!AllowedTtsVoices.Contains(requestedVoice))
            {
                return StatusCode(StatusCodes.Status400BadRequest, new { success = false, message = "Giọng đọc (voice) không nằm trong danh sách cho phép." });
            }

            string requestedRate = string.IsNullOrWhiteSpace(request.Rate) ? "+0%" : request.Rate.Trim();
            if (!AllowedTtsRates.Contains(requestedRate))
            {
                return StatusCode(StatusCodes.Status400BadRequest, new { success = false, message = "Tốc độ đọc (rate) không hợp lệ." });
            }

            string serviceUrl = config.GetValue<string>("VoiceTts:ServiceUrl") ?? "http://127.0.0.1:8000/api/speech/synthesize";

            // 3. Chuyển tiếp yêu cầu sang FastAPI qua named HttpClient Factory
            try
            {
                var clientFactory = HttpContext.RequestServices.GetRequiredService<IHttpClientFactory>();
                var httpClient = clientFactory.CreateClient("VoiceTtsClient");

                var payload = new
                {
                    text = cleanText,
                    voice = requestedVoice,
                    rate = requestedRate
                };

                using var reqMsg = new HttpRequestMessage(HttpMethod.Post, serviceUrl)
                {
                    Content = new StringContent(
                        JsonSerializer.Serialize(payload),
                        System.Text.Encoding.UTF8,
                        "application/json"
                    )
                };
                PythonAiAuthHelper.ApplyInternalApiKey(reqMsg, config);

                var response = await httpClient.SendAsync(reqMsg);

                if (!response.IsSuccessStatusCode)
                {
                    return StatusCode(StatusCodes.Status502BadGateway, new
                    {
                        success = false,
                        message = "Dịch vụ AI tạo giọng đọc trực tuyến tạm thời không khả dụng. Vui lòng đọc câu hỏi trên màn hình."
                    });
                }

                // Chuyển tiếp các header đo đạc, engine & cache từ FastAPI về trình duyệt
                if (response.Headers.TryGetValues("X-Cache", out var cacheValues))
                {
                    Response.Headers["X-Cache"] = string.Join(",", cacheValues);
                }
                if (response.Headers.TryGetValues("X-TTS-Engine", out var engineValues))
                {
                    Response.Headers["X-TTS-Engine"] = string.Join(",", engineValues);
                }
                if (response.Headers.TryGetValues("X-TTS-Voice", out var ttsVoiceValues))
                {
                    Response.Headers["X-TTS-Voice"] = string.Join(",", ttsVoiceValues);
                }
                if (response.Headers.TryGetValues("X-Response-Time-Ms", out var procValues))
                {
                    Response.Headers["X-Process-Time-Ms"] = string.Join(",", procValues);
                }
                if (response.Headers.TryGetValues("X-First-Chunk-Ms", out var firstChunkValues))
                {
                    Response.Headers["X-First-Chunk-Ms"] = string.Join(",", firstChunkValues);
                }

                // Đọc stream âm thanh MP3 và truyền thẳng về client
                var audioBytes = await response.Content.ReadAsByteArrayAsync();
                if (audioBytes == null || audioBytes.Length == 0)
                {
                    return StatusCode(StatusCodes.Status502BadGateway, new
                    {
                        success = false,
                        message = "Không nhận được luồng dữ liệu âm thanh từ máy chủ AI."
                    });
                }

                return File(audioBytes, "audio/mpeg");
            }
            catch (TaskCanceledException)
            {
                return StatusCode(StatusCodes.Status504GatewayTimeout, new
                {
                    success = false,
                    message = "Quá thời gian chờ tạo giọng đọc (Timeout). Vui lòng thử lại hoặc đọc câu hỏi trên màn hình."
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    message = "Không thể kết nối đến máy chủ AI (FastAPI port 8000). Vui lòng kiểm tra lại dịch vụ AI."
                });
            }
            catch (Exception)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    success = false,
                    message = "Đã xảy ra lỗi nội bộ khi xử lý giọng đọc."
                });
            }
        }


        // Màn hình làm bài thi trắc nghiệm luyện tập (Bảo mật đáp án: không gửi đáp án đúng xuống client khi chưa nộp bài)
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> PracticeQuiz(int sessionId)
        {
            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Resume)
                .Include(s => s.Job)
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId);

            if (session == null || session.InterviewType != 1)
            {
                return NotFound("Không tìm thấy phiên trắc nghiệm hợp lệ.");
            }

            var interviewerMsgs = session.Messages.Where(m => m.Role == "interviewer").OrderBy(m => m.CreatedAt).ToList();
            var candidateMsgs = session.Messages.Where(m => m.Role == "candidate").OrderBy(m => m.CreatedAt).ToList();

            var quizTiming = InterviewFocusHelper.ParseTimingMetadata(session.AiEvaluation, Math.Max(60, interviewerMsgs.Count * 60));
            DateTime? parsedDeadline = quizTiming.DeadlineAt;
            int parsedTimeLimitSec = quizTiming.TimeLimitSeconds;

            // KIỂM SOÁT THỜI GIAN KHI TRUY CẬP: Chỉ tự động đóng phiên nếu ĐÃ BẮT ĐẦU và quá hạn chót
            if (session.Status == 0 && quizTiming.IsStarted && parsedDeadline.HasValue && DateTime.Now > parsedDeadline.Value.AddSeconds(15))
            {
                session.Status = 1; // Khóa phiên làm bài
                session.CompletedAt = parsedDeadline.Value;
                session.OverallScore = 0;
                session.AiEvaluation = "Bài thi đã tự động kết thúc do quá thời gian quy định (Ứng viên không nộp bài trước hạn chót).";
                await _context.SaveChangesAsync();
                TempData["OpenQuizReportAfterSubmit"] = true; // Kích hoạt mở modal báo cáo khi GET tự đóng phiên
            }

            // Trích xuất metadata chẩn đoán kỹ năng nếu có
            SkillDiagnosticDto? skillDiagnostic = null;
            if (!string.IsNullOrEmpty(session.AiEvaluation) && session.AiEvaluation.Contains("Diagnostic:"))
            {
                try
                {
                    int diagIdx = session.AiEvaluation.IndexOf("Diagnostic:") + "Diagnostic:".Length;
                    string diagStr = session.AiEvaluation.Substring(diagIdx).Trim();
                    int endIdx = diagStr.IndexOf("|");
                    if (endIdx > 0) diagStr = diagStr.Substring(0, endIdx);
                    if (!string.IsNullOrEmpty(diagStr))
                    {
                        skillDiagnostic = JsonSerializer.Deserialize<SkillDiagnosticDto>(diagStr);
                    }
                }
                catch { }
            }

            var (cleanQuizEval, quizFocusTelemetry) = session.Status == 1
                ? InterviewFocusHelper.ExtractTelemetry(session.AiEvaluation)
                : (session.AiEvaluation ?? string.Empty, null);

            var vm = new PracticeQuizViewModel
            {
                SessionID = session.SessionID,
                ResumeTitle = session.Resume?.Title ?? "Hồ sơ nghề nghiệp",
                JobTitle = session.Job?.Title,
                Status = session.Status,
                OverallScore = session.OverallScore,
                AiEvaluation = session.Status == 1 ? cleanQuizEval : session.AiEvaluation,
                AiProvider = interviewerMsgs.FirstOrDefault()?.AiProvider ?? "Local AI (Ollama)",
                CreatedAt = session.CreatedAt,
                CompletedAt = session.CompletedAt,
                Deadline = parsedDeadline,
                IsStarted = quizTiming.IsStarted,
                StartedAt = quizTiming.StartedAt,
                TotalTimeSeconds = parsedTimeLimitSec,
                RemainingSeconds = quizTiming.IsStarted && parsedDeadline.HasValue
                    ? Math.Max(0, (int)Math.Ceiling((parsedDeadline.Value - DateTime.Now).TotalSeconds))
                    : parsedTimeLimitSec,
                FocusTelemetry = quizFocusTelemetry,
                SkillDiagnostic = skillDiagnostic
            };

            // Kiểm tra xem phiên thi có bản ghi nào chứa mã định danh QID hay không
            bool hasAnyQid = candidateMsgs.Any(m => m.Feedback != null && m.Feedback.StartsWith("QID:"));

            int qIndex = 1;
            foreach (var q in interviewerMsgs)
            {
                var options = new List<string>();
                if (!string.IsNullOrEmpty(q.ChoicesJson))
                {
                    try
                    {
                        options = JsonSerializer.Deserialize<List<string>>(q.ChoicesJson) ?? new List<string>();
                    }
                    catch { }
                }

                // Tìm câu trả lời tương ứng của ứng viên:
                // 1. Với phiên mới (hasAnyQid == true): CHỈ tìm theo QID:{q.MessageID}|; tuyệt đối không fallback theo thứ tự mảng tránh ghép nhầm khi thiếu bản ghi
                // 2. Với phiên cũ lịch sử (hasAnyQid == false): Chỉ fallback theo index nếu hoàn toàn không có bản ghi QID nào
                string candidateAns = "";
                InterviewMessage? matchedCandidateMsg = null;
                if (hasAnyQid)
                {
                    matchedCandidateMsg = candidateMsgs.FirstOrDefault(m => m.Feedback != null && m.Feedback.StartsWith($"QID:{q.MessageID}|"));
                }
                else
                {
                    matchedCandidateMsg = candidateMsgs.ElementAtOrDefault(qIndex - 1);
                }

                if (matchedCandidateMsg != null)
                {
                    candidateAns = matchedCandidateMsg.SelectedAnswer ?? "";
                }

                var itemVm = new PracticeQuizItemViewModel
                {
                    MessageID = q.MessageID,
                    QuestionIndex = qIndex,
                    Question = q.Content,
                    Options = options,
                    CandidateAnswer = candidateAns
                };

                // BẢO MẬT ĐÁP ÁN: Chỉ khi phiên ĐÃ NỘP BÀI (Status == 1) mới chuyển đáp án đúng và lời giải xuống Client
                if (session.Status == 1)
                {
                    itemVm.CorrectAnswer = q.SelectedAnswer;
                    itemVm.IsCorrect = (!string.IsNullOrEmpty(candidateAns) && candidateAns.Equals(q.SelectedAnswer, StringComparison.OrdinalIgnoreCase));

                    // Giải mã Feedback JSON có version
                    if (!string.IsNullOrEmpty(q.Feedback))
                    {
                        try
                        {
                            var meta = JsonSerializer.Deserialize<QuizFeedbackMetadata>(q.Feedback);
                            if (meta != null)
                            {
                                itemVm.Topic = meta.Topic;
                                itemVm.Explanation = meta.Explanation;
                                itemVm.QuestionItemId = meta.QuestionItemId;
                                itemVm.BankId = meta.BankId;
                                itemVm.SourceName = meta.SourceName;
                                itemVm.SourceUrl = meta.SourceUrl;
                                itemVm.BloomLevel = meta.BloomLevel;
                            }
                        }
                        catch
                        {
                            itemVm.Explanation = q.Feedback;
                        }
                    }
                }
                else
                {
                    // ĐANG LÀM BÀI: Triệt tiêu hoàn toàn đáp án khỏi payload Client (F12/Inspect không thể thấy)
                    itemVm.CorrectAnswer = null;
                    itemVm.Explanation = null;
                    itemVm.Topic = null;
                    itemVm.IsCorrect = null;
                }

                vm.Questions.Add(itemVm);
                qIndex++;
            }

            // GIAI ĐOẠN 4: Thống kê chi tiết & Phân tích chuyên môn theo nhóm lỗi sau khi nộp bài
            if (session.Status == 1)
            {
                bool isAutoSubmittedOverdue = !string.IsNullOrEmpty(session.AiEvaluation) &&
                    (session.AiEvaluation.Contains("hết giờ") || session.AiEvaluation.Contains("quá thời gian"));
                int durationSec = 0;
                if (quizFocusTelemetry != null && quizFocusTelemetry.ActualDurationSeconds > 0)
                {
                    durationSec = quizFocusTelemetry.ActualDurationSeconds;
                }
                else if (session.CompletedAt.HasValue && session.CompletedAt > session.CreatedAt)
                {
                    durationSec = (int)(session.CompletedAt.Value - session.CreatedAt).TotalSeconds;
                }
                int mins = durationSec / 60;
                int secs = durationSec % 60;
                string formattedDuration = $"{(mins < 10 ? "0" + mins : mins.ToString())}:{(secs < 10 ? "0" + secs : secs.ToString())}";

                var topicStats = vm.Questions
                    .Where(q => !string.IsNullOrEmpty(q.Topic))
                    .GroupBy(q => q.Topic)
                    .Select(g => new QuizTopicStatDto
                    {
                        Topic = g.Key!,
                        Total = g.Count(),
                        Correct = g.Count(x => x.IsCorrect == true)
                    })
                    .OrderBy(t => t.Percentage)
                    .ToList();

                var strengths = topicStats.Where(t => t.IsMastered).Select(t => t.Topic).ToList();
                var weaknesses = topicStats.Where(t => !t.IsMastered).Select(t => t.Topic).ToList();
                var recommendations = GenerateQuizRecommendations(weaknesses);

                vm.ResultSummary = new QuizResultSummaryDto
                {
                    TotalQuestions = vm.Questions.Count,
                    AnsweredCount = vm.Questions.Count(x => !string.IsNullOrEmpty(x.CandidateAnswer)),
                    SkippedCount = vm.Questions.Count(x => string.IsNullOrEmpty(x.CandidateAnswer)),
                    CorrectCount = vm.Questions.Count(x => x.IsCorrect == true),
                    WrongCount = vm.Questions.Count(x => !string.IsNullOrEmpty(x.CandidateAnswer) && x.IsCorrect == false),
                    ScorePercentage = session.OverallScore ?? 0,
                    DurationSeconds = durationSec,
                    DurationFormatted = formattedDuration,
                    IsOverdue = isAutoSubmittedOverdue,
                    TopicStats = topicStats,
                    Strengths = strengths,
                    Weaknesses = weaknesses,
                    Recommendations = recommendations
                };
            }

            bool isDrillSession = !string.IsNullOrEmpty(session.AiEvaluation)
                && session.AiEvaluation.Contains("Source:drill", StringComparison.OrdinalIgnoreCase);
            int? roadmapDay = null;
            int? drillRunId = null;
            if (!string.IsNullOrEmpty(session.AiEvaluation))
            {
                var dayM = Regex.Match(session.AiEvaluation, @"RoadmapDay:(\d+)");
                if (dayM.Success && int.TryParse(dayM.Groups[1].Value, out int parsedDay)) roadmapDay = parsedDay;
                var drM = Regex.Match(session.AiEvaluation, @"DrillRun:(\d+)");
                if (drM.Success && int.TryParse(drM.Groups[1].Value, out int parsedDr)) drillRunId = parsedDr;
            }
            ViewBag.IsDrillSession = isDrillSession;
            ViewBag.RoadmapDay = roadmapDay;
            ViewBag.DrillRunId = drillRunId;
            ViewBag.CurrentUserId = userId;
            ViewBag.RunId = session.RunId;
            return View(vm);
        }

        // Nộp bài thi trắc nghiệm
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitQuizAnswer(int sessionId, Dictionary<int, string> answers, string? focusTelemetryJson = null)
        {
            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId);

            if (session == null)
            {
                return BadRequest("Phiên làm bài không tồn tại.");
            }

            // GIAI ĐOẠN 4: Idempotent - Nếu phiên đã hoàn tất (do double click hoặc reload), chuyển thẳng về xem kết quả
            if (session.Status == 1)
            {
                return RedirectToAction(nameof(PracticeQuiz), new { sessionId = sessionId });
            }

            var interviewerQuestions = session.Messages.Where(m => m.Role == "interviewer").OrderBy(m => m.CreatedAt).ToList();
            int totalQuestions = interviewerQuestions.Count;

            if (totalQuestions == 0)
            {
                return BadRequest("Đề thi không có câu hỏi hợp lệ.");
            }

            // Kiểm tra giới hạn thời gian phía Server (Server-side Timer Deadline Check)
            var quizSubmitTiming = InterviewFocusHelper.ParseTimingMetadata(session.AiEvaluation, Math.Max(60, totalQuestions * 60));
            bool isOverdue = false;
            if (quizSubmitTiming.IsStarted && quizSubmitTiming.DeadlineAt.HasValue)
            {
                // Cho phép thêm 15 giây đệm (Grace Buffer) để bù độ trễ mạng Internet
                if (DateTime.Now > quizSubmitTiming.DeadlineAt.Value.AddSeconds(15))
                {
                    isOverdue = true;
                }
            }

            var validLabels = new HashSet<string> { "A", "B", "C", "D" };

            // YÊU CẦU: Chỉ được nộp bài khi đã chọn đủ toàn bộ câu trả lời (nếu nộp thủ công trước khi hết giờ)
            int answeredCount = answers != null ? answers.Count(a => !string.IsNullOrWhiteSpace(a.Value) && validLabels.Contains(a.Value.Trim().ToUpper())) : 0;
            if (!isOverdue && answeredCount < totalQuestions)
            {
                TempData["WarningMessage"] = $"Bạn chưa hoàn thành bài thi! Vui lòng chọn đáp án cho tất cả {totalQuestions}/{totalQuestions} câu hỏi trước khi nộp bài.";
                return RedirectToAction(nameof(PracticeQuiz), new { sessionId = sessionId });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                int correctCount = 0;
                foreach (var qMsg in interviewerQuestions)
                {
                    string chosenAnswer = "";
                    if (answers != null && answers.TryGetValue(qMsg.MessageID, out var rawChosen) && !string.IsNullOrWhiteSpace(rawChosen))
                    {
                        string upperChosen = rawChosen.Trim().ToUpper();
                        if (validLabels.Contains(upperChosen))
                        {
                            chosenAnswer = upperChosen;
                        }
                    }

                    string correctAnswer = (qMsg.SelectedAnswer ?? "").Trim().ToUpper();
                    bool isAnswered = !string.IsNullOrEmpty(chosenAnswer);
                    bool isCorrect = (isAnswered && chosenAnswer == correctAnswer);
                    if (isCorrect)
                    {
                        correctCount++;
                    }

                    string feedbackText = isAnswered 
                        ? (isCorrect ? "Đúng" : $"Sai (Đáp án đúng: {correctAnswer})")
                        : "Chưa làm (0 điểm do hết thời gian)";

                    var candidateAnsMsg = new InterviewMessage
                    {
                        SessionID = sessionId,
                        Role = "candidate",
                        Content = isAnswered ? chosenAnswer : "Chưa chọn",
                        SelectedAnswer = chosenAnswer,
                        Feedback = $"QID:{qMsg.MessageID}|" + feedbackText,
                        Score = isCorrect ? 100 : 0,
                        CreatedAt = DateTime.Now
                    };
                    _context.InterviewMessages.Add(candidateAnsMsg);
                }

                session.Status = 1; // Hoàn thành
                session.CompletedAt = DateTime.Now;
                session.OverallScore = (int)Math.Round((double)correctCount / totalQuestions * 100);

                string quizEvalText;
                if (isOverdue)
                {
                    quizEvalText = $"Kết quả bài thi trắc nghiệm (Tự động nộp khi hết giờ): Đạt {correctCount}/{totalQuestions} câu chính xác ({session.OverallScore}%).";
                    TempData["WarningMessage"] = $"Thời gian làm bài đã kết thúc! Hệ thống đã tự động lưu và chấm điểm bài thi của bạn ({correctCount}/{totalQuestions} câu đúng - {session.OverallScore}%). Những câu chưa làm được tính 0 điểm.";
                }
                else
                {
                    quizEvalText = $"Kết quả bài thi trắc nghiệm: Đạt {correctCount}/{totalQuestions} câu chính xác ({session.OverallScore}%).";
                    TempData["SuccessMessage"] = $"Đã nộp bài trắc nghiệm thành công! Bạn đạt {correctCount}/{totalQuestions} câu ({session.OverallScore}%).";
                }

                // Lưu thống kê tập trung chỉ để tham khảo tự luyện (tuyệt đối không trừ điểm / không khóa bài)
                var quizTelemetry = InterviewFocusHelper.SanitizeTelemetry(
                    InterviewFocusHelper.TryDeserialize(focusTelemetryJson),
                    quizSubmitTiming.StartedAt ?? session.CreatedAt,
                    session.CompletedAt,
                    quizSubmitTiming.TimeLimitSeconds);
                session.AiEvaluation = InterviewFocusHelper.EmbedTelemetry(quizEvalText, quizTelemetry);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                if (session.RunId.HasValue)
                {
                    await UpdateRunProgressAsync(session.RunId.Value);
                }

                // Cờ một lần (Flash flag): Kích hoạt tự động mở Modal Báo cáo Tổng kết khi redirect về trang kết quả
                TempData["OpenQuizReportAfterSubmit"] = true;

                return RedirectToAction(nameof(PracticeQuiz), new { sessionId = sessionId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = AppRuntimeHelper.FormatClientError("Không thể ghi nhận kết quả bài thi lúc này.", ex, "Interview.SubmitQuiz");
                return RedirectToAction(nameof(PracticeQuiz), new { sessionId = sessionId });
            }
        }

        #endregion

        #region 2. CHỨC NĂNG LỜI MỜI PHÒNG VẤN TỪ RECRUITER (ỨNG VIÊN)

        // Danh sách lời mời phỏng vấn do Nhà tuyển dụng giao
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> Assigned()
        {
            int userId = CurrentUserId;
            var assignedSessions = await _context.InterviewSessions
                .Include(s => s.Resume)
                .Include(s => s.Job)
                .ThenInclude(j => j.Company)
                .Where(s => s.UserID == userId && s.InterviewType == 2) // 2: Bài thi do Recruiter giao
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            return View(assignedSessions);
        }

        // Màn hình làm bài phỏng vấn tự luận do nhà tuyển dụng giao
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> AssignedInterview(int sessionId)
        {
            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Job)
                .ThenInclude(j => j.Company)
                .Include(s => s.Resume)
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId && s.InterviewType == 2);

            if (session == null)
            {
                return NotFound("Không tìm thấy bài thi phỏng vấn được giao.");
            }

            session.Messages = session.Messages.OrderBy(m => m.CreatedAt).ToList();

            return View(session);
        }

        // Nộp bài thi tự luận do nhà tuyển dụng giao
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitAssignedAnswers(int sessionId, Dictionary<int, string> answers)
        {
            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId && s.InterviewType == 2);

            if (session == null || session.Status == 1)
            {
                return BadRequest("Bài thi phỏng vấn không hợp lệ hoặc đã nộp trước đó.");
            }

            // Lưu các câu trả lời tự luận tương ứng của ứng viên
            foreach (var qMsg in session.Messages.Where(m => m.Role == "interviewer").ToList())
            {
                string candidateAnswer = answers.ContainsKey(qMsg.MessageID) ? answers[qMsg.MessageID] : "";

                var candidateAnsMsg = new InterviewMessage
                {
                    SessionID = sessionId,
                    Role = "candidate",
                    Content = candidateAnswer.Trim(),
                    ChoicesJson = qMsg.Content, // Lưu trữ câu hỏi gốc ở đây để dễ liên kết khi hiển thị
                    CreatedAt = DateTime.Now
                };
                _context.InterviewMessages.Add(candidateAnsMsg);
            }

            session.Status = 1; // Cập nhật trạng thái: Đã hoàn thành làm bài (chờ Recruiter chấm điểm)
            session.CompletedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Nộp bài phỏng vấn thành công! Vui lòng chờ nhà tuyển dụng đánh giá.";
            return RedirectToAction("Applications", "Account");
        }

        #endregion

        #region 3. CHỨC NĂNG DÀNH CHO NHÀ TUYỂN DỤNG (RECRUITER)

        // SEC-03: Các hàm kiểm tra quyền sở hữu Recruiter chống IDOR
        private bool CanRecruiterManageJob(Job job)
        {
            if (User.IsInRole("Admin")) return true;
            return CurrentCompanyId.HasValue && CurrentCompanyId.Value > 0 && job.CompanyID == CurrentCompanyId.Value;
        }

        private async Task<bool> CanRecruiterAccessResumeForJobAsync(int jobId, Resume resume)
        {
            if (User.IsInRole("Admin") || resume.IsPublic) return true;
            return await _context.Applications.AnyAsync(a => a.JobID == jobId && a.ResumeID == resume.ResumeID);
        }

        private bool CanRecruiterAccessInterviewSession(InterviewSession session)
        {
            if (User.IsInRole("Admin")) return true;
            if (session.InterviewType != 2) return false; // Không cho xem phiên luyện tập cá nhân của ứng viên
            if (session.AssignedByRecruiterID.HasValue && session.AssignedByRecruiterID.Value == CurrentUserId) return true;
            if (session.Job != null && CurrentCompanyId.HasValue && session.Job.CompanyID == CurrentCompanyId.Value) return true;
            return false;
        }

        // API gọi AI sinh câu hỏi phỏng vấn gợi ý (CV vs JD)
        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> GetAiSuggestedQuestions(int jobId, int resumeId, int count = 3, string? customPrompt = null)
        {
            var aiQuota = await _aiQuotaService.CheckQuotaAsync(CurrentUserId, User);
            if (!aiQuota.Allowed)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, message = aiQuota.Message });
            }
            var job = await _context.Jobs.FindAsync(jobId);
            var resume = await _context.Resumes.FindAsync(resumeId);

            if (job == null || resume == null)
            {
                return Json(new { success = false, message = "Không tìm thấy thông tin Job hoặc CV." });
            }

            if (!CanRecruiterManageJob(job) || !await CanRecruiterAccessResumeForJobAsync(jobId, resume))
            {
                return StatusCode(403, new { success = false, message = "Bạn không có quyền truy cập tin tuyển dụng hoặc hồ sơ này." });
            }

            string cvSummary = $"Vị trí ứng tuyển trong CV: {resume.JobTitle}. Giới thiệu: {resume.Summary}.";
            if (!string.IsNullOrEmpty(resume.JsonContent))
            {
                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(resume.JsonContent))
                    {
                        var root = doc.RootElement;
                        if (root.TryGetProperty("skills", out var skillsProp) && skillsProp.ValueKind == JsonValueKind.Array)
                        {
                            var skillsList = new List<string>();
                            foreach (var item in skillsProp.EnumerateArray())
                            {
                                if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("name", out var n))
                                {
                                    skillsList.Add(n.GetString() ?? "");
                                }
                                else if (item.ValueKind == JsonValueKind.String)
                                {
                                    skillsList.Add(item.GetString() ?? "");
                                }
                            }
                            cvSummary += " Kỹ năng: " + string.Join(", ", skillsList);
                        }
                    }
                }
                catch { }
            }

            string customInstruction = "";
            if (!string.IsNullOrEmpty(customPrompt))
            {
                // Ràng buộc giới hạn độ dài tối đa 300 ký tự ở phía Backend để bảo vệ API
                var sanitizedPrompt = customPrompt.Trim();
                if (sanitizedPrompt.Length > 300)
                {
                    sanitizedPrompt = sanitizedPrompt.Substring(0, 300);
                }

                // Mã hóa các ký tự HTML nguy hiểm để chống Prompt Injection
                sanitizedPrompt = System.Net.WebUtility.HtmlEncode(sanitizedPrompt);

                customInstruction = $"\n[YÊU CẦU ĐẶC BIỆT CỦA NHÀ TUYỂN DỤNG]:\n- Hãy ưu tiên tập trung thiết lập câu hỏi xoay quanh yêu cầu sau: {sanitizedPrompt}";
            }

            string prompt = $@"Bạn là trợ lý AI chuyên nghiệp hỗ trợ nhà tuyển dụng chuẩn bị phỏng vấn. Hãy so sánh độ lệch giữa CV ứng viên và mô tả công việc (JD) dưới đây, từ đó sinh ra đúng {count} câu hỏi phỏng vấn tự luận sắc sảo kèm gợi ý đáp án/tiêu chí chấm điểm để đánh giá năng lực của ứng viên đó.{customInstruction}
Yêu cầu trả về duy nhất định dạng JSON (không chứa markdown ```json):
[
  {{
    ""question"": ""Câu hỏi phỏng vấn?"",
    ""expectedAnswer"": ""Gợi ý nội dung đáp án/tiêu chí đánh giá của câu này...""
  }}
]

Mô tả công việc (JD):
Tiêu đề: {job.Title}
Mô tả: {job.Description}
Yêu cầu: {job.Requirements}

Tóm tắt CV của Ứng viên:
{cvSummary}";

            try
            {
                // Đồng bộ hoàn toàn theo cấu hình /Admin/GeminiConfig (Local Ollama -> dự phòng Groq hoặc Cloud API đã chọn)
                var aiRes = await _aiService.GenerateContentWithMetadataAsync(
                    prompt: prompt,
                    isPro: true,
                    systemInstruction: "Bạn là chuyên gia tuyển dụng kỹ thuật. Chỉ trả về mảng JSON hợp lệ gồm các đối tượng có 2 khóa question và expectedAnswer, không kèm markdown.",
                    temperature: 0.2,
                    responseJson: true);

                if (aiRes.IsError || string.IsNullOrWhiteSpace(aiRes.Content))
                {
                    return Json(new
                    {
                        success = false,
                        message = string.IsNullOrWhiteSpace(aiRes.Content)
                            ? "Hệ thống AI không thể gợi ý câu hỏi lúc này. Vui lòng kiểm tra cấu hình tại /Admin/GeminiConfig."
                            : aiRes.Content
                    });
                }

                string aiQuestions = CleanJson(aiRes.Content);
                string providerUsed = string.IsNullOrWhiteSpace(aiRes.ProviderLabel) ? "AI Gateway" : aiRes.ProviderLabel;

                await LogAiUsage($"interview_recruiter_questions:{providerUsed}", prompt, aiQuestions);

                return Json(new { success = true, questions = aiQuestions, provider = providerUsed });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi sinh câu hỏi phỏng vấn bằng AI.", ex, "Interview.SuggestedQuestions") });
            }
        }

        // Tạo yêu cầu phỏng vấn gửi đến Ứng viên
        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignInterviewToCandidate(int jobId, int resumeId, string questionsJson)
        {
            var job = await _context.Jobs.FindAsync(jobId);
            var resume = await _context.Resumes.FindAsync(resumeId);

            if (job == null || resume == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy Job hoặc CV.";
                return RedirectToAction("Candidates", "Jobs", new { id = jobId });
            }

            if (!CanRecruiterManageJob(job) || !await CanRecruiterAccessResumeForJobAsync(jobId, resume))
            {
                return Forbid();
            }

            // Tạo hoặc cập nhật bộ câu hỏi lưu trữ cho Recruiter
            var prep = await _context.RecruiterInterviewPreps
                .FirstOrDefaultAsync(p => p.JobID == jobId && p.ResumeID == resumeId);

            if (prep == null)
            {
                prep = new RecruiterInterviewPrep
                {
                    RecruiterID = CurrentUserId,
                    ResumeID = resumeId,
                    JobID = jobId,
                    QuestionsJson = questionsJson,
                    CreatedAt = DateTime.Now
                };
                _context.RecruiterInterviewPreps.Add(prep);
            }
            else
            {
                prep.QuestionsJson = questionsJson;
            }

            // Tạo phiên phỏng vấn mới (Interview Session) cho ứng viên làm bài
            var session = new InterviewSession
            {
                UserID = resume.UserID,
                JobID = jobId,
                ResumeID = resumeId,
                InterviewType = 2, // 2: Bài thi do Recruiter giao
                Status = 0, // Đang diễn ra (Chờ ứng viên trả lời)
                AssignedByRecruiterID = CurrentUserId,
                CreatedAt = DateTime.Now
            };
            _context.InterviewSessions.Add(session);
            await _context.SaveChangesAsync();

            // Lưu các câu hỏi vào InterviewMessages với vai trò 'interviewer'
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(questionsJson))
                {
                    int index = 1;
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        string qText = item.GetProperty("question").GetString() ?? string.Empty;
                        string expAns = item.TryGetProperty("expectedAnswer", out var ea) ? (ea.GetString() ?? string.Empty) : string.Empty;

                        var msg = new InterviewMessage
                        {
                            SessionID = session.SessionID,
                            Role = "interviewer",
                            Content = qText,
                            Feedback = expAns, // Lưu gợi ý đáp án/tiêu chí vào cột Feedback của câu hỏi
                            CreatedAt = DateTime.Now.AddSeconds(index)
                        };
                        _context.InterviewMessages.Add(msg);
                        index++;
                    }
                    await _context.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = AppRuntimeHelper.FormatClientError("Không thể phân tách danh sách câu hỏi.", ex, "Interview.Assign");
                return RedirectToAction("Candidates", "Jobs", new { id = jobId });
            }

            // Cập nhật trạng thái đơn sang Interviewing & đồng bộ thẻ Kanban sang cột Phỏng vấn (Interview)
            var application = await _context.Applications
                .FirstOrDefaultAsync(a => a.JobID == jobId && a.ResumeID == resumeId);
            if (application != null)
            {
                if (string.Equals(application.Status, "Pending", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(application.Status, "Reviewing", StringComparison.OrdinalIgnoreCase))
                {
                    application.Status = "Interviewing";
                }

                string targetKanban = ApplicationKanbanService.MapOfficialStatusToKanban(application.Status);
                var tracker = await _context.ApplicationTrackers
                    .FirstOrDefaultAsync(t => t.UserID == resume.UserID && t.JobID == jobId);
                const string syncNote = "Nhà tuyển dụng đã giao bài phỏng vấn đánh giá năng lực";

                if (tracker == null)
                {
                    tracker = new ApplicationTracker
                    {
                        UserID = resume.UserID,
                        JobID = jobId,
                        ResumeID = resumeId,
                        ApplicationID = application.ApplicationID,
                        KanbanStatus = targetKanban,
                        LastSyncedOfficialStatus = application.Status,
                        SortOrder = 0,
                        CreatedAt = application.AppliedAt,
                        UpdatedAt = DateTime.Now
                    };
                    tracker.StatusHistories.Add(new ApplicationStatusHistory
                    {
                        UserID = resume.UserID,
                        FromStatus = null,
                        ToStatus = targetKanban,
                        ChangeSource = "OfficialUpdate",
                        Note = syncNote,
                        ChangedAt = DateTime.Now
                    });
                    _context.ApplicationTrackers.Add(tracker);
                }
                else
                {
                    string prevStatus = tracker.KanbanStatus;
                    tracker.ApplicationID = application.ApplicationID;
                    tracker.ResumeID = resumeId;
                    tracker.LastSyncedOfficialStatus = application.Status;
                    tracker.UpdatedAt = DateTime.Now;
                    if (!string.Equals(prevStatus, targetKanban, StringComparison.OrdinalIgnoreCase))
                    {
                        tracker.KanbanStatus = targetKanban;
                        _context.ApplicationStatusHistories.Add(new ApplicationStatusHistory
                        {
                            TrackerID = tracker.TrackerID,
                            UserID = resume.UserID,
                            FromStatus = prevStatus,
                            ToStatus = targetKanban,
                            ChangeSource = "OfficialUpdate",
                            Note = syncNote,
                            ChangedAt = DateTime.Now
                        });
                    }
                }

                await _context.SaveChangesAsync();
            }

            // Gửi thông báo realtime cho ứng viên tới trang Lời mời phỏng vấn
            await NotificationController.CreateNotification(
                _context, _hubContext, resume.UserID, "Interview",
                "Lời mời phỏng vấn đánh giá năng lực",
                $"Nhà tuyển dụng đã giao bài phỏng vấn cho vị trí \"{job.Title}\".",
                "/Interview/Assigned");

            TempData["SuccessMessage"] = "Đã gửi yêu cầu phỏng vấn thành công đến ứng viên!";
            return RedirectToAction("Candidates", "Jobs", new { id = jobId });
        }

        // API xem kết quả bài phỏng vấn của ứng viên để chấm điểm
        [HttpGet]
        [Authorize(Roles = "Recruiter,Admin")]
        public async Task<IActionResult> GetCandidateInterviewResult(int sessionId)
        {
            var session = await _context.InterviewSessions
                .Include(s => s.Job)
                .Include(s => s.Resume)
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId);

            if (session == null)
            {
                return Json(new { success = false, message = "Không tìm thấy phiên phỏng vấn." });
            }

            if (!CanRecruiterAccessInterviewSession(session))
            {
                return StatusCode(403, new { success = false, message = "Bạn không có quyền xem phiên phỏng vấn này." });
            }

            // Sắp xếp tin nhắn phỏng vấn
            var messages = session.Messages.OrderBy(m => m.CreatedAt).ToList();

            var resultData = new
            {
                sessionId = session.SessionID,
                candidateName = session.Resume?.FullName ?? "Ứng viên",
                overallScore = session.OverallScore,
                aiEvaluation = InterviewFocusHelper.ExtractTelemetry(session.AiEvaluation).CleanEvaluation,
                status = session.Status,
                messages = messages.Select(m => new
                {
                    messageId = m.MessageID,
                    role = m.Role,
                    content = m.Content,
                    score = m.Score,
                    feedback = m.Feedback,
                    choicesJson = m.ChoicesJson // Chứa câu hỏi liên kết đối với tin nhắn trả lời
                })
            };

            return Json(new { success = true, data = resultData });
        }

        // API chấm điểm nháp tự luận bằng AI dựa trên đáp án gợi ý
        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> GetAiFeedbackForAnswer(int messageId)
        {
            var aiQuota = await _aiQuotaService.CheckQuotaAsync(CurrentUserId, User);
            if (!aiQuota.Allowed)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, message = aiQuota.Message });
            }
            var candidateMsg = await _context.InterviewMessages
                .Include(m => m.Session)
                    .ThenInclude(s => s.Job)
                .FirstOrDefaultAsync(m => m.MessageID == messageId);
            if (candidateMsg == null || candidateMsg.Role != "candidate" || candidateMsg.Session == null)
            {
                return Json(new { success = false, message = "Không tìm thấy câu trả lời hợp lệ." });
            }

            if (!CanRecruiterAccessInterviewSession(candidateMsg.Session))
            {
                return StatusCode(403, new { success = false, message = "Bạn không có quyền chấm điểm câu trả lời này." });
            }

            // Tìm câu hỏi tương ứng (câu hỏi có nội dung khớp với ChoicesJson của câu trả lời)
            var questionMsg = await _context.InterviewMessages
                .FirstOrDefaultAsync(m => m.SessionID == candidateMsg.SessionID && m.Role == "interviewer" && m.Content == candidateMsg.ChoicesJson);

            string question = questionMsg != null ? questionMsg.Content : "Câu hỏi phỏng vấn";
            string expectedCriteria = questionMsg?.Feedback ?? "Không có tiêu chí cụ thể";

            string prompt = $@"Bạn là một nhà tuyển dụng và chuyên gia đánh giá phỏng vấn cực kỳ nghiêm khắc và chuyên nghiệp.
Nhiệm vụ của bạn là đánh giá câu trả lời tự luận của ứng viên dựa trên câu hỏi và tiêu chí đánh giá được cung cấp.

Hãy phân tích và chấm điểm thật chi tiết theo thang điểm 100 dựa trên các khía cạnh:
1. Độ chính xác và chiều sâu kiến thức chuyên môn (Technical Depth & Accuracy).
2. Sự mạch lạc, rõ ràng và cấu trúc câu trả lời (phương pháp STAR).
3. Tính thực tiễn, kinh nghiệm thực tế và giải pháp ứng viên đưa ra.

QUY TẮC CHẤM ĐIỂM NGHIÊM NGẶT:
- KHÔNG được chấm các điểm số trung bình mang tính an toàn (như luôn cho 80, 85) một cách rập khuôn cho mọi câu hỏi.
- Phải có sự phân hóa điểm số rõ ràng giữa các câu trả lời dựa trên chất lượng thực tế:
  + Nếu câu trả lời quá ngắn gọn, chung chung, thiếu ví dụ thực tế hoặc chỉ lý thuyết suông: Điểm số phải dưới 70 điểm.
  + Nếu câu trả lời ở mức khá, đúng trọng tâm nhưng chưa thực sự xuất sắc: Điểm số từ 70 - 80 điểm.
  + Chỉ cho điểm từ 85 - 100 điểm khi câu trả lời thực sự xuất sắc, đầy đủ ý, thể hiện tư duy sâu sắc và kinh nghiệm thực tiễn rõ ràng.
- Viết nhận xét chi tiết, chỉ ra điểm mạnh và điểm cần cải thiện của ứng viên theo cấu trúc STAR.

- Viết nhận xét chi tiết, chỉ ra điểm mạnh và điểm cần cải thiện của ứng viên theo cấu trúc STAR.

Yêu cầu bắt buộc trả về định dạng JSON (không chứa bất kỳ văn bản phụ nào ngoài JSON):
{{
  ""score"": 75,
  ""feedback"": ""Nhận xét chi tiết theo cấu trúc STAR...""
}}

Câu hỏi: ""{question}""
Tiêu chí đánh giá: ""{expectedCriteria}""
Câu trả lời của Ứng viên: ""{candidateMsg.Content}""";

            try
            {
                string aiFeedback = await _aiService.GenerateContent(prompt, responseJson: true);
                aiFeedback = CleanJson(aiFeedback);
                await LogAiUsage("interview_recruiter_eval", prompt, aiFeedback);

                using (JsonDocument doc = JsonDocument.Parse(aiFeedback))
                {
                    var root = doc.RootElement;
                    
                    // Xử lý an toàn phòng trường hợp AI vẫn trả về mảng hoặc chuỗi cho score
                    int score = 0;
                    var scoreProp = root.GetProperty("score");
                    if (scoreProp.ValueKind == JsonValueKind.Number)
                    {
                        score = scoreProp.GetInt32();
                    }
                    else if (scoreProp.ValueKind == JsonValueKind.Array && scoreProp.GetArrayLength() > 0)
                    {
                        var firstEl = scoreProp[0];
                        if (firstEl.ValueKind == JsonValueKind.Number) score = firstEl.GetInt32();
                        else if (firstEl.ValueKind == JsonValueKind.String) int.TryParse(firstEl.GetString(), out score);
                    }
                    else if (scoreProp.ValueKind == JsonValueKind.String)
                    {
                        int.TryParse(scoreProp.GetString(), out score);
                    }

                    string feedback = root.GetProperty("feedback").GetString() ?? string.Empty;

                    return Json(new { success = true, score = score, feedback = feedback });
                }
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi AI chấm điểm câu trả lời.", ex, "Interview.AiFeedback") });
            }
        }

        // Nhà tuyển dụng gửi điểm chấm và nhận xét cuối cùng
        [HttpPost]
        [Authorize(Roles = "Recruiter,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitRecruiterEvaluation(
            int sessionId, 
            Dictionary<int, int> scores, 
            Dictionary<int, string> feedbacks, 
            string overallEvaluation, 
            int overallScore)
        {
            var session = await _context.InterviewSessions
                .Include(s => s.Job)
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId);

            if (session == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy phiên phỏng vấn.";
                return RedirectToAction("Manage", "Jobs");
            }

            if (!CanRecruiterAccessInterviewSession(session))
            {
                return Forbid();
            }

            // Cập nhật điểm và nhận xét cho từng câu trả lời của ứng viên
            foreach (var msg in session.Messages.Where(m => m.Role == "candidate"))
            {
                if (scores.ContainsKey(msg.MessageID))
                {
                    msg.Score = scores[msg.MessageID];
                }
                if (feedbacks.ContainsKey(msg.MessageID))
                {
                    msg.Feedback = feedbacks[msg.MessageID];
                }
            }

            // Cập nhật điểm chung cuộc và nhận xét của Nhà tuyển dụng
            session.OverallScore = overallScore;
            session.AiEvaluation = overallEvaluation; // Lưu trữ nhận xét chính thức từ Nhà tuyển dụng tại đây
            session.CompletedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã lưu kết quả chấm điểm phỏng vấn thành công!";
            return RedirectToAction("Candidates", "Jobs", new { id = session.JobID });
        }

        private string CleanJson(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;
            input = input.Trim();
            if (input.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
            {
                input = input.Substring(7);
            }
            else if (input.StartsWith("```", StringComparison.OrdinalIgnoreCase))
            {
                input = input.Substring(3);
            }
            if (input.EndsWith("```"))
            {
                input = input.Substring(0, input.Length - 3);
            }
            return input.Trim();
        }

        private async Task LogAiUsage(string requestType, string inputText, string outputText)
        {
            try
            {
                int userId = CurrentUserId;
                var snap = LlmTelemetryContext.TakeLastUsage();
                var config = await _context.GeminiConfigs.FirstOrDefaultAsync(c => c.Id == 1);

                string provider;
                string? modelName;
                int promptTok;
                int compTok;
                int? latencyMs;
                decimal? estCost;
                bool isSuccess = true;
                string? errorMsg = null;

                if (snap != null)
                {
                    provider = snap.Provider;
                    modelName = snap.ModelName;
                    promptTok = snap.PromptTokens;
                    compTok = snap.CompletionTokens;
                    latencyMs = snap.LatencyMs > 0 ? snap.LatencyMs : null;
                    estCost = snap.EstimatedCostUsd;
                    isSuccess = snap.IsSuccess;
                    errorMsg = snap.ErrorMessage;
                }
                else
                {
                    provider = "Gemini";
                    modelName = null;
                    if (config != null && !string.IsNullOrEmpty(config.ModelName))
                    {
                        var sel = AiProviderCatalog.ParseModelSpec(config.ModelName, false);
                        provider = sel.Provider;
                        modelName = sel.ModelId;
                    }
                    promptTok = (inputText?.Length ?? 0) / 4;
                    compTok = (outputText?.Length ?? 0) / 4;
                    latencyMs = null;
                    estCost = LlmTelemetryContext.EstimateCostUsd(provider, modelName ?? string.Empty, promptTok, compTok);
                }

                int tokens = promptTok + compTok;
                var log = new AILog
                {
                    UserID = userId > 0 ? userId : (int?)null,
                    RequestType = requestType,
                    InputText = inputText ?? string.Empty,
                    OutputText = outputText ?? string.Empty,
                    UsedTokens = tokens,
                    ApiProvider = provider,
                    ModelName = modelName,
                    PromptTokens = promptTok,
                    CompletionTokens = compTok,
                    LatencyMs = latencyMs,
                    EstimatedCostUsd = estCost,
                    IsSuccess = isSuccess,
                    ErrorMessage = errorMsg,
                    CreatedAt = DateTime.Now
                };

                _context.AILogs.Add(log);
                if (config != null && tokens > 0)
                {
                    config.TotalTokensUsed += tokens;
                }
                await _context.SaveChangesAsync();
            }
            catch { }
        }

        private static string CleanAiQuestionContent(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string text = raw.Trim();
            text = System.Text.RegularExpressions.Regex.Replace(text, @"(?i)\b(SITUATION|SITTING|TASK|ACTION|RESULT)\s*:\s*", "");
            if (text.Contains("💡 Gợi ý trả lời"))
            {
                int hintIdx = text.IndexOf("💡 Gợi ý trả lời");
                text = text.Substring(0, hintIdx).Trim();
            }
            return text.Trim();
        }

        #endregion

        #region CHỨC NĂNG TRẮC NGHIỆM CHUYÊN MÔN (QUIZ ENGINE & FAILOVER)

        /// <summary>
        /// Chuẩn hóa tên kỹ năng để so sánh chính xác theo nhóm công nghệ tương đương
        /// Ngăn chặn lỗi so khớp chuỗi con naive (ví dụ "Java" vs "JavaScript", "C" vs "CSS", "Go" vs "MongoDB")
        /// </summary>
        private static string NormalizeSkillName(string skill)
        {
            if (string.IsNullOrWhiteSpace(skill)) return string.Empty;
            string s = skill.Trim().ToLowerInvariant();

            if (s == "c#" || s == "csharp" || s == "c-sharp") return "csharp";
            if (s == ".net" || s == "dotnet" || s == "asp.net" || s == "asp.net core" || s == "aspnet" || s == "aspnetcore") return "dotnet";
            if (s == "c++" || s == "cpp") return "cpp";
            if (s == "react" || s == "reactjs" || s == "react.js") return "react";
            if (s == "vue" || s == "vuejs" || s == "vue.js") return "vue";
            if (s == "angular" || s == "angularjs" || s == "angular.js") return "angular";
            if (s == "node" || s == "nodejs" || s == "node.js") return "nodejs";
            if (s == "js" || s == "javascript") return "javascript";
            if (s == "ts" || s == "typescript") return "typescript";
            if (s == "golang" || s == "go") return "golang";
            if (s == "postgres" || s == "postgresql") return "postgresql";
            if (s == "sql server" || s == "mssql") return "sqlserver";
            if (s == "mongo" || s == "mongodb") return "mongodb";
            if (s == "docker" || s == "container") return "docker";
            if (s == "k8s" || s == "kubernetes") return "kubernetes";
            if (s == "ci/cd" || s == "cicd") return "cicd";
            if (s == "clean architecture" || s == "clean-architecture") return "cleanarchitecture";
            if (s == "solid" || s == "solid principles") return "solid";
            if (s == "unit test" || s == "unittest" || s == "unit testing") return "unittest";

            return s;
        }

        /// <summary>
        /// So khớp an toàn giữa 2 kỹ năng: Không dùng Substring IndexOf thô sơ gây match nhầm
        /// </summary>
        private static bool IsSkillMatch(string s1, string s2)
        {
            if (string.IsNullOrWhiteSpace(s1) || string.IsNullOrWhiteSpace(s2)) return false;
            if (string.Equals(s1.Trim(), s2.Trim(), StringComparison.OrdinalIgnoreCase)) return true;

            string n1 = NormalizeSkillName(s1);
            string n2 = NormalizeSkillName(s2);
            return n1.Length > 0 && n2.Length > 0 && string.Equals(n1, n2, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// GIAI ĐOẠN 2: Chẩn đoán và phân loại kỹ năng giữa hồ sơ ứng viên (CV) và tin tuyển dụng (JD)
        /// Phân loại: Matched Skills và Gap Skills (kỹ năng JD yêu cầu nhưng chưa thấy đề cập trong CV)
        /// Không fake kỹ năng khi JD không tìm thấy từ khóa; loại bỏ so khớp chuỗi con gây nhầm lẫn
        /// </summary>
        private static SkillDiagnosticDto DiagnoseSkillGaps(List<string> cvSkills, string? jobInfo)
        {
            var diag = new SkillDiagnosticDto();
            var cleanCvSkills = cvSkills
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (string.IsNullOrWhiteSpace(jobInfo))
            {
                diag.TargetMode = "cv";
                diag.MatchedSkills = cleanCvSkills;
                diag.GapSkills = new List<string>();
                diag.Summary = $"Đề thi bám sát hồ sơ ứng viên với {cleanCvSkills.Count} kỹ năng chuyên môn cốt lõi.";
                return diag;
            }

            diag.TargetMode = "jd";

            // Danh mục từ khóa công nghệ mở rộng để phát hiện kỹ năng yêu cầu trong JD
            var techCatalog = new[]
            {
                "C#", ".NET", "ASP.NET", "ASP.NET Core", "Entity Framework", "SQL", "SQL Server", "MySQL", "PostgreSQL", "MongoDB",
                "React", "ReactJS", "Vue", "VueJS", "Angular", "JavaScript", "TypeScript", "NodeJS", "HTML", "CSS", "Bootstrap", "Tailwind",
                "Python", "Django", "FastAPI", "Java", "Spring Boot", "PHP", "Laravel", "Go", "Golang", "C++", "Rust",
                "Docker", "Kubernetes", "CI/CD", "Git", "GitHub", "GitLab", "RESTful API", "GraphQL", "Microservices",
                "Redis", "Kafka", "RabbitMQ", "AWS", "Azure", "GCP", "Linux", "OOP", "SOLID", "Clean Architecture", "Unit Test"
            };

            var jdSkills = new List<string>();
            foreach (var tech in techCatalog)
            {
                string pattern;
                if (tech == "C#") pattern = @"(?i)\b(C#|CSharp)\b";
                else if (tech == ".NET") pattern = @"(?i)\b(\.NET|DotNet)\b";
                else if (tech == "C++") pattern = @"(?i)\b(C\+\+|Cpp)\b";
                else if (tech == "Go") pattern = @"(?i)\b(Go|Golang)\b";
                else pattern = $@"(?i)\b{System.Text.RegularExpressions.Regex.Escape(tech)}\b";

                if (System.Text.RegularExpressions.Regex.IsMatch(jobInfo, pattern))
                {
                    jdSkills.Add(tech);
                }
            }

            // Tuyệt đối không lấy kỹ năng từ CV gán thành JD skills khi JD không có từ khóa trong catalog
            // Tránh việc banner báo cáo sai lệch rằng CV khớp với tin tuyển dụng
            if (jdSkills.Count == 0)
            {
                diag.MatchedSkills = new List<string>();
                diag.GapSkills = new List<string>();
                diag.Summary = "Tin tuyển dụng không chỉ định yêu cầu công nghệ cụ thể trong danh mục hệ thống; bài kiểm tra sẽ tập trung đánh giá năng lực nền tảng kỹ thuật và các kỹ năng cốt lõi theo hồ sơ ứng viên.";
                return diag;
            }

            var matched = new List<string>();
            var gaps = new List<string>();

            foreach (var jdSkill in jdSkills)
            {
                bool isFoundInCv = cleanCvSkills.Any(cs => IsSkillMatch(cs, jdSkill));

                if (isFoundInCv)
                {
                    matched.Add(jdSkill);
                }
                else
                {
                    gaps.Add(jdSkill);
                }
            }

            diag.MatchedSkills = matched.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            diag.GapSkills = gaps.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            if (diag.GapSkills.Count > 0)
            {
                diag.Summary = $"Phát hiện {diag.MatchedSkills.Count} kỹ năng khớp với CV và {diag.GapSkills.Count} kỹ năng yêu cầu trong JD chưa thấy đề cập trong hồ sơ (cần kiểm chứng năng lực).";
            }
            else
            {
                diag.Summary = $"Hồ sơ ứng viên có độ phủ tốt, khớp {diag.MatchedSkills.Count} kỹ năng yêu cầu từ vị trí tuyển dụng.";
            }

            return diag;
        }

        /// <summary>
        /// Sinh bộ câu hỏi trắc nghiệm kỹ thuật với kiến trúc Failover 3 tầng chuẩn Offline-first:
        /// Tầng 1: Local AI (Ollama JSON Mode) - Tự động ghi nhận đúng model thực tế
        /// Tầng 2: Cloud AI (Gemini Fallback) - Chỉ gọi khi enableCloudFallback = true và đã ẩn danh hóa PII
        /// Tầng 3: Ngân hàng đề kỹ thuật Offline chuẩn (25+ câu đa ngành, xáo trộn ngẫu nhiên Random.Shared)
        /// </summary>
        /// <summary>
        /// Sinh đề Trắc nghiệm (Bộ 2) đồng bộ theo /Admin/GeminiConfig:
        /// - Khi Admin chọn Local Ollama: gọi Ollama trước -> lỗi + bật Dự phòng thì tự qua Groq API.
        /// - Khi Admin chọn Cloud API: ẩn danh PII và gọi thẳng Cloud API đó (không ping Ollama).
        /// - Nếu AI lỗi hoặc sinh thiếu câu: tự động chuyển sang Ngân hàng đề tĩnh (Offline Technical Template) kèm lý do cảnh báo để ứng viên vẫn làm bài bình thường.
        /// </summary>
        private async Task<(List<QuizQuestionDto> questions, string provider, string? fallbackWarning)> GenerateQuizQuestionsWithFailoverAsync(
            string cvSummary, int count, string? jobInfo, bool isPro = false, bool enableCloudFallback = true, SkillDiagnosticDto? diagnostic = null)
        {
            string? aiFailureReason = null;
            string quizSystemPrompt = "You are a Senior Tech Lead and Technical Interviewer. You must generate high-quality technical multiple-choice questions with clear explanations. Output ONLY valid JSON array without any markdown formatting or commentary.";

            try
            {
                var activeSel = await _aiService.GetActiveModelSelectionAsync(isPro);

                // Nếu Admin đang chọn Cloud API thì rút gọn & ẩn danh CV/JD ngay trước khi ghép prompt
                string promptCv = activeSel.Provider == AiProviderCatalog.Ollama ? cvSummary : MinimizeCvAndJobContext(cvSummary);
                string? promptJob = (activeSel.Provider == AiProviderCatalog.Ollama || string.IsNullOrEmpty(jobInfo))
                    ? jobInfo
                    : MinimizeCvAndJobContext(jobInfo);

                string prompt = BuildQuizPrompt(promptCv, count, promptJob, diagnostic);

                var aiRes = await _aiService.GenerateContentWithMetadataAsync(
                    prompt: prompt,
                    isPro: isPro,
                    systemInstruction: quizSystemPrompt,
                    temperature: 0.2,
                    responseJson: true,
                    allowCloudFallbackOverride: enableCloudFallback);

                if (!aiRes.IsError && !string.IsNullOrWhiteSpace(aiRes.Content))
                {
                    string cleanedJson = CleanJson(aiRes.Content);
                    var parsedQuestions = ParseAndValidateQuizJson(cleanedJson, count);
                    if (parsedQuestions != null && parsedQuestions.Count >= count)
                    {
                        await LogAiUsage("interview_quiz", prompt, cleanedJson);
                        string providerLabel = string.IsNullOrWhiteSpace(aiRes.ProviderLabel) ? "AI Gateway" : aiRes.ProviderLabel;
                        return (parsedQuestions.Take(count).ToList(), providerLabel, null);
                    }

                    aiFailureReason = $"Phản hồi từ {aiRes.ProviderLabel} chưa đủ {count} câu trắc nghiệm đúng cấu trúc JSON.";
                }
                else
                {
                    aiFailureReason = string.IsNullOrWhiteSpace(aiRes.Content)
                        ? "Dịch vụ AI không phản hồi khi tạo đề trắc nghiệm."
                        : aiRes.Content;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[QuizEngine] AI Gateway sinh đề trắc nghiệm lỗi: {ex.Message}. Chuyển sang Offline Template.");
                aiFailureReason = ex.Message;
            }

            // Tầng dự phòng cho Bộ 2: Ưu tiên Ngân hàng 300 câu Trắc nghiệm IT chuẩn (trộn đáp án Fisher-Yates); chỉ rơi về 25 câu mẫu nếu kho rỗng
            if (_questionBankService.McqPoolCount > 0)
            {
                var bankQuestions = _questionBankService.SelectQuizQuestions(count, $"{cvSummary} {jobInfo}", out _);
                if (bankQuestions.Count > 0)
                {
                    string warningMsg = $"Hệ thống AI sinh đề đang tạm gián đoạn ({aiFailureReason}). Đã tự động lấy {bankQuestions.Count} câu từ Ngân hàng đề Trắc nghiệm IT chuẩn (300 câu) để bạn làm bài.";
                    return (bankQuestions, "IT MCQ Bank (300 câu)", warningMsg);
                }
            }

            var offlineQuestions = GetOfflineTechnicalQuizTemplates(count, cvSummary, jobInfo, diagnostic);
            string warningMessage = $"Hệ thống AI sinh đề đang tạm gián đoạn ({aiFailureReason}). Đã tự động chuyển sang Ngân hàng đề trắc nghiệm chuẩn để bạn tiếp tục làm bài.";
            return (offlineQuestions, "Offline Technical Template", warningMessage);
        }

        /// <summary>
        /// Lớp phòng vệ làm sạch dữ liệu tăng cường (Enhanced Data Sanitization / Defense-in-depth):
        /// Khử triệt để email, số điện thoại, URL, tiền tố tên, tên công ty/tập đoàn, tên trường/học viện, họ tên người, danh xưng nhân sự, địa chỉ và mức lương.
        /// Bảo mật cốt lõi kết hợp chặt chẽ với cơ chế Privacy by Design ở tầng trích xuất ngữ cảnh.
        /// </summary>
        private static string MinimizeCvAndJobContext(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";

            string sanitized = text;

            // 1. Loại bỏ địa chỉ Email
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}", "[EMAIL_REDACTED]");

            // 2. Loại bỏ Số điện thoại (Việt Nam & Quốc tế)
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"(?:\+?\d{1,3}[-.\s]?)?\(?\d{3}\)?[-.\s]?\d{3}[-.\s]?\d{4}", "[PHONE_REDACTED]");

            // 3. Loại bỏ URLs / Links
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"https?:\/\/[^\s]+|(?:www\.)?[a-zA-Z0-9.-]+\.(?:com|org|vn|edu|io|net|github\.io)(?:/[^\s]*)?", "[URL_REDACTED]");

            // 4. Loại bỏ Tiền tố họ tên & Họ tên ứng viên
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"(?i)(?:Họ và tên|Họ tên|Ứng viên|Candidate Name|Full Name)\s*:\s*[^\.\,\;\n]+", "");

            // 5. Loại bỏ Tên công ty / Doanh nghiệp / Tập đoàn (Cả tiền tố và hậu tố pháp nhân, hoặc mẫu tại/at [Công ty])
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"(?i)\b(?:Công ty(?:\s+(?:TNHH|Cổ phần|CP|MTV|Liên doanh))?|Tập đoàn|Doanh nghiệp|Company|Corporation|Corp|JSC|Ltd|Inc)\s+([A-ZÀ-Ỹ0-9][\w&.\-']*(?:\s+[A-ZÀ-Ỹ0-9][\w&.\-']*)*)", "[COMPANY_REDACTED]");
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"\b[A-ZÀ-Ỹ][\w&.\-']*(?:\s+[A-ZÀ-Ỹ][\w&.\-']*)*\s+(?:JSC|Corp|Corporation|Inc|Co\.,?\s*Ltd|TNHH|CP)\b", "[COMPANY_REDACTED]");
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"(?i)\b(?:tại|at)\s+(?:công ty\s+)?([A-ZÀ-Ỹ][\w&.\-']*(?:\s+[A-ZÀ-Ỹ][\w&.\-']*)*)", "[COMPANY_REDACTED]");

            // 6. Loại bỏ Tên trường đại học / Học viện / Cơ sở giáo dục
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"(?i)\b(?:Trường đại học|Đại học|Học viện|Cao đẳng|University|College|Academy)\s+([A-ZÀ-Ỹ0-9][\w&.\-']*(?:\s+[A-ZÀ-Ỹ0-9][\w&.\-']*)*)", "[ORG_REDACTED]");

            // 7. Loại bỏ Danh xưng & Tên người liên hệ / Nhân sự (HR, Recruiter, Mr/Ms...)
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"(?i)\b(?:Mr\.|Ms\.|Mrs\.|Anh|Chị|Ông|Bà|HR|Recruiter|Interviewer|Liên hệ|Contact(?:\s+person)?)\s*[:\s]+([A-ZÀ-Ỹ][a-zà-ỹ]+(?:\s+[A-ZÀ-Ỹ][a-zà-ỹ]+)*)", "[NAME_REDACTED]");

            // 8. Loại bỏ Họ tên người Việt phổ biến (2-4 từ viết hoa bắt đầu bằng các họ lớn)
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"\b(?:Nguyễn|Trần|Lê|Phạm|Hoàng|Huỳnh|Phan|Vũ|Võ|Đặng|Bùi|Đỗ|Hồ|Ngô|Dương|Lý|Đinh|Đoàn|Mai|Trịnh|Đào|Cao)\s+[A-ZÀ-Ỹ][a-zà-ỹ]+(?:\s+[A-ZÀ-Ỹ][a-zà-ỹ]+){1,2}\b", "[NAME_REDACTED]");

            // 9. Loại bỏ Địa chỉ, Địa điểm, Tòa nhà làm việc
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"(?i)\b(?:Địa chỉ|Address|Địa điểm|Location|Văn phòng|Office|Tòa nhà|Building|Tầng|Lầu)\s*:\s*[^\.\,\;\n]+", "[LOCATION_REDACTED]");

            // 10. Loại bỏ Mức lương, Thu nhập
            sanitized = System.Text.RegularExpressions.Regex.Replace(sanitized, @"(?i)\b(?:Mức lương|Lương|Salary|Thu nhập|Income)\s*:\s*[^\.\,\;\n]+", "[SALARY_REDACTED]");

            return sanitized.Trim();
        }

        /// <summary>
        /// Xây dựng prompt sinh đề trắc nghiệm chuyên môn kỹ thuật (Hỗ trợ chẩn đoán trọng tâm theo JD)
        /// </summary>
        private static string BuildQuizPrompt(string cvSummary, int count, string? jobInfo, SkillDiagnosticDto? diagnostic = null)
        {
            string jobContext = string.IsNullOrWhiteSpace(jobInfo) ? "" : $"\nVỊ TRÍ VÀ YÊU CẦU CÔNG VIỆC TUYỂN DỤNG:\n{jobInfo}";

            string diagnosticGuidance = "";
            if (diagnostic != null && diagnostic.TargetMode == "jd")
            {
                if (diagnostic.GapSkills.Count > 0)
                {
                    diagnosticGuidance = $@"
ĐẶC BIỆT - PHÂN BỔ TRỌNG TÂM THEO JD (CHẨN ĐOÁN LỖ HỔNG KỸ NĂNG):
- Vị trí yêu cầu các kỹ năng sau nhưng CHƯA THẤY ĐỀ CẬP trong CV ứng viên: {string.Join(", ", diagnostic.GapSkills)}. Hãy dành ít nhất 50% đến 60% số câu hỏi để kiểm tra năng lực thực tế về các kỹ năng này!
- Các câu hỏi còn lại dành cho kỹ năng cốt lõi đã có trong hồ sơ: {string.Join(", ", diagnostic.MatchedSkills)}.
";
                }
                else if (diagnostic.MatchedSkills.Count > 0)
                {
                    diagnosticGuidance = $@"
ĐẶC BIỆT - PHÂN BỔ TRỌNG TÂM THEO JD:
- Ứng viên có kỹ năng khớp tốt với JD: {string.Join(", ", diagnostic.MatchedSkills)}. Hãy tập trung câu hỏi đào sâu về các kỹ năng này!
";
                }
            }

            return $@"Bạn là Tech Lead và Chuyên gia phỏng vấn kỹ thuật cấp cao. Dựa trên hồ sơ ứng viên và yêu cầu công việc dưới đây, hãy sinh ra đúng {count} câu hỏi trắc nghiệm chuyên môn kỹ thuật thực tế để kiểm tra năng lực lập trình, giải thuật, tối ưu hóa và kiến trúc phần mềm.
{diagnosticGuidance}
QUY TẮC CỐT LÕI:
1. Câu hỏi là bài kiểm tra kiến thức chuyên môn kỹ thuật thực tế (Ví dụ: vòng đời component trong React/Vue, tối ưu hóa truy vấn SQL, Dependency Injection trong .NET, xử lý bất đồng bộ async/await, nguyên lý SOLID, RESTful API, bảo mật JWT/CORS,... bám sát kỹ năng của ứng viên/công việc).
2. Tuyệt đối KHÔNG hỏi về thông tin tiểu sử cá nhân (KHÔNG hỏi 'Ứng viên từng học trường nào?', 'Ứng viên có bao nhiêu năm kinh nghiệm?', 'Ứng viên tên gì?').
3. Mỗi câu hỏi BẮT BUỘC có 5 thuộc tính:
   - ""question"": Câu hỏi kỹ thuật rõ ràng, đi thẳng vào bản chất vấn đề.
   - ""options"": Mảng ĐÚNG 4 chuỗi đáp án có tiền tố 'A. ', 'B. ', 'C. ', 'D. '.
   - ""correctAnswer"": Đúng 1 chữ cái in hoa ('A', 'B', 'C' hoặc 'D').
   - ""explanation"": Giải thích chi tiết và chính xác tại sao đáp án đó đúng, chỉ ra lỗi sai của các lựa chọn còn lại.
   - ""topic"": Tên chủ đề/công nghệ trọng tâm (Ví dụ: 'C# Concurrency', 'React State', 'SQL Optimization', 'OOP Design').

YÊU CẦU ĐẶC BIỆT: BẮT BUỘC sinh đúng và đủ {count} câu hỏi kỹ thuật khác nhau, sắp xếp thành một MẢNG JSON gồm đúng {count} phần tử:
[
  {{
    ""question"": ""Trong C#, từ khóa async/await hoạt động như thế nào khi gặp tác vụ I/O bound chưa hoàn thành?"",
    ""options"": [
      ""A. Tạo thêm Thread mới từ hệ điều hành để chạy song song"",
      ""B. Giải phóng Thread hiện tại về ThreadPool trong khi chờ I/O hoàn tất"",
      ""C. Khóa cứng tiến trình cho đến khi nhận được dữ liệu"",
      ""D. Chuyển đổi toàn bộ phương thức sang chạy trên Background Worker độc lập""
    ],
    ""correctAnswer"": ""B"",
    ""explanation"": ""Từ khóa await cho phép giải phóng thread đang xử lý về ThreadPool để phục vụ các yêu cầu khác trong thời gian chờ I/O hoàn thành mà không gây lãng phí tài nguyên block thread."",
    ""topic"": ""C# Concurrency""
  }}
]

THÔNG TIN ỨNG VIÊN:
{cvSummary}{jobContext}";
        }

        /// <summary>
        /// Bóc tách và kiểm tra tính hợp lệ nghiêm ngặt của JSON trả về từ AI:
        /// 1. Kiểm tra đủ 4 lựa chọn không trùng lặp nội dung.
        /// 2. Chuẩn hóa nhãn A, B, C, D theo đúng thứ tự.
        /// 3. correctAnswer BẮT BUỘC phải nằm trong ['A', 'B', 'C', 'D']. Nếu không hợp lệ -> REJECT câu hỏi (TUYỆT ĐỐI KHÔNG tự gán thành 'A').
        /// 4. Chỉ chấp nhận kết quả nếu đủ số lượng requiredCount.
        /// </summary>
        private static List<QuizQuestionDto>? ParseAndValidateQuizJson(string rawJson, int requiredCount)
        {
            if (string.IsNullOrWhiteSpace(rawJson)) return null;

            string cleaned = rawJson.Trim();
            if (cleaned.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(7);
            }
            else if (cleaned.StartsWith("```"))
            {
                cleaned = cleaned.Substring(3);
            }
            if (cleaned.EndsWith("```"))
            {
                cleaned = cleaned.Substring(0, cleaned.Length - 3);
            }
            cleaned = cleaned.Trim();

            try
            {
                using var doc = JsonDocument.Parse(cleaned);
                var root = doc.RootElement;
                var elementList = new List<JsonElement>();

                if (root.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in root.EnumerateArray())
                    {
                        elementList.Add(el);
                    }
                }
                else if (root.ValueKind == JsonValueKind.Object)
                {
                    // Trường hợp 1: Object chứa property mảng (ví dụ: { "questions": [...] })
                    bool foundArray = false;
                    foreach (var prop in root.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var el in prop.Value.EnumerateArray())
                            {
                                elementList.Add(el);
                            }
                            foundArray = true;
                            break;
                        }
                    }

                    // Trường hợp 2: Chính root là 1 câu hỏi (chứa property "question")
                    if (!foundArray)
                    {
                        bool isDirectQuestion = false;
                        foreach (var prop in root.EnumerateObject())
                        {
                            if (prop.Name.Equals("question", StringComparison.OrdinalIgnoreCase))
                            {
                                isDirectQuestion = true;
                                break;
                            }
                        }

                        if (isDirectQuestion)
                        {
                            elementList.Add(root);
                        }
                        else
                        {
                            // Trường hợp 3: Object chứa các sub-object (ví dụ: { "q1": {...}, "q2": {...} })
                            foreach (var prop in root.EnumerateObject())
                            {
                                if (prop.Value.ValueKind == JsonValueKind.Object)
                                {
                                    foreach (var sub in prop.Value.EnumerateObject())
                                    {
                                        if (sub.Name.Equals("question", StringComparison.OrdinalIgnoreCase))
                                        {
                                            elementList.Add(prop.Value);
                                            break;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }

                if (!elementList.Any()) return null;

                var result = new List<QuizQuestionDto>();
                var validAnswerLabels = new HashSet<string> { "A", "B", "C", "D" };
                string[] prefixLetters = { "A.", "B.", "C.", "D." };

                foreach (var el in elementList)
                {
                    if (el.ValueKind != JsonValueKind.Object) continue;

                    string question = "";
                    var rawOptionsList = new List<string>();
                    string correctAnswer = "";
                    string explanation = "";
                    string topic = "Kiến thức chuyên môn";

                    foreach (var prop in el.EnumerateObject())
                    {
                        string pName = prop.Name.ToLower();
                        if (pName == "question")
                        {
                            question = prop.Value.GetString() ?? "";
                        }
                        else if (pName == "options" && prop.Value.ValueKind == JsonValueKind.Array)
                        {
                            rawOptionsList = prop.Value.EnumerateArray()
                                .Select(o => o.GetString() ?? "")
                                .Where(s => !string.IsNullOrWhiteSpace(s))
                                .ToList();
                        }
                        else if (pName == "correctanswer" || pName == "correct_answer" || pName == "answer")
                        {
                            correctAnswer = (prop.Value.GetString() ?? "").Trim().ToUpper();
                        }
                        else if (pName == "explanation" || pName == "rationale" || pName == "detail")
                        {
                            explanation = prop.Value.GetString() ?? "";
                        }
                        else if (pName == "topic" || pName == "skill" || pName == "category")
                        {
                            topic = prop.Value.GetString() ?? topic;
                        }
                    }

                    // 1. Kiểm tra tính hợp lệ của câu hỏi
                    if (string.IsNullOrWhiteSpace(question) || question.Trim().Length < 10)
                    {
                        continue; // Bỏ qua câu hỏi rỗng hoặc quá ngắn
                    }

                    // 2. Kiểm tra số lượng lựa chọn (phải có ít nhất 4 lựa chọn)
                    if (rawOptionsList.Count < 4)
                    {
                        continue; // Bỏ qua câu hỏi không đủ 4 lựa chọn
                    }

                    // 3. Chuẩn hóa nhãn và nội dung các lựa chọn (Đảm bảo nhãn và correctAnswer khớp 100%)
                    var labeledOptions = new Dictionary<string, string>(); // Key: "A", "B", "C", "D" -> Value: nội dung thuần
                    var unlabelledOptions = new List<string>();

                    for (int i = 0; i < 4; i++)
                    {
                        string opt = rawOptionsList[i].Trim();
                        // Kiểm tra xem chuỗi có chứa nhãn tiền tố A, B, C hoặc D hay không
                        var matchPrefix = System.Text.RegularExpressions.Regex.Match(
                            opt, @"^(?:Option\s*)?([A-D])\s*[\.\:\-\)]\s*(.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                        if (matchPrefix.Success)
                        {
                            string label = matchPrefix.Groups[1].Value.ToUpper();
                            string content = matchPrefix.Groups[2].Value.Trim();
                            if (string.IsNullOrWhiteSpace(content)) content = opt;

                            if (!labeledOptions.ContainsKey(label))
                            {
                                labeledOptions[label] = content;
                            }
                            else
                            {
                                // Trùng lặp nhãn (ví dụ có 2 đáp án cùng mang nhãn A) -> REJECT câu hỏi vì dữ liệu AI bị lỗi
                                labeledOptions = null;
                                break;
                            }
                        }
                        else
                        {
                            unlabelledOptions.Add(opt);
                        }
                    }

                    if (labeledOptions == null) continue; // Bỏ qua câu hỏi có nhãn trùng lặp

                    var normalizedOptions = new List<string>();
                    var cleanedOptionsContent = new List<string>();

                    if (labeledOptions.Count == 4)
                    {
                        // Trường hợp AI đã gắn đủ 4 nhãn A, B, C, D (dù thứ tự trong mảng có thể bị lộn xộn):
                        // Ta sắp xếp lại chuẩn theo thứ tự A, B, C, D để khớp chính xác 100% với correctAnswer
                        foreach (var lbl in new[] { "A", "B", "C", "D" })
                        {
                            string cText = labeledOptions[lbl];
                            cleanedOptionsContent.Add(cText);
                            normalizedOptions.Add($"{lbl}. {cText}");
                        }
                    }
                    else if (unlabelledOptions.Count == 4)
                    {
                        // Trường hợp 4 lựa chọn đều là văn bản thuần không có tiền tố: gán A, B, C, D theo thứ tự
                        for (int i = 0; i < 4; i++)
                        {
                            string cText = unlabelledOptions[i];
                            cleanedOptionsContent.Add(cText);
                            normalizedOptions.Add($"{prefixLetters[i]} {cText}");
                        }
                    }
                    else
                    {
                        // Trường hợp lai tạp (vừa có nhãn vừa không, hoặc chỉ có 1-2 nhãn) -> Dữ liệu không tin cậy, REJECT!
                        continue;
                    }

                    // Kiểm tra xem 4 phương án có bị trùng lặp nội dung hay không
                    if (cleanedOptionsContent.Distinct(StringComparer.OrdinalIgnoreCase).Count() < 4)
                    {
                        continue; // BỎ QUA câu hỏi nếu các lựa chọn trùng nội dung
                    }

                    // 4. Validate correctAnswer: Phải là 1 ký tự thuộc A, B, C, D
                    string parsedCorrectAnswer = "";
                    var matchAnswer = System.Text.RegularExpressions.Regex.Match(correctAnswer, @"^[A-D]\b|[A-D]");
                    if (matchAnswer.Success && validAnswerLabels.Contains(matchAnswer.Value))
                    {
                        parsedCorrectAnswer = matchAnswer.Value;
                    }

                    // NGUYÊN TẮC BẮT BUỘC: Nếu đáp án không thuộc A–D, TUYỆT ĐỐI KHÔNG gán thành "A", BỎ QUA câu hỏi này!
                    if (string.IsNullOrEmpty(parsedCorrectAnswer) || !validAnswerLabels.Contains(parsedCorrectAnswer))
                    {
                        continue;
                    }

                    // 5. Kiểm tra tính nhất quán nhãn chéo giữa correctAnswer và explanation (Cross-Consistency Check)
                    // Nếu trong lời giải thích (explanation) AI trực tiếp tuyên bố nhãn đáp án đúng nhưng lại mâu thuẫn với correctAnswer -> REJECT câu hỏi!
                    if (!string.IsNullOrWhiteSpace(explanation))
                    {
                        var expMatch = System.Text.RegularExpressions.Regex.Match(
                            explanation, @"(?i)(?:Đáp án|Phương án|Lựa chọn|Option|Correct answer|Answer)\s*(?:đúng|chính xác|là|is)?\s*[:\s]*([A-D])\b");

                        if (expMatch.Success)
                        {
                            string expAnswerLabel = expMatch.Groups[1].Value.ToUpper();
                            if (expAnswerLabel != parsedCorrectAnswer)
                            {
                                // Phát hiện mâu thuẫn trực tiếp giữa lời giải và đáp án -> REJECT câu hỏi
                                continue;
                            }
                        }
                    }

                    result.Add(new QuizQuestionDto
                    {
                        Question = question.Trim(),
                        Options = normalizedOptions,
                        CorrectAnswer = parsedCorrectAnswer,
                        Explanation = !string.IsNullOrWhiteSpace(explanation) ? explanation.Trim() : "Đáp án đúng theo chuẩn kỹ thuật chuyên ngành.",
                        Topic = !string.IsNullOrWhiteSpace(topic) ? topic.Trim() : "Kiến thức chuyên môn"
                    });
                }

                // Chỉ trả về kết quả nếu danh sách câu hỏi hợp lệ đạt đủ số lượng yêu cầu
                return result.Count >= requiredCount ? result : null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[QuizEngine] Lỗi phân tích cú pháp JSON câu hỏi: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Ngân hàng câu hỏi kỹ thuật Offline chuẩn (Offline Technical Quiz Bank)
        /// Gồm 25 câu hỏi chất lượng cao đa dạng các chủ đề: .NET, React, Vue, SQL, SOLID, Web Security, API, Docker.
        /// Áp dụng Random.Shared để xáo trộn ngẫu nhiên, bảo đảm đề 5 hoặc 10 câu không bị lặp nhóm đầu tiên.
        /// </summary>
        private static List<QuizQuestionDto> GetOfflineTechnicalQuizTemplates(int count, string cvSummary, string? jobInfo, SkillDiagnosticDto? diagnostic = null)
        {
            var bank = new List<QuizQuestionDto>
            {
                new QuizQuestionDto
                {
                    Question = "Trong ASP.NET Core, cơ chế Dependency Injection (DI) mặc định có bao nhiêu loại Service Lifetimes?",
                    Options = new List<string> {
                        "A. 2 loại: Singleton và Transient",
                        "B. 3 loại: Transient, Scoped và Singleton",
                        "C. 4 loại: Transient, Scoped, Singleton và Static",
                        "D. 1 loại: Chỉ có Scoped"
                    },
                    CorrectAnswer = "B",
                    Explanation = "ASP.NET Core hỗ trợ 3 vòng đời DI: Transient (tạo mới mỗi lần gọi), Scoped (tạo một lần cho mỗi HTTP request), và Singleton (tạo một lần duy nhất trong toàn bộ vòng đời ứng dụng).",
                    Topic = "ASP.NET Core Architecture"
                },
                new QuizQuestionDto
                {
                    Question = "Trong Middleware Pipeline của ASP.NET Core, thứ tự đăng ký nào sau đây là chuẩn xác để xử lý xác thực và phân quyền?",
                    Options = new List<string> {
                        "A. UseAuthorization() trước UseAuthentication()",
                        "B. UseRouting() -> UseAuthentication() -> UseAuthorization() -> UseEndpoints()",
                        "C. UseEndpoints() -> UseAuthentication() -> UseAuthorization()",
                        "D. UseAuthorization() -> UseRouting() -> UseAuthentication()"
                    },
                    CorrectAnswer = "B",
                    Explanation = "Thứ tự pipeline bắt buộc: UseRouting() định tuyến URL, tiếp đến UseAuthentication() nhận diện danh tính người dùng, sau đó UseAuthorization() kiểm tra quyền truy cập, và cuối cùng UseEndpoints() thực thi endpoint.",
                    Topic = "ASP.NET Core Middleware"
                },
                new QuizQuestionDto
                {
                    Question = "Trong C#, từ khóa async/await mang lại lợi ích cốt lõi nào khi xử lý các tác vụ I/O bound?",
                    Options = new List<string> {
                        "A. Tăng tốc độ xung nhịp CPU của máy chủ",
                        "B. Giải phóng Thread hiện tại về ThreadPool trong khi chờ I/O hoàn tất để phục vụ request khác",
                        "C. Tạo thêm tiến trình (Process) độc lập mới từ hệ điều hành",
                        "D. Ép buộc mọi tác vụ phải chạy tuần tự không song song"
                    },
                    CorrectAnswer = "B",
                    Explanation = "Từ khóa await giải phóng thread đang xử lý về ThreadPool trong thời gian chờ I/O (database, file, network) hoàn thành, giúp hệ thống tăng tối đa thông lượng xử lý đồng thời (scalability) mà không tốn tài nguyên block thread.",
                    Topic = "C# Concurrency"
                },
                new QuizQuestionDto
                {
                    Question = "Trong C#, giao diện IDisposable và khối lệnh 'using' được thiết kế nhằm mục đích gì?",
                    Options = new List<string> {
                        "A. Tăng tốc độ vòng lặp foreach",
                        "B. Giải phóng kịp thời các tài nguyên không được quản lý (Unmanaged Resources) như file handles, db connections",
                        "C. Ép Garbage Collector thu hồi bộ nhớ Managed Heap ngay lập tức",
                        "D. Chuyển đổi đối tượng sang định dạng JSON"
                    },
                    CorrectAnswer = "B",
                    Explanation = "Khối lệnh using đảm bảo phương thức Dispose() của IDisposable luôn được gọi (kể cả khi xảy ra Exception) để giải phóng kịp thời các unmanaged resources quý giá như database connection, socket, file stream.",
                    Topic = "C# Memory Management"
                },
                new QuizQuestionDto
                {
                    Question = "Trong Entity Framework Core, phương thức nào được sử dụng để tối ưu hóa hiệu năng truy vấn chỉ đọc (Read-only)?",
                    Options = new List<string> {
                        "A. .AsNoTracking()",
                        "B. .Include()",
                        "C. .ToReadonlyList()",
                        "D. .ExecuteDelete()"
                    },
                    CorrectAnswer = "A",
                    Explanation = ".AsNoTracking() chỉ định EF Core không theo dõi thay đổi (Change Tracking) trên các thực thể trả về, giúp giảm đáng kể bộ nhớ và thời gian xử lý khi chỉ cần đọc dữ liệu hiển thị.",
                    Topic = "Entity Framework Core"
                },
                new QuizQuestionDto
                {
                    Question = "Trong Entity Framework Core, phương thức nào được sử dụng để tải dữ liệu liên quan (Eager Loading)?",
                    Options = new List<string> {
                        "A. .Join()",
                        "B. .Include()",
                        "C. .Attach()",
                        "D. .Where()"
                    },
                    CorrectAnswer = "B",
                    Explanation = "Phương thức .Include() kết hợp với .ThenInclude() trong EF Core cho phép nạp sớm (Eager Loading) các bảng quan hệ liên quan trong cùng một câu lệnh SQL query, tránh vấn đề N+1 query.",
                    Topic = "Entity Framework Core"
                },
                new QuizQuestionDto
                {
                    Question = "Trong React, Hook nào được sử dụng để tối ưu hóa hiệu năng bằng cách ghi nhớ (memoize) giá trị tính toán tốn kém?",
                    Options = new List<string> {
                        "A. useCallback",
                        "B. useMemo",
                        "C. useRef",
                        "D. useEffect"
                    },
                    CorrectAnswer = "B",
                    Explanation = "useMemo ghi nhớ giá trị trả về của một hàm tính toán và chỉ tính lại khi dependencies thay đổi. Trong khi đó useCallback ghi nhớ định nghĩa hàm (function instance).",
                    Topic = "React Hooks & Performance"
                },
                new QuizQuestionDto
                {
                    Question = "Trong React, Virtual DOM hoạt động theo cơ chế nào để cập nhật giao diện người dùng?",
                    Options = new List<string> {
                        "A. Xóa toàn bộ Real DOM và vẽ lại từ đầu mỗi khi state thay đổi",
                        "B. So sánh cây Virtual DOM mới với cây cũ (Diffing Algorithm) và chỉ áp dụng những thay đổi tối thiểu lên Real DOM (Reconciliation)",
                        "C. Gửi yêu cầu cập nhật trực tiếp lên GPU máy khách",
                        "D. Thay thế hoàn toàn HTML bằng ảnh Canvas"
                    },
                    CorrectAnswer = "B",
                    Explanation = "React tạo cây Virtual DOM trong bộ nhớ. Khi state thay đổi, thuật toán Diffing so sánh sự khác biệt và chỉ cập nhật những phần tử thực sự thay đổi vào Real DOM (Reconciliation), giúp tối ưu hiệu năng render.",
                    Topic = "React Core Architecture"
                },
                new QuizQuestionDto
                {
                    Question = "Trong Vue.js 3 Composition API, sự khác biệt cốt lõi giữa 'ref()' và 'reactive()' là gì?",
                    Options = new List<string> {
                        "A. 'ref()' chỉ dùng cho Object, 'reactive()' chỉ dùng cho số",
                        "B. 'ref()' có thể nhận cả kiểu nguyên thủy lẫn Object và truy cập qua '.value', trong khi 'reactive()' chỉ nhận Object/Array",
                        "C. 'ref()' không hỗ trợ tính phản ứng (reactivity)",
                        "D. 'reactive()' không thể sử dụng trong hàm setup()"
                    },
                    CorrectAnswer = "B",
                    Explanation = "ref() có thể bọc bất kỳ kiểu dữ liệu nào (primitive hoặc object) và yêu cầu truy cập thông qua thuộc tính .value trong JavaScript. reactive() chỉ dùng cho đối tượng (Object, Array, Map, Set) và không cần .value.",
                    Topic = "Vue.js Reactivity"
                },
                new QuizQuestionDto
                {
                    Question = "Trong Vue.js, sự khác biệt giữa chỉ thị 'v-if' và 'v-show' là gì?",
                    Options = new List<string> {
                        "A. 'v-if' ẩn bằng CSS display:none, 'v-show' xóa phần tử khỏi DOM",
                        "B. 'v-if' thực sự tạo hoặc hủy phần tử trong DOM, 'v-show' luôn render phần tử và chỉ chuyển đổi CSS display:none",
                        "C. 'v-show' không hỗ trợ trên thẻ div",
                        "D. Cả hai hoạt động giống hệt nhau không có khác biệt"
                    },
                    CorrectAnswer = "B",
                    Explanation = "'v-if' có chi phí chuyển đổi (toggle cost) cao hơn vì trực tiếp gỡ/thêm node trong DOM. 'v-show' có chi phí khởi tạo ban đầu cao hơn nhưng chuyển đổi rất nhanh nhờ thuộc tính CSS display.",
                    Topic = "Vue.js Directives"
                },
                new QuizQuestionDto
                {
                    Question = "Chỉ mục (Index) kiểu Clustered Index trong SQL Server có đặc điểm nào sau đây?",
                    Options = new List<string> {
                        "A. Một bảng có thể có nhiều Clustered Index",
                        "B. Dữ liệu vật lý của bảng được sắp xếp trực tiếp theo thứ tự của Clustered Index",
                        "C. Clustered Index luôn chiếm nhiều dung lượng hơn Non-Clustered Index",
                        "D. Clustered Index không hỗ trợ tìm kiếm trên trường kiểu số nguyên"
                    },
                    CorrectAnswer = "B",
                    Explanation = "Clustered Index quyết định thứ tự lưu trữ vật lý của các dòng dữ liệu trong bảng. Do đó, mỗi bảng chỉ có thể có duy nhất 1 Clustered Index.",
                    Topic = "SQL Server Optimization"
                },
                new QuizQuestionDto
                {
                    Question = "Trong cơ sở dữ liệu quan hệ, tính chất 'I' (Isolation) trong chuẩn ACID đảm bảo điều gì?",
                    Options = new List<string> {
                        "A. Dữ liệu sau khi commit sẽ được lưu vĩnh viễn",
                        "B. Toàn bộ transaction hoặc thành công hết hoặc thất bại hết",
                        "C. Các giao dịch thực thi đồng thời không can thiệp hoặc nhìn thấy trạng thái trung gian chưa hoàn thành của nhau",
                        "D. Dữ liệu luôn tuân thủ các ràng buộc toàn vẹn"
                    },
                    CorrectAnswer = "C",
                    Explanation = "Isolation (Tính cô lập) đảm bảo rằng việc thực thi đồng thời nhiều giao dịch sẽ đem lại kết quả giống như khi các giao dịch đó được thực thi tuần tự lần lượt, ngăn chặn hiện tượng Dirty Read hay Phantom Read.",
                    Topic = "Database Systems"
                },
                new QuizQuestionDto
                {
                    Question = "Trong giao thức HTTP, mã trạng thái (Status Code) nào thể hiện yêu cầu thành công nhưng không có nội dung trả về trong body?",
                    Options = new List<string> {
                        "A. 200 OK",
                        "B. 201 Created",
                        "C. 204 No Content",
                        "D. 304 Not Modified"
                    },
                    CorrectAnswer = "C",
                    Explanation = "Mã 204 No Content chỉ định rằng máy chủ đã hoàn tất thành công yêu cầu nhưng không cần trả lại bất kỳ nội dung nào trong phần thân (body) của response (thường dùng cho DELETE hoặc PUT).",
                    Topic = "RESTful API Standards"
                },
                new QuizQuestionDto
                {
                    Question = "Trong chuẩn RESTful API, các phương thức HTTP nào sau đây có tính chất Idempotent (thực thi nhiều lần cùng một request cho kết quả giống như một lần)?",
                    Options = new List<string> {
                        "A. POST và PATCH",
                        "B. GET, PUT và DELETE",
                        "C. Chỉ duy nhất GET",
                        "D. POST, GET và DELETE"
                    },
                    CorrectAnswer = "B",
                    Explanation = "Một phương thức được coi là Idempotent nếu gọi nó N lần liên tiếp cũng tạo ra cùng một trạng thái hệ thống như gọi 1 lần. GET, PUT, DELETE là Idempotent; POST thì không.",
                    Topic = "RESTful API Standards"
                },
                new QuizQuestionDto
                {
                    Question = "Trong JavaScript, sự khác biệt cốt lõi giữa từ khóa 'let' và 'var' là gì?",
                    Options = new List<string> {
                        "A. 'var' có Block Scope, 'let' có Function Scope",
                        "B. 'let' có Block Scope, 'var' có Function Scope",
                        "C. 'let' có thể khai báo lại nhiều lần trong cùng một phạm vi",
                        "D. 'var' không bị hoisting lên đầu phạm vi"
                    },
                    CorrectAnswer = "B",
                    Explanation = "'let' và 'const' được giới thiệu trong ES6 có phạm vi theo khối lệnh (Block Scope: giữa 2 dấu ngoặc nhọn), trong khi 'var' có phạm vi theo hàm (Function Scope) và bị hoisting.",
                    Topic = "JavaScript Fundamentals"
                },
                new QuizQuestionDto
                {
                    Question = "Cơ chế Event Loop trong JavaScript hoạt động theo thứ tự ưu tiên nào giữa Microtask và Macrotask?",
                    Options = new List<string> {
                        "A. Macrotask luôn được thực thi trước tất cả Microtask",
                        "B. Microtask Queue (Promise.then, queueMicrotask) được ưu tiên xử lý hết trước khi chuyển sang Macrotask tiếp theo (setTimeout, setInterval)",
                        "C. Microtask và Macrotask được luân phiên chạy ngẫu nhiên 50/50",
                        "D. Event Loop chỉ thực thi Microtask khi bộ nhớ heap đầy"
                    },
                    CorrectAnswer = "B",
                    Explanation = "Sau mỗi macrotask hoàn thành (hoặc sau khi Call Stack rỗng), JavaScript Engine sẽ xả sạch toàn bộ Microtask Queue trước khi lấy macrotask tiếp theo từ Callback Queue.",
                    Topic = "JavaScript Asynchronous"
                },
                new QuizQuestionDto
                {
                    Question = "Để bảo vệ ứng dụng Web khỏi tấn công Cross-Site Scripting (XSS), biện pháp nào dưới đây là quan trọng nhất?",
                    Options = new List<string> {
                        "A. Sử dụng HTTPS cho toàn bộ trang web",
                        "B. Mã hóa (Encode/Sanitize) toàn bộ dữ liệu người dùng nhập trước khi hiển thị ra trình duyệt",
                        "C. Giới hạn độ dài mật khẩu người dùng",
                        "D. Bật cờ Keep-Alive cho kết nối TCP"
                    },
                    CorrectAnswer = "B",
                    Explanation = "XSS xảy ra khi mã script độc hại được chèn và thực thi trên trình duyệt nạn nhân. Biện pháp phòng thủ cốt lõi là mã hóa đầu ra (Output Encoding/HTML Escaping) và làm sạch dữ liệu (Sanitization).",
                    Topic = "Web Security"
                },
                new QuizQuestionDto
                {
                    Question = "Cơ chế nào dưới đây giúp bảo vệ ứng dụng Web khỏi tấn công Cross-Site Request Forgery (CSRF)?",
                    Options = new List<string> {
                        "A. Sử dụng thẻ Anti-Forgery Token (Synchronizer Token Pattern) và cấu hình thuộc tính SameSite=Lax/Strict cho Cookie",
                        "B. Tăng kích thước bộ nhớ RAM máy chủ",
                        "C. Nén mã nguồn bằng Gzip",
                        "D. Cho phép mọi domain truy cập qua CORS Access-Control-Allow-Origin: *"
                    },
                    CorrectAnswer = "A",
                    Explanation = "CSRF lợi dụng cookie phiên đăng nhập tự động gửi theo request từ trang web độc hại. Anti-Forgery Token và thuộc tính Cookie SameSite đảm bảo request chỉ được chấp thuận khi xuất phát từ chính ứng dụng hợp pháp.",
                    Topic = "Web Security"
                },
                new QuizQuestionDto
                {
                    Question = "Cấu trúc của một chuỗi JSON Web Token (JWT) chuẩn bao gồm 3 phần nào, ngăn cách bởi dấu chấm ('.')?",
                    Options = new List<string> {
                        "A. Username.Password.Hash",
                        "B. Header.Payload.Signature",
                        "C. SecretKey.Claims.Timestamp",
                        "D. Algorithm.UserRole.ExpiredTime"
                    },
                    CorrectAnswer = "B",
                    Explanation = "JWT gồm 3 phần: Header (thuật toán mã hóa & loại token), Payload (thông tin claims của người dùng), và Signature (chữ ký số tạo từ Header + Payload + Secret Key để chống giả mạo).",
                    Topic = "Web Security & Authentication"
                },
                new QuizQuestionDto
                {
                    Question = "Trong nguyên lý thiết kế SOLID, chữ 'O' đại diện cho nguyên lý nào?",
                    Options = new List<string> {
                        "A. One Responsibility Principle (Nguyên lý một trách nhiệm)",
                        "B. Open/Closed Principle (Mở rộng tính năng nhưng đóng với sửa đổi mã nguồn cũ)",
                        "C. Object-Oriented Principle (Nguyên lý hướng đối tượng)",
                        "D. Output Validation Principle (Nguyên lý xác thực dữ liệu đầu ra)"
                    },
                    CorrectAnswer = "B",
                    Explanation = "Open/Closed Principle (OCP) quy định các thành phần phần mềm (class, module, function) nên mở để mở rộng (thêm chức năng mới) nhưng đóng đối với việc chỉnh sửa mã nguồn hiện hữu.",
                    Topic = "SOLID Principles"
                },
                new QuizQuestionDto
                {
                    Question = "Trong nguyên lý SOLID, nguyên lý Dependency Inversion (DIP - chữ D) quy định điều gì?",
                    Options = new List<string> {
                        "A. Các module cấp cao không nên phụ thuộc vào các module cấp thấp; cả hai nên phụ thuộc vào Abstraction (Interface)",
                        "B. Chỉ được phép kế thừa từ một class duy nhất",
                        "C. Không được sử dụng async/await trong Controller",
                        "D. Các biến toàn cục phải được khởi tạo trước khi gọi hàm main"
                    },
                    CorrectAnswer = "A",
                    Explanation = "DIP khẳng định: Module cấp cao không phụ thuộc module cấp thấp, cả hai phụ thuộc vào Interface/Abstraction. Abstraction không phụ thuộc vào chi tiết, chi tiết phụ thuộc vào Abstraction.",
                    Topic = "SOLID Principles"
                },
                new QuizQuestionDto
                {
                    Question = "Sự khác biệt căn bản giữa Docker Image và Docker Container là gì?",
                    Options = new List<string> {
                        "A. Image là gói template chỉ đọc (Read-only Blueprint); Container là một thể hiện (Instance) đang chạy của Image có thêm lớp ghi (Read-Write Layer)",
                        "B. Image chỉ chạy trên Linux, Container chỉ chạy trên Windows",
                        "C. Image chứa database, Container chứa code nguồn",
                        "D. Container có thể chạy mà không cần bất kỳ Image nào"
                    },
                    CorrectAnswer = "A",
                    Explanation = "Docker Image là một bản thiết kế bất biến (immutable blueprint) đóng gói hệ điều hành, runtime và ứng dụng. Docker Container là instance thực thi của Image, có trạng thái động và vòng đời độc lập.",
                    Topic = "DevOps & Containers"
                },
                new QuizQuestionDto
                {
                    Question = "Trong Git, lệnh nào được sử dụng để tích hợp các commit từ nhánh tính năng vào nhánh chính bằng cách viết lại lịch sử commit thành một đường thẳng liên tục?",
                    Options = new List<string> {
                        "A. git cherry-pick",
                        "B. git rebase",
                        "C. git clone",
                        "D. git reset --hard"
                    },
                    CorrectAnswer = "B",
                    Explanation = "git rebase chuyển gốc các commit của nhánh hiện tại sang điểm cuối của nhánh đích, tạo ra lịch sử commit tuyến tính, sạch sẽ mà không sinh ra merge commit thừa.",
                    Topic = "Git & Version Control"
                },
                new QuizQuestionDto
                {
                    Question = "Độ phức tạp thời gian trung bình (Average Time Complexity) của thao tác tìm kiếm giá trị theo khóa trong bảng băm (Hash Table) là bao nhiêu?",
                    Options = new List<string> {
                        "A. O(N)",
                        "B. O(1)",
                        "C. O(log N)",
                        "D. O(N^2)"
                    },
                    CorrectAnswer = "B",
                    Explanation = "Nhờ hàm băm (Hash Function) ánh xạ trực tiếp khóa thành chỉ số mảng, thao tác tra cứu, thêm và xóa trong bảng băm đạt độ phức tạp trung bình lý tưởng là O(1).",
                    Topic = "Data Structures & Algorithms"
                },
                new QuizQuestionDto
                {
                    Question = "Trong mô hình kiến trúc Clean Architecture, nguyên tắc 'Dependency Rule' quy định chiều phụ thuộc giữa các tầng như thế nào?",
                    Options = new List<string> {
                        "A. Tầng Core (Domain/Entities) phải phụ thuộc vào tầng Database",
                        "B. Chiều phụ thuộc của mã nguồn chỉ được phép hướng vào trong: Tầng bên ngoài (UI, DB, Frameworks) phụ thuộc tầng bên trong (UseCases, Domain)",
                        "C. Mọi tầng đều có thể gọi trực tiếp lẫn nhau không giới hạn",
                        "D. Controller được phép viết trực tiếp câu lệnh SQL đến bảng vật lý"
                    },
                    CorrectAnswer = "B",
                    Explanation = "Quy tắc phụ thuộc trong Clean Architecture khẳng định: Mã nguồn ở tầng ngoài (Frameworks, Web, DB) phụ thuộc vào tầng nghiệp vụ bên trong (UseCases, Entities). Tầng nghiệp vụ cốt lõi không được biết gì về thế giới bên ngoài.",
                    Topic = "Software Architecture"
                }
            };

            // Phân tích Chuyên môn Trọng tâm (Domain Scoring) từ hồ sơ và mô tả công việc:
            string combined = (cvSummary + " " + (jobInfo ?? "")).ToLower();

            int frontendScore = 0;
            string[] feKeywords = { "react", "vue", "frontend", "front-end", "javascript", "typescript", "angular", "html", "css", "ui", "ux", "web developer", "spa", "nextjs", "nuxtjs", "tailwind" };
            foreach (var kw in feKeywords) if (combined.Contains(kw)) frontendScore += (kw == "react" || kw == "vue" || kw == "frontend" ? 3 : 1);

            int backendScore = 0;
            string[] beKeywords = { "backend", "back-end", ".net", "c#", "asp.net", "java", "spring", "python", "django", "fastapi", "node", "express", "php", "laravel", "c++", "golang", "api", "restful", "microservice" };
            foreach (var kw in beKeywords) if (combined.Contains(kw)) backendScore += (kw == ".net" || kw == "c#" || kw == "backend" || kw == "java" ? 3 : 1);

            int dbScore = 0;
            string[] dbKeywords = { "database", "sql", "mysql", "postgresql", "sql server", "oracle", "mongodb", "nosql", "dba", "truy vấn", "query", "index", "acid", "redis" };
            foreach (var kw in dbKeywords) if (combined.Contains(kw)) dbScore += (kw == "database" || kw == "dba" || kw == "sql server" ? 3 : 1);

            int devopsScore = 0;
            string[] devopsKeywords = { "devops", "docker", "kubernetes", "ci/cd", "cloud", "aws", "azure", "security", "bảo mật", "linux", "git", "jwt", "xss", "csrf" };
            foreach (var kw in devopsKeywords) if (combined.Contains(kw)) devopsScore += (kw == "devops" || kw == "docker" || kw == "security" ? 3 : 1);

            // GIAI ĐOẠN 2: Chấm điểm ưu tiên TRỰC TIẾP cho từng câu hỏi theo Gap Skill cụ thể
            // Khắc phục triệt để lỗi chỉ cộng điểm nhóm ngành lớn dẫn đến đề thi thiếu câu hỏi công nghệ cụ thể (ví dụ JD thiếu React nhưng đề chỉ ra câu Vue/JS)
            var scoredQuestions = bank.Select(q =>
            {
                int qScore = 0;
                string qText = $"{q.Topic} {q.Question} {q.Explanation}".ToLowerInvariant();

                // 1. Ưu tiên hàng đầu (Rank 1 - +100 điểm): Khớp trực tiếp kỹ năng còn thiếu (Gap Skills) từ JD
                if (diagnostic?.GapSkills != null && diagnostic.GapSkills.Count > 0)
                {
                    foreach (var gap in diagnostic.GapSkills)
                    {
                        string normGap = NormalizeSkillName(gap);
                        if (IsSkillMentionedInQuestion(normGap, q.Topic, q.Question, q.Explanation))
                        {
                            qScore += 100;
                        }
                    }
                }

                // 2. Ưu tiên hàng hai (Rank 2 - +35 điểm): Khớp trực tiếp kỹ năng ứng viên đã có (Matched Skills)
                if (diagnostic?.MatchedSkills != null && diagnostic.MatchedSkills.Count > 0)
                {
                    foreach (var matchSkill in diagnostic.MatchedSkills)
                    {
                        string normMatch = NormalizeSkillName(matchSkill);
                        if (IsSkillMentionedInQuestion(normMatch, q.Topic, q.Question, q.Explanation))
                        {
                            qScore += 35;
                        }
                    }
                }

                // 3. Ưu tiên hàng ba (+10 điểm): Khớp định hướng chuyên môn tổng quát
                if (frontendScore > 0 && (qText.Contains("react") || qText.Contains("vue") || qText.Contains("javascript") || qText.Contains("css"))) qScore += 10;
                if (backendScore > 0 && (qText.Contains(".net") || qText.Contains("c#") || qText.Contains("asp.net") || qText.Contains("entity framework"))) qScore += 10;
                if (dbScore > 0 && (qText.Contains("sql") || qText.Contains("database") || qText.Contains("acid"))) qScore += 10;
                if (devopsScore > 0 && (qText.Contains("docker") || qText.Contains("git") || qText.Contains("security"))) qScore += 10;

                // 4. Nền tảng kỹ sư chung (+5 điểm): SOLID, Clean Architecture, Git, Cấu trúc dữ liệu
                if (q.Topic.Contains("SOLID") || q.Topic.Contains("Architecture") || q.Topic.Contains("Data Structures") || q.Topic.Contains("Git"))
                {
                    qScore += 5;
                }

                return new { Question = q, Score = qScore };
            }).ToList();

            // Sắp xếp câu hỏi theo điểm ưu tiên giảm dần; trong cùng mức điểm thì xáo trộn ngẫu nhiên bằng Random.Shared
            var finalQuestions = scoredQuestions
                .OrderByDescending(x => x.Score)
                .ThenBy(_ => Random.Shared.Next())
                .Select(x => x.Question)
                .Take(count)
                .ToList();

            return finalQuestions;
        }

        /// <summary>
        /// Kiểm tra câu hỏi trắc nghiệm có đề cập trực tiếp đến kỹ năng chuyên môn cần đánh giá hay không
        /// </summary>
        private static bool IsSkillMentionedInQuestion(string normSkill, string topic, string question, string explanation)
        {
            if (string.IsNullOrWhiteSpace(normSkill)) return false;
            string text = $"{topic} {question} {explanation}".ToLowerInvariant();

            if (normSkill == "react") return text.Contains("react");
            if (normSkill == "vue") return text.Contains("vue");
            if (normSkill == "csharp") return text.Contains("c#") || text.Contains("csharp");
            if (normSkill == "dotnet") return text.Contains(".net") || text.Contains("dotnet") || text.Contains("asp.net");
            if (normSkill == "sqlserver" || normSkill == "sql") return text.Contains("sql") || text.Contains("database");
            if (normSkill == "docker") return text.Contains("docker") || text.Contains("container");
            if (normSkill == "javascript") return text.Contains("javascript") || text.Contains(" js ");
            if (normSkill == "typescript") return text.Contains("typescript") || text.Contains(" ts ");
            if (normSkill == "solid") return text.Contains("solid");
            if (normSkill == "cleanarchitecture") return text.Contains("clean architecture") || text.Contains("architecture");
            if (normSkill == "git") return text.Contains("git");

            return text.Contains(normSkill);
        }

        /// <summary>
        /// GIAI ĐOẠN 4: Sinh các khuyến nghị ôn tập và lộ trình khắc phục chuyên môn theo nhóm lỗi (Weaknesses)
        /// Sử dụng phân tích rule-based chuyên gia offline, bảo đảm 0ms latency và không phụ thuộc mạng
        /// </summary>
        private static List<string> GenerateQuizRecommendations(List<string> weaknesses)
        {
            var recs = new List<string>();
            if (weaknesses == null || weaknesses.Count == 0)
            {
                recs.Add("Năng lực chuyên môn của bạn rất đồng đều và toàn diện! Hãy tiếp tục duy trì và thử sức với các bài thi trắc nghiệm nâng cao theo từng vị trí tuyển dụng cụ thể.");
                return recs;
            }

            foreach (var w in weaknesses)
            {
                string topic = w.ToLowerInvariant();
                if (topic.Contains("react"))
                {
                    recs.Add("React: Ôn lại cơ chế Virtual DOM, Memoization (useMemo, useCallback) và các quy tắc tối ưu vòng đời re-render của Component.");
                }
                else if (topic.Contains("vue"))
                {
                    recs.Add("Vue.js: Nắm vững hệ thống phản ứng (Reactivity) với ref()/reactive() và phân biệt chi phí chuyển đổi giữa v-if và v-show.");
                }
                else if (topic.Contains("asp.net") || topic.Contains("middleware"))
                {
                    recs.Add("ASP.NET Core: Củng cố 3 vòng đời Dependency Injection (Transient, Scoped, Singleton) và thứ tự pipeline middleware chuẩn xác.");
                }
                else if (topic.Contains("c#") || topic.Contains("concurrency") || topic.Contains("memory"))
                {
                    recs.Add("C# & .NET: Ôn lại nguyên lý giải phóng Thread của async/await và mẫu thiết kế IDisposable để thu hồi unmanaged resources.");
                }
                else if (topic.Contains("sql") || topic.Contains("database"))
                {
                    recs.Add("Database & SQL: Tìm hiểu sâu về Clustered vs Non-Clustered Index, phân tích Execution Plan và 4 tính chất ACID trong giao dịch.");
                }
                else if (topic.Contains("entity framework"))
                {
                    recs.Add("Entity Framework Core: Áp dụng .AsNoTracking() cho truy vấn chỉ đọc và tối ưu hóa Eager Loading (.Include) để tránh lỗi N+1.");
                }
                else if (topic.Contains("solid") || topic.Contains("architecture"))
                {
                    recs.Add("Kiến trúc phần mềm: Nắm vững nguyên tắc Đảo ngược phụ thuộc (DIP) trong SOLID và quy tắc Dependency Rule trong Clean Architecture.");
                }
                else if (topic.Contains("devops") || topic.Contains("docker") || topic.Contains("git"))
                {
                    recs.Add("DevOps & Git: Thực hành quản lý commit an toàn (rebase vs merge) và các lệnh quản lý Container/Volume trong Docker.");
                }
                else
                {
                    recs.Add($"Chuyên đề {w}: Dành thời gian xem lại lý thuyết cốt lõi và các câu hỏi phỏng vấn thực tế thuộc chủ đề này.");
                }
            }

            return recs.Distinct().ToList();
        }

        #endregion

        #region Zero-AI Practice Modes (Code & Bug Hunt + Case Study)

        /// <summary>
        /// Gom ngữ cảnh kỹ năng sạch từ CV (Vue/Canvas/PDF) và JD để chọn đề sát hồ sơ.
        /// </summary>
        private static string BuildBankMatchingContext(Resume resume, List<string> extractedSkills, string jobInfo, CandidateMatchProfile? profile = null)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(resume.JobTitle)) parts.Add(resume.JobTitle);
            if (!string.IsNullOrWhiteSpace(resume.Title)) parts.Add(resume.Title);
            if (!string.IsNullOrWhiteSpace(resume.Summary)) parts.Add(resume.Summary);
            if (extractedSkills.Count > 0) parts.Add(string.Join(" ", extractedSkills));
            if (profile != null && !string.IsNullOrWhiteSpace(profile.CleanTextForEmbedding))
            {
                parts.Add(profile.CleanTextForEmbedding);
            }
            if (!string.IsNullOrWhiteSpace(jobInfo)) parts.Add(jobInfo);

            // Bổ sung quét nhanh từ khóa kỹ thuật trong JsonContent (hỗ trợ cả Canvas CV & PDF parsed)
            if (!string.IsNullOrWhiteSpace(resume.JsonContent))
            {
                string raw = resume.JsonContent.Length > 8000 ? resume.JsonContent.Substring(0, 8000) : resume.JsonContent;
                parts.Add(raw);
            }

            return string.Join(" ", parts);
        }

        private static (int timeLimitSec, int remainingSec, bool isStarted, DateTime? startedAt, DateTime? deadlineAt, List<string> tags) ParseBankSessionMetadata(InterviewSession session, int defaultSeconds)
        {
            var timing = InterviewFocusHelper.ParseTimingMetadata(session.AiEvaluation, defaultSeconds);
            int remaining = timing.IsStarted && timing.DeadlineAt.HasValue
                ? Math.Max(0, (int)Math.Ceiling((timing.DeadlineAt.Value - DateTime.Now).TotalSeconds))
                : timing.TimeLimitSeconds;
            var tags = new List<string>();

            if (!string.IsNullOrWhiteSpace(session.AiEvaluation))
            {
                foreach (var seg in session.AiEvaluation.Split('|'))
                {
                    if (seg.StartsWith("Tags:", StringComparison.OrdinalIgnoreCase))
                    {
                        var rawTags = seg.Substring("Tags:".Length);
                        if (!string.IsNullOrWhiteSpace(rawTags))
                        {
                            tags = rawTags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                        }
                    }
                }
            }

            return (timing.TimeLimitSeconds, remaining, timing.IsStarted, timing.StartedAt, timing.DeadlineAt, tags);
        }

        private static string FormatSessionDuration(DateTime start, DateTime? end)
        {
            var span = (end ?? DateTime.Now) - start;
            if (span.TotalSeconds < 0) span = TimeSpan.Zero;
            return $"{(int)span.TotalMinutes:D2}:{span.Seconds:D2}";
        }

        /// <summary>
        /// Phòng thi & Báo cáo kết quả: Thực chiến Code & Săn lỗi (InterviewType = 3).
        /// </summary>
        [HttpGet]
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> PracticeCode(int sessionId)
        {
            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Resume)
                .Include(s => s.Job)
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId && s.InterviewType == 3);

            if (session == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy phiên thực chiến Code & Săn lỗi hợp lệ.";
                return RedirectToAction(nameof(Practice));
            }

            bool isCompleted = session.Status == 1;
            var orderedMessages = session.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.MessageID).ToList();
            var (timeLimitSec, remainingSec, isStarted, startedAt, deadlineAt, detectedTags) = ParseBankSessionMetadata(session, Math.Max(300, orderedMessages.Count * 180));
            var (cleanCodeEval, codeFocusTelemetry) = isCompleted
                ? InterviewFocusHelper.ExtractTelemetry(session.AiEvaluation)
                : (string.Empty, null);

            var vm = new PracticeCodeViewModel
            {
                SessionId = session.SessionID,
                ResumeId = session.ResumeID ?? 0,
                ResumeTitle = session.Resume?.Title ?? "Luyện theo chuyên ngành",
                JobTitle = session.Job?.Title,
                Status = session.Status,
                OverallScore = session.OverallScore,
                AiEvaluation = isCompleted ? cleanCodeEval : null,
                CreatedAt = session.CreatedAt,
                CompletedAt = session.CompletedAt,
                IsStarted = isStarted,
                StartedAt = startedAt,
                Deadline = deadlineAt,
                TimeLimitSeconds = timeLimitSec,
                RemainingSeconds = isCompleted ? 0 : remainingSec,
                FocusTelemetry = codeFocusTelemetry,
                DetectedTags = detectedTags,
                DurationFormatted = codeFocusTelemetry != null && codeFocusTelemetry.ActualDurationSeconds > 0
                    ? codeFocusTelemetry.ActualDurationFormatted
                    : FormatSessionDuration(session.CreatedAt, session.CompletedAt)
            };

            var skillBuckets = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            int idx = 1;

            foreach (var msg in orderedMessages)
            {
                CodeChallengeStoredItem? stored = null;
                try
                {
                    if (!string.IsNullOrWhiteSpace(msg.ChoicesJson))
                    {
                        stored = JsonSerializer.Deserialize<CodeChallengeStoredItem>(msg.ChoicesJson);
                    }
                }
                catch { }

                if (stored == null) continue;

                CodeSubmissionItemDto? submitted = null;
                if (!string.IsNullOrWhiteSpace(msg.SelectedAnswer))
                {
                    try { submitted = JsonSerializer.Deserialize<CodeSubmissionItemDto>(msg.SelectedAnswer); }
                    catch { }
                }

                var qvm = new PracticeCodeQuestionViewModel
                {
                    MessageId = msg.MessageID,
                    Index = idx++,
                    Kind = stored.Kind,
                    BankId = stored.BankId,
                    Title = stored.Title,
                    Difficulty = stored.Difficulty,
                    Language = stored.Language,
                    Tags = stored.Tags ?? new List<string>(),
                    SubmittedCode = submitted?.SubmittedCode,
                    PassedTests = submitted?.PassedTests,
                    TotalTests = submitted?.TotalTests,
                    SelectedLine = submitted?.SelectedLine,
                    SelectedOptionIndex = submitted?.SelectedOptionIndex
                };

                if (stored.Kind == "code_js" && stored.CodeJs != null)
                {
                    vm.CodeJsCount++;
                    qvm.Prompt = stored.CodeJs.Prompt;
                    qvm.FunctionName = stored.CodeJs.FunctionName;
                    qvm.StarterCode = stored.CodeJs.StarterCode;
                    qvm.TestCases = stored.CodeJs.TestCases;
                    if (isCompleted)
                    {
                        qvm.SolutionCode = stored.CodeJs.SolutionCode;
                        qvm.Explanation = stored.CodeJs.Explanation;
                    }
                }
                else if (stored.Kind == "code_python" && stored.CodePython != null)
                {
                    vm.CodePythonCount++;
                    qvm.Prompt = stored.CodePython.Prompt;
                    qvm.FunctionName = stored.CodePython.FunctionName;
                    qvm.StarterCode = stored.CodePython.StarterCode;
                    qvm.TestCases = stored.CodePython.TestCases;
                    if (isCompleted)
                    {
                        qvm.SolutionCode = stored.CodePython.SolutionCode;
                        qvm.Explanation = stored.CodePython.Explanation;
                    }
                }
                else if (stored.Kind == "code_sql" && stored.CodeSql != null)
                {
                    vm.CodeSqlCount++;
                    qvm.Prompt = stored.CodeSql.Prompt;
                    qvm.StarterCode = stored.CodeSql.StarterSql;
                    qvm.SetupSql = stored.CodeSql.SetupSql;
                    qvm.OrderSensitive = stored.CodeSql.OrderSensitive;
                    qvm.ExpectedColumns = stored.CodeSql.ExpectedColumns;
                    qvm.ExpectedRows = stored.CodeSql.ExpectedRows;
                    qvm.HiddenSetupSql = stored.CodeSql.HiddenSetupSql;
                    qvm.HiddenExpectedRows = stored.CodeSql.HiddenExpectedRows;
                    if (isCompleted)
                    {
                        qvm.SolutionCode = stored.CodeSql.SolutionSql;
                        qvm.Explanation = stored.CodeSql.Explanation;
                    }
                }
                else if (stored.Kind == "bughunt" && stored.BugHunt != null)
                {
                    vm.BugHuntCount++;
                    qvm.Prompt = stored.BugHunt.Prompt;
                    qvm.CodeLines = stored.BugHunt.CodeLines;
                    qvm.BugOptions = stored.BugHunt.Options;
                    // Chỉ lộ đáp án dòng lỗi, phương án đúng và mã sửa khi đã nộp bài
                    if (isCompleted)
                    {
                        qvm.CorrectBugLine = stored.BugHunt.BugLine;
                        qvm.CorrectOptionIndex = stored.BugHunt.CorrectOptionIndex;
                        qvm.FixedCode = stored.BugHunt.FixedCode;
                        qvm.Explanation = stored.BugHunt.Explanation;
                    }
                }

                if (isCompleted)
                {
                    var ivCfgCode = await GetInterviewConfigAsync();
                    qvm.Score = msg.Score ?? 0;
                    qvm.Feedback = msg.Feedback;
                    qvm.QuestionItemId = stored.QuestionItemId;
                    qvm.SourceName = stored.SourceName;
                    qvm.SourceUrl = stored.SourceUrl;
                    qvm.BloomLevel = stored.BloomLevel;
                    if (qvm.Score >= ivCfgCode.PassThresholdPercent) vm.PassedCount++;

                    string bucketName = stored.Kind switch
                    {
                        "code_js" => "Code JavaScript",
                        "code_python" => "Code Python",
                        "code_sql" => "Truy vấn SQL",
                        _ => $"Săn lỗi ({stored.Language.ToUpperInvariant()})"
                    };
                    if (!skillBuckets.ContainsKey(bucketName)) skillBuckets[bucketName] = new List<int>();
                    skillBuckets[bucketName].Add(qvm.Score.Value);
                }

                vm.Questions.Add(qvm);
            }

            if (isCompleted)
            {
                var ivCfgCodeSum = await GetInterviewConfigAsync();
                ViewBag.PassThresholdPercent = ivCfgCodeSum.PassThresholdPercent;
                vm.SkillBreakdown = skillBuckets.Select(kv => new BankSkillBreakdownItem
                {
                    SkillName = kv.Key,
                    TotalItems = kv.Value.Count,
                    AverageScore = (int)Math.Round(kv.Value.Average()),
                    PassedItems = kv.Value.Count(s => s >= ivCfgCodeSum.PassThresholdPercent)
                }).OrderByDescending(x => x.AverageScore).ToList();
            }

            bool isDrillSession = !string.IsNullOrEmpty(session.AiEvaluation)
                && session.AiEvaluation.Contains("Source:drill", StringComparison.OrdinalIgnoreCase);
            int? roadmapDay = null;
            int? drillRunId = null;
            if (!string.IsNullOrEmpty(session.AiEvaluation))
            {
                var dayM = Regex.Match(session.AiEvaluation, @"RoadmapDay:(\d+)");
                if (dayM.Success && int.TryParse(dayM.Groups[1].Value, out int parsedDay)) roadmapDay = parsedDay;
                var drM = Regex.Match(session.AiEvaluation, @"DrillRun:(\d+)");
                if (drM.Success && int.TryParse(drM.Groups[1].Value, out int parsedDr)) drillRunId = parsedDr;
            }
            ViewBag.IsDrillSession = isDrillSession;
            ViewBag.RoadmapDay = roadmapDay;
            ViewBag.DrillRunId = drillRunId;
            ViewBag.CurrentUserId = userId;
            ViewBag.RunId = session.RunId;
            return View(vm);
        }

        /// <summary>
        /// Nộp bài và chấm điểm phiên Thực chiến Code & Săn lỗi (InterviewType = 3).
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitPracticeCode([FromBody] SubmitPracticeCodeRequest request)
        {
            if (request == null || request.SessionId <= 0)
            {
                return BadRequest(new { success = false, message = "Dữ liệu nộp bài không hợp lệ." });
            }

            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == request.SessionId && s.UserID == userId && s.InterviewType == 3);

            if (session == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy phiên làm bài." });
            }

            string redirectUrl = Url.Action(nameof(PracticeCode), new { sessionId = session.SessionID }) ?? "/Interview/Practice";
            if (session.Status == 1)
            {
                return Ok(new { success = true, alreadyCompleted = true, overallScore = session.OverallScore ?? 0, redirectUrl });
            }

            var answerMap = (request.Answers ?? new List<CodeSubmissionItemDto>())
                .GroupBy(a => a.MessageId)
                .ToDictionary(g => g.Key, g => g.Last());

            var scores = new List<int>();
            int passedCount = 0;

            foreach (var msg in session.Messages)
            {
                CodeChallengeStoredItem? stored = null;
                try
                {
                    if (!string.IsNullOrWhiteSpace(msg.ChoicesJson))
                    {
                        stored = JsonSerializer.Deserialize<CodeChallengeStoredItem>(msg.ChoicesJson);
                    }
                }
                catch { }

                if (stored == null) continue;

                answerMap.TryGetValue(msg.MessageID, out var submission);
                var (score, feedback) = _questionBankService.GradeCodeChallenge(stored, submission);

                if (submission != null)
                {
                    // Cắt gọn code quá dài phòng ngừa lưu payload khổng lồ vào DB
                    if (submission.SubmittedCode != null && submission.SubmittedCode.Length > 12000)
                    {
                        submission.SubmittedCode = submission.SubmittedCode.Substring(0, 12000);
                    }
                    submission.RunOutput = null;
                    msg.SelectedAnswer = JsonSerializer.Serialize(submission);
                }

                msg.Score = score;
                msg.Feedback = feedback;
                scores.Add(score);
                var passPct = (await GetInterviewConfigAsync()).PassThresholdPercent;
                if (score >= passPct) passedCount++;
            }

            var codeSubmitTiming = InterviewFocusHelper.ParseTimingMetadata(session.AiEvaluation, Math.Max(300, session.Messages.Count * 180));
            int overall = scores.Count > 0 ? (int)Math.Round(scores.Average()) : 0;
            session.OverallScore = overall;
            session.Status = 1;
            session.CompletedAt = DateTime.Now;
            string codeEvalText = overall >= 80
                ? $"Năng lực thực chiến xuất sắc! Đạt yêu cầu {passedCount}/{scores.Count} bài Code & Săn lỗi (Điểm tổng: {overall}/100)."
                : overall >= 55
                    ? $"Nắm được nền tảng lập trình & gỡ lỗi ({passedCount}/{scores.Count} bài đạt). Cần luyện thêm trường hợp biên và tối ưu truy vấn."
                    : $"Cần củng cố lại kỹ năng đọc mã, tìm nguyên nhân gốc và kiểm thử trường hợp biên ({passedCount}/{scores.Count} bài đạt).";

            if (request.IsAutoSubmit)
            {
                codeEvalText = "[Tự động nộp khi hết giờ] " + codeEvalText;
            }

            var codeTelemetry = InterviewFocusHelper.SanitizeTelemetry(
                request.FocusTelemetry,
                codeSubmitTiming.StartedAt ?? session.CreatedAt,
                session.CompletedAt,
                codeSubmitTiming.TimeLimitSeconds);
            session.AiEvaluation = InterviewFocusHelper.EmbedTelemetry(codeEvalText, codeTelemetry);

            await _context.SaveChangesAsync();
            if (session.RunId.HasValue)
            {
                await UpdateRunProgressAsync(session.RunId.Value);
            }
            return Ok(new { success = true, overallScore = overall, redirectUrl });
        }

        /// <summary>
        /// Phòng thi & Báo cáo kết quả: Tình huống Thực tế / Case Study (InterviewType = 4).
        /// </summary>
        [HttpGet]
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> PracticeCaseStudy(int sessionId)
        {
            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Resume)
                .Include(s => s.Job)
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId && s.InterviewType == 4);

            if (session == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy phiên Tình huống Thực tế hợp lệ.";
                return RedirectToAction(nameof(Practice));
            }

            bool isCompleted = session.Status == 1;
            var orderedMessages = session.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.MessageID).ToList();
            var (timeLimitSec, remainingSec, isStarted, startedAt, deadlineAt, detectedTags) = ParseBankSessionMetadata(session, Math.Max(300, orderedMessages.Count * 240));
            var (cleanCaseEval, caseFocusTelemetry) = isCompleted
                ? InterviewFocusHelper.ExtractTelemetry(session.AiEvaluation)
                : (string.Empty, null);

            var vm = new PracticeCaseStudyViewModel
            {
                SessionId = session.SessionID,
                ResumeId = session.ResumeID ?? 0,
                ResumeTitle = session.Resume?.Title ?? "Luyện theo chuyên ngành",
                JobTitle = session.Job?.Title,
                Status = session.Status,
                OverallScore = session.OverallScore,
                AiEvaluation = isCompleted ? cleanCaseEval : null,
                CreatedAt = session.CreatedAt,
                CompletedAt = session.CompletedAt,
                IsStarted = isStarted,
                StartedAt = startedAt,
                Deadline = deadlineAt,
                TimeLimitSeconds = timeLimitSec,
                RemainingSeconds = isCompleted ? 0 : remainingSec,
                FocusTelemetry = caseFocusTelemetry,
                DetectedTags = detectedTags,
                DurationFormatted = caseFocusTelemetry != null && caseFocusTelemetry.ActualDurationSeconds > 0
                    ? caseFocusTelemetry.ActualDurationFormatted
                    : FormatSessionDuration(session.CreatedAt, session.CompletedAt)
            };

            var domainBuckets = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            var pillarA = new List<int>();
            var pillarF = new List<int>();
            var pillarR = new List<int>();
            var pillarI = new List<int>();
            int idx = 1;

            foreach (var msg in orderedMessages)
            {
                CaseStudyBankItem? stored = null;
                try
                {
                    if (!string.IsNullOrWhiteSpace(msg.ChoicesJson))
                    {
                        stored = JsonSerializer.Deserialize<CaseStudyBankItem>(msg.ChoicesJson);
                    }
                }
                catch { }

                if (stored == null) continue;

                List<int>? selectedOptions = null;
                if (!string.IsNullOrWhiteSpace(msg.SelectedAnswer))
                {
                    try { selectedOptions = JsonSerializer.Deserialize<List<int>>(msg.SelectedAnswer); }
                    catch { }
                }

                var scVm = new PracticeCaseStudyScenarioViewModel
                {
                    MessageId = msg.MessageID,
                    Index = idx++,
                    BankId = stored.Id,
                    Title = stored.Title,
                    Domain = stored.Domain,
                    Difficulty = stored.Difficulty,
                    Tags = stored.Tags ?? new List<string>(),
                    Context = stored.Context,
                    Constraints = stored.Constraints ?? new List<string>()
                };

                for (int sIdx = 0; sIdx < stored.Steps.Count; sIdx++)
                {
                    var st = stored.Steps[sIdx];
                    var stepVm = new PracticeCaseStudyStepViewModel
                    {
                        StepIndex = sIdx,
                        Question = st.Question,
                        OptionTexts = st.Options.Select(o => o.Text).ToList()
                    };

                    if (isCompleted)
                    {
                        int chosen = (selectedOptions != null && sIdx < selectedOptions.Count) ? selectedOptions[sIdx] : -1;
                        int bestIdx = 0;
                        int bestAvg = -1;
                        for (int oi = 0; oi < st.Options.Count; oi++)
                        {
                            int avg = st.Options[oi].Scores.Average;
                            if (avg > bestAvg)
                            {
                                bestAvg = avg;
                                bestIdx = oi;
                            }
                        }

                        stepVm.SelectedOptionIndex = chosen >= 0 && chosen < st.Options.Count ? chosen : null;
                        stepVm.BestOptionIndex = bestIdx;
                        stepVm.BestConsequence = st.Options[bestIdx].Consequence;

                        if (stepVm.SelectedOptionIndex.HasValue)
                        {
                            var chosenOpt = st.Options[stepVm.SelectedOptionIndex.Value];
                            // Chọn đúng phương án tối ưu nhất hiển thị tròn 100/100 điểm
                            stepVm.StepScore = stepVm.SelectedOptionIndex.Value == bestIdx
                                ? 100
                                : (bestAvg > 0 ? Math.Clamp((int)Math.Round(chosenOpt.Scores.Average * 100.0 / bestAvg), 0, 95) : chosenOpt.Scores.Average);
                            stepVm.SelectedConsequence = chosenOpt.Consequence;
                            stepVm.SelectedPillarScores = chosenOpt.Scores;
                            pillarA.Add(chosenOpt.Scores.Analysis);
                            pillarF.Add(chosenOpt.Scores.Feasibility);
                            pillarR.Add(chosenOpt.Scores.Risk);
                            pillarI.Add(chosenOpt.Scores.Impact);
                        }
                        else
                        {
                            stepVm.StepScore = 0;
                            stepVm.SelectedConsequence = "Chưa chọn phương án ở bước này.";
                            pillarA.Add(0);
                            pillarF.Add(0);
                            pillarR.Add(0);
                            pillarI.Add(0);
                        }
                    }

                    scVm.Steps.Add(stepVm);
                }

                if (isCompleted)
                {
                    scVm.Score = msg.Score ?? 0;
                    scVm.Feedback = msg.Feedback;
                    scVm.BestSummary = stored.BestSummary;
                    scVm.QuestionItemId = stored.QuestionItemId;
                    scVm.SourceName = stored.SourceName;
                    scVm.SourceUrl = stored.SourceUrl;
                    scVm.BloomLevel = stored.BloomLevel;

                    if (!domainBuckets.ContainsKey(stored.Domain)) domainBuckets[stored.Domain] = new List<int>();
                    domainBuckets[stored.Domain].Add(scVm.Score.Value);
                }

                vm.Scenarios.Add(scVm);
            }

            if (isCompleted)
            {
                var ivCfgCase = await GetInterviewConfigAsync();
                ViewBag.PassThresholdPercent = ivCfgCase.PassThresholdPercent;
                vm.PillarAnalysis = pillarA.Count > 0 ? (int)Math.Round(pillarA.Average()) : 0;
                vm.PillarFeasibility = pillarF.Count > 0 ? (int)Math.Round(pillarF.Average()) : 0;
                vm.PillarRisk = pillarR.Count > 0 ? (int)Math.Round(pillarR.Average()) : 0;
                vm.PillarImpact = pillarI.Count > 0 ? (int)Math.Round(pillarI.Average()) : 0;

                vm.DomainBreakdown = domainBuckets.Select(kv => new BankSkillBreakdownItem
                {
                    SkillName = kv.Key,
                    TotalItems = kv.Value.Count,
                    AverageScore = (int)Math.Round(kv.Value.Average()),
                    PassedItems = kv.Value.Count(s => s >= ivCfgCase.PassThresholdPercent)
                }).OrderByDescending(x => x.AverageScore).ToList();
            }

            bool isDrillSession = !string.IsNullOrEmpty(session.AiEvaluation)
                && session.AiEvaluation.Contains("Source:drill", StringComparison.OrdinalIgnoreCase);
            int? roadmapDay = null;
            int? drillRunId = null;
            if (!string.IsNullOrEmpty(session.AiEvaluation))
            {
                var dayM = Regex.Match(session.AiEvaluation, @"RoadmapDay:(\d+)");
                if (dayM.Success && int.TryParse(dayM.Groups[1].Value, out int parsedDay)) roadmapDay = parsedDay;
                var drM = Regex.Match(session.AiEvaluation, @"DrillRun:(\d+)");
                if (drM.Success && int.TryParse(drM.Groups[1].Value, out int parsedDr)) drillRunId = parsedDr;
            }
            ViewBag.IsDrillSession = isDrillSession;
            ViewBag.RoadmapDay = roadmapDay;
            ViewBag.DrillRunId = drillRunId;
            ViewBag.CurrentUserId = userId;
            ViewBag.RunId = session.RunId;
            return View(vm);
        }

        /// <summary>
        /// Nộp bài và chấm điểm 4 trụ cột cho phiên Tình huống Thực tế (InterviewType = 4).
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitPracticeCaseStudy([FromBody] SubmitPracticeCaseStudyRequest request)
        {
            if (request == null || request.SessionId <= 0)
            {
                return BadRequest(new { success = false, message = "Dữ liệu nộp bài không hợp lệ." });
            }

            int userId = CurrentUserId;
            var session = await _context.InterviewSessions
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == request.SessionId && s.UserID == userId && s.InterviewType == 4);

            if (session == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy phiên xử lý tình huống." });
            }

            string redirectUrl = Url.Action(nameof(PracticeCaseStudy), new { sessionId = session.SessionID }) ?? "/Interview/Practice";
            if (session.Status == 1)
            {
                return Ok(new { success = true, alreadyCompleted = true, overallScore = session.OverallScore ?? 0, redirectUrl });
            }

            var answerMap = (request.Answers ?? new List<CaseStudyAnswerItemDto>())
                .GroupBy(a => a.MessageId)
                .ToDictionary(g => g.Key, g => g.Last());

            var scores = new List<int>();
            int strongCount = 0;

            foreach (var msg in session.Messages)
            {
                CaseStudyBankItem? stored = null;
                try
                {
                    if (!string.IsNullOrWhiteSpace(msg.ChoicesJson))
                    {
                        stored = JsonSerializer.Deserialize<CaseStudyBankItem>(msg.ChoicesJson);
                    }
                }
                catch { }

                if (stored == null) continue;

                answerMap.TryGetValue(msg.MessageID, out var submission);
                var (score, feedback, _) = _questionBankService.GradeCaseStudy(stored, submission);

                var normalizedChoices = submission?.SelectedOptions ?? new List<int>();
                msg.SelectedAnswer = JsonSerializer.Serialize(normalizedChoices);
                msg.Score = score;
                msg.Feedback = feedback;
                scores.Add(score);
                if (score >= 75) strongCount++;
            }

            var caseSubmitTiming = InterviewFocusHelper.ParseTimingMetadata(session.AiEvaluation, Math.Max(300, session.Messages.Count * 240));
            int overall = scores.Count > 0 ? (int)Math.Round(scores.Average()) : 0;
            session.OverallScore = overall;
            session.Status = 1;
            session.CompletedAt = DateTime.Now;
            string caseEvalText = overall >= 80
                ? $"Tư duy giải quyết vấn đề & ra quyết định rất vững ({strongCount}/{scores.Count} tình huống đạt mức tốt, tổng {overall}/100)."
                : overall >= 55
                    ? $"Quyết định ở mức hợp lý ({overall}/100). Hãy chú ý cân bằng hơn giữa tính khả thi ngắn hạn và quản trị rủi ro dài hạn."
                    : $"Cần rèn luyện thêm kỹ năng phân tích nguyên nhân gốc và đánh giá ràng buộc trước khi hành động ({overall}/100).";

            if (request.IsAutoSubmit)
            {
                caseEvalText = "[Tự động nộp khi hết giờ] " + caseEvalText;
            }

            var caseTelemetry = InterviewFocusHelper.SanitizeTelemetry(
                request.FocusTelemetry,
                caseSubmitTiming.StartedAt ?? session.CreatedAt,
                session.CompletedAt,
                caseSubmitTiming.TimeLimitSeconds);
            session.AiEvaluation = InterviewFocusHelper.EmbedTelemetry(caseEvalText, caseTelemetry);

            await _context.SaveChangesAsync();
            if (session.RunId.HasValue)
            {
                await UpdateRunProgressAsync(session.RunId.Value);
            }
            return Ok(new { success = true, overallScore = overall, redirectUrl });
        }

        #endregion

        #region Phiên Phỏng vấn 2 Vòng (Multi-Round — đồng bộ hutech-it-open-day)

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartMultiRound([FromBody] StartMultiRoundRequest? req)
        {
            if (req == null)
            {
                return BadRequest(new { success = false, message = "Dữ liệu khởi tạo phiên không hợp lệ." });
            }

            string normalizedMode = (req.TargetMode ?? "cv").Trim().ToLowerInvariant();
            if (normalizedMode != "cv" && normalizedMode != "jd" && normalizedMode != "track")
                normalizedMode = "cv";

            int userId = CurrentUserId;
            var ivCfg = await GetInterviewConfigAsync();
            var today = DateTime.Today;
            int todayRuns = await _context.InterviewRuns.CountAsync(r => r.UserID == userId && r.StartedAt >= today);
            if (!User.IsInRole("Admin") && todayRuns >= ivCfg.DailySessionLimit)
            {
                return BadRequest(new { success = false, message = $"Bạn đã đạt giới hạn tối đa {ivCfg.DailySessionLimit} phiên phỏng vấn 2 vòng trong ngày hôm nay." });
            }

            var allTracks = _questionBankService.GetTrackOptions();
            var selectedTrackOpt = allTracks.FirstOrDefault(t => string.Equals(t.Key, req.TrackKey, StringComparison.OrdinalIgnoreCase))
                ?? allTracks.FirstOrDefault();

            Resume? resume = null;
            if (normalizedMode != "track")
            {
                if (!req.ResumeId.HasValue || req.ResumeId.Value <= 0)
                {
                    return BadRequest(new { success = false, message = "Vui lòng chọn hồ sơ CV hợp lệ hoặc chuyển sang chế độ Theo chuyên ngành." });
                }

                resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == req.ResumeId.Value && r.UserID == userId);
                if (resume == null)
                {
                    return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV hợp lệ." });
                }
            }

            Job? targetJob = null;
            int? effectiveJobId = null;
            string targetRole = resume != null
                ? (!string.IsNullOrWhiteSpace(resume.JobTitle) ? resume.JobTitle.Trim() : resume.Title)
                : (selectedTrackOpt?.Label ?? "Kỹ sư Công nghệ Thông tin");

            if (normalizedMode == "jd")
            {
                if (!req.JobId.HasValue || req.JobId.Value <= 0)
                {
                    return BadRequest(new { success = false, message = "Vui lòng chọn một tin tuyển dụng (JD) cụ thể." });
                }

                targetJob = await _context.Jobs.Include(j => j.Company).FirstOrDefaultAsync(j => j.JobID == req.JobId.Value);
                if (targetJob == null)
                {
                    return NotFound(new { success = false, message = "Tin tuyển dụng đã chọn không tồn tại." });
                }

                effectiveJobId = targetJob.JobID;
                targetRole = targetJob.Company != null ? $"{targetJob.Title} ({targetJob.Company.Name})" : targetJob.Title;
            }

            int quizCount = Math.Clamp(req.QuizCount, 0, Math.Max(1, ivCfg.QuizMaxQuestionCount));
            int codeCount = Math.Clamp(req.CodeCount, 0, Math.Max(1, ivCfg.CodeMaxQuestionCount));
            if (quizCount == 0 && codeCount == 0) quizCount = Math.Max(1, Math.Min(ivCfg.QuizQuestionCount, ivCfg.QuizMaxQuestionCount));
            int caseCount = Math.Clamp(req.CaseCount, 1, Math.Max(1, ivCfg.CaseMaxQuestionCount));
            int starCount = Math.Clamp(req.StarCount, 1, Math.Max(1, ivCfg.StarMaxQuestionCount));

            string jdCtx = targetJob != null ? BuildJobProfessionalContext(targetJob) : "";
            string bankCtx;
            List<string>? profileSkills = null;
            if (resume != null)
            {
                var profile = _resumeDataExtractor.ExtractProfile(resume);
                profileSkills = profile.Skills;
                bankCtx = BuildBankMatchingContext(resume, profile.Skills, jdCtx, profile);
            }
            else
            {
                bankCtx = $"{targetRole} {selectedTrackOpt?.ShortDesc} {selectedTrackOpt?.Key}";
            }

            // SMARTCV-81: Nhận diện chuyên ngành & phân bậc năng lực thích ứng 3 cấp (không cho nhảy cóc)
            string trackKey = normalizedMode == "track" && selectedTrackOpt != null
                ? selectedTrackOpt.Key
                : AdaptiveLevelService.ResolveTrackKey(req.TrackKey, profileSkills, targetRole);
            byte effectiveLevel = 1;
            if (_adaptiveLevelService != null)
            {
                var (_, effLvl) = await _adaptiveLevelService.ResolveEffectiveLevelAsync(userId, trackKey, req.TargetLevel);
                effectiveLevel = effLvl;
            }

            string rawSourceLabel = resume != null ? resume.Title : $"Chuyên ngành: {targetRole}";
            var run = new InterviewRun
            {
                UserID = userId,
                ResumeID = resume?.ResumeID,
                JobID = effectiveJobId,
                SourceCvLabel = rawSourceLabel.Length > 195 ? rawSourceLabel[..195] : rawSourceLabel,
                TargetRole = targetRole.Length > 195 ? targetRole[..195] : targetRole,
                TargetTrackKey = trackKey,
                DifficultyLevel = effectiveLevel,
                CurrentRound = 1,
                Status = InterviewRun.StatusInProgress,
                RetriesUsed = 0,
                MaxRetries = ivCfg.MaxRetriesPerRun,
                PassThreshold = ivCfg.PassThresholdPercent,
                StartedAt = DateTime.Now
            };
            _context.InterviewRuns.Add(run);
            await _context.SaveChangesAsync();

            _cache?.Set($"iv_run_v1_plan:{run.Id}", (quizCount, codeCount), TimeSpan.FromHours(24));
            _cache?.Set($"iv_run_v2_plan:{run.Id}", (caseCount, starCount), TimeSpan.FromHours(24));

            // SMARTCV-79: Sinh ngầm sẵn bộ câu hỏi Tự luận AI Vòng 2 ngay từ khi bắt đầu Vòng 1 (mở Vòng 2 tức thì 0s)
            bool isProRun = User.IsInRole("Admin") || await _context.Users.AsNoTracking().Where(u => u.UserID == userId).Select(u => u.IsPro).FirstOrDefaultAsync();
            bool cloudFallbackRun = await _aiService.IsCloudFallbackEnabledAsync();
            _interviewAiBg?.EnqueuePrefetchRound2Questions(
                run.Id,
                userId,
                run.TargetRole,
                bankCtx,
                jdCtx,
                starCount,
                isProRun,
                cloudFallbackRun,
                effectiveLevel);

            await CreateRound1SessionsForRunAsync(run, bankCtx, quizCount, codeCount, ivCfg);

            return Ok(new { success = true, runId = run.Id, redirectUrl = Url.Action(nameof(Run), new { id = run.Id }) });
        }

        [HttpGet]
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> Run(int id)
        {
            int userId = CurrentUserId;
            var run = await _context.InterviewRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id && r.UserID == userId);
            if (run == null) return NotFound();

            var sessions = await _context.InterviewSessions
                .AsNoTracking()
                .Include(s => s.Messages)
                .Where(s => s.RunId == run.Id && s.UserID == userId)
                .OrderByDescending(s => s.SessionID)
                .ToListAsync();

            var quiz = sessions.FirstOrDefault(s => s.RoundNumber == 1 && s.InterviewType == 1);
            var code = sessions.FirstOrDefault(s => s.RoundNumber == 1 && s.InterviewType == 3);
            var cs = sessions.FirstOrDefault(s => s.RoundNumber == 2 && s.InterviewType == 4);
            var star = sessions.FirstOrDefault(s => s.RoundNumber == 2 && s.InterviewType == 0);

            var weakTopics = new List<string>();
            if (!string.IsNullOrWhiteSpace(run.WeakTopicsJson))
            {
                try { weakTopics = JsonSerializer.Deserialize<List<string>>(run.WeakTopicsJson) ?? new List<string>(); } catch { }
            }

            EmotionSessionSummary? emotionSummary = null;
            if (!string.IsNullOrWhiteSpace(run.EmotionSummaryJson))
            {
                try { emotionSummary = JsonSerializer.Deserialize<EmotionSessionSummary>(run.EmotionSummaryJson); } catch { }
            }
            if (emotionSummary == null && star != null && star.Status == 1)
            {
                emotionSummary = _emotionDeliveryService.BuildSessionSummary(star.Messages);
            }

            LevelOutcomePayload? levelOutcome = null;
            if (!string.IsNullOrWhiteSpace(run.LevelOutcomeJson))
            {
                try { levelOutcome = JsonSerializer.Deserialize<LevelOutcomePayload>(run.LevelOutcomeJson); } catch { }
            }

            string trackKey = AdaptiveLevelService.ResolveTrackKey(run.TargetTrackKey, null, run.TargetRole);
            string trackLabel = _questionBankService.FindTrack(trackKey)?.Label ?? trackKey;
            byte diffLvl = run.DifficultyLevel is >= 1 and <= 3 ? run.DifficultyLevel : (byte)1;

            StudentTrackLevelDto? currentTrackLevel = _adaptiveLevelService != null
                ? await _adaptiveLevelService.GetStudentTrackLevelAsync(userId, trackKey)
                : null;

            int focusTracked = 0, fsExits = 0, tabSwitches = 0, awaySecs = 0, elapsedSecs = 0;
            foreach (var sess in new[] { quiz, code, cs, star })
            {
                if (sess == null || sess.Status != 1) continue;
                var (_, tel) = InterviewFocusHelper.ExtractTelemetry(sess.AiEvaluation);
                if (tel != null)
                {
                    focusTracked++;
                    fsExits += tel.FullscreenExitCount;
                    tabSwitches += tel.TabSwitchCount;
                    awaySecs += tel.TotalAwaySeconds;
                    elapsedSecs += tel.ActualDurationSeconds;
                }
            }

            var weakNotes = ExtractWeakStudyNotesFromSessions(new[] { quiz, code, cs });
            var studyResources = _questionBankService.GetStudyResourcesForTopics(weakTopics, 6, run.TargetRole, trackKey);

            var vm = new InterviewRunDetailViewModel
            {
                Run = run,
                QuizSession = quiz,
                CodeSession = code,
                CaseSession = cs,
                StarSession = star,
                WeakTopics = weakTopics,
                EmotionSummary = emotionSummary,
                AdminConfig = await GetInterviewConfigAsync(),
                TrackKey = trackKey,
                TrackLabel = trackLabel,
                DifficultyLevel = diffLvl,
                DifficultyLevelLabel = AdaptiveLevelService.GetLevelLabel(diffLvl),
                LevelOutcome = levelOutcome,
                CurrentTrackLevel = currentTrackLevel,
                WeakStudyNotes = weakNotes,
                StudyResources = studyResources,
                FocusTrackedSessions = focusTracked,
                TotalFsExits = fsExits,
                TotalTabSwitches = tabSwitches,
                TotalAwaySecs = awaySecs,
                TotalElapsedSecs = elapsedSecs
            };
            return View("RunDashboard", vm);
        }

        /// <summary>
        /// API trả về trạng thái tức thời của Phiên tự luyện 2 vòng (/Interview/RunState/{id})
        /// phục vụ Khung phòng thi Toàn màn hình liền mạch (#scvRunFullscreenShell) chuyển chặng không thoát Fullscreen.
        /// </summary>
        [HttpGet]
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> RunState(int id)
        {
            int userId = CurrentUserId;
            var run = await _context.InterviewRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id && r.UserID == userId);
            if (run == null)
                return NotFound(new { success = false, message = "Không tìm thấy phiên phỏng vấn 2 vòng." });

            var sessions = await _context.InterviewSessions
                .AsNoTracking()
                .Include(s => s.Messages)
                .Where(s => s.RunId == run.Id && s.UserID == userId)
                .OrderByDescending(s => s.SessionID)
                .ToListAsync();

            var quiz = sessions.FirstOrDefault(s => s.RoundNumber == 1 && s.InterviewType == 1);
            var code = sessions.FirstOrDefault(s => s.RoundNumber == 1 && s.InterviewType == 3);
            var cs = sessions.FirstOrDefault(s => s.RoundNumber == 2 && s.InterviewType == 4);
            var star = sessions.FirstOrDefault(s => s.RoundNumber == 2 && s.InterviewType == 0);

            bool quizDone = quiz == null || quiz.Status == 1;
            bool codeDone = code == null || code.Status == 1;
            bool r1Finished = quizDone && codeDone && (quiz != null || code != null);
            bool r1Eliminated = (quiz != null && quizDone && (quiz.OverallScore ?? 0) < 40)
                || (code != null && codeDone && (code.OverallScore ?? 0) < 40);
            bool r1Passed = r1Finished && run.Round1Score.HasValue && run.Round1Score.Value >= run.PassThreshold && !r1Eliminated;

            bool csDone = cs == null || cs.Status == 1;
            bool starDone = star == null || star.Status == 1;
            bool r2Started = cs != null || star != null;
            bool r2Finished = r2Started && csDone && starDone;
            bool r2Eliminated = (cs != null && csDone && (cs.OverallScore ?? 0) < 40)
                || (star != null && starDone && (star.OverallScore ?? 0) < 40);
            bool r2Passed = r2Finished && run.Round2Score.HasValue && run.Round2Score.Value >= run.PassThreshold && !r2Eliminated;

            int retriesLeft = Math.Max(0, run.MaxRetries - run.RetriesUsed);
            bool canRetry = run.Status != InterviewRun.StatusPassed && retriesLeft > 0
                && ((r1Finished && !r1Passed && run.CurrentRound == 1) || (r2Finished && !r2Passed && run.CurrentRound == 2));

            object? MapStep(InterviewSession? s, string label, string actionName)
            {
                if (s == null) return null;
                int qCount = s.Messages.Count(m => m.Role == "interviewer");
                int timeLimitSec = 600;
                if (!string.IsNullOrWhiteSpace(s.AiEvaluation))
                {
                    var mMax = System.Text.RegularExpressions.Regex.Match(s.AiEvaluation, @"MaxQuestions:(\d+)");
                    if (mMax.Success && int.TryParse(mMax.Groups[1].Value, out int parsedMax) && parsedMax > 0)
                        qCount = parsedMax;
                    var mTime = System.Text.RegularExpressions.Regex.Match(s.AiEvaluation, @"TimeLimit:(\d+)");
                    if (mTime.Success && int.TryParse(mTime.Groups[1].Value, out int parsedSec) && parsedSec > 0)
                        timeLimitSec = parsedSec;
                }
                int durationMin = Math.Max(1, (int)Math.Ceiling(timeLimitSec / 60.0));
                string baseUrl = Url.Action(actionName, "Interview", new { sessionId = s.SessionID }) ?? $"/Interview/{actionName}?sessionId={s.SessionID}";
                string shellUrl = baseUrl.Contains('?') ? $"{baseUrl}&inShell=1" : $"{baseUrl}?inShell=1";
                return new
                {
                    sessionId = s.SessionID,
                    label,
                    url = shellUrl,
                    done = s.Status == 1,
                    score = s.OverallScore,
                    questionCount = Math.Max(1, qCount),
                    durationMinutes = durationMin
                };
            }

            string trackKey = AdaptiveLevelService.ResolveTrackKey(run.TargetTrackKey, null, run.TargetRole);
            var weakNotes = ExtractWeakStudyNotesFromSessions(new[] { quiz, code, cs });

            string statusStr = run.Status == InterviewRun.StatusPassed
                ? "passed"
                : (run.Status == InterviewRun.StatusFailed ? "failed" : "in_progress");

            return Ok(new
            {
                success = true,
                runId = run.Id,
                status = statusStr,
                currentRound = (int)run.CurrentRound,
                passThreshold = run.PassThreshold,
                round1Score = run.Round1Score,
                round2Score = run.Round2Score,
                finalScore = run.FinalScore,
                r1Finished,
                r1Passed,
                r2Started,
                r2Finished,
                r2Passed,
                canRetry,
                retriesLeft,
                trackKey,
                difficultyLevel = (int)(run.DifficultyLevel is >= 1 and <= 3 ? run.DifficultyLevel : (byte)1),
                quiz = MapStep(quiz, "Trắc nghiệm IT", nameof(PracticeQuiz)),
                code = MapStep(code, "Code & Săn lỗi", nameof(PracticeCode)),
                caseStudy = MapStep(cs, "Tình huống IT", nameof(PracticeCaseStudy)),
                starChat = MapStep(star, "Tự luận AI 1-1", nameof(PracticeChat)),
                weakStudyNotes = weakNotes.Select(n => new
                {
                    topic = n.Topic,
                    explanation = n.Explanation,
                    sourceName = n.SourceName,
                    sourceUrl = n.SourceUrl
                }).ToList()
            });
        }

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartRound2(int id)
        {
            int userId = CurrentUserId;
            var run = await _context.InterviewRuns.FirstOrDefaultAsync(r => r.Id == id && r.UserID == userId);
            if (run == null) return NotFound(new { success = false, message = "Không tìm thấy phiên 2 vòng." });

            var r1Sessions = await _context.InterviewSessions
                .AsNoTracking()
                .Where(s => s.RunId == run.Id && s.RoundNumber == 1 && s.UserID == userId)
                .OrderByDescending(s => s.SessionID)
                .ToListAsync();
            var r1Quiz = r1Sessions.FirstOrDefault(s => s.InterviewType == 1);
            var r1Code = r1Sessions.FirstOrDefault(s => s.InterviewType == 3);
            bool r1Eliminated = (r1Quiz != null && (r1Quiz.OverallScore ?? 0) < 40)
                || (r1Code != null && (r1Code.OverallScore ?? 0) < 40);

            if (!run.Round1Score.HasValue || run.Round1Score.Value < run.PassThreshold || r1Eliminated)
            {
                return BadRequest(new { success = false, message = $"Cần đạt ≥ {run.PassThreshold}% ở Vòng 1 (không bài liệt < 40đ) để mở Vòng 2." });
            }

            bool hasActiveR2 = await _context.InterviewSessions
                .AnyAsync(s => s.RunId == run.Id && s.RoundNumber == 2 && s.Status == 0);
            if (hasActiveR2)
            {
                return Ok(new { success = true, redirectUrl = Url.Action(nameof(Run), new { id = run.Id }) });
            }

            var ivCfg = await GetInterviewConfigAsync();
            (int CaseCnt, int StarCnt) plan = (ivCfg.CaseQuestionCount, ivCfg.StarQuestionCount);
            if (_cache != null && _cache.TryGetValue($"iv_run_v2_plan:{run.Id}", out (int CaseCnt, int StarCnt) cached))
            {
                plan = cached;
            }
            await CreateRound2SessionsForRunAsync(run, plan.CaseCnt, plan.StarCnt, ivCfg);
            return Ok(new { success = true, redirectUrl = Url.Action(nameof(Run), new { id = run.Id }) });
        }

        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RetryRound(int id)
        {
            int userId = CurrentUserId;
            var run = await _context.InterviewRuns.FirstOrDefaultAsync(r => r.Id == id && r.UserID == userId);
            if (run == null) return NotFound(new { success = false, message = "Không tìm thấy phiên 2 vòng." });
            if (run.Status == InterviewRun.StatusPassed) return BadRequest(new { success = false, message = "Phiên phỏng vấn đã đạt." });
            if (run.RetriesUsed >= run.MaxRetries) return BadRequest(new { success = false, message = $"Bạn đã dùng hết {run.MaxRetries} lượt làm lại." });

            var ivCfg = await GetInterviewConfigAsync();
            var resume = run.ResumeID.HasValue ? await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == run.ResumeID.Value && r.UserID == userId) : null;
            string bankCtx = resume != null
                ? BuildBankMatchingContext(resume, _resumeDataExtractor.ExtractProfile(resume).Skills, run.TargetRole, _resumeDataExtractor.ExtractProfile(resume))
                : run.TargetRole;

            run.RetriesUsed += 1;
            run.Status = InterviewRun.StatusInProgress;
            run.CompletedAt = null;

            if (run.CurrentRound == 1)
            {
                run.Round1Score = null;
                await _context.SaveChangesAsync();
                (int QuizCnt, int CodeCnt) v1Plan = (ivCfg.QuizQuestionCount, ivCfg.CodeQuestionCount);
                if (_cache != null && _cache.TryGetValue($"iv_run_v1_plan:{run.Id}", out (int QuizCnt, int CodeCnt) cachedV1))
                {
                    v1Plan = cachedV1;
                }
                await CreateRound1SessionsForRunAsync(run, bankCtx, v1Plan.QuizCnt, v1Plan.CodeCnt, ivCfg);
            }
            else
            {
                run.Round2Score = null;
                run.FinalScore = null;
                await _context.SaveChangesAsync();
                (int CaseCnt, int StarCnt) v2Plan = (ivCfg.CaseQuestionCount, ivCfg.StarQuestionCount);
                if (_cache != null && _cache.TryGetValue($"iv_run_v2_plan:{run.Id}", out (int CaseCnt, int StarCnt) cachedV2))
                {
                    v2Plan = cachedV2;
                }
                await CreateRound2SessionsForRunAsync(run, v2Plan.CaseCnt, v2Plan.StarCnt, ivCfg);
            }

            return Ok(new { success = true, redirectUrl = Url.Action(nameof(Run), new { id = run.Id }) });
        }

        private async Task CreateRound1SessionsForRunAsync(InterviewRun run, string bankCtx, int quizCount, int codeCount, InterviewConfig ivCfg)
        {
            int? resumeId = run.ResumeID is > 0 ? run.ResumeID : null;

            byte diffLvl = run.DifficultyLevel is >= 1 and <= 3 ? run.DifficultyLevel : (byte)1;
            string trackKey = AdaptiveLevelService.ResolveTrackKey(run.TargetTrackKey, null, run.TargetRole);

            if (quizCount > 0)
            {
                int safeQuiz = Math.Clamp(quizCount, 1, Math.Max(1, _questionBankService.McqPoolCount));
                int quizSecs = Math.Max(60, (int)Math.Ceiling(safeQuiz * ivCfg.QuizMinutesPerQuestion) * 60);
                var picked = _questionBankService.SelectQuizQuestions(safeQuiz, bankCtx, out _, diffLvl, trackKey);
                var qSession = new InterviewSession
                {
                    UserID = run.UserID,
                    JobID = run.JobID,
                    ResumeID = resumeId,
                    InterviewType = 1,
                    RunId = run.Id,
                    RoundNumber = 1,
                    Status = 0,
                    CreatedAt = DateTime.Now,
                    AiEvaluation = $"TimeLimit:{quizSecs}|Diagnostic:|Level:{diffLvl}|Track:{trackKey}"
                };
                _context.InterviewSessions.Add(qSession);
                await _context.SaveChangesAsync();

                int qIdx = 1;
                foreach (var q in picked)
                {
                    string feedbackJson = JsonSerializer.Serialize(new QuizFeedbackMetadata
                    {
                        V = 1,
                        Topic = !string.IsNullOrWhiteSpace(q.Topic) ? q.Topic.Trim() : "Kiến thức chuyên môn",
                        Explanation = !string.IsNullOrWhiteSpace(q.Explanation) ? q.Explanation.Trim() : "Đáp án đúng theo chuẩn kỹ thuật chuyên ngành.",
                        QuestionItemId = q.QuestionItemId,
                        BankId = q.BankId,
                        SourceName = q.SourceName,
                        SourceUrl = q.SourceUrl,
                        BloomLevel = q.BloomLevel
                    });
                    _context.InterviewMessages.Add(new InterviewMessage
                    {
                        SessionID = qSession.SessionID,
                        Role = "interviewer",
                        Content = q.Question.Trim(),
                        ChoicesJson = JsonSerializer.Serialize(q.Options),
                        SelectedAnswer = q.CorrectAnswer.Trim().ToUpperInvariant(),
                        Feedback = feedbackJson,
                        AiProvider = $"IT MCQ Bank (Bậc {AdaptiveLevelService.GetLevelLabel(diffLvl)})",
                        CreatedAt = DateTime.Now.AddSeconds(qIdx)
                    });
                    qIdx++;
                }
                await _context.SaveChangesAsync();
            }

            if (codeCount > 0)
            {
                int safeCode = Math.Clamp(codeCount, 1, Math.Max(1, _questionBankService.CodeAndBugHuntPoolCount));
                int codeSecs = Math.Max(300, (int)Math.Ceiling(safeCode * ivCfg.CodeMinutesPerQuestion) * 60);
                var items = _questionBankService.SelectCodeAndBugHuntItems(safeCode, bankCtx, out _, diffLvl, trackKey);
                var cSession = new InterviewSession
                {
                    UserID = run.UserID,
                    JobID = run.JobID,
                    ResumeID = resumeId,
                    InterviewType = 3,
                    RunId = run.Id,
                    RoundNumber = 1,
                    Status = 0,
                    CreatedAt = DateTime.Now,
                    AiEvaluation = $"MaxQuestions:{items.Count}|TimeLimit:{codeSecs}|Level:{diffLvl}|Track:{trackKey}"
                };
                _context.InterviewSessions.Add(cSession);
                await _context.SaveChangesAsync();

                int cIdx = 1;
                foreach (var item in items)
                {
                    _context.InterviewMessages.Add(new InterviewMessage
                    {
                        SessionID = cSession.SessionID,
                        Role = "interviewer",
                        Content = item.Title,
                        ChoicesJson = JsonSerializer.Serialize(item),
                        AiProvider = "offline_bank",
                        CreatedAt = DateTime.Now.AddSeconds(cIdx)
                    });
                    cIdx++;
                }
                await _context.SaveChangesAsync();
            }
        }

        private async Task CreateRound2SessionsForRunAsync(InterviewRun run, int caseCount, int starCount, InterviewConfig ivCfg)
        {
            int? resumeId = run.ResumeID is > 0 ? run.ResumeID : null;

            byte diffLvl = run.DifficultyLevel is >= 1 and <= 3 ? run.DifficultyLevel : (byte)1;
            string trackKey = AdaptiveLevelService.ResolveTrackKey(run.TargetTrackKey, null, run.TargetRole);

            var resume = resumeId.HasValue
                ? await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == resumeId.Value && r.UserID == run.UserID)
                : null;
            string bankCtx = resume != null
                ? BuildBankMatchingContext(resume, _resumeDataExtractor.ExtractProfile(resume).Skills, run.TargetRole, _resumeDataExtractor.ExtractProfile(resume))
                : run.TargetRole;

            int safeCase = Math.Clamp(caseCount, 1, Math.Max(1, _questionBankService.CaseStudyPoolCount));
            int caseSecs = Math.Max(300, (int)Math.Ceiling(safeCase * ivCfg.CaseMinutesPerQuestion) * 60);
            var scenarios = _questionBankService.SelectCaseStudyItems(safeCase, bankCtx, out _, diffLvl, trackKey);
            var csSession = new InterviewSession
            {
                UserID = run.UserID,
                JobID = run.JobID,
                ResumeID = resumeId,
                InterviewType = 4,
                RunId = run.Id,
                RoundNumber = 2,
                Status = 0,
                CreatedAt = DateTime.Now,
                AiEvaluation = $"MaxQuestions:{scenarios.Count}|TimeLimit:{caseSecs}|Level:{diffLvl}|Track:{trackKey}"
            };
            _context.InterviewSessions.Add(csSession);
            await _context.SaveChangesAsync();

            int csIdx = 1;
            foreach (var sc in scenarios)
            {
                _context.InterviewMessages.Add(new InterviewMessage
                {
                    SessionID = csSession.SessionID,
                    Role = "interviewer",
                    Content = sc.Title,
                    ChoicesJson = JsonSerializer.Serialize(sc),
                    AiProvider = "offline_bank",
                    CreatedAt = DateTime.Now.AddSeconds(csIdx)
                });
                csIdx++;
            }
            await _context.SaveChangesAsync();

            int safeStar = Math.Clamp(starCount, 1, Math.Max(1, ivCfg.StarMaxQuestionCount));
            int starSecs = Math.Max(300, (int)Math.Ceiling(safeStar * ivCfg.StarMinutesPerQuestion) * 60);
            var starSession = new InterviewSession
            {
                UserID = run.UserID,
                JobID = run.JobID,
                ResumeID = resumeId,
                InterviewType = 0,
                RunId = run.Id,
                RoundNumber = 2,
                Status = 0,
                CreatedAt = DateTime.Now,
                AiEvaluation = $"MaxQuestions:{safeStar}|TimeLimit:{starSecs}|Job:{run.TargetRole}|Level:{diffLvl}|Track:{trackKey}"
            };
            _context.InterviewSessions.Add(starSession);
            await _context.SaveChangesAsync();

            // SMARTCV-79: Dùng ngay bộ câu STAR đã sinh ngầm lúc đang thi Vòng 1 (0 giây chờ); nếu chưa xong dùng fallback & sinh ngầm câu 2..N
            List<PlannedStarQuestion> plannedQs;
            string starProvider;
            if (_interviewAiBg != null && _interviewAiBg.TryGetPrefetchedRunQuestions(run.Id, out var prefetched) && prefetched != null && prefetched.Questions.Count > 0)
            {
                plannedQs = prefetched.Questions.Take(safeStar).ToList();
                starProvider = prefetched.Provider;
            }
            else
            {
                plannedQs = StarEvaluationCalibrator.BuildFallbackInterviewQuestions(run.TargetRole, safeStar, diffLvl)
                    .Select(x => new PlannedStarQuestion(x.Topic, x.Question))
                    .ToList();
                starProvider = "smart_fallback";
            }

            _interviewAiBg?.SetSessionPlannedQuestions(starSession.SessionID, plannedQs, starProvider);

            var firstPlanned = plannedQs[0];
            string formattedFirstQ = $"[TARGET_SKILL:{firstPlanned.Topic}|TYPE:technical]\n{firstPlanned.Question}\n\n💡 Gợi ý trả lời theo STAR: Nêu rõ Bối cảnh (S), Nhiệm vụ (T), Hành động kỹ thuật đã làm (A), và Kết quả đo lường (R).";

            _context.InterviewMessages.Add(new InterviewMessage
            {
                SessionID = starSession.SessionID,
                Role = "interviewer",
                Content = formattedFirstQ,
                ChoicesJson = firstPlanned.CodeContext != null
                    ? Newtonsoft.Json.JsonConvert.SerializeObject(new { codeEvidence = firstPlanned.CodeContext })
                    : null,
                AiProvider = starProvider,
                CreatedAt = DateTime.Now
            });
            run.CurrentRound = 2;
            await _context.SaveChangesAsync();
        }

        /// <summary>
        /// Tổng hợp điểm Vòng 1 (40% Quiz + 60% Code), Vòng 2 (40% Case + 60% STAR) và FinalScore (40% V1 + 60% V2),
        /// chống điểm liệt < 40, lưu WeakTopicsJson & EmotionSummaryJson.
        /// </summary>
        public async Task UpdateRunProgressAsync(int runId)
        {
            var run = await _context.InterviewRuns.FirstOrDefaultAsync(r => r.Id == runId);
            if (run == null) return;

            var sessions = await _context.InterviewSessions
                .Include(s => s.Messages)
                .Where(s => s.RunId == runId)
                .OrderByDescending(s => s.SessionID)
                .ToListAsync();

            var latestQuiz = sessions.FirstOrDefault(s => s.RoundNumber == 1 && s.InterviewType == 1);
            var latestCode = sessions.FirstOrDefault(s => s.RoundNumber == 1 && s.InterviewType == 3);
            var latestCase = sessions.FirstOrDefault(s => s.RoundNumber == 2 && s.InterviewType == 4);
            var latestStar = sessions.FirstOrDefault(s => s.RoundNumber == 2 && s.InterviewType == 0);

            var weakTopics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void CollectWeak(InterviewSession? s)
            {
                if (s == null || s.Status != 1) return;
                foreach (var m in s.Messages.Where(x => x.Score.HasValue && x.Score.Value < run.PassThreshold))
                {
                    if (s.InterviewType == 1 && !string.IsNullOrWhiteSpace(m.Feedback))
                    {
                        try
                        {
                            var meta = JsonSerializer.Deserialize<QuizFeedbackMetadata>(m.Feedback);
                            if (!string.IsNullOrWhiteSpace(meta?.Topic) && meta.Topic.Length <= 60)
                                weakTopics.Add(meta.Topic.Trim());
                        }
                        catch { }
                    }
                    else if ((s.InterviewType == 3 || s.InterviewType == 4) && !string.IsNullOrWhiteSpace(m.Content) && m.Content.Length <= 60)
                    {
                        weakTopics.Add(m.Content.Trim());
                    }
                }
            }

            bool quizDone = latestQuiz == null || latestQuiz.Status == 1;
            bool codeDone = latestCode == null || latestCode.Status == 1;
            if (quizDone && codeDone && (latestQuiz != null || latestCode != null))
            {
                int qScore = latestQuiz?.OverallScore ?? 0;
                int cScore = latestCode?.OverallScore ?? 0;
                int r1Score = (latestQuiz != null && latestCode != null)
                    ? (int)Math.Round(qScore * 0.40 + cScore * 0.60)
                    : (latestQuiz?.OverallScore ?? latestCode?.OverallScore ?? 0);
                bool r1Eliminated = (latestQuiz != null && qScore < 40) || (latestCode != null && cScore < 40);
                bool r1Passed = r1Score >= run.PassThreshold && !r1Eliminated;

                run.Round1Score = r1Score;
                CollectWeak(latestQuiz);
                CollectWeak(latestCode);

                if (r1Passed)
                {
                    if (run.CurrentRound < 2) run.CurrentRound = 2;
                }
                else if (run.RetriesUsed >= run.MaxRetries)
                {
                    run.Status = InterviewRun.StatusFailed;
                    run.FinalScore = r1Score;
                    run.CompletedAt = DateTime.Now;
                }
            }

            bool caseDone = latestCase == null || latestCase.Status == 1;
            bool starDone = latestStar == null || latestStar.Status == 1;
            if (caseDone && starDone && (latestCase != null || latestStar != null))
            {
                int csScore = latestCase?.OverallScore ?? 0;
                int stScore = latestStar?.OverallScore ?? 0;
                int r2Score = (latestCase != null && latestStar != null)
                    ? (int)Math.Round(csScore * 0.40 + stScore * 0.60)
                    : (latestStar?.OverallScore ?? latestCase?.OverallScore ?? 0);
                bool r2Eliminated = (latestCase != null && csScore < 40) || (latestStar != null && stScore < 40);
                bool r2Passed = r2Score >= run.PassThreshold && !r2Eliminated;

                run.Round2Score = r2Score;
                if (latestStar != null && latestStar.Status == 1)
                {
                    var emSummary = _emotionDeliveryService.BuildSessionSummary(latestStar.Messages);
                    if (emSummary != null && emSummary.TotalSamples > 0)
                    {
                        run.EmotionSummaryJson = JsonSerializer.Serialize(emSummary);
                    }
                }
                CollectWeak(latestCase);
                CollectWeak(latestStar);

                int finalScore = (int)Math.Round((run.Round1Score ?? r2Score) * 0.40 + r2Score * 0.60);
                if (r2Passed)
                {
                    run.Status = InterviewRun.StatusPassed;
                    run.FinalScore = finalScore;
                    run.CompletedAt = DateTime.Now;
                }
                else if (run.RetriesUsed >= run.MaxRetries)
                {
                    run.Status = InterviewRun.StatusFailed;
                    run.FinalScore = finalScore;
                    run.CompletedAt = DateTime.Now;
                }
            }

            run.WeakTopicsJson = JsonSerializer.Serialize(weakTopics.Take(10).ToList());
            await _context.SaveChangesAsync();

            // SMARTCV-81: Tự động tính thăng/lùi bậc năng lực thích ứng 3 cấp ngay khi Phiên 2 Vòng kết thúc (idempotent)
            if (_adaptiveLevelService != null && (run.Status == InterviewRun.StatusPassed || run.Status == InterviewRun.StatusFailed))
            {
                await _adaptiveLevelService.ApplyCompletedRunAsync(run);
            }
        }

        // =========================================================================
        // SMARTCV-79: POLLING TRẠNG THÁI CHẤM STAR CHẠY NGẦM (CHỐNG IDOR)
        // =========================================================================

        [HttpGet("/Interview/ChatStatus/{sessionId:int}")]
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> ChatStatus(int sessionId)
        {
            int userId = CurrentUserId;
            var session = await _context.InterviewSessions.AsNoTracking()
                .Include(s => s.Messages)
                .FirstOrDefaultAsync(s => s.SessionID == sessionId && s.UserID == userId);

            if (session == null) return NotFound(new { success = false, message = "Không tìm thấy phiên phỏng vấn." });

            var candidateMsgs = session.Messages
                .Where(m => m.Role == "candidate")
                .OrderBy(m => m.CreatedAt)
                .ToList();

            int pendingCount = candidateMsgs.Count(m => !m.Score.HasValue);

            return Ok(new
            {
                success = true,
                sessionId = session.SessionID,
                status = session.Status,
                overallScore = session.OverallScore,
                pendingCount,
                gradedMessages = candidateMsgs.Where(m => m.Score.HasValue).Select(m => new
                {
                    messageId = m.MessageID,
                    score = m.Score,
                    s = m.StarSituationScore,
                    t = m.StarTaskScore,
                    a = m.StarActionScore,
                    r = m.StarResultScore,
                    feedback = m.Feedback,
                    aiProvider = m.AiProvider
                }).ToList()
            });
        }

        // =========================================================================
        // SMARTCV-81: ÔN NHANH 5 CÂU CHỦ ĐỀ YẾU & LỘ TRÌNH 7 NGÀY CÁ NHÂN HÓA AI
        // =========================================================================

        [HttpPost("/Interview/StartWeakTopicDrill")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartWeakTopicDrill([FromBody] StartWeakTopicDrillRequest? req)
        {
            int userId = CurrentUserId;
            req ??= new StartWeakTopicDrillRequest();

            var weakTopics = new List<string>(req.WeakTopics ?? new List<string>());
            var excludeKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string trackKey = req.TrackKey ?? string.Empty;
            byte targetLevel = req.TargetLevel is >= 1 and <= 3 ? req.TargetLevel.Value : (byte)1;
            int resumeId = req.ResumeId ?? 0;

            if (req.RunId.HasValue && req.RunId.Value > 0)
            {
                var run = await _context.InterviewRuns.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Id == req.RunId.Value && r.UserID == userId);
                if (run != null)
                {
                    if (resumeId <= 0) resumeId = run.ResumeID ?? 0;
                    if (string.IsNullOrWhiteSpace(trackKey)) trackKey = run.TargetTrackKey ?? AdaptiveLevelService.ResolveTrackKey(null, null, run.TargetRole);
                    targetLevel = run.DifficultyLevel is >= 1 and <= 3 ? run.DifficultyLevel : targetLevel;

                    if (weakTopics.Count == 0 && !string.IsNullOrWhiteSpace(run.WeakTopicsJson))
                    {
                        try { weakTopics = JsonSerializer.Deserialize<List<string>>(run.WeakTopicsJson) ?? new List<string>(); } catch { }
                    }

                    // Né các câu vừa thi trong phiên này
                    var prevQuizMsgs = await _context.InterviewSessions.AsNoTracking()
                        .Where(s => s.RunId == run.Id && s.InterviewType == 1 && s.UserID == userId)
                        .SelectMany(s => s.Messages.Where(m => m.Role == "interviewer"))
                        .Select(m => m.Feedback)
                        .ToListAsync();
                    foreach (var fb in prevQuizMsgs)
                    {
                        if (string.IsNullOrWhiteSpace(fb)) continue;
                        try
                        {
                            var meta = JsonSerializer.Deserialize<QuizFeedbackMetadata>(fb);
                            if (!string.IsNullOrWhiteSpace(meta?.BankId)) excludeKeys.Add(meta.BankId);
                        }
                        catch { }
                    }
                }
            }

            if (resumeId <= 0)
            {
                resumeId = await _context.Resumes.AsNoTracking()
                    .Where(r => r.UserID == userId)
                    .OrderByDescending(r => r.UpdatedAt)
                    .Select(r => r.ResumeID)
                    .FirstOrDefaultAsync();
            }

            if (string.IsNullOrWhiteSpace(trackKey)) trackKey = "dotnet";
            var questions = _questionBankService.SelectWeakTopicDrillQuestions(weakTopics, trackKey, excludeKeys, count: 5, targetLevel: targetLevel);
            if (questions.Count == 0)
            {
                return BadRequest(new { success = false, message = "Chưa có đủ câu hỏi trong kho đề để tạo bài ôn nhanh." });
            }

            string dayTag = req.RoadmapDay is >= 1 and <= 7 ? $"|RoadmapDay:{req.RoadmapDay.Value}" : "";
            string runTag = req.RunId is > 0 ? $"|DrillRun:{req.RunId.Value}" : "";

            var session = new InterviewSession
            {
                UserID = userId,
                ResumeID = resumeId > 0 ? resumeId : null,
                InterviewType = 1,
                Status = 0,
                CreatedAt = DateTime.Now,
                AiEvaluation = $"TimeLimit:300|Source:drill|Track:{trackKey}|Level:{targetLevel}{dayTag}{runTag}"
            };
            _context.InterviewSessions.Add(session);
            await _context.SaveChangesAsync();

            int qIdx = 1;
            foreach (var q in questions)
            {
                string feedbackJson = JsonSerializer.Serialize(new QuizFeedbackMetadata
                {
                    V = 1,
                    Topic = !string.IsNullOrWhiteSpace(q.Topic) ? q.Topic.Trim() : "Ôn tập chủ đề yếu",
                    Explanation = !string.IsNullOrWhiteSpace(q.Explanation) ? q.Explanation.Trim() : "Xem giải thích kỹ thuật.",
                    QuestionItemId = q.QuestionItemId,
                    BankId = q.BankId,
                    SourceName = q.SourceName,
                    SourceUrl = q.SourceUrl,
                    BloomLevel = q.BloomLevel
                });
                _context.InterviewMessages.Add(new InterviewMessage
                {
                    SessionID = session.SessionID,
                    Role = "interviewer",
                    Content = q.Question.Trim(),
                    ChoicesJson = JsonSerializer.Serialize(q.Options),
                    SelectedAnswer = q.CorrectAnswer.Trim().ToUpperInvariant(),
                    Feedback = feedbackJson,
                    AiProvider = "Weak-Topic Drill (5 câu)",
                    CreatedAt = DateTime.Now.AddSeconds(qIdx)
                });
                qIdx++;
            }
            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                sessionId = session.SessionID,
                redirectUrl = Url.Action(nameof(PracticeQuiz), new { sessionId = session.SessionID })
            });
        }

        [HttpPost("/Interview/GenerateStudyPlanAi/{runId:int}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateStudyPlanAi(int runId)
        {
            int userId = CurrentUserId;
            var recentRuns = await _context.InterviewRuns.AsNoTracking()
                .Where(r => r.UserID == userId)
                .OrderByDescending(r => r.StartedAt)
                .Take(10)
                .ToListAsync();

            var targetRun = runId > 0
                ? recentRuns.FirstOrDefault(r => r.Id == runId)
                : recentRuns.FirstOrDefault();

            int latestRunId = targetRun?.Id ?? (recentRuns.FirstOrDefault()?.Id ?? 0);
            string cacheKey = $"iv_user_ai_roadmap:{userId}:{latestRunId}";

            if (_cache != null && _cache.TryGetValue(cacheKey, out StudyRoadmapPayload? cachedPlan) && cachedPlan != null)
            {
                return Ok(new { success = true, cached = true, plan = cachedPlan });
            }

            var ivCfg = await GetInterviewConfigAsync();
            var unified = await BuildUnifiedStudentRoadmapAsync(userId, recentRuns, ivCfg);
            var resources = unified.Resources;

            string levelName = AdaptiveLevelService.GetLevelLabel(unified.TargetLevel);
            string topicsText = unified.ActiveWeakTopics.Count > 0 ? string.Join(", ", unified.ActiveWeakTopics.Take(8)) : "Kiến thức chuyên ngành cốt lõi";
            string resText = resources.Count > 0
                ? string.Join("\n", resources.Take(5).Select(r => $"- {r.Title}: {r.Url}"))
                : "";

            string sysPrompt = @"Bạn là Cố vấn học tập CNTT. Hãy lập Lộ trình ôn tập ĐÚNG 7 NGÀY thực tế, súc tích bằng tiếng Việt giúp ứng viên khắc phục đúng các chủ đề còn yếu.
QUY TẮC:
- Mỗi ngày gồm tiêu đề ngắn, chủ đề trọng tâm, 2-3 nhiệm vụ hành động cụ thể (30-45 phút/ngày).
- Chỉ gắn URL tài liệu có trong danh sách tài liệu chính thống cung cấp bên dưới (tuyệt đối không bịa link hỏng).
- CHỈ trả về đúng 1 JSON hợp lệ:
{
  ""summary"": ""Tóm tắt mục tiêu 7 ngày (1-2 câu)"",
  ""days"": [
    { ""dayNumber"": 1, ""title"": ""..."", ""focusTopic"": ""..."", ""estimatedMinutes"": 35, ""tasks"": [""..."", ""...""], ""resourceTitle"": ""..."", ""resourceUrl"": ""https://..."" }
  ]
}";
            string userPrompt = $@"Vị trí mục tiêu: {unified.TargetRole}
Bậc năng lực hiện tại: {levelName} (Mức {unified.TargetLevel}/3)
Các chủ đề còn yếu ưu tiên vá: {topicsText}
Các chủ đề đã khắc phục: {(unified.ResolvedTopics.Count > 0 ? string.Join(", ", unified.ResolvedTopics.Take(5)) : "Chưa có")}
{(string.IsNullOrWhiteSpace(resText) ? "" : $"Nguồn tài liệu chính thống:\n{resText}")}";

            bool isProUser = User.IsInRole("Admin") || await _context.Users.AsNoTracking().Where(u => u.UserID == userId).Select(u => u.IsPro).FirstOrDefaultAsync();
            var aiRes = await _aiService.GenerateContentWithMetadataAsync(userPrompt, isPro: isProUser, systemInstruction: sysPrompt, temperature: 0.35, responseJson: true);
            if (aiRes.IsError || string.IsNullOrWhiteSpace(aiRes.Content))
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "AI đang tạm bận, bạn vẫn có thể sử dụng ngay Lộ trình 7 ngày chuẩn hóa có sẵn." });
            }

            try
            {
                string cleaned = CleanJson(aiRes.Content);
                using var doc = JsonDocument.Parse(cleaned);
                var root = doc.RootElement;
                if (!root.TryGetProperty("days", out var daysEl) || daysEl.ValueKind != JsonValueKind.Array || daysEl.GetArrayLength() < 3)
                    return BadRequest(new { success = false, message = "AI chưa sinh đủ danh sách 7 ngày ôn tập." });

                var validUrls = new HashSet<string>(resources.Select(r => r.Url), StringComparer.OrdinalIgnoreCase);
                var days = new List<StudyRoadmapDayItem>();
                int dIdx = 1;
                foreach (var d in daysEl.EnumerateArray())
                {
                    if (days.Count >= 7 || d.ValueKind != JsonValueKind.Object) break;
                    string title = d.TryGetProperty("title", out var tp) ? (tp.GetString() ?? $"Ngày {dIdx}").Trim() : $"Ngày {dIdx}";
                    string focus = d.TryGetProperty("focusTopic", out var fp) ? (fp.GetString() ?? topicsText).Trim() : topicsText;
                    int mins = d.TryGetProperty("estimatedMinutes", out var mp) && mp.ValueKind == JsonValueKind.Number ? Math.Clamp(mp.GetInt32(), 15, 90) : 35;
                    var tasks = new List<string>();
                    if (d.TryGetProperty("tasks", out var tArr) && tArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var tk in tArr.EnumerateArray())
                        {
                            string? tv = tk.GetString()?.Trim();
                            if (!string.IsNullOrWhiteSpace(tv)) tasks.Add(tv);
                        }
                    }
                    if (tasks.Count == 0) continue;

                    string? rUrl = d.TryGetProperty("resourceUrl", out var ru) ? ru.GetString()?.Trim() : null;
                    string? rTitle = d.TryGetProperty("resourceTitle", out var rt) ? rt.GetString()?.Trim() : null;
                    if (string.IsNullOrWhiteSpace(rUrl) || !validUrls.Contains(rUrl))
                    {
                        var fb = resources.Count > 0 ? resources[(dIdx - 1) % resources.Count] : null;
                        rUrl = fb?.Url;
                        rTitle = fb?.Title;
                    }

                    days.Add(new StudyRoadmapDayItem
                    {
                        DayNumber = dIdx++,
                        Title = title.Length > 120 ? title[..120] : title,
                        FocusTopic = focus.Length > 100 ? focus[..100] : focus,
                        EstimatedMinutes = mins,
                        Tasks = tasks.Take(4).ToList(),
                        ResourceTitle = rTitle,
                        ResourceUrl = rUrl
                    });
                }

                if (days.Count < 3)
                    return BadRequest(new { success = false, message = "Lộ trình AI trả về chưa đủ nội dung." });

                var plan = new StudyRoadmapPayload
                {
                    Source = "ai_personalized",
                    Provider = string.IsNullOrWhiteSpace(aiRes.ProviderLabel) ? "AI Gateway" : aiRes.ProviderLabel,
                    Summary = root.TryGetProperty("summary", out var sp) && !string.IsNullOrWhiteSpace(sp.GetString())
                        ? sp.GetString()!.Trim()
                        : $"Lộ trình 7 ngày cá nhân hóa bởi AI cho {unified.TargetRole}.",
                    Days = days
                };

                _cache?.Set(cacheKey, plan, TimeSpan.FromHours(24));
                return Ok(new { success = true, cached = false, plan });
            }
            catch
            {
                return BadRequest(new { success = false, message = "Định dạng lộ trình AI chưa chuẩn, vui lòng thử lại." });
            }
        }

        // =========================================================================
        // SMARTCV-82: BÁO LỖI CÂU HỎI TỪ 3 PHÒNG THI (>= 3 USER KHÁC NHAU -> NEEDS_REVIEW)
        // =========================================================================

        [HttpPost("/Interview/ReportQuestion")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReportQuestion([FromBody] ReportQuestionRequest? req)
        {
            if (req == null) return BadRequest(new { success = false, message = "Yêu cầu báo lỗi không hợp lệ." });

            int userId = CurrentUserId;
            string detail = (req.Detail ?? string.Empty).Trim();
            if (detail.Length < 5)
                return BadRequest(new { success = false, message = "Vui lòng mô tả ít nhất 5 ký tự để Quản trị viên dễ kiểm tra." });
            if (detail.Length > 500) detail = detail[..500];

            QuestionBankItem? item = null;
            if (req.QuestionItemId.HasValue && req.QuestionItemId.Value > 0)
            {
                item = await _context.QuestionBankItems.FirstOrDefaultAsync(x => x.Id == req.QuestionItemId.Value);
            }
            if (item == null && !string.IsNullOrWhiteSpace(req.BankKey))
            {
                string bk = req.BankKey.Trim();
                item = await _context.QuestionBankItems.FirstOrDefaultAsync(x => x.ExternalKey == bk);
            }
            if (item == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy câu hỏi tương ứng trong Ngân hàng Đề." });
            }

            bool alreadyOpen = await _context.QuestionReports.AnyAsync(r =>
                r.QuestionItemId == item.Id && r.UserID == userId && r.Status == QuestionReport.StatusOpen);
            if (alreadyOpen)
            {
                return BadRequest(new { success = false, message = "Bạn đã gửi báo lỗi cho câu hỏi này trước đó. Quản trị viên đang kiểm tra." });
            }

            string reason = (req.Reason ?? "other").Trim().ToLowerInvariant();
            if (reason is not ("wrong_answer" or "ambiguous" or "outdated" or "typo" or "other"))
                reason = "other";

            _context.QuestionReports.Add(new QuestionReport
            {
                QuestionItemId = item.Id,
                SessionId = req.SessionId,
                UserID = userId,
                Reason = reason,
                Detail = detail,
                Status = QuestionReport.StatusOpen,
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            // Đếm số người dùng khác nhau báo lỗi đang mở: đạt >= 3 tự chuyển needs_review và rút ngay khỏi phòng thi
            int distinctOpenReporters = await _context.QuestionReports
                .Where(r => r.QuestionItemId == item.Id && r.Status == QuestionReport.StatusOpen)
                .Select(r => r.UserID)
                .Distinct()
                .CountAsync();

            item.ReportCount = distinctOpenReporters;
            bool autoHidden = false;
            if (distinctOpenReporters >= 3 && item.Status == QuestionBankItem.StatusApproved)
            {
                item.Status = QuestionBankItem.StatusNeedsReview;
                item.ReviewNote = $"Tự động rút khỏi phòng thi sau {distinctOpenReporters} báo lỗi từ ứng viên khác nhau.";
                autoHidden = true;
            }
            item.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            if (autoHidden)
            {
                await _questionBankService.ReloadFromDatabaseAsync(_context);
            }

            return Ok(new
            {
                success = true,
                autoHidden,
                reportCount = distinctOpenReporters,
                message = autoHidden
                    ? "Đã ghi nhận báo lỗi. Câu hỏi đạt ≥ 3 phản ánh nên hệ thống đã tạm rút khỏi phòng thi để Quản trị viên rà soát."
                    : "Đã gửi báo lỗi thành công. Cảm ơn bạn đã góp ý nâng cao chất lượng kho đề!"
            });
        }

        // =========================================================================
        // HELPER PRIVATE CHO LỘ TRÌNH 7 NGÀY HỢP NHẤT, BIỂU ĐỒ TIẾN BỘ & ÔN NHANH 30S
        // =========================================================================

        private async Task<UnifiedRoadmapSummaryDto> BuildUnifiedStudentRoadmapAsync(int userId, List<InterviewRun> recentRuns, InterviewConfig ivCfg)
        {
            var scoredRuns = recentRuns
                .Where(r => r.Round1Score.HasValue || r.Round2Score.HasValue || r.FinalScore.HasValue)
                .OrderBy(r => r.StartedAt) // từ cũ -> mới để tự tiến hóa gỡ bỏ chủ đề đã khắc phục
                .ToList();

            var latestRun = scoredRuns.LastOrDefault() ?? recentRuns.FirstOrDefault();
            string targetRole = latestRun?.TargetRole ?? "Kỹ sư Phần mềm CNTT";
            string trackKey = AdaptiveLevelService.ResolveTrackKey(latestRun?.TargetTrackKey, null, targetRole);
            byte targetLevel = latestRun != null && latestRun.DifficultyLevel is >= 1 and <= 3 ? latestRun.DifficultyLevel : (byte)1;

            var weakCounter = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var resolvedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var r in scoredRuns)
            {
                var rWeak = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (!string.IsNullOrWhiteSpace(r.WeakTopicsJson))
                {
                    try
                    {
                        var list = JsonSerializer.Deserialize<List<string>>(r.WeakTopicsJson);
                        if (list != null) foreach (var t in list.Where(x => !string.IsNullOrWhiteSpace(x))) rWeak.Add(t.Trim());
                    }
                    catch { }
                }

                // Nếu phiên mới đạt >= ngưỡng pass thì các chủ đề yếu cũ không còn xuất hiện trong phiên này được xem là đã khắc phục
                int rScore = r.FinalScore ?? r.Round2Score ?? r.Round1Score ?? 0;
                if (rScore >= ivCfg.PassThresholdPercent)
                {
                    foreach (var prevKey in weakCounter.Keys.ToList())
                    {
                        if (!rWeak.Contains(prevKey))
                        {
                            weakCounter.Remove(prevKey);
                            resolvedSet.Add(prevKey);
                        }
                    }
                }

                foreach (var w in rWeak)
                {
                    resolvedSet.Remove(w);
                    weakCounter[w] = weakCounter.GetValueOrDefault(w, 0) + 1;
                }
            }

            var activeWeak = weakCounter.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).Take(8).ToList();
            var resources = _questionBankService.GetStudyResourcesForTopics(activeWeak, 6, targetRole, trackKey);

            // Ưu tiên bản AI cá nhân hóa nếu đã cache cho (userId, latestRunId)
            StudyRoadmapPayload? roadmap = null;
            if (_cache != null && _cache.TryGetValue($"iv_user_ai_roadmap:{userId}:{latestRun?.Id ?? 0}", out StudyRoadmapPayload? aiPlan) && aiPlan != null)
            {
                roadmap = aiPlan;
            }
            roadmap ??= _questionBankService.BuildSevenDayRoadmap(activeWeak, resources, targetLevel, targetRole, ivCfg.LevelPromoteThreshold);

            return await Task.FromResult(new UnifiedRoadmapSummaryDto
            {
                LatestRunId = latestRun?.Id,
                TargetRole = targetRole,
                TrackKey = trackKey,
                TargetLevel = targetLevel,
                LevelLabel = AdaptiveLevelService.GetLevelLabel(targetLevel),
                TotalRunsAnalyzed = scoredRuns.Count,
                ActiveWeakTopics = activeWeak,
                ResolvedTopics = resolvedSet.Take(6).ToList(),
                Resources = resources,
                Roadmap = roadmap
            });
        }

        private static List<StudentProgressPointDto> BuildStudentProgressChartPoints(List<InterviewRun> recentRuns, List<InterviewSession> history)
        {
            // Ưu tiên vẽ riêng chuỗi Phiên 2 Vòng chính thức khi có >= 2 phiên đã có điểm; loại bỏ bài ôn nhanh (drill)
            var scoredRuns = recentRuns
                .Where(r => r.FinalScore.HasValue || r.Round1Score.HasValue)
                .OrderBy(r => r.StartedAt)
                .ToList();

            if (scoredRuns.Count >= 2)
            {
                int idx = 1;
                return scoredRuns.Select(r => new StudentProgressPointDto
                {
                    Label = $"Phiên #{idx++}",
                    DateLabel = r.StartedAt.ToString("dd/MM"),
                    Score = r.FinalScore ?? r.Round2Score ?? r.Round1Score ?? 0,
                    Kind = "multi_round"
                }).ToList();
            }

            var standaloneCompleted = history
                .Where(s => s.Status == 1
                    && s.OverallScore.HasValue
                    && !s.RunId.HasValue
                    && (string.IsNullOrEmpty(s.AiEvaluation) || !s.AiEvaluation.Contains("Source:drill", StringComparison.OrdinalIgnoreCase)))
                .OrderBy(s => s.CreatedAt)
                .TakeLast(10)
                .ToList();

            int sIdx = 1;
            return standaloneCompleted.Select(s => new StudentProgressPointDto
            {
                Label = $"Bài #{sIdx++}",
                DateLabel = s.CreatedAt.ToString("dd/MM"),
                Score = s.OverallScore ?? 0,
                Kind = "standalone"
            }).ToList();
        }

        private static List<WeakStudyNoteItem> ExtractWeakStudyNotesFromSessions(IEnumerable<InterviewSession?> sessions)
        {
            var notes = new List<WeakStudyNoteItem>();
            foreach (var s in sessions)
            {
                if (s == null || s.Status != 1) continue;
                if (s.InterviewType == 1)
                {
                    var interviewers = s.Messages.Where(m => m.Role == "interviewer").ToList();
                    var candidates = s.Messages.Where(m => m.Role == "candidate").ToList();
                    foreach (var q in interviewers)
                    {
                        var ans = candidates.FirstOrDefault(c => c.Feedback != null && c.Feedback.StartsWith($"QID:{q.MessageID}|"));
                        bool isWrong = ans == null || string.IsNullOrWhiteSpace(ans.SelectedAnswer)
                            || !ans.SelectedAnswer.Equals(q.SelectedAnswer, StringComparison.OrdinalIgnoreCase);
                        if (!isWrong || string.IsNullOrWhiteSpace(q.Feedback)) continue;

                        try
                        {
                            var meta = JsonSerializer.Deserialize<QuizFeedbackMetadata>(q.Feedback);
                            if (meta == null || string.IsNullOrWhiteSpace(meta.Explanation)) continue;
                            string qClip = q.Content.Length > 130 ? q.Content[..130] + "…" : q.Content;
                            notes.Add(new WeakStudyNoteItem
                            {
                                Topic = string.IsNullOrWhiteSpace(meta.Topic) ? "Trắc nghiệm IT" : meta.Topic,
                                QuestionSnippet = qClip,
                                Explanation = meta.Explanation,
                                SourceName = meta.SourceName,
                                SourceUrl = meta.SourceUrl
                            });
                        }
                        catch { }
                        if (notes.Count >= 6) return notes;
                    }
                }
                else if (s.InterviewType == 3)
                {
                    foreach (var m in s.Messages.Where(x => x.Role == "interviewer" && (x.Score ?? 0) < 70))
                    {
                        if (string.IsNullOrWhiteSpace(m.ChoicesJson)) continue;
                        try
                        {
                            var item = JsonSerializer.Deserialize<CodeChallengeStoredItem>(m.ChoicesJson);
                            string exp = item?.CodeJs?.Explanation ?? item?.CodePython?.Explanation ?? item?.CodeSql?.Explanation ?? item?.BugHunt?.Explanation ?? m.Feedback ?? "";
                            if (string.IsNullOrWhiteSpace(exp)) continue;
                            notes.Add(new WeakStudyNoteItem
                            {
                                Topic = item?.Title ?? m.Content,
                                QuestionSnippet = $"Điểm đạt: {m.Score ?? 0}/100 ({item?.Language})",
                                Explanation = exp,
                                SourceName = item?.SourceName,
                                SourceUrl = item?.SourceUrl
                            });
                        }
                        catch { }
                        if (notes.Count >= 6) return notes;
                    }
                }
            }
            return notes;
        }

        #endregion
    }
}

