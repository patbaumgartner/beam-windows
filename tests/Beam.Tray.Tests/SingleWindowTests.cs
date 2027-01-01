using System.Windows;

namespace Beam.Tray.Tests;

public class SingleWindowTests
{
    [Fact]
    public void ShowOrActivate_ReusesTheOpenWindow_AndReopensAfterClose() => RunOnSta(() =>
    {
        var created = new List<Window>();
        var single = new SingleWindow(() =>
        {
            // Off-screen and never activated, so the test cannot disturb the desktop.
            var window = new Window
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -32000,
                Top = -32000,
                Width = 10,
                Height = 10,
                ShowInTaskbar = false,
                ShowActivated = false,
            };
            created.Add(window);
            return window;
        });

        single.ShowOrActivate();
        single.ShowOrActivate();
        Assert.Single(created);

        created[0].Close();
        single.ShowOrActivate();
        Assert.Equal(2, created.Count);
        created[1].Close();
    });

    [Fact]
    public void ShowOrActivate_WhenCreationFails_CanBeRetried() => RunOnSta(() =>
    {
        int attempts = 0;
        var single = new SingleWindow(() =>
        {
            attempts++;
            throw new InvalidOperationException("no window");
        });

        Assert.Throws<InvalidOperationException>(single.ShowOrActivate);
        Assert.Throws<InvalidOperationException>(single.ShowOrActivate);
        Assert.Equal(2, attempts);
    });

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        }
    }
}
