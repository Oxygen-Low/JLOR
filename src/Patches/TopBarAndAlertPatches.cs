using System;
using System.Reflection;
using HarmonyLib;
using LoG.Core.Localization;
using LoG.LBY.Game;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using JLOR.UI;

namespace JLOR.Patches
{
    public static class TopBarAndAlertPatches
    {
        private static readonly MethodInfo? _updateTagEnabledChildrenMethod =
            AccessTools.Method(typeof(WarningListUIController<CharacterTagConfig>), "UpdateEnabledChildren", Type.EmptyTypes);

        private static readonly MethodInfo? _updateHazardEnabledChildrenMethod =
            AccessTools.Method(typeof(WarningListUIController<HazardConfig>), "UpdateEnabledChildren", Type.EmptyTypes);

        private static readonly MethodInfo? _updateCrewStatusCountersMethod =
            AccessTools.Method(typeof(ResourcePanelCrewStatusColumn), "UpdateCounters", Type.EmptyTypes);

        private static readonly MethodInfo? _updateCrewNeedCountersMethod =
            AccessTools.Method(typeof(ResourcePanelCrewNeedColumn), "UpdateCounters", Type.EmptyTypes);

        private static readonly MethodInfo? _updateCrewHopeHealthStatsMethod =
            AccessTools.Method(typeof(ResourcePanelCrewHopeHealthColumn), "UpdateStats", Type.EmptyTypes);

        private static readonly FieldInfo? _warningIconCountField =
            AccessTools.Field(typeof(WarningIconUIController), "_count");

        private static readonly FieldInfo? _headingLocField =
            AccessTools.Field(typeof(SelectableLBYUITooltip), "_headingLoc");
        private static readonly FieldInfo? _descriptionLocField =
            AccessTools.Field(typeof(SelectableLBYUITooltip), "_descriptionLoc");
        private static readonly FieldInfo? _noteLocField =
            AccessTools.Field(typeof(SelectableLBYUITooltip), "_noteLoc");
        private static readonly FieldInfo? _flavorTextLocField =
            AccessTools.Field(typeof(SelectableLBYUITooltip), "_flavorTextLoc");

