using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using JLOR.Calibration;
using JLOR.UI;
using LoG.LBY.Game;

namespace JLOR.Patches
{
    internal static class DisplayCalibrationPatches
    {
        // Display normally rebuilds its temporary quality object from live settings on
        // every visit. Keep the same editable object until the parent saves or reverts.
        private static readonly ConditionalWeakTable<DisplaySettingsUIScreen, DisplayCalibration> Sessions = new();

        internal static void ApplyPatches(Harmony harmony)
        {
            try
            {
                var display = typeof(DisplaySettingsUIScreen);
                harmony.Patch(AccessTools.DeclaredMethod(display, nameof(DisplaySettingsUIScreen.ApplyTemporaryData)),
                    postfix: new HarmonyMethod(typeof(DisplayCalibrationPatches), nameof(Finish)));
                harmony.Patch(AccessTools.DeclaredMethod(display, nameof(DisplaySettingsUIScreen.ResetTemporaryData)),
                    postfix: new HarmonyMethod(typeof(DisplayCalibrationPatches), nameof(Revert)));
                harmony.Patch(AccessTools.DeclaredMethod(display, "OnShowStart"),
                    postfix: new HarmonyMethod(typeof(DisplayCalibrationPatches), nameof(OnDisplayShown)));
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Could not register graphics calibration: {ex}");
            }
        }

        private static void OnDisplayShown(DisplaySettingsUIScreen __instance)
        {
            try
            {
                var session = Sessions.GetValue(__instance, screen => new DisplayCalibration(screen));
                session.Reopen();
                GraphicsCalibrationUI.Ensure(__instance, session.Start);
            }
            catch (Exception ex)
            {
                // An exception escaping a show callback stalls the game's screen stack.
                Plugin.LogError($"Could not prepare Display calibration: {ex}");
            }
        }

        private static void Finish(DisplaySettingsUIScreen __instance) => Sessions.Remove(__instance);

        private static void Revert(DisplaySettingsUIScreen __instance)
        {
            try
            {
                if (Sessions.TryGetValue(__instance, out var session))
                    session.Revert();
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not restore live settings before the profile reload: {ex.Message}");
            }
            finally
            {
                Finish(__instance);
            }
        }

        internal static bool HasChanges(DisplaySettingsUIScreen screen) =>
            Sessions.TryGetValue(screen, out var session) && session.HasChanges;
    }
}
