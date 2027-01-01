using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;
using DoAnCS.Models;
using DoAnCS.Data; 
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using DoAnCS.Models.ViewModels;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using X.PagedList;
using X.PagedList.Extensions;

using DoAnCS.Services;
using DoAnCS.Models.Dtos;

namespace DoAnCS.Controllers
{
    [Authorize(Roles = "User,Admin")] // Chỉ cho phép Ứng viên (User) và Admin truy cập. Đã khóa với Nhà tuyển dụng (Recruiter).
    public class ResumeController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly ICvParsingService _cvParsingService;
        private readonly IAiQuotaService _aiQuotaService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IPublicShareAccessService _shareAccess;
        private readonly ICvViewAnalyticsService _viewAnalytics;
        private readonly IMemoryCache? _cache;
        private readonly ILogger<ResumeController>? _logger;

        public ResumeController(
            AppDbContext context,
            IConfiguration config,
            IWebHostEnvironment env,
            ICvParsingService cvParsingService,
            IAiQuotaService aiQuotaService,
            IHttpClientFactory httpClientFactory,
            IPublicShareAccessService shareAccess,
            ICvViewAnalyticsService viewAnalytics,
            IMemoryCache? cache = null,
            ILogger<ResumeController>? logger = null)
        {
            _context = context;
            _config = config;
            _env = env;
            _cvParsingService = cvParsingService;
            _aiQuotaService = aiQuotaService;
            _httpClientFactory = httpClientFactory;
            _shareAccess = shareAccess;
            _viewAnalytics = viewAnalytics;
            _cache = cache;
            _logger = logger;
        }

        // 1. Hiển thị danh sách mẫu CV (Chuyển hướng an toàn sang trang Mẫu CV Canvas chính thức)
        public IActionResult Templates()
        {
            return RedirectToAction("CanvasTemplates");
        }

        // 2. Chuyển hướng tương thích: Trình biên tập CV Beta cũ đã ngừng hoạt động
        [HttpGet]
        public IActionResult Create(int? id)
        {
            TempData["InfoMessage"] = "Trình thiết kế CV Beta cũ đã ngừng hoạt động. Vui lòng chọn mẫu CV Canvas chính thức để tiếp tục.";
            return RedirectToAction("CanvasTemplates");
        }

        // ==========================================
        // UPLOAD CV PDF MỚI NHẤT
        // ==========================================
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadPdf(IFormFile pdfFile)
        {
            if (pdfFile == null || pdfFile.Length == 0)
                return RedirectToAction("Profile", "Account", new { t = "cv" });

            var pdfCheck = FileSecurityHelper.ValidatePdf(pdfFile, 5 * 1024 * 1024);
            if (!pdfCheck.IsValid)
            {
                TempData["ErrorMessage"] = pdfCheck.ErrorMessage;
                return RedirectToAction("Profile", "Account", new { t = "cv" });
            }

            var baseUploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config, _env.ContentRootPath);
            var uploadsFolder = Path.Combine(baseUploadsFolder, "uploads", "cvs");
            if (!Directory.Exists(uploadsFolder)) Directory.CreateDirectory(uploadsFolder);

