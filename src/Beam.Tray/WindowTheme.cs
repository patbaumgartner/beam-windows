using System.Windows;

namespace Beam.Tray;

/// <summary>Gives Beam's WPF windows the Windows 11 look, following the system's light or dark setting.</summary>
internal static class WindowTheme
{
    public static void Apply(Window window)
    {
#pragma warning disable WPF0001 // ThemeMode is marked experimental; only this line depends on it.
        window.ThemeMode = ThemeMode.System;
#pragma warning restore WPF0001
    }
}
