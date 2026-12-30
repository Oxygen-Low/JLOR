using HarmonyLib;
using JLOR.Performance;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches;

internal static class GraphicsPerformancePatches
{
    internal static void ApplyPatches(Harmony harmony)
    {
        if (PerformanceSettings.OptimizeFaces || PerformanceSettings.ReduceDistantAnimations)
            CrewFaces.Install(harmony);
        if (PerformanceSettings.LimitCosmeticParticles)
            CosmeticParticles.Install(harmony);
    }

    internal static void Tick()
    {
        if (PerformanceSettings.LimitCosmeticParticles)
            CosmeticParticles.Tick();

        if (!PerformanceSettings.ReduceDistantAnimations && !PerformanceSettings.AdaptiveResolution) return;
        var app = LBYAppManager.Instance;
        var ui = app?.LBYUIManager;
        var hud = ui?.ManagementModeHudUIController;
        bool gameplay = Application.isFocused && Time.timeScale > 0f &&
            app?.LBYGameplayState is { IsRunning: true, IsFinishing: false } &&
            ui != null &&
            ((hud != null && hud.IsVisible && !hud.Suppressed) ||
             (ui.BuildHUDView != null && ui.BuildHUDView.IsVisible)) && !ui.IsShowingSystemUI();

        if (PerformanceSettings.AdaptiveResolution)
            AdaptiveRenderScale.Tick(gameplay);
        if (PerformanceSettings.ReduceDistantAnimations)
            CrewFaces.PrepareFrame(gameplay ? hud : null);
    }

    internal static void Restore()
    {
        if (PerformanceSettings.AdaptiveResolution) AdaptiveRenderScale.Restore();
        if (PerformanceSettings.LimitCosmeticParticles) CosmeticParticles.Restore();
        if (PerformanceSettings.ReduceDistantAnimations) CrewFaces.PrepareFrame(null);
    }
}
