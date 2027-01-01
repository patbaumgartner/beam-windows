using System.Diagnostics;
using Beam.Core.Diagnostics;
using Beam.Core.Display;
using Beam.Core.Ports;
using Beam.Core.Stats;

namespace Beam.Windows.Display;

/// <summary>
/// Background monitor that detects display connect/disconnect/topology changes and raises
/// <see cref="Changed"/> within about one poll interval. Production capture is the display
/// inventory; tests inject a scripted capture to measure detection latency.
/// </summary>
/// <remarks>
/// <see cref="Latency"/> summarises the most recent changes. Each sample is the time since
/// the previous unchanged capture started, i.e. the longest the change can have gone
/// unnoticed. The S5 acceptance bar is p95 ≤ 1.5s; worst case is one poll interval plus the
/// cost of two captures, so a 250 ms cadence comfortably clears it.
/// </remarks>
public sealed class DisplayMonitor : IDisplayChangeSource, IDisposable
{
    private readonly Func<ConnectionSnapshot> _capture;
    private readonly TimeSpan _pollInterval;
    /// <summary>Latency samples kept; the tray runs for weeks, so this must be bounded.</summary>
    public const int MaxLatencySamples = 100;

    private readonly Queue<double> _latencySamplesMs = new();
    private readonly object _sync = new();
    private readonly CancellationTokenSource _cts = new();

    private ConnectionSnapshot? _last;
    private long _lastCaptureStart;
    private int _consecutiveFailures;
    private Task? _loop;
    private bool _disposed;
    private LatencySummary _latency = new(0, null, 0, null);

    /// <summary>Fired when a change is detected. First raise has <paramref name="previous"/> null.</summary>
    public event Action<ConnectionSnapshot?, ConnectionSnapshot>? Changed;

    /// <summary>Raises with the latest latency summary after each change.</summary>
    public event Action<LatencySummary>? LatencyUpdated;

    public DisplayMonitor(Func<ConnectionSnapshot> capture, TimeSpan pollInterval)
    {
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _pollInterval = pollInterval > TimeSpan.Zero ? pollInterval : TimeSpan.FromMilliseconds(250);
    }

    /// <summary>Current snapshot captured at construction.</summary>
    public ConnectionSnapshot? Current { get; private set; }

    /// <summary>Runs until <see cref="Dispose"/>. Idempotent.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_sync)
        {
            if (_loop is not null)
            {
                return;
            }

            _lastCaptureStart = Stopwatch.GetTimestamp();
            try
            {
                _last = _capture();
            }
            catch (Exception ex)
            {
                // A transient capture failure at startup (display config in flux, driver
                // hiccup, dock re-enumerating) must not kill the monitor: start with no
                // baseline and let the loop establish one on the first successful poll.
                _last = null;
                ReportCaptureFailure(ex);
            }

            Current = _last;

            _loop = Task.Run(() => LoopAsync(_cts.Token));
        }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_pollInterval, ct).ConfigureAwait(false);

                // Capture state under the lock, then invoke callbacks outside it so a
                // callback that reads Latency/Current (or captures again) cannot deadlock.
                ConnectionSnapshot? previous;
                ConnectionSnapshot? current;
                LatencySummary latency;
                Action<ConnectionSnapshot?, ConnectionSnapshot>? onChanged;
                Action<LatencySummary>? onLatency;
                lock (_sync)
                {
                    long previousCaptureStart = _lastCaptureStart;
                    long captureStart = Stopwatch.GetTimestamp();
                    try
                    {
                        current = _capture();
                    }
                    catch (Exception ex)
                    {
                        // A transient capture failure must not kill the monitor; keep polling.
                        ReportCaptureFailure(ex);
                        continue;
                    }

                    _lastCaptureStart = captureStart;
                    ReportCaptureSuccess();
                    if (_last is null)
                    {
                        // If Start's first capture failed, the first successful poll is
                        // the baseline for both diffing and the public Current property.
                        _last = current;
                        Current = current;
                        continue;
                    }

                    if (current.SameConfiguration(_last))
                    {
                        _last = current;
                        continue;
                    }

                    if (_latencySamplesMs.Count == MaxLatencySamples)
                    {
                        _latencySamplesMs.Dequeue();
                    }

                    _latencySamplesMs.Enqueue(Stopwatch.GetElapsedTime(previousCaptureStart).TotalMilliseconds);
                    _latency = LatencySummary.Of(_latencySamplesMs);

                    previous = Current;
                    _last = current;
                    Current = current;
                    latency = _latency;
                    onChanged = Changed;
                    onLatency = LatencyUpdated;
                }

                // Stop() may have been called while this capture was in flight. Once it has
                // returned, no further callbacks may fire.
                if (ct.IsCancellationRequested)
                {
                    break;
                }

                onChanged?.Invoke(previous, current);
                onLatency?.Invoke(latency);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                // A throwing subscriber must not kill the monitor either.
                Log.Exception(ex, "Monitor", ("operation", "changed-callback"));
            }
        }
    }

    /// <summary>Logs the first failure of a streak only: at four polls a second, more is noise.</summary>
    private void ReportCaptureFailure(Exception ex)
    {
        if (++_consecutiveFailures == 1)
        {
            Log.Warn("Display capture failed — retrying on every poll", "Monitor", ("error", ex.Message));
        }
    }

    private void ReportCaptureSuccess()
    {
        if (_consecutiveFailures > 0)
        {
            Log.Info("Display capture recovered", "Monitor", ("failedPolls", _consecutiveFailures));
            _consecutiveFailures = 0;
        }
    }

    /// <summary>Latest latency summary.</summary>
    public LatencySummary Latency
    {
        get { lock (_sync) return _latency; }
    }

    /// <summary>Stops watching. Idempotent and terminal: a stopped monitor cannot restart.</summary>
    public void Stop()
    {
        if (_disposed || _cts.IsCancellationRequested)
        {
            return;
        }

        _cts.Cancel();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop();
        _disposed = true;
        _cts.Dispose();
    }
}
