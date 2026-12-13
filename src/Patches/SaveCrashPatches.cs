using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using LoG.Core.Injection;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches
{
    public static class SaveCrashPatches
    {
        private static readonly FieldInfo? _droppedStockpilesField =
            AccessTools.Field(typeof(DroppedResourcesManager), "_droppedResourceStockpiles");
        private static readonly FieldInfo? _idGenField =
            AccessTools.Field(typeof(DroppedResourcesManager), "_idGen");

        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                var onSerializeMethod = AccessTools.Method(
                    typeof(DroppedResourcesManager),
                    nameof(DroppedResourcesManager.OnSerialize),
                    new[] { typeof(ISerializer), typeof(GameStateSaveType), typeof(object).MakeByRefType() }
                );

                if (onSerializeMethod != null)
                {
                    harmony.Patch(onSerializeMethod, prefix: new HarmonyMethod(typeof(SaveCrashPatches), nameof(DroppedResources_OnSerialize_Prefix)));
                    Plugin.LogInfo("Successfully patched DroppedResourcesManager.OnSerialize");
                }
                else
                {
                    Plugin.LogWarning("DroppedResourcesManager.OnSerialize method not found.");
                }

                var onValidateSaveMethod = AccessTools.Method(
                    typeof(DroppedResourcesManager),
                    nameof(DroppedResourcesManager.OnValidateSave)
                );

                if (onValidateSaveMethod != null)
                {
                    harmony.Patch(onValidateSaveMethod, prefix: new HarmonyMethod(typeof(SaveCrashPatches), nameof(DroppedResources_OnValidateSave_Prefix)));
                    Plugin.LogInfo("Successfully patched DroppedResourcesManager.OnValidateSave");
                }
                else
                {
                    Plugin.LogWarning("DroppedResourcesManager.OnValidateSave method not found.");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply Save Crash patches: {ex}");
            }
        }

        public static bool DroppedResources_OnSerialize_Prefix(
            DroppedResourcesManager __instance,
            ISerializer serializer,
            GameStateSaveType saveType,
            ref object data,
            ref bool __result)
        {
            try
            {
                var stockpiles = _droppedStockpilesField?.GetValue(__instance) as IEnumerable<DroppedResourcesStockpile>;
                uint idGen = _idGenField != null ? (uint)_idGenField.GetValue(__instance) : 1u;

                var saveStockpileDataList = new List<object>();

                if (stockpiles != null)
                {
                    Type? saveStockpileDataType = AccessTools.Inner(typeof(DroppedResourcesManager), "SaveStockpileData");
                    Type? saveDataStructType = AccessTools.Inner(typeof(DroppedResourcesManager), "SaveData");

                    if (saveStockpileDataType != null && saveDataStructType != null)
                    {
                        foreach (var resourceStockpile in stockpiles)
                        {
                            if (resourceStockpile == null || resourceStockpile.ResourceInventory == null)
                                continue;

                            if (resourceStockpile.ResourceInventory.IsSerializableInSaveType(saveType))
                            {
                                Vector3 position = resourceStockpile.transform.position;
                                resourceStockpile.ResourceInventory.OnSerialize(serializer, saveType, out object invData);

                                string deckConfigName = string.Empty;
                                if (resourceStockpile.Deck != null && resourceStockpile.Deck.Config != null)
                                {
                                    deckConfigName = resourceStockpile.Deck.Config.SerializableIdentifierExtended;
                                }

                                int roomId = resourceStockpile.Room != null ? resourceStockpile.Room.RoomId : 0;

                                object item = Activator.CreateInstance(saveStockpileDataType);
                                AccessTools.Field(saveStockpileDataType, "Id")?.SetValue(item, resourceStockpile.Id);
                                AccessTools.Field(saveStockpileDataType, "DeckConfigName")?.SetValue(item, deckConfigName);
                                AccessTools.Field(saveStockpileDataType, "PositionX")?.SetValue(item, position.x);
                                AccessTools.Field(saveStockpileDataType, "PositionY")?.SetValue(item, position.y);
                                AccessTools.Field(saveStockpileDataType, "PositionZ")?.SetValue(item, position.z);
                                AccessTools.Field(saveStockpileDataType, "ResourceInventoryData")?.SetValue(item, invData);
                                AccessTools.Field(saveStockpileDataType, "RoomId")?.SetValue(item, roomId);

                                saveStockpileDataList.Add(item);
                            }
                        }

                        object saveDataObj = Activator.CreateInstance(saveDataStructType);
                        AccessTools.Field(saveDataStructType, "IdGen")?.SetValue(saveDataObj, idGen);

                        var listType = typeof(List<>).MakeGenericType(saveStockpileDataType);
                        var typedList = (System.Collections.IList)Activator.CreateInstance(listType);
                        foreach (var elem in saveStockpileDataList)
                        {
                            typedList.Add(elem);
                        }
                        AccessTools.Field(saveDataStructType, "StockpileDataList")?.SetValue(saveDataObj, typedList);

                        data = serializer.Serialize(saveDataObj);
                        __result = true;
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in DroppedResources_OnSerialize_Prefix: {ex}");
            }

            return true;
        }

        public static bool DroppedResources_OnValidateSave_Prefix(
            DroppedResourcesManager __instance,
            object data,
            ISerializer serializer,
            int version,
            GameStateSaveType saveType,
            StringBuilder validationSb)
        {
            return false;
        }
    }
}
