using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using LoG;
using LoG.LBY.Game;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using LoG.Core.Localization;
using TMPro;

namespace JLOR.Patches
{
    public static class SaveDiskSpacePatches
    {
        // 50 MB safety margin for saving (temp files + meta + game state + screenshots)
        public const long MinimumRequiredDiskSpaceBytes = 50L * 1024L * 1024L;

        private static bool _isDiskSpaceLow = false;
        private static bool _hasSubscribedToSaveRunCompleted = false;

        private static readonly FieldInfo? _savedARMField =
            AccessTools.Field(typeof(PauseMenuUIController), "_savedARMEventConfig");
        private static readonly FieldInfo? _failedToSaveARMField =
            AccessTools.Field(typeof(PauseMenuUIController), "_failedToSaveARMEventConfig");
        private static readonly FieldInfo? _messageManagerField =
            AccessTools.Field(typeof(PauseMenuUIController), "_messageManager");
        private static readonly FieldInfo? _gameSaveManagerField =
            AccessTools.Field(typeof(PauseMenuUIController), "_gameSaveManager");

        private static PauseMenuUIController? _activePauseMenuController;
        private static bool _manualSaveRequestedFromPauseMenu = false;

        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                // 1. Patch FileSystem.WriteFileAsync prefix to inspect available disk space
                var writeFileAsyncMethod = AccessTools.Method(
                    typeof(FileSystem),
                    nameof(FileSystem.WriteFileAsync),
                    new[] { typeof(FileParams), typeof(string) }
                );

                if (writeFileAsyncMethod != null)
                {
                    harmony.Patch(
                        writeFileAsyncMethod,
                        prefix: new HarmonyMethod(typeof(SaveDiskSpacePatches), nameof(WriteFileAsync_Prefix))
                    );
                    Plugin.LogInfo("Successfully patched FileSystem.WriteFileAsync");
                }
                else
                {
                    Plugin.LogWarning("FileSystem.WriteFileAsync method not found.");
                }

                // 2. Patch PauseMenuUIController.SaveGame to prevent premature "Game Saved" toast
                var saveGameMethod = AccessTools.Method(
                    typeof(PauseMenuUIController),
                    "SaveGame"
                );

                if (saveGameMethod != null)
                {
                    harmony.Patch(
                        saveGameMethod,
                        prefix: new HarmonyMethod(typeof(SaveDiskSpacePatches), nameof(PauseMenu_SaveGame_Prefix))
                    );
                    Plugin.LogInfo("Successfully patched PauseMenuUIController.SaveGame");
                }
                else
                {
                    Plugin.LogWarning("PauseMenuUIController.SaveGame method not found.");
                }

                // 3. Patch GameSaveManager.InitAsync to subscribe to global SaveRunCompleted
                var initAsyncMethod = AccessTools.Method(typeof(GameSaveManager), nameof(GameSaveManager.InitAsync));
                if (initAsyncMethod != null)
                {
                    harmony.Patch(
                        initAsyncMethod,
                        postfix: new HarmonyMethod(typeof(SaveDiskSpacePatches), nameof(GameSaveManager_InitAsync_Postfix))
                    );
                    Plugin.LogInfo("Successfully patched GameSaveManager.InitAsync");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply Save Disk Space patches: {ex}");
            }
        }

