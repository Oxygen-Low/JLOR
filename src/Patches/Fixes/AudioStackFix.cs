#nullable disable
using System.Collections.Generic;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches.Fixes;

// Sound emitters sign up here when they awake, so nobody has to search the scene for them.
[HarmonyPatch(typeof(AkGameObj), "Awake")]
internal static class AudioEmitterPatch
{
    internal class Emitter
    {
        public AkGameObj Source;
        public Placeable Machine;
        public int Attempts;
        public bool Muted;
        public bool EverMuted;
    }

    internal static readonly List<Emitter> All = new();

    private static void Postfix(AkGameObj __instance)
    {
        if (Tuning.MaxSounds > 0)
        {
            All.Add(new Emitter { Source = __instance });
        }
    }
}

// Identical machines all play their own loop, which adds up to a wall of noise.
// Per machine type only the few closest to the listener stay audible.
[HarmonyPatch(typeof(WorkManagerSupervisor), "EvaluateWorkManagers")]
internal static class AudioStackPatch
{
    // An emitter without a machine above it (crew, UI) is dropped after this many checks
    private const int MaxAttempts = 3;

    private static readonly List<AudioEmitterPatch.Emitter> Active = new();
    private static readonly Dictionary<PlaceableConfig, List<(Placeable machine, float distance)>> Types = new();
    private static readonly HashSet<Placeable> Seen = new();
    private static readonly HashSet<Placeable> Audible = new();
    private static AkAudioListener _listener;
    private static float _next;

    private static void Postfix()
    {
        if (Tuning.MaxSounds <= 0 || Time.realtimeSinceStartup < _next)
        {
            return;
        }
        _next = Time.realtimeSinceStartup + 1f;

        var listener = FindListener();
        if (listener == null)
        {
            return;
        }
        // Volumes are stored per emitter and listener, so repeat them for a new listener
        bool listenerChanged = listener != _listener;
        _listener = listener;

        CollectActive();
        PickAudible(listener.transform.position);

        foreach (var emitter in Active)
        {
            bool mute = !Audible.Contains(emitter.Machine);
            if (mute != emitter.Muted || (listenerChanged && emitter.EverMuted))
            {
                SetMuted(emitter, mute);
            }
        }

        Active.Clear();
        Seen.Clear();
        Audible.Clear();
        Types.Clear();
    }

    private static AkAudioListener FindListener()
    {
        var listeners = AkAudioListener.DefaultListeners.ListenerList;
        if (_listener != null && _listener.isActiveAndEnabled && listeners.Contains(_listener))
        {
            return _listener;
        }
        foreach (var listener in listeners)
        {
            if (listener != null && listener.isActiveAndEnabled)
            {
                return listener;
            }
        }
        return null;
    }

    private static void CollectActive()
    {
        var all = AudioEmitterPatch.All;
        int kept = 0;
        for (int i = 0; i < all.Count; i++)
        {
            var emitter = all[i];
            if (emitter.Source == null)
            {
                continue;
            }
            var source = emitter.Source.gameObject;
            if (!source.activeInHierarchy)
            {
                all[kept++] = emitter;
                continue;
            }
            if (emitter.Machine == null || !source.transform.IsChildOf(emitter.Machine.transform))
            {
                emitter.Machine = source.GetComponentInParent<Placeable>();
            }
            if (emitter.Machine == null)
            {
                // Moved away from its machine while muted: give it its voice back
                if (emitter.Muted)
                {
                    SetMuted(emitter, false);
                }
                if (++emitter.Attempts < MaxAttempts)
                {
                    all[kept++] = emitter;
                }
                continue;
            }

            emitter.Attempts = 0;
            all[kept++] = emitter;
            if (emitter.Machine.PlacedFrom != null && AkSoundEngine.IsGameObjectRegistered(source))
            {
                Active.Add(emitter);
            }
        }
        all.RemoveRange(kept, all.Count - kept);
    }

    private static void PickAudible(Vector3 ear)
    {
        foreach (var emitter in Active)
        {
            var machine = emitter.Machine;
            if (!Seen.Add(machine))
            {
                continue;
            }
            if (!Types.TryGetValue(machine.PlacedFrom, out var group))
            {
                Types[machine.PlacedFrom] = group = new();
            }
            group.Add((machine, (machine.transform.position - ear).sqrMagnitude));
        }

        foreach (var group in Types.Values)
        {
            if (group.Count > Tuning.MaxSounds)
            {
                group.Sort((a, b) => a.distance.CompareTo(b.distance));
            }
            for (int i = 0; i < group.Count && i < Tuning.MaxSounds; i++)
            {
                Audible.Add(group[i].machine);
            }
        }
    }

    private static void SetMuted(AudioEmitterPatch.Emitter emitter, bool mute)
    {
        AkSoundEngine.SetGameObjectOutputBusVolume(emitter.Source.gameObject, _listener.gameObject, mute ? 0f : 1f);
        emitter.Muted = mute;
        emitter.EverMuted |= mute;
    }
}
