using System.Text.RegularExpressions;

namespace Beam.Core.Updates;

/// <summary>
/// Reads the version out of a release tag such as "v0.4.0". Anything else (snapshot builds,
/// pre-releases, junk) is not a version Beam would offer.
/// </summary>
public static partial class ReleaseTag
{
    [GeneratedRegex(@"^v?(\d{1,5})\.(\d{1,5})\.(\d{1,5})\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    public static Version? Parse(string? tag)
    {
        Match match = Pattern().Match(tag ?? string.Empty);
        return match.Success
            ? new Version(Number(match, 1), Number(match, 2), Number(match, 3))
            : null;
    }

    /// <summary>The version in <paramref name="tag"/> when it is newer than <paramref name="current"/>, else null.</summary>
    public static Version? NewerThan(Version current, string? tag)
    {
        ArgumentNullException.ThrowIfNull(current);
        // An assembly version has a fourth part, which would make 0.4.0.0 sort after 0.4.0.
        var installed = new Version(current.Major, current.Minor, Math.Max(current.Build, 0));
        Version? offered = Parse(tag);
        return offered > installed ? offered : null;
    }

    private static int Number(Match match, int group) =>
        int.Parse(match.Groups[group].ValueSpan, System.Globalization.CultureInfo.InvariantCulture);
}
