using System;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using HarmonyLib;
using LoG.Core.Localization;
using LoG.LBY.Game;
using UnityEngine.Localization.Components;
using UnityEngine.UI;
using Zenject;

namespace JLOR.Patches
{
    internal static class AudioSettingsPatches
    {
        private static ConfigEntry<bool> _stopMusicWhenSpedUp = null!;
        private static readonly ConditionalWeakTable<AudioSettingsUIScreen, MusicToggle> Toggles = new();

        internal static void ApplyPatches(Harmony harmony)
        {
            _stopMusicWhenSpedUp = Plugin.Instance.Config.Bind("Audio", "StopMusicWhenSpedUp", false,
                "Stop the music while the ship clock is fast-forwarding.");

            var patches = typeof(AudioSettingsPatches);
            harmony.Patch(AccessTools.DeclaredMethod(typeof(ClockStateMusicPrecondition), nameof(ClockStateMusicPrecondition.Qualify)),
                postfix: new HarmonyMethod(patches, nameof(CheckMusicState)));
            // Audio inherits both callbacks. Only commit a pending edit when the player chooses Save.
            harmony.Patch(AccessTools.DeclaredMethod(typeof(UIScreenCamera), nameof(UIScreenCamera.ApplyTemporaryData)),
                postfix: new HarmonyMethod(patches, nameof(Save)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(UIScreenCamera), nameof(UIScreenCamera.ResetTemporaryData)),
                postfix: new HarmonyMethod(patches, nameof(Revert)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(AudioSettingsUIScreen), "OnShowStart"),
                postfix: new HarmonyMethod(patches, nameof(OnAudioShown)));
        }

        private static void CheckMusicState(ClockState ____clockState, bool ____invert, ref bool __result)
        {
            // The fast-forward music selection is separate from the clock's sound effect.
            // Treat only the Fast condition as unmatched, respecting inverted conditions.
            if (____clockState == ClockState.Fast && !_stopMusicWhenSpedUp.Value)
                __result = ____invert;
        }

        private static void OnAudioShown(AudioSettingsUIScreen __instance, SliderUIElement ____musicSlider,
            DiContainer ____diContainer)
        {
            try
            {
                var toggle = Toggles.GetValue(__instance, screen => new MusicToggle(screen, ____musicSlider, ____diContainer));
                toggle.Refresh();
            }
            catch (Exception ex)
            {
                // A failed show callback would block the entire settings stack.
                Plugin.LogWarning($"Could not add the fast-forward music setting: {ex.Message}");
            }
        }

        internal static bool HasChanges(AudioSettingsUIScreen screen) =>
            Toggles.TryGetValue(screen, out var toggle) && toggle.Pending.HasValue;

        private static void Save(UIScreenCamera __instance)
        {
            if (__instance is AudioSettingsUIScreen audio && Toggles.TryGetValue(audio, out var toggle)
                && toggle.Pending is bool value)
            {
                toggle.Pending = null;
                try { _stopMusicWhenSpedUp.Value = value; }
                catch (Exception ex) { Plugin.LogWarning($"Could not save the fast-forward music setting: {ex.Message}"); }
            }
        }

        private static void Revert(UIScreenCamera __instance)
        {
            if (__instance is AudioSettingsUIScreen audio && Toggles.TryGetValue(audio, out var toggle))
                toggle.Pending = null;
        }

        private sealed class MusicToggle
        {
            private readonly CycleUIElement _control;
            internal bool? Pending;
            private bool Value => Pending ?? _stopMusicWhenSpedUp.Value;

            internal MusicToggle(AudioSettingsUIScreen screen, SliderUIElement music, DiContainer container)
            {
                // Reuse Display's localized Off/On options and controller input handling.
                var display = screen.transform.parent.GetComponentInChildren<DisplaySettingsUIScreen>(true);
                var template = (CycleUIElement)AccessTools.Field(typeof(DisplaySettingsUIScreen), "_filmGrainModeElement")
                    .GetValue(display);
                var layout = music.transform.parent.GetComponent<VerticalLayoutGroup>();
                _control = container.InstantiatePrefabForComponent<CycleUIElement>(template.gameObject, layout.transform);
                try
                {
                    _control.name = "JLOR_StopMusicWhenSpedUp";
                    _control.transform.SetSiblingIndex(music.transform.GetSiblingIndex() + 1);
                    _control.transform.Find("TXT_Text").GetComponent<LocalizeStringEvent>()
                        .SetUnlocalizedText("Stop Music When Sped Up");
                    _control.OnOptionChanged += (index, _) =>
                    {
                        bool enabled = index == 1;
                        if (enabled == Value)
                            return;
                        Pending = enabled == _stopMusicWhenSpedUp.Value ? null : enabled;
                        screen.SettingDirtied?.Invoke();
                    };
                    layout.RebuildNavigationExcludingInactive();
                }
                catch
                {
                    UnityEngine.Object.Destroy(_control.gameObject);
                    throw;
                }
            }

            internal void Refresh() => _control.CycleToOption(Value ? 1 : 0);
        }
    }
}
