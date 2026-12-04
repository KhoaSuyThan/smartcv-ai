using System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace DoAnCS.Services
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _env;

        public EmailService(IConfiguration configuration, IWebHostEnvironment env)
        {
            _configuration = configuration;
            _env = env;
        }

        public Task SendEmailAsync(string email, string subject, string message)
        {
            return SendEmailAsync(email, subject, message, replyTo: null, attachment: null);
        }

        public async Task SendEmailAsync(string email, string subject, string message, string? replyTo, EmailAttachmentPayload? attachment = null)
        {
            // Bảo mật & Tiết kiệm tài nguyên: Chỉ bỏ qua gửi email thực cho test_e2e_ ở môi trường Development
            if (string.IsNullOrEmpty(email) || (_env.IsDevelopment() && email.StartsWith("test_e2e_")))
            {
                return;
            }

            // Ở môi trường localhost (Development), chỉ gửi các email xác thực (OTP), Offer, Lịch phỏng vấn.
            if (_env.IsDevelopment() && !ShouldSendEmailOnLocal(subject, message))
            {
                Console.WriteLine($"[Email Filter] Đã chặn gửi email phụ ở localhost: Subject = '{subject}' gửi tới '{email}'");
                return;
            }

            var emailSettings = _configuration.GetSection("EmailSettings");
            var smtpServer = emailSettings["SmtpServer"];
            var smtpPort = int.Parse(emailSettings["SmtpPort"] ?? "587");
            var senderName = emailSettings["SenderName"];
            var senderEmail = emailSettings["SenderEmail"];
            var senderPassword = emailSettings["SenderPassword"];

            if (string.IsNullOrWhiteSpace(smtpServer) || string.IsNullOrWhiteSpace(senderEmail))
            {
                Console.WriteLine($"[Email Warning] Thiếu cấu hình EmailSettings (SmtpServer/SenderEmail), bỏ qua gửi email '{subject}'.");
                return;
            }

            using var client = new SmtpClient(smtpServer, smtpPort)
            {
                Credentials = new NetworkCredential(senderEmail, senderPassword),
                EnableSsl = true
            };

            using var mailMessage = new MailMessage
            {
                From = new MailAddress(senderEmail, senderName),
                Subject = subject,
                Body = message,
                IsBodyHtml = true
            };
            mailMessage.To.Add(email);

            if (!string.IsNullOrWhiteSpace(replyTo))
            {
                try
                {
                    mailMessage.ReplyToList.Add(new MailAddress(replyTo.Trim()));
                }
                catch { /* Bỏ qua nếu định dạng Reply-To không hợp lệ */ }
            }

            MemoryStream? attachmentStream = null;
            try
            {
                if (attachment != null && attachment.ContentBytes.Length > 0 && !string.IsNullOrWhiteSpace(attachment.FileName))
                {
                    attachmentStream = new MemoryStream(attachment.ContentBytes);
                    mailMessage.Attachments.Add(new Attachment(attachmentStream, attachment.FileName, attachment.ContentType));
                }

                await client.SendMailAsync(mailMessage);
            }
            finally
            {
                attachmentStream?.Dispose();
            }
        }

        /// <summary>
        /// Bộ lọc kiểm tra các email được phép gửi ở môi trường Localhost (Development).
        /// Chỉ cho phép: OTP/Xác thực/Mật khẩu, Job Offer gửi cho ứng viên, và Lịch phỏng vấn.
        /// </summary>
        private bool ShouldSendEmailOnLocal(string subject, string message)
        {
            if (string.IsNullOrEmpty(subject)) return false;

            string subLower = subject.ToLower();

            // Loại trừ email phản hồi của ứng viên gửi cho Recruiter (không phải thư mời nhận việc gửi đi)
            if (subLower.Contains("phản hồi thư mời nhận việc") || subLower.Contains("phản hồi offer"))
            {
                return false;
            }

            // 1. Nhóm Xác thực / OTP / Mật khẩu
            if (subLower.Contains("otp") || 
                subLower.Contains("mã xác nhận") || 
                subLower.Contains("xác thực") || 
                subLower.Contains("verify") || 
                subLower.Contains("mật khẩu") || 
                subLower.Contains("password") || 
                subLower.Contains("kích hoạt") || 
                subLower.Contains("register") ||
                subLower.Contains("đổi mật khẩu"))
            {
                return true;
            }

            // 2. Nhóm Job Offer (Thư mời nhận việc gửi cho ứng viên)
            if (subLower.Contains("thư mời nhận việc") || 
                subLower.Contains("job offer") || 
                subLower.Contains("mời nhận việc") ||
                subLower.Contains("offer nhận việc"))
            {
                return true;
            }

            // 3. Nhóm Lịch phỏng vấn
            if (subLower.Contains("phỏng vấn") || 
                subLower.Contains("interview") || 
                subLower.Contains("lịch hẹn") ||
                subLower.Contains("lịch phỏng vấn"))
            {
                return true;
            }

            return false;
        }
    }
}
