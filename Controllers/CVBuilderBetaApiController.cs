using System;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json.Linq;
using DoAnCS.Data;
using DoAnCS.Models;
using DoAnCS.Services;

namespace DoAnCS.Controllers
{
    [ApiController]
    [Route("api/cvbuilder-beta")]
    public class CVBuilderBetaApiController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private readonly IWebHostEnvironment _env;
        private readonly IAIService? _aiService;
        private readonly IOllamaService? _ollamaService;

        public CVBuilderBetaApiController(
            AppDbContext context,
            IMemoryCache cache,
            IWebHostEnvironment env,
            IAIService? aiService = null,
            IOllamaService? ollamaService = null)
        {
            _context = context;
            _cache = cache;
            _env = env;
            _aiService = aiService;
            _ollamaService = ollamaService;
        }

        // ========================================================
        // 1. GET: /api/cvbuilder-beta/data/{id}
        // ========================================================
        [HttpGet("data/{id}")]
        public async Task<IActionResult> GetData(int id)
        {
            var resume = await _context.Resumes
                .Include(r => r.Template)
                .FirstOrDefaultAsync(r => r.ResumeID == id);

            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            int currentUserId = GetCurrentUserId();
            bool isAdmin = User.IsInRole("Admin");

            // Kiểm soát quyền riêng tư (IDOR/BOLA Protection)
            if (resume.UserID != currentUserId && !isAdmin)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền truy cập CV này." });
            }

            // Kiểm tra discriminator theo chuẩn Stage 0
            var editorKind = CVEditorDiscriminator.GetEditorKind(resume.JsonContent, resume.Title);

            // Bắt buộc phải là CanvasBeta (được tạo với Title "CV Canvas:" hoặc có discriminator canvas-beta)
            // Tuyệt đối không cho phép hồ sơ Vue, PDF, Unknown hoặc Empty cũ tự động mở hay lưu thành Beta
            if (editorKind != CVEditorKind.CanvasBeta)
            {
                if (editorKind == CVEditorKind.Vue || editorKind == CVEditorKind.Empty)
                {
                    return BadRequest(new
                    {
                        success = false,
                        code = "NEEDS_CLONE",
                        message = "Hồ sơ chưa được chuyển đổi sang Canvas Beta. Vui lòng tạo bản sao để chỉnh sửa bằng Canvas."
                    });
                }

                return BadRequest(new
                {
                    success = false,
                    code = "UNSUPPORTED_FORMAT",
                    message = "Định dạng hồ sơ không tương thích với trình thiết kế Beta Designer."
                });
            }

            // Nếu đã là CanvasBeta và có dữ liệu JSON: Parse và trả về
            if (!string.IsNullOrWhiteSpace(resume.JsonContent) && resume.JsonContent.Trim() != "{}")
            {
                try
                {
                    var parsed = JObject.Parse(resume.JsonContent);
                    var envelope = new JObject
                    {
                        ["success"] = true,
                        ["resumeId"] = resume.ResumeID,
                        ["title"] = resume.Title,
                        ["version"] = resume.Version,
                        ["isDraft"] = resume.IsDraft,
                        ["data"] = parsed
                    };
                    return Content(envelope.ToString(Newtonsoft.Json.Formatting.None), "application/json");
                }
                catch (Exception)
                {
                    // Tuyệt đối KHÔNG tự ý khởi tạo tài liệu mới thay thế khi JSON hỏng để tránh ghi đè làm mất dữ liệu gốc
                    return StatusCode(StatusCodes.Status500InternalServerError, new
                    {
                        success = false,
                        code = "CORRUPTED_JSON",
                        message = "Dữ liệu JSON của hồ sơ bị lỗi định dạng, không thể phân tích cú pháp an toàn. Hệ thống đã chặn tự động ghi đè để bảo vệ dữ liệu hiện có."
                    });
                }
            }

