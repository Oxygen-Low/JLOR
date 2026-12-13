using System;
using System.Reflection;
using Doozy.Runtime.UIManager.Components;
using JLOR.Update;
using LoG.LBY.Game;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace JLOR.UI
{
    /// <summary>
    /// A single settings row inside the JLOR tab: "Automatic updates: ON/OFF".
    /// Built from a real settings option button so it looks and navigates like the rest of the menu.
    /// </summary>
    public static class JLORAutoUpdateRow
    {
        public const string RowObjectName = "JLOR_AutoUpdateRow";
        private const string RowTitle = "Automatic updates";

        private static readonly FieldInfo? FirstSelectedField =
            typeof(UIScreen).GetField("_firstSelected", BindingFlags.NonPublic | BindingFlags.Instance);

        public static void Ensure(JLORSettingsUIScreen screen)
        {
            try
            {
                if (screen == null)
                    return;

                var parent = screen.ContentParent;
                var template = screen.ButtonTemplate;
                if (parent == null || template == null)
                {
                    Plugin.LogWarning("JLOR auto-update row skipped: no content layout or button template yet.");
                    return;
                }

                Transform existing = parent.Find(RowObjectName);
                GameObject row;

                if (existing != null)
                {
                    row = existing.gameObject;
                }
                else
                {
                    row = UnityEngine.Object.Instantiate(template, parent);
                    row.name = RowObjectName;
                    row.SetActive(true);
                    row.transform.SetAsFirstSibling();

                    var layoutElement = row.GetComponent<LayoutElement>() ?? row.AddComponent<LayoutElement>();
                    layoutElement.preferredWidth = -1f;
                    layoutElement.flexibleWidth = 1f;
                    if (layoutElement.preferredHeight < 1f)
                        layoutElement.preferredHeight = 48f;

                    var button = row.GetComponent<UIButton>();
                    if (button == null)
                    {
                        Plugin.LogWarning("Auto-update row has no UIButton; it will not be clickable.");
                    }
                    else
                    {
                        button.RemoveAllOnClickEvents();
                        button.AddOnClick(new UnityAction(() => Toggle(row)));
                    }

                    var selectable = row.GetComponent<UISelectable>();
                    if (selectable != null)
                        FirstSelectedField?.SetValue(screen, selectable);

                    Plugin.LogInfo("Added the JLOR auto-update row to the settings tab.");
                }

                UpdateLabel(row);
                RebuildNavigation(parent);
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLOR auto-update row failed: {ex}");
            }
        }

        private static void Toggle(GameObject row)
        {
            try
            {
                UpdateSettings.SetEnabled(!UpdateSettings.Enabled);
                UpdateLabel(row);
                Plugin.LogInfo($"Auto-update is now {(UpdateSettings.Enabled ? "ON" : "OFF")}.");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLOR auto-update toggle failed: {ex}");
            }
        }

        private static void UpdateLabel(GameObject row)
        {
            var label = FindLabel(row.transform);
            if (label == null)
                return;

            var localizer = label.GetComponent<LocalizeStringEvent>();
            if (localizer != null)
                localizer.enabled = false;

            label.text = RowTitle + ": " + (UpdateSettings.Enabled ? "ON" : "OFF");
        }

        private static TextMeshProUGUI? FindLabel(Transform root)
        {
            foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (text != null)
                    return text;
            }

            return null;
        }

        private static void RebuildNavigation(Transform parent)
        {
            try
            {
                var layout = parent.GetComponent<HorizontalOrVerticalLayoutGroup>();
                layout?.RebuildNavigationExcludingInactive();
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not rebuild JLOR settings navigation: {ex.Message}");
            }
        }
    }
}
