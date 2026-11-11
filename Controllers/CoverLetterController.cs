using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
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
        private readonly ILogger<CoverLetterController> _logger;

        public CoverLetterController(
            AppDbContext context,
            IOllamaService ollamaService,
            IAIService aiService,
            IResumeDataExtractor dataExtractor,
            ILogger<CoverLetterController> logger)
        {
            _context = context;
            _ollamaService = ollamaService;
            _aiService = aiService;
            _dataExtractor = dataExtractor;
            _logger = logger;
        }

        /// <summary>
        /// API sinh Cover Letter theo CV, JD và phong cách văn phong
        /// </summary>
        [HttpPost]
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
                string generatedContent = string.Empty;
                string engineUsed = "Ollama-Qwen2.5";

                bool isOllamaAvailable = await _ollamaService.IsAvailableAsync();
                if (isOllamaAvailable)
                {
                    try
                    {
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
                        _logger.LogWarning("[CoverLetter] Ollama sinh lỗi ({Message}), kích hoạt Fallback sang Cloud Gemini...", ex.Message);
                        isOllamaAvailable = false;
                    }
                }

                // Fallback sang Gemini nếu Ollama offline hoặc lỗi
                if (!isOllamaAvailable || string.IsNullOrWhiteSpace(generatedContent))
                {
                    engineUsed = "Gemini-Cloud";
                    string cloudPrompt = $@"Bạn là chuyên gia nhân sự. Hãy viết một bức Thư Xin Việc (Cover Letter) bằng TIẾNG VIỆT chuẩn mực, chuyên nghiệp.
HỌ TÊN ỨNG VIÊN: {candidateName ?? "Ứng viên"}
CÔNG TY: {companyName ?? "Quý Công ty"}
VỊ TRÍ: {targetJobTitle ?? "Vị trí ứng tuyển"}
PHONG CÁCH: {req.Tone}

=== HỒ SƠ ỨNG VIÊN (CV) ===
{resumeContext}

=== MÔ TẢ CÔNG VIỆC (JD) ===
{jobDescription}

YÊU CẦU BẮT BUỘC:
1. Chỉ dùng kinh nghiệm có thật trong CV, không bịa số liệu.
2. Cấu trúc 3 phần (Mở bài, Thân bài đối sánh kỹ năng với JD, Kết bài trang trọng).
3. Không trả về giải thích ngoài lề hoặc bọc trong markdown codeblock.";

                    generatedContent = await _aiService.GenerateContent(
                        prompt: cloudPrompt,
                        isPro: false,
                        systemInstruction: "Bạn là chuyên gia tư vấn viết thư xin việc hàng đầu. Hãy trả về trực tiếp nội dung thư tiếng Việt.",
                        temperature: 0.35);
                }

                // Loại bỏ bọc markdown ```markdown ... ``` nếu model vô tình sinh ra
                generatedContent = CleanMarkdownWrapper(generatedContent);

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
                    Message = $"Đã xảy ra lỗi trong quá trình tạo thư: {ex.Message}"
                });
            }
        }

        /// <summary>
        /// API lưu hoặc cập nhật Cover Letter vào CSDL
        /// </summary>
        [HttpPost]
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
                return StatusCode(500, new { success = false, message = $"Lỗi lưu dữ liệu: {ex.Message}" });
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
        /// Làm sạch các thẻ codeblock markdown nếu LLM vô tình bao quanh văn bản
        /// </summary>
        private static string CleanMarkdownWrapper(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string cleaned = text.Trim();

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

            return cleaned;
        }
    }
}
