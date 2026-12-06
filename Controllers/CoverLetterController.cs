using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Models.Dtos;
using DoAnCS.Services;

namespace DoAnCS.Controllers
{
    /// <summary>
    /// Controller xử lý sinh, lưu trữ và quản lý Thư xin việc (Cover Letter)
    /// Hỗ trợ cả Local AI (Ollama Qwen 2.5) và Fallback Cloud (Gemini)
    /// </summary>
    public class CoverLetterController : BaseController
    {
        private readonly AppDbContext _context;
        private readonly IOllamaService _ollamaService;
        private readonly IAIService _aiService;
        private readonly IResumeDataExtractor _dataExtractor;
        private readonly IAiQuotaService _aiQuotaService;
        private readonly ILogger<CoverLetterController> _logger;

        public CoverLetterController(
            AppDbContext context,
            IOllamaService ollamaService,
            IAIService aiService,
            IResumeDataExtractor dataExtractor,
            IAiQuotaService aiQuotaService,
            ILogger<CoverLetterController> logger)
        {
            _context = context;
            _ollamaService = ollamaService;
            _aiService = aiService;
            _dataExtractor = dataExtractor;
            _aiQuotaService = aiQuotaService;
            _logger = logger;
        }

        /// <summary>
        /// Giao diện soạn thảo và xem trước Cover Letter thông minh
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Index(int? resumeId, int? jobId)
        {
            if (CurrentUserId <= 0)
            {
                return RedirectToAction("Login", "Account", new { returnUrl = Url.Action("Index", "CoverLetter", new { resumeId, jobId }) });
            }

            // Lấy danh sách CV của ứng viên hiện tại
            var resumes = await _context.Resumes
                .Where(r => r.UserID == CurrentUserId)
                .OrderByDescending(r => r.UpdatedAt)
                .Select(r => new { r.ResumeID, r.Title, r.UpdatedAt })
                .ToListAsync();

            ViewBag.Resumes = resumes;
            ViewBag.SelectedResumeId = resumeId;

            // Nếu có resumeId hợp lệ, trích xuất thông tin để nạp sẵn lên UI
            if (resumeId.HasValue && resumeId.Value > 0)
            {
                var selectedResume = await _context.Resumes
                    .Include(r => r.ResumeSections)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.ResumeID == resumeId.Value && r.UserID == CurrentUserId);

                if (selectedResume != null)
                {
                    var profile = _dataExtractor.ExtractProfile(selectedResume);
                    string extractedJobTitle = !string.IsNullOrWhiteSpace(profile.Title)
                        ? profile.Title
                        : (!string.IsNullOrWhiteSpace(selectedResume.JobTitle) ? selectedResume.JobTitle : selectedResume.Title);

                    ViewBag.PreloadedResumeTitle = extractedJobTitle;
                    ViewBag.PreloadedResumeSkills = profile.Skills ?? new List<string>();
                    ViewBag.PreloadedResumeCandidateName = !string.IsNullOrWhiteSpace(selectedResume.FullName) ? selectedResume.FullName : (User.Identity?.Name ?? "Ứng viên");
                    ViewBag.PreloadedResumeSummary = profile.Summary;
                }
            }

            // Nếu có truyền jobId, nạp sẵn thông tin công việc công khai
            if (jobId.HasValue && jobId.Value > 0)
            {
                var job = await _context.Jobs
                    .Where(j => j.JobID == jobId.Value && j.Status == 1)
                    .Select(j => new
                    {
                        j.JobID,
                        j.Title,
                        CompanyName = j.Company != null ? j.Company.Name : "Doanh nghiệp",
                        j.Description,
                        j.Requirements
                    })
                    .FirstOrDefaultAsync();

                if (job != null)
                {
                    ViewBag.PreloadedJob = job;
                }
            }

            return View();
        }

