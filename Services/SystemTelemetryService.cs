using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DoAnCS.Data;
using DoAnCS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    public sealed record TelemetrySummaryDto(
        int TotalCalls,
        int FailedCalls,
        double ErrorRate,
        int AvgLatencyMs,
        int P50LatencyMs,
        int P95LatencyMs,
        long TotalPromptTokens,
        long TotalCompletionTokens,
        long TotalTokens,
        decimal TotalCostUsd);

    public sealed record TelemetryProviderRowDto(
        string Provider,
        string Model,
        int Calls,
        int Failed,
        double ErrorRate,
        long PromptTokens,
        long CompletionTokens,
        long TotalTokens,
        int AvgLatencyMs,
        decimal CostUsd);

    public sealed record TelemetryFeatureRowDto(
        string Feature,
        int Calls,
        int Failed,
        long TotalTokens,
        int AvgLatencyMs);

    public sealed record TelemetryTimelineBucketDto(
        string Label,
        int Calls,
        int Failed,
        long PromptTokens,
        long CompletionTokens,
        int P50Ms,
        int P95Ms);

    public sealed record TelemetryRecentLogDto(
        string CreatedAt,
        string Feature,
        string Provider,
        string Model,
        long TotalTokens,
        int LatencyMs,
        bool IsSuccess,
        string? ErrorSummary);

    public sealed record OllamaRunningModelDto(
        string Name,
        double SizeMb,
        double SizeVramMb,
        string KeepAlive);

    public sealed record CloudProviderStatusDto(
        string Provider,
        string Label,
        bool HasKey,
        string ActiveModel);

    public sealed record TelemetryInfraDto(
        double DotnetRamMb,
        double DotnetGcHeapMb,
        double DotnetCpuPercent,
        string DotnetUptime,
        bool PythonOnline,
        int PythonLatencyMs,
        double PythonRamMb,
        int PythonThreads,
        int PythonIndexedJobs,
        int PythonInflight,
        bool OllamaOnline,
        int OllamaModelCount,
        string OllamaModel,
        List<OllamaRunningModelDto> OllamaRunningModels,
        List<CloudProviderStatusDto> CloudProviders);

    public sealed record TelemetryAlertDto(string Level, string Title, string Detail);

    public sealed record AiMonitorDashboardDto(
        string Range,
        string GeneratedAt,
        TelemetrySummaryDto Summary,
        List<TelemetryProviderRowDto> ByProvider,
        List<TelemetryFeatureRowDto> ByFeature,
        List<TelemetryTimelineBucketDto> Timeline,
        List<TelemetryRecentLogDto> RecentLogs,
        TelemetryInfraDto Infra,
        List<TelemetryAlertDto> Alerts);

    public interface ISystemTelemetryService
    {
        Task<AiMonitorDashboardDto> GetDashboardAsync(string range, CancellationToken ct = default);
    }

    /// <summary>
    /// Dịch vụ tổng hợp dữ liệu giám sát AI & tài nguyên hệ thống (ánh xạ từ SystemTelemetryService của hutech-it-open-day):
    /// - Thống kê 24h / 7d / 30d theo Provider/Model và Feature (số lượt, tỷ lệ lỗi, P50/P95 latency, token thật, chi phí USD).
    /// - Thu thập thông số .NET Process (RAM/GC/CPU/Uptime), ping AiMatchService (/metrics fallback /health) và Ollama (/api/tags + /api/ps).
    /// - Sinh cảnh báo tự động khi tỷ lệ lỗi > 10%, độ trễ P95 > 15s hoặc dịch vụ AI ngoại tuyến.
    /// </summary>
    public sealed class SystemTelemetryService : ISystemTelemetryService
    {
        private readonly AppDbContext _db;
        private readonly IHttpClientFactory _httpFactory;
        private readonly IEncryptionService _encryptionService;
        private readonly IConfiguration _config;

        public SystemTelemetryService(
            AppDbContext db,
            IHttpClientFactory httpFactory,
            IEncryptionService encryptionService,
            IConfiguration config)
        {
            _db = db;
            _httpFactory = httpFactory;
            _encryptionService = encryptionService;
            _config = config;
        }

        public async Task<AiMonitorDashboardDto> GetDashboardAsync(string range, CancellationToken ct = default)
        {
            string normRange = (range ?? "24h").Trim().ToLowerInvariant();
            if (normRange is not ("24h" or "7d" or "30d")) normRange = "24h";

            DateTime nowLocal = DateTime.Now;
            DateTime cutoff = normRange switch
            {
                "7d" => nowLocal.AddDays(-7),
                "30d" => nowLocal.AddDays(-30),
                _ => nowLocal.AddHours(-24)
            };

            string rangeLabel = normRange switch
            {
                "7d" => "7 ngày gần nhất",
                "30d" => "30 ngày gần nhất",
                _ => "24 giờ gần nhất"
            };

            var logs = await _db.AILogs
                .AsNoTracking()
                .Where(l => l.CreatedAt >= cutoff)
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync(ct);

            // 1. KPI Summary
            int totalCalls = logs.Count;
            int failedCalls = logs.Count(l => !l.IsSuccess);
            double errorRate = totalCalls > 0 ? Math.Round(failedCalls * 100.0 / totalCalls, 1) : 0.0;

            var latencies = logs.Where(l => l.LatencyMs.HasValue && l.LatencyMs.Value > 0)
                .Select(l => l.LatencyMs!.Value)
                .OrderBy(x => x)
                .ToList();
            int avgLatency = latencies.Count > 0 ? (int)Math.Round(latencies.Average()) : 0;
            int p50Latency = ComputePercentile(latencies, 50);
            int p95Latency = ComputePercentile(latencies, 95);

            long totalPrompt = logs.Sum(l => (long)(l.PromptTokens ?? 0));
            long totalComp = logs.Sum(l => (long)(l.CompletionTokens ?? 0));
            long totalTokens = logs.Sum(l =>
            {
                long split = (long)(l.PromptTokens ?? 0) + (l.CompletionTokens ?? 0);
                return split > 0 ? split : Math.Max(0, l.UsedTokens);
            });
            decimal totalCost = Math.Round(logs.Sum(l => l.EstimatedCostUsd ?? 0m), 6);

            var summary = new TelemetrySummaryDto(
                totalCalls, failedCalls, errorRate, avgLatency, p50Latency, p95Latency,
                totalPrompt, totalComp, totalTokens, totalCost);

            // 2. Group by Provider & Model
            var byProvider = logs
                .GroupBy(l => new
                {
                    Provider = string.IsNullOrWhiteSpace(l.ApiProvider) ? "Khác" : l.ApiProvider.Trim(),
                    Model = string.IsNullOrWhiteSpace(l.ModelName) ? "-" : l.ModelName.Trim()
                })
                .Select(g =>
                {
                    int c = g.Count();
                    int f = g.Count(x => !x.IsSuccess);
                    var gLat = g.Where(x => x.LatencyMs.HasValue && x.LatencyMs.Value > 0).Select(x => x.LatencyMs!.Value).ToList();
                    long pSum = g.Sum(x => (long)(x.PromptTokens ?? 0));
                    long cSum = g.Sum(x => (long)(x.CompletionTokens ?? 0));
                    long tSum = g.Sum(x =>
                    {
                        long split = (long)(x.PromptTokens ?? 0) + (x.CompletionTokens ?? 0);
                        return split > 0 ? split : Math.Max(0, x.UsedTokens);
                    });
                    return new TelemetryProviderRowDto(
                        g.Key.Provider,
                        g.Key.Model,
                        c,
                        f,
                        c > 0 ? Math.Round(f * 100.0 / c, 1) : 0.0,
                        pSum,
                        cSum,
                        tSum,
                        gLat.Count > 0 ? (int)Math.Round(gLat.Average()) : 0,
                        Math.Round(g.Sum(x => x.EstimatedCostUsd ?? 0m), 6));
                })
                .OrderByDescending(r => r.Calls)
                .ThenByDescending(r => r.TotalTokens)
                .ToList();

            // 3. Group by Feature (RequestType)
            var byFeature = logs
                .GroupBy(l => string.IsNullOrWhiteSpace(l.RequestType) ? "ai_call" : l.RequestType.Trim())
                .Select(g =>
                {
                    var gLat = g.Where(x => x.LatencyMs.HasValue && x.LatencyMs.Value > 0).Select(x => x.LatencyMs!.Value).ToList();
                    long tSum = g.Sum(x =>
                    {
                        long split = (long)(x.PromptTokens ?? 0) + (x.CompletionTokens ?? 0);
                        return split > 0 ? split : Math.Max(0, x.UsedTokens);
                    });
                    return new TelemetryFeatureRowDto(
                        g.Key,
                        g.Count(),
                        g.Count(x => !x.IsSuccess),
                        tSum,
                        gLat.Count > 0 ? (int)Math.Round(gLat.Average()) : 0);
                })
                .OrderByDescending(r => r.Calls)
                .ToList();

            // 4. Timeline buckets for Chart.js
            var timeline = BuildTimeline(logs, normRange, nowLocal);

            // 5. Recent 20 logs
            var recentLogs = logs.Take(20)
                .Select(l =>
                {
                    long split = (long)(l.PromptTokens ?? 0) + (l.CompletionTokens ?? 0);
                    return new TelemetryRecentLogDto(
                        l.CreatedAt.ToString("dd/MM HH:mm:ss"),
                        string.IsNullOrWhiteSpace(l.RequestType) ? "ai_call" : l.RequestType,
                        string.IsNullOrWhiteSpace(l.ApiProvider) ? "Khác" : l.ApiProvider,
                        string.IsNullOrWhiteSpace(l.ModelName) ? "-" : l.ModelName,
                        split > 0 ? split : Math.Max(0, l.UsedTokens),
                        l.LatencyMs ?? 0,
                        l.IsSuccess,
                        l.ErrorMessage);
                })
                .ToList();

            // 6. Infrastructure health
            var infra = await CollectInfraAsync(ct);

            // 7. Auto alerts
            var alerts = new List<TelemetryAlertDto>();
            if (totalCalls >= 5 && errorRate > 10.0)
            {
                alerts.Add(new TelemetryAlertDto(
                    "danger",
                    "Tỷ lệ lỗi AI cao",
                    $"Có {failedCalls}/{totalCalls} lượt lỗi ({errorRate}%) trong {rangeLabel}. Hãy kiểm tra API Key hoặc hạn mức hãng."));
            }
            if (p95Latency > 15000)
            {
                alerts.Add(new TelemetryAlertDto(
                    "warning",
                    "Độ trễ P95 vượt ngưỡng 15s",
                    $"Độ trễ P95 hiện tại là {p95Latency:N0} ms. Cân nhắc kéo hãng Cloud tốc độ cao (Groq) lên đầu thứ tự dự phòng."));
            }
            if (!infra.PythonOnline)
            {
                alerts.Add(new TelemetryAlertDto(
                    "danger",
                    "Python AiMatchService ngoại tuyến",
                    "Không kết nối được dịch vụ Embedding ONNX. Chấm ATS nhanh và So khớp CV sẽ tạm gián đoạn."));
            }
            bool ollamaSelected = infra.CloudProviders.Any(p => p.ActiveModel.Contains("Ollama", StringComparison.OrdinalIgnoreCase));
            if (ollamaSelected && !infra.OllamaOnline)
            {
                alerts.Add(new TelemetryAlertDto(
                    "warning",
                    "Ollama Local chưa sẵn sàng",
                    "Có Tier đang chọn Ollama Local nhưng không ping được cổng Ollama. Hãy bật dịch vụ Ollama hoặc đảm bảo bật Dự phòng Cloud AI."));
            }

            return new AiMonitorDashboardDto(
                rangeLabel,
                nowLocal.ToString("HH:mm:ss dd/MM/yyyy"),
                summary,
                byProvider,
                byFeature,
                timeline,
                recentLogs,
                infra,
                alerts);
        }

        private async Task<TelemetryInfraDto> CollectInfraAsync(CancellationToken ct)
        {
            // .NET Process metrics
            using var proc = Process.GetCurrentProcess();
            double ramMb = Math.Round(proc.WorkingSet64 / (1024d * 1024d), 1);
            double gcHeapMb = Math.Round(GC.GetTotalMemory(false) / (1024d * 1024d), 1);
            var uptimeSpan = DateTime.Now - proc.StartTime;
            if (uptimeSpan < TimeSpan.Zero) uptimeSpan = TimeSpan.Zero;
            string uptimeLabel = uptimeSpan.TotalDays >= 1
                ? $"{(int)uptimeSpan.TotalDays}d {uptimeSpan.Hours}h {uptimeSpan.Minutes}m"
                : $"{(int)uptimeSpan.TotalHours}h {uptimeSpan.Minutes}m {uptimeSpan.Seconds}s";
            double cpuPct = 0.0;
            if (uptimeSpan.TotalSeconds > 1)
            {
                cpuPct = Math.Round(
                    Math.Clamp((proc.TotalProcessorTime.TotalSeconds / (uptimeSpan.TotalSeconds * Math.Max(1, Environment.ProcessorCount))) * 100.0, 0.0, 100.0),
                    1);
            }

            var cfg = await _db.GeminiConfigs.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1, ct);
            var freeSpec = AiProviderCatalog.ParseModelSpec(cfg?.ModelName, isPro: false);
            var proSpec = AiProviderCatalog.ParseModelSpec(cfg?.ProModelName, isPro: true);

            // Ping Python AiMatchService & Ollama song song
            var pythonTask = ProbePythonAiAsync(ct);
            var ollamaTask = ProbeOllamaAsync(ct);
            await Task.WhenAll(pythonTask, ollamaTask);

            var py = pythonTask.Result;
            var ol = ollamaTask.Result;

            string activeOllamaLabel = freeSpec.Provider == AiProviderCatalog.Ollama
                ? freeSpec.ModelId
                : (proSpec.Provider == AiProviderCatalog.Ollama ? proSpec.ModelId : (ol.FirstModel ?? "-"));

            var cloudStatuses = BuildCloudStatuses(cfg, freeSpec, proSpec);

            return new TelemetryInfraDto(
                ramMb,
                gcHeapMb,
                cpuPct,
                uptimeLabel,
                py.Online,
                py.LatencyMs,
                py.RamMb,
                py.Threads,
                py.IndexedJobs,
                py.Inflight,
                ol.Online,
                ol.ModelCount,
                activeOllamaLabel,
                ol.RunningModels,
                cloudStatuses);
        }

        private List<CloudProviderStatusDto> BuildCloudStatuses(GeminiConfig? cfg, AiModelSelection freeSpec, AiModelSelection proSpec)
        {
            var items = new (string Key, string Label, string? EncKey, string? ConfigFallback)[]
            {
                (AiProviderCatalog.Gemini, "Google Gemini", cfg?.ApiKey, _config["Gemini:ApiKey"]),
                (AiProviderCatalog.Groq, "Groq Cloud", cfg?.GroqApiKey, _config["Groq:ApiKey"]),
                (AiProviderCatalog.DeepSeek, "DeepSeek", cfg?.DeepSeekApiKey, null),
                (AiProviderCatalog.Grok, "xAI Grok", cfg?.GrokApiKey, null),
                (AiProviderCatalog.Claude, "Anthropic Claude", cfg?.ClaudeApiKey, null)
            };

            var list = new List<CloudProviderStatusDto>(items.Length);
            foreach (var it in items)
            {
                string plain = string.Empty;
                if (!string.IsNullOrWhiteSpace(it.EncKey))
                {
                    try { plain = _encryptionService.Decrypt(it.EncKey); } catch { }
                }
                if (string.IsNullOrWhiteSpace(plain) && !string.IsNullOrWhiteSpace(it.ConfigFallback))
                {
                    plain = it.ConfigFallback.Trim();
                }

                var tags = new List<string>();
                if (freeSpec.Provider == it.Key) tags.Add($"FREE: {freeSpec.ModelId}");
                if (proSpec.Provider == it.Key) tags.Add($"PRO: {proSpec.ModelId}");
                string activeLabel = tags.Count > 0 ? string.Join(" · ", tags) : AiProviderCatalog.GetDefaultTestModel(it.Key);

                list.Add(new CloudProviderStatusDto(it.Key, it.Label, !string.IsNullOrWhiteSpace(plain), activeLabel));
            }
            return list;
        }

        private async Task<(bool Online, int LatencyMs, double RamMb, int Threads, int IndexedJobs, int Inflight)> ProbePythonAiAsync(CancellationToken ct)
        {
            string baseUrl = AppRuntimeHelper.GetPythonAiBaseUrl(_config).TrimEnd('/');
            var sw = Stopwatch.StartNew();
            try
            {
                using var client = _httpFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(3);
                using var resp = await client.GetAsync($"{baseUrl}/metrics", ct);
                if (resp.IsSuccessStatusCode)
                {
                    string body = await resp.Content.ReadAsStringAsync(ct);
                    sw.Stop();
                    var jo = JObject.Parse(body);
                    return (
                        true,
                        (int)sw.ElapsedMilliseconds,
                        jo["ram_mb"]?.Value<double?>() ?? 0.0,
                        jo["threads"]?.Value<int?>() ?? 0,
                        jo["jd_index_count"]?.Value<int?>() ?? 0,
                        jo["inflight_requests"]?.Value<int?>() ?? 0);
                }

                // Fallback sang /health nếu service Python bản cũ chưa có /metrics
                using var healthResp = await client.GetAsync($"{baseUrl}/health", ct);
                sw.Stop();
                if (!healthResp.IsSuccessStatusCode) return (false, (int)sw.ElapsedMilliseconds, 0.0, 0, 0, 0);
                string hBody = await healthResp.Content.ReadAsStringAsync(ct);
                var ho = JObject.Parse(hBody);
                return (true, (int)sw.ElapsedMilliseconds, 0.0, 0, ho["jd_index_count"]?.Value<int?>() ?? 0, 0);
            }
            catch
            {
                sw.Stop();
                return (false, (int)sw.ElapsedMilliseconds, 0.0, 0, 0, 0);
            }
        }

        private async Task<(bool Online, int ModelCount, string? FirstModel, List<OllamaRunningModelDto> RunningModels)> ProbeOllamaAsync(CancellationToken ct)
        {
            string baseUrl = AppRuntimeHelper.GetOllamaBaseUrl(_config).TrimEnd('/');
            bool enabled = _config.GetValue<bool>("Ollama:Enabled", true);
            if (!enabled) return (false, 0, null, new List<OllamaRunningModelDto>());

            try
            {
                using var client = _httpFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(3);
                using var tagsResp = await client.GetAsync($"{baseUrl}/api/tags", ct);
                if (!tagsResp.IsSuccessStatusCode) return (false, 0, null, new List<OllamaRunningModelDto>());

                string tagsBody = await tagsResp.Content.ReadAsStringAsync(ct);
                var tagsObj = JObject.Parse(tagsBody);
                var modelsArr = tagsObj["models"] as JArray;
                int count = modelsArr?.Count ?? 0;
                string? firstModel = modelsArr?.FirstOrDefault()?["name"]?.ToString();

                var running = new List<OllamaRunningModelDto>();
                try
                {
                    using var psResp = await client.GetAsync($"{baseUrl}/api/ps", ct);
                    if (psResp.IsSuccessStatusCode)
                    {
                        var psObj = JObject.Parse(await psResp.Content.ReadAsStringAsync(ct));
                        if (psObj["models"] is JArray psArr)
                        {
                            foreach (var m in psArr.OfType<JObject>())
                            {
                                string name = m["name"]?.ToString() ?? string.Empty;
                                double sizeMb = Math.Round((m["size"]?.Value<long?>() ?? 0) / (1024d * 1024d), 0);
                                double vramMb = Math.Round((m["size_vram"]?.Value<long?>() ?? 0) / (1024d * 1024d), 0);
                                string expiresRaw = m["expires_at"]?.ToString() ?? string.Empty;
                                string keepAlive = "-";
                                if (DateTimeOffset.TryParse(expiresRaw, out var exp))
                                {
                                    var diff = exp - DateTimeOffset.UtcNow;
                                    keepAlive = diff.TotalMinutes >= 1 ? $"còn {(int)Math.Ceiling(diff.TotalMinutes)}p" : "sắp giải phóng";
                                }
                                if (!string.IsNullOrWhiteSpace(name))
                                {
                                    running.Add(new OllamaRunningModelDto(name, sizeMb, vramMb, keepAlive));
                                }
                            }
                        }
                    }
                }
                catch { }

                return (true, count, firstModel, running);
            }
            catch
            {
                return (false, 0, null, new List<OllamaRunningModelDto>());
            }
        }

        private static List<TelemetryTimelineBucketDto> BuildTimeline(List<AILog> logs, string range, DateTime nowLocal)
        {
            var result = new List<TelemetryTimelineBucketDto>();
            if (range == "24h")
            {
                for (int i = 23; i >= 0; i--)
                {
                    var bucketStart = new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day, nowLocal.Hour, 0, 0).AddHours(-i);
                    var bucketEnd = bucketStart.AddHours(1);
                    var items = logs.Where(l => l.CreatedAt >= bucketStart && l.CreatedAt < bucketEnd).ToList();
                    result.Add(ToBucket(bucketStart.ToString("HH:00"), items));
                }
            }
            else
            {
                int days = range == "7d" ? 7 : 30;
                for (int i = days - 1; i >= 0; i--)
                {
                    var bucketStart = nowLocal.Date.AddDays(-i);
                    var bucketEnd = bucketStart.AddDays(1);
                    var items = logs.Where(l => l.CreatedAt >= bucketStart && l.CreatedAt < bucketEnd).ToList();
                    result.Add(ToBucket(bucketStart.ToString("dd/MM"), items));
                }
            }
            return result;
        }

        private static TelemetryTimelineBucketDto ToBucket(string label, List<AILog> items)
        {
            var lats = items.Where(x => x.LatencyMs.HasValue && x.LatencyMs.Value > 0)
                .Select(x => x.LatencyMs!.Value)
                .OrderBy(x => x)
                .ToList();
            long promptSum = items.Sum(x => (long)(x.PromptTokens ?? 0));
            long compSum = items.Sum(x => (long)(x.CompletionTokens ?? 0));
            if (promptSum == 0 && compSum == 0)
            {
                promptSum = items.Sum(x => (long)Math.Max(0, x.UsedTokens));
            }
            return new TelemetryTimelineBucketDto(
                label,
                items.Count,
                items.Count(x => !x.IsSuccess),
                promptSum,
                compSum,
                ComputePercentile(lats, 50),
                ComputePercentile(lats, 95));
        }

        public static int ComputePercentile(IReadOnlyList<int> sortedValues, int percentile)
        {
            if (sortedValues == null || sortedValues.Count == 0) return 0;
            if (sortedValues.Count == 1) return sortedValues[0];
            double pos = (Math.Clamp(percentile, 0, 100) / 100.0) * (sortedValues.Count - 1);
            int low = (int)Math.Floor(pos);
            int high = (int)Math.Ceiling(pos);
            if (low == high) return sortedValues[low];
            double weight = pos - low;
            return (int)Math.Round(sortedValues[low] * (1.0 - weight) + sortedValues[high] * weight);
        }
    }
}
