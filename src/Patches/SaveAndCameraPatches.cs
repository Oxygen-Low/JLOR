using System;
using HarmonyLib;
using JLOR.Performance;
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

                if (PerformanceSettings.OptimizeSavePreviews && gatherAllDataMethod != null)
                    SavePreviewCache.ApplyPatches(harmony);
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply Save and Camera patches: {ex}");
            }
        }

        public static bool TakeScreenshot_Prefix(CameraManager __instance, int width, int height, bool includeUI,
            ref Texture2D __result)
        {
            try
            {
                if (Camera.main == null)
                {
                    return false; // Skip screenshot capture when Camera.main is null to prevent null ref
                }

                // Feedback screenshots include UI and must keep their normal capture path.
                if (!PerformanceSettings.OptimizeSavePreviews || includeUI || width != 1280 || height != 720)
                    return true;

                var brain = __instance.CinemachineBrain;
                var camera = brain != null ? brain.OutputCamera : null;
                if (camera == null)
                    return false;

                __result = CapturePreview(camera, width, height);
                return false;
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Save preview capture failed, using the game's screenshot routine. {ex.Message}");
            }

            return true;
        }

        private static Texture2D CapturePreview(Camera camera, int width, int height)
        {
            var active = RenderTexture.active;
            var target = camera.targetTexture;
            int mask = camera.cullingMask;
            RenderTexture? frame = null;
            RenderTexture? scaled = null;
            Texture2D? preview = null;
            try
            {
                // Match the original camera projection, even on ultrawide monitors. Only
                // the final preview needs to cross from GPU to CPU for JPEG encoding.
                frame = RenderTexture.GetTemporary(Screen.width, Screen.height, 16, RenderTextureFormat.ARGB32);
                camera.cullingMask = mask & ~LayerMask.GetMask("UI");
                camera.targetTexture = frame;
                RenderTexture.active = frame;
                camera.Render();
                if (frame.width != width || frame.height != height)
                {
                    scaled = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                    frame.filterMode = FilterMode.Bilinear;
                    Graphics.Blit(frame, scaled);
                }

                RenderTexture.active = scaled ?? frame;
                preview = new Texture2D(width, height, TextureFormat.RGBA32, false);
                preview.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                preview.Apply(false, false);
                return preview;
            }
            catch
            {
                if (preview != null) UnityEngine.Object.Destroy(preview);
                throw;
            }
            finally
            {
                RenderTexture.active = active;
                if (camera != null)
                {
                    camera.targetTexture = target;
                    camera.cullingMask = mask;
                }
                if (scaled != null) RenderTexture.ReleaseTemporary(scaled);
                if (frame != null) RenderTexture.ReleaseTemporary(frame);
            }
        }

        public static bool GatherAllData_Prefix(MetaGameSaveBlock __instance)
        {
            try
            {
                SavePreviewCache.ReleaseBeforeCapture(__instance);
            }
            catch
            {
                // Non-fatal
            }

            return true;
        }
    }
}
