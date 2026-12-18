using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DoAnCS.Services
{
    /// <summary>
    /// Cổng điều phối luồng đồng thời cho Ollama Local (SemaphoreSlim)
    /// Giúp chống treo hàng đợi khi nhiều người dùng gọi LLM cùng lúc và kích hoạt dự phòng Groq tức thì.
    /// </summary>
    public interface IOllamaConcurrencyGate
    {
        int MaxConcurrentRequests { get; }
        int QueueWaitTimeoutSeconds { get; }
        int CurrentAvailableSlots { get; }
        Task<IDisposable?> TryAcquireAsync(CancellationToken cancellationToken = default);
    }

    public sealed class OllamaConcurrencyGate : IOllamaConcurrencyGate, IDisposable
    {
        private readonly SemaphoreSlim _semaphore;
        private readonly ILogger<OllamaConcurrencyGate>? _logger;
        private readonly TimeSpan _queueWaitTimeout;

        public int MaxConcurrentRequests { get; }
        public int QueueWaitTimeoutSeconds { get; }
        public int CurrentAvailableSlots => _semaphore.CurrentCount;

        public OllamaConcurrencyGate(IConfiguration? configuration = null, ILogger<OllamaConcurrencyGate>? logger = null)
        {
            _logger = logger;
            int configuredMax = configuration?.GetValue<int>("Ollama:MaxConcurrentRequests", 2) ?? 2;
            int configuredWaitSec = configuration?.GetValue<int>("Ollama:QueueWaitTimeoutSeconds", 6) ?? 6;

            MaxConcurrentRequests = Math.Clamp(configuredMax, 1, 6);
            QueueWaitTimeoutSeconds = Math.Clamp(configuredWaitSec, 1, 30);
            _queueWaitTimeout = TimeSpan.FromSeconds(QueueWaitTimeoutSeconds);
            _semaphore = new SemaphoreSlim(MaxConcurrentRequests, MaxConcurrentRequests);
        }

        // Constructor nội bộ phục vụ unit test với độ trễ mili-giây chính xác
        public OllamaConcurrencyGate(int maxConcurrentRequests, TimeSpan queueWaitTimeout, ILogger<OllamaConcurrencyGate>? logger = null)
        {
            _logger = logger;
            MaxConcurrentRequests = Math.Clamp(maxConcurrentRequests, 1, 16);
            QueueWaitTimeoutSeconds = Math.Max(1, (int)Math.Ceiling(queueWaitTimeout.TotalSeconds));
            _queueWaitTimeout = queueWaitTimeout < TimeSpan.FromMilliseconds(10)
                ? TimeSpan.FromMilliseconds(10)
                : queueWaitTimeout;
            _semaphore = new SemaphoreSlim(MaxConcurrentRequests, MaxConcurrentRequests);
        }

        public async Task<IDisposable?> TryAcquireAsync(CancellationToken cancellationToken = default)
        {
            bool acquired = await _semaphore.WaitAsync(_queueWaitTimeout, cancellationToken);
            if (!acquired)
            {
                _logger?.LogWarning(
                    "[OllamaConcurrencyGate] Ollama Local đang bận ({Max} luồng song song đã đầy sau {WaitMs}ms), từ chối nhanh để chuyển nhánh dự phòng.",
                    MaxConcurrentRequests,
                    (int)_queueWaitTimeout.TotalMilliseconds);
                return null;
            }

            return new SlotLease(_semaphore);
        }

        public void Dispose()
        {
            _semaphore.Dispose();
        }

        private sealed class SlotLease : IDisposable
        {
            private SemaphoreSlim? _semaphore;

            public SlotLease(SemaphoreSlim semaphore)
            {
                _semaphore = semaphore;
            }

            public void Dispose()
            {
                var sem = Interlocked.Exchange(ref _semaphore, null);
                sem?.Release();
            }
        }
    }
}
