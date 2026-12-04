using DoAnCS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Controllers
{
    [Authorize]
    public class FileController : Controller
    {
        private readonly IConfiguration _config;
        private readonly Data.AppDbContext _context;

        public FileController(IConfiguration config, Data.AppDbContext context)
        {
            _config = config;
            _context = context;
        }

        [HttpGet("/uploads/cvs/{filename}")]
        [AllowAnonymous]
        public async Task<IActionResult> DownloadCv(string filename)
        {
            var baseUploadsFolder = _config["StorageSettings:UploadsFolder"] ?? Path.Combine(Directory.GetCurrentDirectory(), "..", "DoAnWeb_Uploads");
            var cvsDir = Path.Combine(baseUploadsFolder, "uploads", "cvs");

            // SEC-04: Chống Path Traversal ngay trước khi truy vấn/đọc file
            if (!FileSecurityHelper.TryResolveSafePath(cvsDir, filename, out var filePath))
            {
                return BadRequest("Tên tệp không hợp lệ.");
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.FileUploadUrl == "/uploads/cvs/" + filename);
            if (resume == null) return NotFound();

            if (!resume.IsPublic)
            {
                var userIdClaim = User.FindFirst("UserID")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                int currentUserId = int.TryParse(userIdClaim, out int uid) ? uid : 0;

                if (currentUserId == 0)
                {
                    return RedirectToAction("Login", "Account");
                }

                bool isOwner = resume.UserID == currentUserId;
                bool isAdmin = User.IsInRole("Admin");
                bool isAuthorizedRecruiter = false;

                // SEC-03: Recruiter chỉ được tải CV riêng tư nếu ứng viên đã nộp đơn vào Job thuộc công ty của Recruiter đó
                if (!isOwner && !isAdmin && User.IsInRole("Recruiter"))
                {
                    var companyIdClaim = User.FindFirst("CompanyID")?.Value;
                    if (int.TryParse(companyIdClaim, out int companyId) && companyId > 0)
                    {
                        isAuthorizedRecruiter = await _context.Applications
                            .AnyAsync(a => a.ResumeID == resume.ResumeID && a.Job != null && a.Job.CompanyID == companyId);
                    }
                }

                if (!isOwner && !isAdmin && !isAuthorizedRecruiter)
                {
                    return Forbid();
                }
            }

            if (!System.IO.File.Exists(filePath)) return NotFound();

            var provider = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
            if (!provider.TryGetContentType(filePath, out var contentType))
            {
                contentType = "application/pdf";
            }

            return PhysicalFile(filePath, contentType);
        }

        [HttpGet("/uploads/{filename}")]
        [Authorize(Roles = "Admin")]
        public IActionResult DownloadSupportAttachment(string filename)
        {
            var baseUploadsFolder = _config["StorageSettings:UploadsFolder"] ?? Path.Combine(Directory.GetCurrentDirectory(), "..", "DoAnWeb_Uploads");
            var uploadsDir = Path.Combine(baseUploadsFolder, "uploads");

            // SEC-04: Chống Path Traversal tuyệt đối
            if (!FileSecurityHelper.TryResolveSafePath(uploadsDir, filename, out var filePath))
            {
                return BadRequest("Tên tệp không hợp lệ.");
            }

            if (!System.IO.File.Exists(filePath)) return NotFound();

            var provider = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
            if (!provider.TryGetContentType(filePath, out var contentType))
            {
                contentType = "application/octet-stream";
            }

            return PhysicalFile(filePath, contentType);
        }
    }
}