        public static void GameSaveManager_InitAsync_Postfix(GameSaveManager __instance)
        {
            try
            {
                if (!_hasSubscribedToSaveRunCompleted)
                {
                    __instance.SaveRunCompleted += OnGlobalSaveRunCompleted;
                    _hasSubscribedToSaveRunCompleted = true;
                    Plugin.LogInfo("Subscribed SaveDiskSpacePatches to GameSaveManager.SaveRunCompleted");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in GameSaveManager_InitAsync_Postfix: {ex}");
            }
        }

        public static bool CheckDiskSpace(string targetPath, long requiredBytes = MinimumRequiredDiskSpaceBytes)
        {
            try
            {
                string fullPath = Path.GetFullPath(targetPath);
                string pathRoot = Path.GetPathRoot(fullPath);
                if (!string.IsNullOrEmpty(pathRoot))
                {
                    DriveInfo driveInfo = new DriveInfo(pathRoot);
                    if (driveInfo.IsReady)
                    {
                        long freeBytes = driveInfo.AvailableFreeSpace;
                        if (freeBytes < requiredBytes)
                        {
                            Plugin.LogWarning($"Insufficient disk space on {pathRoot}: {freeBytes / (1024 * 1024)} MB available, required {requiredBytes / (1024 * 1024)} MB.");
                            return false;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Failed to check drive space for path '{targetPath}': {ex.Message}");
            }

            return true;
        }

        public static bool WriteFileAsync_Prefix(FileParams fileParams, string data)
        {
            _isDiskSpaceLow = false;

            if (fileParams != null && !string.IsNullOrEmpty(fileParams.Path))
            {
                long dataSizeBytes = 0;
                if (!string.IsNullOrEmpty(data))
                {
                    dataSizeBytes = data.Length * 2L; // approximate UTF-16 in memory
                }

                long requiredBytes = Math.Max(MinimumRequiredDiskSpaceBytes, dataSizeBytes + 10L * 1024L * 1024L);

                if (!CheckDiskSpace(fileParams.Path, requiredBytes))
                {
                    _isDiskSpaceLow = true;
                    Plugin.LogError($"Aborting save file write to '{fileParams}': Not enough disk space on device.");
                    return false; // Skips writing the file, WriteFileAsync will return default result (Failure)
                }
            }

            return true;
        }

        public static bool PauseMenu_SaveGame_Prefix(PauseMenuUIController __instance)
        {
            try
            {
                _activePauseMenuController = __instance;
                _manualSaveRequestedFromPauseMenu = true;
                _isDiskSpaceLow = false;

                var gameSaveManager = _gameSaveManagerField?.GetValue(__instance) as GameSaveManager;
                if (gameSaveManager == null)
                {
                    Plugin.LogWarning("GameSaveManager is null in PauseMenuUIController.");
                    return true;
                }

                if (!_hasSubscribedToSaveRunCompleted)
                {
                    gameSaveManager.SaveRunCompleted += OnGlobalSaveRunCompleted;
                    _hasSubscribedToSaveRunCompleted = true;
                }

                // Request save game WITHOUT premature onSaveComplete callback.
                // We handle showing success/failure when SaveRunCompleted actually fires.
                var request = gameSaveManager.RequestSaveGame(
                    GameSaveReason.Manual,
                    onSaveComplete: null,
                    onSaveFailed: () =>
                    {
                        _manualSaveRequestedFromPauseMenu = false;
                        HandleSaveFailure();
                    }
                );

                if (request == null)
                {
                    _manualSaveRequestedFromPauseMenu = false;
                    HandleSaveFailure();
                }

                return false; // Skip original method so premature onSaveComplete is not registered
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in PauseMenu_SaveGame_Prefix: {ex}");
                return true; // Fallback to original
            }
        }

        private static void OnGlobalSaveRunCompleted(FileSystemError error, uint runId, int slotIndex)
        {
            try
            {
                if (error == FileSystemError.Success)
                {
                    if (_manualSaveRequestedFromPauseMenu)
                    {
                        _manualSaveRequestedFromPauseMenu = false;
                        if (_activePauseMenuController != null)
                        {
                            var messageManager = _messageManagerField?.GetValue(_activePauseMenuController) as ActionReinforcementMessageManager;
                            var savedArm = _savedARMField?.GetValue(_activePauseMenuController) as ARMEventConfig;
                            if (messageManager != null && savedArm != null)
                            {
                                messageManager.ShowMessage(savedArm);
                            }
                        }
                    }
                }
                else
                {
                    // Save failed!
                    bool wasManual = _manualSaveRequestedFromPauseMenu;
                    _manualSaveRequestedFromPauseMenu = false;

                    if (_isDiskSpaceLow || wasManual)
                    {
                        HandleSaveFailure();
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in OnGlobalSaveRunCompleted: {ex}");
            }
        }

        private static void HandleSaveFailure()
        {
            try
            {
                if (_activePauseMenuController != null)
                {
                    var messageManager = _messageManagerField?.GetValue(_activePauseMenuController) as ActionReinforcementMessageManager;
                    var failedArm = _failedToSaveARMField?.GetValue(_activePauseMenuController) as ARMEventConfig;
                    if (messageManager != null && failedArm != null)
                    {
                        messageManager.ShowMessage(failedArm);
                    }
                }

                if (_isDiskSpaceLow)
                {
                    ShowNotEnoughSpacePopup();
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in HandleSaveFailure: {ex}");
            }
        }

        public static void ShowNotEnoughSpacePopup()
        {
            try
            {
                var appManager = LBYAppManager.Instance;
                var uiManager = appManager?.LBYUIManager;
                var popupManager = uiManager?.SystemPopupManager ?? uiManager?.GameplayPopupManager;

                if (popupManager != null)
                {
                    LocalizedString title = (LocalizedString)LocalizationKeys.Popup.LoadError.Title;
                    LocalizedString message = new LocalizedString();

                    var popup = popupManager.NewMessage1Button(title, message);

                    // Also customize the popup controller's text displays to guarantee custom English text display
                    EnsurePopupText(popup, "Save Failed", "Not enough disk space to save the game. Please free up space on your device and try again.");
                    Plugin.LogInfo("Displayed 'Not enough disk space' popup notification.");
                }
                else
                {
                    Plugin.LogWarning("PopupManager not available to display out of disk space error.");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to show disk space popup: {ex}");
            }
        }

        private static void EnsurePopupText(PopupMessage popup, string titleText, string messageText)
        {
            try
            {
                if (popup == null) return;

                // Attempt to update TMPro text or LocalizeStringEvent if present
                var popupControllerField = AccessTools.Field(typeof(PopupManager), "_popupController");
                var appManager = LBYAppManager.Instance;
                var uiManager = appManager?.LBYUIManager;
                var popupManager = uiManager?.SystemPopupManager ?? uiManager?.GameplayPopupManager;

                if (popupManager != null && popupControllerField != null)
                {
                    var popupController = popupControllerField.GetValue(popupManager) as PopupUIController;
                    if (popupController != null)
                    {
                        var msg1Field = AccessTools.Field(typeof(PopupUIController), "_message1buttonController");
                        var msg1Controller = msg1Field?.GetValue(popupController) as Popup1ButtonContainerUIController;
                        if (msg1Controller != null)
                        {
                            var titleField = AccessTools.Field(typeof(PopupBaseContainerUIController), "_titleString");
                            var titleLoc = titleField?.GetValue(msg1Controller) as LocalizeStringEvent;
                            titleLoc?.SetUnlocalizedText(titleText);

                            var msgField = AccessTools.Field(typeof(PopupBaseContainerUIController), "_messageString");
                            var msgLoc = msgField?.GetValue(msg1Controller) as LocalizeStringEvent;
                            msgLoc?.SetUnlocalizedText(messageText);

                            var tmpTexts = msg1Controller.GetComponentsInChildren<TMP_Text>(true);
                            if (tmpTexts != null && tmpTexts.Length > 0)
                            {
                                foreach (var t in tmpTexts)
                                {
                                    if (t.name.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0)
                                        t.text = titleText;
                                    else if (t.name.IndexOf("Message", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             t.name.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             t.name.IndexOf("Description", StringComparison.OrdinalIgnoreCase) >= 0)
                                        t.text = messageText;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"EnsurePopupText error: {ex.Message}");
            }
        }
    }
}
