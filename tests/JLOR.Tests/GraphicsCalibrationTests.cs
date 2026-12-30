using JLOR.Calibration;
using Xunit;
using static JLOR.Calibration.GraphicsProfile;

public class GraphicsCalibrationTests
{
    private static readonly GraphicsHardware Midrange =
        new("NVIDIA GeForce RTX 2060", "NVIDIA", 6144, 50, 16384, 12, 2900);
    private static readonly GraphicsHardware HighEnd =
        new("AMD Radeon RX 7900 XT", "AMD", 20480, 50, 32768, 16, 3500);

    [Fact]
    public void HigherPixelCountCanTriggerUpscalingWithoutChangingMonitorResolution()
    {
        var hd = GraphicsCalibration.Calculate(Balanced, Midrange, 1920, 1080, 144, 144);
        var uhd = GraphicsCalibration.Calculate(Balanced, Midrange, 3840, 2160, 144, 144);

        Assert.Equal(1f, hd.RenderScale);
        Assert.False(hd.UseFsr);
        Assert.True(uhd.RenderScale < hd.RenderScale);
        Assert.True(uhd.UseFsr);
        Assert.True(uhd.FpsLimit < hd.FpsLimit);
        Assert.True(uhd.Reflections < hd.Reflections);
    }

    [Theory]
    [InlineData("Intel(R) UHD Graphics", "Intel")]
    [InlineData("Intel(R) Arc(TM) Graphics", "Intel")]
    [InlineData("AMD Radeon(TM) 780M Graphics", "AMD")]
    [InlineData("AMD Radeon(TM) RX Vega 10 Graphics", "AMD")]
    [InlineData("Unknown", "Unknown")]
    [InlineData(null, null)]
    public void LargeReportedSharedMemoryDoesNotImplyHighEndHardware(string? name, string? vendor)
    {
        var shared = new GraphicsHardware(name, vendor, 16384, 50, 32768, 16, 3500);
        var low = GraphicsCalibration.Calculate(Balanced, shared, 2560, 1440, 120, 120);
        var high = GraphicsCalibration.Calculate(Balanced, HighEnd, 2560, 1440, 120, 120);

        Assert.True(low.FpsLimit < high.FpsLimit);
        Assert.True(low.RenderScale < high.RenderScale);
        Assert.True(low.Shadows < high.Shadows);
    }

    [Theory]
    [InlineData(44, false)]
    [InlineData(45, true)]
    public void OnlySelectsFsrWhenSupportedAndUpscaling(int shaderLevel, bool expected)
    {
        var gpu = new GraphicsHardware("Intel UHD", "Intel", 1024, shaderLevel, 8192, 6, 2600);
        var result = GraphicsCalibration.Calculate(Performance, gpu, 3840, 2160, 60, 60);
        Assert.True(result.RenderScale < 1f);
        Assert.Equal(expected, result.UseFsr);
    }

    [Fact]
    public void Native720pIsKeptEvenWithLimitedHardware()
    {
        var result = GraphicsCalibration.Calculate(Performance, default, 1280, 720, 60, 60);
        Assert.Equal(1f, result.RenderScale);
        Assert.False(result.UseFsr);
    }

    [Fact]
    public void AHighMemoryMidrangeCardDoesNotGetTheTop4kPreset()
    {
        var card = new GraphicsHardware("NVIDIA GeForce RTX 3060", "NVIDIA", 12288, 50, 32768, 16, 3500);
        var mid = GraphicsCalibration.Calculate(Quality, card, 3840, 2160, 144, 144);
        var high = GraphicsCalibration.Calculate(Quality, HighEnd, 3840, 2160, 144, 144);
        Assert.True(mid.RenderScale < high.RenderScale);
        Assert.True(mid.Shadows < high.Shadows);
    }

    [Theory]
    [InlineData("AMD Radeon RX 9070 XT", "AMD")]
    [InlineData("NVIDIA GeForce RTX 4080", "NVIDIA")]
    public void HighEndCardsCanTargetTheMonitorsRefreshAt4k(string name, string vendor)
    {
        var hardware = new GraphicsHardware(name, vendor, 16384, 50, 32768, 16, 3500);
        var result = GraphicsCalibration.Calculate(Performance, hardware, 3840, 2160, 120, 144);

        Assert.Equal(120, result.FpsLimit);
        Assert.True(result.VSync);
    }

    [Theory]
    [InlineData(59.94, 144, 60, true)]
    [InlineData(120, 144, 60, false)]
    [InlineData(120, 45, 45, false)]
    [InlineData(50, 144, 50, true)]
    public void UsesCurrentRefreshAndDoesNotPairVsyncWithALowerTarget(
        double hz, int maximum, int cap, bool sync)
    {
        var result = GraphicsCalibration.Calculate(Balanced, Midrange, 1920, 1080, hz, maximum);
        Assert.Equal(cap, result.FpsLimit);
        Assert.Equal(sync, result.VSync);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void UnavailableRefreshPreservesBothFrameControls(double hz)
    {
        var result = GraphicsCalibration.Calculate(Performance, Midrange, 1920, 1080, hz, 144);
        Assert.Null(result.FpsLimit);
        Assert.Null(result.VSync);
    }

    [Theory]
    [InlineData(4096, 16, 3200)]
    [InlineData(32768, 2, 3200)]
    [InlineData(32768, 16, 1200)]
    public void CpuAndMemoryCanLimitTargetsEvenWithAPowerfulGpu(int ram, int cores, int mhz)
    {
        var constrained = new GraphicsHardware("AMD Radeon RX 7900 XT", "AMD", 20480, 50, ram, cores, mhz);
        var low = GraphicsCalibration.Calculate(Performance, constrained, 1920, 1080, 144, 144);
        var high = GraphicsCalibration.Calculate(Performance, HighEnd, 1920, 1080, 144, 144);
        Assert.True(low.FpsLimit < high.FpsLimit);
    }

    [Fact]
    public void ProfilesAreOrderedAndAllRecommendationsAreSupported()
    {
        foreach (var hardware in new[] { default(GraphicsHardware), Midrange, HighEnd })
        foreach (var (width, height) in new[] { (1280, 720), (1920, 1080), (3440, 1440), (3840, 2160) })
        {
            var fast = GraphicsCalibration.Calculate(Performance, hardware, width, height, 120, 144);
            var balanced = GraphicsCalibration.Calculate(Balanced, hardware, width, height, 120, 144);
            var quality = GraphicsCalibration.Calculate(Quality, hardware, width, height, 120, 144);

            Assert.True(fast.FpsLimit >= balanced.FpsLimit && balanced.FpsLimit >= quality.FpsLimit);
            Assert.True(fast.RenderScale <= balanced.RenderScale && balanced.RenderScale <= quality.RenderScale);
            Assert.True(fast.Shadows <= balanced.Shadows && balanced.Shadows <= quality.Shadows);
            Assert.True(fast.Reflections < quality.Reflections);
            foreach (var result in new[] { fast, balanced, quality })
            {
                Assert.InRange(result.Shadows, 0, 4);
                Assert.InRange(result.Reflections, 0, 4);
                Assert.InRange(result.AmbientOcclusion, 0, 4);
                Assert.InRange(result.AntiAliasing, 1, 3);
                Assert.Contains(result.Bloom, new[] { 0, 2, 3 });
                Assert.InRange(result.RenderScale, 0.3f, 1f);
                Assert.Equal(Math.Round(result.RenderScale * 10), result.RenderScale * 10);
                Assert.InRange(result.FpsLimit!.Value, 15, 120);
                Assert.Equal(result.FpsLimit == 120, result.VSync);
            }
        }
    }
}
