using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches
{
    public class RoomShipObject : IShipObject
    {
        private static readonly FieldInfo? _roomOverheadInfoField =
            AccessTools.Field(typeof(RoomData), "<RoomOverheadInfo>k__BackingField");

        private readonly RoomData _room;

        public RoomShipObject(RoomData room)
        {
            _room = room;
        }

        public RoomData Room => _room;
        public DeckController Deck => _room.Deck;
        public Vector3 Position => GetCenterPosition();
        public Vector3 CenterPosition => GetCenterPosition();
        public Quaternion Rotation => Quaternion.identity;

        private Vector3 GetCenterPosition()
        {
            try
            {
                if (_roomOverheadInfoField != null && _roomOverheadInfoField.GetValue(_room) is RoomOverheadInfo overheadInfo)
                {
                    if (overheadInfo.HasPosition)
                    {
                        return overheadInfo.Position;
                    }
                }

                var cells = _room.GetCellsCached();
                if (cells != null && cells.Count > 0)
                {
                    float height = _room.Deck != null ? _room.Deck.CalculateCellHeight(cells[0]) : 0f;
                    Vector3 sum = Vector3.zero;
                    foreach (var c in cells)
                    {
                        sum += GridMathUtility.CellCoordinateToWorldPosition(c, height, c.GridType, CellAnchorType.Center);
                    }
                    return sum / cells.Count;
                }

                if (_room.ObjectsParentObject != null)
                {
                    return _room.ObjectsParentObject.position;
                }
                if (_room.FloorsParentObject != null)
                {
                    return _room.FloorsParentObject.position;
                }
                if (_room.WallsParentObject != null)
                {
                    return _room.WallsParentObject.position;
                }
                if (_room.transform != null)
                {
                    return _room.transform.position;
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error calculating room center for room {_room.RoomId}: {ex.Message}");
            }

            return Vector3.zero;
        }
    }

    public static class AlertCameraFollowManager
    {
        private static object? _lastAlertConfig;
        private static int _lastCycleIndex = -1;
        private static IShipObject? _lastFollowedObject;

        public static void HandleHazardAlertClick(HazardConfig hazardConfig)
        {
            if (hazardConfig == null) return;

            try
            {
                var shipManager = UnityEngine.Object.FindObjectOfType<ShipManager>();
                var cameraTarget = UnityEngine.Object.FindObjectOfType<ShipCameraTarget>();

                if (shipManager == null || cameraTarget == null)
                {
                    Plugin.LogWarning("ShipManager or ShipCameraTarget not found during hazard alert click.");
                    return;
                }

                var matchingRooms = new List<RoomData>();
                if (shipManager.ShipRegions != null)
                {
                    foreach (var region in shipManager.ShipRegions)
                    {
                        if (region is DeckController deck && deck.RoomCollection != null)
                        {
                            var rooms = deck.RoomCollection.Rooms;
                            if (rooms != null)
                            {
                                foreach (var room in rooms)
                                {
                                    if (room != null && room.Hazards != null && room.Hazards.IsHazardPresent(hazardConfig))
                                    {
                                        matchingRooms.Add(room);
                                    }
                                }
                            }
                        }
                    }
                }

                if (matchingRooms.Count == 0)
                {
                    Plugin.LogInfo($"No active rooms found for hazard: {hazardConfig.name}");
                    return;
                }

                bool isSameAlert = ReferenceEquals(_lastAlertConfig, hazardConfig);
                bool isStillFollowing = cameraTarget.FollowedObject != null && ReferenceEquals(cameraTarget.FollowedObject, _lastFollowedObject);

                int targetIndex = 0;
                if (isSameAlert && isStillFollowing)
                {
                    targetIndex = (_lastCycleIndex + 1) % matchingRooms.Count;
                }

                var targetRoom = matchingRooms[targetIndex];
                _lastAlertConfig = hazardConfig;
                _lastCycleIndex = targetIndex;

                // Switch active deck if room is on a different deck
                if (targetRoom.Deck != null && targetRoom.Deck != shipManager.ActiveDeck)
                {
                    shipManager.SetRegionActive(targetRoom.Deck);
                }

                var roomShipObj = new RoomShipObject(targetRoom);
                _lastFollowedObject = roomShipObj;

                cameraTarget.SetFollowObject(roomShipObj, true);

                Plugin.LogInfo($"Camera focused on room {targetRoom.RoomId} for hazard {hazardConfig.name} (index {targetIndex + 1}/{matchingRooms.Count})");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error handling hazard alert click: {ex}");
            }
        }

        public static void HandleTagAlertClick(CharacterTagConfig tagConfig)
        {
            if (tagConfig == null) return;

            try
            {
                var characterManager = UnityEngine.Object.FindObjectOfType<CharacterManager>();
                var shipManager = UnityEngine.Object.FindObjectOfType<ShipManager>();
                var cameraTarget = UnityEngine.Object.FindObjectOfType<ShipCameraTarget>();
                var managementHud = UnityEngine.Object.FindObjectOfType<ManagementModeHudUIController>();

                if (characterManager == null || shipManager == null || cameraTarget == null)
                {
                    Plugin.LogWarning("Required managers not found during tag alert click.");
                    return;
                }

                var matchingCrew = new List<CharacterHandle>();
                var allCharacters = characterManager.GetCharacterList();
                if (allCharacters != null)
                {
                    foreach (var character in allCharacters)
                    {
                        if (character != null && character.Tags != null && character.Tags.HasTag(tagConfig))
                        {
                            if (character.CharacterTransform != null)
                            {
                                matchingCrew.Add(character);
                            }
                        }
                    }
                }

                if (matchingCrew.Count == 0)
                {
                    Plugin.LogInfo($"No active characters found for tag: {tagConfig.name}");
                    return;
                }

                bool isSameAlert = ReferenceEquals(_lastAlertConfig, tagConfig);
                bool isStillFollowing = cameraTarget.FollowedObject != null && ReferenceEquals(cameraTarget.FollowedObject, _lastFollowedObject);

                int targetIndex = 0;
                if (isSameAlert && isStillFollowing)
                {
                    targetIndex = (_lastCycleIndex + 1) % matchingCrew.Count;
                }

                var targetCharacter = matchingCrew[targetIndex];
                _lastAlertConfig = tagConfig;
                _lastCycleIndex = targetIndex;
                _lastFollowedObject = targetCharacter.CharacterTransform;

                // Switch active deck if character is on another deck
                var charDeck = targetCharacter.CharacterTransform.Deck;
                if (charDeck != null && charDeck != shipManager.ActiveDeck)
                {
                    shipManager.SetRegionActive(charDeck);
                }

                if (managementHud != null)
                {
                    managementHud.FocusOnCharacter(targetCharacter, true);
                }
                else
                {
                    cameraTarget.SetFollowObject(targetCharacter.CharacterTransform, true);
                }

                Plugin.LogInfo($"Camera focused on character {targetCharacter.CharacterName} for tag {tagConfig.name} (index {targetIndex + 1}/{matchingCrew.Count})");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error handling tag alert click: {ex}");
            }
        }
    }
}
