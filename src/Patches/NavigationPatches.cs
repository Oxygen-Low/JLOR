using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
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
