using System.Runtime.InteropServices;
using Beam.Core.Ports;

namespace Beam.Windows.Extras;

/// <summary>
/// Turns Windows Do Not Disturb (Focus Assist) on while presenting, so no popup lands on
/// the projector. Best-effort: nothing here throws, and writes are verified by re-reading.
/// </summary>
/// <remarks>
/// Uses the shell's own <c>IQuietHoursSettings</c>, which applies immediately. It is
/// undocumented, so an unavailable interface reads as "unknown" and the extra is skipped.
/// The per-user registry values (<c>NOC_GLOBAL_SETTING_TOASTS_ENABLED</c>,
/// <c>ToastEnabled</c>) are deliberately not used: Windows does not pick up changes to
/// them in a running session.
/// </remarks>
public sealed class DndController : IDndController
{
    /// <summary>Do Not Disturb off: every notification is shown.</summary>
    public const string OffProfile = "Microsoft.QuietHoursProfile.Unrestricted";

    /// <summary>Do Not Disturb on: only the user's priority notifications are shown.</summary>
    public const string PriorityOnlyProfile = "Microsoft.QuietHoursProfile.PriorityOnly";

    [ComImport]
    [Guid("F53321FA-34F8-4B7F-B9A3-361877CB94CF")] // CLSID_QuietHoursSettings
    private class QuietHoursSettingsClass
    {
    }

    [ComImport]
    [Guid("6BFF4732-81EC-4FFB-AE67-B6C1BC29631F")] // IID_IQuietHoursSettings
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IQuietHoursSettings
    {
        // Only the first two vtable slots are used; later methods are not declared.
        [PreserveSig]
        int GetUserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] out string? profileId);

        [PreserveSig]
        int SetUserSelectedProfile([MarshalAs(UnmanagedType.LPWStr)] string profileId);
    }

    /// <inheritdoc />
    public bool? SnapshotToastsEnabled()
    {
        try
        {
            return WithSettings(static settings =>
                settings.GetUserSelectedProfile(out string? profile) == 0 ? ToastsEnabledIn(profile) : null);
        }
        catch
        {
            // Interface unavailable = unknown; the caller treats null as "do not touch".
            return null;
        }
    }

    /// <inheritdoc />
    public bool SetToastsEnabled(bool enabled)
    {
        try
        {
            string profile = enabled ? OffProfile : PriorityOnlyProfile;
            return WithSettings(settings => settings.SetUserSelectedProfile(profile) == 0)
                && SnapshotToastsEnabled() == enabled; // verify the write by re-reading
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Maps a profile id to "are notifications shown"; null when there is no profile.</summary>
    internal static bool? ToastsEnabledIn(string? profile) =>
        string.IsNullOrEmpty(profile)
            ? null
            : string.Equals(profile, OffProfile, StringComparison.OrdinalIgnoreCase);

    private static T WithSettings<T>(Func<IQuietHoursSettings, T> action)
    {
        var settings = (IQuietHoursSettings)new QuietHoursSettingsClass();
        try
        {
            return action(settings);
        }
        finally
        {
            Marshal.ReleaseComObject(settings);
        }
    }
}
