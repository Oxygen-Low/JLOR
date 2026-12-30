using System;
using System.Collections.Generic;
using HarmonyLib;
using LoG.LBY.Game;

namespace JLOR.Patches
{
    public static class SimulationPatches
    {

        public static void ApplyPatches(Harmony harmony)
        {
            // 1. Fix LevelOxygenManager.GetRoomsWithHighestAndLowestOxygenLevel
            try
            {
                var oxygenRoomsMethod = AccessTools.Method(
                    typeof(LevelOxygenManager),
                    nameof(LevelOxygenManager.GetRoomsWithHighestAndLowestOxygenLevel),
                    new[] { typeof(IEnumerable<RoomData>) }
                );

                if (oxygenRoomsMethod != null)
                {
                    harmony.Patch(oxygenRoomsMethod, prefix: new HarmonyMethod(typeof(SimulationPatches), nameof(GetRoomsWithHighestAndLowestOxygenLevel_Prefix)));
                    Plugin.LogInfo("Successfully patched LevelOxygenManager.GetRoomsWithHighestAndLowestOxygenLevel");
                }
                else
                {
                    Plugin.LogWarning("LevelOxygenManager.GetRoomsWithHighestAndLowestOxygenLevel not found.");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to patch LevelOxygenManager: {ex}");
            }

            // 2. Fix LevelFireManager.StartIndividualFire & OnConfirmedPendingBuildModeChanges
            try
            {
                var startFireMethod = AccessTools.Method(
                    typeof(LevelFireManager),
                    nameof(LevelFireManager.StartIndividualFire),
                    new[] { typeof(CellCoordinate) }
                );

                if (startFireMethod != null)
                {
                    harmony.Patch(startFireMethod, prefix: new HarmonyMethod(typeof(SimulationPatches), nameof(StartIndividualFire_Prefix)));
                    Plugin.LogInfo("Successfully patched LevelFireManager.StartIndividualFire");
                }
                else
                {
                    Plugin.LogWarning("LevelFireManager.StartIndividualFire method not found.");
                }

                var confirmedChangesMethod = AccessTools.Method(
                    typeof(LevelFireManager),
                    nameof(LevelFireManager.OnConfirmedPendingBuildModeChanges)
                );

                if (confirmedChangesMethod != null)
                {
                    harmony.Patch(confirmedChangesMethod, prefix: new HarmonyMethod(typeof(SimulationPatches), nameof(OnConfirmedPendingBuildModeChanges_Prefix)));
                    Plugin.LogInfo("Successfully patched LevelFireManager.OnConfirmedPendingBuildModeChanges");
                }
                else
                {
                    Plugin.LogWarning("LevelFireManager.OnConfirmedPendingBuildModeChanges method not found.");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to patch LevelFireManager: {ex}");
            }
        }

        public static bool GetRoomsWithHighestAndLowestOxygenLevel_Prefix(
            IEnumerable<RoomData> rooms,
            ref (RoomData? highest, RoomData? lowest) __result)
        {
            if (rooms == null)
            {
                __result = (null, null);
                return false;
            }

            RoomData? highest = null;
            RoomData? lowest = null;
            float highestOxygen = float.MinValue;
            float lowestOxygen = float.MaxValue;

            foreach (var room in rooms)
            {
                if (room == null)
                    continue;

                float oxy = room.CurrentOxygen;
                if (oxy > highestOxygen)
                {
                    highestOxygen = oxy;
                    highest = room;
                }
                if (oxy < lowestOxygen)
                {
                    lowestOxygen = oxy;
                    lowest = room;
                }
            }

            __result = (highest, lowest);
            return false;
        }

        public static bool StartIndividualFire_Prefix(
            DeckController ____deck)
        {
            return ____deck != null && ____deck.RoomCollection != null;
        }

        public static bool OnConfirmedPendingBuildModeChanges_Prefix(List<FireEntity> ____activeFireSegments)
        {
            ____activeFireSegments?.RemoveAll(fire => fire == null);
            return true;
        }
    }
}
