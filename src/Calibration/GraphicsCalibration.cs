using System;
using System.Text.RegularExpressions;

namespace JLOR.Calibration
{
    internal enum GraphicsProfile { Performance, Balanced, Quality }

    internal readonly struct GraphicsHardware
    {
        internal readonly string? GpuName, GpuVendor;
        internal readonly int VideoMemoryMb, ShaderLevel, SystemMemoryMb, ProcessorCount, ProcessorFrequencyMhz;

        internal GraphicsHardware(string? gpuName, string? gpuVendor, int videoMemoryMb, int shaderLevel,
            int systemMemoryMb, int processorCount, int processorFrequencyMhz)
        {
            GpuName = gpuName;
            GpuVendor = gpuVendor;
            VideoMemoryMb = videoMemoryMb;
            ShaderLevel = shaderLevel;
            SystemMemoryMb = systemMemoryMb;
            ProcessorCount = processorCount;
            ProcessorFrequencyMhz = processorFrequencyMhz;
        }
    }

    internal readonly struct GraphicsRecommendation
    {
        internal readonly int Shadows, Reflections, AmbientOcclusion, AntiAliasing, Bloom;
        internal readonly float RenderScale;
        internal readonly bool UseFsr;
        internal readonly int? FpsLimit;
        internal readonly bool? VSync;

        internal GraphicsRecommendation(int detail, float renderScale, bool useFsr, int? fpsLimit, bool? vSync)
        {
            // These match the game's enum values. AA starts at Low (1) and bloom skips Low.
            (Shadows, Reflections, AmbientOcclusion, AntiAliasing, Bloom) = detail switch
            {
                0 => (0, 0, 0, 1, 0),
                1 => (1, 0, 1, 1, 0),
                2 => (2, 1, 2, 1, 2),
                3 => (3, 2, 2, 2, 2),
                4 => (3, 3, 3, 2, 3),
                _ => (4, 4, 4, 3, 3)
            };
            RenderScale = renderScale;
            UseFsr = useFsr;
            FpsLimit = fpsLimit;
            VSync = vSync;
        }
    }

    internal static class GraphicsCalibration
    {
        // Starting estimates, not benchmark results. Rows range from shared/unknown
        // graphics to high-end dedicated cards. Columns follow GraphicsProfile.
        private static readonly int[] PixelBudgets =
            { 1280 * 720, 1920 * 1080, 2560 * 1440, 3840 * 2160 };

        private static readonly int[,] FrameTargets =
        {
            {  45, 30, 30 },
            {  60, 45, 30 },
            {  90, 60, 45 },
            { 144, 60, 60 }
        };

        internal static GraphicsRecommendation Calculate(GraphicsProfile profile, GraphicsHardware hardware,
            int width, int height, double refreshHz, int maximumFps)
        {
            int gpu = GpuTier(hardware);
            long pixels = (long)Math.Max(1, width) * Math.Max(1, height);
            int budget = PixelBudgets[gpu];
            // Leave headroom for upscaling when driving a larger display.
            int tier = pixels > budget * 1.25 ? Math.Max(0, gpu - 1) : gpu;
            int detail = tier + (int)profile;
            float scale = RenderScale(profile, pixels, budget);
            bool useFsr = scale < 1f && hardware.ShaderLevel >= 45;

            // VSync overrides Unity's software limiter. If we cannot identify the
            // monitor refresh or slider bounds, keep the player's existing pair.
            int? fps = null;
            bool? sync = null;
            if (refreshHz >= 15 && refreshHz <= int.MaxValue && maximumFps >= 15)
            {
                int refresh = (int)Math.Round(refreshHz, MidpointRounding.AwayFromZero);
                int target = Math.Min(FrameTargets[tier, (int)profile], SimulationCeiling(hardware));
                fps = Math.Min(target, Math.Min(refresh, maximumFps));
                sync = fps == refresh;
            }

            return new GraphicsRecommendation(detail, scale, useFsr, fps, sync);
        }

        private static int GpuTier(GraphicsHardware hardware)
        {
            // Integrated GPUs may report a large share of system RAM as video memory.
            // Require a recognized dedicated family before trusting the memory figure.
            string name = (hardware.GpuName ?? "").ToUpperInvariant().Replace("(TM)", "");
            bool dedicated = Regex.IsMatch(name, @"\b(GTX |RTX |RADEON RX |ARC [AB])\d")
                || name.Contains("RADEON PRO ")
                || (name.Contains("QUADRO") && hardware.GpuVendor?.IndexOf("NVIDIA",
                    StringComparison.OrdinalIgnoreCase) >= 0);
            if (!dedicated || hardware.ShaderLevel < 45 || hardware.VideoMemoryMb < 3000)
                return 0;

            // Reserve the 4K budget for higher series (RTX xx70+, RX x700+ or RX 9070+).
            // A large memory option alone doesn't improve a card's throughput.
            if (hardware.VideoMemoryMb >= 11000 && Regex.IsMatch(name, @"\b(RTX \d\d[7-9]0|RX \d[7-9]\d\d|RX 90[7-9]0)"))
                return 3;
            if (hardware.VideoMemoryMb >= 5500) return 2;
            return 1;
        }

        private static int SimulationCeiling(GraphicsHardware hardware)
        {
            // A busy ship can be CPU-bound even at low resolution. Restrict the
            // target independently so a slow CPU alone never blurs the picture.
            if (hardware.ProcessorCount < 4 || hardware.SystemMemoryMb < 7500)
                return 30;
            if (hardware.ProcessorCount < 8 || hardware.SystemMemoryMb < 11000
                || hardware.ProcessorFrequencyMhz is > 0 and < 1800)
                return 60;
            return 144;
        }

        private static float RenderScale(GraphicsProfile profile, long pixels, int budget)
        {
            // Scale acts on each axis. Keep at least a 720p pixel budget on small
            // displays and avoid dropping below half resolution on large ones.
            double bias = profile switch
            {
                GraphicsProfile.Performance => 0.85,
                GraphicsProfile.Quality => 1.15,
                _ => 1
            };
            double desiredPixels = Math.Max(PixelBudgets[0], budget * bias * bias);
            double scale = Math.Sqrt(desiredPixels / pixels);
            return (float)Math.Round(Math.Max(0.5, Math.Min(1, scale)) * 10) / 10f;
        }
    }
}
