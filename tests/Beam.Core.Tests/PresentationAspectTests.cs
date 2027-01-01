using Beam.Core.Display;

namespace Beam.Core.Tests;

public class PresentationAspectTests
{
    private static DisplayMode Mode(uint w, uint h) => new(w, h, 60);

    private static DisplayPath Path(bool isInternal, DisplayMode? native) => new(
        @"\\.\DISPLAY1", 0, "A", 1,
        new DisplayTarget("D", "DEL", 1, "HDMI", "path", isInternal, true, native),
        true, null, null, 0, 0, "0", null, null, null, null);

    [Fact]
    public void NativeModeOf_IgnoresInternalPanelAndMissingModes()
    {
        Assert.Null(PresentationAspect.NativeModeOf([Path(true, Mode(3840, 2400)), Path(false, null), Path(false, Mode(0, 0))]));
    }

    [Fact]
    public void NativeModeOf_PrefersA16x9External()
    {
        DisplayPath[] paths = [Path(false, Mode(1920, 1200)), Path(false, Mode(1920, 1080))];

        Assert.Equal(Mode(1920, 1080), PresentationAspect.NativeModeOf(paths));
        Assert.Equal(Mode(1920, 1200), PresentationAspect.NativeModeOf(paths.Take(1)));
    }

    [Theory]
    [InlineData(1920u, 1080u, 0u, 0u, true, true)]       // unknown native: 16:9
    [InlineData(1920u, 1200u, 0u, 0u, false, false)]
    [InlineData(1920u, 1080u, 3840u, 2160u, true, true)]
    [InlineData(1920u, 1200u, 3840u, 2160u, false, false)]
    [InlineData(3840u, 2400u, 1920u, 1200u, true, true)]
    [InlineData(1920u, 1080u, 1920u, 1200u, false, true)] // 16:9 stays an acceptable fallback
    [InlineData(1600u, 1200u, 1024u, 768u, true, true)]
    [InlineData(1920u, 0u, 1024u, 768u, false, false)]
    public void Matches_And_IsAcceptable(uint w, uint h, uint nativeW, uint nativeH, bool matches, bool acceptable)
    {
        DisplayMode? native = nativeW == 0 ? null : Mode(nativeW, nativeH);

        Assert.Equal(matches, PresentationAspect.Matches(Mode(w, h), native));
        Assert.Equal(acceptable, PresentationAspect.IsAcceptable(Mode(w, h), native));
    }
}
