using System;
using HarmonyLib;
using JLOR.UI;
using JLOR.Performance;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches
{
    public static class PatchManager
    {
        public static void ApplyPatches(Harmony harmony)
        {
            PatchMethod(harmony, typeof(LBYAppManager), "Awake", postfix: nameof(AppManager_Awake));
            PatchMethod(harmony, typeof(LBYAppManager), "PostInitialize", postfix: nameof(AppManager_PostInitialize));

            PatchMethod(harmony, typeof(LBYMainMenuState), "OnEnter", postfix: nameof(MainMenuState_OnEnter));

            PatchMethod(harmony, typeof(MainMenuUIScreen), "Initialize", postfix: nameof(MainMenu_Initialize));
            PatchMethod(harmony, typeof(MainMenuUIScreen), "OnShowStart", postfix: nameof(MainMenu_OnShowStart));
            PatchMethod(harmony, typeof(MainMenuUIScreen), "SetupAsFirstInteraction", postfix: nameof(MainMenu_SetupAsFirstInteraction));
            PatchMethod(harmony, typeof(MainMenuUIScreen), "ToggleLoadAndContinueButtonsActive", postfix: nameof(MainMenu_ToggleButtons));

            SaveAndCameraPatches.ApplyPatches(harmony);
            SpacecraftPatches.ApplyPatches(harmony);
            TopBarAndAlertPatches.ApplyPatches(harmony);
            NeedsAndAIPatches.ApplyPatches(harmony);
            SaveCrashPatches.ApplyPatches(harmony);
            NavigationPatches.ApplyPatches(harmony);
            SimulationPatches.ApplyPatches(harmony);
            CrewAndShiftPatches.ApplyPatches(harmony);
            CrewManifestPatches.ApplyPatches(harmony);
            SaveDiskSpacePatches.ApplyPatches(harmony);
            SettingsPatches.ApplyPatches(harmony);
            Install(AudioSettingsPatches.ApplyPatches);
            DisplayCalibrationPatches.ApplyPatches(harmony);
            StatusVFXPatches.ApplyPatches(harmony);
            StuckMessagePatches.ApplyPatches(harmony);
            JLOR.Patches.Fixes.FixPatches.ApplyPatches(harmony);

            if (PerformanceSettings.OptimizeEnvironment) Install(EnvironmentPerformancePatches.ApplyPatches);
            if (PerformanceSettings.OptimizeCrew) Install(WorkPerformancePatches.ApplyPatches);
            Install(GraphicsPerformancePatches.ApplyPatches);
            if (PerformanceSettings.Monitor) Install(PerformanceRunner.InstallTimings);

            void Install(Action<Harmony> register)
            {
                try { register(harmony); }
                catch (Exception ex) { Plugin.LogWarning($"Could not install {register.Method.DeclaringType?.Name}: {ex}"); }
            }
        }

        private static void PatchMethod(Harmony harmony, Type targetType, string methodName, string? prefix = null, string? postfix = null)
        {
            try
            {
                var original = AccessTools.Method(targetType, methodName);
                if (original == null)
                {
                    Plugin.LogWarning($"Method {targetType.Name}.{methodName} not found.");
                    return;
                }

                var prefixMethod = prefix != null ? new HarmonyMethod(typeof(PatchManager), prefix) : null;
                var postfixMethod = postfix != null ? new HarmonyMethod(typeof(PatchManager), postfix) : null;

                harmony.Patch(original, prefixMethod, postfixMethod);
                Plugin.LogInfo($"Successfully patched {targetType.Name}.{methodName}");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to patch {targetType.Name}.{methodName}: {ex}");
            }
        }

        private static void AppManager_Awake(LBYAppManager __instance)
        {
            Plugin.LogInfo("LBYAppManager.Awake called!");
        }

        private static void AppManager_PostInitialize(LBYAppManager __instance)
        {
            Plugin.LogInfo("LBYAppManager.PostInitialize called!");
        }

        private static void MainMenuState_OnEnter(LBYMainMenuState __instance)
        {
            Plugin.LogInfo("LBYMainMenuState.OnEnter called!");
            try
            {
                if (!JLOR.Setup.BepInExSetupPrompt.HandleMainMenuEntered())
                    JLOR.Update.UpdateRunner.OnMainMenuEntered();
            }
            catch (Exception ex)
            {
                // An exception here aborts the game's state transition into the main menu,
                // after which neither New Game nor Load Game can start.
                Plugin.LogError($"Main menu startup checks failed: {ex}");
            }
            ScanMainMenu();
        }

        private static void MainMenu_Initialize(MainMenuUIScreen __instance)
        {
            Plugin.LogInfo("MainMenuUIScreen.Initialize called!");
            MenuIndicator.EnsureIndicator(__instance);
        }

        private static void MainMenu_OnShowStart(MainMenuUIScreen __instance)
        {
            Plugin.LogInfo("MainMenuUIScreen.OnShowStart called!");
            MenuIndicator.EnsureIndicator(__instance);
        }

        private static void MainMenu_SetupAsFirstInteraction(MainMenuUIScreen __instance)
        {
            Plugin.LogInfo("MainMenuUIScreen.SetupAsFirstInteraction called!");
            MenuIndicator.EnsureIndicator(__instance);
        }

        private static void MainMenu_ToggleButtons(MainMenuUIScreen __instance)
        {
            Plugin.LogInfo("MainMenuUIScreen.ToggleLoadAndContinueButtonsActive called!");
            MenuIndicator.EnsureIndicator(__instance);
        }

        public static void ScanMainMenu()
        {
            try
            {
                // Only find the active scene MainMenuUIScreen if one is currently present.
                // Never use Resources.FindObjectsOfTypeAll as it traverses the entire Unity asset database in memory!
                var menu = UnityEngine.Object.FindObjectOfType<MainMenuUIScreen>();
                if (menu != null && menu.gameObject != null)
                {
                    if (!string.IsNullOrEmpty(menu.gameObject.scene.name) || menu.transform.parent != null)
                    {
                        MenuIndicator.EnsureIndicator(menu);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error scanning main menu: {ex}");
            }
        }
    }
}
