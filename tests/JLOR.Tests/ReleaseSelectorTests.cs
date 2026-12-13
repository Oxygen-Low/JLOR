using System.Linq;
using JLOR.Update;
using Xunit;

public class ReleaseSelectorTests
{
    private static GitHubRelease Release(string tag, params (string Name, string Url)[] assets) => new GitHubRelease
    {
        tag_name = tag,
        assets = assets.Select(a => new GitHubAsset { name = a.Name, browser_download_url = a.Url, size = 4096 }).ToArray(),
    };

    [Fact]
    public void FindsTheNewerVersionedAsset()
    {
        var releases = new[]
        {
            Release("v2", ("JumplightOdysseyRecontinuedv2.dll", "https://example/v2")),
        };

        Assert.True(ReleaseSelector.TryFindUpdate(releases, 1, out var asset, out int version));
        Assert.Equal(2, version);
        Assert.Equal("https://example/v2", asset!.browser_download_url);
    }

    [Fact]
    public void IgnoresOlderOrEqualBuilds()
    {
        var releases = new[]
        {
            Release("v1", ("JumplightOdysseyRecontinuedv1.dll", "https://example/v1")),
        };

        Assert.False(ReleaseSelector.TryFindUpdate(releases, 1, out _, out _));
    }

    [Fact]
    public void PicksTheLowestBuildAboveLocal()
    {
        var releases = new[]
        {
            Release("v3", ("JumplightOdysseyRecontinuedv3.dll", "https://example/v3")),
            Release("v2", ("JumplightOdysseyRecontinuedv2.dll", "https://example/v2")),
        };

        Assert.True(ReleaseSelector.TryFindUpdate(releases, 1, out var asset, out int version));
        Assert.Equal(2, version);
        Assert.Equal("https://example/v2", asset!.browser_download_url);
    }

    [Fact]
    public void SkipsDraftsAndUnversionedAssets()
    {
        var releases = new[]
        {
            new GitHubRelease
            {
                tag_name = "v9",
                draft = true,
                assets = new[] { new GitHubAsset { name = "JumplightOdysseyRecontinuedv9.dll", browser_download_url = "x" } },
            },
            Release("v4", ("JumplightOdysseyRecontinuedv4.zip", "x"), ("readme.txt", "y")),
            Release("v5", ("jumplightodysseyrecontinuedv5.dll", "https://example/v5")),
        };

        Assert.True(ReleaseSelector.TryFindUpdate(releases, 1, out var asset, out int version));
        Assert.Equal(5, version);
        Assert.Equal("https://example/v5", asset!.browser_download_url);
    }

    [Fact]
    public void ReturnsFalseWhenNothingUsableExists()
    {
        Assert.False(ReleaseSelector.TryFindUpdate(null, 1, out _, out _));
        Assert.False(ReleaseSelector.TryFindUpdate(new GitHubRelease[0], 1, out _, out _));
    }
}
