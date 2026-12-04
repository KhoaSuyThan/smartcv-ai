using Microsoft.AspNetCore.Mvc;
using DoAnCS.Models;
using DoAnCS.Data;
using DoAnCS.Services;
namespace DoAnCS.Controllers;
using System.Net;

public class SupportController : Controller
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _config;
    private readonly IEmailService _emailService;

    public SupportController(AppDbContext context, IConfiguration config, IEmailService emailService)
    {
        _context = context;
        _config = config;
        _emailService = emailService;
    }

    // Trang Hướng dẫn sử dụng
    public IActionResult Guide() => View();

    // Trang Liên hệ (Giao diện)
    [HttpGet]
    public IActionResult Contact() => View();

    // Trang Liên hệ (Xử lý gửi form)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("ContactLimiter")]
    public async Task<IActionResult> Contact(ContactMessage model, IFormFile? Attachment)
    {
        // Kiểm tra Honeypot (Chống Spam Bot)
        string? honeypot = Request.Form["WebsiteUrl"];
        if (!string.IsNullOrEmpty(honeypot))
        {
            // Nếu có dữ liệu trong trường ẩn này -> Là Bot
            // Giả vờ thành công để đánh lừa bot không thử cách khác
            TempData["Success"] = "Tin nhắn đã được gửi thành công!";
            return RedirectToAction("Contact");
        }

        if (ModelState.IsValid)
        {
            try
            {
                // 1. Xử lý lưu file nếu có đính kèm (SEC-04: kiểm định whitelist + magic bytes + giới hạn 5MB + tên an toàn)
                if (Attachment != null && Attachment.Length > 0)
                {
                    var fileCheck = FileSecurityHelper.ValidateSupportAttachment(Attachment, 5 * 1024 * 1024);
                    if (!fileCheck.IsValid)
                    {
                        ModelState.AddModelError("", fileCheck.ErrorMessage ?? "Tệp đính kèm không hợp lệ.");
                        return View(model);
                    }

                    var baseUploadsFolder = _config["StorageSettings:UploadsFolder"] ?? Path.Combine(Directory.GetCurrentDirectory(), "..", "DoAnWeb_Uploads");
                    string uploadsFolder = Path.Combine(baseUploadsFolder, "uploads");
                    if (!Directory.Exists(uploadsFolder)) Directory.CreateDirectory(uploadsFolder);

                    string uniqueFileName = Guid.NewGuid().ToString("N") + fileCheck.SafeExtension;
                    string filePath = Path.Combine(uploadsFolder, uniqueFileName);

                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await Attachment.CopyToAsync(fileStream);
                    }
                    model.AttachmentUrl = "/uploads/" + uniqueFileName;
                }

                _context.ContactMessages.Add(model);
                await _context.SaveChangesAsync();

                // 2. Gửi Email thông báo Admin qua IEmailService cấu hình tập trung (BIZ-05)
                try
                {
                    await SendEmailToAdmin(model, Attachment);
                }
                catch (Exception mailEx)
                {
                    // Đã lưu thành công vào ContactMessages; chỉ ghi log lỗi SMTP để không báo lỗi giả cho người dùng
                    Console.WriteLine("[Support Email Warning] Không thể gửi email thông báo liên hệ: " + mailEx.Message);
                }

                TempData["Success"] = "Tin nhắn đã được gửi thành công!";
                return RedirectToAction("Contact");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Lỗi Contact: " + ex.Message);
                ModelState.AddModelError("", "Lỗi hệ thống, hãy liên hệ admin để giải quyết");
            }
        }
        return View(model);
    }

    // Hàm hỗ trợ gửi thư qua IEmailService cấu hình tập trung (BIZ-05)
    private async Task SendEmailToAdmin(ContactMessage contact, IFormFile? attachment)
    {
        var adminEmail = _config["EmailSettings:AdminEmail"];
        if (string.IsNullOrWhiteSpace(adminEmail))
        {
            adminEmail = _config["EmailSettings:SenderEmail"];
        }

        if (string.IsNullOrWhiteSpace(adminEmail))
        {
            Console.WriteLine("[Support Email Warning] Thiếu cấu hình EmailSettings:AdminEmail hoặc SenderEmail.");
            return;
        }

        // Nội dung Email (SEC-06: mã hóa HTML đầu vào chống HTML Injection)
        string body = $@"
            <h3>Bạn có tin nhắn liên hệ mới từ Web!</h3>
            <p><b>Người gửi:</b> {WebUtility.HtmlEncode(contact.Name)}</p>
            <p><b>Email:</b> {WebUtility.HtmlEncode(contact.Email)}</p>
            <p><b>Tiêu đề:</b> {WebUtility.HtmlEncode(contact.Subject)}</p>
            <p><b>Nội dung:</b><br/>{WebUtility.HtmlEncode(contact.Message)?.Replace("\n", "<br/>")}</p>
            <hr/>
            <p>Tin nhắn này được gửi tự động từ hệ thống CVBuilder.</p>";

        EmailAttachmentPayload? attachmentPayload = null;
        if (attachment != null && attachment.Length > 0)
        {
            using var ms = new MemoryStream();
            await attachment.CopyToAsync(ms);
            attachmentPayload = new EmailAttachmentPayload
            {
                FileName = Path.GetFileName(attachment.FileName),
                ContentBytes = ms.ToArray(),
                ContentType = string.IsNullOrWhiteSpace(attachment.ContentType) ? "application/octet-stream" : attachment.ContentType
            };
        }

        string subject = "[CVBuilder] Liên hệ mới: " + (contact.Subject ?? "Không có tiêu đề");
        await _emailService.SendEmailAsync(adminEmail, subject, body, replyTo: contact.Email, attachment: attachmentPayload);
    }
    public IActionResult Terms()
    {
        return View();
    }
}