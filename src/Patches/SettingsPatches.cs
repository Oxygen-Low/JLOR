using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Doozy.Runtime.UIManager.Components;
using HarmonyLib;
using JLOR.UI;
using LoG.Core.UIManager;
using LoG.LBY.Game;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization.Components;
using UnityEngine.UI;
using Zenject;

namespace JLOR.Patches
{
    public static class SettingsPatches
    {
        public const string JlorButtonName = "JLOR_SettingsOptionButton";

        private static readonly FieldInfo? SettingOptionsLayoutField =
            typeof(SettingsUIScreen).GetField("_settingOptionsLayout", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly MethodInfo? RebuildSettingsListNavigationMethod =
            typeof(SettingsUIScreen).GetMethod("RebuildSettingsListNavigation", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? SubScreensField =
            typeof(SettingsUIScreen).GetField("_subSettingUIScreens", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? ParentStackField =
            typeof(UIScreen).GetField("_parentStack", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? TransitionControllerField =
            typeof(UIScreen).GetField("_transitionController", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? BackButtonField =
            typeof(UIScreen).GetField("_backButton", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? FirstSelectedField =
            typeof(UIScreen).GetField("_firstSelected", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? TransitionsField =
            typeof(UIScreenCamera).GetField("_transitions", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? BackVisualDataField =
            typeof(UIScreenCamera).GetField("_backVisualData", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? IdleVisualDataField =
            typeof(UIScreenCamera).GetField("_idleVisualData", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? CustomEntryVisualDataField =
            typeof(UIScreenCamera).GetField("_customEntryVisualData", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? CustomExitVisualDataField =
            typeof(UIScreenCamera).GetField("_customExitVisualData", BindingFlags.NonPublic | BindingFlags.Instance);

        // Zenject/LBY fields
        private static readonly FieldInfo? UiManagerField =
            typeof(LBYUIControllerBase).GetField("_uiManager", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? InputManagerField =
            typeof(LBYUIControllerBase).GetField("_inputManager", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? LogField =
            typeof(LBYUIControllerBase).GetField("_log", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? DiContainerField =
            typeof(LBYUIControllerBase).GetField("_diContainer", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? ViewField =
            typeof(LBYUIControllerBase).GetField("_view", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? StoryObjectDatabaseField =
            typeof(UIContainerUIController).GetField("_storyObjectDatabase", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? ConsoleField =
            typeof(UIScreen).GetField("_console", BindingFlags.NonPublic | BindingFlags.Instance);

        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                // Create the JLOR tab at OnShowStart. During Initialize the game is still
                // injecting the view hierarchy, so a clone can stall the UIScreenStack.
                var onShowStart = AccessTools.Method(typeof(SettingsUIScreen), "OnShowStart");
                if (onShowStart != null)
                {
                    harmony.Patch(onShowStart, postfix: new HarmonyMethod(typeof(SettingsPatches), nameof(SettingsUIScreen_OnShowStart)));
                    Plugin.LogInfo("Patched SettingsUIScreen.OnShowStart successfully.");
                }
                else
                {
                    Plugin.LogWarning("SettingsUIScreen.OnShowStart not found; JLOR settings tab will not be added.");
                }

                var confirm = new HarmonyMethod(typeof(SettingsPatches), nameof(ConfirmBeforeSaveOrExit));
                foreach (string method in new[] { "SavePressed", "ExitToMainMenuPressed", "ExitToDesktopPressed" })
                    harmony.Patch(AccessTools.DeclaredMethod(typeof(InGameSettingsUIScreen), method), prefix: confirm);
                harmony.Patch(AccessTools.DeclaredMethod(typeof(PauseMenuUIController), "OnHideStart"),
                    postfix: new HarmonyMethod(typeof(SettingsPatches), nameof(OnPauseClosed)));
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to patch SettingsUIScreen: {ex}");
            }
        }

        private static IEnumerable<UIScreenCamera> PendingScreens(SettingsUIScreen parent)
        {
            if (SubScreensField?.GetValue(parent) is not List<UIScreenCamera> screens)
                yield break;

            foreach (var screen in screens)
            {
                if ((screen is DisplaySettingsUIScreen display && DisplayCalibrationPatches.HasChanges(display)) ||
                    (screen is AudioSettingsUIScreen audio && AudioSettingsPatches.HasChanges(audio)))
                    yield return screen;
            }
        }

        // Loading another run can close the pause menu without going through Resume.
        private static void OnPauseClosed(PauseMenuUIController __instance)
        {
            try
            {
                var parent = (InGameSettingsUIScreen)AccessTools.Property(typeof(PauseMenuUIController), "_pauseScreen")
                    .GetValue(__instance);
                if (parent == null)
                    return;
                foreach (var screen in PendingScreens(parent))
                    screen.ResetTemporaryData();
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not clear pending settings when leaving pause: {ex.Message}");
            }
        }

        // Use the same settings confirmation as Resume before saving or exiting.
        private static bool ConfirmBeforeSaveOrExit(InGameSettingsUIScreen __instance, MethodBase __originalMethod)
        {
            try
            {
                if (!PendingScreens(__instance).Any())
                    return true;

                var proceed = (Action)((MethodInfo)__originalMethod).CreateDelegate(typeof(Action), __instance);
                var prompt = AccessTools.Method(typeof(SettingsUIScreen), "CheckIfConfirmSettingsNeeded");
                return !(bool)prompt.Invoke(__instance, new object[] { proceed, proceed });
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not check for pending settings: {ex.Message}");
                return true;
            }
        }

        private static void SettingsUIScreen_OnShowStart(SettingsUIScreen __instance)
        {
            try
            {
                EnsureJLORCategory(__instance);
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in SettingsUIScreen.OnShowStart postfix: {ex}");
            }
        }

        public static void EnsureJLORCategory(SettingsUIScreen screen)
        {
            if (screen == null || screen.gameObject == null)
                return;

            // Ignore raw prefabs
            if (string.IsNullOrEmpty(screen.gameObject.scene.name) && screen.transform.parent == null)
                return;

            // In-game settings uses a different (video) transition stack; this screen is only
            // validated against the front-end camera stack.
            if (!(screen is FrontEndSettingsUIScreen))
                return;

            var layout = SettingOptionsLayoutField?.GetValue(screen) as VerticalLayoutGroup;
            if (layout == null)
            {
                Plugin.LogWarning("SettingsUIScreen._settingOptionsLayout is null.");
                return;
            }

            // 1. Ensure JLORSettingsUIScreen exists
            var jlorScreen = EnsureJLORSubScreen(screen);
            if (jlorScreen == null)
            {
                Plugin.LogWarning("Failed to resolve or create JLORSettingsUIScreen.");
                return;
            }

            // 2. The auto-update row is cloned from a live settings option button.
            if (jlorScreen.ButtonTemplate == null)
            {
                var template = FindOptionButtonTemplate(layout);
                if (template != null)
                    jlorScreen.ButtonTemplate = template.gameObject;
            }

            // 3. Ensure JLOR category button exists in SettingOptionsLayout
            EnsureCategoryButton(screen, layout, jlorScreen);
        }

        private static UISelectable? FindOptionButtonTemplate(VerticalLayoutGroup layout)
        {
            try
            {
                for (int i = 0; i < layout.transform.childCount; i++)
                {
                    var child = layout.transform.GetChild(i);
                    if (!child.gameObject.activeSelf || child.name == JlorButtonName)
                        continue;

                    var selectable = child.GetComponent<UISelectable>();
                    if (selectable != null)
                        return selectable;
                }

                return layout.GetComponentInChildren<UISelectable>(true);
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not find a settings option button template: {ex.Message}");
                return null;
            }
        }

        private static JLORSettingsUIScreen? EnsureJLORSubScreen(SettingsUIScreen screen)
        {
            try
            {
                var existing = screen.GetComponentInChildren<JLORSettingsUIScreen>(true);
                if (existing == null && screen.transform.parent != null)
                {
                    existing = screen.transform.parent.GetComponentInChildren<JLORSettingsUIScreen>(true);
                }

                if (existing != null)
                {
                    return existing;
                }

                // OnShowStart runs after the view has been injected, so the live settings screen
                // holds the real references. A freshly Instantiated clone never has them.
                var pStack = ParentStackField?.GetValue(screen) as UIScreenStack;
                var transCtrl = TransitionControllerField?.GetValue(screen) as UIScreenTransitionControllerBase;
                var uiManager = UiManagerField?.GetValue(screen);
                var inputManager = InputManagerField?.GetValue(screen);
                var log = LogField?.GetValue(screen);
                var diContainer = DiContainerField?.GetValue(screen) as DiContainer;
                var view = ViewField?.GetValue(screen);
                var storyDb = StoryObjectDatabaseField?.GetValue(screen);
                var console = ConsoleField?.GetValue(screen);

                if (pStack == null || transCtrl == null || uiManager == null || inputManager == null || log == null || diContainer == null)
                {
                    Plugin.LogError(
                        "Cannot create JLOR settings screen: missing dependencies " +
                        $"(stack={pStack != null}, transitions={transCtrl != null}, uiManager={uiManager != null}, " +
                        $"inputManager={inputManager != null}, log={log != null}, container={diContainer != null}).");
                    return null;
                }

                UIScreenCamera? templateScreen = null;
                var subScreens = SubScreensField?.GetValue(screen) as List<UIScreenCamera>;
                if (subScreens != null)
                {
                    foreach (var s in subScreens)
                    {
                        if (s is AudioSettingsUIScreen audioScreen)
                        {
                            templateScreen = audioScreen;
                            break;
                        }
                        else if (templateScreen == null && s != null)
                        {
                            templateScreen = s;
                        }
                    }
                }

                if (templateScreen == null)
                {
                    var foundAudio = screen.transform.parent != null
                        ? screen.transform.parent.GetComponentInChildren<AudioSettingsUIScreen>(true)
                        : screen.GetComponentInChildren<AudioSettingsUIScreen>(true);
                    templateScreen = foundAudio;
                }

                if (templateScreen == null)
                {
                    Plugin.LogWarning("No template sub-screen found to clone for JLOR.");
                    return null;
                }

                Plugin.LogInfo($"Cloning JLORSettingsUIScreen from template '{templateScreen.name}'...");

                bool wasActive = templateScreen.gameObject.activeSelf;
                templateScreen.gameObject.SetActive(false);

                GameObject clonedScreenGo = UnityEngine.Object.Instantiate(templateScreen.gameObject, templateScreen.transform.parent);
                clonedScreenGo.name = JLORSettingsUIScreen.ScreenObjectName;

                if (wasActive)
                {
                    templateScreen.gameObject.SetActive(true);
                }

                // Keep the clone active while it is injected and initialised. InitializeScreen
                // performs the initial InstantHide right after.
                clonedScreenGo.SetActive(true);

                var oldScreenComponent = clonedScreenGo.GetComponent<UIScreen>();

                var oldTransitions = oldScreenComponent != null ? TransitionsField?.GetValue(oldScreenComponent) : null;
                var oldBackVisual = oldScreenComponent != null ? BackVisualDataField?.GetValue(oldScreenComponent) : null;
                var oldIdleVisual = oldScreenComponent != null ? IdleVisualDataField?.GetValue(oldScreenComponent) : null;
                var oldCustomEntry = oldScreenComponent != null ? CustomEntryVisualDataField?.GetValue(oldScreenComponent) : null;
                var oldCustomExit = oldScreenComponent != null ? CustomExitVisualDataField?.GetValue(oldScreenComponent) : null;
                var oldBackButton = oldScreenComponent != null ? BackButtonField?.GetValue(oldScreenComponent) as UIButton : null;
                var oldFirstSelected = oldScreenComponent != null ? FirstSelectedField?.GetValue(oldScreenComponent) as UISelectable : null;

                var soundDispatchers = clonedScreenGo.GetComponentsInChildren<WwiseSoundDispatcher>(true);
                foreach (var sd in soundDispatchers)
                {
                    if (sd != null) UnityEngine.Object.DestroyImmediate(sd);
                }

                if (oldScreenComponent != null)
                {
                    UnityEngine.Object.DestroyImmediate(oldScreenComponent);
                }

                var jlorScreen = clonedScreenGo.AddComponent<JLORSettingsUIScreen>();

                // Copy the references that only ever exist at runtime.
                if (uiManager != null) UiManagerField?.SetValue(jlorScreen, uiManager);
                if (inputManager != null) InputManagerField?.SetValue(jlorScreen, inputManager);
                if (log != null) LogField?.SetValue(jlorScreen, log);
                if (diContainer != null) DiContainerField?.SetValue(jlorScreen, diContainer);
                if (view != null) ViewField?.SetValue(jlorScreen, view);
                if (storyDb != null) StoryObjectDatabaseField?.SetValue(jlorScreen, storyDb);
                if (console != null) ConsoleField?.SetValue(jlorScreen, console);

                // Copy the serialized screen data from the destroyed template component, since
                // AddComponent creates a component with default (null) serialized fields.
                if (oldTransitions != null) TransitionsField?.SetValue(jlorScreen, oldTransitions);
                if (oldBackVisual != null) BackVisualDataField?.SetValue(jlorScreen, oldBackVisual);
                if (oldIdleVisual != null) IdleVisualDataField?.SetValue(jlorScreen, oldIdleVisual);
                if (oldCustomEntry != null) CustomEntryVisualDataField?.SetValue(jlorScreen, oldCustomEntry);
                if (oldCustomExit != null) CustomExitVisualDataField?.SetValue(jlorScreen, oldCustomExit);
                if (oldBackButton != null) BackButtonField?.SetValue(jlorScreen, oldBackButton);
                if (oldFirstSelected != null) FirstSelectedField?.SetValue(jlorScreen, oldFirstSelected);

                // The stack and transition controller are runtime references on the live screen;
                // they were never available on the clone.
                TransitionControllerField?.SetValue(jlorScreen, transCtrl);
                ParentStackField?.SetValue(jlorScreen, pStack);

                // This is the same call UIManager uses when it loads a view. It fills
                // [InjectField] members on the clone and its children (input prompts,
                // control-scheme visibility, ...).
                try
                {
                    diContainer!.InjectGameObject(clonedScreenGo);
                    Plugin.LogInfo("Injected DiContainer into cloned JLOR settings screen.");
                }
                catch (Exception injectEx)
                {
                    Plugin.LogWarning($"DiContainer.InjectGameObject failed on JLOR screen: {injectEx.Message}");
                }

                var resolvedInputManager = InputManagerField?.GetValue(jlorScreen);
                var resolvedUiManager = UiManagerField?.GetValue(jlorScreen);
                var resolvedLog = LogField?.GetValue(jlorScreen);
                if (resolvedInputManager == null || resolvedUiManager == null || resolvedLog == null)
                {
                    Plugin.LogError(
                        "JLOR settings screen dependencies are still null after injection " +
                        $"(inputManager={resolvedInputManager != null}, uiManager={resolvedUiManager != null}, log={resolvedLog != null}). Aborting.");
                    UnityEngine.Object.DestroyImmediate(clonedScreenGo);
                    return null;
                }

                jlorScreen.CaptureContentRoot(clonedScreenGo);
                CleanSubScreenContent(clonedScreenGo);
                UpdateScreenTitle(clonedScreenGo, "JLOR");

                // The old first-selected element was most likely one of the destroyed sliders;
                // fall back to the back button so controller navigation still works.
                var firstSelected = FirstSelectedField?.GetValue(jlorScreen) as UISelectable;
                if (firstSelected == null || firstSelected.gameObject == null)
                {
                    var fallback = oldBackButton != null ? oldBackButton.GetComponent<UISelectable>() : null;
                    if (fallback != null)
                    {
                        FirstSelectedField?.SetValue(jlorScreen, fallback);
                    }
                }

                // Initialize() wires the input-device and view-focus subscriptions;
                // InitializeScreen() assigns the stack/transition controller and hides the screen.
                jlorScreen.Initialize();
                jlorScreen.InitializeScreen(pStack, transCtrl);

                if (subScreens != null && !subScreens.Contains(jlorScreen))
                {
                    subScreens.Add(jlorScreen);
                }

                Plugin.LogInfo(
                    "JLORSettingsUIScreen created. " +
                    $"ParentStack={pStack != null}, TransController={transCtrl != null}, Container={jlorScreen.UIContainer != null}");

                return jlorScreen;
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in EnsureJLORSubScreen: {ex}");
                return null;
            }
        }

        private static void CleanSubScreenContent(GameObject screenGo)
        {
            try
            {
                var sliders = screenGo.GetComponentsInChildren<SliderUIElement>(true);
                foreach (var s in sliders)
                {
                    if (s != null && s.gameObject != null)
                        UnityEngine.Object.DestroyImmediate(s.gameObject);
                }

                var cycles = screenGo.GetComponentsInChildren<CycleUIElement>(true);
                foreach (var c in cycles)
                {
                    if (c != null && c.gameObject != null)
                        UnityEngine.Object.DestroyImmediate(c.gameObject);
                }

                var dropdowns = screenGo.GetComponentsInChildren<DropdownUIElement>(true);
                foreach (var d in dropdowns)
                {
                    if (d != null && d.gameObject != null)
                        UnityEngine.Object.DestroyImmediate(d.gameObject);
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error cleaning sub-screen content: {ex.Message}");
            }
        }

        private static void UpdateScreenTitle(GameObject screenGo, string title)
        {
            try
            {
                var tmps = screenGo.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var tmp in tmps)
                {
                    if (tmp == null) continue;
                    if (tmp.GetComponentInParent<UIButton>() != null || tmp.GetComponentInParent<UISelectable>() != null)
                        continue;

                    var loc = tmp.GetComponent<LocalizeStringEvent>();
                    if (loc != null)
                    {
                        loc.enabled = false;
                    }

                    tmp.text = title;
                    Plugin.LogInfo($"Updated title text in '{tmp.name}' to '{title}'.");
                    break;
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error updating screen title: {ex.Message}");
            }
        }

        private static void EnsureCategoryButton(SettingsUIScreen settingsScreen, VerticalLayoutGroup layout, JLORSettingsUIScreen targetScreen)
        {
            try
            {
                var existingBtn = layout.transform.Find(JlorButtonName);
                if (existingBtn != null)
                {
                    var existingUiBtn = existingBtn.GetComponent<UIButton>();
                    if (existingUiBtn != null)
                    {
                        existingUiBtn.RemoveAllOnClickEvents();
                        existingUiBtn.AddOnClick(new UnityAction(() => TriggerTransition(settingsScreen, targetScreen)));
                    }
                    existingBtn.gameObject.SetActive(true);
                    return;
                }

                var templateButton = FindOptionButtonTemplate(layout);

                if (templateButton == null)
                {
                    Plugin.LogWarning("No template UISelectable found in SettingOptionsLayout.");
                    return;
                }

                Plugin.LogInfo($"Cloning JLOR settings category button from '{templateButton.name}'...");

                var diContainer = DiContainerField?.GetValue(settingsScreen) as DiContainer;

                GameObject newButtonGo = UnityEngine.Object.Instantiate(templateButton.gameObject, layout.transform);
                newButtonGo.name = JlorButtonName;

                if (diContainer != null)
                {
                    try
                    {
                        diContainer.InjectGameObject(newButtonGo);
                    }
                    catch (Exception btnInjectEx)
                    {
                        Plugin.LogWarning($"DiContainer.InjectGameObject on button failed: {btnInjectEx.Message}");
                    }
                }

                var uiButton = newButtonGo.GetComponent<UIButton>();
                if (uiButton != null)
                {
                    uiButton.RemoveAllOnClickEvents();
                    uiButton.AddOnClick(new UnityAction(() => TriggerTransition(settingsScreen, targetScreen)));
                }
                else
                {
                    Plugin.LogWarning("Cloned JLOR settings button has no UIButton; it will not be clickable.");
                }

                var buttonTmps = newButtonGo.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var tmp in buttonTmps)
                {
                    if (tmp == null) continue;
                    var loc = tmp.GetComponent<LocalizeStringEvent>();
                    if (loc != null)
                    {
                        loc.enabled = false;
                    }
                    tmp.text = "JLOR";
                }

                newButtonGo.SetActive(true);
                newButtonGo.transform.SetAsLastSibling();

                RebuildSettingsListNavigationMethod?.Invoke(settingsScreen, null);

                if (layout.transform is RectTransform rt)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
                }

                Plugin.LogInfo("JLOR settings category button successfully added and navigation rebuilt.");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in EnsureCategoryButton: {ex}");
            }
        }

        private static void TriggerTransition(SettingsUIScreen settingsScreen, JLORSettingsUIScreen targetScreen)
        {
            try
            {
                if (targetScreen == null || targetScreen.gameObject == null)
                {
                    Plugin.LogWarning("TriggerTransition called with a null JLOR screen.");
                    return;
                }

                if (targetScreen.IsVisible || targetScreen.IsShowing)
                {
                    Plugin.LogInfo("JLOR settings screen is already open; ignoring duplicate click.");
                    return;
                }

                var pStack = ParentStackField?.GetValue(settingsScreen) as UIScreenStack;
                var transCtrl = TransitionControllerField?.GetValue(settingsScreen) as UIScreenTransitionControllerBase;
                bool isVisible = settingsScreen.IsVisible;

                Plugin.LogInfo($"TriggerTransition: isVisible={isVisible}, transCtrl={transCtrl != null}, pStack={pStack != null}");

                if (pStack == null)
                {
                    // Last-resort fallback: show directly. Never hide the previous screen here.
                    targetScreen.Show();
                    Plugin.LogInfo("Invoked Show directly on targetScreen (no parent stack).");
                    return;
                }

                if (transCtrl != null && !transCtrl.IsReady)
                {
                    Plugin.LogWarning("Settings transition controller is not ready; ignoring JLOR click.");
                    return;
                }

                // Default hidePreviousScreen=true. The settings screen is a properly injected
                // game screen, so its Hide() completes and the stack is not left waiting.
                pStack.PushScreen(targetScreen);
                Plugin.LogInfo("Pushed JLORSettingsUIScreen to UIScreenStack (hidePreviousScreen=true).");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error during TriggerTransition: {ex}");
            }
        }
    }
}
