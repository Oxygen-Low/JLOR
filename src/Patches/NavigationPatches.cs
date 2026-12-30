using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using JLOR.Performance;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches
{
    public static class NavigationPatches
    {
        private static readonly FieldInfo? _turboLiftDictField =
            AccessTools.Field(typeof(CrossDeckTravelManager), "_turboLiftsByPathfindingArea");
        private static readonly FieldInfo? _turboLiftsField =
            AccessTools.Field(typeof(CrossDeckTravelManager), "_turboLifts");
        private static bool _useFrameCache;

        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                var cacheTurboLiftsMethod = AccessTools.Method(
                    typeof(CrossDeckTravelManager),
                    "CacheTurboLifts"
                );

                if (cacheTurboLiftsMethod != null)
                {
                    if (PerformanceSettings.OptimizeCrew && TryUseFrameCache(harmony, cacheTurboLiftsMethod))
                        return;

                    harmony.Patch(
                        cacheTurboLiftsMethod,
                        prefix: new HarmonyMethod(typeof(NavigationPatches), nameof(CacheTurboLifts_Prefix))
                    );
                    Plugin.LogInfo("Successfully patched CrossDeckTravelManager.CacheTurboLifts");
                }
                else
                {
                    Plugin.LogWarning("CrossDeckTravelManager.CacheTurboLifts method not found.");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply Navigation patches: {ex}");
            }
        }

        // Match the game's own per-manager frame guard. Register and deregister can
        // both occur after an earlier lookup in the same frame, including on destroy.
        private static bool TryUseFrameCache(Harmony harmony, MethodInfo cache)
        {
            try
            {
                var manager = typeof(CrossDeckTravelManager);
                var invalidate = new HarmonyMethod(typeof(NavigationPatches), nameof(LiftsChanged));
                harmony.Patch(AccessTools.Method(manager, nameof(CrossDeckTravelManager.RegisterLift)), postfix: invalidate);
                harmony.Patch(AccessTools.Method(manager, nameof(CrossDeckTravelManager.DeregisterLift)), postfix: invalidate);
                harmony.Patch(cache, prefix: new HarmonyMethod(typeof(NavigationPatches), nameof(CleanBeforeRebuild)));
                _useFrameCache = true;
                Plugin.LogInfo("Enabled turbolift cleanup on cache rebuild.");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Turbolift cache unavailable, keeping original cleanup. {ex.Message}");
                return false;
            }
        }

        private static void LiftsChanged(ref int ____cachedTurboLiftsByPathfindingAreaOnFrame)
        {
            if (_useFrameCache)
                ____cachedTurboLiftsByPathfindingAreaOnFrame = -1;
        }

        private static void CleanBeforeRebuild(CrossDeckTravelManager __instance, int ____cachedTurboLiftsByPathfindingAreaOnFrame)
        {
            if (____cachedTurboLiftsByPathfindingAreaOnFrame != Time.frameCount)
                CacheTurboLifts_Prefix(__instance);
        }

        public static bool CacheTurboLifts_Prefix(CrossDeckTravelManager __instance)
        {
            try
            {
                var dict = _turboLiftDictField?.GetValue(__instance) as Dictionary<uint, List<TurboLift>>;
                if (dict != null)
                {
                    foreach (var pair in dict)
                    {
                        pair.Value?.RemoveAll(lift => lift == null || lift.gameObject == null);
                    }
                }

                var list = _turboLiftsField?.GetValue(__instance) as List<TurboLift>;
                list?.RemoveAll(lift => lift == null || lift.gameObject == null);
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in CacheTurboLifts_Prefix: {ex.Message}");
            }
            return true;
        }
    }
}
