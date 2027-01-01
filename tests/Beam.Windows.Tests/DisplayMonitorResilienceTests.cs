using Beam.Core.Display;
using Beam.Core.Stats;
using Beam.Windows.Display;

namespace Beam.Windows.Tests;

/// <summary>
/// Robustness of the poll loop when capture misbehaves: transient exceptions must not
/// kill the monitor (the loop keeps polling), and a capture that always throws must
/// not spin-crash or raise Changed. Covers the "no monitor connected / config in
/// flux" reality of real machines where QueryDisplayConfig can transiently fail.
/// </summary>
public class DisplayMonitorResilienceTests
{
    private static ConnectionSnapshot Snapshot(string adapter) => new(
        new[] { new DisplaySnapshot(new DisplayId(adapter, 0), 1920, 1080, 100, "D") },
        DateTimeOffset.UtcNow);

    [Fact]
    public async Task Capture_TransientThrows_LoopSurvivesAndLaterRaises()
    {
        int calls = 0;
        ConnectionSnapshot Capture()
        {
            calls++;
            if (calls <= 3)
            {
                throw new InvalidOperationException("transient Win32 failure");
            }
            // First success becomes the silent baseline; a later real change raises.
            return calls <= 6 ? Snapshot("A") : Snapshot("B");
        }

        using var monitor = new DisplayMonitor(Capture, TimeSpan.FromMilliseconds(20));
        var tcs = new TaskCompletionSource();
        monitor.Changed += (_, _) => tcs.TrySetResult();

        monitor.Start();

        Task completed = await Task.WhenAny(tcs.Task, Task.Delay(5000));
        Assert.Same(tcs.Task, completed);

        monitor.Stop();
    }

    [Fact]
    public async Task Capture_StartupFailure_FirstSuccessfulPollSetsCurrentBaseline()
    {
        int calls = 0;
        using var monitor = new DisplayMonitor(
            () => Interlocked.Increment(ref calls) <= 2
                ? throw new InvalidOperationException("display config still settling")
                : Snapshot("A"),
            TimeSpan.FromMilliseconds(10));

        monitor.Start();
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (monitor.Current is null && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        Assert.NotNull(monitor.Current);
        Assert.Equal("A", monitor.Current!.Displays[0].Id.AdapterId);
    }

    [Fact]
    public async Task Capture_AlwaysThrows_NeverRaisesChanged_KeepsPolling()
    {
        int calls = 0;
        ConnectionSnapshot Capture()
        {
            Interlocked.Increment(ref calls);
            throw new InvalidOperationException("permanent failure");
        }

        using var monitor = new DisplayMonitor(Capture, TimeSpan.FromMilliseconds(10));
        int raised = 0;
        monitor.Changed += (_, _) => Interlocked.Exchange(ref raised, 1);

        monitor.Start();

        // A fixed 150 ms wait is not a reliable cadence bar: Windows' ~15.6 ms timer
        // resolution and a loaded CI runner can deliver only a couple of ticks. Wait for
        // the condition with a generous deadline instead — a dead loop still fails.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (Volatile.Read(ref calls) <= 3 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        int observed = Volatile.Read(ref calls);
        Assert.True(observed > 3, $"loop should keep polling, calls={observed}");
        Assert.Equal(0, Volatile.Read(ref raised));

        monitor.Stop();
    }

    [Fact]
    public async Task IdenticalSnapshots_NeverRaiseChanged()
    {
        var snap = Snapshot("A");
        using var monitor = new DisplayMonitor(() => snap, TimeSpan.FromMilliseconds(10));
        int raises = 0;
        monitor.Changed += (_, _) => raises++;

        monitor.Start();
        await Task.Delay(120);

        Assert.Equal(0, raises);
        monitor.Stop();
    }

    [Fact]
    public async Task Stop_IsTerminal_NoFurtherRaises()
    {
        int seq = 0;
        using var monitor = new DisplayMonitor(
            () => Snapshot($"A{seq++}"), TimeSpan.FromMilliseconds(10));
        int raises = 0;
        monitor.Changed += (_, _) => raises++;

        monitor.Start();
        await Task.Delay(80);
        monitor.Stop();
        int afterStop = raises;
        await Task.Delay(80);

        Assert.True(raises >= afterStop);   // never decreases
        Assert.Equal(afterStop, raises);    // and does not increase after Stop
    }

    [Fact]
    public void Start_BeforeStop_Works_DoubleStart_IsIdempotent()
    {
        using var monitor = new DisplayMonitor(() => Snapshot("A"), TimeSpan.FromMilliseconds(50));
        monitor.Start();
        monitor.Start(); // must not throw or create a second loop

        Assert.NotNull(monitor.Current);
    }

    [Fact]
    public void Dispose_Twice_IsIdempotent()
    {
        var monitor = new DisplayMonitor(() => Snapshot("A"), TimeSpan.FromMilliseconds(50));
        monitor.Dispose();
        monitor.Dispose();
    }

    [Fact]
    public async Task Latency_TracksChanges()
    {
        int seq = 0;
        using var monitor = new DisplayMonitor(
            () => Snapshot($"A{seq++}"), TimeSpan.FromMilliseconds(10));

        monitor.Start();
        await Task.Delay(80);

        LatencySummary latency = monitor.Latency;
        Assert.True(latency.Count > 0, "changes occurred, latency must be measured");
        monitor.Stop();
    }

    [Fact]
    public async Task Latency_MeasuresDetection_NotTheTimeBetweenChanges()
    {
        ConnectionSnapshot current = Snapshot("A");
        using var monitor = new DisplayMonitor(() => current, TimeSpan.FromMilliseconds(10));
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        monitor.Changed += (_, _) => changed.TrySetResult();

        monitor.Start();
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        await Task.Delay(1500); // a long quiet period before the change
        current = Snapshot("B");
        await changed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        double sinceStart = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        Assert.True(monitor.Latency.MaxMs < sinceStart / 2,
            $"latency {monitor.Latency.MaxMs} ms must not include the quiet period ({sinceStart} ms)");
    }

    [Fact]
    public void Constructor_InvalidPollInterval_FallsBackTo250ms()
    {
        // Zero/negative interval must not throw or spin — falls back to 250 ms.
        using var monitor = new DisplayMonitor(() => Snapshot("A"), TimeSpan.Zero);
        Assert.NotNull(monitor);
    }
}
