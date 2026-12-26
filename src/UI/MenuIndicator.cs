using System;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLOR.UI
{
    public static class MenuIndicator
    {
        public const string IndicatorObjectName = "JLOR_LoadedIndicator";

        public static bool EnsureIndicator(LoG.LBY.Game.MainMenuUIScreen mainMenu)
        {
            try
            {
                if (mainMenu == null || mainMenu.gameObject == null)
                    return false;

                // Ensure we are working on an instantiated scene object, not an asset prefab in memory
                if (string.IsNullOrEmpty(mainMenu.gameObject.scene.name) && mainMenu.transform.parent == null)
                {
                    return false;
                }

                // Retrieve target container first
                Transform? targetParent = null;
                int targetSiblingIndex = 0;
                GameObject? anchorObject = null;

                // 1. Try _buttonLayoutGroup field
                var buttonLayoutField = typeof(LoG.LBY.Game.MainMenuUIScreen).GetField("_buttonLayoutGroup", BindingFlags.NonPublic | BindingFlags.Instance);
                var buttonLayout = buttonLayoutField?.GetValue(mainMenu) as VerticalLayoutGroup;
                if (buttonLayout != null)
                {
                    targetParent = buttonLayout.transform;
                    targetSiblingIndex = 0;
                    anchorObject = buttonLayout.gameObject;
                }

                // Fast check if already in target container
                if (targetParent != null)
                {
                    Transform existingInTarget = targetParent.Find(IndicatorObjectName);
                    if (existingInTarget != null)
                    {
                        if (!existingInTarget.gameObject.activeSelf)
                        {
                            existingInTarget.gameObject.SetActive(true);
                        }
                        if (targetParent is RectTransform existingParentRt)
                        {
                            LayoutRebuilder.ForceRebuildLayoutImmediate(existingParentRt);
                        }
                        SyncWithButtonStyle(mainMenu, existingInTarget.gameObject);
                        return true;
                    }
                }

                // 2. Try _continueGameButton field
                if (targetParent == null)
                {
                    var buttonField = typeof(LoG.LBY.Game.MainMenuUIScreen).GetField("_continueGameButton", BindingFlags.NonPublic | BindingFlags.Instance);
                    var continueButton = buttonField?.GetValue(mainMenu) as Doozy.Runtime.UIManager.Components.UIButton;
                    if (continueButton != null && continueButton.transform.parent != null)
                    {
                        anchorObject = continueButton.gameObject;
                        targetParent = continueButton.transform.parent;
                        targetSiblingIndex = continueButton.transform.GetSiblingIndex();
                        Plugin.LogInfo($"Found _continueGameButton: '{continueButton.name}', parent: '{targetParent.name}'");
                    }
                }

                // 3. Fallback: search for VerticalLayoutGroup in children
                if (targetParent == null)
                {
                    var layout = mainMenu.GetComponentInChildren<VerticalLayoutGroup>(true);
                    if (layout != null)
                    {
                        targetParent = layout.transform;
                        targetSiblingIndex = 0;
                        anchorObject = layout.gameObject;
                        Plugin.LogInfo($"Fallback to VerticalLayoutGroup: '{layout.name}'");
                    }
                }

                if (targetParent == null)
                {
                    Plugin.LogWarning("Could not find target parent container in MainMenuUIScreen.");
                    return false;
                }

                // Check again in targetParent
                Transform alreadyInParent = targetParent.Find(IndicatorObjectName);
                if (alreadyInParent != null)
                {
                    if (!alreadyInParent.gameObject.activeSelf)
                    {
                        alreadyInParent.gameObject.SetActive(true);
                    }
                    if (targetParent is RectTransform existingParentRt)
                    {
                        LayoutRebuilder.ForceRebuildLayoutImmediate(existingParentRt);
                    }
                    SyncWithButtonStyle(mainMenu, alreadyInParent.gameObject);
                    return true;
                }

                Plugin.LogInfo("Injecting 'JLOR Loaded' indicator into Main Menu...");

                GameObject indicatorGo = new GameObject(IndicatorObjectName, typeof(RectTransform), typeof(CanvasRenderer));
                indicatorGo.transform.SetParent(targetParent, false);

                int uiLayer = anchorObject != null ? anchorObject.layer : LayerMask.NameToLayer("UI");
                if (uiLayer < 0) uiLayer = 5;
                indicatorGo.layer = uiLayer;

                // Setup RectTransform
                RectTransform rt = indicatorGo.GetComponent<RectTransform>();
                rt.localScale = Vector3.one;
                rt.localPosition = Vector3.zero;
                rt.localRotation = Quaternion.identity;
                rt.sizeDelta = new Vector2(300f, 32f);

                // Position at the desired sibling index
                indicatorGo.transform.SetSiblingIndex(targetSiblingIndex);

                // Configure LayoutElement so parent VerticalLayoutGroup allocates proper size
                LayoutElement layoutElement = indicatorGo.AddComponent<LayoutElement>();
                layoutElement.minHeight = 24f;
                layoutElement.preferredHeight = 32f;
                layoutElement.minWidth = 200f;
                layoutElement.preferredWidth = 300f;
                layoutElement.flexibleWidth = 1f;
                layoutElement.flexibleHeight = 0f;

                // Add TextMeshProUGUI
                TextMeshProUGUI tmp = indicatorGo.AddComponent<TextMeshProUGUI>();

                // Find font asset from existing TMP components in mainMenu or loaded resources
                TMP_FontAsset? fontAsset = null;
                Material? fontMat = null;

                var sampleTmps = mainMenu.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (sampleTmps != null && sampleTmps.Length > 0)
                {
                    foreach (var s in sampleTmps)
                    {
                        if (s != null && s.font != null)
                        {
                            fontAsset = s.font;
                            fontMat = s.fontSharedMaterial != null ? s.fontSharedMaterial : s.font.material;
                            break;
                        }
                    }
                }

                if (fontAsset == null)
                {
                    var allFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                    if (allFonts != null && allFonts.Length > 0)
                    {
                        fontAsset = allFonts[0];
                        fontMat = fontAsset.material;
                    }
                }

                if (fontAsset != null)
                {
                    tmp.font = fontAsset;
                    if (fontMat != null)
                    {
                        tmp.fontSharedMaterial = fontMat;
                    }
                    Plugin.LogInfo($"Assigned font: '{fontAsset.name}' to indicator.");
                }
                else
                {
                    Plugin.LogWarning("No TMP_FontAsset found for indicator!");
                }

                tmp.text = "JLOR Loaded";
                tmp.fontSize = 20f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(0.2f, 1f, 0.5f, 1f); // Bright emerald green
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Overflow;
                tmp.raycastTarget = false;
                tmp.alpha = 1f;
                tmp.enabled = true;

                indicatorGo.SetActive(true);

                if (targetParent is RectTransform parentRt)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(parentRt);
                }

                // Match font, size, style and row height of the real menu buttons
                SyncWithButtonStyle(mainMenu, indicatorGo);

                if (targetParent is RectTransform parentRtAfter)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(parentRtAfter);
                }

                Plugin.LogInfo("'JLOR Loaded' indicator successfully created and laid out!");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Error in EnsureIndicator: {ex}");
                return false;
            }
        }

        private static readonly string[] ReferenceButtonFields =
        {
            "_continueGameButton", "_loadGameButton", "_exitGameButton", "_creditsButton"
        };

        /// <summary>
        /// Finds the label of a real main menu button to copy text styling from.
        /// Prefers buttons that are currently visible, since hidden ones may not have been laid out / auto-sized yet.
        /// </summary>
        private static TextMeshProUGUI? FindReferenceButtonText(LoG.LBY.Game.MainMenuUIScreen mainMenu, out RectTransform? buttonRect)
        {
            buttonRect = null;
            TextMeshProUGUI? fallback = null;
            RectTransform? fallbackRect = null;

            foreach (var fieldName in ReferenceButtonFields)
            {
                var field = typeof(LoG.LBY.Game.MainMenuUIScreen).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
                var button = field?.GetValue(mainMenu) as Doozy.Runtime.UIManager.Components.UIButton;
                if (button == null)
                    continue;

                TextMeshProUGUI? label = null;
                foreach (var candidate in button.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (candidate != null && candidate.font != null && !string.IsNullOrWhiteSpace(candidate.text))
                    {
                        label = candidate;
                        break;
                    }
                }
                if (label == null)
                    continue;

                var rect = button.transform as RectTransform;
                if (button.gameObject.activeInHierarchy)
                {
                    buttonRect = rect;
                    return label;
                }

                if (fallback == null)
                {
                    fallback = label;
                    fallbackRect = rect;
                }
            }

            buttonRect = fallbackRect;
            return fallback;
        }

        /// <summary>
        /// Copies font, font size, style and row height from a main menu button onto the indicator.
        /// Called on creation and on every periodic scan so it follows late localization / auto-sizing.
        /// Only touches the indicator (and rebuilds layout) when something actually changed.
        /// </summary>
        private static void SyncWithButtonStyle(LoG.LBY.Game.MainMenuUIScreen mainMenu, GameObject indicatorGo)
        {
            try
            {
                var tmp = indicatorGo.GetComponent<TextMeshProUGUI>();
                if (tmp == null)
                    return;

                var reference = FindReferenceButtonText(mainMenu, out var buttonRect);
                if (reference == null)
                    return;

                bool changed = false;

                if (tmp.font != reference.font)
                {
                    tmp.font = reference.font;
                    changed = true;
                }
                if (reference.fontSharedMaterial != null && tmp.fontSharedMaterial != reference.fontSharedMaterial)
                {
                    tmp.fontSharedMaterial = reference.fontSharedMaterial;
                    changed = true;
                }

                // When the button label auto-sizes, fontSize holds the resolved size, so copy that directly.
                if (tmp.enableAutoSizing)
                {
                    tmp.enableAutoSizing = false;
                    changed = true;
                }
                if (reference.fontSize > 0f && !Mathf.Approximately(tmp.fontSize, reference.fontSize))
                {
                    tmp.fontSize = reference.fontSize;
                    changed = true;
                }
                if (tmp.fontStyle != reference.fontStyle)
                {
                    tmp.fontStyle = reference.fontStyle;
                    changed = true;
                }
                if (!Mathf.Approximately(tmp.characterSpacing, reference.characterSpacing))
                {
                    tmp.characterSpacing = reference.characterSpacing;
                    changed = true;
                }

                var layoutElement = indicatorGo.GetComponent<LayoutElement>();
                if (layoutElement != null && buttonRect != null)
                {
                    float height = buttonRect.rect.height;
                    if (height > 1f && !Mathf.Approximately(layoutElement.preferredHeight, height))
                    {
                        layoutElement.minHeight = height;
                        layoutElement.preferredHeight = height;
                        changed = true;
                    }

                    // Match the button's width so the layout group positions us exactly like a button
                    float minWidth = LayoutUtility.GetMinWidth(buttonRect);
                    float prefWidth = LayoutUtility.GetPreferredWidth(buttonRect);
                    float flexWidth = LayoutUtility.GetFlexibleWidth(buttonRect);
                    float rectWidth = buttonRect.rect.width;
                    if (prefWidth <= 1f) prefWidth = rectWidth;

                    if (prefWidth > 1f &&
                        (!Mathf.Approximately(layoutElement.preferredWidth, prefWidth) ||
                         !Mathf.Approximately(layoutElement.minWidth, minWidth) ||
                         !Mathf.Approximately(layoutElement.flexibleWidth, flexWidth)))
                    {
                        layoutElement.minWidth = minWidth;
                        layoutElement.preferredWidth = prefWidth;
                        layoutElement.flexibleWidth = flexWidth;
                        changed = true;
                    }

                    // In case the parent layout group doesn't control child width
                    var indicatorRt = (RectTransform)indicatorGo.transform;
                    if (rectWidth > 1f && !Mathf.Approximately(indicatorRt.sizeDelta.x, rectWidth))
                    {
                        indicatorRt.sizeDelta = new Vector2(rectWidth, indicatorRt.sizeDelta.y);
                        changed = true;
                    }

                    // Reproduce the label's horizontal inset inside its button, plus the label's own margins
                    var labelRt = reference.rectTransform;
                    var corners = new Vector3[4];
                    labelRt.GetWorldCorners(corners); // 0 = bottom-left, 2 = top-right
                    Vector3 labelMin = buttonRect.InverseTransformPoint(corners[0]);
                    Vector3 labelMax = buttonRect.InverseTransformPoint(corners[2]);
                    Rect br = buttonRect.rect;
                    float leftInset = Mathf.Max(0f, labelMin.x - br.xMin);
                    float rightInset = Mathf.Max(0f, br.xMax - labelMax.x);
                    var margin = new Vector4(
                        leftInset + reference.margin.x,
                        reference.margin.y,
                        rightInset + reference.margin.z,
                        reference.margin.w);
                    if (tmp.margin != margin)
                    {
                        tmp.margin = margin;
                        changed = true;
                    }
                }

                if (tmp.alignment != reference.alignment)
                {
                    tmp.alignment = reference.alignment;
                    changed = true;
                }

                if (changed)
                {
                    Plugin.LogInfo($"Indicator synced to button '{reference.name}': font '{reference.font?.name}', size {reference.fontSize}, style {reference.fontStyle}, alignment {reference.alignment}, row {(buttonRect != null ? buttonRect.rect.size.ToString() : "?")}, margin {tmp.margin}");
                    if (indicatorGo.transform.parent is RectTransform parentRt)
                    {
                        LayoutRebuilder.MarkLayoutForRebuild(parentRt);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Error syncing indicator style: {ex.Message}");
            }
        }
    }
}
