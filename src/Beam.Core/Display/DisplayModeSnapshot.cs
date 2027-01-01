namespace Beam.Core.Display;

/// <summary>One display source mode captured before Beam changed it.</summary>
/// <param name="GdiName">The source's GDI device name.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Frequency">Refresh rate in Hz.</param>
/// <param name="Mirrored">
/// True when the desktop was duplicated at the time, so a restore returns to Duplicate.
/// </param>
public sealed record DisplayModeSnapshot(
    string GdiName, uint Width, uint Height, uint Frequency, bool Mirrored = false);
