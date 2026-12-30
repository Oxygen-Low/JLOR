using System;
using System.Collections.Generic;
using System.Diagnostics;
using Doozy.Runtime.UIManager.Components;
using HarmonyLib;
using LoG.Core.UIManager;
using LoG.LBY.Game;
using UnityEngine;
using Zenject;

namespace JLOR.Patches
{
    internal static class CrewManifestPatches
    {
        private static ManifestCardCache? _cache;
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
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not register crew manifest optimizations: {ex}");
            }
        }

        private static bool IsOpeningManifest(CharacterPickerUIController picker, bool initialShowComplete,
            LBYUIManager uiManager) =>
            !initialShowComplete && ReferenceEquals(uiManager?.CrewManifestUIController?.CharacterPicker, picker);

        // Population has already built each tab with this sort. Keep manual sorting
        // and later roster refreshes, as well as the shared assignment screens, intact.
        private static bool ShouldSort(CharacterPickerUIController __instance, CharacterPickerSortToggleUI __0,
            CharacterPickerSortToggleUI ____activeSortToggleUI, bool ____initialShowComplete, LBYUIManager ____uiManager) =>
            !ReferenceEquals(__0, ____activeSortToggleUI) ||
            !IsOpeningManifest(__instance, ____initialShowComplete, ____uiManager);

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
            var previous = _cache;
            _cache = null;
            try { previous?.Dispose(); }
            catch (Exception ex) { Plugin.LogWarning($"Could not release crew manifest cache: {ex}"); }
        }
    }
}
