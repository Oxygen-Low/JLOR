using System;
using System.Collections;
using System.IO;
using System.Reflection;
using HarmonyLib;
using JLOR.Update;
using LoG.Core.Localization;
using LoG.LBY.Game;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;

namespace JLOR.Setup
{
    /// <summary>
    /// Checks whether BepInEx's [Chainloader] HideManagerGameObject is enabled (the game
    /// destroys BepInEx's manager object during startup otherwise) and, if not, shows a native
    /// two-button popup on the main menu offering to enable it in BepInEx.cfg and relaunch.
    /// Ignoring only dismisses the prompt for the current session; it is shown again next launch.
    /// Lives on its own DontDestroyOnLoad host so it survives the manager object being destroyed.
    /// </summary>
    public class BepInExSetupPrompt : MonoBehaviour
    {
        private static BepInExSetupPrompt? _instance;
        private bool _needsAttention;
        private bool _dismissed;

        private static string ConfigPath => Path.Combine(BepInEx.Paths.ConfigPath, BepInExConfigFile.FileName);

        public static void Initialize()
        {
            try
            {
                if (_instance != null)
                    return;

                var host = new GameObject("JLOR_SetupHost");
                UnityEngine.Object.DontDestroyOnLoad(host);
                var prompt = host.AddComponent<BepInExSetupPrompt>();
                prompt._needsAttention = !BepInExConfigFile.IsHideManagerGameObjectEnabled(ConfigPath);
                _instance = prompt;

                if (prompt._needsAttention)
                    Plugin.LogWarning("[Chainloader] HideManagerGameObject is not enabled in BepInEx.cfg. The setup prompt will be shown on the main menu.");
                else
                    Plugin.LogInfo("[Chainloader] HideManagerGameObject is enabled in BepInEx.cfg.");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"BepInEx setup prompt failed to initialize: {ex}");
            }
        }

        /// <summary>
        /// Called when the main menu is entered. Returns true when the setup prompt took over
        /// (so the auto-update check should wait until the user dismisses or answers it).
        /// </summary>
        public static bool HandleMainMenuEntered()
        {
            var prompt = _instance;
            if (prompt == null || !prompt._needsAttention || prompt._dismissed)
                return false;

            return prompt.ShowPrompt();
        }

        private bool ShowPrompt()
        {
            try
            {
                var popupManager = ResolvePopupManager();
                if (popupManager == null)
                {
                    Plugin.LogWarning("Could not show the BepInEx setup prompt: no popup manager is available.");
                    return false;
                }

                if (popupManager.DisplayingPopup)
                {
                    Plugin.LogInfo("Another popup is already showing; deferring the BepInEx setup prompt.");
                    return false;
                }

                popupManager.NewMessage2Button(
                    new LocalizedString(),
                    new LocalizedString(),
                    okAction: OnEnableClicked,
                    cancelAction: OnIgnoreClicked);

                ApplyPromptText(popupManager);
                Plugin.LogInfo("Showing the BepInEx HideManagerGameObject setup prompt.");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to show the BepInEx setup prompt: {ex}");
                return false;
            }
        }

        private static PopupManager? ResolvePopupManager()
        {
            try
            {
                var uiManager = LBYAppManager.Instance?.LBYUIManager;
                return uiManager?.SystemPopupManager ?? uiManager?.GameplayPopupManager;
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not resolve the popup manager: {ex.Message}");
                return null;
            }
        }

        private static void ApplyPromptText(PopupManager popupManager)
        {
            try
            {
                var popupController = AccessTools.Field(typeof(PopupManager), "_popupController")?.GetValue(popupManager) as PopupUIController;
                var buttonController = AccessTools.Field(typeof(PopupUIController), "_message2buttonController")?.GetValue(popupController) as Popup2ButtonContainerUIController;
                if (buttonController == null)
                {
                    Plugin.LogWarning("BepInEx setup prompt opened, but its text fields could not be found.");
                    return;
                }

                SetText(buttonController, typeof(PopupBaseContainerUIController), "_titleString", SetupMessages.PromptTitle);
                SetText(buttonController, typeof(PopupBaseContainerUIController), "_messageString", SetupMessages.PromptBody);
                SetText(buttonController, typeof(Popup2ButtonContainerUIController), "_oKButtonString", SetupMessages.EnableAndRelaunch);
                SetText(buttonController, typeof(Popup2ButtonContainerUIController), "_cancelButtonString", SetupMessages.Ignore);
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"BepInEx setup prompt text could not be applied: {ex.Message}");
            }
        }

        private static void SetText(object container, Type declaringType, string fieldName, string text)
        {
            var field = declaringType.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            var localize = field?.GetValue(container) as LocalizeStringEvent;
            if (localize == null)
            {
                Plugin.LogWarning($"BepInEx setup prompt: field '{fieldName}' was not found.");
                return;
            }

            localize.SetUnlocalizedText(text);
        }

        private void OnEnableClicked()
        {
            try
            {
                Plugin.LogInfo("User chose to enable BepInEx HideManagerGameObject and relaunch.");
                StartCoroutine(EnableAndRelaunchRoutine());
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Could not start the relaunch after enabling HideManagerGameObject: {ex}");
            }
        }

        private void OnIgnoreClicked()
        {
            try
            {
                _dismissed = true;
                Plugin.LogInfo("User ignored the BepInEx HideManagerGameObject setup prompt for this session.");
                UpdateRunner.OnMainMenuEntered();
            }
            catch (Exception ex)
            {
                Plugin.LogError($"BepInEx setup prompt ignore handler failed: {ex}");
            }
        }

        private IEnumerator EnableAndRelaunchRoutine()
        {
            if (!BepInExConfigFile.TryEnableHideManagerGameObject(ConfigPath, out string error))
            {
                Plugin.LogError($"Could not enable HideManagerGameObject in '{ConfigPath}': {error}");
                UpdateStatusOverlay.Show(SetupMessages.CouldNotSaveConfig);
                yield return new WaitForSecondsRealtime(5f);
                UpdateStatusOverlay.Hide();
                yield break;
            }

            Plugin.LogInfo($"Enabled HideManagerGameObject in '{ConfigPath}'. Restarting the game.");
            for (int secondsLeft = 3; secondsLeft > 0; secondsLeft--)
            {
                UpdateStatusOverlay.Show(SetupMessages.Restarting(secondsLeft));
                yield return new WaitForSecondsRealtime(1f);
            }

            if (!GameRelauncher.TryScheduleRelaunch())
            {
                UpdateStatusOverlay.Show(SetupMessages.RestartManually);
                yield return new WaitForSecondsRealtime(5f);
                UpdateStatusOverlay.Hide();
                yield break;
            }

            Application.Quit();
        }
    }
}
