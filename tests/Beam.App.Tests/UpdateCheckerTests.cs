using System.Net;
using Beam.App.Updates;

namespace Beam.App.Tests;

public class UpdateCheckerTests
{
    private static readonly Version Installed = new(0, 3, 2, 0);

    [Fact]
    public async Task Check_ReportsANewerRelease()
    {
        using var checker = new UpdateChecker(Installed, () => true, _ => Task.FromResult<string?>("v0.4.0"));
        Assert.Null(checker.Available);

        Assert.True(await checker.CheckAsync());

        Assert.Equal(new Version(0, 4, 0), checker.Available);
    }

    [Fact]
    public async Task Check_WhenTurnedOff_MakesNoRequest_AndHidesAnEarlierResult()
    {
        bool enabled = true;
        int requests = 0;
        using var checker = new UpdateChecker(Installed, () => enabled, _ =>
        {
            requests++;
            return Task.FromResult<string?>("v0.4.0");
        });
        await checker.CheckAsync();

        enabled = false;
        await checker.CheckAsync();

        Assert.Equal(1, requests);
        Assert.Null(checker.Available);
    }

    [Fact]
    public async Task Check_WhenOffline_AsksForARetry_AndKeepsTheEarlierResult()
    {
        bool offline = false;
        using var checker = new UpdateChecker(Installed, () => true, _ =>
            offline ? throw new HttpRequestException("offline") : Task.FromResult<string?>("v0.4.0"));
        await checker.CheckAsync();

        offline = true;

        Assert.False(await checker.CheckAsync());
        Assert.Equal(new Version(0, 4, 0), checker.Available);
    }

    [Fact]
    public void TurningTheSettingOn_ChecksOnce()
    {
        bool enabled = false;
        int requests = 0;
        using var checker = new UpdateChecker(Installed, () => enabled, _ =>
        {
            requests++;
            return Task.FromResult<string?>(null);
        });

        checker.OnSettingsChanged();
        Assert.Equal(0, requests);

        enabled = true;
        checker.OnSettingsChanged();
        checker.OnSettingsChanged(); // an unrelated setting changed
        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task Fetch_ReadsTheTag_AndSendsNothingAboutTheMachine()
    {
        using var handler = new StubHandler(HttpStatusCode.OK, """{"tag_name":"v0.4.0","html_url":"https://example.com"}""");

        Assert.Equal("v0.4.0", await GitHubReleases.FetchLatestTagAsync(handler, CancellationToken.None));

        Assert.Equal("api.github.com", handler.Request!.RequestUri!.Host);
        Assert.Equal("Beam", handler.Request.Headers.UserAgent.ToString());
        Assert.Null(handler.Request.Content);
    }

    [Fact]
    public async Task Fetch_WhenGitHubRefuses_Throws()
    {
        using var handler = new StubHandler(HttpStatusCode.Forbidden, "rate limited");

        await Assert.ThrowsAsync<HttpRequestException>(
            () => GitHubReleases.FetchLatestTagAsync(handler, CancellationToken.None));
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
