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
        private readonly IPublicShareAccessService _shareAccess;

        public FileController(IConfiguration config, Data.AppDbContext context, IPublicShareAccessService shareAccess)
        {
            _config = config;
            _context = context;
            _shareAccess = shareAccess;
        }

        [HttpGet("/uploads/cvs/{filename}")]
        [AllowAnonymous]
        public async Task<IActionResult> DownloadCv(string filename)
        {
            var baseUploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config);
            var cvsDir = Path.Combine(baseUploadsFolder, "uploads", "cvs");

            // SEC-04: Chống Path Traversal ngay trước khi truy vấn/đọc file
            if (!FileSecurityHelper.TryResolveSafePath(cvsDir, filename, out var filePath))
            {
                return BadRequest("Tên tệp không hợp lệ.");
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.FileUploadUrl == "/uploads/cvs/" + filename);
            if (resume == null) return NotFound();

            var access = await _shareAccess.EvaluateAccessAsync(HttpContext, resume, allowAppliedRecruiter: true);
            if (access.RequiresPasscode)
            {
                if (!string.IsNullOrWhiteSpace(resume.Slug))
                {
                    return Redirect($"/cv/p/{resume.Slug}");
                }
                _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, "noindex, nofollow, noarchive", noStore: true);
                return NotFound();
            }

            if (!access.Allowed)
            {
                _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, "noindex, nofollow, noarchive", noStore: true);
                return NotFound();
            }

            if (!System.IO.File.Exists(filePath)) return NotFound();

            string robotsDirective = _shareAccess.GetRobotsDirective(resume);
            bool noStore = !resume.IsPublic || !string.IsNullOrWhiteSpace(resume.SharePasscodeHash);
            _shareAccess.ApplyRobotsAndCacheHeaders(HttpContext, robotsDirective, noStore: noStore);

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
            var baseUploadsFolder = AppRuntimeHelper.GetUploadsFolder(_config);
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
