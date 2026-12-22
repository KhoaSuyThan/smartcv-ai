using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Http;

namespace DoAnCS.Services
{
    /// <summary>
    /// Kết quả kiểm định tệp tin tải lên (SEC-04).
    /// </summary>
    public sealed class FileValidationResult
    {
        public bool IsValid { get; init; }
        public string? ErrorMessage { get; init; }
        public string SafeExtension { get; init; } = string.Empty;

        public static FileValidationResult Ok(string ext) => new() { IsValid = true, SafeExtension = ext };
        public static FileValidationResult Fail(string message) => new() { IsValid = false, ErrorMessage = message };
    }

    /// <summary>
    /// Helper bảo mật tập trung kiểm định Upload (Whitelist + Magic Bytes + Giới hạn dung lượng)
    /// và chống Path Traversal khi đọc/xóa file trên đĩa (SEC-04).
    /// </summary>
    public static class FileSecurityHelper
    {
        private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".jfif", ".png", ".webp", ".gif", ".bmp", ".avif"
        };

        private static readonly HashSet<string> AllowedSupportExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".pdf", ".docx", ".txt"
        };

        /// <summary>
        /// Kiểm tra ảnh đại diện / thumbnail mẫu CV (chặn tuyệt đối .svg/.html/.js).
        /// </summary>
        public static FileValidationResult ValidateImage(IFormFile? file, long maxBytes = 2 * 1024 * 1024)
        {
            if (file == null || file.Length == 0)
                return FileValidationResult.Fail("Tệp ảnh trống hoặc không hợp lệ.");

            if (file.Length > maxBytes)
                return FileValidationResult.Fail($"Dung lượng ảnh tối đa là {maxBytes / (1024 * 1024)}MB.");

            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant() ?? string.Empty;
            if (!AllowedImageExtensions.Contains(ext))
                return FileValidationResult.Fail("Chỉ chấp nhận ảnh định dạng JPG, JPEG, JFIF, PNG, WEBP, GIF, BMP hoặc AVIF.");

            var header = ReadHeaderBytes(file, 16);
            var detectedExt = DetectSafeImageExtension(header);
            if (detectedExt == null)
                return FileValidationResult.Fail("Nội dung tệp không khớp với định dạng ảnh hợp lệ.");

            return FileValidationResult.Ok(detectedExt);
        }

        /// <summary>
        /// Kiểm tra tệp CV PDF (đuôi .pdf, <= 5MB và khớp magic bytes %PDF-).
        /// </summary>
        public static FileValidationResult ValidatePdf(IFormFile? file, long maxBytes = 5 * 1024 * 1024)
        {
            if (file == null || file.Length == 0)
                return FileValidationResult.Fail("Tệp PDF trống hoặc không hợp lệ.");

            if (file.Length > maxBytes)
                return FileValidationResult.Fail($"Kích thước file PDF không được vượt quá {maxBytes / (1024 * 1024)}MB.");

            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant() ?? string.Empty;
            if (!string.Equals(ext, ".pdf", StringComparison.OrdinalIgnoreCase))
                return FileValidationResult.Fail("Chỉ chấp nhận tệp có phần mở rộng .pdf.");

            var header = ReadHeaderBytes(file, 8);
            if (!IsPdfMagicBytes(header))
                return FileValidationResult.Fail("Tệp tải lên không phải định dạng PDF hợp lệ.");

            return FileValidationResult.Ok(".pdf");
        }

        /// <summary>
        /// Kiểm tra tệp đính kèm trang Liên hệ (AllowAnonymous) — chặn file thực thi & script.
        /// </summary>
        public static FileValidationResult ValidateSupportAttachment(IFormFile? file, long maxBytes = 5 * 1024 * 1024)
        {
            if (file == null || file.Length == 0)
                return FileValidationResult.Fail("Tệp đính kèm trống.");

            if (file.Length > maxBytes)
                return FileValidationResult.Fail($"Kích thước tệp đính kèm tối đa là {maxBytes / (1024 * 1024)}MB.");

            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant() ?? string.Empty;
            if (!AllowedSupportExtensions.Contains(ext))
                return FileValidationResult.Fail("Định dạng tệp đính kèm không được hỗ trợ (chỉ nhận JPG, PNG, WEBP, PDF, DOCX, TXT).");

            var header = ReadHeaderBytes(file, 16);
            bool magicOk = ext switch
            {
                ".jpg" or ".jpeg" or ".jfif" or ".png" or ".webp" or ".gif" or ".bmp" or ".avif" => DetectSafeImageExtension(header) != null,
                ".pdf" => IsPdfMagicBytes(header),
                ".docx" => header.Length >= 4 && header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04,
                ".txt" => !header.Take(header.Length).Contains((byte)0x00),
                _ => false
            };

            if (!magicOk)
                return FileValidationResult.Fail("Nội dung tệp đính kèm không khớp với định dạng cho phép.");

            return FileValidationResult.Ok(ext);
        }

        /// <summary>
        /// Chống Path Traversal: chỉ nhận tên tệp thuần và đảm bảo đường dẫn chuẩn hóa nằm gọn trong baseDir.
        /// </summary>
        public static bool TryResolveSafePath(string baseDir, string? requestedFileName, out string safeFullPath)
        {
            safeFullPath = string.Empty;
            if (string.IsNullOrWhiteSpace(baseDir) || string.IsNullOrWhiteSpace(requestedFileName))
                return false;

            // Từ chối nếu chuỗi có chứa dấu phân tách thư mục hoặc chuỗi leo thư mục
            if (requestedFileName.Contains("..") || requestedFileName.Contains('/') || requestedFileName.Contains('\\'))
                return false;

            var cleanName = Path.GetFileName(requestedFileName);
            if (string.IsNullOrWhiteSpace(cleanName) || !string.Equals(cleanName, requestedFileName, StringComparison.Ordinal))
                return false;

            var fullBaseDir = Path.GetFullPath(baseDir);
            if (!fullBaseDir.EndsWith(Path.DirectorySeparatorChar))
                fullBaseDir += Path.DirectorySeparatorChar;

            var candidate = Path.GetFullPath(Path.Combine(fullBaseDir, cleanName));
            if (!candidate.StartsWith(fullBaseDir, StringComparison.OrdinalIgnoreCase))
                return false;

            safeFullPath = candidate;
            return true;
        }

        /// <summary>
        /// Kiểm tra đường dẫn URL có thuộc scheme an toàn http/https trước khi đưa vào thẻ href.
        /// </summary>
        public static string? SanitizeHttpUrl(string? rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl)) return null;
            var trimmed = rawUrl.Trim();
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                return uri.AbsoluteUri;
            }
            return null;
        }

        private static byte[] ReadHeaderBytes(IFormFile file, int count)
        {
            var buffer = new byte[count];
            using var stream = file.OpenReadStream();
            int read = stream.Read(buffer, 0, count);
            if (read < count)
            {
                Array.Resize(ref buffer, Math.Max(0, read));
            }
            return buffer;
        }

        private static bool IsPdfMagicBytes(byte[] header)
        {
            // %PDF-
            return header.Length >= 5 &&
                   header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46 && header[4] == 0x2D;
        }

        /// <summary>
        /// Nhận diện định dạng ảnh raster an toàn theo chữ ký magic bytes (chặn tuyệt đối .svg/.html/.js).
        /// </summary>
        private static string? DetectSafeImageExtension(byte[] header)
        {
            if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
                return ".jpg";

            if (header.Length >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
                return ".png";

            if (header.Length >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
                && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
                return ".webp";

            // GIF87a / GIF89a
            if (header.Length >= 6 && header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46
                && header[3] == 0x38 && (header[4] == 0x37 || header[4] == 0x39) && header[5] == 0x61)
                return ".gif";

            // BMP (BM)
            if (header.Length >= 2 && header[0] == 0x42 && header[1] == 0x4D)
                return ".bmp";

            // AVIF (ISO BMFF: bytes 4..8 = "ftyp", bytes 8..12 = "avif" | "avis" | "mif1")
            if (header.Length >= 12 && header[4] == 0x66 && header[5] == 0x74 && header[6] == 0x79 && header[7] == 0x70)
            {
                string brand = System.Text.Encoding.ASCII.GetString(header, 8, 4);
                if (brand is "avif" or "avis" or "mif1")
                    return ".avif";
            }

            return null;
        }
    }
}
