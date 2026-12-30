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
