using System;
using HarmonyLib;

namespace JLOR.Patches.Fixes
{
    public static class FixPatches
    {
        private static readonly Type[] Patches =
        {
            typeof(TechRequirementNoRoomPatch),
            typeof(HealthGroupMergePatch),
            typeof(SpacecraftBayWarningPatch),
            typeof(HangarBayWarningPatch),
            typeof(RobotChessPatch),
            typeof(DuplicateModularTagPatch),
            typeof(RobotMoralePatch),
            typeof(RobotDespairPatch),
            typeof(KitchenHaulingPatch),
            typeof(HaulAgeResetPatch),
            typeof(HaulOrderPatch),
            typeof(HaulPromotionPatch),
            typeof(StuckJobPatch),
            typeof(AudioEmitterPatch),
            typeof(AudioStackPatch),
        };

        public static void ApplyPatches(Harmony harmony)
        {
            foreach (var patch in Patches)
            {
                try
                {
                    harmony.CreateClassProcessor(patch).Patch();
                    Plugin.LogInfo($"Successfully patched {patch.Name}");
                }
                catch (Exception ex)
                {
                    Plugin.LogError($"Failed to apply {patch.Name}: {ex}");
                }
            }
        }
    }
}
