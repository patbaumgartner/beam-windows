using System.Runtime.InteropServices;
using Beam.Core.Display;
using static Beam.Windows.Display.DisplayNative;

namespace Beam.Windows.Display;

/// <summary>
/// Makes frequent polling cheap. A full capture (names, EDID, DPI, topology id) costs
/// several milliseconds; the raw path and mode arrays cost a fraction of one. So the raw
/// arrays are compared on every poll, and the full capture runs only when they changed or
/// when the last one is older than <c>maxAge</c>, which picks up DPI-only changes.
/// </summary>
public sealed class ChangeGatedCapture
{
    /// <summary>How late a DPI-only change may be noticed. Connects are never delayed.</summary>
    public static readonly TimeSpan DefaultMaxAge = TimeSpan.FromSeconds(2);

    private readonly Func<ConnectionSnapshot> _capture;
    private readonly Func<byte[]?> _fingerprint;
    private readonly TimeSpan _maxAge;
    private readonly TimeProvider _time;

    private ConnectionSnapshot? _last;
    private byte[]? _lastFingerprint;
    private long _lastCapturedAt;

    public ChangeGatedCapture()
        : this(DisplayInventory.Capture, ReadRawConfiguration, DefaultMaxAge, TimeProvider.System)
    {
    }

    internal ChangeGatedCapture(
        Func<ConnectionSnapshot> capture,
        Func<byte[]?> fingerprint,
        TimeSpan maxAge,
        TimeProvider time)
    {
        _capture = capture;
        _fingerprint = fingerprint;
        _maxAge = maxAge;
        _time = time;
    }

    /// <summary>The current snapshot. Not thread-safe; <see cref="DisplayMonitor"/> serialises calls.</summary>
    public ConnectionSnapshot Capture()
    {
        // Read before the capture: a change in between then differs on the next poll.
        byte[]? fingerprint = _fingerprint();
        if (_last is not null
            && fingerprint is not null
            && _lastFingerprint is not null
            && fingerprint.AsSpan().SequenceEqual(_lastFingerprint)
            && _time.GetElapsedTime(_lastCapturedAt) < _maxAge)
        {
            return _last;
        }

        _last = null; // a failing capture must be retried on the next poll, not served stale
        ConnectionSnapshot snapshot = _capture();
        _lastFingerprint = fingerprint;
        _lastCapturedAt = _time.GetTimestamp();
        return _last = snapshot;
    }

    /// <summary>The raw active configuration, or null when Windows cannot report it right now.</summary>
    internal static byte[]? ReadRawConfiguration()
    {
        const uint flags = QdcOnlyActivePaths | QdcVirtualModeAware;
        if (GetDisplayConfigBufferSizes(flags, out uint pathCount, out uint modeCount) != ErrorSuccess)
        {
            return null;
        }

        var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
        if (QueryDisplayConfig(flags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != ErrorSuccess)
        {
            return null;
        }

        return
        [
            .. MemoryMarshal.AsBytes(paths.AsSpan(0, (int)pathCount)),
            .. MemoryMarshal.AsBytes(modes.AsSpan(0, (int)modeCount)),
        ];
    }
}
