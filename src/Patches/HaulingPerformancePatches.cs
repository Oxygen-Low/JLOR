using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using JLOR.Performance;
using LoG.LBY.Game;
using Manager = LoG.LBY.Game.ResourceAllotmentDistributionManager;
using Route = LoG.LBY.Game.ResourceAllotmentDistributionTask;
using Request = LoG.LBY.Game.ResourceAllotmentRequests;

namespace JLOR.Patches
{
    internal static class HaulingPerformancePatches
    {
        private static readonly HaulRouteIndex<Request, ResourcesValues> Index = new();
        private static readonly List<ResourcesValues> Empty = new();
        private static readonly FieldInfo Targets = AccessTools.Field(typeof(Route), "HaulingTargets");
        private static Manager? _owner;
        private static bool _built;
        private static int _depth;

        public static void ApplyPatches(Harmony harmony)
        {
            if (Targets?.FieldType != typeof(List<HaulingTarget>))
                throw new MissingFieldException(typeof(Route).Name, "HaulingTargets");
            var patch = typeof(HaulingPerformancePatches);
            harmony.Patch(AccessTools.Method(typeof(Route), nameof(Route.Setup)),
                postfix: new HarmonyMethod(patch, nameof(RouteChanged)));
            harmony.Patch(AccessTools.Method(typeof(Route), nameof(Route.AddToAmountForUncollectedTask)),
                postfix: new HarmonyMethod(patch, nameof(AfterMerge)));
            harmony.Patch(AccessTools.Method(typeof(Manager), "ReduceByCurrentRoutes"),
                prefix: new HarmonyMethod(patch, nameof(TryReduce)));
            harmony.Patch(AccessTools.Method(typeof(Manager), "CalculateAndAddNewAllotments"),
                prefix: new HarmonyMethod(patch, nameof(BeginPass)),
                finalizer: new HarmonyMethod(patch, nameof(EndPass)));
        }

        // The supervisor runs this pass synchronously. Fall back for both callers
        // on re-entry, and always release references, including on exceptions.
        private static void BeginPass(Manager __instance)
        {
            _owner = ++_depth == 1 ? __instance : null;
        }

        private static void EndPass()
        {
            if (_depth == 0 || --_depth != 0) return;
            _owner = null;
            _built = false;
            Index.Clear();
        }

        private static void Build(List<Route> routes)
        {
            for (int i = 0; i < routes.Count; i++)
            {
                foreach (var target in (List<HaulingTarget>)Targets.GetValue(routes[i])!)
                {
                    if (ReferenceEquals(target.Target, null)) continue;
                    Index.GetOrAdd(target.Target, target.IsCollecting).Add(i, target.Amount, target.Amount.SumOfAllValues());
                }
            }
            _built = true;
        }

        private static void AfterMerge(bool __result, Request surplusSource, Request demandSource)
        {
            if (__result) RouteChanged(surplusSource, demandSource);
        }

        private static void RouteChanged(Request source, Request destination)
        {
            if (!_built || ReferenceEquals(_owner, null)) return;
            Index.RouteChanged(source, destination);
        }

        private static bool TryReduce(Manager __instance, Request source, ResourcesValues amount, bool isDemand,
            List<Route> ____haulingRouteTasks, ref (ResourcesValues, int) __result)
        {
            if (!ReferenceEquals(_owner, __instance) || ReferenceEquals(source, null)) return true;
            try
            {
                // Build lazily, after the original pass has removed cancelled routes.
                if (!_built) Build(____haulingRouteTasks);
                var bucket = Index.Find(source, !isDemand);
                if (bucket != null && bucket.Dirty)
                {
                    // Only these endpoints can have changed. Recover the exact route
                    // order, including merges into an earlier, partially filled route.
                    bucket.Reset();
                    for (int i = 0; i < ____haulingRouteTasks.Count; i++)
                        if (____haulingRouteTasks[i].TryGetAmountAtRAR(source, out var value, !isDemand))
                            bucket.Add(i, value, value.SumOfAllValues());
                }

                var reduced = amount.ReduceByAggregate(bucket?.Amounts ?? Empty);
                __result = (ResourcesValues.Max(ResourcesValues.Zero, reduced), bucket?.Total ?? 0);
                return false;
            }
            catch (Exception ex)
            {
                _owner = null;
                Plugin.LogWarning($"Using original route calculations for this pass. {ex.Message}");
                return true;
            }
        }
    }
}