            var uniqueFileName = Guid.NewGuid().ToString("N") + ".pdf";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            try
            {
                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await pdfFile.CopyToAsync(fileStream);
                }
            }
            catch (Exception ioEx)
            {
                _logger?.LogError(ioEx, "Lỗi ghi tệp CV PDF tải lên: {FileName}", pdfFile.FileName);
                TempData["ErrorMessage"] = "Không thể lưu tệp PDF lên máy chủ. Vui lòng thử lại.";
                return RedirectToAction("Profile", "Account", new { t = "cv" });
            }

            int userId = GetCurrentUserId();
            var user = await _context.Users.FindAsync(userId);

            // Gửi PDF sang Python AI Service để trích xuất text (2 cột adaptive), che PII và sinh vector
            string extractedCleanText = "";
            string detectedLang = "unknown";
            int wordCount = 0;
            bool aiExtractionSucceeded = false;
            List<float>? embeddingVector = null;

            try
            {
                var pythonBaseUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config);
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(30);
                PythonAiAuthHelper.ApplyInternalApiKey(client, _config);
                {
                    using var formData = new MultipartFormDataContent();
                    using var pdfStreamForAi = pdfFile.OpenReadStream();
                    using var streamContent = new StreamContent(pdfStreamForAi);
                    streamContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
                    formData.Add(streamContent, "file", pdfFile.FileName);

                    var response = await client.PostAsync($"{pythonBaseUrl}/api/pii/extract-and-anonymize-pdf?include_vector=true", formData);
                    if (response.IsSuccessStatusCode)
                    {
                        var pyResult = await response.Content.ReadFromJsonAsync<PyExtractPdfResponse>();
                        if (pyResult != null && pyResult.success)
                        {
                            extractedCleanText = pyResult.clean_text ?? "";
                            detectedLang = pyResult.language ?? "unknown";
                            wordCount = pyResult.word_count;
                            embeddingVector = pyResult.vector;
                            aiExtractionSucceeded = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Fallback an toàn: Nếu Python AI service chưa khởi động, vẫn lưu CV bình thường
                Console.WriteLine($"[ResumeController Warning] Không thể kết nối AiMatchService: {ex.Message}");
            }

            // Đóng gói metadata và nội dung text sạch vào JsonContent
            var jsonPayload = new
            {
                is_pdf_upload = true,
                clean_text = extractedCleanText,
                language = detectedLang,
                word_count = wordCount,
                original_file_name = pdfFile.FileName
            };

            // Kiểm tra giới hạn 4 CV hiển thị trên Profile để tự động công khai ngay khi còn slot
            int currentPublicCount = await _context.Resumes.CountAsync(r => r.UserID == userId && r.IsPublic);
            bool autoPublishToProfile = currentPublicCount < 4;

            // Tạo bản ghi Resume đánh dấu rõ là file PDF tải lên từ bên ngoài
            string rawTitleFromFile = Path.GetFileNameWithoutExtension(pdfFile.FileName)?.Trim() ?? "Hồ sơ PDF";
            string cleanedJobTitle = System.Text.RegularExpressions.Regex.Replace(rawTitleFromFile, @"[_]+", " ").Trim();
            if (cleanedJobTitle.Length > 100) cleanedJobTitle = cleanedJobTitle.Substring(0, 100).Trim();

            var resume = new Resume
            {
                UserID = userId,
                Title = rawTitleFromFile,
                JobTitle = cleanedJobTitle,
                EditorType = "pdf",
                IsDraft = false, // Là file hoàn chỉnh
                IsPublic = autoPublishToProfile,
                FileUploadUrl = "/uploads/cvs/" + uniqueFileName,
                JsonContent = System.Text.Json.JsonSerializer.Serialize(jsonPayload),
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                FullName = user?.FullName,
                Email = user?.Email,
                Phone = user?.Phone
            };

            try
            {
                _context.Resumes.Add(resume);
                await _context.SaveChangesAsync();

                // Tự sinh Slug duy nhất khi CV được đẩy lên Profile để Copy Link & Portfolio hoạt động ngay
                if (resume.IsPublic && string.IsNullOrWhiteSpace(resume.Slug))
                {
                    string baseStr = !string.IsNullOrWhiteSpace(resume.Title)
                        ? resume.Title
                        : (!string.IsNullOrWhiteSpace(resume.FullName) ? resume.FullName : "ho-so-pdf");
                    resume.Slug = await _shareAccess.GenerateUniqueSlugAsync(baseStr, resume.ResumeID);
                    await _context.SaveChangesAsync();
                }
            }
            catch (Exception dbEx)
            {
                _logger?.LogError(dbEx, "Lỗi lưu bản ghi CV PDF vào CSDL cho User {UserId}", userId);
                if (System.IO.File.Exists(filePath))
                {
                    try { System.IO.File.Delete(filePath); } catch { }
                }
                TempData["ErrorMessage"] = "Không thể lưu thông tin CV PDF vào hệ thống. Vui lòng thử lại.";
                return RedirectToAction("Profile", "Account", new { t = "cv" });
            }

            // Lưu Vector Embedding vào cache nếu sinh thành công phục vụ SmartMatch
            if (embeddingVector != null && embeddingVector.Any())
            {
                try
                {
                    _context.CVEmbeddings.Add(new CVEmbedding
                    {
                        ResumeID = resume.ResumeID,
                        VectorJson = System.Text.Json.JsonSerializer.Serialize(embeddingVector),
                        UpdatedAt = DateTime.Now
                    });
                    await _context.SaveChangesAsync();
                }
                catch (Exception embEx)
                {
                    Console.WriteLine($"[ResumeController Warning] Lỗi lưu CVEmbedding cache: {embEx.Message}");
                }
            }

            // Phản hồi trung thực theo trạng thái hiển thị trên Profile và khả năng trích xuất văn bản AI
            if (!autoPublishToProfile)
            {
                TempData["WarningMessage"] = "Đã lưu CV PDF vào kho cá nhân, nhưng Profile đã đạt giới hạn 4/4 CV hiển thị. Nhấn biểu tượng cây bút bên trên để thay thế 1 CV hiển thị.";
            }
            else if (!aiExtractionSucceeded || wordCount < 20)
            {
                TempData["WarningMessage"] = "Đã lưu và hiển thị CV PDF trên Profile, nhưng chưa trích xuất đủ văn bản để so khớp AI (có thể file là PDF dạng ảnh scan hoặc dịch vụ Python AI đang tắt).";
            }
            else
            {
                TempData["SuccessMessage"] = "Đã tải lên CV PDF, hiển thị trên Profile và sẵn sàng so khớp việc làm AI!";
            }

            return RedirectToAction("Profile", "Account", new { t = "cv" });
        }

        // ==========================================
        // XÓA CV
        // ==========================================
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCVProfile(int id)
        {
            int userId = GetCurrentUserId();
            var resume = await _context.Resumes
                .FirstOrDefaultAsync(r => r.ResumeID == id && r.UserID == userId);

            if (resume == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy CV hoặc bạn không có quyền xóa.";
                return RedirectToAction("Profile", "Account", new { t = "cv" });
            }

            // 1. Xóa file vật lý nếu có
            if (!string.IsNullOrEmpty(resume.FileUploadUrl))
            {
                var baseUploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config, _env.ContentRootPath);
                var filePath = Path.Combine(baseUploadsFolder, resume.FileUploadUrl.TrimStart('/'));
                if (System.IO.File.Exists(filePath))
                {
                    System.IO.File.Delete(filePath);
                }
            }

            // 2. Xóa các đơn ứng tuyển liên quan (Tránh lỗi khóa ngoại) & gỡ liên kết trên Kanban
            var applications = await _context.Applications.Where(a => a.ResumeID == id).ToListAsync();
            if (applications.Any())
            {
                var appIds = applications.Select(a => a.ApplicationID).ToList();
                var appTrackers = await _context.ApplicationTrackers
                    .Where(t => t.ApplicationID.HasValue && appIds.Contains(t.ApplicationID.Value))
                    .ToListAsync();
                foreach (var t in appTrackers) t.ApplicationID = null;

                _context.Applications.RemoveRange(applications);
            }

            // Gỡ toàn bộ liên kết nullable và xóa các bản ghi phụ thuộc có FK Restrict/NoAction trước khi xóa CV
            await CleanupResumeDependenciesAsync(new[] { id }, userId);

            _context.Resumes.Remove(resume);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã xóa CV thành công.";
            return RedirectToAction("Profile", "Account", new { t = "cv" });
        }



        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LogExport(int resumeId)
        {
            try
            {
                int userId = GetCurrentUserId();
                // Kiểm tra quyền sở hữu CV trước khi ghi nhận lịch sử xuất PDF
                var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == resumeId && r.UserID == userId);
                if (resume == null && !User.IsInRole("Admin"))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Không có quyền ghi nhận xuất file cho CV này." });
                }

                var exportLog = new ResumeExport
                {
                    ResumeID = resumeId,
                    ExportDate = DateTime.Now,
                    FileUrl = "Local Download"
                };

                _context.ResumeExports.Add(exportLog);
                if (resume != null)
                {
                    resume.IsDraft = false;
                }
                await _context.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch
            {
                return Json(new { success = false });
            }
        }

        private int GetCurrentUserId()
        {
            // Lấy ID từ Claims lúc người dùng đăng nhập
            var userIdClaim = User.FindFirst("UserID")?.Value 
                            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            
            return int.TryParse(userIdClaim, out int id) ? id : 0;
        }

        // 5. Hiển thị trang "CV của tôi" (Hỗ trợ lọc theo loại CV: all | vue | canvas)
        [HttpGet]
        public async Task<IActionResult> MyResumes(int page = 1, string editor = "all")
        {
            int userId = GetCurrentUserId();
            if (userId == 0) 
            {
                return RedirectToAction("Login", "Account");
            }

            string normalizedEditor = (editor ?? "all").Trim().ToLowerInvariant();
            if (normalizedEditor != "vue" && normalizedEditor != "canvas")
            {
                normalizedEditor = "all";
            }

            var baseUserQuery = _context.Resumes.Where(r => r.UserID == userId);
            int totalAllCount = await baseUserQuery.CountAsync();
            int canvasCount = await baseUserQuery.CountAsync(r => r.EditorType == "canvas" || (r.Title != null && r.Title.StartsWith("CV Canvas:")));
            int vueCount = Math.Max(0, totalAllCount - canvasCount);

            int pageSize = 8; // 8 CV trên một trang (2 hàng x 4 cột)
            var query = _context.Resumes
                .Include(r => r.Template)
                .Include(r => r.CanvasTemplate)
                .Include(r => r.CanvasDocument)
                .Include(r => r.ParentResume)
                .Include(r => r.TargetJob)
                .Where(r => r.UserID == userId);

            if (normalizedEditor == "canvas")
            {
                query = query.Where(r => r.EditorType == "canvas" || (r.Title != null && r.Title.StartsWith("CV Canvas:")));
            }
            else if (normalizedEditor == "vue")
            {
                query = query.Where(r => r.EditorType != "canvas" && (r.Title == null || !r.Title.StartsWith("CV Canvas:")));
            }

            int totalResumes = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalResumes / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            else if (page > totalPages) page = totalPages;

            var resumesList = await query
                .OrderByDescending(r => r.UpdatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var myResumes = new StaticPagedList<Resume>(resumesList, page, pageSize, totalResumes);

            // Lấy danh sách VueTemplates & CanvasTemplates để map thumbnail chính xác cho cả 2 loại CV
            ViewBag.VueTemplates = await _context.VueTemplates.Where(t => t.IsActive).ToListAsync();
            ViewBag.CanvasTemplates = await _context.CanvasTemplates.AsNoTracking().Where(t => t.IsActive).ToListAsync();
            // Chuẩn bị dữ liệu gọn cho Live Mini A4 Preview thật của các bản CV Canvas trên trang hiện tại
            var canvasPreviewMap = new Dictionary<int, object>();
            foreach (var r in resumesList)
            {
                bool isCanvasItem = string.Equals(r.EditorType, "canvas", StringComparison.OrdinalIgnoreCase)
                    || (r.Title != null && r.Title.StartsWith("CV Canvas:"));
                if (!isCanvasItem) continue;
                try
                {
                    Newtonsoft.Json.Linq.JObject? envObj = !string.IsNullOrWhiteSpace(r.JsonContent)
                        ? Newtonsoft.Json.Linq.JObject.Parse(r.JsonContent)
                        : null;
                    object? designDoc = !string.IsNullOrWhiteSpace(r.CanvasDocument?.PagesJson)
                        ? Newtonsoft.Json.Linq.JObject.Parse(r.CanvasDocument.PagesJson)
                        : envObj?["designDocument"];
                    object? themeObj = !string.IsNullOrWhiteSpace(r.CanvasDocument?.ThemeConfigJson)
                        ? Newtonsoft.Json.Linq.JObject.Parse(r.CanvasDocument.ThemeConfigJson)
                        : envObj?["theme"];
                    canvasPreviewMap[r.ResumeID] = new
                    {
                        templateKey = envObj?["metadata"]?["templateKey"]?.ToString() ?? r.CanvasTemplate?.TemplateKey ?? "modern-minimalist",
                        general = envObj?["general"],
                        sections = envObj?["sections"],
                        metadata = envObj?["metadata"],
                        theme = themeObj,
                        designDocument = designDoc
                    };
                }
                catch { /* bỏ qua nếu JSON lỗi */ }
            }
            ViewBag.CanvasLivePreviewsJson = Newtonsoft.Json.JsonConvert.SerializeObject(canvasPreviewMap);
            var allCanvasTplMeta = await CanvasTemplateService.GetTemplatesAsync(_context);
            ViewBag.CanvasTemplatesMetaJson = Newtonsoft.Json.JsonConvert.SerializeObject(allCanvasTplMeta);
            ViewBag.SelectedEditor = normalizedEditor;
            ViewBag.TotalAllCount = totalAllCount;
            ViewBag.VueCount = vueCount;
            ViewBag.CanvasCount = canvasCount;
            ViewBag.CanAccessCanvas = IsCanvasStudioEnabled() && (User.IsInRole("Admin") ||
                !string.Equals(_config["CanvasStudio:AccessMode"], "AdminOnly", StringComparison.OrdinalIgnoreCase));

            // SMARTCV-7: Thống kê trạng thái ứng tuyển & số phiên bản con
            var resumeIds = resumesList.Select(r => r.ResumeID).ToList();
            var appliedResumeIds = await _context.Applications
                .Where(a => resumeIds.Contains(a.ResumeID))
                .Select(a => a.ResumeID)
                .Distinct()
                .ToListAsync();
            ViewBag.AppliedResumeIds = appliedResumeIds;

            var childCounts = await _context.Resumes
                .Where(r => r.UserID == userId && r.ParentResumeID != null)
                .GroupBy(r => r.ParentResumeID!.Value)
                .Select(g => new { RootId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.RootId, g => g.Count);
            ViewBag.ChildCounts = childCounts;

            var user = await _context.Users.FindAsync(userId);
            ViewBag.IsPro = user?.IsPro ?? false;

            return View(myResumes);
        }

        // 6. Đổi tên CV
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateName(int id, string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
            {
                return Json(new { success = false, message = "Tên CV không được để trống." });
            }

            int userId = GetCurrentUserId();
            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id && r.UserID == userId);
            if (resume == null)
            {
                return Json(new { success = false, message = "Không tìm thấy bản CV hoặc bạn không có quyền thực hiện." });
            }

            // Cập nhật thông tin
            resume.Title = newName.Trim();
            resume.UpdatedAt = DateTime.Now;

            try
            {
                _context.Resumes.Update(resume);
                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi UpdateName: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống, hãy liên hệ admin để giải quyết" });
            }
        }

        // Cập nhật Vị trí (Job Title) của CV
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateJobTitle(int id, string jobTitle)
        {
            int userId = GetCurrentUserId();
            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id && r.UserID == userId);
            if (resume == null)
            {
                return Json(new { success = false, message = "Không tìm thấy bản CV hoặc bạn không có quyền thực hiện." });
            }

            resume.JobTitle = string.IsNullOrWhiteSpace(jobTitle) ? null : jobTitle.Trim();
            resume.UpdatedAt = DateTime.Now;

            try
            {
                // Xóa cache vector cũ của CV này do JobTitle đã thay đổi (ảnh hưởng đến embedding)
                var oldCache = await _context.CVEmbeddings.Where(e => e.ResumeID == id).ToListAsync();
                if (oldCache.Any())
                {
                    _context.CVEmbeddings.RemoveRange(oldCache);
                }

                _context.Resumes.Update(resume);
                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi UpdateJobTitle: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống, hãy liên hệ admin để giải quyết" });
            }
        }

        // 2. Chức năng xóa bản nháp CV (SMARTCV-7: Kiểm tra quyền xóa an toàn & ràng buộc ứng tuyển)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            int userId = GetCurrentUserId();
            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id && r.UserID == userId);
            if (resume == null)
            {
                return Json(new { success = false, message = "Bản CV không tồn tại, đã bị xóa, hoặc bạn không có quyền truy cập." });
            }

            // SMARTCV-7: Kiểm tra ràng buộc hồ sơ đã nộp trong Applications
            bool hasApplications = await _context.Applications.AnyAsync(a => a.ResumeID == id);
            if (hasApplications)
            {
                return Json(new { 
                    success = false, 
                    message = "Không thể xóa bản CV này vì đã được sử dụng để nộp hồ sơ ứng tuyển. Hệ thống lưu giữ để nhà tuyển dụng xem xét." 
                });
            }

            try
            {
                // Xóa file PDF đính kèm nếu có
                if (!string.IsNullOrEmpty(resume.FileUploadUrl))
                {
                    var baseUploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config, _env.ContentRootPath);
                    var filePath = Path.Combine(baseUploadsFolder, resume.FileUploadUrl.TrimStart('/'));
                    if (System.IO.File.Exists(filePath))
                    {
                        System.IO.File.Delete(filePath);
                    }
                }

                // Dọn sạch thư mục ảnh tài sản vật lý của Canvas Studio (nếu có)
                var canvasAssetDir = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "canvas_assets", id.ToString());
                if (Directory.Exists(canvasAssetDir))
                {
                    try { Directory.Delete(canvasAssetDir, recursive: true); } catch { }
                }

                // Dọn toàn bộ khóa ngoại Restrict/NoAction (InterviewSessions, CoverLetters, RecruiterInterviewPreps, Kanban, Portfolio chính...)
                await CleanupResumeDependenciesAsync(new[] { id }, userId);

                _context.Resumes.Remove(resume);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Đã xóa bản CV thành công." });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi Delete CV: " + ex.Message);
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi hệ thống khi xóa CV.", ex, "Resume.Delete") });
            }
        }

        // Chức năng xóa tất cả CV của người dùng hiện tại (SMARTCV-7: Bảo vệ CV đã ứng tuyển)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAll()
        {
            int userId = GetCurrentUserId();
            if (userId == 0)
            {
                return Json(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            try
            {
                var myResumes = await _context.Resumes
                    .Where(r => r.UserID == userId)
                    .ToListAsync();

                if (!myResumes.Any())
                {
                    return Json(new { success = false, message = "Bạn không có bản CV nào để xóa." });
                }

                // Lọc các CV đã nộp hồ sơ để bảo vệ toàn vẹn dữ liệu
                var resumeIds = myResumes.Select(r => r.ResumeID).ToList();
                var appliedIds = await _context.Applications
                    .Where(a => resumeIds.Contains(a.ResumeID))
                    .Select(a => a.ResumeID)
                    .Distinct()
                    .ToListAsync();

                var deletableResumes = myResumes.Where(r => !appliedIds.Contains(r.ResumeID)).ToList();
                if (!deletableResumes.Any())
                {
                    return Json(new { 
                        success = false, 
                        message = "Tất cả các bản CV của bạn đều đã được sử dụng để nộp hồ sơ ứng tuyển và không thể xóa." 
                    });
                }

                var deletableIds = deletableResumes.Select(r => r.ResumeID).ToList();

                // Xóa file vật lý của các CV tải lên và tài nguyên ảnh Canvas nếu có
                var baseUploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config, _env.ContentRootPath);
                foreach (var resume in deletableResumes)
                {
                    if (!string.IsNullOrEmpty(resume.FileUploadUrl))
                    {
                        var filePath = Path.Combine(baseUploadsFolder, resume.FileUploadUrl.TrimStart('/'));
                        if (System.IO.File.Exists(filePath))
                        {
                            System.IO.File.Delete(filePath);
                        }
                    }

                    var canvasAssetDir = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "canvas_assets", resume.ResumeID.ToString());
                    if (Directory.Exists(canvasAssetDir))
                    {
                        try { Directory.Delete(canvasAssetDir, recursive: true); } catch { }
                    }
                }

                // Dọn toàn bộ khóa ngoại Restrict/NoAction trước khi xóa hàng loạt CV
                await CleanupResumeDependenciesAsync(deletableIds, userId);

                _context.Resumes.RemoveRange(deletableResumes);
                await _context.SaveChangesAsync();

                string msg = appliedIds.Any()
                    ? $"Đã xóa {deletableResumes.Count} bản CV. Có {appliedIds.Count} bản CV được giữ lại do đã nộp hồ sơ ứng tuyển."
                    : "Đã xóa tất cả CV thành công.";

                return Json(new { success = true, message = msg });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi DeleteAll CV: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống khi xóa tất cả CV." });
            }
        }

        /// <summary>
        /// Gỡ toàn bộ tham chiếu nullable và dọn các bảng phụ thuộc có khóa ngoại Restrict/NoAction
        /// (InterviewSessions, CoverLetters, RecruiterInterviewPreps, ApplicationTrackers, CVEmbeddings,
        /// CVMatchResults, ResumeExports, ResumeSections, ResumeSkills, Users.PrimaryPortfolioResumeId)
        /// trước khi xóa bản ghi trong Resumes.
        /// </summary>
        private async Task CleanupResumeDependenciesAsync(IReadOnlyCollection<int> resumeIds, int userId)
        {
            if (resumeIds == null || resumeIds.Count == 0) return;
            var idList = resumeIds.Distinct().ToList();

            // 1. Biến các phiên bản con (nếu không bị xóa cùng) thành CV độc lập
            var childVersions = await _context.Resumes
                .Where(r => r.ParentResumeID.HasValue && idList.Contains(r.ParentResumeID.Value) && !idList.Contains(r.ResumeID))
                .ToListAsync();
            foreach (var child in childVersions) child.ParentResumeID = null;

            // 2. Gỡ tham chiếu Portfolio chính của user nếu đang trỏ vào CV sắp xóa
            var ownerUser = await _context.Users.FindAsync(userId);
            if (ownerUser != null && ownerUser.PrimaryPortfolioResumeId.HasValue && idList.Contains(ownerUser.PrimaryPortfolioResumeId.Value))
            {
                ownerUser.PrimaryPortfolioResumeId = null;
            }

            // 3. Gỡ liên kết ResumeID khỏi thẻ Kanban và CoverLetter (giữ lại thư đã lưu của user)
            var linkedTrackers = await _context.ApplicationTrackers
                .Where(t => t.ResumeID.HasValue && idList.Contains(t.ResumeID.Value))
                .ToListAsync();
            foreach (var tracker in linkedTrackers) tracker.ResumeID = null;

            var linkedCoverLetters = await _context.CoverLetters
                .Where(cl => cl.ResumeId.HasValue && idList.Contains(cl.ResumeId.Value))
                .ToListAsync();
            foreach (var cl in linkedCoverLetters) cl.ResumeId = null;

            // 4. Xóa các bản ghi phụ thuộc gắn cứng ResumeID (FK Restrict / NoAction trên SQL Server)
            var interviewSessions = await _context.InterviewSessions
                .Where(s => s.ResumeID.HasValue && idList.Contains(s.ResumeID.Value))
                .ToListAsync();
            if (interviewSessions.Any()) _context.InterviewSessions.RemoveRange(interviewSessions);

            var recruiterPreps = await _context.RecruiterInterviewPreps
                .Where(p => idList.Contains(p.ResumeID))
                .ToListAsync();
            if (recruiterPreps.Any()) _context.RecruiterInterviewPreps.RemoveRange(recruiterPreps);

            var embeddings = await _context.CVEmbeddings
                .Where(e => idList.Contains(e.ResumeID))
                .ToListAsync();
            if (embeddings.Any()) _context.CVEmbeddings.RemoveRange(embeddings);

            var matchResults = await _context.CVMatchResults
                .Where(m => idList.Contains(m.ResumeID))
                .ToListAsync();
            if (matchResults.Any()) _context.CVMatchResults.RemoveRange(matchResults);

            var exports = await _context.ResumeExports
                .Where(e => idList.Contains(e.ResumeID))
                .ToListAsync();
            if (exports.Any()) _context.ResumeExports.RemoveRange(exports);

            var sections = await _context.ResumeSections
                .Where(s => idList.Contains(s.ResumeID))
                .ToListAsync();
            if (sections.Any()) _context.ResumeSections.RemoveRange(sections);

            var skills = await _context.ResumeSkills
                .Where(s => idList.Contains(s.ResumeID))
                .ToListAsync();
            if (skills.Any()) _context.ResumeSkills.RemoveRange(skills);
        }

        // ==========================================
        // SMARTCV-7: QUẢN LÝ PHIÊN BẢN CV THEO VỊ TRÍ ỨNG TUYỂN
        // ==========================================

        /// <summary>
        /// Tạo bản sao CV gắn với vị trí ứng tuyển / nhà tuyển dụng mục tiêu (SMARTCV-7)
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateJobVersion([FromBody] CreateJobVersionDto dto)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                return Json(new { success = false, message = "Vui lòng đăng nhập để tiếp tục." });
            }

            if (dto == null || dto.RootResumeId <= 0 || string.IsNullOrWhiteSpace(dto.VersionTitle))
            {
                return Json(new { success = false, message = "Vui lòng nhập đầy đủ thông tin tên phiên bản CV." });
            }

            // 1. Kiểm tra quyền sở hữu CV gốc
            var rootCv = await _context.Resumes
                .Include(r => r.ResumeSections)
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.ResumeID == dto.RootResumeId && r.UserID == userId);

            if (rootCv == null)
            {
                return Json(new { success = false, message = "Không tìm thấy bản CV gốc hoặc bạn không có quyền sở hữu." });
            }

            // Quy chiếu về CV gốc cao nhất (tránh phân cấp lồng nhiều tầng)
            int actualRootId = rootCv.ParentResumeID ?? rootCv.ResumeID;

            // 2. Kiểm tra giới hạn số phiên bản (Free: 5, Pro: 20)
            var user = await _context.Users.FindAsync(userId);
            bool isPro = user?.IsPro ?? false;
            int maxVersionsPerRoot = isPro ? 20 : 5;
            int existingChildCount = await _context.Resumes.CountAsync(r => r.ParentResumeID == actualRootId && r.UserID == userId);

            if (existingChildCount >= maxVersionsPerRoot)
            {
                return Json(new { 
                    success = false, 
                    message = $"Bạn đã đạt giới hạn tối đa {maxVersionsPerRoot} phiên bản cho bản CV này. {(isPro ? "Hãy xóa bớt các phiên bản cũ không còn dùng." : "Hãy nâng cấp tài khoản Pro để tạo tới 20 phiên bản.")}" 
                });
            }

            // 3. Kiểm tra tổng số lượng CV trong tài khoản
            int totalCvCount = await _context.Resumes.CountAsync(r => r.UserID == userId);
            int maxTotalResumes = isPro ? 50 : 10;
            if (totalCvCount >= maxTotalResumes)
            {
                return Json(new { 
                    success = false, 
                    message = $"Tài khoản của bạn đã đạt giới hạn {maxTotalResumes} hồ sơ CV. Vui lòng xóa bớt CV không dùng để tạo thêm." 
                });
            }

            // 4. Lấy thông tin công ty và vị trí từ Job nếu có liên kết
            string? targetCompanyName = dto.TargetCompanyName;
            string? targetJobTitle = dto.TargetJobTitle;

            if (dto.TargetJobId.HasValue && dto.TargetJobId.Value > 0)
            {
                var job = await _context.Jobs
                    .Include(j => j.Company)
                    .FirstOrDefaultAsync(j => j.JobID == dto.TargetJobId.Value);

                if (job != null)
                {
                    if (string.IsNullOrWhiteSpace(targetCompanyName)) targetCompanyName = job.Company?.Name;
                    if (string.IsNullOrWhiteSpace(targetJobTitle)) targetJobTitle = job.Title;
                }
            }

            // 5. Khởi tạo bản sao mới (Cloned Tailored CV)
            var newVersion = new Resume
            {
                UserID = userId,
                TemplateID = rootCv.TemplateID,
                Title = dto.VersionTitle.Trim(),
                FullName = rootCv.FullName,
                JobTitle = !string.IsNullOrWhiteSpace(targetJobTitle) ? targetJobTitle.Trim() : rootCv.JobTitle,
                Email = rootCv.Email,
                Phone = rootCv.Phone,
                Address = rootCv.Address,
                BirthDate = rootCv.BirthDate,
                AvatarUrl = rootCv.AvatarUrl,
                Summary = rootCv.Summary,
                ThemeColor = rootCv.ThemeColor,
                IsDraft = rootCv.IsDraft,
                Version = existingChildCount + 2,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                FileUploadUrl = rootCv.FileUploadUrl,
                IsPublic = false,
                Slug = null,
                ViewCount = 0,
                JsonContent = rootCv.JsonContent,
                EditorType = rootCv.EditorType ?? "vue",
                CanvasTemplateId = rootCv.CanvasTemplateId,
                ParentResumeID = actualRootId,
                TargetJobID = dto.TargetJobId > 0 ? dto.TargetJobId : null,
                TargetCompanyName = !string.IsNullOrWhiteSpace(targetCompanyName) ? targetCompanyName.Trim() : null
            };

            // Sao chép các phần nội dung ResumeSections
            if (rootCv.ResumeSections != null && rootCv.ResumeSections.Any())
            {
                foreach (var sec in rootCv.ResumeSections)
                {
                    newVersion.ResumeSections.Add(new ResumeSection
                    {
                        SectionType = sec.SectionType,
                        ContentJSON = sec.ContentJSON,
                        SortOrder = sec.SortOrder
                    });
                }
            }

            try
            {
                _context.Resumes.Add(newVersion);
                await _context.SaveChangesAsync();

                // Nếu CV gốc là Canvas Studio, nhân bản cấu trúc trang ResumeCanvasDocument cho bản sao
                if (rootCv.CanvasDocument != null)
                {
                    _context.ResumeCanvasDocuments.Add(new ResumeCanvasDocument
                    {
                        ResumeID = newVersion.ResumeID,
                        SchemaVersion = rootCv.CanvasDocument.SchemaVersion,
                        ThemeConfigJson = rootCv.CanvasDocument.ThemeConfigJson,
                        PagesJson = rootCv.CanvasDocument.PagesJson,
                        UnplacedItemsJson = rootCv.CanvasDocument.UnplacedItemsJson,
                        PageCount = rootCv.CanvasDocument.PageCount,
                        UpdatedAt = DateTime.UtcNow
                    });
                    await _context.SaveChangesAsync();
                }

                // Sao chép kỹ năng ResumeSkills nếu có
                var rootSkills = await _context.ResumeSkills.Where(s => s.ResumeID == rootCv.ResumeID).ToListAsync();
                if (rootSkills.Any())
                {
                    var newSkills = rootSkills.Select(s => new ResumeSkill
                    {
                        ResumeID = newVersion.ResumeID,
                        SkillID = s.SkillID,
                        Proficiency = s.Proficiency
                    }).ToList();
                    _context.ResumeSkills.AddRange(newSkills);
                    await _context.SaveChangesAsync();
                }

                return Json(new { 
                    success = true, 
                    newResumeId = newVersion.ResumeID,
                    message = $"Đã tạo bản sao '{newVersion.Title}' gắn với vị trí ứng tuyển thành công!" 
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi CreateJobVersion: " + ex.Message);
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi máy chủ khi tạo bản sao CV.", ex, "Resume.CreateJobVersion") });
            }
        }

        /// <summary>
        /// API lấy danh sách việc làm để chọn nhanh khi tạo bản sao CV (SMARTCV-7)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAvailableJobs()
        {
            try
            {
                var jobs = await _context.Jobs
                    .Include(j => j.Company)
                    .Where(j => j.Status == 1 && (!j.Deadline.HasValue || j.Deadline.Value >= DateTime.Today)) // BIZ-02: Chỉ lấy tin đã duyệt, đang mở & còn hạn
                    .OrderByDescending(j => j.CreatedAt)
                    .Take(30)
                    .Select(j => new
                    {
                        jobId = j.JobID,
                        title = j.Title,
                        companyName = j.Company != null ? j.Company.Name : "Doanh nghiệp",
                        location = j.Location ?? "Toàn quốc",
                        salary = j.Salary ?? "Thỏa thuận"
                    })
                    .ToListAsync();

                return Json(new { success = true, data = jobs });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Không thể tải danh sách việc làm.", ex, "Resume.GetAvailableJobs") });
            }
        }

        /// <summary>
        /// Lấy danh sách các phiên bản con của một CV gốc (SMARTCV-7)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetCvVersions(int rootId)
        {
            int userId = GetCurrentUserId();
            var versions = await _context.Resumes
                .Where(r => r.UserID == userId && r.ParentResumeID == rootId)
                .OrderByDescending(r => r.UpdatedAt)
                .Select(r => new ResumeVersionSummaryDto
                {
                    ResumeId = r.ResumeID,
                    Title = r.Title,
                    JobTitle = r.JobTitle,
                    TargetCompanyName = r.TargetCompanyName,
                    TargetJobId = r.TargetJobID,
                    UpdatedAt = r.UpdatedAt,
                    HasApplications = _context.Applications.Any(a => a.ResumeID == r.ResumeID)
                })
                .ToListAsync();

            return Json(new { success = true, versions });
        }
        // 7. Hiển thị trang Builder (Vue SPA)
        [HttpGet]
        public async Task<IActionResult> Builder(int id)
        {
            // Kiểm tra phân loại CV: Nếu là CV Canvas Studio, tự động chuyển hướng sang Studio để hiển thị đúng trình thiết kế
            var cv = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id);
            if (cv != null)
            {
                bool isCanvas = string.Equals(cv.EditorType, "canvas", StringComparison.OrdinalIgnoreCase)
                    || CVEditorDiscriminator.GetEditorKind(cv.JsonContent, cv.Title) == CVEditorKind.Canvas;
                if (isCanvas)
                {
                    return RedirectToAction("Studio", new { id = cv.ResumeID });
                }
            }

            // Trả ID của CV để Vue có thể móc vào API GET /api/cvbuilder/data/{id}
            ViewBag.ResumeId = id;
            return View();
        }

        // Helper đọc cấu hình kích hoạt & phân quyền Canvas Studio thống nhất qua CanvasStudioAccessHelper (BIZ-03)
        private bool IsCanvasStudioEnabled()
        {
            return CanvasStudioAccessHelper.IsEnabled(_config);
        }

        private bool CanCurrentUserAccessCanvasStudio(Resume? cv = null)
        {
            return cv == null
                ? CanvasStudioAccessHelper.CanAccessFeature(_config, User)
                : CanvasStudioAccessHelper.CanAccessResume(_config, User, cv);
        }

        // ==========================================
        // SMARTCV CANVAS STUDIO: TRÌNH THIẾT KẾ CHÍNH THỨC
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> Studio(int id)
        {
            if (!IsCanvasStudioEnabled())
            {
                return NotFound("Trình thiết kế Canvas Studio hiện đang tạm đóng.");
            }

            var cv = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id);
            if (cv == null)
            {
                return NotFound($"Không tìm thấy hồ sơ CV với mã #{id}.");
            }

            int currentUserId = GetCurrentUserId();
            bool isAdmin = User.IsInRole("Admin");
            if (!CanCurrentUserAccessCanvasStudio(cv))
            {
                return Forbid();
            }

            var editorKind = string.Equals(cv.EditorType, "canvas", StringComparison.OrdinalIgnoreCase)
                ? CVEditorKind.Canvas
                : CVEditorDiscriminator.GetEditorKind(cv.JsonContent, cv.Title);
            ViewBag.EditorKind = editorKind.ToString();
            ViewBag.NeedsClone = (editorKind == CVEditorKind.Vue);
            ViewBag.UnsupportedFormat = (editorKind == CVEditorKind.PdfImport || editorKind == CVEditorKind.Unknown);

            ViewBag.ResumeId = cv.ResumeID;
            ViewBag.ResumeTitle = cv.Title ?? "CV Canvas Studio";
            ViewBag.IsAdmin = isAdmin;
            ViewBag.IsOwner = (cv.UserID == currentUserId);

            return View("Studio", cv);
        }

        // Điều hướng tương thích ngược 301 từ URL BetaDesigner cũ sang Studio
        [HttpGet]
        [AllowAnonymous]
        public IActionResult BetaDesigner(int id)
        {
            return RedirectToActionPermanent("Studio", new { id });
        }

        // ==========================================
        // NHÂN BẢN SANG CANVAS STUDIO (CLONE TO CANVAS)
        // Nhân bản một CV Vue thành bản ghi Resume mới độc lập, không ghi đè bản gốc
        // ==========================================
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CloneToCanvas(int id)
        {
            if (!IsCanvasStudioEnabled())
            {
                return NotFound("Trình thiết kế Canvas Studio hiện đang tạm đóng.");
            }

            var oldCv = await _context.Resumes
                .Include(r => r.ResumeSections)
                .FirstOrDefaultAsync(r => r.ResumeID == id);

            if (oldCv == null)
            {
                return NotFound("Không tìm thấy CV gốc cần nhân bản.");
            }

            int currentUserId = GetCurrentUserId();
            if (!CanCurrentUserAccessCanvasStudio(oldCv))
            {
                return Forbid();
            }

            Newtonsoft.Json.Linq.JObject? parsedOld = null;
            string? overrideTemplate = null;
            if (!string.IsNullOrWhiteSpace(oldCv.JsonContent))
            {
                try
                {
                    parsedOld = Newtonsoft.Json.Linq.JObject.Parse(oldCv.JsonContent);
                    overrideTemplate = parsedOld["overrideTemplate"]?.ToString();
                }
                catch { }
            }

            bool isModernBlue = string.Equals(overrideTemplate, "ModernBlueSidebar", StringComparison.Ordinal);
            string initialTemplateKey = isModernBlue ? "professional-two-column" : "modern-minimalist";

            var oldGeneral = parsedOld?["general"] as Newtonsoft.Json.Linq.JObject;
            string? resolvedFullName = oldGeneral?["fullName"]?.ToString();
            if (string.IsNullOrWhiteSpace(resolvedFullName)) resolvedFullName = oldCv.FullName;
            if (string.IsNullOrWhiteSpace(resolvedFullName)) resolvedFullName = "Họ và tên";

            string? resolvedJobTitle = oldGeneral?["jobTitle"]?.ToString();
            if (string.IsNullOrWhiteSpace(resolvedJobTitle)) resolvedJobTitle = oldCv.JobTitle;
            if (string.IsNullOrWhiteSpace(resolvedJobTitle)) resolvedJobTitle = "Vị trí ứng tuyển";

            string? resolvedEmail = oldGeneral?["email"]?.ToString();
            if (string.IsNullOrWhiteSpace(resolvedEmail)) resolvedEmail = oldCv.Email ?? "";

            string? resolvedPhone = oldGeneral?["phone"]?.ToString();
            if (string.IsNullOrWhiteSpace(resolvedPhone)) resolvedPhone = oldCv.Phone ?? "";

            string? resolvedAddress = oldGeneral?["address"]?.ToString();
            if (string.IsNullOrWhiteSpace(resolvedAddress)) resolvedAddress = oldCv.Address ?? "";

            string? resolvedSummary = oldGeneral?["summary"]?.ToString();
            if (string.IsNullOrWhiteSpace(resolvedSummary)) resolvedSummary = oldCv.Summary ?? "";

            var newEnvelope = new Newtonsoft.Json.Linq.JObject
            {
                ["schemaVersion"] = 1,
                ["editor"] = "canvas",
                ["general"] = new Newtonsoft.Json.Linq.JObject
                {
                    ["fullName"] = resolvedFullName,
                    ["jobTitle"] = resolvedJobTitle,
                    ["email"] = resolvedEmail,
                    ["phone"] = resolvedPhone,
                    ["address"] = resolvedAddress,
                    ["summary"] = resolvedSummary
                },
                ["skills"] = new Newtonsoft.Json.Linq.JArray(),
                ["work"] = new Newtonsoft.Json.Linq.JArray(),
                ["sections"] = new Newtonsoft.Json.Linq.JArray(),
                ["designDocument"] = new Newtonsoft.Json.Linq.JObject
                {
                    ["pageSize"] = "A4",
                    ["width"] = 794,
                    ["height"] = 1123,
                    ["unit"] = "px",
                    ["pages"] = new Newtonsoft.Json.Linq.JArray
                    {
                        new Newtonsoft.Json.Linq.JObject
                        {
                            ["id"] = "page-1",
                            ["pageNumber"] = 1,
                            ["background"] = new Newtonsoft.Json.Linq.JObject { ["color"] = "#ffffff" },
                            ["isLocked"] = false,
                            ["elements"] = new Newtonsoft.Json.Linq.JArray
                            {
                                new Newtonsoft.Json.Linq.JObject
                                {
                                    ["id"] = "el-fullname",
                                    ["type"] = "text",
                                    ["x"] = 48,
                                    ["y"] = 40,
                                    ["width"] = 500,
                                    ["height"] = 45,
                                    ["zIndex"] = 10,
                                    ["style"] = new Newtonsoft.Json.Linq.JObject
                                    {
                                        ["fontFamily"] = "Inter, sans-serif",
                                        ["fontSize"] = 26,
                                        ["fontWeight"] = "bold",
                                        ["color"] = "#0f172a"
                                    },
                                    ["binding"] = new Newtonsoft.Json.Linq.JObject
                                    {
                                        ["target"] = "general.fullName",
                                        ["mode"] = "two-way"
                                    }
                                },
                                new Newtonsoft.Json.Linq.JObject
                                {
                                    ["id"] = "el-jobtitle",
                                    ["type"] = "text",
                                    ["x"] = 48,
                                    ["y"] = 90,
                                    ["width"] = 500,
                                    ["height"] = 30,
                                    ["zIndex"] = 10,
                                    ["style"] = new Newtonsoft.Json.Linq.JObject
                                    {
                                        ["fontFamily"] = "Inter, sans-serif",
                                        ["fontSize"] = 15,
                                        ["fontWeight"] = "600",
                                        ["color"] = "#2563eb"
                                    },
                                    ["binding"] = new Newtonsoft.Json.Linq.JObject
                                    {
                                        ["target"] = "general.jobTitle",
                                        ["mode"] = "two-way"
                                    }
                                }
                            }
                        }
                    }
                },
                ["metadata"] = new Newtonsoft.Json.Linq.JObject
                {
                    ["templateKey"] = initialTemplateKey,
                    ["sourceVueTemplate"] = isModernBlue ? "ModernBlueSidebar" : null,
                    ["clonedFromResumeId"] = oldCv.ResumeID,
                    ["needsInitialLayout"] = true,
                    ["updatedAt"] = DateTime.UtcNow.ToString("o")
                }
            };

            var sectionsArray = newEnvelope["sections"] as Newtonsoft.Json.Linq.JArray;
            var sectionsToClone = new List<ResumeSection>();

            bool extractedFromJson = false;
            if (parsedOld?["sections"] is Newtonsoft.Json.Linq.JArray oldSecArray && oldSecArray.Any())
            {
                int order = 0;
                foreach (var secToken in oldSecArray)
                {
                    if (secToken is Newtonsoft.Json.Linq.JObject secObj)
                    {
                        string secType = secObj["type"]?.ToString() ?? secObj["id"]?.ToString() ?? "section";
                        var items = secObj["items"] as Newtonsoft.Json.Linq.JArray ?? new Newtonsoft.Json.Linq.JArray();
                        sectionsArray?.Add(new Newtonsoft.Json.Linq.JObject
                        {
                            ["id"] = secObj["id"]?.ToString()?.ToLowerInvariant() ?? secType.ToLowerInvariant(),
                            ["type"] = secType.ToLowerInvariant(),
                            ["title"] = secObj["title"]?.ToString() ?? secType,
                            ["isVisible"] = (bool?)secObj["isVisible"] ?? true,
                            ["items"] = items
                        });
                        sectionsToClone.Add(new ResumeSection
                        {
                            SectionType = secType,
                            ContentJSON = items.ToString(Newtonsoft.Json.Formatting.None),
                            SortOrder = order++
                        });
                        extractedFromJson = true;
                    }
                }
            }

            if (!extractedFromJson && oldCv.ResumeSections != null && oldCv.ResumeSections.Any())
            {
                foreach (var sec in oldCv.ResumeSections)
                {
                    try
                    {
                        var items = Newtonsoft.Json.Linq.JArray.Parse(sec.ContentJSON ?? "[]");
                        sectionsArray?.Add(new Newtonsoft.Json.Linq.JObject
                        {
                            ["id"] = sec.SectionType.ToLowerInvariant(),
                            ["type"] = sec.SectionType.ToLowerInvariant(),
                            ["title"] = sec.SectionType,
                            ["isVisible"] = true,
                            ["items"] = items
                        });
                        sectionsToClone.Add(new ResumeSection
                        {
                            SectionType = sec.SectionType,
                            ContentJSON = sec.ContentJSON ?? string.Empty,
                            SortOrder = sec.SortOrder
                        });
                    }
                    catch { }
                }
            }

            newEnvelope = CanvasDataProjector.ProjectCanvasPayload(newEnvelope);
            var clonedDesignObj = (newEnvelope["designDocument"] as Newtonsoft.Json.Linq.JObject)
                ?? CanvasTemplateService.CreateEmptyDesignDocumentJson();

            var lightCloneObj = (Newtonsoft.Json.Linq.JObject)newEnvelope.DeepClone();
            lightCloneObj.Remove("designDocument");

            var matchedCanvasTpl = await CanvasTemplateService.GetDbTemplateByKeyAsync(_context, initialTemplateKey);

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var newCv = new Resume
                {
                    UserID = currentUserId,
                    TemplateID = oldCv.TemplateID, // Bảo toàn TemplateID lịch sử của bản gốc
                    EditorType = "canvas",
                    CanvasTemplateId = matchedCanvasTpl?.Id,
                    Title = "CV Canvas: " + (oldCv.Title ?? "Bản sao"),
                    FullName = resolvedFullName,
                    JobTitle = resolvedJobTitle,
                    Email = resolvedEmail,
                    Phone = resolvedPhone,
                    Address = resolvedAddress,
                    Summary = resolvedSummary,
                    JsonContent = lightCloneObj.ToString(Newtonsoft.Json.Formatting.None),
                    IsDraft = true,
                    Version = 1,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                _context.Resumes.Add(newCv);
                await _context.SaveChangesAsync();

                _context.ResumeCanvasDocuments.Add(new ResumeCanvasDocument
                {
                    ResumeID = newCv.ResumeID,
                    SchemaVersion = 1,
                    ThemeConfigJson = matchedCanvasTpl?.ThemeJson,
                    PagesJson = clonedDesignObj.ToString(Newtonsoft.Json.Formatting.None),
                    PageCount = 1,
                    UpdatedAt = DateTime.UtcNow
                });

                foreach (var sec in sectionsToClone)
                {
                    sec.ResumeID = newCv.ResumeID;
                    _context.ResumeSections.Add(sec);
                }
                await _context.SaveChangesAsync();

                await tx.CommitAsync();

                return RedirectToAction("Studio", new { id = newCv.ResumeID });
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                TempData["ErrorMessage"] = AppRuntimeHelper.FormatClientError("Lỗi trong quá trình tạo bản sao Canvas Studio.", ex, "Resume.CloneToCanvas");
                return RedirectToAction("Index");
            }
        }

        /// <summary>
        /// Chuyển đổi hồ sơ CV PDF đã tải lên sang bản thiết kế CV Canvas Studio chỉnh sửa được
        /// </summary>
        [HttpPost("/Resume/ConvertPdfToCanvas/{id:int}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConvertPdfToCanvas(int id)
        {
            if (!IsCanvasStudioEnabled())
            {
                return Json(new { success = false, message = "Tính năng Canvas Studio hiện đang tạm đóng." });
            }

            int currentUserId = GetCurrentUserId();
            var pdfCv = await _context.Resumes
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.ResumeID == id && r.UserID == currentUserId);

            if (pdfCv == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ PDF hoặc bạn không có quyền sở hữu." });
            }

            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserId);
            string rawText = string.Empty;

            // 1. Ưu tiên lấy văn bản đã bóc sẵn trong JsonContent (clean_text) để tiết kiệm thời gian
            if (!string.IsNullOrWhiteSpace(pdfCv.JsonContent))
            {
                try
                {
                    var jObj = Newtonsoft.Json.Linq.JObject.Parse(pdfCv.JsonContent);
                    rawText = jObj["clean_text"]?.ToString() ?? string.Empty;
                }
                catch { }
            }

            // 2. Nếu chưa có clean_text, đọc lại trực tiếp từ tệp PDF trên ổ đĩa
            if (string.IsNullOrWhiteSpace(rawText) && !string.IsNullOrWhiteSpace(pdfCv.FileUploadUrl))
            {
                try
                {
                    string relPath = pdfCv.FileUploadUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                    var baseUploads = AppRuntimeHelper.GetUploadsFolder(_config, _env.ContentRootPath);
                    string candidatePath = Path.Combine(baseUploads, relPath);
                    if (!System.IO.File.Exists(candidatePath))
                    {
                        candidatePath = Path.Combine(_env.ContentRootPath, "wwwroot", relPath);
                    }

                    if (System.IO.File.Exists(candidatePath))
                    {
                        await using var fs = new FileStream(candidatePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                        var (extractOk, extracted, _, _, _) = await _cvParsingService.ExtractRawTextFromPdfAsync(fs, Path.GetFileName(candidatePath));
                        if (extractOk && !string.IsNullOrWhiteSpace(extracted))
                        {
                            rawText = extracted;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Không thể đọc lại tệp PDF khi chuyển sang Canvas cho Resume #{ResumeId}", id);
                }
            }

            // 3. Phân tích văn bản sang cấu trúc CV (nếu AI offline vẫn khởi tạo an toàn với thông tin cơ bản & tóm tắt)
            ParsedCvDto parsedDto = new ParsedCvDto();
            if (!string.IsNullOrWhiteSpace(rawText) && rawText.Length >= 20)
            {
                try
                {
                    parsedDto = await _cvParsingService.ParseRawTextToStructuredCvAsync(rawText);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "AI Parser tạm gián đoạn khi chuyển PDF #{ResumeId} sang Canvas; dùng chế độ dự phòng.", id);
                }
            }

            string resolvedFullName = !string.IsNullOrWhiteSpace(parsedDto.General?.FullName)
                ? parsedDto.General.FullName.Trim()
                : (!string.IsNullOrWhiteSpace(pdfCv.FullName) ? pdfCv.FullName : (user?.FullName ?? "Ứng viên"));
            string resolvedJobTitle = !string.IsNullOrWhiteSpace(parsedDto.General?.JobTitle)
                ? parsedDto.General.JobTitle.Trim()
                : (!string.IsNullOrWhiteSpace(pdfCv.JobTitle) ? pdfCv.JobTitle : "Chuyên viên");
            string resolvedEmail = !string.IsNullOrWhiteSpace(parsedDto.General?.Email) && !parsedDto.General.Email.Contains("[EMAIL", StringComparison.OrdinalIgnoreCase)
                ? parsedDto.General.Email.Trim()
                : (!string.IsNullOrWhiteSpace(pdfCv.Email) ? pdfCv.Email : (user?.Email ?? string.Empty));
            string resolvedPhone = !string.IsNullOrWhiteSpace(parsedDto.General?.Phone) && !parsedDto.General.Phone.Contains("[PHONE", StringComparison.OrdinalIgnoreCase)
                ? parsedDto.General.Phone.Trim()
                : (!string.IsNullOrWhiteSpace(pdfCv.Phone) ? pdfCv.Phone : (user?.Phone ?? string.Empty));
            string resolvedAddress = !string.IsNullOrWhiteSpace(parsedDto.General?.Address)
                ? parsedDto.General.Address.Trim()
                : (user?.Address ?? string.Empty);
            string resolvedSummary = !string.IsNullOrWhiteSpace(parsedDto.General?.Summary)
                ? parsedDto.General.Summary.Trim()
                : (!string.IsNullOrWhiteSpace(rawText)
                    ? (rawText.Length > 420 ? rawText.Substring(0, 420).Trim() + "..." : rawText.Trim())
                    : string.Empty);

            parsedDto.General ??= new ParsedCvGeneralDto();
            parsedDto.General.FullName = resolvedFullName;
            parsedDto.General.JobTitle = resolvedJobTitle;
            parsedDto.General.Email = resolvedEmail;
            parsedDto.General.Phone = resolvedPhone;
            parsedDto.General.Address = resolvedAddress;
            parsedDto.General.Summary = resolvedSummary;

            string vueStructuredJson = _cvParsingService.MapToVueBuilderJson(parsedDto);
            var parsedStruct = Newtonsoft.Json.Linq.JObject.Parse(vueStructuredJson);

            string targetTemplateKey = "tran-hoai-thu";
            var matchedCanvasTpl = await CanvasTemplateService.GetDbTemplateByKeyAsync(_context, targetTemplateKey)
                ?? (await _context.CanvasTemplates.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.SortOrder).FirstOrDefaultAsync());
            if (matchedCanvasTpl != null)
            {
                targetTemplateKey = matchedCanvasTpl.TemplateKey;
            }

            var (_, initialDesignRec) = CanvasTemplateService.CreateInitialCanvasRecords(
                matchedCanvasTpl,
                targetTemplateKey,
                resolvedFullName,
                resolvedEmail,
                resolvedPhone,
                resolvedAddress);

            var sectionsArray = new Newtonsoft.Json.Linq.JArray();
            var sectionsToInsert = new List<ResumeSection>();
            if (parsedStruct["sections"] is Newtonsoft.Json.Linq.JArray mappedSecs)
            {
                int order = 0;
                foreach (var token in mappedSecs.OfType<Newtonsoft.Json.Linq.JObject>())
                {
                    string secType = (token["type"]?.ToString() ?? token["id"]?.ToString() ?? "section").ToLowerInvariant();
                    var items = token["items"] as Newtonsoft.Json.Linq.JArray ?? new Newtonsoft.Json.Linq.JArray();
                    if (!items.Any()) continue;

                    sectionsArray.Add(new Newtonsoft.Json.Linq.JObject
                    {
                        ["id"] = secType,
                        ["type"] = secType,
                        ["title"] = token["title"]?.ToString() ?? secType,
                        ["isVisible"] = true,
                        ["items"] = items
                    });
                    sectionsToInsert.Add(new ResumeSection
                    {
                        SectionType = secType,
                        ContentJSON = items.ToString(Newtonsoft.Json.Formatting.None),
                        SortOrder = order++
                    });
                }
            }

            var canvasEnvelope = new Newtonsoft.Json.Linq.JObject
            {
                ["schemaVersion"] = 2,
                ["editor"] = "canvas",
                ["general"] = new Newtonsoft.Json.Linq.JObject
                {
                    ["fullName"] = resolvedFullName,
                    ["jobTitle"] = resolvedJobTitle,
                    ["email"] = resolvedEmail,
                    ["phone"] = resolvedPhone,
                    ["address"] = resolvedAddress,
                    ["summary"] = resolvedSummary
                },
                ["sections"] = sectionsArray,
                ["metadata"] = new Newtonsoft.Json.Linq.JObject
                {
                    ["templateKey"] = targetTemplateKey,
                    ["convertedFromPdfResumeId"] = pdfCv.ResumeID,
                    ["isSampleContent"] = false,
                    ["needsInitialLayout"] = true,
                    ["updatedAt"] = DateTime.UtcNow.ToString("o")
                }
            };
            canvasEnvelope = CanvasDataProjector.ProjectCanvasPayload(canvasEnvelope);
            canvasEnvelope.Remove("designDocument");

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                string cleanBaseTitle = (pdfCv.Title ?? resolvedFullName).Replace("CV Canvas:", "", StringComparison.OrdinalIgnoreCase).Trim();
                var newCanvasCv = new Resume
                {
                    UserID = currentUserId,
                    EditorType = "canvas",
                    CanvasTemplateId = matchedCanvasTpl?.Id,
                    Title = $"CV Canvas: {cleanBaseTitle}",
                    FullName = resolvedFullName,
                    JobTitle = resolvedJobTitle,
                    Email = resolvedEmail,
                    Phone = resolvedPhone,
                    Address = resolvedAddress,
                    Summary = resolvedSummary,
                    JsonContent = canvasEnvelope.ToString(Newtonsoft.Json.Formatting.None),
                    IsDraft = false,
                    IsPublic = false,
                    Version = 1,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                _context.Resumes.Add(newCanvasCv);
                await _context.SaveChangesAsync();

                initialDesignRec.ResumeID = newCanvasCv.ResumeID;
                _context.ResumeCanvasDocuments.Add(initialDesignRec);

                foreach (var sec in sectionsToInsert)
                {
                    sec.ResumeID = newCanvasCv.ResumeID;
                    _context.ResumeSections.Add(sec);
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                string targetUrl = Url.Action("Studio", "Resume", new { id = newCanvasCv.ResumeID }) ?? $"/Resume/Studio/{newCanvasCv.ResumeID}";
                return Json(new
                {
                    success = true,
                    resumeId = newCanvasCv.ResumeID,
                    redirectUrl = targetUrl,
                    message = "Đã chuyển đổi CV PDF sang bản thiết kế Canvas Studio thành công!"
                });
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger?.LogError(ex, "Lỗi chuyển đổi PDF #{ResumeId} sang Canvas", id);
                return StatusCode(500, new { success = false, message = "Không thể khởi tạo bản CV Canvas từ tệp PDF này." });
            }
        }

        // ==========================================
        // KHO MẪU SMARTCV CANVAS STUDIO (CHÍNH THỨC)
        // ==========================================
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> CanvasTemplates()
        {
            if (!IsCanvasStudioEnabled())
            {
                return NotFound("Tính năng Canvas Studio hiện đang tạm đóng.");
            }

            if (!CanvasStudioAccessHelper.CanBrowseCatalog(_config, User))
            {
                return Forbid();
            }

            var templates = await CanvasTemplateService.GetTemplatesAsync(_context);
            return View("CanvasTemplates", templates);
        }

        // Điều hướng tương thích ngược 301 từ URL BetaTemplates cũ sang CanvasTemplates
        [HttpGet]
        [AllowAnonymous]
        public IActionResult BetaTemplates()
        {
            return RedirectToActionPermanent("CanvasTemplates");
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCanvas([FromForm] string templateKey)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();

            if (!IsCanvasStudioEnabled())
            {
                return NotFound("Tính năng Canvas Studio hiện đang tạm đóng.");
            }

            if (!CanCurrentUserAccessCanvasStudio())
            {
                return Forbid();
            }

            var dbTemplate = await CanvasTemplateService.GetDbTemplateByKeyAsync(_context, templateKey);
            if (dbTemplate == null && !CanvasTemplateService.IsValidTemplateKey(templateKey))
            {
                return BadRequest("Mẫu CV không hợp lệ hoặc không thuộc danh mục cho phép.");
            }

            int currentUserId = GetCurrentUserId();
            var currentUser = await _context.Users.FirstOrDefaultAsync(u => u.UserID == currentUserId);

            string safeFullName = currentUser?.FullName ?? User.Identity?.Name ?? "Ứng viên";
            string safeEmail = currentUser?.Email ?? string.Empty;

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var (contentEnvelope, designRecord) = CanvasTemplateService.CreateInitialCanvasRecords(
                    dbTemplate,
                    templateKey,
                    safeFullName,
                    safeEmail,
                    currentUser?.Phone,
                    currentUser?.Address);

                string templateDisplayName = dbTemplate?.TemplateName ?? CanvasTemplateService.GetTemplateName(templateKey);
                string resolvedJobTitle = System.Net.WebUtility.HtmlDecode(contentEnvelope["general"]?["jobTitle"]?.ToString() ?? "Chuyên viên");
                string resolvedSummary = System.Net.WebUtility.HtmlDecode(contentEnvelope["general"]?["summary"]?.ToString() ?? string.Empty);

                // Cơ chế "1 Ô Nháp Duy Nhất (Single Active Draft)":
                // Chỉ lưu cố định các CV đã xuất PDF (IsDraft == false), đã nộp ứng tuyển hoặc là bản sao theo Job.
                // Với các CV Canvas đang nháp (IsDraft == true), chỉ giữ lại và tái sử dụng 1 bản nháp gần nhất.
                var appliedResumeIds = await _context.Applications
                    .Select(a => a.ResumeID)
                    .Distinct()
                    .ToListAsync();
                var parentResumeIds = await _context.Resumes
                    .Where(r => r.UserID == currentUserId && r.ParentResumeID != null)
                    .Select(r => r.ParentResumeID!.Value)
                    .Distinct()
                    .ToListAsync();

                var activeCanvasDrafts = await _context.Resumes
                    .Include(r => r.CanvasDocument)
                    .Where(r => r.UserID == currentUserId
                             && r.EditorType == "canvas"
                             && r.IsDraft == true
                             && r.ParentResumeID == null
                             && !appliedResumeIds.Contains(r.ResumeID)
                             && !parentResumeIds.Contains(r.ResumeID))
                    .OrderByDescending(r => r.UpdatedAt)
                    .ThenByDescending(r => r.ResumeID)
                    .ToListAsync();

                var reusableDraft = activeCanvasDrafts.FirstOrDefault();

                // Dọn sạch các bản nháp dư thừa cũ hơn (nếu có từ các phiên trước) để giải phóng DB & ổ cứng
                if (activeCanvasDrafts.Count > 1)
                {
                    var extraDrafts = activeCanvasDrafts.Skip(1).ToList();
                    var extraIds = extraDrafts.Select(d => d.ResumeID).ToList();

                    var extraSections = await _context.ResumeSections.Where(s => extraIds.Contains(s.ResumeID)).ToListAsync();
                    if (extraSections.Any()) _context.ResumeSections.RemoveRange(extraSections);

                    var extraEmbeddings = await _context.CVEmbeddings.Where(e => extraIds.Contains(e.ResumeID)).ToListAsync();
                    if (extraEmbeddings.Any()) _context.CVEmbeddings.RemoveRange(extraEmbeddings);

                    foreach (var extra in extraDrafts)
                    {
                        var dir = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "canvas_assets", extra.ResumeID.ToString());
                        if (Directory.Exists(dir))
                        {
                            try { Directory.Delete(dir, recursive: true); } catch { }
                        }
                    }

                    _context.Resumes.RemoveRange(extraDrafts);
                    await _context.SaveChangesAsync();
                }

                int targetResumeId;

                if (reusableDraft != null)
                {
                    // Kiểm tra xem người dùng đã tự gõ nội dung riêng vào bản nháp này chưa (isSampleContent == false)
                    bool hasUserTypedContent = false;
                    Newtonsoft.Json.Linq.JObject? prevJson = null;
                    if (!string.IsNullOrWhiteSpace(reusableDraft.JsonContent) && reusableDraft.JsonContent.Trim() != "{}")
                    {
                        try
                        {
                            prevJson = Newtonsoft.Json.Linq.JObject.Parse(reusableDraft.JsonContent);
                            hasUserTypedContent = ((bool?)prevJson["metadata"]?["isSampleContent"] == false);
                        }
                        catch { }
                    }

                    if (hasUserTypedContent && prevJson != null)
                    {
                        // Bảo toàn 100% chữ người dùng đã gõ, chỉ chuyển bố cục sang mẫu mới
                        prevJson["schemaVersion"] = 2;
                        prevJson["editor"] = "canvas";
                        prevJson["metadata"] ??= new Newtonsoft.Json.Linq.JObject();
                        prevJson["metadata"]!["templateKey"] = dbTemplate?.TemplateKey ?? templateKey.Trim().ToLowerInvariant();
                        prevJson["metadata"]!["needsInitialLayout"] = true;
                        prevJson["metadata"]!["updatedAt"] = DateTime.UtcNow.ToString("o");
                        prevJson = CanvasDataProjector.ProjectCanvasPayload(prevJson);

                        reusableDraft.CanvasTemplateId = dbTemplate?.Id;
                        reusableDraft.Title = $"CV Canvas: {templateDisplayName}";
                        reusableDraft.JsonContent = prevJson.ToString(Newtonsoft.Json.Formatting.None);
                        reusableDraft.Version += 1;
                        reusableDraft.UpdatedAt = DateTime.Now;
                    }
                    else
                    {
                        // Bản nháp cũ chỉ mới mở xem thử dữ liệu mẫu -> dọn ảnh tạm cũ và nạp sạch mẫu mới
                        var oldAssets = await _context.ResumeCanvasAssets.Where(a => a.ResumeID == reusableDraft.ResumeID).ToListAsync();
                        if (oldAssets.Any()) _context.ResumeCanvasAssets.RemoveRange(oldAssets);

                        var draftAssetDir = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "canvas_assets", reusableDraft.ResumeID.ToString());
                        if (Directory.Exists(draftAssetDir))
                        {
                            try { Directory.Delete(draftAssetDir, recursive: true); } catch { }
                        }

                        var oldSections = await _context.ResumeSections.Where(s => s.ResumeID == reusableDraft.ResumeID).ToListAsync();
                        if (oldSections.Any()) _context.ResumeSections.RemoveRange(oldSections);

                        reusableDraft.CanvasTemplateId = dbTemplate?.Id;
                        reusableDraft.Title = $"CV Canvas: {templateDisplayName}";
                        reusableDraft.FullName = safeFullName;
                        reusableDraft.JobTitle = resolvedJobTitle;
                        reusableDraft.Email = safeEmail;
                        reusableDraft.Phone = currentUser?.Phone ?? string.Empty;
                        reusableDraft.Address = currentUser?.Address ?? string.Empty;
                        reusableDraft.Summary = resolvedSummary;
                        reusableDraft.JsonContent = contentEnvelope.ToString(Newtonsoft.Json.Formatting.None);
                        reusableDraft.Version += 1;
                        reusableDraft.UpdatedAt = DateTime.Now;
                    }

                    if (reusableDraft.CanvasDocument != null)
                    {
                        reusableDraft.CanvasDocument.SchemaVersion = designRecord.SchemaVersion;
                        reusableDraft.CanvasDocument.ThemeConfigJson = designRecord.ThemeConfigJson;
                        reusableDraft.CanvasDocument.PagesJson = designRecord.PagesJson;
                        reusableDraft.CanvasDocument.UnplacedItemsJson = null;
                        reusableDraft.CanvasDocument.PageCount = designRecord.PageCount;
                        reusableDraft.CanvasDocument.UpdatedAt = DateTime.UtcNow;
                    }
                    else
                    {
                        designRecord.ResumeID = reusableDraft.ResumeID;
                        _context.ResumeCanvasDocuments.Add(designRecord);
                    }

                    targetResumeId = reusableDraft.ResumeID;
                }
                else
                {
                    var newCv = new Resume
                    {
                        UserID = currentUserId,
                        TemplateID = null,
                        EditorType = "canvas",
                        CanvasTemplateId = dbTemplate?.Id,
                        Title = $"CV Canvas: {templateDisplayName}",
                        FullName = safeFullName,
                        JobTitle = resolvedJobTitle,
                        Email = safeEmail,
                        Phone = currentUser?.Phone ?? string.Empty,
                        Address = currentUser?.Address ?? string.Empty,
                        Summary = resolvedSummary,
                        JsonContent = contentEnvelope.ToString(Newtonsoft.Json.Formatting.None),
                        Version = 1,
                        IsDraft = true,
                        IsPublic = false,
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now
                    };

                    _context.Resumes.Add(newCv);
                    await _context.SaveChangesAsync();

                    designRecord.ResumeID = newCv.ResumeID;
                    _context.ResumeCanvasDocuments.Add(designRecord);
                    targetResumeId = newCv.ResumeID;
                }

                if (dbTemplate != null)
                {
                    dbTemplate.UsageCount += 1;
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                sw.Stop();
                _logger?.LogInformation("CanvasStudio Telemetry: Opened/Reused Canvas CV {ResumeId} from template {TemplateKey} in {ElapsedMs}ms",
                    targetResumeId, templateKey, sw.ElapsedMilliseconds);

                return RedirectToAction("Studio", new { id = targetResumeId });
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                sw.Stop();
                _logger?.LogError(ex, "CanvasStudio Telemetry: Lỗi tạo CV Canvas từ mẫu {TemplateKey}", templateKey);
                TempData["ErrorMessage"] = AppRuntimeHelper.FormatClientError("Có lỗi xảy ra khi tạo CV Canvas.", ex, "Resume.CreateCanvas");
                return RedirectToAction("CanvasTemplates");
            }
        }

        // ==========================================
        // TEST VUE CV FUNCTIONALITY
        // ==========================================

        // 8. Hiển thị danh sách mẫu CV Vue (Dùng cho Testing)
        public async Task<IActionResult> VueTemplates()
        {
            int userId = GetCurrentUserId();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
            ViewBag.IsPro = user?.IsPro ?? false;

            var vueTemplates = await _context.VueTemplates
                                .Where(t => t.IsActive == true)
                                .ToListAsync();
            return View(vueTemplates);
        }

        // 9. Tạo CV từ mẫu Vue
        [HttpGet]
        public async Task<IActionResult> CreateVue(int id)
        {
            int userId = GetCurrentUserId();
            if (userId == 0) return RedirectToAction("Login", "Account");

            var vueTemplate = await _context.VueTemplates.FindAsync(id);
            if (vueTemplate == null) return RedirectToAction("VueTemplates");

            // Kiểm tra quyền Pro
            var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
            bool isPro = user?.IsPro ?? false;

            if (vueTemplate.IsPremium && !isPro)
            {
                TempData["ErrorMessage"] = "Mẫu CV này chỉ dành cho thành viên Pro. Hãy nâng cấp tài khoản để sử dụng!";
                return RedirectToAction("VueTemplates");
            }

            // --- CẢI TIẾN: Tránh lưu trùng lặp bằng cách tìm theo UserID và TemplateID thực tế ---
            // Chỉ tìm các bản ghi có Title bắt đầu bằng "CV Vue: " để tránh bốc nhầm dữ liệu của bảng cũ
            var existingResume = await _context.Resumes
                .FirstOrDefaultAsync(r => r.UserID == userId 
                                       && r.TemplateID == id 
                                       && r.Title.StartsWith("CV Vue: "));

            if (existingResume != null)
            {
                // Nếu đã có, chuyển hướng thẳng vào Builder với ID cũ
                return RedirectToAction("Builder", new { id = existingResume.ResumeID });
            }

            // Nếu chưa có, tiến hành tạo mới với TemplateID thực tế
            var resume = new Resume
            {
                UserID = userId,
                TemplateID = id, // Lấy Id thực tế từ bảng VueTemplates
                Title = "CV Vue: " + vueTemplate.TemplateName,
                IsDraft = true,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                // Lưu ComponentName vào JsonContent để Vue Builder nhận diện mẫu cần dùng
                JsonContent = JsonSerializer.Serialize(new { 
                    overrideTemplate = vueTemplate.ComponentName,
                    theme = new { primaryColor = "#2b5c8f" },
                    general = new { fullName = "", jobTitle = "" }
                })
            };

            _context.Resumes.Add(resume);
            await _context.SaveChangesAsync();

            return RedirectToAction("Builder", new { id = resume.ResumeID });
        }

        // ==========================================
        // TÍNH NĂNG AI CV IMPORT (TỰ ĐỘNG ĐIỀN CV TỪ PDF)
        // ==========================================

        /// <summary>
        /// API Bước 1: Tiếp nhận file PDF, gọi microservice trích xuất text nguyên bản và AI Structured Parser
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> ParseCvPdf(IFormFile cvPdf)
        {
            var pdfCheck = FileSecurityHelper.ValidatePdf(cvPdf, 5 * 1024 * 1024);
            if (!pdfCheck.IsValid)
            {
                return Json(new { success = false, message = pdfCheck.ErrorMessage ?? "Tệp PDF không hợp lệ." });
            }

            // AI-02: Kiểm tra hạn mức sử dụng AI theo ngày trước khi trích xuất & phân tích CV bằng AI
            int userId = GetCurrentUserId();
            var quota = await _aiQuotaService.CheckQuotaAsync(userId, User);
            if (!quota.Allowed)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, message = quota.Message });
            }

            try
            {
                using var stream = cvPdf.OpenReadStream();
                var (extractOk, rawText, wordCount, isScan, error) = await _cvParsingService.ExtractRawTextFromPdfAsync(stream, cvPdf.FileName);

                if (!extractOk)
                {
                    return Json(new { success = false, message = error ?? "Không thể trích xuất văn bản từ file PDF." });
                }

                if (isScan || wordCount < 20)
                {
                    return Json(new { success = false, message = "File PDF có vẻ là ảnh scan hoặc không chứa văn bản số có thể nhận diện được." });
                }

                var parsedDto = await _cvParsingService.ParseRawTextToStructuredCvAsync(rawText);

                // [P2] Kiểm tra nếu AI không nhận diện được bất kỳ trường dữ liệu cốt lõi nào
                bool hasCoreData = !string.IsNullOrWhiteSpace(parsedDto.General?.FullName)
                    || (parsedDto.Skills != null && parsedDto.Skills.Count > 0)
                    || (parsedDto.Experiences != null && parsedDto.Experiences.Count > 0)
                    || (parsedDto.Educations != null && parsedDto.Educations.Count > 0);

                if (!hasCoreData)
                {
                    return Json(new {
                        success = false,
                        message = !string.IsNullOrWhiteSpace(parsedDto.WarningMessage)
                            ? parsedDto.WarningMessage
                            : "AI không thể nhận diện được cấu trúc thông tin từ file CV này. Vui lòng kiểm tra lại định dạng file hoặc nhập trực tiếp."
                    });
                }

                await _aiQuotaService.RecordUsageAsync(
                    userId,
                    "parse_cv_pdf",
                    $"ParseCvPdf: {Path.GetFileName(cvPdf.FileName)} ({wordCount} words)",
                    "Successfully parsed CV PDF to structured JSON.",
                    Math.Max(200, wordCount * 2),
                    "CVParser");

                return Json(new {
                    success = true,
                    data = parsedDto,
                    rawTextWordCount = wordCount,
                    message = "Đã phân tích CV thành công!"
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ResumeController] Lỗi ParseCvPdf: " + ex.Message);
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Có lỗi xảy ra trong quá trình phân tích CV.", ex, "Resume.ParseCvPdf") });
            }
        }

        /// <summary>
        /// API Bước 2: Người dùng xem lại, sửa đổi xong và bấm Xác nhận -> Lưu CSDL và chuyển tới Builder
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmImportCv([FromBody] ConfirmImportCvRequest request)
        {
            int userId = GetCurrentUserId();
            if (userId == 0)
            {
                return Json(new { success = false, message = "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại." });
            }

            if (request == null || request.Dto == null)
            {
                return Json(new { success = false, message = "Dữ liệu CV không hợp lệ." });
            }

            try
            {
                // 1. Tìm thông tin mẫu CV Vue
                var template = await _context.VueTemplates.FindAsync(request.TemplateId);
                if (template == null)
                {
                    // [P2] Chặn đứng template không tồn tại, không tự ý gán fallback 39 ảo
                    return Json(new { success = false, message = "Mẫu CV đã chọn không tồn tại trong hệ thống." });
                }

                // [P1] Kiểm tra quyền Pro ở Backend
                var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
                bool isPro = user?.IsPro ?? false;
                if (template.IsPremium && !isPro)
                {
                    return Json(new { success = false, message = "Mẫu CV này chỉ dành riêng cho thành viên Pro. Vui lòng chọn mẫu miễn phí hoặc nâng cấp tài khoản." });
                }

                string componentName = template.ComponentName ?? "NguyenYenNhi";

                // 2. Chuyển đổi DTO sang đúng JsonContent chuẩn 100% của Vue CV Builder
                string jsonContent = _cvParsingService.MapToVueBuilderJson(request.Dto, componentName);

                // 3. Tạo bản ghi Resume mới với tiền tố "CV Vue: " để tích hợp đồng bộ
                string candidateName = !string.IsNullOrWhiteSpace(request.Dto.General.FullName) ? request.Dto.General.FullName.Trim() : "Nhập từ PDF";
                var resume = new Resume
                {
                    UserID = userId,
                    TemplateID = template.Id, // Khóa ngoại chính xác từ bảng VueTemplates
                    Title = "CV Vue: " + candidateName,
                    FullName = request.Dto.General.FullName,
                    JobTitle = request.Dto.General.JobTitle,
                    Email = request.Dto.General.Email,
                    Phone = request.Dto.General.Phone,
                    IsDraft = true,
                    JsonContent = jsonContent,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                _context.Resumes.Add(resume);
                await _context.SaveChangesAsync();

                return Json(new
                {
                    success = true,
                    resumeId = resume.ResumeID,
                    redirectUrl = Url.Action("Builder", "Resume", new { id = resume.ResumeID })
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ResumeController] Lỗi ConfirmImportCv: " + ex.Message);
                return Json(new { success = false, message = AppRuntimeHelper.FormatClientError("Không thể tạo bản ghi CV.", ex, "Resume.ConfirmParsedCv") });
            }
        }

        // ==========================================
        // TÍNH NĂNG CV & PORTFOLIO CÔNG KHAI
        // ==========================================
        [HttpGet("/cv/p/{slug}")]
        [AllowAnonymous]
        public async Task<IActionResult> Public(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug) || System.Text.RegularExpressions.Regex.IsMatch(slug.Trim(), @"^\d+$"))
            {
                return RenderPublicCvNotFound();
            }

            string normalizedSlug = _shareAccess.NormalizeSlug(slug);
            if (string.IsNullOrWhiteSpace(normalizedSlug))
            {
                return RenderPublicCvNotFound();
            }

            var resume = await _context.Resumes
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.Slug == normalizedSlug);

            var access = await _shareAccess.EvaluateAccessAsync(HttpContext, resume);
            if (access.DeniedNotFound || resume == null)
            {
                return RenderPublicCvNotFound();
            }

            if (access.RequiresPasscode)
            {
                string gateRobots = _shareAccess.GetRobotsDirective(resume, isGateOrError: true);
                ViewData["RobotsMeta"] = gateRobots;
                _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, gateRobots, noStore: true);

                return View("~/Views/Portfolio/PasscodeGate.cshtml", new SharePasscodeGateViewModel
                {
                    Slug = resume.Slug ?? normalizedSlug,
                    TargetType = "cv",
                    ReturnUrl = $"/cv/p/{resume.Slug ?? normalizedSlug}"
                });
            }

            // Ghi nhận lượt xem chuẩn Privacy-by-Design (lọc bot, chính chủ, prefetch, DNT/GPC, burst debounce 30s)
            await _viewAnalytics.RecordViewAsync(HttpContext, resume, CvViewAnalyticsService.ChannelPublicCv);

            // Kiểm tra trạng thái Pro của chủ sở hữu CV (để hiển thị watermark cho Free)
            var owner = await _context.Users.FirstOrDefaultAsync(u => u.UserID == resume.UserID);
            int currentUserId = GetCurrentUserId();
            ViewBag.IsOwnerPro = owner?.IsPro ?? false;
            ViewBag.IsOpenToWork = owner?.IsOpenToWork ?? false;
            ViewBag.ResumeId = resume.ResumeID;
            ViewBag.IsOwner = (currentUserId > 0 && currentUserId == resume.UserID);

            string robotsDirective = _shareAccess.GetRobotsDirective(resume);
            ViewData["RobotsMeta"] = robotsDirective;
            bool hasPasscode = !string.IsNullOrWhiteSpace(resume.SharePasscodeHash);
            _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, robotsDirective, noStore: hasPasscode || !resume.IsPublic);

            if (CanvasTemplateService.IsCanvasResume(resume))
            {
                var canvasPayload = await CanvasTemplateService.BuildCanvasRenderPayloadAsync(_context, resume);
                ViewBag.TemplateDtoJson = canvasPayload.TemplateDtoJson;
                ViewBag.PagesJsonRaw = canvasPayload.PagesJsonRaw;
                ViewBag.GeneralJsonRaw = canvasPayload.GeneralJsonRaw;
                ViewBag.SectionsJsonRaw = canvasPayload.SectionsJsonRaw;
                ViewBag.MetadataJsonRaw = canvasPayload.MetadataJsonRaw;
                ViewBag.ThemeJsonRaw = canvasPayload.ThemeJsonRaw;
                return View("PublicViewerCanvas", resume);
            }

            return View("PublicViewerCVVue", resume);
        }

        private IActionResult RenderPublicCvNotFound()
        {
            Response.StatusCode = 404;
            string robotsDirective = _shareAccess.GetRobotsDirective(null, isGateOrError: true);
            ViewData["RobotsMeta"] = robotsDirective;
            _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, robotsDirective, noStore: true);
            ViewBag.ErrorMessage = "CV này không tồn tại hoặc chủ sở hữu đã tắt chế độ chia sẻ công khai.";
            return View("~/Views/Portfolio/NotFound.cshtml");
        }

        [HttpGet("/Resume/GetShareSettings/{id:int}")]
        public async Task<IActionResult> GetShareSettings(int id)
        {
            int userId = GetCurrentUserId();
            var resume = await _context.Resumes
                .AsNoTracking()
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.ResumeID == id && r.UserID == userId);

            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy CV." });
            }

            return Json(BuildShareSettingsPayload(resume));
        }

        [HttpPost("/Resume/UpdateShareSettings")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateShareSettings([FromBody] UpdateShareSettingsRequest model)
        {
            if (model == null || model.ResumeId <= 0)
            {
                return BadRequest(new { success = false, message = "Yêu cầu không hợp lệ." });
            }

            int userId = GetCurrentUserId();
            var resume = await _context.Resumes
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.ResumeID == model.ResumeId && r.UserID == userId);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy CV." });
            }

            // Kiểm tra giới hạn tối đa 4 CV công khai (loại trừ chính bản ghi hiện tại)
            if (model.IsPublic)
            {
                int otherPublicCount = await _context.Resumes.CountAsync(r => r.UserID == userId && r.IsPublic && r.ResumeID != resume.ResumeID);
                if (otherPublicCount >= 4)
                {
                    return Json(new { success = false, message = "Bạn chỉ có thể công khai tối đa 4 CV trên hồ sơ cá nhân." });
                }
            }

            // 1. Xử lý Slug tùy chỉnh hoặc tự sinh
            if (!string.IsNullOrWhiteSpace(model.CustomSlug))
            {
                var slugCheck = _shareAccess.ValidateCustomSlug(model.CustomSlug);
                if (!slugCheck.IsValid)
                {
                    return Json(new { success = false, message = slugCheck.ErrorMessage });
                }

                bool slugTaken = await _context.Resumes.AnyAsync(r => r.Slug == slugCheck.NormalizedSlug && r.ResumeID != resume.ResumeID);
                if (slugTaken)
                {
                    return Json(new { success = false, message = "Đường dẫn (slug) này đã được sử dụng. Vui lòng chọn tên khác." });
                }

                if (!string.Equals(resume.Slug, slugCheck.NormalizedSlug, StringComparison.Ordinal))
                {
                    resume.Slug = slugCheck.NormalizedSlug;
                    resume.ShareTokenVersion += 1; // Đổi slug đồng thời làm mới token version
                }
            }
            else if (model.IsPublic && string.IsNullOrWhiteSpace(resume.Slug))
            {
                string baseStr = !string.IsNullOrWhiteSpace(resume.FullName)
                    ? resume.FullName
                    : (!string.IsNullOrWhiteSpace(resume.Title) ? resume.Title : "ho-so");
                resume.Slug = await _shareAccess.GenerateUniqueSlugAsync(baseStr, resume.ResumeID);
            }

            // 2. Xử lý Passcode tùy chọn
            string passcodeAction = (model.PasscodeAction ?? "keep").Trim().ToLowerInvariant();
            if (passcodeAction == "set")
            {
                var passcodeCheck = _shareAccess.ValidatePasscodeFormat(model.Passcode);
                if (!passcodeCheck.IsValid)
                {
                    return Json(new { success = false, message = passcodeCheck.ErrorMessage });
                }

                resume.SharePasscodeHash = _shareAccess.HashPasscode(model.Passcode!);
                resume.ShareTokenVersion += 1; // Vô hiệu mọi cookie mở khóa cũ
            }
            else if (passcodeAction == "remove")
            {
                if (!string.IsNullOrEmpty(resume.SharePasscodeHash))
                {
                    resume.SharePasscodeHash = null;
                    resume.ShareTokenVersion += 1;
                }
            }

            // 3. Xử lý trạng thái công khai & thiết lập robots/noindex
            if (resume.IsPublic && !model.IsPublic)
            {
                resume.ShareTokenVersion += 1; // Tắt công khai -> hủy phiên mở khóa cũ
            }
            resume.IsPublic = model.IsPublic;

            // Khi bật Passcode, robots luôn phải là noindex để tránh lập chỉ mục
            resume.AllowSearchIndexing = string.IsNullOrEmpty(resume.SharePasscodeHash) && model.AllowSearchIndexing;
            if (model.AllowViewAnalytics.HasValue)
            {
                resume.AllowViewAnalytics = model.AllowViewAnalytics.Value;
            }
            if (model.AllowRegionAggregation.HasValue)
            {
                resume.AllowRegionAggregation = resume.AllowViewAnalytics && model.AllowRegionAggregation.Value;
            }
            else if (!resume.AllowViewAnalytics)
            {
                resume.AllowRegionAggregation = false;
            }
            resume.UpdatedAt = DateTime.Now;

            try
            {
                await _context.SaveChangesAsync();
                return Json(BuildShareSettingsPayload(resume, "Đã cập nhật cài đặt chia sẻ công khai."));
            }
            catch (DbUpdateException)
            {
                return Json(new { success = false, message = "Đường dẫn (slug) vừa được sử dụng bởi hồ sơ khác, vui lòng thử lại." });
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Lỗi UpdateShareSettings cho ResumeID {ResumeID}", resume.ResumeID);
                return Json(new { success = false, message = "Không thể lưu cài đặt chia sẻ. Vui lòng thử lại." });
            }
        }

        [HttpPost("/Resume/RevokeShareLink")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RevokeShareLink([FromBody] RevokeShareLinkRequest model)
        {
            if (model == null || model.ResumeId <= 0)
            {
                return BadRequest(new { success = false, message = "Yêu cầu không hợp lệ." });
            }

            int userId = GetCurrentUserId();
            var resume = await _context.Resumes
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.ResumeID == model.ResumeId && r.UserID == userId);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy CV." });
            }

            string mode = (model.Mode ?? "rotate").Trim().ToLowerInvariant();
            resume.ShareTokenVersion += 1; // Luôn vô hiệu hóa mọi cookie mở khóa đã cấp trước đó

            string message;
            if (mode == "private")
            {
                resume.IsPublic = false;
                resume.Slug = null;
                resume.AllowSearchIndexing = false;
                message = "Đã thu hồi liên kết cũ và chuyển CV sang chế độ riêng tư.";
            }
            else
            {
                string baseStr = !string.IsNullOrWhiteSpace(resume.FullName)
                    ? resume.FullName
                    : (!string.IsNullOrWhiteSpace(resume.Title) ? resume.Title : "ho-so");
                resume.Slug = await _shareAccess.GenerateUniqueSlugAsync(baseStr, resume.ResumeID);
                message = "Đã thu hồi liên kết cũ và tạo liên kết mới. Mọi đường dẫn cũ sẽ không còn truy cập được.";
            }

            resume.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            return Json(BuildShareSettingsPayload(resume, message));
        }

        private object BuildShareSettingsPayload(Resume resume, string? message = null)
        {
            bool hasPasscode = !string.IsNullOrWhiteSpace(resume.SharePasscodeHash);
            string? slug = string.IsNullOrWhiteSpace(resume.Slug) ? null : resume.Slug;
            string robotsDirective = _shareAccess.GetRobotsDirective(resume);
            string hostUrl = Request != null && Request.Host.HasValue
                ? $"{Request.Scheme}://{Request.Host}"
                : string.Empty;
            string? publicPortfolioUrl = resume.IsPublic && slug != null ? $"{hostUrl}/p/{slug}" : null;
            string? publicCvUrl = resume.IsPublic && slug != null ? $"{hostUrl}/cv/p/{slug}" : null;

            var owner = resume.User;
            string fullName = !string.IsNullOrWhiteSpace(resume.FullName)
                ? resume.FullName!
                : (owner?.FullName ?? string.Empty);
            string? jobTitle = !string.IsNullOrWhiteSpace(resume.JobTitle)
                ? resume.JobTitle
                : owner?.ProfessionalTitle;
            string? safeLocation = !string.IsNullOrWhiteSpace(owner?.ExpectedLocation)
                ? owner.ExpectedLocation
                : ExtractSafeCityForQr(resume.Address ?? owner?.Address);
            string? rawSummary = !string.IsNullOrWhiteSpace(resume.Summary) ? resume.Summary : owner?.Summary;

            return new
            {
                success = true,
                message,
                resumeId = resume.ResumeID,
                title = resume.Title,
                isPublic = resume.IsPublic,
                slug,
                hasPasscode,
                allowSearchIndexing = resume.AllowSearchIndexing && !hasPasscode,
                robotsDirective,
                shareTokenVersion = resume.ShareTokenVersion,
                viewCount = resume.ViewCount,
                uniqueViewCount = resume.UniqueViewCount,
                allowViewAnalytics = resume.AllowViewAnalytics,
                allowRegionAggregation = resume.AllowRegionAggregation,
                portfolioUrl = slug != null ? $"/p/{slug}" : null,
                cvUrl = slug != null ? $"/cv/p/{slug}" : null,
                qrContact = new
                {
                    fullName,
                    jobTitle,
                    portfolioUrl = publicPortfolioUrl,
                    cvUrl = publicCvUrl,
                    location = safeLocation,
                    summary = rawSummary,
                    email = !string.IsNullOrWhiteSpace(resume.Email) ? resume.Email : owner?.Email,
                    phone = !string.IsNullOrWhiteSpace(resume.Phone) ? resume.Phone : owner?.Phone,
                    socialLinks = BuildSafeSocialLinksForQr(owner?.PortfolioLinks),
                    slug,
                    canSharePrivateContact = true,
                    isOwner = true
                }
            };
        }

        private static string? ExtractSafeCityForQr(string? address)
        {
            if (string.IsNullOrWhiteSpace(address)) return null;
            var parts = address.Split(new[] { ',', '-' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 ? parts[^1].Trim() : null;
        }

        private static List<object> BuildSafeSocialLinksForQr(string? rawLinks)
        {
            var result = new List<object>();
            if (string.IsNullOrWhiteSpace(rawLinks)) return result;

            var lines = rawLinks.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
                {
                    if (Uri.TryCreate("https://" + trimmed, UriKind.Absolute, out var httpsUri))
                    {
                        uri = httpsUri;
                        trimmed = httpsUri.ToString();
                    }
                    else
                    {
                        continue;
                    }
                }

                if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) continue;

                var host = uri.Host.ToLowerInvariant();
                string label = host.Contains("github.com") ? "GitHub"
                    : host.Contains("linkedin.com") ? "LinkedIn"
                    : (host.Contains("facebook.com") || host.Contains("fb.com")) ? "Facebook"
                    : host.Contains("gitlab.com") ? "GitLab"
                    : (host.Contains("youtube.com") || host.Contains("youtu.be")) ? "YouTube"
                    : "Website / Portfolio";

                result.Add(new { title = label, url = trimmed });
            }
            return result;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePublic([FromBody] TogglePublicRequest model)
        {
            int userId = GetCurrentUserId();
            var resume = await _context.Resumes
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.ResumeID == model.ResumeId && r.UserID == userId);
            if (resume == null) return Json(new { success = false, message = "Không tìm thấy CV." });

            // Giới hạn tối đa 4 CV công khai (loại trừ chính nó)
            if (model.IsPublic)
            {
                int otherPublicCount = await _context.Resumes.CountAsync(r => r.UserID == userId && r.IsPublic && r.ResumeID != resume.ResumeID);
                if (otherPublicCount >= 4)
                {
                    return Json(new { success = false, message = "Bạn chỉ có thể công khai tối đa 4 CV trên hồ sơ cá nhân." });
                }
            }

            if (resume.IsPublic && !model.IsPublic)
            {
                resume.ShareTokenVersion += 1;
                // Nếu tắt công khai đúng CV đang làm Portfolio chính thì tự động giải phóng vị trí chính
                if (resume.User != null && resume.User.PrimaryPortfolioResumeId == resume.ResumeID)
                {
                    resume.User.PrimaryPortfolioResumeId = null;
                }
            }

            resume.IsPublic = model.IsPublic;

            if (resume.IsPublic && string.IsNullOrWhiteSpace(resume.Slug))
            {
                string baseStr = !string.IsNullOrWhiteSpace(resume.FullName)
                    ? resume.FullName
                    : (!string.IsNullOrWhiteSpace(resume.Title) ? resume.Title : "ho-so");
                resume.Slug = await _shareAccess.GenerateUniqueSlugAsync(baseStr, resume.ResumeID);
            }

            try
            {
                await _context.SaveChangesAsync();
                return Json(new { success = true, slug = resume.Slug });
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Lỗi TogglePublic cho ResumeID {ResumeID}", resume.ResumeID);
                return Json(new { success = false, message = "Lỗi hệ thống, hãy liên hệ admin để giải quyết" });
            }
        }

        // =========================================================================
        // PORTFOLIO CHÍNH: CHỌN CV SẴN CÓ HOẶC TẢI CV PDF CÓ LỌC AI + XEM TRƯỚC
        // =========================================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetPrimaryPortfolio([FromBody] SetPrimaryPortfolioRequest model)
        {
            if (model == null || model.ResumeId <= 0)
            {
                return Json(new { success = false, message = "Mã CV không hợp lệ." });
            }

            int userId = GetCurrentUserId();
            var user = await _context.Users.FindAsync(userId);
            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == model.ResumeId && r.UserID == userId);
            if (user == null || resume == null)
            {
                return Json(new { success = false, message = "Không tìm thấy CV hoặc bạn không có quyền thao tác." });
            }

            // Đảm bảo CV được chọn ở trạng thái công khai (tối đa 4 CV trên Profile)
            if (!resume.IsPublic)
            {
                int publicCount = await _context.Resumes.CountAsync(r => r.UserID == userId && r.IsPublic && r.ResumeID != resume.ResumeID);
                if (publicCount >= 4)
                {
                    return Json(new
                    {
                        success = false,
                        message = "Profile đã đạt tối đa 4/4 CV công khai. Vui lòng tắt công khai 1 CV cũ trong tab Quản lý CV trước khi chọn CV này làm Portfolio chính."
                    });
                }
                resume.IsPublic = true;
            }

            if (string.IsNullOrWhiteSpace(resume.Slug))
            {
                string baseStr = !string.IsNullOrWhiteSpace(resume.Title)
                    ? resume.Title
                    : (!string.IsNullOrWhiteSpace(resume.FullName) ? resume.FullName : "ho-so");
                resume.Slug = await _shareAccess.GenerateUniqueSlugAsync(baseStr, resume.ResumeID);
            }

            user.PrimaryPortfolioResumeId = resume.ResumeID;
            await _context.SaveChangesAsync();

            return Json(new
            {
                success = true,
                resumeId = resume.ResumeID,
                resumeTitle = string.IsNullOrWhiteSpace(resume.Title) ? "CV chưa đặt tên" : resume.Title,
                slug = resume.Slug,
                portfolioUrl = $"/p/{resume.Slug}"
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> ParsePortfolioPdfPreview(IFormFile pdfFile)
        {
            var pdfCheck = FileSecurityHelper.ValidatePdf(pdfFile, 5 * 1024 * 1024);
            if (!pdfCheck.IsValid)
            {
                return Json(new { success = false, message = pdfCheck.ErrorMessage });
            }

            int userId = GetCurrentUserId();
            var baseUploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config, _env.ContentRootPath);
            var tmpDir = Path.Combine(baseUploadsFolder, "uploads", "cvs", "tmp");
            if (!Directory.Exists(tmpDir)) Directory.CreateDirectory(tmpDir);

            string draftToken = Guid.NewGuid().ToString("N");
            string tmpFilePath = Path.Combine(tmpDir, $"pf_{userId}_{draftToken}.pdf");

            try
            {
                using (var fs = new FileStream(tmpFilePath, FileMode.Create))
                {
                    await pdfFile.CopyToAsync(fs);
                }

                // 1. Trích xuất văn bản thô từ PDF (PyMuPDF 2 cột adaptive)
                string rawText;
                int wordCount;
                bool isScanned;
                using (var readStream = new FileStream(tmpFilePath, FileMode.Open, FileAccess.Read))
                {
                    var extractRes = await _cvParsingService.ExtractRawTextFromPdfAsync(readStream, pdfFile.FileName);
                    if (!extractRes.Success)
                    {
                        TryDeleteFileSilent(tmpFilePath);
                        return Json(new { success = false, message = extractRes.ErrorMessage ?? "Không thể trích xuất nội dung file PDF." });
                    }
                    rawText = extractRes.RawText ?? string.Empty;
                    wordCount = extractRes.WordCount;
                    isScanned = extractRes.IsScannedOrEmpty;
                }

                if (isScanned || wordCount < 25)
                {
                    TryDeleteFileSilent(tmpFilePath);
                    return Json(new
                    {
                        success = false,
                        message = "Tệp PDF có quá ít chữ (< 25 từ) hoặc là ảnh scan chưa qua OCR. Vui lòng chọn tệp CV PDF có lớp văn bản."
                    });
                }

                // 2. Dùng CvParsingService (AI Hybrid Ollama -> Groq/Gemini) bóc tách có cấu trúc
                ParsedCvDto parsed;
                string parseSource;
                try
                {
                    parsed = await _cvParsingService.ParseRawTextToStructuredCvAsync(rawText);
                    parseSource = string.IsNullOrWhiteSpace(parsed.AiProvider) ? "AI Parser" : parsed.AiProvider;
                }
                catch (Exception aiEx)
                {
                    _logger?.LogWarning(aiEx, "ParsePortfolioPdfPreview fallback heuristic cho User {UserId}", userId);
                    parsed = new ParsedCvDto
                    {
                        General = new ParsedCvGeneralDto
                        {
                            Summary = ResumeDataExtractor.SanitizePiiText(rawText.Length > 450 ? rawText.Substring(0, 450) : rawText)
                        },
                        RawTextWordCount = wordCount,
                        AiProvider = "Heuristic Fallback"
                    };
                    parseSource = "Heuristic Fallback";
                }

                // 3. Kiểm định đây có đúng là nội dung CV hay không (chặn hóa đơn/tài liệu rác)
                bool hasStructuredParts =
                    (parsed.Skills?.Any() == true) ||
                    (parsed.Experiences?.Any() == true) ||
                    (parsed.Projects?.Any() == true) ||
                    (parsed.Educations?.Any() == true);

                int cvKeywordHits = System.Text.RegularExpressions.Regex.Matches(
                    rawText,
                    @"(?i)\b(experience|education|skills|projects?|summary|objective|certifications?|kinh nghiệm|học vấn|kỹ năng|dự án|mục tiêu|chứng chỉ)\b"
                ).Count;

                if (!hasStructuredParts && cvKeywordHits < 2)
                {
                    TryDeleteFileSilent(tmpFilePath);
                    return Json(new
                    {
                        success = false,
                        message = "Tệp PDF này không có cấu trúc nội dung giống CV (thiếu Kỹ năng, Kinh nghiệm, Dự án hoặc Học vấn). Vui lòng kiểm tra lại tệp tải lên."
                    });
                }

                string cleanText = ResumeDataExtractor.SanitizePiiText(rawText);
                string defaultTitle = Path.GetFileNameWithoutExtension(pdfFile.FileName);
                var skillNames = (parsed.Skills ?? new List<ParsedCvSkillDto>())
                    .Select(s => s.Name?.Trim())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(25)
                    .ToList();

                // Lưu bản nháp tạm vào IMemoryCache (20 phút) phục vụ bước xác nhận
                var draftPayload = new PortfolioPdfDraftCacheItem
                {
                    UserId = userId,
                    OriginalFileName = pdfFile.FileName,
                    TempFilePath = tmpFilePath,
                    CleanText = cleanText,
                    WordCount = wordCount,
                    ParsedCv = parsed
                };
                _cache?.Set($"portfolio_pdf_draft_{userId}_{draftToken}", draftPayload, TimeSpan.FromMinutes(20));

                return Json(new
                {
                    success = true,
                    draftToken,
                    parseSource,
                    wordCount,
                    title = defaultTitle,
                    jobTitle = parsed.General?.JobTitle ?? string.Empty,
                    summary = parsed.General?.Summary ?? string.Empty,
                    skills = skillNames,
                    experienceCount = parsed.Experiences?.Count ?? 0,
                    projectCount = parsed.Projects?.Count ?? 0,
                    educationCount = parsed.Educations?.Count ?? 0,
                    certificationCount = parsed.Certifications?.Count ?? 0,
                    experiencesPreview = (parsed.Experiences ?? new List<ParsedCvExperienceDto>())
                        .Take(3)
                        .Select(e => $"{e.Role} - {e.Company} ({e.Time})".Trim(' ', '-'))
                        .ToList(),
                    projectsPreview = (parsed.Projects ?? new List<ParsedCvProjectDto>())
                        .Take(3)
                        .Select(p => $"{p.Name} ({p.Role})".Trim(' ', '(', ')'))
                        .ToList()
                });
            }
            catch (Exception ex)
            {
                TryDeleteFileSilent(tmpFilePath);
                _logger?.LogError(ex, "Lỗi ParsePortfolioPdfPreview cho User {UserId}", userId);
                return Json(new { success = false, message = "Không thể phân tích tệp PDF lúc này. Vui lòng thử lại." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmPrimaryPortfolioPdf([FromBody] ConfirmPrimaryPortfolioPdfRequest req)
        {
            if (req == null || string.IsNullOrWhiteSpace(req.DraftToken) || !System.Text.RegularExpressions.Regex.IsMatch(req.DraftToken.Trim(), @"^[a-f0-9]{32}$"))
            {
                return Json(new { success = false, message = "Phiên xem trước CV không hợp lệ hoặc đã hết hạn. Vui lòng tải lại tệp PDF." });
            }

            int userId = GetCurrentUserId();
            string cacheKey = $"portfolio_pdf_draft_{userId}_{req.DraftToken.Trim()}";
            if (_cache == null || !_cache.TryGetValue(cacheKey, out PortfolioPdfDraftCacheItem? draft) || draft == null || !System.IO.File.Exists(draft.TempFilePath))
            {
                return Json(new { success = false, message = "Dữ liệu xem trước đã hết hạn. Vui lòng tải lại tệp PDF." });
            }

            // CV PDF tải lên làm Portfolio chính được phép lưu & công khai độc lập, không bị chặn bởi giới hạn 4 CV ở tab Quản lý CV
            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return Json(new { success = false, message = "Không tìm thấy tài khoản người dùng." });
            }

            var baseUploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config, _env.ContentRootPath);
            var finalDir = Path.Combine(baseUploadsFolder, "uploads", "cvs");
            if (!Directory.Exists(finalDir)) Directory.CreateDirectory(finalDir);

            string uniqueFileName = Guid.NewGuid().ToString("N") + ".pdf";
            string finalPath = Path.Combine(finalDir, uniqueFileName);
            System.IO.File.Move(draft.TempFilePath, finalPath, overwrite: true);
            _cache.Remove(cacheKey);

            // Hợp nhất thông tin người dùng vừa rà soát trong Modal Xem trước
            var parsed = draft.ParsedCv ?? new ParsedCvDto();
            string finalTitle = !string.IsNullOrWhiteSpace(req.Title)
                ? req.Title.Trim()
                : Path.GetFileNameWithoutExtension(draft.OriginalFileName);
            string finalJobTitle = !string.IsNullOrWhiteSpace(req.JobTitle)
                ? req.JobTitle.Trim()
                : (parsed.General?.JobTitle ?? string.Empty);
            string finalSummary = !string.IsNullOrWhiteSpace(req.Summary)
                ? req.Summary.Trim()
                : (parsed.General?.Summary ?? string.Empty);

            var editedSkills = !string.IsNullOrWhiteSpace(req.SkillsText)
                ? req.SkillsText.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length >= 2)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(s => new { name = s, level = "" })
                    .ToList()
                : (parsed.Skills ?? new List<ParsedCvSkillDto>())
                    .Where(s => !string.IsNullOrWhiteSpace(s.Name))
                    .Select(s => new { name = s.Name.Trim(), level = s.Level ?? "" })
                    .ToList();

            // Đóng gói JsonContent tương thích đồng thời cả AI Job Matching (is_pdf_upload/clean_text) lẫn trang Portfolio (/p/{slug})
            var structuredJson = new
            {
                is_pdf_upload = true,
                clean_text = draft.CleanText,
                word_count = draft.WordCount,
                original_file_name = draft.OriginalFileName,
                general = new
                {
                    fullName = !string.IsNullOrWhiteSpace(parsed.General?.FullName) ? parsed.General.FullName : (user.FullName ?? ""),
                    jobTitle = finalJobTitle,
                    summary = finalSummary,
                    website = parsed.General?.Website ?? ""
                },
                skills = editedSkills,
                sections = new object[]
                {
                    new { id = "skills", isVisible = true, items = editedSkills },
                    new
                    {
                        id = "experience",
                        isVisible = true,
                        items = (parsed.Experiences ?? new List<ParsedCvExperienceDto>()).Select(e => new
                        {
                            company = e.Company,
                            role = e.Role,
                            time = e.Time,
                            description = e.Desc
                        }).ToList()
                    },
                    new
                    {
                        id = "project",
                        isVisible = true,
                        items = (parsed.Projects ?? new List<ParsedCvProjectDto>()).Select(p => new
                        {
                            name = p.Name,
                            role = p.Role,
                            time = p.Time,
                            description = p.Desc
                        }).ToList()
                    },
                    new
                    {
                        id = "education",
                        isVisible = true,
                        items = (parsed.Educations ?? new List<ParsedCvEducationDto>()).Select(ed => new
                        {
                            school = ed.School,
                            major = ed.Major,
                            time = ed.Year
                        }).ToList()
                    }
                }
            };

            var resume = new Resume
            {
                UserID = userId,
                Title = finalTitle.Length > 150 ? finalTitle.Substring(0, 150) : finalTitle,
                JobTitle = finalJobTitle.Length > 150 ? finalJobTitle.Substring(0, 150) : finalJobTitle,
                Summary = finalSummary,
                EditorType = "pdf",
                IsDraft = false,
                IsPublic = true,
                FileUploadUrl = "/uploads/cvs/" + uniqueFileName,
                JsonContent = JsonSerializer.Serialize(structuredJson),
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                FullName = user.FullName,
                Email = user.Email,
                Phone = user.Phone
            };

            _context.Resumes.Add(resume);
            await _context.SaveChangesAsync();

            resume.Slug = await _shareAccess.GenerateUniqueSlugAsync(finalTitle, resume.ResumeID);
            user.PrimaryPortfolioResumeId = resume.ResumeID;
            await _context.SaveChangesAsync();

            return Json(new
            {
                success = true,
                resumeId = resume.ResumeID,
                resumeTitle = resume.Title,
                slug = resume.Slug,
                portfolioUrl = $"/p/{resume.Slug}"
            });
        }

        private static void TryDeleteFileSilent(string path)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(path) && System.IO.File.Exists(path))
                {
                    System.IO.File.Delete(path);
                }
            }
            catch { }
        }

        /// <summary>
        /// Xem trước nội bộ theo ID: Chỉ chủ sở hữu hoặc Admin được phép (Chống dò quét ID tuần tự).
        /// Khách vãng lai bắt buộc truy cập qua /cv/p/{slug} hoặc /p/{slug}.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Preview(int id)
        {
            var resume = await _context.Resumes
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.ResumeID == id);
            int currentUserId = GetCurrentUserId();
            if (resume == null || (resume.UserID != currentUserId && !User.IsInRole("Admin")))
            {
                return RenderPublicCvNotFound();
            }

            var owner = await _context.Users.FirstOrDefaultAsync(u => u.UserID == resume.UserID);
            ViewBag.IsOwnerPro = owner?.IsPro ?? false;
            ViewBag.IsOpenToWork = owner?.IsOpenToWork ?? false;
            ViewBag.ResumeId = resume.ResumeID;
            ViewBag.IsOwner = true;

            const string previewRobots = "noindex, nofollow, noarchive";
            ViewData["RobotsMeta"] = previewRobots;
            _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, previewRobots, noStore: true);

            if (CanvasTemplateService.IsCanvasResume(resume))
            {
                var canvasPayload = await CanvasTemplateService.BuildCanvasRenderPayloadAsync(_context, resume);
                ViewBag.TemplateDtoJson = canvasPayload.TemplateDtoJson;
                ViewBag.PagesJsonRaw = canvasPayload.PagesJsonRaw;
                ViewBag.GeneralJsonRaw = canvasPayload.GeneralJsonRaw;
                ViewBag.SectionsJsonRaw = canvasPayload.SectionsJsonRaw;
                ViewBag.MetadataJsonRaw = canvasPayload.MetadataJsonRaw;
                ViewBag.ThemeJsonRaw = canvasPayload.ThemeJsonRaw;
                ViewBag.BackUrl = Url.Action("MyResumes", "Resume");
                ViewBag.BackLabel = "Hồ sơ của tôi";
                return View("PublicViewerCanvas", resume);
            }

            return View("PublicViewerCVVue", resume);
        }

        // Trang render A4 thuần sạch phục vụ Playwright xuất PDF Vector chuẩn tiếng Việt
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> PrintRender(int id, [FromQuery] string? token = null)
        {
            if (string.IsNullOrWhiteSpace(token) || _cache == null ||
                !_cache.TryGetValue($"print_render_token:{token}", out (int ResumeId, int UserId, int[]? SelectedPages) tokenData) ||
                tokenData.ResumeId != id)
            {
                return Unauthorized("Phiên in PDF không hợp lệ hoặc đã hết hạn.");
            }

            var resume = await _context.Resumes
                .AsNoTracking()
                .Include(r => r.CanvasDocument)
                .FirstOrDefaultAsync(r => r.ResumeID == id);
            if (resume == null) return NotFound();

            var canvasPayload = await CanvasTemplateService.BuildCanvasRenderPayloadAsync(_context, resume);

            ViewBag.PrintToken = token;
            ViewBag.SelectedPagesJson = Newtonsoft.Json.JsonConvert.SerializeObject(tokenData.SelectedPages ?? Array.Empty<int>());
            ViewBag.TemplateDtoJson = canvasPayload.TemplateDtoJson;
            ViewBag.PagesJsonRaw = canvasPayload.PagesJsonRaw;
            ViewBag.GeneralJsonRaw = canvasPayload.GeneralJsonRaw;
            ViewBag.SectionsJsonRaw = canvasPayload.SectionsJsonRaw;
            ViewBag.MetadataJsonRaw = canvasPayload.MetadataJsonRaw;
            ViewBag.ThemeJsonRaw = canvasPayload.ThemeJsonRaw;

            return View(resume);
        }

        // ==========================================
        // ANALYTICS LƯỢT XEM CV (PRIVACY-BY-DESIGN)
        // ==========================================

        [HttpGet("/Resume/Analytics/{id:int?}")]
        public async Task<IActionResult> Analytics(int? id = null)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                return RedirectToAction("Login", "Account");
            }

            if (id.HasValue && id.Value > 0)
            {
                bool ownsResume = await _context.Resumes.AsNoTracking()
                    .AnyAsync(r => r.ResumeID == id.Value && r.UserID == userId);
                if (!ownsResume)
                {
                    return NotFound();
                }
            }

            var initialData = await _viewAnalytics.GetOwnerAnalyticsAsync(userId, id, 30);
            return View("Analytics", initialData);
        }

        [HttpGet("/Resume/GetAnalyticsData")]
        public async Task<IActionResult> GetAnalyticsData(int? resumeId = null, int days = 30)
        {
            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập để xem thống kê." });
            }

            if (resumeId.HasValue && resumeId.Value > 0)
            {
                bool ownsResume = await _context.Resumes.AsNoTracking()
                    .AnyAsync(r => r.ResumeID == resumeId.Value && r.UserID == userId);
                if (!ownsResume)
                {
                    return NotFound(new { success = false, message = "Không tìm thấy CV hoặc bạn không có quyền xem thống kê." });
                }
            }

            var data = await _viewAnalytics.GetOwnerAnalyticsAsync(userId, resumeId, days);
            return Json(data);
        }

        [HttpPost("/Resume/UpdateAnalyticsPrivacy")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateAnalyticsPrivacy([FromBody] UpdateAnalyticsPrivacyRequest model)
        {
            if (model == null || model.ResumeId <= 0)
            {
                return BadRequest(new { success = false, message = "Yêu cầu không hợp lệ." });
            }

            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            var result = await _viewAnalytics.UpdatePrivacyPreferencesAsync(
                userId,
                model.ResumeId,
                model.AllowViewAnalytics,
                model.AllowRegionAggregation);

            if (!result.Success)
            {
                return NotFound(new { success = false, message = result.Message });
            }

            return Json(new
            {
                success = true,
                message = result.Message,
                allowViewAnalytics = result.AllowViewAnalytics,
                allowRegionAggregation = result.AllowRegionAggregation
            });
        }

        [HttpPost("/Resume/ClearAnalytics")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClearAnalytics([FromBody] ClearAnalyticsRequest model)
        {
            if (model == null || model.ResumeId <= 0)
            {
                return BadRequest(new { success = false, message = "Yêu cầu không hợp lệ." });
            }

            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            var result = await _viewAnalytics.ClearResumeAnalyticsAsync(userId, model.ResumeId);
            if (!result.Success)
            {
                return NotFound(new { success = false, message = result.Message });
            }

            return Json(new { success = true, message = result.Message });
        }
    }

    public class TogglePublicRequest
    {
        public int ResumeId { get; set; }
        public bool IsPublic { get; set; }
    }

    public class SetPrimaryPortfolioRequest
    {
        public int ResumeId { get; set; }
    }

    public class ConfirmPrimaryPortfolioPdfRequest
    {
        public string DraftToken { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string? JobTitle { get; set; }
        public string? Summary { get; set; }
        public string? SkillsText { get; set; }
    }

    internal sealed class PortfolioPdfDraftCacheItem
    {
        public int UserId { get; set; }
        public string OriginalFileName { get; set; } = string.Empty;
        public string TempFilePath { get; set; } = string.Empty;
        public string CleanText { get; set; } = string.Empty;
        public int WordCount { get; set; }
        public ParsedCvDto? ParsedCv { get; set; }
    }

    public class UpdateShareSettingsRequest
    {
        public int ResumeId { get; set; }
        public bool IsPublic { get; set; }
        public string? CustomSlug { get; set; }
        public bool AllowSearchIndexing { get; set; }
        public string? PasscodeAction { get; set; } // "keep" | "set" | "remove"
        public string? Passcode { get; set; }
        public bool? AllowViewAnalytics { get; set; }
        public bool? AllowRegionAggregation { get; set; }
    }

    public class RevokeShareLinkRequest
    {
        public int ResumeId { get; set; }
        public string? Mode { get; set; } // "rotate" | "private"
    }

    /// <summary>DTO nhận kết quả trích xuất và che PII từ AiMatchService</summary>
    public class PyExtractPdfResponse
    {
        public bool success { get; set; }
        public string? filename { get; set; }
        public string? clean_text { get; set; }
        public string? language { get; set; }
        public int word_count { get; set; }
        public List<float>? vector { get; set; }
    }
}