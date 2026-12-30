using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection.Emit;
using Doozy.Runtime.UIManager.Components;
using HarmonyLib;
using JLOR.Performance;
using LoG.Core.UIManager;
using LoG.LBY.Game;
using UnityEngine;
using Zenject;

namespace JLOR.Patches
{
    internal static class CrewManifestPatches
    {
        private static ManifestCardCache? _cache;
        private static ManifestViewport? _viewport;
        private static readonly Stopwatch Opening = new();

        internal static void ApplyPatches(Harmony harmony)
        {
            try
            {
                var picker = typeof(CharacterPickerUIController);
                HarmonyMethod Hook(string method) => new HarmonyMethod(typeof(CrewManifestPatches), method);

                harmony.Patch(AccessTools.DeclaredMethod(picker, "SortAllCharacters"), prefix: Hook(nameof(ShouldSort)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(LBYUIManager), "OnGameplayUiCleanup"),
                    prefix: Hook(nameof(ReleaseCache)));
                harmony.Patch(AccessTools.DeclaredMethod(picker, "OnHideStart"), prefix: Hook(nameof(ParkCards)));
                harmony.Patch(AccessTools.DeclaredMethod(picker, "GetOrCreateThumbnail"), prefix: Hook(nameof(TryGetCard)));
                // Enable borrowing only after the return and cleanup hooks are installed.
                harmony.Patch(AccessTools.DeclaredMethod(picker, "OnShowEnd"),
                    prefix: Hook(nameof(BeginOpen)), postfix: Hook(nameof(FinishOpen)));
                Plugin.LogInfo("Crew manifest card caching enabled.");
                if (!PerformanceSettings.OptimizeManifest) return;
                harmony.Patch(AccessTools.DeclaredMethod(picker, "DisplayCharacters", new[] { typeof(List<CharacterHandle>) }),
                    prefix: Hook(nameof(Display)));
                harmony.Patch(AccessTools.DeclaredMethod(picker, "OnCharacterRemoved"), prefix: Hook(nameof(Remove)));
                harmony.Patch(AccessTools.DeclaredMethod(picker, "OnCharacterTagsChanged"), postfix: Hook(nameof(StatusChanged)));
                harmony.Patch(AccessTools.DeclaredMethod(picker, "LateUpdate"), postfix: Hook(nameof(Scroll)));
                harmony.Patch(AccessTools.DeclaredMethod(picker, "OnDestroy"), prefix: Hook(nameof(StopScrolling)));
                // Defer creation only after every display and teardown hook is installed.
                harmony.Patch(AccessTools.DeclaredMethod(picker, "OnShowEnd"), transpiler: Hook(nameof(DeferCards)));
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not register crew manifest optimizations: {ex}");
            }
        }

        private static bool IsOpeningManifest(CharacterPickerUIController picker, bool initialShowComplete,
            LBYUIManager uiManager) =>
            !initialShowComplete && ReferenceEquals(uiManager?.CrewManifestUIController?.CharacterPicker, picker);

        // Population has already built each tab with this sort. Preserve manual
        // sorting and all the shared assignment screens.
        private static bool ShouldSort(CharacterPickerUIController __instance, CharacterPickerSortToggleUI __0,
            CharacterPickerSortToggleUI ____activeSortToggleUI, bool ____initialShowComplete, LBYUIManager ____uiManager,
            bool ____refreshCharacterPickerContents) =>
            !ReferenceEquals(__0, ____activeSortToggleUI) ||
            !(IsOpeningManifest(__instance, ____initialShowComplete, ____uiManager) ||
              (PerformanceSettings.OptimizeManifest && ____refreshCharacterPickerContents && ReferenceEquals(_cache?.Picker, __instance)));

