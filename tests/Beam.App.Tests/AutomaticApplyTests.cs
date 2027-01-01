using Beam.App.Sessions;
using Beam.Core.Display;
using Beam.Core.Settings;

namespace Beam.App.Tests;

/// <summary>
/// "It just works" behaviour: a display change that lands while Beam is mutating displays is
/// re-checked instead of lost, an Undo stays undone, and displays marked "present on connect"
/// start a presentation even when Windows merely extends onto them.
/// </summary>
public class AutomaticApplyTests
{
    private const string Dell = @"monitor\DELL";
    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(150);

    private static DpiScale ScaleAt200 => DpiScale.From(-4, 0, 4)!;

    private static PresentationHarness Create(DisplayTopology topology) =>
        new(topology, ScaleAt200, selfChangeWindow: Window);

    private static async Task WaitForAsync(PresentationHarness h, SessionState state)
    {
        for (int i = 0; i < 200 && h.Session.State != state; i++)
        {
            await Task.Delay(25);
        }

        Assert.Equal(state, h.Session.State);
    }

    /// <summary>Waits well past the window so a wrong re-check would have fired.</summary>
    private static Task PastWindowAsync() => Task.Delay(Window * 4);

    [Fact]
    public async Task ReplugRightAfterDisconnectRestore_AppliesOnceSettled()
    {
        using var h = Create(Topologies.MirroredWithMismatch());
        await h.Manager.ApplyNowAsync();
        h.Topology.Topology = Topologies.InternalOnly();
        h.Changes.Raise(Topologies.Snapshot(2), Topologies.Snapshot(1));
        await h.Manager.PendingTask;
        Assert.Equal(SessionState.Idle, h.Session.State);

        // The only event for the replug arrives inside the self-change window.
        h.Topology.Topology = Topologies.MirroredWithMismatch();
        h.Changes.Raise(Topologies.Snapshot(1), Topologies.Snapshot(2));

        await WaitForAsync(h, SessionState.Active);
        Assert.Equal(2, h.Mode.ApplyCalls);
    }

    [Fact]
    public async Task UndoBackToDuplicate_StaysUndone_UntilDuplicateIsChosenAgain()
    {
        using var h = Create(Topologies.MirroredWithMismatch());
        h.Manager.UseMode = false; // Undo leaves the mirrored mismatch in place
        await h.Manager.ApplyNowAsync();
        await h.Manager.RestoreNowAsync();
        await PastWindowAsync();

        // An unrelated change (say, the user's own DPI tweak) long after the undo.
        h.Changes.Raise(Topologies.Snapshot(2), Topologies.Snapshot(2));
        await h.Manager.PendingTask;
        Assert.Equal(SessionState.Idle, h.Session.State);

        // Leaving Duplicate and choosing it again is a new request.
        h.Topology.Topology = Topologies.InternalOnly();
        h.Changes.Raise(Topologies.Snapshot(2), Topologies.Snapshot(1));
        await h.Manager.PendingTask;
        h.Topology.Topology = Topologies.MirroredWithMismatch();
        h.Changes.Raise(Topologies.Snapshot(1), Topologies.Snapshot(2));
        await WaitForAsync(h, SessionState.Active);
    }

    [Fact]
    public async Task WuxgaProjector_1610Source_PassesVerification()
    {
        using var h = Create(WuxgaMirror(1920, 1080)); // 16:9 desktop on a 16:10 projector: bars
        h.Mode.OnApply = () => h.Topology.Topology = WuxgaMirror(1920, 1200);

        await h.Manager.CheckCurrentStateAsync();

        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Equal("1920x1200@60", h.Manager.CurrentStatus.AppliedSourceMode);
    }

    private static DisplayTopology WuxgaMirror(uint width, uint height)
    {
        DisplayPath projector = Topologies.Path(1, 2, "SONY PJ", false, true, width, height, 1920, 1200);
        return new DisplayTopology(
            new[]
            {
                Topologies.Path(0, 1, "Laptop", true, true, width, height, 3840, 2400),
                projector with { Target = projector.Target with { NativeMode = new DisplayMode(1920, 1200, 60) } },
            },
            DisplayTopologyId.Clone);
    }

    [Fact]
    public async Task Undo_IsNotReappliedByTheSettledCheck()
    {
        using var h = Create(Topologies.MirroredWithMismatch());
        h.Manager.UseMode = false; // Undo leaves the mirrored mismatch in place
        await h.Manager.ApplyNowAsync();
        await h.Manager.RestoreNowAsync();

        h.Changes.Raise(Topologies.Snapshot(2), Topologies.Snapshot(2)); // echo of our DPI restore
        await PastWindowAsync();

        Assert.Equal(SessionState.Idle, h.Session.State);
    }

