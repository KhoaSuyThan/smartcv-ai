namespace DoAnCS.Services
{
    /// <summary>
    /// Dữ liệu tệp đính kèm gửi qua IEmailService (BIZ-05).
    /// </summary>
    public sealed class EmailAttachmentPayload
    {
        public string FileName { get; init; } = string.Empty;
        public byte[] ContentBytes { get; init; } = System.Array.Empty<byte>();
        public string ContentType { get; init; } = "application/octet-stream";
    }

    public interface IEmailService
    {
        Task SendEmailAsync(string email, string subject, string message);
        Task SendEmailAsync(string email, string subject, string message, string? replyTo, EmailAttachmentPayload? attachment = null);
    }
}
