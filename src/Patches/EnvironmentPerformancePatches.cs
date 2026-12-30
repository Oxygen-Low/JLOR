using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LoG.LBY.Game;

namespace JLOR.Patches;

internal static class EnvironmentPerformancePatches
{
    private static readonly ConditionalWeakTable<RoomData, Equipment> Rooms = new();
    // One scratch set per thread. The list holds only cell coordinates, never a deck or save.
    [ThreadStatic] private static List<CellCoordinate>? _activeCells;
    [ThreadStatic] private static HashSet<CellCoordinate>? _index;

    internal static void ApplyPatches(Harmony harmony)
    {
        HarmonyMethod Hook(string name) => new(typeof(EnvironmentPerformancePatches), name);
        try
        {
            // A placeable can receive a component after being registered in a room.
            foreach (string name in new[] { nameof(Placeable.AddOxygenGenerator), nameof(Placeable.AddOxygenConsumer) })
                harmony.Patch(AccessTools.DeclaredMethod(typeof(Placeable), name), postfix: Hook(nameof(EquipmentChanged)));
            foreach (string name in new[] { "CalculateInput", "CalculateOutput" })
                harmony.Patch(AccessTools.DeclaredMethod(typeof(LevelOxygenManager), name), transpiler: Hook(nameof(FilterEquipment)));
        }
        catch (Exception ex) { Plugin.LogWarning($"Oxygen equipment cache unavailable: {ex}"); }
        harmony.Patch(AccessTools.DeclaredMethod(typeof(LevelFireManager), nameof(LevelFireManager.Tick)),
            transpiler: Hook(nameof(IndexFireCandidates)));
    }

    private sealed class Equipment
    {
        public readonly List<Placeable> Generators = new();
        public readonly List<Placeable> Consumers = new();
        public bool Dirty = true;

        public Equipment(RoomData room)
        {
            room.OnPlaceableAddedToRoom += Invalidate;
            room.OnPlaceableRemovedFromRoom += Invalidate;
        }

        private void Invalidate(Placeable _) => Dirty = true;
    }

    private static void EquipmentChanged(Placeable __instance)
    {
        Invalidate(__instance.ParentRoomData);
        Invalidate(__instance.SecondaryParentRoomData);
        static void Invalidate(RoomData room)
        {
            if (room != null && Rooms.TryGetValue(room, out var entry)) entry.Dirty = true;
        }
    }

    private static Equipment ForRoom(RoomData room)
    {
        var entry = Rooms.GetValue(room, r => new Equipment(r));
        if (!entry.Dirty) return entry;
        entry.Generators.Clear();
        entry.Consumers.Clear();
        foreach (var item in room.GetPlaceables())
        {
            if (item == null) continue;
            if (item.OxygenGenerator != null) entry.Generators.Add(item);
            if (item.OxygenConsumer != null) entry.Consumers.Add(item);
        }
        entry.Dirty = false;
        return entry;
    }

    private static IEnumerable<Placeable> Generators(RoomData room) => ForRoom(room).Generators;
    private static IEnumerable<Placeable> Consumers(RoomData room) => ForRoom(room).Consumers;

    // Only substitute the source collection. Operational state, crew consumption,
    // passive production and the simulation's timestep all stay in the game.
    private static IEnumerable<CodeInstruction> FilterEquipment(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var code = instructions.ToList();
        var get = AccessTools.Method(typeof(RoomData), nameof(RoomData.GetPlaceables));
        var calls = code.Where(i => i.Calls(get)).ToArray();
        if (calls.Length != 1 || get.ReturnType != typeof(IEnumerable<Placeable>))
            throw new InvalidOperationException($"Unexpected {original.Name} equipment enumeration.");
        calls[0].opcode = OpCodes.Call;
        calls[0].operand = AccessTools.Method(typeof(EnvironmentPerformancePatches),
            original.Name == "CalculateInput" ? nameof(Generators) : nameof(Consumers));
        return code;
    }

    private static void StartPropagation(List<CellCoordinate> cells)
    {
        cells.Clear();
        _activeCells = cells;
        (_index ??= new HashSet<CellCoordinate>()).Clear();
    }

    private static bool Contains(List<CellCoordinate> cells, CellCoordinate cell) =>
        ReferenceEquals(cells, _activeCells) ? _index!.Contains(cell) : cells.Contains(cell);

    private static void Add(List<CellCoordinate> cells, CellCoordinate cell)
    {
        // Keep the original list for ordered iteration and random rolls.
        cells.Add(cell);
        if (ReferenceEquals(cells, _activeCells)) _index!.Add(cell);
    }

    private static IEnumerable<CodeInstruction> IndexFireCandidates(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var field = AccessTools.Field(typeof(LevelFireManager), "potentialPropagationCells");
        int Find(string name, int offset)
        {
            var call = AccessTools.Method(typeof(List<CellCoordinate>), name);
            return Enumerable.Range(offset, code.Count - offset).Single(i =>
                code[i].Calls(call) && code[i - offset].LoadsField(field));
        }

        int clear = Find("Clear", 1), contains = Find("Contains", 2), add = Find("Add", 2);
        if (clear >= contains || contains >= add) throw new InvalidOperationException("Unexpected fire propagation loop.");
        void Replace(int i, string name)
        {
            code[i].opcode = OpCodes.Call;
            code[i].operand = AccessTools.Method(typeof(EnvironmentPerformancePatches), name);
        }

        Replace(add, nameof(Add));
        Replace(contains, nameof(Contains));
        Replace(clear, nameof(StartPropagation));
        return code;
    }
}
