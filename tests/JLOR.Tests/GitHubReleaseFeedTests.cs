using JLOR.Update;
using Xunit;

public class GitHubReleaseFeedTests
{
    [Fact]
    public void ReadsGitHubArrayAndSelectsTheV6PrereleaseForV5()
    {
        const string json = """
            [
              {
                "tag_name": "v6", "draft": false, "prerelease": true,
                "author": {"login": "Oxygen-Low"},
                "assets": [{
                  "name": "JumplightOdysseyRecontinuedv6.dll",
                  "size": 145408, "state": "uploaded",
                  "browser_download_url": "https://github.com/Oxygen-Low/JLOR/releases/download/v6/JumplightOdysseyRecontinuedv6.dll"
                }]
              },
              {
                "tag_name": "v5", "draft": false,
                "assets": [{"name":"JumplightOdysseyRecontinuedv5.dll", "browser_download_url":"https://example/v5"}]
              }
            ]
            """;

        var releases = GitHubReleaseFeed.Parse(json);
        Assert.Equal(2, releases.Length);
        Assert.True(releases[0].prerelease);
        Assert.True(ReleaseSelector.TryFindUpdate(releases, 5, out var asset, out int version));
        Assert.Equal(6, version);
        Assert.Equal(145408, asset!.size);
        Assert.Equal("https://github.com/Oxygen-Low/JLOR/releases/download/v6/JumplightOdysseyRecontinuedv6.dll",
            asset.browser_download_url);
        Assert.False(ReleaseSelector.TryFindUpdate(releases, 6, out _, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("[null]")]
    [InlineData("[{\"tag_name\":\"v6\",\"assets\":[]}]")]
    [InlineData("[{\"assets\":[{\"name\":\"JumplightOdysseyRecontinuedv6.dll\"}]}]")]
    [InlineData("{\"message\":\"not a release array\"}")]
    [InlineData("[{\"assets\":")]
    public void UnusableResponseCannotBeReportedAsUpToDate(string json)
    {
        Assert.ThrowsAny<Newtonsoft.Json.JsonException>(() => GitHubReleaseFeed.Parse(json));
    }
}
