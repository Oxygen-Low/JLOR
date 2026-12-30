using JLOR.Performance;

namespace JLOR.Tests;

public class ManifestRangeTests
{
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(9, -50, 0, 9)]
    [InlineData(100, 0, 0, 12)]
    [InlineData(100, 250, 4, 24)]
    [InlineData(101, 9999, 92, 101)]
    public void IncludesWholeRowsAndAnExtraRowOnEachSide(int count, float offset, int first, int end)
    {
        var window = ManifestRange.Visible(count, 4, 100, offset, 200);
        Assert.Equal(first, window.Start);
        Assert.Equal(end, window.End);
        Assert.Equal(first / 4, window.Before);
        Assert.Equal((count + 3) / 4 - (end + 3) / 4, window.After);
    }

    [Fact]
    public void WindowKeepsTheFullScrollHeightAcrossPartialRowsAndOverscroll()
    {
        for (int n = 1; n < 124; n++)
        for (int offset = -100; offset < 2900; offset += 31)
        {
            var window = ManifestRange.Visible(n, 5, 89.5f, offset, 420);
            Assert.InRange(window.Start, 0, n - 1);
            Assert.InRange(window.End, window.Start + 1, n);
            Assert.Equal((n + 4) / 5, window.Before + (window.End - window.Start + 4) / 5 + window.After);
        }
    }
}
