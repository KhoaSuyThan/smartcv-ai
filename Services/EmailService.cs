using System;
using System.Threading.Tasks;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace DoAnCS.Services
{
    /// <summary>
    /// Dịch vụ gửi Email chuẩn hóa bằng MailKit/MimeKit (OPS-03), hỗ trợ STARTTLS, Reply-To, Attachment
    /// và bộ lọc an toàn cho môi trường Development (localhost).
    /// </summary>
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<EmailService>? _logger;

        public EmailService(IConfiguration configuration, IWebHostEnvironment env, ILogger<EmailService>? logger = null)
        {
            _configuration = configuration;
            _env = env;
            _logger = logger;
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
                _logger?.LogInformation("[Email Filter] Đã chặn gửi email phụ ở localhost: Subject = '{Subject}' gửi tới '{Email}'", subject, email);
                return;
            }

            var emailSettings = _configuration.GetSection("EmailSettings");
            var smtpServer = emailSettings["SmtpServer"];
            var smtpPort = int.TryParse(emailSettings["SmtpPort"], out var parsedPort) ? parsedPort : 587;
            var senderName = emailSettings["SenderName"] ?? "SmartCV";
            var senderEmail = emailSettings["SenderEmail"];
            var senderPassword = emailSettings["SenderPassword"];

            if (string.IsNullOrWhiteSpace(smtpServer) || string.IsNullOrWhiteSpace(senderEmail))
            {
                _logger?.LogWarning("[Email Warning] Thiếu cấu hình EmailSettings (SmtpServer/SenderEmail), bỏ qua gửi email '{Subject}'.", subject);
                return;
            }

            var mimeMessage = new MimeMessage();
            mimeMessage.From.Add(new MailboxAddress(senderName, senderEmail));
            mimeMessage.To.Add(MailboxAddress.Parse(email.Trim()));
            mimeMessage.Subject = subject ?? string.Empty;

            if (!string.IsNullOrWhiteSpace(replyTo) && MailboxAddress.TryParse(replyTo.Trim(), out var replyAddr))
            {
                mimeMessage.ReplyTo.Add(replyAddr);
            }

            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = message ?? string.Empty
            };

            if (attachment != null && attachment.ContentBytes.Length > 0 && !string.IsNullOrWhiteSpace(attachment.FileName))
            {
                var contentType = ContentType.TryParse(attachment.ContentType, out var parsedType)
                    ? parsedType
                    : new ContentType("application", "octet-stream");
                bodyBuilder.Attachments.Add(attachment.FileName, attachment.ContentBytes, contentType);
            }

            mimeMessage.Body = bodyBuilder.ToMessageBody();

            using var client = new SmtpClient();
            client.Timeout = 15000;
            var socketOption = smtpPort == 465
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTlsWhenAvailable;

            await client.ConnectAsync(smtpServer, smtpPort, socketOption);
            if (!string.IsNullOrWhiteSpace(senderPassword))
            {
                await client.AuthenticateAsync(senderEmail, senderPassword);
            }
            await client.SendAsync(mimeMessage);
            await client.DisconnectAsync(true);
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
