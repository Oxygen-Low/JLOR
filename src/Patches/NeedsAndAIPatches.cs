using System;
using System.Reflection;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches
{
    public static class NeedsAndAIPatches
    {
        private static readonly FieldInfo? _needsListField = AccessTools.Field(typeof(CharacterNeeds), "_needsList");
        private static readonly MethodInfo? _updateNearlyCriticalMethod = AccessTools.Method(typeof(CharacterNeeds), "UpdateAnyNeedIsNearlyCriticalTag");

        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                // 1. Fix CharacterNeeds.SetNeed index bounds
                var setNeedMethod = AccessTools.Method(
                    typeof(CharacterNeeds),
                    nameof(CharacterNeeds.SetNeed),
                    new[] { typeof(int), typeof(float) }
                );

                if (setNeedMethod != null)
                {
                    harmony.Patch(setNeedMethod, prefix: new HarmonyMethod(typeof(NeedsAndAIPatches), nameof(SetNeed_Prefix)));
                    Plugin.LogInfo("Successfully patched CharacterNeeds.SetNeed");
                }
                else
                {
                    Plugin.LogWarning("CharacterNeeds.SetNeed method not found.");
                }

                // 2. Fix CharacterNeeds.UpdateAnyNeedIsNearlyCriticalTag
                if (_updateNearlyCriticalMethod != null)
                {
                    harmony.Patch(_updateNearlyCriticalMethod, prefix: new HarmonyMethod(typeof(NeedsAndAIPatches), nameof(UpdateAnyNeedIsNearlyCriticalTag_Prefix)));
                    Plugin.LogInfo("Successfully patched CharacterNeeds.UpdateAnyNeedIsNearlyCriticalTag");
                }
                else
                {
                    Plugin.LogWarning("CharacterNeeds.UpdateAnyNeedIsNearlyCriticalTag method not found.");
                }

                // 3. Fix NeedIsThresholdGenericPrecondition.Qualify null checks
                var qualifyMethod = AccessTools.Method(
                    typeof(NeedIsThresholdGenericPrecondition),
                    nameof(NeedIsThresholdGenericPrecondition.Qualify),
                    new[] { typeof(CharacterHandle) }
                );

                if (qualifyMethod != null)
                {
                    harmony.Patch(qualifyMethod, prefix: new HarmonyMethod(typeof(NeedsAndAIPatches), nameof(NeedThresholdQualify_Prefix)));
                    Plugin.LogInfo("Successfully patched NeedIsThresholdGenericPrecondition.Qualify");
                }
                else
                {
                    Plugin.LogWarning("NeedIsThresholdGenericPrecondition.Qualify method not found.");
                }

                // 4. Fix WorkManager.CharacterUnassignedOrOnInterruptible.Qualify
                Type? unassignedType = AccessTools.Inner(typeof(WorkManager), "CharacterUnassignedOrOnInterruptible");
                if (unassignedType != null)
                {
                    var unassignedQualifyMethod = AccessTools.Method(unassignedType, "Qualify", new[] { typeof(ITask), typeof(CharacterHandle) });
                    if (unassignedQualifyMethod != null)
                    {
                        harmony.Patch(unassignedQualifyMethod, prefix: new HarmonyMethod(typeof(NeedsAndAIPatches), nameof(CharacterUnassignedQualify_Prefix)));
                        Plugin.LogInfo("Successfully patched WorkManager.CharacterUnassignedOrOnInterruptible.Qualify");
                    }
                    else
                    {
                        Plugin.LogWarning("WorkManager.CharacterUnassignedOrOnInterruptible.Qualify method not found.");
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply Needs and AI patches: {ex}");
            }
        }

        public static bool SetNeed_Prefix(CharacterNeeds __instance, int index, float value)
        {
            try
            {
                var needsList = _needsListField?.GetValue(__instance) as System.Collections.IList;
                if (needsList == null || index < 0 || index >= needsList.Count)
                {
                    return false;
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in SetNeed_Prefix: {ex.Message}");
                return false;
            }
            return true;
        }

        public static bool UpdateAnyNeedIsNearlyCriticalTag_Prefix(CharacterNeeds __instance)
        {
            try
            {
                var needsList = _needsListField?.GetValue(__instance) as System.Collections.IList;
                if (needsList == null || needsList.Count == 0)
                {
                    return false;
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in UpdateAnyNeedIsNearlyCriticalTag_Prefix: {ex.Message}");
                return false;
            }
            return true;
        }

        public static bool NeedThresholdQualify_Prefix(
            NeedIsThresholdGenericPrecondition __instance,
            CharacterHandle character,
            ref bool __result)
        {
            if (character == null || character.Needs == null)
            {
                __result = false;
                return false;
            }
            return true;
        }

        public static bool CharacterUnassignedQualify_Prefix(
            object __instance,
            ITask task,
            CharacterHandle character,
            ref bool __result)
        {
            if (character == null)
            {
                __result = false;
                return false;
            }
            return true;
        }
    }
}