            // Nếu là CV CanvasBeta mới tạo (dữ liệu rỗng nhưng có Title bắt đầu bằng "CV Canvas:")
            var initialEnvelope = GenerateInitialBetaEnvelope(resume);
            var initialResult = new JObject
            {
                ["success"] = true,
                ["resumeId"] = resume.ResumeID,
                ["title"] = resume.Title,
                ["version"] = resume.Version,
                ["isDraft"] = resume.IsDraft,
                ["data"] = initialEnvelope
            };
            return Content(initialResult.ToString(Newtonsoft.Json.Formatting.None), "application/json");
        }

        // ========================================================
        // 2. POST: /api/cvbuilder-beta/save/{id}
        // ========================================================
        [HttpPost("save/{id}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(3 * 1024 * 1024)] // Giới hạn kích thước request payload tối đa 3MB ở tầng HTTP
        public async Task<IActionResult> SaveData(int id, [FromBody] BetaSaveRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.JsonContent))
            {
                return BadRequest(new { success = false, message = "Dữ liệu lưu trữ không được để trống." });
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            int currentUserId = GetCurrentUserId();
            bool isAdmin = User.IsInRole("Admin");

            if (resume.UserID != currentUserId && !isAdmin)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền chỉnh sửa CV này." });
            }

            // Idempotent Retry Check: Nếu client gửi lại cùng saveRequestId mà server đã xử lý
            if (!string.IsNullOrEmpty(request.SaveRequestId) &&
                _cache.TryGetValue($"BetaSave_{id}_{request.SaveRequestId}", out int committedVersion))
            {
                return Ok(new { success = true, newVersion = committedVersion, idempotent = true });
            }

            // Chặn tuyệt đối việc ghi đè lên CV Vue, PDF, Unknown hoặc Empty không phải tạo cho Beta
            var dbEditorKind = CVEditorDiscriminator.GetEditorKind(resume.JsonContent, resume.Title);
            if (dbEditorKind != CVEditorKind.CanvasBeta)
            {
                return BadRequest(new
                {
                    success = false,
                    code = "NEEDS_CLONE",
                    message = "Không thể ghi đè định dạng Canvas lên hồ sơ hiện có. Vui lòng tạo bản sao riêng."
                });
            }

            // 1. Kiểm định Schema & Làm sạch XSS
            var valResult = CVBetaPayloadValidator.ValidateAndSanitize(request.JsonContent);
            if (!valResult.IsValid || valResult.Root == null)
            {
                return BadRequest(new { success = false, message = valResult.ErrorMessage ?? "Payload không hợp lệ." });
            }

            // 2. Sinh phép chiếu tương thích (Root skills, work, time/desc & period/description aliases)
            var projectedRoot = CVBetaDataProjector.ProjectBetaPayload(valResult.Root);
            string sanitizedJson = projectedRoot.ToString(Newtonsoft.Json.Formatting.None);

            // 3. Trích xuất thông tin cá nhân từ General để cập nhật cột Resume
            string? fullName = resume.FullName;
            string? jobTitle = resume.JobTitle;
            string? email = resume.Email;
            string? phone = resume.Phone;
            string? address = resume.Address;
            string? summary = resume.Summary;

            if (projectedRoot["general"] is JObject gen)
            {
                fullName = gen["fullName"]?.ToString() ?? fullName;
                jobTitle = gen["jobTitle"]?.ToString() ?? jobTitle;
                email = gen["email"]?.ToString() ?? email;
                phone = gen["phone"]?.ToString() ?? phone;
                address = gen["address"]?.ToString() ?? address;
                summary = gen["summary"]?.ToString() ?? summary;
            }

            // 4. Thực thi trong Transaction với Concurrency Check nguyên tử
            int newVersion = request.ClientVersion + 1;
            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                // Cập nhật nguyên tử có điều kiện: Version hiện tại phải bằng request.ClientVersion
                int rows = await _context.Database.ExecuteSqlRawAsync(
                    @"UPDATE Resumes 
                      SET Version = Version + 1, 
                          JsonContent = {0}, 
                          FullName = {1}, 
                          JobTitle = {2}, 
                          Email = {3}, 
                          Phone = {4}, 
                          Address = {5}, 
                          Summary = {6}, 
                          UpdatedAt = {7} 
                      WHERE ResumeID = {8} AND Version = {9}",
                    sanitizedJson, fullName, jobTitle, email, phone, address, summary, DateTime.UtcNow, id, request.ClientVersion);

                if (rows == 0)
                {
                    await tx.RollbackAsync();

                    // Kiểm tra xem CV còn tồn tại không
                    var currentResume = await _context.Resumes.AsNoTracking().FirstOrDefaultAsync(r => r.ResumeID == id);
                    if (currentResume == null)
                    {
                        return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
                    }

                    return StatusCode(StatusCodes.Status409Conflict, new
                    {
                        success = false,
                        message = "Xung đột phiên bản: CV đã được cập nhật từ một phiên làm việc khác. Vui lòng tải lại trang để tránh mất dữ liệu.",
                        serverVersion = currentResume.Version
                    });
                }

                // 5. Reconcile ResumeSections triệt để (Upsert + Delete các mục bị loại bỏ)
                var existingSections = await _context.ResumeSections.Where(s => s.ResumeID == id).ToListAsync();
                var processedTypes = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (projectedRoot["sections"] is JArray sectionsArray)
                {
                    int order = 1;
                    foreach (var secToken in sectionsArray)
                    {
                        if (secToken is not JObject secObj) continue;
                        string secId = secObj["id"]?.ToString() ?? "";
                        if (string.IsNullOrWhiteSpace(secId)) continue;

                        string mappedType = char.ToUpper(secId[0]) + secId.Substring(1);
                        if (mappedType.Equals("Project", StringComparison.OrdinalIgnoreCase)) mappedType = "Projects";
                        processedTypes.Add(mappedType);

                        string itemsJson = secObj["items"]?.ToString(Newtonsoft.Json.Formatting.None) ?? "[]";

                        var existing = existingSections.FirstOrDefault(s => s.SectionType.Equals(mappedType, StringComparison.OrdinalIgnoreCase));
                        if (existing == null)
                        {
                            _context.ResumeSections.Add(new ResumeSection
                            {
                                ResumeID = id,
                                SectionType = mappedType,
                                ContentJSON = itemsJson,
                                SortOrder = order++
                            });
                        }
                        else
                        {
                            existing.ContentJSON = itemsJson;
                            existing.SortOrder = order++;
                        }
                    }
                }

                // Xóa các section cũ không còn trong payload JSON (Tránh để rác DB hoặc che Portfolio)
                var sectionsToDelete = existingSections.Where(s => !processedTypes.Contains(s.SectionType)).ToList();
                if (sectionsToDelete.Any())
                {
                    _context.ResumeSections.RemoveRange(sectionsToDelete);
                }

                // 6. Xóa Cache Vector của CV để kích hoạt tái tạo embedding mới
                var oldEmbeddings = await _context.CVEmbeddings.Where(e => e.ResumeID == id).ToListAsync();
                if (oldEmbeddings.Any())
                {
                    _context.CVEmbeddings.RemoveRange(oldEmbeddings);
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                // Lưu requestId vào cache để hỗ trợ Idempotent Retry trong 2 phút
                if (!string.IsNullOrEmpty(request.SaveRequestId))
                {
                    _cache.Set($"BetaSave_{id}_{request.SaveRequestId}", newVersion, TimeSpan.FromMinutes(2));
                }

                return Ok(new
                {
                    success = true,
                    newVersion = newVersion,
                    updatedAt = DateTime.UtcNow.ToString("o")
                });
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    success = false,
                    message = $"Lỗi máy chủ khi lưu dữ liệu: {ex.Message}"
                });
            }
        }

        // ========================================================
        // 3. POST: /api/cvbuilder-beta/upload-asset/{resumeId}
        // ========================================================
        [HttpPost("upload-asset/{resumeId}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(4 * 1024 * 1024)] // Giới hạn kích thước request tối đa 4MB ở tầng HTTP
        public async Task<IActionResult> UploadAsset(int resumeId, IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(new { success = false, message = "Vui lòng chọn tệp ảnh tải lên." });
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == resumeId);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            int currentUserId = GetCurrentUserId();
            bool isAdmin = User.IsInRole("Admin");

            if (resume.UserID != currentUserId && !isAdmin)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền tải ảnh cho CV này." });
            }

            // Giới hạn kích thước tối đa 3MB
            if (file.Length > 3 * 1024 * 1024)
            {
                return BadRequest(new { success = false, message = "Kích thước ảnh tối đa cho phép là 3MB." });
            }

            // Chặn tuyệt đối file SVG và whitelist định dạng Raster an toàn
            string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext == ".svg")
            {
                return BadRequest(new { success = false, message = "Định dạng SVG không được hỗ trợ để đảm bảo an toàn an ninh." });
            }

            var allowedExtensions = new[] { ".png", ".jpg", ".jpeg", ".webp" };
            if (!allowedExtensions.Contains(ext))
            {
                return BadRequest(new { success = false, message = "Chỉ chấp nhận các định dạng ảnh: PNG, JPEG, WEBP." });
            }

            // Kiểm tra Magic Bytes chống file giả mạo (Đọc tối thiểu 12 byte để xác minh chữ ký WebP RIFF...WEBP)
            using var stream = file.OpenReadStream();
            byte[] header = new byte[12];
            int read = await stream.ReadAsync(header, 0, 12);
            if (read < 12 || !ValidateRasterMagicBytes(header, ext))
            {
                return BadRequest(new { success = false, message = "Tệp không đúng định dạng ảnh hợp lệ hoặc chữ ký tệp bị giả mạo." });
            }

            // Kiểm tra kích thước pixel (Width & Height) chống tấn công Decompression Bomb
            if (TryGetImageDimensions(stream, ext, out int imgWidth, out int imgHeight))
            {
                if (imgWidth > 4096 || imgHeight > 4096)
                {
                    return BadRequest(new { success = false, message = $"Kích thước ảnh vượt quá giới hạn tối đa 4096 x 4096 pixel ({imgWidth}x{imgHeight})." });
                }
            }
            stream.Position = 0;

            // Lưu trữ an toàn ngoài Web Root (App_Data/uploads/canvas_assets/{resumeId}/)
            string storageDir = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "canvas_assets", resumeId.ToString());
            if (!Directory.Exists(storageDir))
            {
                Directory.CreateDirectory(storageDir);
            }

            string safeFileName = $"{Guid.NewGuid():N}{ext}";
            string filePath = Path.Combine(storageDir, safeFileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            {
                await file.CopyToAsync(fileStream);
            }

            // Trả về URL bảo mật đi qua endpoint phân quyền
            string fileUrl = $"/api/cvbuilder-beta/asset/{resumeId}/{safeFileName}";
            return Ok(new
            {
                success = true,
                fileUrl = fileUrl,
                fileName = safeFileName
            });
        }

        // ========================================================
        // 4. GET: /api/cvbuilder-beta/asset/{resumeId}/{fileName}
        // ========================================================
        [HttpGet("asset/{resumeId}/{fileName}")]
        public async Task<IActionResult> GetAsset(int resumeId, string fileName)
        {
            // Ngăn chặn Path Traversal
            string cleanFileName = Path.GetFileName(fileName);
            if (string.IsNullOrWhiteSpace(cleanFileName) || cleanFileName != fileName)
            {
                return BadRequest(new { success = false, message = "Tên tệp không hợp lệ." });
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == resumeId);
            if (resume == null)
            {
                return NotFound();
            }

            int currentUserId = GetCurrentUserId();
            bool isAdmin = User.IsInRole("Admin");

            // Phân quyền: Chủ sở hữu, Admin, hoặc CV được bật công khai (IsPublic == true)
            if (resume.UserID != currentUserId && !isAdmin && !resume.IsPublic)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            string filePath = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "canvas_assets", resumeId.ToString(), cleanFileName);
            if (!System.IO.File.Exists(filePath))
            {
                return NotFound();
            }

            string ext = Path.GetExtension(cleanFileName).ToLowerInvariant();
            string contentType = ext switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".webp" => "image/webp",
                _ => "application/octet-stream"
            };

            Response.Headers["Cache-Control"] = "private, max-age=86400";
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            return PhysicalFile(filePath, contentType);
        }

        // ========================================================
        // HELPER FUNCTIONS
        // ========================================================
        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst("UserID")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(userIdClaim, out int uid) ? uid : 0;
        }

        private static bool ValidateRasterMagicBytes(byte[] header, string ext)
        {
            if (header.Length < 4) return false;

            // PNG: 89 50 4E 47
            if (ext == ".png")
            {
                return header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
            }

            // JPEG: FF D8 FF
            if (ext == ".jpg" || ext == ".jpeg")
            {
                return header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
            }

            // WEBP: RIFF ở byte 0..3 và WEBP ở byte 8..11 (Chữ ký chuẩn 12 byte của Google WebP)
            if (ext == ".webp")
            {
                return header.Length >= 12 &&
                       header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 && // RIFF
                       header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50; // WEBP
            }

            return false;
        }

        private static bool TryGetImageDimensions(Stream stream, string ext, out int width, out int height)
        {
            width = 0;
            height = 0;
            try
            {
                stream.Position = 0;
                if (ext == ".png")
                {
                    // PNG: Header 8 byte, sau đó là chunk IHDR (byte 16..19: width, byte 20..23: height)
                    byte[] buf = new byte[24];
                    if (stream.Read(buf, 0, 24) == 24)
                    {
                        width = (buf[16] << 24) | (buf[17] << 16) | (buf[18] << 8) | buf[19];
                        height = (buf[20] << 24) | (buf[21] << 16) | (buf[22] << 8) | buf[23];
                        return width > 0 && height > 0;
                    }
                }
                else if (ext == ".webp")
                {
                    // WebP: RIFF (4) + size (4) + WEBP (4) + format tag (4)
                    byte[] buf = new byte[32];
                    if (stream.Read(buf, 0, 32) >= 30)
                    {
                        string fourCc = System.Text.Encoding.ASCII.GetString(buf, 12, 4);
                        if (fourCc == "VP8 ") // Lossy bitstream
                        {
                            width = ((buf[27] & 0x3F) << 8) | buf[26];
                            height = ((buf[29] & 0x3F) << 8) | buf[28];
                            return width > 0 && height > 0;
                        }
                        else if (fourCc == "VP8L") // Lossless bitstream
                        {
                            uint b1 = buf[21], b2 = buf[22], b3 = buf[23], b4 = buf[24];
                            width = (int)(1 + (((b2 & 0x3F) << 8) | b1));
                            height = (int)(1 + (((b4 & 0x0F) << 10) | (b3 << 2) | ((b2 & 0xC0) >> 6)));
                            return width > 0 && height > 0;
                        }
                        else if (fourCc == "VP8X") // Extended bitstream
                        {
                            width = 1 + (buf[24] | (buf[25] << 8) | (buf[26] << 16));
                            height = 1 + (buf[27] | (buf[28] << 8) | (buf[29] << 16));
                            return width > 0 && height > 0;
                        }
                    }
                }
                else if (ext == ".jpg" || ext == ".jpeg")
                {
                    // JPEG: Quét tìm marker SOF0 (0xC0), SOF1 (0xC1) hoặc SOF2 (0xC2)
                    int b;
                    while ((b = stream.ReadByte()) != -1)
                    {
                        if (b == 0xFF)
                        {
                            int marker = stream.ReadByte();
                            if (marker == 0xC0 || marker == 0xC1 || marker == 0xC2)
                            {
                                stream.Seek(3, SeekOrigin.Current); // Bỏ qua 2 byte length và 1 byte precision
                                int h1 = stream.ReadByte();
                                int h2 = stream.ReadByte();
                                int w1 = stream.ReadByte();
                                int w2 = stream.ReadByte();
                                if (h1 != -1 && h2 != -1 && w1 != -1 && w2 != -1)
                                {
                                    height = (h1 << 8) | h2;
                                    width = (w1 << 8) | w2;
                                    return width > 0 && height > 0;
                                }
                            }
                            else if (marker != 0x00 && marker != 0xFF && (marker < 0xD0 || marker > 0xD9))
                            {
                                int len1 = stream.ReadByte();
                                int len2 = stream.ReadByte();
                                if (len1 != -1 && len2 != -1)
                                {
                                    int len = (len1 << 8) | len2;
                                    if (len > 2) stream.Seek(len - 2, SeekOrigin.Current);
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Bỏ qua lỗi parsing pixel dimension nếu định dạng biến thể đặc biệt
            }
            finally
            {
                stream.Position = 0;
            }
            return false;
        }

        private static JObject GenerateInitialBetaEnvelope(Resume resume)
        {
            return new JObject
            {
                ["schemaVersion"] = 1,
                ["editor"] = "canvas-beta",
                ["general"] = new JObject
                {
                    ["fullName"] = resume.FullName ?? "NGUYỄN VĂN AN",
                    ["jobTitle"] = resume.JobTitle ?? "Kỹ Sư Phần Mềm Cao Cấp",
                    ["email"] = resume.Email ?? "an.nguyen@example.com",
                    ["phone"] = resume.Phone ?? "0912 345 678",
                    ["address"] = resume.Address ?? "Hà Nội, Việt Nam",
                    ["summary"] = resume.Summary ?? "Hơn 5 năm kinh nghiệm phát triển phần mềm kiến trúc phân tán."
                },
                ["skills"] = new JArray(),
                ["work"] = new JArray(),
                ["sections"] = new JArray
                {
                    new JObject
                    {
                        ["id"] = "experience",
                        ["type"] = "experience",
                        ["title"] = "Kinh nghiệm làm việc",
                        ["isVisible"] = true,
                        ["items"] = new JArray()
                    },
                    new JObject
                    {
                        ["id"] = "skills",
                        ["type"] = "skills",
                        ["title"] = "Kỹ năng chuyên môn",
                        ["isVisible"] = true,
                        ["items"] = new JArray()
                    }
                },
                ["designDocument"] = new JObject
                {
                    ["pageSize"] = "A4",
                    ["width"] = 794,
                    ["height"] = 1123,
                    ["unit"] = "px",
                    ["pages"] = new JArray
                    {
                        new JObject
                        {
                            ["id"] = "page-1",
                            ["pageNumber"] = 1,
                            ["background"] = new JObject { ["color"] = "#ffffff" },
                            ["isLocked"] = false,
                            ["elements"] = new JArray
                            {
                                new JObject
                                {
                                    ["id"] = "el-fullname",
                                    ["type"] = "text",
                                    ["x"] = 48,
                                    ["y"] = 40,
                                    ["width"] = 500,
                                    ["height"] = 45,
                                    ["zIndex"] = 10,
                                    ["style"] = new JObject
                                    {
                                        ["fontFamily"] = "Inter, sans-serif",
                                        ["fontSize"] = 26,
                                        ["fontWeight"] = "bold",
                                        ["color"] = "#0f172a"
                                    },
                                    ["binding"] = new JObject
                                    {
                                        ["target"] = "general.fullName",
                                        ["mode"] = "two-way"
                                    }
                                },
                                new JObject
                                {
                                    ["id"] = "el-jobtitle",
                                    ["type"] = "text",
                                    ["x"] = 48,
                                    ["y"] = 90,
                                    ["width"] = 500,
                                    ["height"] = 30,
                                    ["zIndex"] = 10,
                                    ["style"] = new JObject
                                    {
                                        ["fontFamily"] = "Inter, sans-serif",
                                        ["fontSize"] = 15,
                                        ["fontWeight"] = "600",
                                        ["color"] = "#2563eb"
                                    },
                                    ["binding"] = new JObject
                                    {
                                        ["target"] = "general.jobTitle",
                                        ["mode"] = "two-way"
                                    }
                                }
                            }
                        }
                    }
                },
                ["metadata"] = new JObject
                {
                    ["templateKey"] = "canvas-modern-clean",
                    ["updatedAt"] = DateTime.UtcNow.ToString("o")
                }
            };
        }
        // ========================================================
        // 4. POST: /api/cvbuilder-beta/translate/{id}
        // ========================================================
        [HttpPost("translate/{id}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Translate(int id, [FromBody] BetaTranslateRequest request)
        {
            var targetLang = request?.TargetLanguage?.Trim()?.ToLowerInvariant();
            if (targetLang != "vi" && targetLang != "en")
            {
                return BadRequest(new { success = false, message = "Vui lòng chọn ngôn ngữ đích hợp lệ ('vi' hoặc 'en')." });
            }

            if (request == null || request.ClientVersion < 0)
            {
                return BadRequest(new { success = false, message = "ClientVersion không hợp lệ." });
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            int currentUserId = GetCurrentUserId();
            bool isAdmin = User.IsInRole("Admin");
            if (currentUserId <= 0 || (resume.UserID != currentUserId && !isAdmin))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền dịch hồ sơ này." });
            }

            if (CVEditorDiscriminator.GetEditorKind(resume.JsonContent, resume.Title) != CVEditorKind.CanvasBeta)
            {
                return BadRequest(new { success = false, message = "Tính năng này chỉ hỗ trợ hồ sơ CV Canvas Beta." });
            }

            if (string.IsNullOrWhiteSpace(resume.JsonContent))
            {
                return BadRequest(new { success = false, message = "Hồ sơ không có nội dung để dịch." });
            }

            JObject envelope;
            try
            {
                envelope = JObject.Parse(resume.JsonContent);
            }
            catch (Exception)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, code = "CORRUPTED_JSON", message = "Dữ liệu CV bị lỗi định dạng." });
            }

            // 1. Bóc tách Text-only DTO (Tuyệt đối không gửi designDocument sang LLM)
            var textMap = CVBetaTranslationService.ExtractTranslatableFields(envelope);
            if (!textMap.Any())
            {
                return Ok(new { success = true, message = "Không có trường văn bản cần dịch.", data = envelope });
            }

            // 2. Gọi dịch thuật qua AI Service nếu được cấu hình
            var translatedMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (_aiService != null)
            {
                try
                {
                    string prompt = CVBetaTranslationService.BuildTranslationPrompt(textMap, request.TargetLanguage);
                    string systemInstruction = "Bạn là dịch giả chuyên nghiệp cho CV quốc tế. Hãy dịch các giá trị văn bản trong JSON sang ngôn ngữ đích. Chỉ trả về JSON thô hợp lệ.";
                    string aiResponse = await _aiService.GenerateContent(prompt, false, systemInstruction, 0.2, true);

                    // Làm sạch JSON markdown blocks
                    aiResponse = aiResponse.Trim();
                    if (aiResponse.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
                    {
                        aiResponse = aiResponse.Substring(7);
                    }
                    if (aiResponse.StartsWith("```"))
                    {
                        aiResponse = aiResponse.Substring(3);
                    }
                    if (aiResponse.EndsWith("```"))
                    {
                        aiResponse = aiResponse.Substring(0, aiResponse.Length - 3);
                    }
                    aiResponse = aiResponse.Trim();

                    var parsedAi = JObject.Parse(aiResponse);
                    foreach (var prop in parsedAi.Properties())
                    {
                        translatedMap[prop.Name] = prop.Value?.ToString() ?? "";
                    }

                    // Ghi nhật ký sử dụng AI
                    try
                    {
                        var aiLog = new AILog
                        {
                            UserID = currentUserId,
                            RequestType = "cv_beta_translate",
                            InputText = $"Translate {textMap.Count} fields to {request.TargetLanguage}",
                            OutputText = "Successfully translated CV Beta text fields.",
                            UsedTokens = (prompt.Length / 4) + (aiResponse.Length / 4) + 100,
                            ApiProvider = "Gemini",
                            CreatedAt = DateTime.Now
                        };
                        _context.AILogs.Add(aiLog);
                    }
                    catch (Exception) { }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[CVBetaTranslate] Lỗi AI Service: {ex.Message}");
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Dịch vụ AI hiện không khả dụng. Vui lòng thử lại sau." });
                }
            }

            // 3. Áp dụng bản dịch: Cập nhật general, sections và elements (BẢO TOÀN 100% TỌA ĐỘ HÌNH HỌC)
            CVBetaTranslationService.ApplyTranslations(envelope, translatedMap, request.TargetLanguage);

            // 4. Đồng bộ projection và các cột SQL
            CVBetaDataProjector.ProjectBetaPayload(envelope);

            if (envelope["general"]?["jobTitle"] != null)
                resume.JobTitle = envelope["general"]!["jobTitle"]!.ToString();
            if (envelope["general"]?["summary"] != null)
                resume.Summary = envelope["general"]!["summary"]!.ToString();

            envelope["metadata"] ??= new JObject();
            envelope["metadata"]!["updatedAt"] = DateTime.UtcNow.ToString("o");
            envelope["metadata"]!["lastTranslatedLanguage"] = targetLang;

            string translatedJson = envelope.ToString(Newtonsoft.Json.Formatting.None);
            string? jobTitle = envelope["general"]?["jobTitle"]?.ToString() ?? resume.JobTitle;
            string? summary = envelope["general"]?["summary"]?.ToString() ?? resume.Summary;

            // Thực thi transaction cập nhật nguyên tử có Concurrency Check
            int newVersion = request.ClientVersion + 1;
            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                int rows = await _context.Database.ExecuteSqlRawAsync(
                    @"UPDATE Resumes
                      SET Version = Version + 1,
                          JsonContent = {0},
                          JobTitle = {1},
                          Summary = {2},
                          UpdatedAt = {3}
                      WHERE ResumeID = {4} AND Version = {5}",
                    translatedJson, jobTitle, summary, DateTime.UtcNow, id, request.ClientVersion);

                if (rows == 0)
                {
                    await tx.RollbackAsync();
                    var currentResume = await _context.Resumes.AsNoTracking().FirstOrDefaultAsync(r => r.ResumeID == id);
                    if (currentResume == null)
                    {
                        return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
                    }

                    return StatusCode(StatusCodes.Status409Conflict, new
                    {
                        success = false,
                        code = "VERSION_CONFLICT",
                        serverVersion = currentResume.Version,
                        message = "Tài liệu đã được cập nhật ở phiên làm việc khác. Vui lòng tải lại trang để dịch trên bản mới nhất."
                    });
                }

                await tx.CommitAsync();
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, message = "Lỗi khi lưu bản dịch: " + ex.Message });
            }

            envelope["version"] = newVersion;
            return Content(envelope.ToString(Newtonsoft.Json.Formatting.None), "application/json");
        }

        // ========================================================
        // 5. POST: /api/cvbuilder-beta/ai/rewrite-bullet/{id}
        // ========================================================
        [HttpPost("ai/rewrite-bullet/{id}")]
        [Authorize(Roles = "User,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RewriteBullet(int id, [FromBody] BetaRewriteBulletRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.BulletText))
            {
                return BadRequest(new { success = false, message = "Nội dung bullet point không được để trống." });
            }

            if (request.BulletText.Length > 500)
            {
                return BadRequest(new { success = false, message = "Nội dung bullet point vượt quá độ dài cho phép (tối đa 500 ký tự)." });
            }

            var resume = await _context.Resumes.FirstOrDefaultAsync(r => r.ResumeID == id);
            if (resume == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy hồ sơ CV." });
            }

            int currentUserId = GetCurrentUserId();
            bool isAdmin = User.IsInRole("Admin");
            if (currentUserId <= 0 || (resume.UserID != currentUserId && !isAdmin))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Bạn không có quyền chỉnh sửa hồ sơ này." });
            }

            if (_aiService == null)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Dịch vụ AI chưa được khởi tạo." });
            }

            // Làm sạch input jobTitle
            string safeJobTitle = string.IsNullOrWhiteSpace(request.JobTitle) ? "Chuyên viên" : request.JobTitle.Replace("\r", " ").Replace("\n", " ").Trim();
            if (safeJobTitle.Length > 100) safeJobTitle = safeJobTitle.Substring(0, 100).Trim();

            // Prompting chuẩn Strict Grounding: giữ nguyên sự thật, cấm bịa số liệu, xuất 1 dòng duy nhất
            string prompt = $@"Dưới đây là một dòng mô tả kinh nghiệm làm việc của ứng viên cho vị trí '{safeJobTitle}':
""{request.BulletText}""

Nhiệm vụ: Diễn đạt lại dòng mô tả trên sao cho chuyên nghiệp, sắc bén và tối ưu hóa từ khóa tuyển dụng:
- Bắt đầu bằng một ĐỘNG TỪ HÀNH ĐỘNG mạnh mẽ (ví dụ: Xây dựng, Tối ưu, Tái cấu trúc, Dẫn dắt, Thiết kế, Triển khai...).
- Tinh gọn câu chữ, làm nổi bật trách nhiệm và kết quả dựa trên các chi tiết CÓ SẴN.

QUY TẮC BẮT BUỘC (STRICT GROUNDING):
1. GIỮ NGUYÊN SỰ THẬT: Chỉ sắp xếp và diễn đạt lại những thông tin người dùng đã cung cấp.
2. TUYỆT ĐỐI KHÔNG tự bịa đặt số liệu (phần trăm %, doanh thu, số lượng người dùng), tên công nghệ, dự án hoặc thành tích mà câu gốc KHÔNG đề cập.
3. Nếu câu gốc không có số liệu, KHÔNG tự chèn thêm các ký hiệu giả định (như [X%]) trừ khi câu văn yêu cầu so sánh rõ rệt.
4. CHỈ XUẤT RA ĐÚNG 01 DÒNG DUY NHẤT, không có lời dẫn, không dấu ngoặc kép bọc ngoài, không gạch đầu dòng.";

            string systemInstruction = "Bạn là chuyên gia tư vấn viết CV chuyên nghiệp. Hãy viết lại bullet point kinh nghiệm sắc bén, chuẩn ATS và tuyệt đối không bịa số liệu.";

            try
            {
                string suggested = string.Empty;
                string apiProvider = "Gemini";

                // 1. Ưu tiên thực thi Local AI qua Ollama (Local First)
                if (_ollamaService != null)
                {
                    try
                    {
                        if (await _ollamaService.IsAvailableAsync())
                        {
                            string ollamaRaw = await _ollamaService.GenerateTextAsync(prompt, systemInstruction, temperature: 0.3, timeoutSeconds: 30);
                            suggested = ollamaRaw.Trim().Trim('"', '\'', '`', '-').Trim();
                            string activeModel = await _ollamaService.GetActiveModelAsync() ?? "local";
                            apiProvider = $"Ollama Local ({activeModel})";
                        }
                    }
                    catch (Exception exOllama)
                    {
                        Console.WriteLine($"[CVBetaRewrite] Ollama error, fallback to Cloud: {exOllama.Message}");
                    }
                }

                // 2. Fallback sang Cloud AI Service nếu Ollama chưa sẵn sàng hoặc trả về rỗng
                if (string.IsNullOrWhiteSpace(suggested) && _aiService != null)
                {
                    suggested = await _aiService.GenerateContent(prompt, false, systemInstruction, 0.3, false);
                    suggested = suggested.Trim().Trim('"', '\'', '`', '-').Trim();
                    apiProvider = "Gemini";
                }

                if (string.IsNullOrWhiteSpace(suggested))
                {
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Không thể sinh nội dung từ AI. Vui lòng thử lại sau." });
                }

                // Ghi log sử dụng AI
                try
                {
                    var aiLog = new AILog
                    {
                        UserID = currentUserId,
                        RequestType = "cv_beta_bullet_rewrite",
                        InputText = request.BulletText,
                        OutputText = suggested,
                        UsedTokens = (prompt.Length / 4) + (suggested.Length / 4) + 80,
                        ApiProvider = apiProvider,
                        CreatedAt = DateTime.Now
                    };
                    _context.AILogs.Add(aiLog);
                    await _context.SaveChangesAsync();
                }
                catch (Exception) { }

                return Ok(new
                {
                    success = true,
                    originalText = request.BulletText,
                    suggestedText = suggested
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CVBetaRewrite] Lỗi AI Service: {ex.Message}");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { success = false, message = "Dịch vụ AI đang bận. Vui lòng thử lại sau." });
            }
        }
    }

    public class BetaTranslateRequest
    {
        public string TargetLanguage { get; set; } = "en";
        public int ClientVersion { get; set; }
    }

    public class BetaRewriteBulletRequest
    {
        public string BulletText { get; set; } = string.Empty;
        public string? JobTitle { get; set; }
        public string? Company { get; set; }
    }

    public class BetaSaveRequest
    {
        public int ClientVersion { get; set; }
        public string? SaveRequestId { get; set; }
        public string JsonContent { get; set; } = string.Empty;
    }
}