        public static void ApplyPatches(Harmony harmony)
        {
            try
            {
                // 1. Tooltip display refresh: Ensure tooltips always refresh their text and parameters when shown or when data changes
                var showTooltipMethod = AccessTools.Method(typeof(TooltipTargetUI), nameof(TooltipTargetUI.ShowTooltip));
                if (showTooltipMethod != null)
                {
                    harmony.Patch(showTooltipMethod, postfix: new HarmonyMethod(typeof(TopBarAndAlertPatches), nameof(ShowTooltip_Postfix)));
                    Plugin.LogInfo("Successfully patched TooltipTargetUI.ShowTooltip");
                }
                else
                {
                    Plugin.LogWarning("TooltipTargetUI.ShowTooltip method not found.");
                }

                var onTooltipDataChangedMethod = AccessTools.Method(typeof(LBYUIToggleTooltipTargetUI), nameof(LBYUIToggleTooltipTargetUI.OnTooltipDataChanged));
                if (onTooltipDataChangedMethod != null)
                {
                    harmony.Patch(onTooltipDataChangedMethod, prefix: new HarmonyMethod(typeof(TopBarAndAlertPatches), nameof(OnTooltipDataChanged_Prefix)));
                    Plugin.LogInfo("Successfully patched LBYUIToggleTooltipTargetUI.OnTooltipDataChanged");
                }
                else
                {
                    Plugin.LogWarning("LBYUIToggleTooltipTargetUI.OnTooltipDataChanged method not found.");
                }

                // 2. Alert badge count & tooltip synchronization
                var setCountMethod = AccessTools.Method(typeof(WarningIconUIController), nameof(WarningIconUIController.SetCount), new[] { typeof(int) });
                if (setCountMethod != null)
                {
                    harmony.Patch(setCountMethod, postfix: new HarmonyMethod(typeof(TopBarAndAlertPatches), nameof(SetCount_Postfix)));
                    Plugin.LogInfo("Successfully patched WarningIconUIController.SetCount");
                }
                else
                {
                    Plugin.LogWarning("WarningIconUIController.SetCount method not found.");
                }

                // 3. Fix alert list visibility updates for tag and hazard warnings
                var tagUpdateEnabledMethod = AccessTools.Method(typeof(TagWarningListUIController), "UpdateEnabledChildren", new[] { typeof(int) });
                if (tagUpdateEnabledMethod != null)
                {
                    harmony.Patch(tagUpdateEnabledMethod, prefix: new HarmonyMethod(typeof(TopBarAndAlertPatches), nameof(TagWarningList_UpdateEnabledChildren_Prefix)));
                    Plugin.LogInfo("Successfully patched TagWarningListUIController.UpdateEnabledChildren");
                }
                else
                {
                    Plugin.LogWarning("TagWarningListUIController.UpdateEnabledChildren method not found.");
                }

                var hazardUpdateEnabledMethod = AccessTools.Method(typeof(HazardWarningListUIController), "UpdateEnabledChildren", new[] { typeof(int) });
                if (hazardUpdateEnabledMethod != null)
                {
                    harmony.Patch(hazardUpdateEnabledMethod, prefix: new HarmonyMethod(typeof(TopBarAndAlertPatches), nameof(HazardWarningList_UpdateEnabledChildren_Prefix)));
                    Plugin.LogInfo("Successfully patched HazardWarningListUIController.UpdateEnabledChildren");
                }
                else
                {
                    Plugin.LogWarning("HazardWarningListUIController.UpdateEnabledChildren method not found.");
                }

                // 4. Resource Panel Crew Status Columns refresh on show
                var controllerBaseOnShowStart = AccessTools.Method(typeof(LBYUIControllerBase), "OnShowStart");
                if (controllerBaseOnShowStart != null)
                {
                    harmony.Patch(controllerBaseOnShowStart, postfix: new HarmonyMethod(typeof(TopBarAndAlertPatches), nameof(LBYUIControllerBase_OnShowStart_Postfix)));
                    Plugin.LogInfo("Successfully patched LBYUIControllerBase.OnShowStart");
                }
                else
                {
                    Plugin.LogWarning("LBYUIControllerBase.OnShowStart method not found.");
                }

                // 5. Warning Icon click-to-focus registration
                var setupHazardMethod = AccessTools.Method(typeof(WarningIconUIController), nameof(WarningIconUIController.Setup), new[] { typeof(HazardConfig) });
                if (setupHazardMethod != null)
                {
                    harmony.Patch(setupHazardMethod, postfix: new HarmonyMethod(typeof(TopBarAndAlertPatches), nameof(WarningIcon_SetupHazard_Postfix)));
                    Plugin.LogInfo("Successfully patched WarningIconUIController.Setup(HazardConfig)");
                }
                else
                {
                    Plugin.LogWarning("WarningIconUIController.Setup(HazardConfig) method not found.");
                }

                var setupTagMethod = AccessTools.Method(typeof(WarningIconUIController), nameof(WarningIconUIController.Setup), new[] { typeof(CharacterTagConfig) });
                if (setupTagMethod != null)
                {
                    harmony.Patch(setupTagMethod, postfix: new HarmonyMethod(typeof(TopBarAndAlertPatches), nameof(WarningIcon_SetupTag_Postfix)));
                    Plugin.LogInfo("Successfully patched WarningIconUIController.Setup(CharacterTagConfig)");
                }
                else
                {
                    Plugin.LogWarning("WarningIconUIController.Setup(CharacterTagConfig) method not found.");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Failed to apply TopBar and Alert patches: {ex}");
            }
        }

        public static void RefreshTooltipLocalization(SelectableLBYUITooltip? tooltip)
        {
            if (tooltip == null) return;
            try
            {
                (_headingLocField?.GetValue(tooltip) as LocalizeStringEvent)?.RefreshString();
                (_descriptionLocField?.GetValue(tooltip) as LocalizeStringEvent)?.RefreshString();
                (_noteLocField?.GetValue(tooltip) as LocalizeStringEvent)?.RefreshString();
                (_flavorTextLocField?.GetValue(tooltip) as LocalizeStringEvent)?.RefreshString();

                var allLocs = tooltip.GetComponentsInChildren<LocalizeStringEvent>(true);
                if (allLocs != null)
                {
                    foreach (var loc in allLocs)
                    {
                        loc?.RefreshString();
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error refreshing tooltip localization: {ex.Message}");
            }
        }

        /// <summary>
        /// Ensures that whenever any tooltip is displayed (e.g. upon mouse hover), its text and localization
        /// parameters are immediately refreshed to reflect real-time game data.
        /// </summary>
        public static void ShowTooltip_Postfix(TooltipTargetUI __instance)
        {
            try
            {
                if (__instance is LBYUIToggleTooltipTargetUI toggleTargetUI)
                {
                    if (toggleTargetUI.LBYUITooltip is SelectableLBYUITooltip selectableTooltip)
                    {
                        if (toggleTargetUI.TooltipData is SelectableTooltipParamData paramData)
                        {
                            selectableTooltip.TooltipParamData = paramData;
                        }
                        selectableTooltip.UpdateTooltipText();
                        RefreshTooltipLocalization(selectableTooltip);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in ShowTooltip_Postfix: {ex.Message}");
            }
        }

        /// <summary>
        /// Fixes stale tooltip data by updating the tooltip text and refreshing localization strings.
        /// </summary>
        public static bool OnTooltipDataChanged_Prefix(LBYUIToggleTooltipTargetUI __instance)
        {
            try
            {
                if (__instance.LBYUITooltip is SelectableLBYUITooltip selectableTooltip)
                {
                    if (__instance.TooltipData is SelectableTooltipParamData paramData)
                    {
                        selectableTooltip.TooltipParamData = paramData;
                    }
                    selectableTooltip.UpdateTooltipText();
                    RefreshTooltipLocalization(selectableTooltip);
                    return false; // Handled fully with refresh
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in OnTooltipDataChanged_Prefix: {ex.Message}");
            }
            return true;
        }

        /// <summary>
        /// Ensures that alert icons properly clear their text when count reaches 0 and sync their tooltips immediately.
        /// </summary>
        public static void SetCount_Postfix(WarningIconUIController __instance, int count)
        {
            try
            {
                if (count <= 0)
                {
                    if (_warningIconCountField?.GetValue(__instance) is TextMeshProUGUI tmpText)
                    {
                        tmpText.text = string.Empty;
                    }
                }

                var toggleTooltipTarget = __instance.GetComponent<LBYUIToggleTooltipTargetUI>();
                if (toggleTooltipTarget != null && toggleTooltipTarget.LBYUITooltip is SelectableLBYUITooltip selectableTooltip)
                {
                    if (toggleTooltipTarget.TooltipData is SelectableTooltipParamData tooltipData)
                    {
                        selectableTooltip.TooltipParamData = tooltipData;
                    }
                    selectableTooltip.UpdateTooltipText();
                    RefreshTooltipLocalization(selectableTooltip);
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in SetCount_Postfix: {ex.Message}");
            }
        }

        /// <summary>
        /// Ensures tag alert list updates visibility regardless of whether newCount > 1, fixing stale visible alert slots.
        /// </summary>
        public static bool TagWarningList_UpdateEnabledChildren_Prefix(TagWarningListUIController __instance, int newCount)
        {
            try
            {
                _updateTagEnabledChildrenMethod?.Invoke(__instance, null);
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in TagWarningList_UpdateEnabledChildren_Prefix: {ex.Message}");
            }
            return false;
        }

        /// <summary>
        /// Ensures hazard alert list updates visibility regardless of whether newCount > 1.
        /// </summary>
        public static bool HazardWarningList_UpdateEnabledChildren_Prefix(HazardWarningListUIController __instance, int newCount)
        {
            try
            {
                _updateHazardEnabledChildrenMethod?.Invoke(__instance, null);
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in HazardWarningList_UpdateEnabledChildren_Prefix: {ex.Message}");
            }
            return false;
        }

        /// <summary>
        /// Refreshes all crew status, needs, and health/hope statistics columns whenever the Crew Status / Resource panel is opened.
        /// </summary>
        public static void LBYUIControllerBase_OnShowStart_Postfix(LBYUIControllerBase __instance)
        {
            try
            {
                if (__instance is CrewStatusUIController crewStatus)
                {
                    var statusColumns = crewStatus.GetComponentsInChildren<ResourcePanelCrewStatusColumn>(true);
                    if (statusColumns != null)
                    {
                        foreach (var col in statusColumns)
                        {
                            _updateCrewStatusCountersMethod?.Invoke(col, null);
                        }
                    }

                    var needColumns = crewStatus.GetComponentsInChildren<ResourcePanelCrewNeedColumn>(true);
                    if (needColumns != null)
                    {
                        foreach (var col in needColumns)
                        {
                            _updateCrewNeedCountersMethod?.Invoke(col, null);
                        }
                    }

                    var hopeHealthColumns = crewStatus.GetComponentsInChildren<ResourcePanelCrewHopeHealthColumn>(true);
                    if (hopeHealthColumns != null)
                    {
                        foreach (var col in hopeHealthColumns)
                        {
                            _updateCrewHopeHealthStatsMethod?.Invoke(col, null);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error refreshing CrewStatusUIController stats: {ex.Message}");
            }
        }

        public static void WarningIcon_SetupHazard_Postfix(WarningIconUIController __instance, HazardConfig hazardConfig)
        {
            try
            {
                if (__instance == null || hazardConfig == null) return;
                __instance.interactable = true;
                var graphic = __instance.targetGraphic ?? __instance.GetComponent<UnityEngine.UI.Image>();
                if (graphic != null)
                {
                    graphic.raycastTarget = true;
                }

                var clickHandler = __instance.gameObject.GetComponent<WarningIconClickHandler>();
                if (clickHandler == null)
                {
                    clickHandler = __instance.gameObject.AddComponent<WarningIconClickHandler>();
                }
                clickHandler.HazardConfig = hazardConfig;
                clickHandler.CharacterTagConfig = null;
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in WarningIcon_SetupHazard_Postfix: {ex.Message}");
            }
        }

        public static void WarningIcon_SetupTag_Postfix(WarningIconUIController __instance, CharacterTagConfig characterTag)
        {
            try
            {
                if (__instance == null || characterTag == null) return;
                __instance.interactable = true;
                var graphic = __instance.targetGraphic ?? __instance.GetComponent<UnityEngine.UI.Image>();
                if (graphic != null)
                {
                    graphic.raycastTarget = true;
                }

                var clickHandler = __instance.gameObject.GetComponent<WarningIconClickHandler>();
                if (clickHandler == null)
                {
                    clickHandler = __instance.gameObject.AddComponent<WarningIconClickHandler>();
                }
                clickHandler.CharacterTagConfig = characterTag;
                clickHandler.HazardConfig = null;
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error in WarningIcon_SetupTag_Postfix: {ex.Message}");
            }
        }
    }
}
