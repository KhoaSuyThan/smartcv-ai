using DoAnCS.Services;
using Xunit;

namespace DoAnCS.Tests;

public class OllamaConcurrencyGateTests
{
    [Fact]
    public async Task TryAcquireAsync_LimitsConcurrentSlotsAndFastFailsOverflow()
    {
        using var gate = new OllamaConcurrencyGate(maxConcurrentRequests: 2, queueWaitTimeout: TimeSpan.FromMilliseconds(120));

        var lease1 = await gate.TryAcquireAsync();
        var lease2 = await gate.TryAcquireAsync();
        Assert.NotNull(lease1);
        Assert.NotNull(lease2);
        Assert.Equal(0, gate.CurrentAvailableSlots);

        // Request thứ 3 khi cả 2 slot đang bận phải trả null nhanh (~120ms) thay vì treo hàng đợi
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var overflowLease = await gate.TryAcquireAsync();
        sw.Stop();

        Assert.Null(overflowLease);
        Assert.True(sw.ElapsedMilliseconds < 1500, $"Timeout chờ slot quá lâu: {sw.ElapsedMilliseconds}ms");

        // Giải phóng 1 slot -> request mới vào được ngay
        lease1!.Dispose();
        Assert.Equal(1, gate.CurrentAvailableSlots);

        var lease3 = await gate.TryAcquireAsync();
        Assert.NotNull(lease3);
        Assert.Equal(0, gate.CurrentAvailableSlots);

        // Dispose lặp lại không được giải phóng dư slot
        lease1.Dispose();
        Assert.Equal(0, gate.CurrentAvailableSlots);

        lease2!.Dispose();
        lease3!.Dispose();
        Assert.Equal(2, gate.CurrentAvailableSlots);
    }

    [Fact]
    public async Task TryAcquireAsync_TenParallelRequests_NeverExceedMaxConcurrency()
    {
        using var gate = new OllamaConcurrencyGate(maxConcurrentRequests: 2, queueWaitTimeout: TimeSpan.FromMilliseconds(80));
        int active = 0;
        int peakActive = 0;
        int acquiredCount = 0;
        int rejectedCount = 0;

        var tasks = Enumerable.Range(0, 10).Select(async _ =>
        {
            using var lease = await gate.TryAcquireAsync();
            if (lease == null)
            {
                Interlocked.Increment(ref rejectedCount);
                return;
            }

            int now = Interlocked.Increment(ref active);
            Interlocked.Increment(ref acquiredCount);
            while (true)
            {
                int prev = Volatile.Read(ref peakActive);
                if (now <= prev || Interlocked.CompareExchange(ref peakActive, now, prev) == prev) break;
            }

            await Task.Delay(180);
            Interlocked.Decrement(ref active);
        });

        await Task.WhenAll(tasks);

        Assert.True(peakActive <= 2, $"Peak concurrency vượt quá giới hạn: {peakActive}");
        Assert.Equal(2, acquiredCount);
        Assert.Equal(8, rejectedCount);
        Assert.Equal(2, gate.CurrentAvailableSlots);
    }
}
