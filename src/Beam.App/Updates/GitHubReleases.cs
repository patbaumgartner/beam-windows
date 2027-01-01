using System.Net.Http.Headers;
using System.Text.Json;

namespace Beam.App.Updates;

/// <summary>
/// Asks GitHub for the latest published release. This is Beam's only network request: an
/// anonymous GET that carries no version, settings, or machine details.
/// </summary>
public static class GitHubReleases
{
    /// <summary>Opened in the browser. Fixed here, so a response can never choose the address.</summary>
    public const string LatestReleasePage = "https://github.com/patbaumgartner/beam-windows/releases/latest";

    private const string LatestReleaseApi = "https://api.github.com/repos/patbaumgartner/beam-windows/releases/latest";

    public static async Task<string?> FetchLatestTagAsync(CancellationToken cancellationToken)
    {
        using var handler = new HttpClientHandler();
        return await FetchLatestTagAsync(handler, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<string?> FetchLatestTagAsync(HttpMessageHandler handler, CancellationToken cancellationToken)
    {
        using var client = new HttpClient(handler, disposeHandler: false)
        {
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = 1024 * 1024,
        };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Beam", null)); // GitHub requires one
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        string json = await client.GetStringAsync(new Uri(LatestReleaseApi), cancellationToken).ConfigureAwait(false);
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("tag_name", out JsonElement tag) ? tag.GetString() : null;
    }
}
