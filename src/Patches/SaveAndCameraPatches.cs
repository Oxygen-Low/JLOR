using System;
using System.Reflection;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches
{
    public static class SaveAndCameraPatches
    {
        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                var cameraScreenshotMethod = AccessTools.Method(typeof(CameraManager), "TakeScreenshot");
                if (cameraScreenshotMethod != null)
                {
                    harmony.Patch(cameraScreenshotMethod, prefix: new HarmonyMethod(typeof(SaveAndCameraPatches), nameof(TakeScreenshot_Prefix)));
                    Plugin.LogInfo("Successfully patched CameraManager.TakeScreenshot");
                }
                else
                {
                    Plugin.LogWarning("CameraManager.TakeScreenshot method not found.");
                }

                var gatherAllDataMethod = AccessTools.Method(typeof(MetaGameSaveBlock), nameof(MetaGameSaveBlock.GatherAllData));
                if (gatherAllDataMethod != null)
                {
                    harmony.Patch(gatherAllDataMethod, prefix: new HarmonyMethod(typeof(SaveAndCameraPatches), nameof(GatherAllData_Prefix)));
                    Plugin.LogInfo("Successfully patched MetaGameSaveBlock.GatherAllData");
                }
                else
                {
                    Plugin.LogWarning("MetaGameSaveBlock.GatherAllData method not found.");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply Save and Camera patches: {ex}");
            }
        }

        public static bool TakeScreenshot_Prefix(CameraManager __instance)
        {
            try
            {
                if (Camera.main == null)
                {
                    return false; // Skip screenshot capture when Camera.main is null to prevent null ref
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in TakeScreenshot_Prefix: {ex.Message}");
            }

            return true;
        }

        public static bool GatherAllData_Prefix(MetaGameSaveBlock __instance)
        {
            try
            {
                if (__instance.Screenshot != null)
                {
                    UnityEngine.Object.Destroy(__instance.Screenshot);
                }
            }
            catch
            {
                // Non-fatal
            }

            return true;
        }
    }
}
