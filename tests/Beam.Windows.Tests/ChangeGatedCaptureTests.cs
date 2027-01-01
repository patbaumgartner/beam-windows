using Beam.Core.Display;
using Beam.Windows.Display;

namespace Beam.Windows.Tests;

public class ChangeGatedCaptureTests
{
    private sealed class ManualTime : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Advance(TimeSpan by) => _ticks += by.Ticks;
    }

    private readonly ManualTime _time = new();
    private byte[]? _raw = [1];
    private int _captures;
    private bool _fail;

    private ChangeGatedCapture Create() => new(
        () =>
        {
            _captures++;
            return _fail
                ? throw new InvalidOperationException("transient")
                : new ConnectionSnapshot([], DateTimeOffset.UnixEpoch, (uint)_captures);
        },
        () => _raw,
        TimeSpan.FromSeconds(2),
        _time);

    [Fact]
    public void UnchangedConfiguration_ReusesTheSnapshot_UntilItIsTooOld()
    {
        ChangeGatedCapture gate = Create();
        ConnectionSnapshot first = gate.Capture();

        _raw = [1]; // equal content, new array
        _time.Advance(TimeSpan.FromMilliseconds(1999));
        Assert.Same(first, gate.Capture());

        _time.Advance(TimeSpan.FromMilliseconds(1)); // DPI is not in the raw data
        Assert.NotSame(first, gate.Capture());
        Assert.Equal(2, _captures);
    }

    [Fact]
    public void ChangedConfiguration_IsCapturedAtOnce()
    {
        ChangeGatedCapture gate = Create();
        gate.Capture();

        _raw = [2];
        gate.Capture();

        Assert.Equal(2, _captures);
    }

    [Fact]
    public void UnreadableConfiguration_AlwaysCaptures()
    {
        ChangeGatedCapture gate = Create();
        _raw = null;

        gate.Capture();
        gate.Capture();

        Assert.Equal(2, _captures);
    }

    [Fact]
    public void FailedCapture_IsRetried_NotServedStale()
    {
        ChangeGatedCapture gate = Create();
        gate.Capture();

        _raw = [2];
        _fail = true;
        Assert.Throws<InvalidOperationException>(gate.Capture);
        _raw = [1]; // back to the configuration seen before the failure
        Assert.Throws<InvalidOperationException>(gate.Capture);

        _fail = false;
        gate.Capture();
        Assert.Equal(4, _captures);
    }

    /// <summary>Read-only against the real machine: two reads at rest must be identical.</summary>
    [Fact]
    public void RawConfiguration_IsStableAtRest() =>
        Assert.Equal(ChangeGatedCapture.ReadRawConfiguration(), ChangeGatedCapture.ReadRawConfiguration());
}
