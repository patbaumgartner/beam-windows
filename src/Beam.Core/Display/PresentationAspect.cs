namespace Beam.Core.Display;

/// <summary>
/// Decides which shape the presentation source should have: the projector's own. Most
/// projectors are 16:9, but forcing 16:9 onto a 16:10 (WUXGA) or 4:3 one would create the
/// very bars Beam exists to remove.
/// </summary>
public static class PresentationAspect
{
    /// <summary>
    /// The native mode to match: the first external 16:9 one, otherwise the first external
    /// that reports any. Null when no external display reports a native mode (assume 16:9).
    /// </summary>
    public static DisplayMode? NativeModeOf(IEnumerable<DisplayPath> activePaths)
    {
        ArgumentNullException.ThrowIfNull(activePaths);

        List<DisplayMode> natives = activePaths
            .Where(p => !p.Target.IsInternal)
            .Select(p => p.Target.NativeMode)
            .OfType<DisplayMode>()
            .Where(m => m.Width > 0 && m.Height > 0)
            .ToList();
        return natives.FirstOrDefault(m => AspectRatio.Classify(m) == AspectKind.SixteenNine)
            ?? natives.FirstOrDefault();
    }

    /// <summary>True when <paramref name="mode"/> has the native shape, or 16:9 when it is unknown.</summary>
    public static bool Matches(DisplayMode mode, DisplayMode? native)
    {
        ArgumentNullException.ThrowIfNull(mode);
        return native is null || native.Height == 0 || AspectRatio.Classify(native) == AspectKind.SixteenNine
            ? AspectRatio.Classify(mode) == AspectKind.SixteenNine
            : mode.Height != 0 && !AspectRatio.Mismatch(mode.Width, mode.Height, native.Width, native.Height);
    }

    /// <summary>
    /// True when a source mode is an acceptable result of an apply. 16:9 is always accepted:
    /// it is the fallback when the source has no mode in the projector's shape.
    /// </summary>
    public static bool IsAcceptable(DisplayMode mode, DisplayMode? native) =>
        Matches(mode, native) || AspectRatio.Classify(mode) == AspectKind.SixteenNine;
}
