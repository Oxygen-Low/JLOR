using JLOR.Update;
using Xunit;

public class ReleaseNamingTests
{
    [Theory]
    [InlineData("JumplightOdysseyRecontinuedv1.dll", 1)]
    [InlineData("JumplightOdysseyRecontinuedv42.dll", 42)]
    [InlineData("jumplightodysseyrecontinuedv7.DLL", 7)]
    public void AcceptsVersionedAssetNames(string assetName, int expected)
    {
        Assert.True(ReleaseNaming.TryParseAssetVersion(assetName, out int version));
        Assert.Equal(expected, version);
    }

    [Theory]
    [InlineData("JumplightOdysseyRecontinued.dll")]
    [InlineData("JumplightOdysseyRecontinuedv.dll")]
    [InlineData("JumplightOdysseyRecontinuedv1.pdb")]
    [InlineData("JumplightOdysseyRecontinuedv1.dll.zip")]
    [InlineData("JumplightOdysseyRecontinuedv0.dll")]
    [InlineData("")]
    [InlineData(null)]
    public void RejectsEverythingElse(string? assetName)
    {
        Assert.False(ReleaseNaming.TryParseAssetVersion(assetName, out _));
    }

    [Theory]
    [InlineData("v1", 1)]
    [InlineData("V12", 12)]
    public void ParsesReleaseTags(string tag, int expected)
    {
        Assert.True(ReleaseNaming.TryParseTagVersion(tag, out int version));
        Assert.Equal(expected, version);
    }

    [Fact]
    public void BuildsTheAssetFileName()
    {
        Assert.Equal("JumplightOdysseyRecontinuedv3.dll", ReleaseNaming.AssetFileName(3));
    }
}
