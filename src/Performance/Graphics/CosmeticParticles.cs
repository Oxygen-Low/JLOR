using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Patches;

internal static class CosmeticParticles
{
    // Budget constant continuous emission only. Don't stop VFX, drop spawns,
    // change simulation speed or interfere with callbacks that drive tasks.
    private const float BudgetPerSecond = 180f;
    private static readonly List<Emitter> Active = new();
    private static readonly ConditionalWeakTable<PoolableObject, object> Categories = new();
    private static readonly object Decorative = new(), Unknown = new();
    private static float _nextCheck;
    private static bool _failed, _suspended;

    private sealed class Emitter
    {
        internal readonly VFXParticleObject Owner;
        internal readonly ParticleSystem System;
        internal readonly float Original;
        internal float Applied;

        internal Emitter(VFXParticleObject owner, ParticleSystem system, float rate)
        {
            Owner = owner;
            System = system;
            Original = Applied = rate;
        }

        internal void SetRate(float rate)
        {
            if (System == null || Mathf.Approximately(rate, Applied)) return;
            var emission = System.emission;
            if (!Mathf.Approximately(emission.rateOverTimeMultiplier, Applied)) return;
            emission.rateOverTimeMultiplier = rate;
            Applied = rate;
        }
    }

    internal static void Install(Harmony harmony)
    {
        try
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(PoolableObject), "OnReturnToPool"),
                prefix: new HarmonyMethod(typeof(CosmeticParticles), nameof(Return)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(VFXParticleObject), "OnSpawn"),
                postfix: new HarmonyMethod(typeof(CosmeticParticles), nameof(Spawn)));
        }
        catch (Exception ex) { Plugin.LogWarning($"Could not install cosmetic particle budget: {ex.Message}"); }
    }

    private static bool IsDecoration(VFXParticleObject effect)
    {
        if (effect is VFXExteriorPersistentParticleObject) return true;
        // Exclude specialized effects such as fires, projectiles and speech
        // bubbles. Unidentified general-purpose VFX keep their original rates.
        if (effect.GetType() != typeof(VFXParticleObject) || effect.InstantiatedFrom == null) return false;
        // Reading Unity's Object.name creates a string. Classify once per prefab.
        return Categories.GetValue(effect.InstantiatedFrom, Classify) == Decorative;
    }

    private static object Classify(PoolableObject prefab)
    {
        string name = prefab.name;
        return name.IndexOf("DustMote", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Starfield", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Confetti", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("AmbientDust", StringComparison.OrdinalIgnoreCase) >= 0
            ? Decorative : Unknown;
    }

    private static void Spawn(VFXParticleObject __instance, ParticleSystem[] ____allParticleSystems,
        IList ____signalEvents)
    {
        if (_failed || _suspended || ____allParticleSystems == null || ____signalEvents?.Count > 0) return;
        try
        {
            if (!IsDecoration(__instance)) return;
            foreach (var system in ____allParticleSystems)
            {
                if (system == null || system.collision.enabled || system.trigger.enabled) continue;
                var emission = system.emission;
                if (!emission.enabled || emission.burstCount != 0 ||
                    emission.rateOverTime.mode != ParticleSystemCurveMode.Constant) continue;
                float rate = emission.rateOverTimeMultiplier;
                if (rate > 0f) Active.Add(new Emitter(__instance, system, rate));
            }
        }
        catch (Exception ex) { Disable(ex); }
    }

    private static void Return(PoolableObject __instance)
    {
        if (Active.Count == 0 || !(__instance is VFXParticleObject)) return;
        try
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(Active[i].Owner, __instance)) continue;
                Active[i].SetRate(Active[i].Original);
                Active.RemoveAt(i);
            }
        }
        catch (Exception ex) { Disable(ex); }
    }

    internal static void Tick()
    {
        _suspended = false;
        if (Active.Count == 0 || Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + 0.5f;
        try
        {
            float total = 0;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var item = Active[i];
                if (item.System == null || item.Owner == null ||
                    !Mathf.Approximately(item.System.emission.rateOverTimeMultiplier, item.Applied))
                    Active.RemoveAt(i);
                else if (item.System.isEmitting)
                    total += item.Original;
            }
            float multiplier = total > BudgetPerSecond ? BudgetPerSecond / total : 1f;
            foreach (var item in Active)
                item.SetRate(item.Original * multiplier);
        }
        catch (Exception ex) { Disable(ex); }
    }

    internal static void Restore()
    {
        _suspended = true;
        foreach (var item in Active)
        {
            try { item.SetRate(item.Original); }
            catch { /* A destroyed emitter may already be unavailable. */ }
        }
        Active.Clear();
    }

    private static void Disable(Exception ex)
    {
        _failed = true;
        Restore();
        Plugin.LogWarning($"Stopped cosmetic particle adjustments: {ex.Message}");
    }
}
