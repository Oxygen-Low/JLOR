using System;
using System.Collections.Generic;
using System.Reflection;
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
                var confirm = new HarmonyMethod(typeof(DisplayCalibrationPatches), nameof(ConfirmBeforeSaveOrExit));
                foreach (string method in new[] { "SavePressed", "ExitToMainMenuPressed", "ExitToDesktopPressed" })
                    harmony.Patch(AccessTools.DeclaredMethod(typeof(InGameSettingsUIScreen), method), prefix: confirm);
                harmony.Patch(AccessTools.DeclaredMethod(typeof(PauseMenuUIController), "OnHideStart"),
                    postfix: new HarmonyMethod(typeof(DisplayCalibrationPatches), nameof(OnPauseClosed)));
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

        private static DisplaySettingsUIScreen? PendingDisplay(SettingsUIScreen parent)
        {
            var screens = (List<UIScreenCamera>)AccessTools.Field(typeof(SettingsUIScreen), "_subSettingUIScreens")
                .GetValue(parent);
            return screens.Find(s => s is DisplaySettingsUIScreen display &&
                Sessions.TryGetValue(display, out var session) && session.HasChanges) as DisplaySettingsUIScreen;
        }

        // Loading another run can close the pause menu without going through
        // Resume. Only discard work that hasn't already gone through Save/Revert.
        private static void OnPauseClosed(PauseMenuUIController __instance)
        {
            try
            {
                var parent = (InGameSettingsUIScreen)AccessTools.Property(typeof(PauseMenuUIController), "_pauseScreen")
                    .GetValue(__instance);
                if (parent != null && PendingDisplay(parent) is { } display)
                    display.ResetTemporaryData();
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not clear pending calibration when leaving pause: {ex.Message}");
            }
        }

        // A game save also saves the player profile, including the live FPS and
        // resolution. Use the same confirmation as Resume before saving or exiting.
        private static bool ConfirmBeforeSaveOrExit(InGameSettingsUIScreen __instance, MethodBase __originalMethod)
        {
            try
            {
                if (PendingDisplay(__instance) == null)
                    return true;

                var proceed = (Action)((MethodInfo)__originalMethod).CreateDelegate(typeof(Action), __instance);
                var prompt = AccessTools.Method(typeof(SettingsUIScreen), "CheckIfConfirmSettingsNeeded");
                return !(bool)prompt.Invoke(__instance, new object[] { proceed, proceed });
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not check for pending calibration: {ex.Message}");
                return true;
            }
        }
    }
}
