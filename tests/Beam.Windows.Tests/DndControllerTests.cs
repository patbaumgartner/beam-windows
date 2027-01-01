using Beam.Windows.Extras;
using Xunit;

namespace Beam.Windows.Tests;

public sealed class DndControllerTests
{
    [Theory]
    [InlineData(DndController.OffProfile, true)]
    [InlineData(DndController.PriorityOnlyProfile, false)]
    [InlineData("Microsoft.QuietHoursProfile.AlarmsOnly", false)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Profile_MapsToToastsEnabled(string? profile, bool? expected) =>
        Assert.Equal(expected, DndController.ToastsEnabledIn(profile));

    /// <summary>Read-only against the real shell: must work (or degrade) on a pool thread.</summary>
    [Fact]
    public async Task Snapshot_OnThreadPool_NeverThrows_AndIsStable()
    {
        var dnd = new DndController();

        bool? first = await Task.Run(dnd.SnapshotToastsEnabled);
        bool? second = await Task.Run(dnd.SnapshotToastsEnabled);

        Assert.Equal(first, second);
    }
}
