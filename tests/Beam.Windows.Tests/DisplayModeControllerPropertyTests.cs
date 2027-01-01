using Beam.Core.Display;
using Beam.Windows.Display;

namespace Beam.Windows.Tests;

/// <summary>
/// UC-12 property tests for the 16:9 mode selection: for random mode lists and random
/// driver accept/reject outcomes, the selected mode is always null or a member of the
/// original candidate list — never an invented mode, never one outside the list.
/// The RNG is seeded, so the tests are deterministic.
/// </summary>
public class DisplayModeControllerPropertyTests
{
    private static DisplayMode Mode(uint w, uint h, double hz) => new(w, h, hz);

    private static readonly uint[] Dims = { 640, 720, 768, 800, 1024, 1080, 1200, 1280, 1440, 1600, 1920, 2160, 2560, 3440, 3840 };

    [Fact]
    public void SelectFirstAccepted_RandomListsAndRandomFailures_ResultIsNullOrMemberOfInput()
    {
        var rng = new Random(20261108);
        var pool = new[]
        {
            Mode(3840, 2160, 60), Mode(3840, 2160, 30), Mode(2560, 1440, 60),
            Mode(1920, 1080, 60), Mode(1920, 1080, 30), Mode(1366, 768, 60),
            Mode(1280, 720, 60), Mode(1920, 1200, 60), Mode(2560, 1600, 60),
        };

        for (int trial = 0; trial < 500; trial++)
        {
            // Random sublist of random size (possibly empty).
            int count = rng.Next(0, pool.Length + 1);
            var list = pool.OrderBy(_ => rng.Next()).Take(count).ToList();

            // Random accept/reject per position, as a flaky driver would produce.
            var accept = new bool[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                accept[i] = rng.Next(100) < 60;
            }

            int calls = 0;
            DisplayMode? result = DisplayModeController.SelectFirstAccepted(list, _ =>
            {
                bool ok = accept[calls];
                calls++;
                return ok;
            });

            if (result is null)
            {
                Assert.Equal(list.Count, calls); // every candidate was tried, none accepted
            }
            else
            {
                Assert.Contains(result, list);                    // UC-12 property: member of the input list
                int firstAccepted = Array.IndexOf(accept, true);
                Assert.Equal(firstAccepted + 1, calls);           // short-circuits at the first accept
                Assert.Equal(list[firstAccepted], result);        // and returns exactly that candidate
            }
        }
    }

    [Fact]
    public void RankModes_RandomInput_OutputIsSubsetOfInput_All169_SortedByPixels()
    {
        var rng = new Random(42);

        for (int trial = 0; trial < 200; trial++)
        {
            var input = Enumerable.Range(0, rng.Next(0, 25))
                .Select(_ => Mode(Dims[rng.Next(Dims.Length)], Dims[rng.Next(Dims.Length)], 30 + rng.Next(0, 91)))
                .ToList();

            IReadOnlyList<DisplayMode> ranked = DisplayModeController.RankModes(input);

            Assert.All(ranked, m => Assert.Contains(m, input)); // never invents a mode
            Assert.All(ranked, m => Assert.Equal(AspectKind.SixteenNine, AspectRatio.Classify(m)));
            Assert.True(ranked.Count <= input.Count);
            for (int i = 1; i < ranked.Count; i++)
            {
                Assert.True(ranked[i - 1].Pixels >= ranked[i].Pixels); // ranked by pixels descending
            }
        }
    }

    [Fact]
    public void RankModes_WithNativeMode_OutputIsSubset_ProjectorShape_NativeFirstWhenPresent()
    {
        // B2 property: with a random EDID-native mode, the ranked output is still a
        // pure reorder of the matching-shape input subset, and when the native mode is a 16:9
        // member of the input it is ranked first.
        var rng = new Random(99);

        for (int trial = 0; trial < 200; trial++)
        {
            var input = Enumerable.Range(0, rng.Next(0, 25))
                .Select(_ => Mode(Dims[rng.Next(Dims.Length)], Dims[rng.Next(Dims.Length)], 30 + rng.Next(0, 91)))
                .ToList();

            // Random native mode: sometimes a member of the input, sometimes not.
            DisplayMode? native = rng.Next(2) == 0 && input.Count > 0
                ? input[rng.Next(input.Count)]
                : Mode(Dims[rng.Next(Dims.Length)], Dims[rng.Next(Dims.Length)], 30 + rng.Next(0, 91));

            IReadOnlyList<DisplayMode> ranked = DisplayModeController.RankModes(input, native);

            Assert.All(ranked, m => Assert.Contains(m, input)); // reorder only — never invents a mode
            AssertProjectorShape(input, native, ranked);
            Assert.True(ranked.Count <= input.Count);

            if (native is not null
                && AspectRatio.Classify(native) == AspectKind.SixteenNine
                && input.Any(m => m.Width == native.Width && m.Height == native.Height
                    && Math.Abs(m.RefreshHz - native.RefreshHz) <= 0.5))
            {
                // The matched mode has the same w/h as a 16:9 native mode, so it is
                // 16:9 itself and therefore present in the ranked list.
                DisplayMode expected = input.First(m => m.Width == native.Width && m.Height == native.Height
                    && Math.Abs(m.RefreshHz - native.RefreshHz) <= 0.5);
                Assert.True(ranked.Count > 0);
                Assert.Equal(expected, ranked[0]); // native 16:9 first
            }
        }
    }