        private static IEnumerable<CodeInstruction> DeferCards(IEnumerable<CodeInstruction> instructions)
        {
            var get = AccessTools.Method(typeof(CharacterManager), nameof(CharacterManager.GetPrioritizedCharacters));
            bool found = false;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (!instruction.Calls(get)) continue;
                if (found || get.ReturnType != typeof(List<CharacterHandle>))
                    throw new InvalidOperationException("Unrecognized initial roster.");
                found = true;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(CrewManifestPatches), nameof(PrepareRoster)));
            }
        }

        private static List<CharacterHandle> PrepareRoster(List<CharacterHandle> roster, CharacterPickerUIController picker)
        {
            if (!ReferenceEquals(_cache?.Picker, picker)) return roster;
            try
            {
                _viewport = new ManifestViewport(picker, _cache!);
                return _viewport.Prepare(roster);
            }
            catch (Exception ex)
            {
                StopScrolling(picker);
                Plugin.LogWarning($"Manifest layout unavailable. Keeping full roster. {ex.Message}");
                return roster;
            }
        }

        private static bool Display(CharacterPickerUIController __instance, ref List<CharacterHandle> __0,
            bool ____refreshCharacterPickerContents)
        {
            if (_viewport == null || !ReferenceEquals(_viewport.Picker, __instance)) return true;
            try { return _viewport.Display(ref __0, ____refreshCharacterPickerContents); }
            catch (Exception ex)
            {
                _viewport.Recover(ex);
                return true;
            }
        }

        private static void Scroll(CharacterPickerUIController __instance)
        {
            if (_viewport == null || !ReferenceEquals(_viewport.Picker, __instance)) return;
            try { _viewport.CheckScroll(); }
            catch (Exception ex) { _viewport?.Recover(ex); }
        }

        private static void Remove(CharacterPickerUIController __instance, CharacterHandle __0)
        {
            if (ReferenceEquals(_viewport?.Picker, __instance)) _viewport!.Remove(__0);
        }

        private static void StatusChanged(CharacterPickerUIController __instance, CharacterHandle __0)
        {
            if (ReferenceEquals(_viewport?.Picker, __instance)) _viewport!.MarkChanged(__0);
        }

        private static void StopScrolling(CharacterPickerUIController __instance)
        {
            if (ReferenceEquals(_viewport?.Picker, __instance)) ReleaseViewport();
        }

        private static void ReleaseViewport()
        {
            var previous = _viewport;
            _viewport = null;
            try { previous?.Dispose(); }
            catch (Exception ex) { Plugin.LogWarning($"Could not close manifest viewport: {ex.Message}"); }
        }

        private static void BeginOpen(CharacterPickerUIController __instance, bool ____initialShowComplete,
            LBYUIManager ____uiManager, CharacterManager ____characterManager, DiContainer ____diContainer,
            UIView ____view, CharacterPickerThumbnail ____thumbnailPickerPrefab)
        {
            if (!IsOpeningManifest(__instance, ____initialShowComplete, ____uiManager)) return;
            try
            {
                Opening.Restart();
                if (_cache != null && !_cache.CanReuse(____characterManager, ____diContainer, ____thumbnailPickerPrefab))
                    ReleaseCache();

                _cache ??= new ManifestCardCache(____characterManager, ____diContainer, ____thumbnailPickerPrefab);
                _cache.Open(__instance, ____view);
            }
            catch (Exception ex)
            {
                FallBack(ex);
            }
        }

        private static bool TryGetCard(CharacterPickerUIController __instance, CharacterHandle __0,
            bool ____initialShowComplete, Transform ____thumbnailStorageContainer,
            Dictionary<CharacterHandle, CharacterPickerThumbnail> ____allCharacterThumbnails,
            ref CharacterPickerThumbnail __result)
        {
            if (____initialShowComplete || !ReferenceEquals(_cache?.Picker, __instance) ||
                ____allCharacterThumbnails.ContainsKey(__0)) return true;
            try
            {
                __result = _cache!.Get(__0, ____thumbnailStorageContainer);
                return false;
            }
            catch (Exception ex)
            {
                FallBack(ex);
                return true;
            }
        }

        private static void FinishOpen(CharacterPickerUIController __instance)
        {
            if (!ReferenceEquals(_cache?.Picker, __instance)) return;
            try
            {
                Opening.Stop();
                _cache!.DiscardUnused();
                Plugin.LogInfo($"Crew manifest setup: {Opening.ElapsedMilliseconds} ms, " +
                    $"{_cache.Reused} cached, {_cache.Created} new cards.");
            }
            catch (Exception ex)
            {
                FallBack(ex);
            }
        }

        private static void ParkCards(CharacterPickerUIController __instance, UIToggleGroup ____thumbnailDisplayToggleGroup)
        {
            StopScrolling(__instance);
            // The UI manager may have popped the view by the time hide starts.
            if (!ReferenceEquals(_cache?.Picker, __instance)) return;
            try
            {
                _cache!.Close(____thumbnailDisplayToggleGroup);
            }
            catch (Exception ex)
            {
                FallBack(ex);
            }
        }

        private static void FallBack(Exception error)
        {
            ReleaseCache();
            Plugin.LogWarning($"Crew manifest cache reset. Using normal setup for this open: {error}");
        }

        private static void ReleaseCache()
        {
            ReleaseViewport();
            var previous = _cache;
            _cache = null;
            try { previous?.Dispose(); }
            catch (Exception ex) { Plugin.LogWarning($"Could not release crew manifest cache: {ex}"); }
        }
    }
}
