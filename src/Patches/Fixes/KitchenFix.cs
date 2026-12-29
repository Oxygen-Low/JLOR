#nullable disable
using System.Collections.Generic;
using HarmonyLib;
using LoG.LBY.Game;

namespace JLOR.Patches.Fixes;

// Kitchen supply fix: fridge-to-kitchen deliveries are same-deck hauls, which sit
// in the last hauling tier and starve while cross-deck hauls keep coming.
// Treat every delivery into a kitchen like a player-ordered priority haul.
[HarmonyPatch]
internal static class KitchenHaulingPatch
{
    private static readonly System.Reflection.MethodInfo SetPriority =
        AccessTools.PropertySetter(typeof(ResourceAllotmentDistributionTask), "Priority");

    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        var type = typeof(ResourceAllotmentDistributionTask);
        yield return AccessTools.Method(type, "Setup");
        yield return AccessTools.Method(type, "AddToAmountForUncollectedTask");
        yield return AccessTools.Method(type, "RecalculatePriorities");
        yield return AccessTools.Method(type, "OnPostDeserialize");
    }

    private static void Postfix(ResourceAllotmentDistributionTask __instance, List<HaulingTarget> ___HaulingTargets)
    {
        if (!Tuning.KitchenFirst)
        {
            return;
        }
        foreach (var target in ___HaulingTargets)
        {
            if (target == null || target.IsCollecting || target.Target == null)
            {
                continue;
            }
            var placeable = target.Target.Placeable;
            if (placeable != null && placeable.PlacedFrom != null && placeable.PlacedFrom.name.Contains("Galley_Kitchen"))
            {
                SetPriority.Invoke(__instance, new object[] { ResourceStoragePriority.OrderPriority });
                return;
            }
        }
    }
}
