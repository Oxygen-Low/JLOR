using System;
using System.Reflection;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches
{
    public static class CrewAndShiftPatches
    {
        private static readonly MethodInfo? _cleanupMethod =
            AccessTools.Method(typeof(ShiftManager), "CleanupOnDayNightShiftChange");

        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                // 1. Shift change cleanup patch
                if (_cleanupMethod != null)
                {
                    harmony.Patch(_cleanupMethod, prefix: new HarmonyMethod(typeof(CrewAndShiftPatches), nameof(CleanupOnDayNightShiftChange_Prefix)));
                    Plugin.LogInfo("Successfully patched ShiftManager.CleanupOnDayNightShiftChange");
                }
                else
                {
                    Plugin.LogWarning("ShiftManager.CleanupOnDayNightShiftChange method not found.");
                }

                // 2. Character handle lookup safety patch
                var getCharacterMethod = AccessTools.Method(typeof(CharacterManager), nameof(CharacterManager.GetCharacter), new[] { typeof(uint) });
                if (getCharacterMethod != null)
                {
                    harmony.Patch(getCharacterMethod, prefix: new HarmonyMethod(typeof(CrewAndShiftPatches), nameof(GetCharacter_Prefix)));
                    Plugin.LogInfo("Successfully patched CharacterManager.GetCharacter");
                }
                else
                {
                    Plugin.LogWarning("CharacterManager.GetCharacter method not found.");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply Crew and Shift patches: {ex}");
            }
        }

        public static bool CleanupOnDayNightShiftChange_Prefix(ShiftManager __instance)
        {
            try
            {
                // NOTE: ShiftManager has no "_workManager" field, so this lookup always yields null.
                // Never skip the original here, otherwise shift-change cleanup would never run.
                var workManagerField = AccessTools.Field(typeof(ShiftManager), "_workManager");
                var workManager = workManagerField?.GetValue(__instance) as WorkManager;
                if (workManager == null)
                    return true;

                return true;
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in CleanupOnDayNightShiftChange_Prefix: {ex.Message}");
                return true;
            }
        }

        public static bool GetCharacter_Prefix(CharacterManager __instance, uint characterId, ref CharacterHandle? __result)
        {
            if (characterId == 0)
            {
                __result = null;
                return false;
            }
            return true;
        }
    }
}
