using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using LoG.LBY.Game;

namespace JLOR.Patches
{
    internal static class WorkPerformancePatches
    {
        public static void ApplyPatches(Harmony harmony)
        {
            TryApply("idle crew tile tracking", () => IdleCrewPatches.ApplyPatches(harmony));
            TryApply("haul route indexing", () => HaulingPerformancePatches.ApplyPatches(harmony));
            TryApply("sorted job pooling", () => harmony.Patch(
                AccessTools.Method(typeof(WorkManager), "EvaluateBehaviour"),
                transpiler: new HarmonyMethod(typeof(WorkPerformancePatches), nameof(PoolSortedJobs))));
        }

        private static void TryApply(string name, Action apply)
        {
            try
            {
                apply();
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not enable {name}. {ex.Message}");
            }
        }

        // EvaluateBehaviour already recycles the previous batch at its start.
        // Only the sorted branch discards each batch immediately after assigning.
        private static IEnumerable<CodeInstruction> PoolSortedJobs(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            IEnumerable<CodeInstruction> KeepOriginal()
            {
                Plugin.LogWarning("Unrecognized sorted task cleanup, preserving the original work evaluation.");
                return code;
            }

            var manager = typeof(WorkManager);
            var assign = AccessTools.Method(manager, "AssignCharactersToCurrentTasks");
            var jobs = AccessTools.Field(manager, "_currentTaskAssignments");
            var pool = AccessTools.Field(manager, "_taskAssignmentsPool");
            var entry = AccessTools.Inner(manager, "TaskAssignments");
            if (entry == null || assign == null || jobs?.FieldType != typeof(List<>).MakeGenericType(entry)
                || pool?.FieldType != typeof(Stack<>).MakeGenericType(entry))
                return KeepOriginal();

            var clear = jobs.FieldType.GetMethod(nameof(List<object>.Clear));
            int match = -1;
            for (int i = 3; i < code.Count; i++)
            {
                if (code[i - 3].Calls(assign) && code[i - 2].opcode == OpCodes.Ldarg_0
                    && code[i - 1].LoadsField(jobs) && code[i].Calls(clear))
                {
                    if (match != -1 || code[i].blocks.Count != 0)
                        return KeepOriginal();
                    match = i;
                }
            }
            if (match < 0)
                return KeepOriginal();

            var recycle = AccessTools.Method(typeof(WorkPerformancePatches), nameof(Recycle))
                .MakeGenericMethod(entry);
            // Reuse the Clear instruction so any branch targeting it still
            // enters the replacement with the existing list on the stack.
            code[match].opcode = OpCodes.Ldarg_0;
            code[match].operand = null;
            code.Insert(match + 1, new CodeInstruction(OpCodes.Ldfld, pool));
            code.Insert(match + 2, new CodeInstruction(OpCodes.Call, recycle));
            return code;
        }

        // T is the game's private WorkManager.TaskAssignments. SetupForTask
        // resets the pooled object and clears its scored-character buffer.
        private static void Recycle<T>(List<T> jobs, Stack<T> pool)
        {
            foreach (var job in jobs)
                pool.Push(job);
            jobs.Clear();
        }
    }
}
