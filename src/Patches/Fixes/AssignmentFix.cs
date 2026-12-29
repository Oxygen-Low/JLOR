#nullable disable
using System.Runtime.CompilerServices;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches.Fixes;

// Hauling starvation fix. The game hands out hauls in list order with no notion
// of waiting time, and same-deck hauls sit below all cross-deck hauls.
internal static class HaulAge
{
    private class Info
    {
        public float Since = Time.time;
    }

    private static readonly ConditionalWeakTable<ResourceAllotmentDistributionTask, Info> Ages = new();

    public static float Since(ResourceAllotmentDistributionTask task) => Ages.GetOrCreateValue(task).Since;

    public static void Reset(ResourceAllotmentDistributionTask task) => Ages.Remove(task);
}

// Tasks are pooled, so a reused one starts waiting from zero
[HarmonyPatch(typeof(ResourceAllotmentDistributionTask), "Setup")]
internal static class HaulAgeResetPatch
{
    private static void Postfix(ResourceAllotmentDistributionTask __instance)
    {
        HaulAge.Reset(__instance);
        HaulAge.Since(__instance);
    }
}

// Same priority: oldest first
[HarmonyPatch(typeof(ResourceAllotmentDistributionManager), "CompareDeliveryTasks")]
internal static class HaulOrderPatch
{
    private static void Postfix(ITask x, ITask y, ref int __result)
    {
        if (__result == 0 && x is ResourceAllotmentDistributionTask a && y is ResourceAllotmentDistributionTask b)
        {
            __result = HaulAge.Since(a).CompareTo(HaulAge.Since(b));
        }
    }
}

// A haul that has waited too long also qualifies for the higher cross-deck tier.
// It stays in its own tier as well, so no running haul gets interrupted.
[HarmonyPatch(typeof(HaulingInScopeGenericTaskPrecondition), nameof(HaulingInScopeGenericTaskPrecondition.Qualify))]
internal static class HaulPromotionPatch
{
    private static void Postfix(ITask task, bool ____invert, HaulScopeCheck ____scope, ref bool __result)
    {
        if (__result || !____invert || ____scope != HaulScopeCheck.Deck || Tuning.HaulMaxWait <= 0f)
        {
            return;
        }
        if (task is ResourceAllotmentDistributionTask haul && Time.time - HaulAge.Since(haul) > Tuning.HaulMaxWait)
        {
            __result = true;
        }
    }
}
