using System.Runtime.CompilerServices;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches
{
    internal static class IdleCrewPatches
    {
        private sealed class IdleCheck
        {
            public bool Valid;
            public Vector3 Position;
            public RoomData? Room;
            public DeckLevelRoomCollection? Rooms;
            public int Revision;
        }

        private static readonly ConditionalWeakTable<CharacterCurrentTileTracker, IdleCheck> Checks = new();
        private static int _roomRevision;

        public static void ApplyPatches(Harmony harmony)
        {
            var tracker = typeof(CharacterCurrentTileTracker);
            var invalidate = new HarmonyMethod(typeof(IdleCrewPatches), nameof(Invalidate));
            harmony.Patch(AccessTools.Method(tracker, "InvalidateCurrentPath"), prefix: invalidate);
            harmony.Patch(AccessTools.Method(tracker, "OnLeaveDeck"), prefix: invalidate);
            harmony.Patch(AccessTools.Method(tracker, nameof(CharacterCurrentTileTracker.OnDeserialize)), prefix: invalidate);

            // Every cell edit calls the plan immediately before raising the collection
            // event. Use one revision for all decks, avoiding per-crew subscriptions.
            var edited = new HarmonyMethod(typeof(IdleCrewPatches), nameof(RoomsChanged));
            harmony.Patch(AccessTools.Method(typeof(DeckLevelPlan), nameof(DeckLevelPlan.OnCellRoomMembershipChanged)), prefix: edited);
            harmony.Patch(AccessTools.Method(typeof(DeckLevelRoomCollection), nameof(DeckLevelRoomCollection.ClearAllRoomMemberships)), prefix: edited);

            // Install the fast path last. Missing invalidation hooks leave Tick intact.
            harmony.Patch(AccessTools.Method(tracker, nameof(CharacterCurrentTileTracker.Tick)),
                prefix: new HarmonyMethod(typeof(IdleCrewPatches), nameof(BeforeTick)),
                postfix: new HarmonyMethod(typeof(IdleCrewPatches), nameof(AfterTick)));
        }

        private static void RoomsChanged() => _roomRevision++;

        private static void Invalidate(CharacterCurrentTileTracker __instance)
        {
            if (Checks.TryGetValue(__instance, out var check))
            {
                check.Valid = false;
                // A room change callback can leave the deck inside Tick. In that
                // case AfterTick must not qualify the outgoing deck for reuse.
                check.Room = null;
                check.Rooms = null;
            }
        }

        // A null next tile can mean either "no next tile" or "query the path".
        // Skip only after an idle Tick has actually resolved that ambiguity.
        private static bool BeforeTick(CharacterCurrentTileTracker __instance, CharacterHandle ____character,
            LBYAIPath ____aiPath, CellCoordinate? ____nextRoomCoordinate, out IdleCheck? __state)
        {
            __state = null;
            if (____nextRoomCoordinate.HasValue)
                return true; // UpdateTraversing must still receive every active tile crossing.

            var movement = ____character?.CharacterMovementController;
            var rooms = ____character?.CharacterTransform?.Deck?.RoomCollection;
            var room = __instance.CurrentRoom;
            if (movement == null || movement.IsMoving || rooms == null || room == null ||
                ____aiPath == null || ____aiPath.pathPending || (____aiPath.hasPath && !____aiPath.reachedEndOfPath))
            {
                Invalidate(__instance);
                return true;
            }

            if (!Checks.TryGetValue(__instance, out var check))
                Checks.Add(__instance, check = new IdleCheck());
            var position = __instance.transform.position;
            if (check.Valid && check.Revision == _roomRevision && ReferenceEquals(check.Rooms, rooms)
                && ReferenceEquals(check.Room, room) && position.Equals(check.Position))
                return false;

            check.Valid = false;
            check.Position = position;
            check.Rooms = rooms;
            check.Room = room;
            check.Revision = _roomRevision;
            __state = check;
            return true;
        }

        private static void AfterTick(IdleCheck? __state, CellCoordinate? ____nextRoomCoordinate, bool __runOriginal)
        {
            if (__state != null)
                __state.Valid = __runOriginal && __state.Rooms != null && !____nextRoomCoordinate.HasValue;
        }
    }
}
