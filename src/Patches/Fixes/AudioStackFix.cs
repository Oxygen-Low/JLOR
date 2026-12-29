#nullable disable
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches.Fixes;

// Identical machines all play their own loop, which adds up to a wall of noise.
// Per machine type only the few closest to the listener stay audible.
[HarmonyPatch(typeof(WorkManagerSupervisor), "EvaluateWorkManagers")]
internal static class AudioStackPatch
{
    private static readonly HashSet<GameObject> Muted = new();
    private static float _next;

    private static void Postfix()
    {
        if (Tuning.MaxSounds <= 0 || Time.realtimeSinceStartup < _next)
        {
            return;
        }
        _next = Time.realtimeSinceStartup + 1f;

        var listener = UnityEngine.Object.FindObjectOfType<AkAudioListener>();
        if (listener == null)
        {
            return;
        }
        Vector3 ear = listener.transform.position;

        var machines = new Dictionary<string, List<(Placeable machine, GameObject emitter)>>();
        foreach (var emitter in UnityEngine.Object.FindObjectsOfType<AkGameObj>())
        {
            var machine = emitter.GetComponentInParent<Placeable>();
            if (machine == null || machine.PlacedFrom == null || !AkSoundEngine.IsGameObjectRegistered(emitter.gameObject))
            {
                continue;
            }
            if (!machines.TryGetValue(machine.PlacedFrom.name, out var group))
            {
                machines[machine.PlacedFrom.name] = group = new();
            }
            group.Add((machine, emitter.gameObject));
        }

        Muted.RemoveWhere(emitter => emitter == null);
        foreach (var group in machines.Values)
        {
            var audible = new HashSet<Placeable>(group.Select(e => e.machine)
                .Distinct()
                .OrderBy(m => (m.transform.position - ear).sqrMagnitude)
                .Take(Tuning.MaxSounds));
            foreach (var (machine, emitter) in group)
            {
                if (!audible.Contains(machine))
                {
                    AkSoundEngine.SetGameObjectOutputBusVolume(emitter, listener.gameObject, 0f);
                    Muted.Add(emitter);
                }
                else if (Muted.Remove(emitter))
                {
                    AkSoundEngine.SetGameObjectOutputBusVolume(emitter, listener.gameObject, 1f);
                }
            }
        }
    }
}