    [Fact]
    public async Task SettledCheck_AfterDispose_DoesNothing()
    {
        var h = Create(Topologies.MirroredWithMismatch());
        await h.Manager.ApplyNowAsync();
        await h.Manager.RestoreNowAsync();
        h.Topology.Topology = Topologies.MirroredWithMismatch();
        h.Changes.Raise(Topologies.Snapshot(1), Topologies.Snapshot(2));
        await h.Manager.PendingTask;
        h.Dispose();

        await PastWindowAsync();

        Assert.Equal(1, h.Mode.ApplyCalls);
    }

    [Fact]
    public async Task ExtendedDisplay_IsLeftAloneByDefault()
    {
        using var h = Create(Topologies.Extended());

        h.Changes.Raise(Topologies.Snapshot(1), Topologies.Snapshot(2));
        await h.Manager.PendingTask;

        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(0, h.Mode.ApplyCalls);
    }

    [Fact]
    public async Task PresentOnConnect_ExtendedDisplay_AppliesOnConnectAndAtStartup()
    {
        foreach (bool startup in new[] { false, true })
        {
            using var h = Create(Topologies.InternalOnly());
            h.Manager.SetDevicePresentOnConnect(Dell, true);
            h.Topology.Topology = Topologies.Extended();

            if (startup)
            {
                await h.Manager.CheckCurrentStateAsync();
            }
            else
            {
                h.Changes.Raise(Topologies.Snapshot(1), Topologies.Snapshot(2));
                await h.Manager.PendingTask;
            }

            Assert.Equal(SessionState.Active, h.Session.State);
            Assert.Equal(1, h.Mode.ApplyCalls);
        }
    }

    [Fact]
    public async Task PresentOnConnect_AfterUndo_WaitsForReconnect()
    {
        using var h = Create(Topologies.InternalOnly());
        h.Manager.SetDevicePresentOnConnect(Dell, true);
        h.Topology.Topology = Topologies.Extended();
        h.Changes.Raise(Topologies.Snapshot(1), Topologies.Snapshot(2));
        await h.Manager.PendingTask;
        await h.Manager.RestoreNowAsync();
        h.Topology.Topology = Topologies.Extended();
        await PastWindowAsync();

        h.Changes.Raise(Topologies.Snapshot(2), Topologies.Snapshot(2)); // e.g. the user moves a monitor
        await h.Manager.PendingTask;
        Assert.Equal(SessionState.Idle, h.Session.State);

        h.Topology.Topology = Topologies.InternalOnly();
        h.Changes.Raise(Topologies.Snapshot(2), Topologies.Snapshot(1));
        await h.Manager.PendingTask;
        h.Topology.Topology = Topologies.Extended();
        h.Changes.Raise(Topologies.Snapshot(1), Topologies.Snapshot(2));
        await h.Manager.PendingTask;

        Assert.Equal(SessionState.Active, h.Session.State);
    }

    [Fact]
    public async Task PresentOnConnect_TickedWhileConnected_TakesEffectOnNextConnectOnly()
    {
        using var h = Create(Topologies.Extended());
        h.Manager.RefreshExternalPaths();

        h.Manager.SetDevicePresentOnConnect(Dell, true);
        h.Changes.Raise(Topologies.Snapshot(2), Topologies.Snapshot(2));
        await h.Manager.PendingTask;

        Assert.Equal(SessionState.Idle, h.Session.State);
    }

    [Fact]
    public async Task PresentOnConnect_IgnoredOrAutoApplyOff_NeverApplies()
    {
        using var h = Create(Topologies.InternalOnly());
        h.Manager.SetDevicePresentOnConnect(Dell, true);
        h.Manager.SetDeviceAutoApply(Dell, false);
        h.Topology.Topology = Topologies.Extended();

        await h.Manager.CheckCurrentStateAsync();

        Assert.Equal(SessionState.Idle, h.Session.State);
    }

    [Fact]
    public void PresentOnConnect_SurvivesARestart()
    {
        string dir = Path.Combine(Path.GetTempPath(), "beam-present-" + Guid.NewGuid().ToString("N"));
        try
        {
            var device = new DeviceProfile(Dell, "DELL", AutoApply: true, "2027-01-01", PresentOnConnect: true);
            new Beam.App.Settings.SettingsStore(dir).Save(BeamSettings.Defaults with { KnownDevices = new[] { device } });

            Assert.Equal(device, Assert.Single(new Beam.App.Settings.SettingsStore(dir).Load().KnownDevices!));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
