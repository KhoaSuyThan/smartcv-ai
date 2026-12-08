using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    /// <summary>
    /// Background worker tự động dọn dẹp dữ liệu Analytics hết hạn theo chính sách lưu trữ:
    /// - ResumeViewDedupKeys: tối đa 48 giờ
    /// - ResumeViewDailyStats: tối đa 90 ngày
    /// </summary>
    public sealed class CvViewAnalyticsRetentionService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<CvViewAnalyticsRetentionService> _logger;

        public CvViewAnalyticsRetentionService(
            IServiceScopeFactory scopeFactory,
            ILogger<CvViewAnalyticsRetentionService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Chờ hệ thống ổn định sau khởi động trước khi chạy lần đầu
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var analytics = scope.ServiceProvider.GetRequiredService<ICvViewAnalyticsService>();
                    var (deletedDedup, deletedDaily) = await analytics.CleanupExpiredDataAsync(stoppingToken);

                    if (deletedDedup > 0 || deletedDaily > 0)
                    {
                        _logger.LogInformation(
                            "[CvViewAnalytics Retention] Đã dọn {DeletedDedup} khóa chống trùng lặp (>48h) và {DeletedDaily} bản ghi thống kê ngày (>90 ngày).",
                            deletedDedup,
                            deletedDaily);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[CvViewAnalytics Retention] Lỗi khi dọn dẹp dữ liệu analytics hết hạn.");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromHours(12), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
