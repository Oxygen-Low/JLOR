using JLOR.Performance;
using Xunit;

public class GraphicsPerformanceTests
{
    [Fact]
    public void OnlySustainedGpuPressureReducesQuality()
    {
        var policy = new RenderScalePolicy(1f);
        Assert.Equal(1f, policy.Observe(30, 24, 1.5f, 60, 0, -1));
        Assert.Equal(1f, policy.Observe(30, 8, 3, 60, 0, -1));
        Assert.Equal(1f, policy.Observe(30, 24, 4.5f, 60, 0, -1));
        Assert.Equal(0.9f, policy.Observe(30, 24, 6, 60, 0, -1), 4);
        for (int i = 1; i <= 3; i++)
            Assert.Equal(0.9f, policy.Observe(16.7f, 10, 6 + i * 1.5f, 60, 0, -1), 4);
        Assert.Equal(1f, policy.Observe(16.7f, 10, 12, 60, 0, -1));
    }

    [Theory]
    [InlineData(0.5f, 0.5f)]
    [InlineData(0.7f, 0.6f)]
    [InlineData(1f, 0.75f)]
    [InlineData(1.5f, 1.125f)]
    public void NeverExceedsConfiguredScaleOrLowersItPastTheFloor(float baseline, float floor)
    {
        var policy = new RenderScalePolicy(baseline);
        for (int i = 1; i <= 12; i++) policy.Observe(35, 30, i * 1.5f, 60, 0, -1);
        Assert.Equal(floor, policy.Scale, 4);
        for (int i = 13; i <= 40; i++) policy.Observe(12, 8, i * 1.5f, 60, 0, -1);
        Assert.Equal(baseline, policy.Scale, 4);
    }

    [Theory]
    [InlineData(144, 0, 30, 33.4f)]
    [InlineData(60, 2, -1, 33.4f)]
    [InlineData(45, 0, 60, 22.3f)]
    [InlineData(144, 1, 144, 16.7f)]
    public void RespectsEffectiveFrameLimit(int hz, int vsync, int cap, float frameMs)
    {
        var policy = new RenderScalePolicy(1f);
        for (int i = 1; i <= 6; i++) policy.Observe(frameMs, frameMs, i * 1.5f, hz, vsync, cap);
        Assert.Equal(1f, policy.Scale);
    }

    [Fact]
    public void WithoutGpuTimersRollbackIneffectiveProbeAndWaitBeforeRetry()
    {
        var policy = new RenderScalePolicy(1f);
        float Sample(float seconds) => policy.Observe(30, 0, seconds, 60, 0, -1);
        Assert.Equal(1f, Sample(1.5f));
        Assert.Equal(0.9f, Sample(3), 4);
        Assert.Equal(1f, Sample(4.5f));
        Assert.Equal(1f, Sample(8));
        Assert.Equal(1f, Sample(10));
        Assert.Equal(1f, Sample(25));
        Assert.Equal(0.9f, Sample(26.5f), 4);
        Assert.Equal(0.9f, policy.Observe(20, 0, 28, 60, 0, -1), 4);
    }
}
