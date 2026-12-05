using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    /// <summary>
    /// Tác vụ gửi email chạy nền (PERF-04 & PERF-05) thay cho _ = Task.Run() trên service Scoped.
    /// </summary>
    public sealed class BackgroundEmailWorkItem
    {
        public string ToEmail { get; init; } = string.Empty;
        public string Subject { get; init; } = string.Empty;
        public string HtmlBody { get; init; } = string.Empty;
        public string? ReplyTo { get; init; }
        public EmailAttachmentPayload? Attachment { get; init; }

        // Dành riêng cho cảnh báo đăng nhập mới: tra cứu vị trí IP chạy nền rồi thay vào placeholder {{LOCATION}}
        public string? LookupIpAddress { get; init; }
        public string? LocationPlaceholder { get; init; }
    }

    public interface IBackgroundEmailQueue
    {
        bool EnqueueEmail(string toEmail, string subject, string htmlBody, string? replyTo = null, EmailAttachmentPayload? attachment = null);
        bool EnqueueLoginAlertEmail(string toEmail, string subject, string htmlBodyTemplate, string ipAddress, string locationPlaceholder = "{{LOCATION}}");
        ValueTask<BackgroundEmailWorkItem> DequeueAsync(CancellationToken cancellationToken);
    }

    /// <summary>
    /// Hàng đợi gửi email dùng Bounded Channel (500 mục) đảm bảo an toàn đa luồng và tránh tràn bộ nhớ.
    /// </summary>
    public sealed class BackgroundEmailQueue : IBackgroundEmailQueue
    {
        private readonly Channel<BackgroundEmailWorkItem> _channel;
        private readonly ILogger<BackgroundEmailQueue> _logger;

        public BackgroundEmailQueue(ILogger<BackgroundEmailQueue> logger)
        {
            _logger = logger;
            var options = new BoundedChannelOptions(500)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false
            };
            _channel = Channel.CreateBounded<BackgroundEmailWorkItem>(options);
        }

        public bool EnqueueEmail(string toEmail, string subject, string htmlBody, string? replyTo = null, EmailAttachmentPayload? attachment = null)
        {
            if (string.IsNullOrWhiteSpace(toEmail) || string.IsNullOrWhiteSpace(subject))
                return false;

            var item = new BackgroundEmailWorkItem
            {
                ToEmail = toEmail.Trim(),
                Subject = subject,
                HtmlBody = htmlBody,
                ReplyTo = replyTo,
                Attachment = attachment
            };

            if (!_channel.Writer.TryWrite(item))
            {
                _logger.LogWarning("[BackgroundEmailQueue] Không thể đưa email '{Subject}' tới '{To}' vào hàng đợi.", subject, toEmail);
                return false;
            }
            return true;
        }

        public bool EnqueueLoginAlertEmail(string toEmail, string subject, string htmlBodyTemplate, string ipAddress, string locationPlaceholder = "{{LOCATION}}")
        {
            if (string.IsNullOrWhiteSpace(toEmail) || string.IsNullOrWhiteSpace(subject))
                return false;

            var item = new BackgroundEmailWorkItem
            {
                ToEmail = toEmail.Trim(),
                Subject = subject,
                HtmlBody = htmlBodyTemplate,
                LookupIpAddress = ipAddress,
                LocationPlaceholder = locationPlaceholder
            };

            return _channel.Writer.TryWrite(item);
        }

        public ValueTask<BackgroundEmailWorkItem> DequeueAsync(CancellationToken cancellationToken)
        {
            return _channel.Reader.ReadAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Worker chạy nền mở DI Scope độc lập (IServiceScopeFactory) cho từng email, tránh ObjectDisposedException.
    /// </summary>
    public sealed class BackgroundEmailWorker : BackgroundService
    {
        private readonly IBackgroundEmailQueue _queue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<BackgroundEmailWorker> _logger;

        public BackgroundEmailWorker(
            IBackgroundEmailQueue queue,
            IServiceScopeFactory scopeFactory,
            IHttpClientFactory httpClientFactory,
            ILogger<BackgroundEmailWorker> logger)
        {
            _queue = queue;
            _scopeFactory = scopeFactory;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                BackgroundEmailWorkItem item;
                try
                {
                    item = await _queue.DequeueAsync(stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                try
                {
                    string body = item.HtmlBody;

                    // PERF-05: Tra cứu vị trí địa lý từ IP chạy hoàn toàn ở nền, không chặn luồng đăng nhập
                    if (!string.IsNullOrWhiteSpace(item.LookupIpAddress) && !string.IsNullOrWhiteSpace(item.LocationPlaceholder))
                    {
                        string location = await ResolveIpLocationAsync(item.LookupIpAddress, stoppingToken);
                        body = body.Replace(item.LocationPlaceholder, WebUtility.HtmlEncode(location));
                    }

                    using var scope = _scopeFactory.CreateScope();
                    var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                    await emailService.SendEmailAsync(item.ToEmail, item.Subject, body, item.ReplyTo, item.Attachment);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[BackgroundEmailWorker] Gửi email nền thất bại: Subject='{Subject}', To='{To}'", item.Subject, item.ToEmail);
                }
            }
        }

        private async Task<string> ResolveIpLocationAsync(string ip, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(ip) || ip == "::1" || ip == "127.0.0.1" || ip.StartsWith("192.168.") || ip.StartsWith("10."))
                return "Mạng cục bộ (Localhost)";

            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(2);
                var response = await client.GetAsync($"http://ip-api.com/json/{Uri.EscapeDataString(ip)}?fields=status,city,country", ct);
                if (response.IsSuccessStatusCode)
                {
                    var jsonStr = await response.Content.ReadAsStringAsync(ct);
                    var json = JObject.Parse(jsonStr);
                    if (json["status"]?.ToString() == "success")
                    {
                        string city = json["city"]?.ToString() ?? "";
                        string country = json["country"]?.ToString() ?? "";
                        if (!string.IsNullOrEmpty(city) && !string.IsNullOrEmpty(country))
                            return $"{city}, {country}";
                        if (!string.IsNullOrEmpty(country))
                            return country;
                    }
                }
            }
            catch
            {
                // Bỏ qua lỗi mạng từ dịch vụ tra cứu IP bên ngoài
            }
            return "Vị trí chưa xác định";
        }
    }
}
