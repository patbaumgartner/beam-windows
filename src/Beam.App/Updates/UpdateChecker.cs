using Beam.Core.Diagnostics;
using Beam.Core.Updates;

namespace Beam.App.Updates;

/// <summary>
/// Looks for a newer release once a day while the user allows it. It only reports: nothing is
/// downloaded or installed, and a failed check is silent apart from the log.
/// </summary>
public sealed class UpdateChecker : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);

    private readonly Version _current;
    private readonly Func<bool> _isEnabled;
    private readonly Func<CancellationToken, Task<string?>> _fetchLatestTag;
    private readonly CancellationTokenSource _stop = new();
    private Version? _available;
    private bool _wasEnabled;

    public UpdateChecker(Version current, Func<bool> isEnabled, Func<CancellationToken, Task<string?>> fetchLatestTag)
    {
        _current = current ?? throw new ArgumentNullException(nameof(current));
        _isEnabled = isEnabled ?? throw new ArgumentNullException(nameof(isEnabled));
        _fetchLatestTag = fetchLatestTag ?? throw new ArgumentNullException(nameof(fetchLatestTag));
        _wasEnabled = isEnabled();
    }

    /// <summary>The newer release, or null when there is none or checking is turned off.</summary>
    public Version? Available => _isEnabled() ? Volatile.Read(ref _available) : null;

    /// <summary>Starts the daily loop. The delay keeps the check clear of sign-in and a first apply.</summary>
    public void Start(TimeSpan initialDelay) => _ = Task.Run(async () =>
    {
        try
        {
            await Task.Delay(initialDelay, _stop.Token).ConfigureAwait(false);
            while (true)
            {
                bool ok = await CheckAsync().ConfigureAwait(false);
                await Task.Delay(ok ? Interval : RetryInterval, _stop.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Beam is closing.
        }
    });

    /// <summary>Checks at once when the user has just turned the setting on.</summary>
    public void OnSettingsChanged()
    {
        bool enabled = _isEnabled();
        if (enabled && !_wasEnabled)
        {
            _ = CheckAsync();
        }

        _wasEnabled = enabled;
    }

    /// <summary>Runs one check. Returns false when it failed and is worth retrying soon.</summary>
    public async Task<bool> CheckAsync()
    {
        if (!_isEnabled())
        {
            return true;
        }

        try
        {
            string? tag = await _fetchLatestTag(_stop.Token).ConfigureAwait(false);
            Version? newer = ReleaseTag.NewerThan(_current, tag);
            Volatile.Write(ref _available, newer);
            Log.Info("Update check finished", "Update",
                ("updateAvailable", newer?.ToString() ?? "none"));
            return true;
        }
        catch (Exception ex)
        {
            // Offline is normal for a laptop on stage; keep whatever was known before.
            Log.Info("Update check did not complete", "Update", ("reason", ex.GetType().Name));
            return false;
        }
    }

    public void Dispose() => _stop.Cancel();
}
