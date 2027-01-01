using System.Windows;
using System.Windows.Forms.Integration;

namespace Beam.Tray;

/// <summary>
/// Shows one WPF window at a time from the WinForms message loop: the first request
/// creates it, later requests bring the open one to the front.
/// </summary>
internal sealed class SingleWindow
{
    private readonly Func<Window> _create;
    private Window? _window;

    public SingleWindow(Func<Window> create) => _create = create;

    public void ShowOrActivate()
    {
        if (_window is not null)
        {
            if (_window.WindowState == WindowState.Minimized)
            {
                _window.WindowState = WindowState.Normal;
            }

            _window.Activate();
            return;
        }

        Window window = _create();
        window.Closed += (_, _) => _window = null;

        // Without this, a modeless WPF window hosted by a WinForms loop never receives
        // typed characters, so its text boxes look dead.
        ElementHost.EnableModelessKeyboardInterop(window);

        window.Show();
        window.Activate();
        _window = window; // only once it is really open: a failed Show must be retryable
    }
}
