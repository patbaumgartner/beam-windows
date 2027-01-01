using Beam.Core.Updates;

namespace Beam.Core.Tests;

public class ReleaseTagTests
{
    [Theory]
    [InlineData("v0.4.0", "0.4.0")]
    [InlineData("1.2.3", "1.2.3")]
    [InlineData("snapshot", null)]
    [InlineData("v0.4.0-rc1", null)]
    [InlineData("v0.4", null)]
    [InlineData("v99999999999.0.0", null)]
    [InlineData("v1.2.3\n", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Parse_AcceptsOnlyFinishedReleases(string? tag, string? expected) =>
        Assert.Equal(expected, ReleaseTag.Parse(tag)?.ToString());

    [Theory]
    [InlineData("0.3.2.0", "v0.3.2", null)]
    [InlineData("0.3.2.0", "v0.3.1", null)]
    [InlineData("0.3.2.0", "v0.3.3", "0.3.3")]
    [InlineData("0.9.0.0", "v0.10.0", "0.10.0")]
    [InlineData("1.0", "v1.0.0", null)]
    [InlineData("1.0", "nonsense", null)]
    public void NewerThan_ComparesWithTheInstalledVersion(string current, string tag, string? expected) =>
        Assert.Equal(expected, ReleaseTag.NewerThan(new Version(current), tag)?.ToString());
}
