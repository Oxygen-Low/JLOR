using System;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches
{
    public static class SpacecraftPatches
    {
        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                var removeCrewMethod = AccessTools.Method(
                    typeof(SpacecraftManager),
                    "RemoveCharacterFromSpacecraftCrew",
                    new[] { typeof(Spacecraft), typeof(CharacterHandle), typeof(int) }
                );

                if (removeCrewMethod != null)
                {
                    harmony.Patch(
                        removeCrewMethod,
                        prefix: new HarmonyMethod(typeof(SpacecraftPatches), nameof(RemoveCharacterFromSpacecraftCrew_Prefix))
                    );
                    Plugin.LogInfo("Successfully patched SpacecraftManager.RemoveCharacterFromSpacecraftCrew");
                }
                else
                {
                    Plugin.LogWarning("SpacecraftManager.RemoveCharacterFromSpacecraftCrew method not found.");
                }

                var tryAddCrewMethod = AccessTools.Method(
                    typeof(SpacecraftManager),
                    nameof(SpacecraftManager.TryAddCharacterToSpacecraftCrew),
                    new[] { typeof(Spacecraft), typeof(CharacterHandle), typeof(int), typeof(bool) }
                );

                if (tryAddCrewMethod != null)
                {
                    harmony.Patch(
                        tryAddCrewMethod,
                        prefix: new HarmonyMethod(typeof(SpacecraftPatches), nameof(TryAddCharacterToSpacecraftCrew_Prefix))
                    );
                    Plugin.LogInfo("Successfully patched SpacecraftManager.TryAddCharacterToSpacecraftCrew");
                }
                else
                {
                    Plugin.LogWarning("SpacecraftManager.TryAddCharacterToSpacecraftCrew method not found.");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply Spacecraft patches: {ex}");
            }
        }

        public static bool RemoveCharacterFromSpacecraftCrew_Prefix(
            SpacecraftManager __instance,
            Spacecraft? spacecraft,
            CharacterHandle? crewMember,
            ref int crewSlotIndex)
        {
            if (spacecraft == null || crewMember == null)
            {
                return false;
            }

            var spacecraftData = __instance.GetSpacecraftData(spacecraft.SpacecraftId);
            if (spacecraftData == null || spacecraftData.CrewSlots == null)
            {
                return false;
            }

            if (crewSlotIndex < 0 || crewSlotIndex >= spacecraftData.CrewSlots.Length || spacecraftData.CrewSlots[crewSlotIndex] != crewMember)
            {
                int actualIndex = -1;
                for (int i = 0; i < spacecraftData.CrewSlots.Length; i++)
                {
                    if (spacecraftData.CrewSlots[i] == crewMember)
                    {
                        actualIndex = i;
                        break;
                    }
                }

                if (actualIndex >= 0)
                {
                    crewSlotIndex = actualIndex;
                }
                else
                {
                    return false;
                }
            }

            return true;
        }

        public static void TryAddCharacterToSpacecraftCrew_Prefix(
            SpacecraftManager __instance,
            Spacecraft? spacecraft,
            CharacterHandle? crewMember,
            bool allowReassignmentFromOtherSpacecraft)
        {
            if (spacecraft == null || crewMember == null)
            {
                return;
            }

            if (allowReassignmentFromOtherSpacecraft)
            {
                Spacecraft? previousSpacecraft = __instance.GetSpacecraftForCrewMember(crewMember);
                if (previousSpacecraft != null && previousSpacecraft != spacecraft)
                {
                    __instance.TryRemoveCharacterFromSpacecraftCrew(previousSpacecraft, crewMember);
                }
            }
        }
    }
}
