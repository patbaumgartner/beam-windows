using Beam.App.Journal;
using Beam.App.Sessions;
using Beam.Core.Display;
using Beam.Core.NightLight;

namespace Beam.App.Tests;

/// <summary>
/// End-to-end tests for the presentation sequence, using fake ports. These cover the
/// apply → active → disconnect → restore round-trip, pause semantics, and crash recovery.
/// </summary>
public class PresentationOrchestrationTests
{
    private static readonly byte[] RealDefaultOff =
    [
        0x43, 0x42, 0x01, 0x00, 0x0A, 0x02, 0x01, 0x00, 0x2A, 0x06,
        0x86, 0xE6, 0x8B, 0xD7, 0x06,
        0x2A, 0x2B, 0x0E, 0x10, 0x43, 0x42, 0x01,
        0x00, 0xC6, 0x14,
        0xAA, 0x8E, 0xD0, 0xE6, 0xD8, 0xEE, 0xD9, 0xEE, 0x01,
        0x00, 0x00, 0x00, 0x00,
    ];

    private static DpiScale ScaleAt200 => DpiScale.From(-4, 0, 4)!;

    [Fact]
    public async Task ApplyNow_RunsFullSequence_AndBecomesActive()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);

        await h.Manager.ApplyNowAsync();

        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Equal(1, h.Mode.ApplyCalls);
        Assert.Equal(1, h.NightLight.SnapshotCalls);
        Assert.Equal(1, h.NightLight.SetActiveCalls);
        Assert.False(h.NightLight.LastActive);
        Assert.Equal(1, h.Journal.BeginCalls);
        Assert.Equal(0, h.Mode.RestoreCalls);
    }

    [Fact]
    public async Task ApplyNow_SetsOptimalDpi()
    {
        using var h = new PresentationHarness(Topologies.MirroredNeedScale(), ScaleAt200);

        await h.Manager.ApplyNowAsync();

        // 1920 px at 200% gives a 960 px logical desktop; the planner prefers 100%.
        Assert.Equal(new[] { 100 }, h.Dpi.RequestedPercents);
    }

    [Fact]
    public async Task ApplyNow_WhenDpiUnsupported_StillCompletes()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), dpi: null);

        await h.Manager.ApplyNowAsync();

        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Empty(h.Dpi.RequestedPercents);
    }

    [Fact]
    public async Task ApplyNow_IsManualOverride_EvenWithoutTrigger()
    {
        using var h = new PresentationHarness(Topologies.Extended(), ScaleAt200);

        await h.Manager.ApplyNowAsync();

        // "Apply projector mode now" is an explicit user action, so it does not consult
        // the automatic trigger. (The automatic path does; see the trigger tests.)
        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Equal(1, h.Mode.ApplyCalls);
        Assert.Equal(1, h.NightLight.SetActiveCalls);
    }

    [Fact]
    public async Task ApplyNow_ExternalOnly_UsesRealDisplayModeInsteadOfSimulation()
    {
        using var h = new PresentationHarness(Topologies.ExternalOnly(), ScaleAt200);
        h.Manager.ProjectorTopology = PresentationTopology.Extend;
        h.Mode.OnApply = () => h.Topology.Topology = Topologies.ExternalOnlyFixed16x9();

        await h.Manager.ApplyNowAsync();

        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Equal(1, h.Mode.ExtendCalls);
        Assert.Equal(0, h.Mode.ApplyCalls);
    }

    [Fact]
    public async Task ApplyNow_WhilePaused_ResumesFirst()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);
        h.Session.Pause();

        await h.Manager.ApplyNowAsync();

        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Equal(1, h.Mode.ApplyCalls);
    }

    [Fact]
    public async Task ApplyNow_WithModeError_UnwindsViaRestore_NotActive()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);
        h.Mode.ApplyResult = "mode rejected";

        await h.Manager.ApplyNowAsync();

        // UC-12: a failed mode apply must not leave a half-applied session — unwind via
        // restore and return to Idle. One failure is below the safe-mode threshold.
        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(1, h.Mode.ApplyCalls);
        Assert.Equal(1, h.Mode.RestoreCalls);
        Assert.False(h.Manager.IsSafeMode);
    }

    [Fact]
    public async Task ApplyNow_JournalWriteFailure_DiscardsPreparedModeSnapshots()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);
        h.Journal.ThrowOnBegin = true;

        await h.Manager.ApplyNowAsync();

        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(1, h.Mode.AbortCalls);
        Assert.Empty(h.Mode.OriginalModes);
    }

    [Fact]
    public async Task CheckCurrentState_AppliesWhenTriggerAlreadyMet()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);

        await h.Manager.CheckCurrentStateAsync();

        Assert.Equal(SessionState.Active, h.Session.State);
    }

    [Fact]
    public async Task CheckCurrentState_NoOpWhenSafe()
    {
        using var h = new PresentationHarness(Topologies.Extended(), ScaleAt200);

        await h.Manager.CheckCurrentStateAsync();

        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(0, h.Mode.ApplyCalls);
    }

    [Fact]
    public async Task DisconnectWhileActive_RestoresAndReturnsToIdle()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);
        h.NightLight.Snapshots = new[] { Snapshot() };
        await h.Manager.ApplyNowAsync();

        h.Changes.Raise(Topologies.Snapshot(2), Topologies.Snapshot(1));
        await h.Manager.PendingTask;

        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(1, h.Mode.RestoreCalls);
        Assert.Equal(1, h.NightLight.RestoreCalls);
        Assert.Equal(1, h.Journal.ClearCalls);
    }

    private static NightLightSnapshot Snapshot() =>
        new(@"KEY\default", "Data", RealDefaultOff, NightLightBlobCodec.Parse(RealDefaultOff));

    [Fact]
    public void IsNightLightOn_ReportsTheState_OrUnknown()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);
        Assert.Null(h.Manager.IsNightLightOn()); // no readable value

        NightLightSnapshot off = Snapshot();
        h.NightLight.Snapshots = new[] { off };
        Assert.False(h.Manager.IsNightLightOn());

        NightLightBlob on = off.Blob with { State = off.Blob.State with { Active = true } };
        h.NightLight.Snapshots = new[] { off, off with { Blob = on } };
        Assert.True(h.Manager.IsNightLightOn());

        h.NightLight.BeforeCall = () => throw new InvalidOperationException("registry");
        Assert.Null(h.Manager.IsNightLightOn());
        h.NightLight.BeforeCall = null;
    }

    [Fact]
    public async Task PausedSession_IgnoresDisplayChanges()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);
        await h.Manager.ApplyNowAsync();
        h.Session.Pause();

        h.Changes.Raise(Topologies.Snapshot(2), Topologies.Snapshot(1));
        await h.Manager.PendingTask;

        Assert.Equal(SessionState.Paused, h.Session.State);
        Assert.Equal(0, h.Mode.RestoreCalls);
    }

    [Fact]
    public async Task DisplayChangeWithTrigger_StartsFix()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);

        h.Changes.Raise(Topologies.Snapshot(1), Topologies.Snapshot(2));
        await h.Manager.PendingTask;

        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Equal(1, h.Mode.ApplyCalls);
    }

    [Fact]
    public async Task RestoreNow_WhenActive_Restores()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);
        await h.Manager.ApplyNowAsync();

        await h.Manager.RestoreNowAsync();

        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(1, h.Mode.RestoreCalls);
    }

    [Fact]
    public async Task RestoreNow_WhenPaused_DoesNothing()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);
        await h.Manager.ApplyNowAsync();
        h.Session.Pause();

        await h.Manager.RestoreNowAsync();

        Assert.Equal(SessionState.Paused, h.Session.State);
        Assert.Equal(0, h.Mode.RestoreCalls);
    }

    [Fact]
    public async Task TryRecover_ActiveJournal_RestoresCapturedNightLight()
    {
        using var h = new PresentationHarness(Topologies.Extended(), ScaleAt200);
        h.Journal.Record = new JournalRecord(
            IsActive: true,
            Reason: "fix-sequence-started",
            AppliedAt: DateTimeOffset.Now.ToString("o"),
            NightLight: new[]
            {
                new JournalEntry(@"KEY\default", "Data", Convert.ToBase64String(RealDefaultOff)),
            });

        await h.Manager.TryRecoverAsync();

        Assert.Equal(1, h.Mode.RestoreCalls);
        Assert.Equal(1, h.NightLight.RestoreCalls);
        Assert.Single(h.NightLight.LastRestored!);
        Assert.Equal(1, h.Journal.ClearCalls);
    }

    [Fact]
    public async Task TryRecover_JournalBeforeModeMutation_DoesNotChangeTopology()
    {
        using var h = new PresentationHarness(Topologies.Extended(), ScaleAt200);
        h.Journal.Record = new JournalRecord(
            true, "fix-sequence-started", DateTimeOffset.Now.ToString("o"), null,
            ModeChangeAttempted: false);

        await h.Manager.TryRecoverAsync();

        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(0, h.Mode.RestoreCalls);
        Assert.Equal(1, h.Journal.ClearCalls);
    }

    [Fact]
    public async Task TryRecover_ModeMutation_RehydratesOriginalModeSnapshots()
    {
        using var h = new PresentationHarness(Topologies.Extended(), ScaleAt200);
        var modes = new[]
        {
            new DisplayModeSnapshot(@"\\.\DISPLAY1", 3840, 2400, 60),
            new DisplayModeSnapshot(@"\\.\DISPLAY2", 1920, 1080, 60),
        };
        h.Journal.Record = new JournalRecord(
            true, "fix-sequence-started", DateTimeOffset.Now.ToString("o"), null,
            Modes: modes, ModeChangeAttempted: true,
            AppliedModes: new[] { new DisplayModeSnapshot(@"\\.\DISPLAY1", 1920, 1080, 60) });

        await h.Manager.TryRecoverAsync();

        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(modes, h.Mode.LastRestoredSnapshots);
        Assert.Equal(new[] { new DisplayModeSnapshot(@"\\.\DISPLAY1", 1920, 1080, 60) },
            h.Mode.LastAppliedRestoredSnapshots);
        Assert.Equal(1, h.Journal.ClearCalls);
    }

    [Fact]
    public async Task TryRecover_IdleJournal_DoesNothing()
    {
        using var h = new PresentationHarness(Topologies.Extended(), ScaleAt200);
        h.Journal.Record = new JournalRecord(false, "done", DateTimeOffset.Now.ToString("o"), null);

        await h.Manager.TryRecoverAsync();

        Assert.Equal(0, h.Mode.RestoreCalls);
        Assert.Equal(0, h.Journal.ClearCalls);
    }

    [Fact]
    public async Task TryRecover_NoJournal_DoesNothing()
    {
        using var h = new PresentationHarness(Topologies.Extended(), ScaleAt200);

        await h.Manager.TryRecoverAsync();

        Assert.Equal(0, h.Mode.RestoreCalls);
    }

    [Fact]
    public async Task ApplyNow_DefaultTopology_UsesClone_MirrorStaysDefault()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);

        await h.Manager.ApplyNowAsync();

        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Equal(1, h.Mode.ApplyCalls);
        Assert.Equal(0, h.Mode.ExtendCalls);
        Assert.Equal(PresentationTopology.Mirror, h.Mode.LastTopology);
    }

    [Fact]
    public async Task ApplyNow_WithExtendSetting_UsesExtend_NotClone()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);
        h.Manager.ProjectorTopology = PresentationTopology.Extend;

        await h.Manager.ApplyNowAsync();

        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Equal(1, h.Mode.ExtendCalls);
        Assert.Equal(0, h.Mode.ApplyCalls); // clone never used
        Assert.Equal(PresentationTopology.Extend, h.Mode.LastTopology);
        Assert.True(h.Mode.LastPreferNative); // C1 prefer-native policy passed through
    }

    [Fact]
    public async Task AutoTrigger_WithExtendSetting_UsesExtend()
    {
        using var h = new PresentationHarness(Topologies.MirroredWithMismatch(), ScaleAt200);
        h.Manager.ProjectorTopology = PresentationTopology.Extend;

        await h.Manager.CheckCurrentStateAsync(); // startup check = automatic path

        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Equal(1, h.Mode.ExtendCalls);
        Assert.Equal(0, h.Mode.ApplyCalls);
    }

    [Fact]
    public async Task ApplyNow_NoExternalDisplay_SimulatesPresentation_AndStaysActive()
    {
        using var h = new PresentationHarness(Topologies.InternalOnly(), ScaleAt200);

        await h.Manager.ApplyNowAsync();

        // No projector/monitor connected: the display-mode step is skipped (a
        // clone/extend would fail and unwind), but Night Light, DPI and the extras
        // still apply and the session stays Active instead of switching back.
        Assert.Equal(SessionState.Active, h.Session.State);
        Assert.Equal(0, h.Mode.ApplyCalls);
        Assert.Equal(0, h.Mode.ExtendCalls);
        Assert.Null(h.Mode.LastTopology);
        Assert.Equal(1, h.NightLight.SetActiveCalls);
        Assert.False(h.NightLight.LastActive);               // Night Light off
        Assert.Equal(new[] { 100 }, h.Dpi.RequestedPercents); // DPI still applied
        Assert.Equal(1, h.KeepAwake.HoldCalls);               // extras held
        Assert.Contains(false, h.Dnd.Requested);              // toasts silenced
        Assert.Equal(1, h.Journal.BeginCalls);
        Assert.Equal(0, h.Mode.RestoreCalls);                 // did NOT switch back
        Assert.False(h.Manager.IsSafeMode);
    }

    [Fact]
    public async Task SimulatedPresentation_RestoreNow_UndoesEverything_AndReturnsToIdle()
    {
        using var h = new PresentationHarness(Topologies.InternalOnly(), ScaleAt200);
        h.NightLight.Snapshots = new[] { Snapshot() };
        await h.Manager.ApplyNowAsync();
        Assert.Equal(SessionState.Active, h.Session.State);

        await h.Manager.RestoreNowAsync();

        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(0, h.Mode.RestoreCalls);       // topology was never changed
        Assert.Equal(1, h.NightLight.RestoreCalls); // Night Light restored
        Assert.Equal(1, h.KeepAwake.ReleaseCalls);
        Assert.Contains(true, h.Dnd.Requested);     // toasts re-enabled
        Assert.Equal(1, h.Journal.ClearCalls);
    }

    [Fact]
    public async Task AutoPaths_DoNotSimulate_WhenNoExternalDisplay()
    {
        // Only a manual "Apply projector mode" simulates; the automatic paths
        // (startup check, display-change trigger) must not present with a single display.
        using var h = new PresentationHarness(Topologies.InternalOnly(), ScaleAt200);

        await h.Manager.CheckCurrentStateAsync();
        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(0, h.Mode.ApplyCalls);
        Assert.Equal(0, h.Mode.ExtendCalls);

        h.Changes.Raise(Topologies.Snapshot(1), Topologies.Snapshot(1));
        await h.Manager.PendingTask;

        Assert.Equal(SessionState.Idle, h.Session.State);
        Assert.Equal(0, h.Mode.ApplyCalls);
        Assert.Equal(0, h.Mode.ExtendCalls);
        Assert.Equal(0, h.NightLight.SetActiveCalls);
    }
}
