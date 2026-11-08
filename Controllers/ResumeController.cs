using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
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

        public ResumeController(
            AppDbContext context,
            IConfiguration config,
            IWebHostEnvironment env,
            ICvParsingService cvParsingService)
        {
            _context = context;
            _config = config;
            _env = env;
            _cvParsingService = cvParsingService;
        }

        // 1. Hiển thị danh sách mẫu CV
        public async Task<IActionResult> Templates()
        {
            if (!_env.IsDevelopment()) return RedirectToAction("VueTemplates");

            var templates = await _context.Templates
                                .Where(t => t.IsActive == true)
                                .ToListAsync();
            return View(templates);
        }

        // 2. Hiển thị trình biên tập CV (Trang Create)
        [HttpGet]
        public async Task<IActionResult> Create(int id) // id là TemplateID (ví dụ: 39)
        {
            if (!_env.IsDevelopment()) return RedirectToAction("VueTemplates");

            // 1. Sử dụng hàm hỗ trợ để lấy ID người dùng
            int userId = GetCurrentUserId();

            // Nếu không lấy được ID (chưa đăng nhập hoặc session hết hạn)
            if (userId == 0) 
            {
                return RedirectToAction("Login", "Account");
            }

            // 1. Kiểm tra xem Mẫu CV (TemplateID) có tồn tại và quyền truy cập
            var template = await _context.Templates.FirstOrDefaultAsync(t => t.TemplateID == id);
            if (template == null)
            {
                return RedirectToAction("Templates");
            }

            // Kiểm tra quyền Pro
            var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
            bool isPro = user?.IsPro ?? false;
            ViewBag.IsPro = isPro;

            if (template.IsProOnly && !isPro)
            {
                TempData["ErrorMessage"] = "Mẫu CV này chỉ dành cho thành viên Pro. Hãy nâng cấp tài khoản để sử dụng!";
                return RedirectToAction("Templates");
            }

            // 2. TÌM BẢN NHÁP CŨ: Chỉ lấy những bản ghi truyền thống (Không phải CV Vue)
            var resume = await _context.Resumes
                .Include(r => r.Template)
                .Include(r => r.ResumeSections)
                .Where(r => r.UserID == userId && r.TemplateID == id && !r.Title.StartsWith("CV Vue: "))
                .OrderByDescending(r => r.UpdatedAt)
                .FirstOrDefaultAsync();

            // 3. NẾU CHƯA CÓ THÌ MỚI TẠO MỚI
            if (resume == null)
            {
                resume = new Resume
                {
                    UserID = userId,
                    TemplateID = id,
                    Title = "Bản nháp CV",
                    IsDraft = true,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };
                
                _context.Resumes.Add(resume);
                await _context.SaveChangesAsync();

                // Nạp lại để đảm bảo đối tượng Template đi kèm không bị null
                resume = await _context.Resumes
                    .Include(r => r.Template)
                    .Include(r => r.ResumeSections) // Bổ sung Include ResumeSections
                    .FirstOrDefaultAsync(r => r.ResumeID == resume.ResumeID);
            }

            // Lấy danh sách template metadata truyền qua view
            var templatesList = await _context.Templates.Where(t => t.IsActive).ToListAsync();
            ViewBag.TemplatesMetadata = templatesList.Select(t => new {
                id = t.TemplateID,
                name = t.Name,
                previewUrl = t.PreviewImageUrl,
                isPro = t.IsProOnly
            }).ToList();

            // 4. Gán ID vào ViewBag để dùng cho các script AutoSave
            ViewBag.ResumeId = resume.ResumeID; 

            // Trả về View cùng với Model là bản Resume (đầy đủ nội dung cũ nếu có)
            return View("Create", resume); 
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

            if (pdfFile.ContentType != "application/pdf")
            {
                TempData["ErrorMessage"] = "Chỉ chấp nhận file định dạng PDF.";
                return RedirectToAction("Profile", "Account", new { t = "cv" });
            }

            if (pdfFile.Length > 5 * 1024 * 1024) // Giới hạn 5MB
            {
                TempData["ErrorMessage"] = "Kích thước file PDF không được vượt quá 5MB.";
                return RedirectToAction("Profile", "Account", new { t = "cv" });
            }

            var baseUploadsFolder = _config["StorageSettings:UploadsFolder"] ?? Path.Combine(Directory.GetCurrentDirectory(), "..", "DoAnWeb_Uploads");
            var uploadsFolder = Path.Combine(baseUploadsFolder, "uploads", "cvs");
            if (!Directory.Exists(uploadsFolder)) Directory.CreateDirectory(uploadsFolder);

            var uniqueFileName = Guid.NewGuid().ToString() + "_" + Path.GetFileName(pdfFile.FileName);
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await pdfFile.CopyToAsync(fileStream);
            }

            int userId = GetCurrentUserId();
            var user = await _context.Users.FindAsync(userId);

            // Gửi PDF sang Python AI Service để trích xuất text (2 cột adaptive), che PII và sinh vector
            string extractedCleanText = "";
            string detectedLang = "unknown";
            int wordCount = 0;
            List<float>? embeddingVector = null;

            try
            {
                var pythonBaseUrl = _config["PythonAI:BaseUrl"] ?? "http://localhost:8000";
                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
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

            // Tạo bản ghi Resume đánh dấu là file upload
            var resume = new Resume
            {
                UserID = userId,
                Title = Path.GetFileNameWithoutExtension(pdfFile.FileName),
                IsDraft = false, // Là file hoàn chỉnh
                FileUploadUrl = "/uploads/cvs/" + uniqueFileName,
                JsonContent = System.Text.Json.JsonSerializer.Serialize(jsonPayload),
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                FullName = user?.FullName,
                Email = user?.Email,
                Phone = user?.Phone
            };

            _context.Resumes.Add(resume);
            await _context.SaveChangesAsync();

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

            TempData["SuccessMessage"] = "Đã tải lên CV PDF thành công và đồng bộ AI!";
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
                var baseUploadsFolder = _config["StorageSettings:UploadsFolder"] ?? Path.Combine(Directory.GetCurrentDirectory(), "..", "DoAnWeb_Uploads");
                var filePath = Path.Combine(baseUploadsFolder, resume.FileUploadUrl.TrimStart('/'));
                if (System.IO.File.Exists(filePath))
                {
                    System.IO.File.Delete(filePath);
                }
            }

            // 2. Xóa các đơn ứng tuyển liên quan (Tránh lỗi khóa ngoại)
            var applications = await _context.Applications.Where(a => a.ResumeID == id).ToListAsync();
            if (applications.Any())
            {
                _context.Applications.RemoveRange(applications);
            }

            // 3. EF Core sẽ tự động cascade xóa ResumeSections nếu cấu hình chuẩn,
            // nhưng để an toàn ta xóa thủ công luôn nếu có (chỉ cho CV builder)
            var sections = await _context.ResumeSections.Where(s => s.ResumeID == id).ToListAsync();
            if (sections.Any())
            {
                _context.ResumeSections.RemoveRange(sections);
            }

            _context.Resumes.Remove(resume);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã xóa CV thành công.";
            return RedirectToAction("Profile", "Account", new { t = "cv" });
        }

        // 3. PHƯƠNG THỨC POST: Lưu toàn bộ thông tin CV
        [HttpPost]
        public async Task<IActionResult> SaveResume([FromBody] ResumeViewModel model)
        {
            if (model == null) return Json(new { success = false, message = "Dữ color liệu không hợp lệ." });

            try {
                // Lấy UserID từ Claims người dùng đang đăng nhập
                var userIdClaim = User.FindFirst("UserID")?.Value;
                int userId = string.IsNullOrEmpty(userIdClaim) ? 1 : int.Parse(userIdClaim);

                // Kiểm tra phân quyền mẫu CV Pro/Free
                var targetTemplate = await _context.Templates.FindAsync(model.TemplateID);
                if (targetTemplate != null && targetTemplate.IsProOnly)
                {
                    var userObj = await _context.Users.FindAsync(userId);
                    bool isPro = userObj?.IsPro ?? false;
                    if (!isPro)
                    {
                        return Json(new { success = false, message = "Mẫu CV này chỉ dành cho thành viên Pro. Vui lòng nâng cấp tài khoản!" });
                    }
                }

                // A. Lưu vào bảng Resumes (Thông tin cá nhân chính)
                var resume = new Resume {
                    UserID = userId,
                    TemplateID = model.TemplateID,
                    Title = model.Title ?? "CV Mới",
                    FullName = model.FullName,
                    JobTitle = model.JobTitle,
                    Email = model.Email,
                    Phone = model.Phone,
                    Address = model.Address,
                    BirthDate = DateTime.TryParse(model.BirthDate, out var dt) ? dt : (DateTime?)null,
                    Summary = model.Summary,
                    AvatarUrl = model.AvatarUrl,
                    ThemeColor = model.ThemeColor,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                _context.Resumes.Add(resume);
                await _context.SaveChangesAsync(); // Lưu để lấy ResumeID

                // B. Lưu các Section chi tiết vào ResumeSections (Dạng JSON)
                await SaveSectionJson(resume.ResumeID, "FontFamily", model.FontFamily ?? "");
                await SaveSectionJson(resume.ResumeID, "BgColor", model.BgColor ?? "");
                await SaveSectionJson(resume.ResumeID, "TextAlign", model.TextAlign ?? "");
                await SaveSectionJson(resume.ResumeID, "VisibleSections", model.VisibleSections ?? new Dictionary<string, bool>());
                await SaveSectionJson(resume.ResumeID, "Experience", model.Experiences ?? new List<ExperienceItem>());
                await SaveSectionJson(resume.ResumeID, "Education", model.Educations ?? new List<EducationItem>());
                await SaveSectionJson(resume.ResumeID, "Skills", model.Skills ?? new List<SkillItem>());
                await SaveSectionJson(resume.ResumeID, "Languages", model.Languages ?? new List<LanguageItem>());
                await SaveSectionJson(resume.ResumeID, "OtherSkills", model.OtherSkills ?? new List<OtherSkillItem>());
                await SaveSectionJson(resume.ResumeID, "Awards", model.Awards ?? new List<AwardItem>());
                await SaveSectionJson(resume.ResumeID, "References", model.References ?? new List<ReferenceItem>());
                await SaveSectionJson(resume.ResumeID, "Certifications", model.Certifications ?? new List<CertificationItem>());
                await SaveSectionJson(resume.ResumeID, "Activities", model.Activities ?? new List<ActivityItem>());
                await SaveSectionJson(resume.ResumeID, "Hobbies", model.Hobbies ?? new List<HobbyItem>());
                await SaveSectionJson(resume.ResumeID, "Projects", model.Projects ?? new List<ProjectItem>());
                await SaveSectionJson(resume.ResumeID, "Website", model.Website ?? "");

                await _context.SaveChangesAsync();

                return Json(new { success = true, resumeId = resume.ResumeID, message = "Lưu CV thành công!" });
            }
            catch (Exception ex) 
            {
                Console.WriteLine("Lỗi SaveResume: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống, hãy liên hệ admin để giải quyết" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> AutoSave([FromBody] ResumeViewModel model)
        {
            try
            {
                // 1. Lấy UserID từ hàm helper (đảm bảo lấy từ Session/Cookie sạch)
                int userId = GetCurrentUserId();
                if (userId == 0) 
                {
                    return Json(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
                }

                // 2. Tìm CV: Phải khớp ResumeID VÀ phải thuộc về UserID đang đăng nhập
                var resume = await _context.Resumes
                    .FirstOrDefaultAsync(r => r.ResumeID == model.ResumeID && r.UserID == userId);

                // 3. Chốt chặn bảo mật: Nếu không tìm thấy (do sai ID hoặc sai chủ sở hữu)
                if (resume == null) 
                {
                    return Json(new { success = false, message = "Bạn không có quyền chỉnh sửa bản ghi này!" });
                }

                // 4. Cập nhật các thông tin cơ bản
                resume.FullName = model.FullName;
                resume.JobTitle = model.JobTitle;
                resume.Email = model.Email;
                resume.Phone = model.Phone;
                resume.Address = model.Address;
                resume.BirthDate = DateTime.TryParse(model.BirthDate, out var dt) ? dt : (DateTime?)null;
                resume.Summary = model.Summary;
                resume.AvatarUrl = model.AvatarUrl; // Lưu Base64 ảnh đại diện
                resume.ThemeColor = model.ThemeColor;
                
                // Chốt chặn bảo mật cho gói Pro/Free khi đổi mẫu
                if (model.TemplateID > 0 && resume.TemplateID != model.TemplateID)
                {
                    var targetTemplate = await _context.Templates.FindAsync(model.TemplateID);
                    if (targetTemplate != null)
                    {
                        var userObj = await _context.Users.FindAsync(userId);
                        bool isPro = userObj?.IsPro ?? false;
                        if (targetTemplate.IsProOnly && !isPro)
                        {
                            return Json(new { success = false, message = "Mẫu CV này chỉ dành cho thành viên Pro. Vui lòng nâng cấp tài khoản!" });
                        }
                        resume.TemplateID = model.TemplateID;
                    }
                }

                resume.UpdatedAt = DateTime.Now;
                resume.IsDraft = true; 

                // 5. Lưu các phần nội dung động (JSON) qua hàm bổ trợ
                // Lưu ý: Đảm bảo model.Experiences, model.Educations... không bị null để tránh lỗi Serialize
                await SaveSectionJson(resume.ResumeID, "FontFamily", model.FontFamily ?? "");
                await SaveSectionJson(resume.ResumeID, "BgColor", model.BgColor ?? "");
                await SaveSectionJson(resume.ResumeID, "TextAlign", model.TextAlign ?? "");
                await SaveSectionJson(resume.ResumeID, "VisibleSections", model.VisibleSections ?? new Dictionary<string, bool>());
                await SaveSectionJson(resume.ResumeID, "Experience", model.Experiences ?? new List<ExperienceItem>());
                await SaveSectionJson(resume.ResumeID, "Education", model.Educations ?? new List<EducationItem>());
                await SaveSectionJson(resume.ResumeID, "Skills", model.Skills ?? new List<SkillItem>());
                await SaveSectionJson(resume.ResumeID, "Languages", model.Languages ?? new List<LanguageItem>());
                await SaveSectionJson(resume.ResumeID, "OtherSkills", model.OtherSkills ?? new List<OtherSkillItem>());
                await SaveSectionJson(resume.ResumeID, "Awards", model.Awards ?? new List<AwardItem>());
                await SaveSectionJson(resume.ResumeID, "References", model.References ?? new List<ReferenceItem>());
                await SaveSectionJson(resume.ResumeID, "Certifications", model.Certifications ?? new List<CertificationItem>());
                await SaveSectionJson(resume.ResumeID, "Activities", model.Activities ?? new List<ActivityItem>());
                await SaveSectionJson(resume.ResumeID, "Hobbies", model.Hobbies ?? new List<HobbyItem>());
                await SaveSectionJson(resume.ResumeID, "Projects", model.Projects ?? new List<ProjectItem>());
                await SaveSectionJson(resume.ResumeID, "Website", model.Website ?? "");

                // Xóa cache vector cũ của CV này do nội dung đã thay đổi
                var oldCache = await _context.CVEmbeddings.Where(e => e.ResumeID == resume.ResumeID).ToListAsync();
                if (oldCache.Any())
                {
                    _context.CVEmbeddings.RemoveRange(oldCache);
                }

                // 6. Thực thi lưu vào Database
                await _context.SaveChangesAsync();

                return Json(new { 
                    success = true, 
                    lastSaved = DateTime.Now.ToString("HH:mm:ss"),
                    message = "Đã tự động lưu nháp." 
                });
            }
            catch (Exception ex) 
            {
                Console.WriteLine("Lỗi AutoSave: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống, hãy liên hệ admin để giải quyết" });
            }
        }

        // Hàm bổ trợ xử lý JSON cho gọn code
        private async Task SaveSectionJson(int resumeId, string type, object data)
        {
            var section = await _context.ResumeSections
                .FirstOrDefaultAsync(s => s.ResumeID == resumeId && s.SectionType == type);

            string json = System.Text.Json.JsonSerializer.Serialize(data);

            if (section == null) {
                _context.ResumeSections.Add(new ResumeSection { 
                    ResumeID = resumeId, SectionType = type, ContentJSON = json 
                });
            } else {
                section.ContentJSON = json;
            }
        }

        [HttpPost]
        public async Task<IActionResult> LogExport(int resumeId)
        {
            try
            {
                int userId = GetCurrentUserId();
                // Ghi lại lịch sử xuất file
                var exportLog = new ResumeExport
                {
                    ResumeID = resumeId,
                    ExportDate = DateTime.Now,
                    FileUrl = "Local Download" // Bạn có thể lưu tên file hoặc link nếu có
                };

                _context.ResumeExports.Add(exportLog);
                // 2. CẬP NHẬT TRẠNG THÁI CV: Đã xuất PDF -> Không còn là bản nháp
                var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == resumeId && r.UserID == userId);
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

        // 5. Hiển thị trang "CV của tôi"
        [HttpGet]
        public async Task<IActionResult> MyResumes(int page = 1)
        {
            int userId = GetCurrentUserId();
            if (userId == 0) 
            {
                return RedirectToAction("Login", "Account");
            }

            int pageSize = 8; // 8 CV trên một trang (2 hàng x 4 cột)
            var query = _context.Resumes
                .Include(r => r.Template) 
                .Where(r => r.UserID == userId);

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

            // Lấy thêm danh sách VueTemplates để map thumbnail cho CV Vue
            ViewBag.VueTemplates = await _context.VueTemplates.Where(t => t.IsActive).ToListAsync();

            return View(myResumes);
        }

        // 6. Đổi tên CV
        [HttpPost]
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

        // 2. Chức năng xóa bản nháp CV
        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            int userId = GetCurrentUserId();
            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id && r.UserID == userId);
            if (resume == null)
            {
                return Json(new { success = false, message = "Bản CV không tồn tại, đã bị xóa, hoặc bạn không có quyền truy cập." });
            }

            try
            {
                // Khi xóa Resume, nhờ vào CASCADE trong SQL, các bảng con như ResumeSections, ResumeSkills cũng sẽ mất theo
                _context.Resumes.Remove(resume);
                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi Delete CV: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống, hãy liên hệ admin để giải quyết" });
            }
        }

        // Chức năng xóa tất cả CV của người dùng hiện tại
        [HttpPost]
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

                if (myResumes.Any())
                {
                    // Xóa file vật lý của các CV tải lên nếu có
                    foreach (var resume in myResumes)
                    {
                        if (!string.IsNullOrEmpty(resume.FileUploadUrl))
                        {
                            var baseUploadsFolder = _config["StorageSettings:UploadsFolder"] ?? Path.Combine(Directory.GetCurrentDirectory(), "..", "DoAnWeb_Uploads");
                            var filePath = Path.Combine(baseUploadsFolder, resume.FileUploadUrl.TrimStart('/'));
                            if (System.IO.File.Exists(filePath))
                            {
                                System.IO.File.Delete(filePath);
                            }
                        }
                    }

                    _context.Resumes.RemoveRange(myResumes);
                    await _context.SaveChangesAsync();
                }

                return Json(new { success = true, message = "Đã xóa tất cả CV thành công." });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi DeleteAll CV: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống, hãy liên hệ admin để giải quyết" });
            }
        }
        // 7. Hiển thị trang Builder (Vue SPA)
        [HttpGet]
        public IActionResult Builder(int id)
        {
            // Trả ID của CV để Vue có thể móc vào API GET /api/cvbuilder/data/{id}
            ViewBag.ResumeId = id;
            return View();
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
        public async Task<IActionResult> ParseCvPdf(IFormFile cvPdf)
        {
            if (cvPdf == null || cvPdf.Length == 0)
            {
                return Json(new { success = false, message = "Vui lòng chọn file PDF CV để tải lên." });
            }

            if (!cvPdf.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) && cvPdf.ContentType != "application/pdf")
            {
                return Json(new { success = false, message = "Chỉ chấp nhận file tài liệu định dạng PDF." });
            }

            if (cvPdf.Length > 5 * 1024 * 1024)
            {
                return Json(new { success = false, message = "Kích thước file PDF không được vượt quá 5MB." });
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
                return Json(new { success = false, message = "Có lỗi xảy ra trong quá trình phân tích CV: " + ex.Message });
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
                return Json(new { success = false, message = "Không thể tạo bản ghi CV: " + ex.Message });
            }
        }

        // ==========================================
        // TÍNH NĂNG CV CÔNG KHAI
        // ==========================================
        [HttpGet("/cv/p/{slug}")]
        [AllowAnonymous]
        public async Task<IActionResult> Public(string slug)
        {
            if (string.IsNullOrEmpty(slug)) return Content("Lỗi: URL không hợp lệ.", "text/plain; charset=utf-8");

            var resume = await _context.Resumes
                .FirstOrDefaultAsync(r => r.Slug == slug && r.IsPublic == true);

            if (resume == null) return Content("Lỗi: CV không tồn tại hoặc chủ sở hữu đã tắt tính năng chia sẻ cộng đồng.", "text/plain; charset=utf-8");

            // Tăng lượt xem nếu không phải chủ sở hữu tự xem CV của chính mình
            int currentUserId = GetCurrentUserId();
            if (resume.UserID != currentUserId)
            {
                resume.ViewCount += 1;
                await _context.SaveChangesAsync();
            }

            // Kiểm tra trạng thái Pro của chủ sở hữu CV (để hiển thị watermark cho Free)
            var owner = await _context.Users.FirstOrDefaultAsync(u => u.UserID == resume.UserID);
            ViewBag.IsOwnerPro = owner?.IsPro ?? false;
            ViewBag.IsOpenToWork = owner?.IsOpenToWork ?? false;

            ViewBag.ResumeId = resume.ResumeID;
            return View("PublicViewerCVVue", resume);
        }

        [HttpPost]
        public async Task<IActionResult> TogglePublic([FromBody] TogglePublicRequest model)
        {
            int userId = GetCurrentUserId();
            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == model.ResumeId && r.UserID == userId);
            if (resume == null) return Json(new { success = false, message = "Không tìm thấy CV." });

            resume.IsPublic = model.IsPublic;

            // Generate slug if making public and doesn't exist
            if (resume.IsPublic && string.IsNullOrEmpty(resume.Slug))
            {
                string baseStr = !string.IsNullOrEmpty(resume.FullName) ? resume.FullName : (!string.IsNullOrEmpty(resume.Title) ? resume.Title : "cv");
                string slug = GenerateSlug(baseStr) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                resume.Slug = slug;
            }

            // --- BỔ SUNG: Giới hạn tối đa 4 CV công khai ---
            if (model.IsPublic)
            {
                int publicCount = await _context.Resumes.CountAsync(r => r.UserID == userId && r.IsPublic);
                if (publicCount >= 4)
                {
                    return Json(new { success = false, message = "Bạn chỉ có thể công khai tối đa 4 CV trên hồ sơ cá nhân." });
                }
            }

            try
            {
                await _context.SaveChangesAsync();
                return Json(new { success = true, slug = resume.Slug });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi TogglePublic: " + ex.Message);
                return Json(new { success = false, message = "Lỗi hệ thống, hãy liên hệ admin để giải quyết" });
            }
        }

        private string GenerateSlug(string text)
        {
            if (string.IsNullOrEmpty(text)) return "cv";
            // Xóa dấu tiếng Việt
            string str = text.ToLower().Normalize(System.Text.NormalizationForm.FormD);
            str = new string(str.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
            // Chỉ giữ lại chữ cái, số và khoảng trắng
            str = System.Text.RegularExpressions.Regex.Replace(str, @"[^a-z0-9\s-]", "");
            str = System.Text.RegularExpressions.Regex.Replace(str, @"\s+", "-").Trim();
            return str;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Preview(int id)
        {
            var resume = await _context.Resumes.FindAsync(id);
            if (resume == null || (!resume.IsPublic && !User.IsInRole("Admin"))) 
                return NotFound("Hồ sơ không tồn tại hoặc đã bị tắt chia sẻ.");

            // Tăng lượt xem nếu không phải chủ sở hữu xem
            int currentUserId = GetCurrentUserId();
            if (resume.UserID != currentUserId)
            {
                resume.ViewCount += 1;
                await _context.SaveChangesAsync();
            }

            var owner = await _context.Users.FirstOrDefaultAsync(u => u.UserID == resume.UserID);
            ViewBag.IsOwnerPro = owner?.IsPro ?? false;
            ViewBag.IsOpenToWork = owner?.IsOpenToWork ?? false;
            ViewBag.ResumeId = resume.ResumeID;

            return View("PublicViewerCVVue", resume);
        }
    }

    public class TogglePublicRequest {
        public int ResumeId { get; set; }
        public bool IsPublic { get; set; }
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