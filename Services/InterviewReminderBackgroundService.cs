using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Controllers;
using DoAnCS.Data;
using DoAnCS.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    /// <summary>
    /// Dịch vụ chạy nền quét lịch phỏng vấn sắp tới hạn để gửi nhắc hẹn trong ứng dụng
    /// và chỉ gửi Email ngoài ứng dụng khi có consent hợp lệ và SMTP được cấu hình (SMARTCV-21).
    /// </summary>
    public class InterviewReminderBackgroundService : BackgroundService
    {
        private readonly ILogger<InterviewReminderBackgroundService> _logger;
        private readonly IServiceScopeFactory _scopeFactory;

        public InterviewReminderBackgroundService(
            ILogger<InterviewReminderBackgroundService> logger,
            IServiceScopeFactory scopeFactory)
        {
            _logger = logger;
            _scopeFactory = scopeFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessDueRemindersAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "InterviewReminderBackgroundService gặp lỗi khi quét nhắc hẹn.");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        private async Task ProcessDueRemindersAsync(CancellationToken stoppingToken)
        {
            var utcNow = DateTime.UtcNow;
            var windowStart = utcNow.AddHours(-2);
            var windowEnd = utcNow.AddDays(31);

            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<UserSessionHub>>();
            var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();

            var candidates = await context.CandidateInterviewEvents
                .Include(e => e.Tracker)
                    .ThenInclude(t => t.Job)
                        .ThenInclude(j => j.Company)
                .Include(e => e.User)
                .Where(e => e.Status == "Scheduled"
                            && e.ReminderEnabled
                            && e.ReminderSentAtUtc == null
                            && e.ScheduledAtUtc > windowStart
                            && e.ScheduledAtUtc <= windowEnd)
                .ToListAsync(stoppingToken);

            if (!candidates.Any()) return;

            bool smtpConfigured = InterviewScheduleService.IsExternalEmailConfigured(configuration);
            bool hasChanges = false;

            foreach (var ev in candidates)
            {
                var triggerUtc = ev.ScheduledAtUtc.AddMinutes(-Math.Max(5, ev.ReminderMinutesBefore));
                if (utcNow < triggerUtc) continue;

                var tz = InterviewScheduleService.ResolveTimeZone(ev.TimeZoneId);
                var localTime = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(ev.ScheduledAtUtc, DateTimeKind.Utc), tz);
                string companyName = ev.Tracker?.Job?.Company?.Name ?? ev.CustomCompanyName ?? "Doanh nghiệp";
                string jobTitle = ev.Tracker?.Job?.Title ?? ev.CustomJobTitle ?? ev.Title;

                await NotificationController.CreateNotification(
                    context,
                    hubContext,
                    ev.UserID,
                    "Interview",
                    "Nhắc hẹn phỏng vấn sắp tới",
                    $"Bạn có lịch \"{ev.Title}\" ({jobTitle} - {companyName}) lúc {localTime:HH:mm dd/MM/yyyy} ({ev.TimeZoneId}).",
                    "/Account/Applications?view=calendar");

                ev.ReminderSentAtUtc = utcNow;
                ev.UpdatedAt = utcNow;
                hasChanges = true;

                // Chỉ gửi kênh ngoài khi: chọn Email + có consent rõ ràng + SMTP đã cấu hình
                if (ev.ExternalReminderChannel.Equals("Email", StringComparison.OrdinalIgnoreCase)
                    && ev.ExternalReminderConsent
                    && ev.ExternalReminderSentAtUtc == null
                    && smtpConfigured
                    && ev.User != null
                    && !string.IsNullOrWhiteSpace(ev.User.Email))
                {
                    try
                    {
                        string safeName = WebUtility.HtmlEncode(ev.User.FullName ?? "Ứng viên");
                        string safeTitle = WebUtility.HtmlEncode(ev.Title);
                        string safeJob = WebUtility.HtmlEncode(jobTitle);
                        string safeCompany = WebUtility.HtmlEncode(companyName);
                        string safeLoc = WebUtility.HtmlEncode(ev.Location ?? "Chưa cập nhật");

                        string subject = $"[SmartCV] Nhắc lịch phỏng vấn: {ev.Title}";
                        string body = $@"
                            <div style='font-family: Segoe UI, Arial, sans-serif; max-width: 560px; margin: 0 auto; border: 1px solid #e2e8f0; border-radius: 12px; padding: 20px;'>
                                <h3 style='color: #2563eb; margin-top: 0;'>Nhắc lịch phỏng vấn sắp tới</h3>
                                <p>Xin chào <strong>{safeName}</strong>,</p>
                                <p>Bạn đã bật nhắc hẹn cho buổi phỏng vấn sau:</p>
                                <ul>
                                    <li><strong>Tiêu đề:</strong> {safeTitle}</li>
                                    <li><strong>Vị trí / Công ty:</strong> {safeJob} - {safeCompany}</li>
                                    <li><strong>Thời gian:</strong> {localTime:HH:mm dd/MM/yyyy} ({WebUtility.HtmlEncode(ev.TimeZoneId)})</li>
                                    <li><strong>Hình thức &amp; Địa điểm:</strong> {WebUtility.HtmlEncode(ev.LocationType)} - {safeLoc}</li>
                                </ul>
                                <p style='color: #64748b; font-size: 12px;'>Bạn nhận email này vì đã xác nhận đồng ý nhắc hẹn qua Email trên SmartCV.</p>
                            </div>";

                        await emailService.SendEmailAsync(ev.User.Email, subject, body);
                        ev.ExternalReminderSentAtUtc = utcNow;
                    }
                    catch (Exception emailEx)
                    {
                        _logger.LogWarning(emailEx, "Không thể gửi email nhắc hẹn cho EventID={EventId}", ev.EventID);
                    }
                }
            }

            if (hasChanges)
            {
                await context.SaveChangesAsync(stoppingToken);
            }
        }
    }
}