    [Fact]
    public void RankModes_PreferNativeFalse_NativeModeIsNotBoosted()
    {
        // C1: when the user turns "prefer native" off, the native 16:9 mode must NOT be
        // ranked first — the ranking falls back to highest pixels, 60 Hz over 30 Hz.
        var input = new[]
        {
            Mode(1920, 1080, 60),  // EDID-native 16:9
            Mode(3840, 2160, 60),  // higher pixels
            Mode(1920, 1080, 30),
        };
        DisplayMode native = Mode(1920, 1080, 60);

        IReadOnlyList<DisplayMode> withNative = DisplayModeController.RankModes(input, native, preferNative: true);
        IReadOnlyList<DisplayMode> withoutNative = DisplayModeController.RankModes(input, native, preferNative: false);

        Assert.Equal(Mode(1920, 1080, 60), withNative[0]);   // native first when preferred
        Assert.Equal(Mode(3840, 2160, 60), withoutNative[0]); // highest pixels first when not
        Assert.Equal(3, withoutNative.Count);                 // reorder only — same members
        Assert.All(withoutNative, m => Assert.Contains(m, input));
    }

    [Fact]
    public void RankModes_PreferNativeFalse_StillSubsetOfInput_ProjectorShape()
    {
        // C1 property: the preferNative flag only changes the order, never the membership.
        var rng = new Random(2026);

        for (int trial = 0; trial < 200; trial++)
        {
            var input = Enumerable.Range(0, rng.Next(0, 25))
                .Select(_ => Mode(Dims[rng.Next(Dims.Length)], Dims[rng.Next(Dims.Length)], 30 + rng.Next(0, 91)))
                .ToList();
            DisplayMode? native = input.Count > 0 ? input[rng.Next(input.Count)] : null;

            IReadOnlyList<DisplayMode> ranked = DisplayModeController.RankModes(input, native, preferNative: false);

            Assert.All(ranked, m => Assert.Contains(m, input)); // never invents a mode
            AssertProjectorShape(input, native, ranked);
            Assert.True(ranked.Count <= input.Count);
            if (native is not null && ranked.Count > 0
                && AspectRatio.Classify(native) == AspectKind.SixteenNine
                && input.Any(m => m.Width == native.Width && m.Height == native.Height
                    && Math.Abs(m.RefreshHz - native.RefreshHz) <= 0.5))
            {
                // Native present but NOT boosted: first place goes to the highest-pixels
                // mode, which is not necessarily the native mode.
                foreach (DisplayMode m in ranked.Skip(1))
                {
                    Assert.True(ranked[0].Pixels >= m.Pixels);
                }
            }
        }
    }

    [Fact]
    public void RankThenBound_RandomInput_SubsetOfInput_AndCappedAtMaxCandidates()
    {
        // The full production pipeline (rank → bound, as used by TrySetBestMode) must never
        // emit a mode that was not in the driver's list and never exceed the UC-12
        // rule 5 cap, no matter how many modes the driver reports.
        var rng = new Random(7);

        for (int trial = 0; trial < 200; trial++)
        {
            var input = Enumerable.Range(0, rng.Next(0, 30))
                .Select(_ => Mode(Dims[rng.Next(Dims.Length)], Dims[rng.Next(Dims.Length)], 30 + rng.Next(0, 91)))
                .ToList();

            IReadOnlyList<DisplayMode> selected =
                DisplayModeController.BoundedCandidates(DisplayModeController.RankModes(input));

            Assert.True(selected.Count <= DisplayModeController.MaxCandidates);
            Assert.All(selected, m => Assert.Contains(m, input));
        }
    }

    [Fact]
    public void SelectFirstAccepted_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => DisplayModeController.SelectFirstAccepted(null!, _ => true));
        Assert.Throws<ArgumentNullException>(() => DisplayModeController.SelectFirstAccepted(Array.Empty<DisplayMode>(), null!));
    }

    /// <summary>Every candidate has the native shape when the source offers one, else 16:9.</summary>
    private static void AssertProjectorShape(
        IReadOnlyList<DisplayMode> input, DisplayMode? native, IReadOnlyList<DisplayMode> ranked)
    {
        DisplayMode? shape = input.Any(m => PresentationAspect.Matches(m, native)) ? native : null;
        Assert.All(ranked, m => Assert.True(PresentationAspect.Matches(m, shape), $"{m} vs native {native}"));
    }
}
