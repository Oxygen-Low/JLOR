using BepInEx.Configuration;

namespace JLOR.Performance;

// Read once at startup. Harmony hooks and their associated cleanup must stay paired
// for the lifetime of the process, even if an external editor reloads the config.
internal static class PerformanceSettings
{
    public static bool OptimizeCrew { get; private set; } = true;
    public static bool OptimizeEnvironment { get; private set; } = true;
    public static bool OptimizeSavePreviews { get; private set; } = true;
    public static bool OptimizeFaces { get; private set; } = true;
    public static bool OptimizeManifest { get; private set; } = true;
    public static bool ReduceDistantAnimations { get; private set; }
    public static bool AdaptiveResolution { get; private set; }
    public static bool LimitCosmeticParticles { get; private set; }
    public static bool Monitor { get; private set; }

    public static void Initialize(ConfigFile config)
    {
        bool Option(string key, bool defaultValue, string description) =>
            config.Bind("Performance", key, defaultValue, description + " Restart to apply.").Value;

        OptimizeCrew = Option(nameof(OptimizeCrew), true, "Reuse crew assignment work, index deliveries and skip redundant path checks.");
        OptimizeEnvironment = Option(nameof(OptimizeEnvironment), true, "Cache room oxygen equipment and speed up fire propagation checks.");
        OptimizeSavePreviews = Option(nameof(OptimizeSavePreviews), true, "Resize save previews on the GPU and load saved pictures on demand.");
        OptimizeFaces = Option(nameof(OptimizeFaces), true, "Reuse facial material lookups and correct the left eye update cache.");
        OptimizeManifest = Option(nameof(OptimizeManifest), true, "Update changed crew cards and defer offscreen cards on supported layouts.");
        ReduceDistantAnimations = Option(nameof(ReduceDistantAnimations), false, "Reduce cosmetic facial animation updates for distant crew.");
        AdaptiveResolution = Option(nameof(AdaptiveResolution), false, "Adjust internal render resolution during gameplay based on frame times.");
        LimitCosmeticParticles = Option(nameof(LimitCosmeticParticles), false, "Reduce decorative particle effects in busy scenes.");
        Monitor = Option(nameof(Monitor), false, "Log frame, memory, collection, work, hauling and save timings to the BepInEx log.");
    }
}