        /// <summary>
        /// API sinh Cover Letter theo CV, JD và phong cách văn phong
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AiApiPolicy")]
        public async Task<IActionResult> Generate([FromBody] GenerateCoverLetterDto req)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new CoverLetterResponseDto
                {
                    Success = false,
                    Message = "Vui lòng đăng nhập để sử dụng tính năng sinh Thư xin việc bằng AI."
                });
            }

            // AI-02: Kiểm tra hạn mức sử dụng AI theo ngày trước khi gọi Ollama/Cloud
            var quota = await _aiQuotaService.CheckQuotaAsync(CurrentUserId, User);
            if (!quota.Allowed)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, new CoverLetterResponseDto
                {
                    Success = false,
                    Message = quota.Message ?? "Bạn đã đạt hạn mức sử dụng AI trong ngày."
                });
            }

            if (req == null)
            {
                return BadRequest(new CoverLetterResponseDto
                {
                    Success = false,
                    Message = "Dữ liệu yêu cầu không hợp lệ."
                });
            }

            try
            {
                // 1. Trích xuất ngữ cảnh ứng viên từ CV (Bảo mật, lược bỏ PII)
                string resumeContext = string.Empty;
                string? candidateName = null;

                // Lấy thông tin họ tên ứng viên
                var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == CurrentUserId);
                if (user != null)
                {
                    candidateName = user.FullName;
                }

                if (req.ResumeId.HasValue && req.ResumeId.Value > 0)
                {
                    var resume = await _context.Resumes
                        .Include(r => r.ResumeSections)
                        .AsNoTracking()
                        .FirstOrDefaultAsync(r => r.ResumeID == req.ResumeId.Value && r.UserID == CurrentUserId);

                    if (resume == null)
                    {
                        return BadRequest(new CoverLetterResponseDto
                        {
                            Success = false,
                            Message = "Hồ sơ CV không tồn tại hoặc bạn không có quyền truy cập."
                        });
                    }

                    var profile = _dataExtractor.ExtractProfile(resume);
                    var sb = new StringBuilder();
                    if (!string.IsNullOrWhiteSpace(profile.Title)) sb.AppendLine($"Chuyên môn: {profile.Title}");
                    if (!string.IsNullOrWhiteSpace(profile.Summary)) sb.AppendLine($"Tóm tắt: {profile.Summary}");
                    if (profile.Skills != null && profile.Skills.Any()) sb.AppendLine($"Kỹ năng chính: {string.Join(", ", profile.Skills)}");
                    if (!string.IsNullOrWhiteSpace(profile.ExperienceSummary)) sb.AppendLine($"Kinh nghiệm làm việc:\n{profile.ExperienceSummary}");
                    if (!string.IsNullOrWhiteSpace(profile.ProjectEvidenceText)) sb.AppendLine($"Dự án và thành tựu:\n{profile.ProjectEvidenceText}");
                    if (!string.IsNullOrWhiteSpace(profile.EducationSummary)) sb.AppendLine($"Học vấn: {profile.EducationSummary}");
                    resumeContext = sb.ToString();
                }
                else if (!string.IsNullOrWhiteSpace(req.RawResumeText))
                {
                    // [P1] Lọc khử PII (Email, Phone, CCCD, Địa chỉ...) cho CV tự nhập trước khi đưa vào ngữ cảnh
                    resumeContext = ResumeDataExtractor.SanitizePiiText(req.RawResumeText);
                }

                // Giới hạn độ dài an toàn cho ngữ cảnh CV (tối đa 3.000 ký tự)
                if (resumeContext.Length > 3000)
                {
                    resumeContext = resumeContext.Substring(0, 3000);
                }

                // 2. Trích xuất thông tin công việc (JD)
                string jobDescription = req.JobDescription ?? string.Empty;
                string? targetJobTitle = req.TargetJobTitle;
                string? companyName = req.CompanyName;

                if (req.JobId.HasValue && req.JobId.Value > 0)
                {
                    // [P1] Kiểm tra trạng thái tin tuyển dụng: chỉ cho phép lấy thông tin các tin đang công khai (Status == 1)
                    var job = await _context.Jobs
                        .Include(j => j.Company)
                        .AsNoTracking()
                        .FirstOrDefaultAsync(j => j.JobID == req.JobId.Value && j.Status == 1);

                    if (job == null)
                    {
                        return BadRequest(new CoverLetterResponseDto
                        {
                            Success = false,
                            Message = "Tin tuyển dụng không tồn tại hoặc hiện không ở trạng thái công khai."
                        });
                    }

                    targetJobTitle ??= job.Title;
                    companyName ??= job.Company?.Name;
                    if (string.IsNullOrWhiteSpace(jobDescription))
                    {
                        jobDescription = $"{job.Title}\n{job.Description}\n{job.Requirements}";
                    }
                }

                if (jobDescription.Length > 4000)
                {
                    jobDescription = jobDescription.Substring(0, 4000);
                }

                // 3. Tiến hành gọi AI Engine (Ưu tiên Ollama Local -> Fallback Cloud Gemini)
                // 3. Tiến hành gọi AI Engine (Ưu tiên tuyệt đối Ollama Local -> Fallback Cloud Gemini)
                string generatedContent = string.Empty;
                string engineUsed = "Ollama Local";
                string? ollamaError = null;

                bool isOllamaAvailable = await _ollamaService.IsAvailableAsync();
                if (isOllamaAvailable)
                {
                    try
                    {
                        var activeModel = await _ollamaService.GetActiveModelAsync();
                        engineUsed = $"Ollama Local ({activeModel ?? "Qwen2.5"})";
                        _logger.LogInformation("[CoverLetter] Đang sinh thư bằng mô hình Local: {Model}", engineUsed);

                        generatedContent = await _ollamaService.GenerateCoverLetterAsync(
                            resumeContext,
                            jobDescription,
                            req.Tone,
                            targetJobTitle,
                            companyName,
                            candidateName,
                            req.RecipientName);
                    }
                    catch (Exception ex)
                    {
                        ollamaError = ex.Message;
                        _logger.LogWarning("[CoverLetter] Ollama sinh lỗi ({Message}), kích hoạt Fallback sang Cloud Gemini...", ex.Message);
                        isOllamaAvailable = false;
                    }
                }
                else
                {
                    _logger.LogWarning("[CoverLetter] Dịch vụ Ollama Local (127.0.0.1:11434) chưa sẵn sàng, kích hoạt Cloud Fallback.");
                }

                // Fallback sang Groq Cloud (hoặc provider đang chọn trên Admin) nếu Ollama offline hoặc lỗi
                if (!isOllamaAvailable || string.IsNullOrWhiteSpace(generatedContent))
                {
                    engineUsed = "Groq Cloud";
                    string toneDesc = (req.Tone?.ToLower().Trim()) switch
                    {
                        "concise" => "PHONG CÁCH SIÊU NGẮN GỌN & SÚC TÍCH: Độ dài BẮT BUỘC chỉ từ 120 - 180 từ (khoảng 2 đoạn ngắn). Đi thẳng vào vấn đề, nêu 1-2 năng lực cốt lõi khớp với JD. Tuyệt đối không viết dài kín trang A4.",
                        "confident" => "PHONG CÁCH TỰ TIN & QUYẾT ĐOÁN: Độ dài khoảng 220 - 260 từ. Nhấn mạnh thành tựu số liệu và cam kết tạo ra kết quả cụ thể.",
                        "creative" => "PHONG CÁCH SÁNG TẠO & NHIỆT HUYẾT: Độ dài khoảng 220 - 270 từ. Thể hiện năng lượng đổi mới và am hiểu văn hóa doanh nghiệp.",
                        _ => "PHONG CÁCH CHUYÊN NGHIỆP: Độ dài tiêu chuẩn khoảng 230 - 280 từ (3 đoạn văn cân đối). Chuẩn mực, trang trọng và lịch thiệp."
                    };

                    string cloudPrompt = $@"Bạn là chuyên gia nhân sự. Hãy viết một bức Thư Xin Việc (Cover Letter) bằng TIẾNG VIỆT chuẩn mực, chuyên nghiệp.
HỌ TÊN ỨNG VIÊN: {candidateName ?? "Ứng viên"}
CÔNG TY: {companyName ?? "Quý Công ty"}
VỊ TRÍ: {targetJobTitle ?? "Vị trí ứng tuyển"}
YÊU CẦU PHONG CÁCH: {toneDesc}

=== HỒ SƠ ỨNG VIÊN (CV) ===
{resumeContext}

=== MÔ TẢ CÔNG VIỆC (JD) ===
{jobDescription}

YÊU CẦU BẮT BUỘC:
1. BẮT ĐẦU THẲNG TỪ LỜI CHÀO: Dòng đầu tiên BẮT BUỘC là lời chào, ví dụ: 'Kính gửi Ban Tuyển dụng {companyName ?? "Quý Công ty"},'.
2. TUYỆT ĐỐI KHÔNG sinh tiêu đề đầu thư như '**Thư Xin Việc**', 'Cover Letter', '# Thư Xin Việc'.
3. TUYỆT ĐỐI KHÔNG dùng ký tự phân cách như '---', '***', '___' và không bọc lời chào trong cặp dấu '**...**'.
4. CHỈ DÙNG kinh nghiệm có thật trong CV, không bịa đặt số liệu.
5. TUÂN THỦ NGHIÊM NGẶT độ dài theo phong cách (đặc biệt 'Ngắn gọn' chỉ 120-180 từ).
6. Trả về trực tiếp nội dung thư dạng văn bản sạch, không bọc trong markdown codeblock.";

                    var cloudRes = await _aiService.GenerateContentWithMetadataAsync(
                        prompt: cloudPrompt,
                        isPro: quota.IsPro,
                        systemInstruction: "Bạn là chuyên gia tư vấn viết thư xin việc hàng đầu. Hãy trả về trực tiếp nội dung bức thư tiếng Việt sạch sẽ, bắt đầu từ lời chào kính gửi.",
                        temperature: 0.35,
                        preferGroqFallback: true);

                    generatedContent = cloudRes.Content;
                    engineUsed = string.IsNullOrWhiteSpace(cloudRes.ProviderLabel) ? "Groq Cloud" : cloudRes.ProviderLabel;

                    // Kiểm tra nếu Cloud API trả về thông báo lỗi thay vì nội dung
                    if (cloudRes.IsError || string.IsNullOrWhiteSpace(generatedContent) ||
                        generatedContent.StartsWith("Lỗi API:") ||
                        generatedContent.StartsWith("Lỗi:") ||
                        generatedContent.StartsWith("Lỗi kết nối"))
                    {
                        string reason = !string.IsNullOrEmpty(ollamaError)
                            ? $"Ollama Local lỗi: {ollamaError}. Cloud AI: {generatedContent}"
                            : $"Dịch vụ AI phản hồi lỗi: {generatedContent}. Vui lòng kiểm tra lại dịch vụ Ollama Local hoặc cấu hình Groq API Key.";

                        return BadRequest(new CoverLetterResponseDto
                        {
                            Success = false,
                            Message = reason
                        });
                    }
                }

                // Loại bỏ bọc markdown ```markdown ... ``` nếu model vô tình sinh ra
                generatedContent = CleanMarkdownWrapper(generatedContent);

                // AI-02: Ghi nhận lượt dùng AI thành công vào AILogs
                int estTokens = (resumeContext.Length + (jobDescription?.Length ?? 0) + generatedContent.Length) / 4 + 120;
                await _aiQuotaService.RecordUsageAsync(
                    CurrentUserId,
                    "cover_letter",
                    $"CoverLetter ({req.Tone ?? "professional"}) | Job: {targetJobTitle ?? "Custom"}",
                    generatedContent,
                    estTokens,
                    engineUsed);

                return Ok(new CoverLetterResponseDto
                {
                    Success = true,
                    Message = "Đã sinh Thư xin việc thành công.",
                    GeneratedContent = generatedContent,
                    EngineUsed = engineUsed
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[CoverLetter] Lỗi không xử lý được khi sinh thư xin việc");
                return StatusCode(500, new CoverLetterResponseDto
                {
                    Success = false,
                    Message = AppRuntimeHelper.FormatClientError("Đã xảy ra lỗi trong quá trình tạo thư xin việc.", ex, "CoverLetter.Generate")
                });
            }
        }

        /// <summary>
        /// API lưu hoặc cập nhật Cover Letter vào CSDL
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] SaveCoverLetterDto req)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập để lưu Thư xin việc." });
            }

            if (!ModelState.IsValid)
            {
                var firstError = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage;
                return BadRequest(new { success = false, message = firstError ?? "Dữ liệu không hợp lệ." });
            }

            try
            {
                // [P1] Kiểm tra tính hợp lệ và quyền sở hữu đối với ResumeId
                if (req.ResumeId.HasValue && req.ResumeId.Value > 0)
                {
                    bool isOwnedResume = await _context.Resumes
                        .AnyAsync(r => r.ResumeID == req.ResumeId.Value && r.UserID == CurrentUserId);
                    if (!isOwnedResume)
                    {
                        return BadRequest(new { success = false, message = "Hồ sơ CV không tồn tại hoặc bạn không có quyền liên kết." });
                    }
                }

                // [P1] Kiểm tra trạng thái tin tuyển dụng đối với JobId: chỉ cho phép liên kết tin công khai (Status == 1)
                if (req.JobId.HasValue && req.JobId.Value > 0)
                {
                    bool isPublicJob = await _context.Jobs
                        .AnyAsync(j => j.JobID == req.JobId.Value && j.Status == 1);
                    if (!isPublicJob)
                    {
                        return BadRequest(new { success = false, message = "Tin tuyển dụng không tồn tại hoặc hiện không ở trạng thái công khai." });
                    }
                }

                CoverLetter? entity = null;

                if (req.Id.HasValue && req.Id.Value > 0)
                {
                    // Cập nhật thư xin việc hiện có
                    entity = await _context.CoverLetters.FirstOrDefaultAsync(c => c.Id == req.Id.Value && c.UserId == CurrentUserId);
                    if (entity == null)
                    {
                        return NotFound(new { success = false, message = "Không tìm thấy Thư xin việc cần sửa hoặc bạn không có quyền." });
                    }

                    entity.Title = req.Title.Trim();
                    entity.TargetJobTitle = req.TargetJobTitle?.Trim();
                    entity.CompanyName = req.CompanyName?.Trim();
                    entity.JobDescription = req.JobDescription?.Trim();
                    entity.Tone = req.Tone ?? "Professional";
                    entity.Content = req.Content.Trim();
                    entity.ResumeId = req.ResumeId;
                    entity.JobId = req.JobId;
                    entity.UpdatedAt = DateTime.Now;
                }
                else
                {
                    // Tạo mới thư xin việc
                    entity = new CoverLetter
                    {
                        UserId = CurrentUserId,
                        ResumeId = req.ResumeId,
                        JobId = req.JobId,
                        Title = req.Title.Trim(),
                        TargetJobTitle = req.TargetJobTitle?.Trim(),
                        CompanyName = req.CompanyName?.Trim(),
                        JobDescription = req.JobDescription?.Trim(),
                        Tone = req.Tone ?? "Professional",
                        Content = req.Content.Trim(),
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now
                    };
                    _context.CoverLetters.Add(entity);
                }

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    id = entity.Id,
                    message = "Đã lưu Thư xin việc vào hồ sơ thành công.",
                    updatedAt = entity.UpdatedAt
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[CoverLetter] Lỗi lưu thư xin việc");
                return StatusCode(500, new { success = false, message = AppRuntimeHelper.FormatClientError("Lỗi hệ thống khi lưu thư xin việc.", ex, "CoverLetter.Save") });
            }
        }

        /// <summary>
        /// API lấy chi tiết một Cover Letter theo ID
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Get(int id)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập." });
            }

            var letter = await _context.CoverLetters
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == CurrentUserId);

            if (letter == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy Thư xin việc." });
            }

            return Ok(new
            {
                success = true,
                data = letter
            });
        }

        /// <summary>
        /// Bí danh cho API lấy chi tiết Cover Letter theo ID (/CoverLetter/Detail)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Detail(int id)
        {
            return await Get(id);
        }

        /// <summary>
        /// API lấy danh sách Thư xin việc của ứng viên hiện tại
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> MyLetters()
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập." });
            }

            var list = await _context.CoverLetters
                .Where(c => c.UserId == CurrentUserId)
                .OrderByDescending(c => c.UpdatedAt)
                .Select(c => new CoverLetterSummaryDto
                {
                    Id = c.Id,
                    Title = c.Title,
                    TargetJobTitle = c.TargetJobTitle,
                    CompanyName = c.CompanyName,
                    Tone = c.Tone,
                    CreatedAt = c.CreatedAt,
                    UpdatedAt = c.UpdatedAt,
                    Snippet = c.Content.Length > 160 ? c.Content.Substring(0, 160) + "..." : c.Content
                })
                .ToListAsync();

            return Ok(new
            {
                success = true,
                data = list
            });
        }

        /// <summary>
        /// API xóa Cover Letter
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập." });
            }

            var letter = await _context.CoverLetters.FirstOrDefaultAsync(c => c.Id == id && c.UserId == CurrentUserId);
            if (letter == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy Thư xin việc hoặc bạn không có quyền xóa." });
            }

            _context.CoverLetters.Remove(letter);
            await _context.SaveChangesAsync();

            return Ok(new { success = true, message = "Đã xóa Thư xin việc thành công." });
        }

        /// <summary>
        /// API lấy thông tin tóm tắt của CV phục vụ đồng bộ dữ liệu lên giao diện Cover Letter
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetResumeInfo(int id)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập." });
            }

            var resume = await _context.Resumes
                .Include(r => r.ResumeSections)
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.ResumeID == id && r.UserID == CurrentUserId);

            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy CV." });
            }

            var profile = _dataExtractor.ExtractProfile(resume);

            // Ưu tiên chức danh từ profile, nếu rỗng thì lấy từ Resume.JobTitle hoặc Resume.Title
            string jobTitle = !string.IsNullOrWhiteSpace(profile.Title)
                ? profile.Title
                : (!string.IsNullOrWhiteSpace(resume.JobTitle) ? resume.JobTitle : resume.Title);

            // Lấy tên ứng viên
            string candidateName = !string.IsNullOrWhiteSpace(resume.FullName)
                ? resume.FullName
                : (User.Identity?.Name ?? "Ứng viên");

            // Tóm tắt ngữ cảnh AI sẽ đọc
            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(jobTitle)) sb.AppendLine($"• Chức danh/Chuyên môn: {jobTitle}");
            if (!string.IsNullOrWhiteSpace(profile.Summary)) sb.AppendLine($"• Mục tiêu: {profile.Summary}");
            if (profile.Skills != null && profile.Skills.Any()) sb.AppendLine($"• Kỹ năng: {string.Join(", ", profile.Skills)}");
            if (!string.IsNullOrWhiteSpace(profile.ExperienceSummary)) sb.AppendLine($"• Kinh nghiệm:\n{profile.ExperienceSummary}");
            if (!string.IsNullOrWhiteSpace(profile.EducationSummary)) sb.AppendLine($"• Học vấn: {profile.EducationSummary}");

            return Ok(new
            {
                success = true,
                resumeId = resume.ResumeID,
                title = resume.Title,
                candidateName = candidateName,
                jobTitle = jobTitle,
                summary = profile.Summary,
                skills = profile.Skills ?? new List<string>(),
                experienceSummary = profile.ExperienceSummary,
                aiContextPreview = sb.ToString()
            });
        }

        /// <summary>
        /// Làm sạch các thẻ codeblock, tiêu đề thừa (Thư Xin Việc, Cover Letter), đường kẻ ngang (---, ***) và ký tự markdown rác
        /// </summary>
        private static string CleanMarkdownWrapper(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string cleaned = text.Trim();

            // 1. Loại bỏ bọc codeblock ```markdown ... ```
            if (cleaned.StartsWith("```markdown", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(11).Trim();
            }
            else if (cleaned.StartsWith("```", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(3).Trim();
            }

            if (cleaned.EndsWith("```", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(0, cleaned.Length - 3).Trim();
            }

            // 2. Tách từng dòng để loại bỏ tiêu đề rác và đường kẻ ngang
            var lines = cleaned.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None).ToList();

            // Lọc các dòng tiêu đề rác ở đầu lá thư (ví dụ: **Thư Xin Việc (Cover Letter)**, # Cover Letter...)
            while (lines.Count > 0)
            {
                string firstLine = lines[0].Trim();
                if (string.IsNullOrWhiteSpace(firstLine))
                {
                    lines.RemoveAt(0);
                    continue;
                }

                // Nếu là dòng tiêu đề thừa hoặc gạch ngang phân cách
                if (Regex.IsMatch(firstLine, @"^(\*\*|#|\*)*\s*(Thư Xin Việc|Cover Letter|Thu Xin Viec).*", RegexOptions.IgnoreCase) ||
                    Regex.IsMatch(firstLine, @"^[-*_]{3,}$"))
                {
                    lines.RemoveAt(0);
                    continue;
                }

                break;
            }

            // Dọn dẹp các đường kẻ ngang rác ở thân bài
            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = lines[i].Trim();
                if (Regex.IsMatch(trimmed, @"^[-*_]{3,}$"))
                {
                    lines[i] = string.Empty;
                }
                else
                {
                    // Chuyển dạng **Lời chào, ...** thành văn bản bình thường không bị bọc thô
                    if (trimmed.StartsWith("**") && trimmed.EndsWith("**") && trimmed.Length >= 4)
                    {
                        lines[i] = trimmed.Substring(2, trimmed.Length - 4).Trim();
                    }
                }
            }

            string result = string.Join("\n", lines).Trim();
            // Gom nhiều dòng trống liên tiếp thành tối đa 2 dòng trống
            result = Regex.Replace(result, @"\n{3,}", "\n\n");

            return result;
        }
    }
}
