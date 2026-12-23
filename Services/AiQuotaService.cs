using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    /// <summary>
    /// Kết quả kiểm tra hạn mức sử dụng AI theo ngày của người dùng (AI-02).
    /// </summary>
    public sealed class AiQuotaCheckResult
    {
        public bool Allowed { get; init; }
        public bool IsPro { get; init; }
        public bool IsAdmin { get; init; }
        public int DailyLimit { get; init; }
        public int UsedToday { get; init; }
        public string? Message { get; init; }
    }

    public interface IAiQuotaService
    {
        Task<AiQuotaCheckResult> CheckQuotaAsync(int userId, ClaimsPrincipal? user = null);
        Task RecordUsageAsync(int userId, string requestType, string inputText, string outputText, int usedTokens, string apiProvider);
    }

    /// <summary>
    /// Dịch vụ kiểm soát hạn mức gọi AI theo ngày (UserRateLimit / ProUserRateLimit) và ghi nhận AILogs tập trung (AI-02).
    /// </summary>
    public class AiQuotaService : IAiQuotaService
    {
        private readonly AppDbContext _context;

        public AiQuotaService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<AiQuotaCheckResult> CheckQuotaAsync(int userId, ClaimsPrincipal? user = null)
        {
            if (userId <= 0)
            {
                return new AiQuotaCheckResult
                {
                    Allowed = false,
                    Message = "Phiên đăng nhập không hợp lệ. Vui lòng đăng nhập lại để sử dụng tính năng AI."
                };
            }

            bool isAdmin = user?.IsInRole("Admin") == true;
            var configData = await _context.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync();
            var userInfo = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == userId);

            bool isPro = isAdmin || (userInfo?.IsPro == true && (!userInfo.ProExpirationDate.HasValue || userInfo.ProExpirationDate.Value >= DateTime.Now));
            int dailyLimit = isPro ? (configData?.ProUserRateLimit ?? 50) : (configData?.UserRateLimit ?? 10);

            var todayStart = DateTime.Today;
            int usedToday = await _context.AILogs
                .AsNoTracking()
                .Where(l => l.UserID == userId
                         && l.CreatedAt >= todayStart
                         && !string.IsNullOrEmpty(l.OutputText))
                .CountAsync();

            // Tài khoản Admin được miễn chặn quota để phục vụ kiểm thử & quản trị
            if (isAdmin)
            {
                return new AiQuotaCheckResult
                {
                    Allowed = true,
                    IsPro = true,
                    IsAdmin = true,
                    DailyLimit = dailyLimit,
                    UsedToday = usedToday
                };
            }

            if (usedToday >= dailyLimit)
            {
                string accountType = isPro ? "Pro" : "thường";
                return new AiQuotaCheckResult
                {
                    Allowed = false,
                    IsPro = isPro,
                    IsAdmin = false,
                    DailyLimit = dailyLimit,
                    UsedToday = usedToday,
                    Message = $"Tài khoản {accountType} của bạn đã đạt hạn mức sử dụng AI trong ngày ({dailyLimit} lần/ngày). Vui lòng nâng cấp Pro hoặc quay lại vào ngày mai!"
                };
            }

            return new AiQuotaCheckResult
            {
                Allowed = true,
                IsPro = isPro,
                IsAdmin = false,
                DailyLimit = dailyLimit,
                UsedToday = usedToday
            };
        }

        public async Task RecordUsageAsync(int userId, string requestType, string inputText, string outputText, int usedTokens, string apiProvider)
        {
            if (userId <= 0 || string.IsNullOrWhiteSpace(outputText)) return;

            try
            {
                var snap = LlmTelemetryContext.TakeLastUsage();
                string safeInput = string.IsNullOrEmpty(inputText) ? "" : (inputText.Length > 1000 ? inputText.Substring(0, 1000) : inputText);
                string safeOutput = outputText.Length > 2000 ? outputText.Substring(0, 2000) : outputText;

                int promptTokens = snap?.PromptTokens ?? 0;
                int completionTokens = snap?.CompletionTokens ?? 0;
                int effectiveTokens = snap != null && snap.TotalTokens > 0
                    ? snap.TotalTokens
                    : Math.Max(0, usedTokens);
                string effectiveProvider = !string.IsNullOrWhiteSpace(apiProvider)
                    ? apiProvider
                    : (snap?.Provider ?? "AI");
                string? modelName = snap?.ModelName;
                int? latencyMs = snap != null && snap.LatencyMs > 0 ? snap.LatencyMs : null;
                decimal? estimatedCost = snap?.EstimatedCostUsd ?? LlmTelemetryContext.EstimateCostUsd(effectiveProvider, modelName ?? string.Empty, promptTokens, completionTokens);

                _context.AILogs.Add(new AILog
                {
                    UserID = userId,
                    RequestType = string.IsNullOrWhiteSpace(requestType) ? "ai_call" : requestType,
                    InputText = safeInput,
                    OutputText = safeOutput,
                    UsedTokens = effectiveTokens,
                    ApiProvider = effectiveProvider,
                    ModelName = modelName,
                    PromptTokens = promptTokens > 0 || snap != null ? promptTokens : null,
                    CompletionTokens = completionTokens > 0 || snap != null ? completionTokens : null,
                    LatencyMs = latencyMs,
                    EstimatedCostUsd = estimatedCost,
                    IsSuccess = snap?.IsSuccess ?? true,
                    ErrorMessage = snap?.ErrorMessage,
                    CreatedAt = DateTime.Now
                });

                var trackedConfig = await _context.GeminiConfigs.FirstOrDefaultAsync(c => c.Id == 1);
                if (trackedConfig != null && effectiveTokens > 0)
                {
                    trackedConfig.TotalTokensUsed += effectiveTokens;
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Không chặn luồng nghiệp vụ chính khi ghi log gặp lỗi
                Serilog.Log.Warning(ex, "[AiQuotaService Log Warning] Lỗi ghi AILogs");
            }
        }
    }
}
