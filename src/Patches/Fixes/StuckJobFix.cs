#nullable disable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches.Fixes;

// Safety net: a job that was told to end (or whose object is gone, e.g. a moved
// table) but never finishes blocks the character for good. Force it to end.
[HarmonyPatch(typeof(WorkManagerSupervisor), "EvaluateWorkManagers")]
internal static class StuckJobPatch
{
    private const float Timeout = 45f;

    private class Info
    {
        public float Since = Time.time;
    }

    private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("JLStuck");
    private static readonly ConditionalWeakTable<CharacterAction, Info> Stuck = new();

    private static void Postfix(List<WorkManager> ____workManagers)
    {
        var field = AccessTools.Field(typeof(WorkManager), "_currentAssignedActions");
        foreach (var workManager in ____workManagers)
        {
            var actions = (IDictionary)field.GetValue(workManager);
            var expired = new List<(CharacterHandle, CharacterAction)>();
            foreach (DictionaryEntry pair in actions)
            {
                var entry = pair.Value.GetType();
                var action = (CharacterAction)entry.GetField("Item1").GetValue(pair.Value);
                var task = (ITask)entry.GetField("Item2").GetValue(pair.Value);
                bool gone = task is UnityEngine.Object obj && obj == null;
                if (action.State != CharacterActionState.Ending && !gone)
                {
                    Stuck.Remove(action);
                }
                else if (Time.time - Stuck.GetOrCreateValue(action).Since > Timeout)
                {
                    expired.Add(((CharacterHandle)pair.Key, action));
                }
            }
            foreach (var (character, action) in expired)
            {
                ForceEnd(character, action);
                Stuck.Remove(action);
                actions.Remove(character);
            }
        }
    }

    private static void ForceEnd(CharacterHandle character, CharacterAction action)
    {
        Log.LogWarning($"Forcing stuck job to end: {character} ({action.GetType().Name}, {action.State})");
        try
        {
            character.CharacterStateMachine?.RequestExitCurrentAndPendingState();
            AccessTools.Method(action.GetType(), "EndAction").Invoke(action, null);
        }
        catch (Exception exception)
        {
            Log.LogError(exception);
            // Ending failed half way: still tell the action manager it is over
            var listeners = (Action)AccessTools.Field(typeof(CharacterAction), "OnActionEnd").GetValue(action);
            listeners?.Invoke();
        }
    }
}
