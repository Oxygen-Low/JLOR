using System;
using System.Collections;
using HarmonyLib;
using JLOR.Calibration;
using LoG.LBY.Game;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace JLOR.UI
{
    internal static class GraphicsCalibrationUI
    {
        private const string ButtonName = "JLOR_AutoCalibrateGraphics";

        // Display has already hidden any platform-specific rows and rebuilt its navigation.
        internal static void Ensure(DisplaySettingsUIScreen screen, Action<GraphicsProfile> select)
        {
            try
            {
                var layout = Field<VerticalLayoutGroup>(screen, "_settingOptionsLayout");
                var first = layout.FindFirstSelectable();
                if (first == null)
                    return;

                var row = (RectTransform)first.transform;
                var canvas = (RectTransform)layout.GetComponentInParent<Canvas>().rootCanvas.transform;
                var existing = screen.transform.Find(ButtonName);
                var button = existing != null
                    ? existing.GetComponent<Button>()
                    : CreateButton(screen.transform, row);
                var anchor = button.GetComponent<CalibrationButtonPosition>() ??
                             button.gameObject.AddComponent<CalibrationButtonPosition>();
                anchor.Row = row;
                anchor.Canvas = canvas;
                anchor.Viewport = layout.GetComponentInParent<ScrollRect>()?.viewport;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => OpenProfiles(screen, button, select));

                // Keep Up/Down in the original list. Right reaches the new action before
                // entering the selected row's own left/right value editing mode.
                var navigation = first.navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnRight = button;
                first.navigation = navigation;
                button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = first,
                    selectOnDown = navigation.selectOnDown ?? first
                };
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not add graphics calibration to Display: {ex.Message}");
            }
        }

        private static Button CreateButton(Transform parent, Transform row)
        {
            // A dedicated button avoids copying the display mode cycle's input handlers.
            var go = new GameObject(ButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            var button = go.GetComponent<Button>();
            var background = go.GetComponent<Image>();
            var fill = row.Find("IMG_GlowBase")?.GetComponent<Image>();
            if (fill != null)
            {
                background.sprite = fill.sprite;
                background.type = fill.type;
            }
            button.targetGraphic = background;
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = new Color32(136, 251, 225, 0);
            colors.highlightedColor = colors.selectedColor = new Color32(136, 251, 225, 55);
            colors.pressedColor = new Color32(136, 251, 225, 90);
            background.canvasRenderer.SetColor(colors.normalColor);
            button.colors = colors;
            var border = row.Find("IMG_Outline")?.GetComponent<Image>();
            if (border != null && border.sprite != null)
            {
                var outline = new GameObject("Outline", typeof(RectTransform), typeof(Image));
                outline.layer = go.layer;
                outline.transform.SetParent(go.transform, false);
                var image = outline.GetComponent<Image>();
                image.rectTransform.anchorMin = Vector2.zero;
                image.rectTransform.anchorMax = Vector2.one;
                image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
                image.sprite = border.sprite;
                image.type = border.type;
                image.color = new Color32(136, 251, 225, 255);
                image.raycastTarget = false;
            }

            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.layer = go.layer;
            labelObject.transform.SetParent(go.transform, false);
            var label = labelObject.GetComponent<TextMeshProUGUI>();
            label.rectTransform.anchorMin = new Vector2(.04f, .05f);
            label.rectTransform.anchorMax = new Vector2(.96f, .95f);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            var sample = row.GetComponentInChildren<TMP_Text>(true);
            if (sample != null && sample.font != null)
            {
                label.font = sample.font;
                label.fontSharedMaterial = sample.fontSharedMaterial;
            }
            label.fontStyle = FontStyles.UpperCase;
            label.color = new Color32(136, 251, 225, 255);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMax = sample != null ? sample.fontSize : 26;
            label.fontSizeMin = label.fontSizeMax * .55f;
            label.raycastTarget = false;
            label.text = "Auto-Calibrate Graphics";
            return button;
        }

        private static void OpenProfiles(DisplaySettingsUIScreen screen, Button button, Action<GraphicsProfile> select)
        {
            PopupMessage2Button? popup = null;
            PopupManager? manager = null;
            Slider? slider = null;
            try
            {
                manager = LBYAppManager.Instance?.LBYUIManager?.GameplayPopupManager;
                if (manager == null || manager.DisplayingPopup)
                    return;

                var controller = Field<PopupUIController>(manager, "_popupController");
                var dialog = Field<Popup2ButtonContainerUIController>(controller, "_message2buttonController");
                var title = Field<LocalizeStringEvent>(dialog, "_titleString");
                var heading = title.GetComponent<TMP_Text>();
                var message = Field<LocalizeStringEvent>(dialog, "_messageString").GetComponent<TMP_Text>();
                var applyLabel = Field<LocalizeStringEvent>(dialog, "_oKButtonString").GetComponent<TMP_Text>();
                var cancelLabel = Field<LocalizeStringEvent>(dialog, "_cancelButtonString").GetComponent<TMP_Text>();
                var apply = Field<Selectable>(dialog, "_okButton");
                var cancel = Field<Selectable>(dialog, "_cancelButton");
                var applyNavigation = apply.navigation;
                var cancelNavigation = cancel.navigation;
                var size = DesktopMonitor.TryGet(out int width, out int height, out _)
                    ? $"Monitor resolution · {width} × {height}"
                    : "Using the current game resolution";

                slider = GraphicsProfileSlider.Create(message, apply);
                var popupTitle = new LocalizedString();
                var onShow = PopupCallback(ShowSlider);
                var onVisible = PopupCallback(FocusSlider);
                var onHide = PopupCallback(HideSlider);
                GraphicsProfile? choice = null;
                popup = manager.NewMessage2Button(popupTitle, new LocalizedString(),
                    okAction: () => choice = (GraphicsProfile)slider.value,
                    okLabelOverride: new LocalizedString(), cancelLabelOverride: new LocalizedString());
                popup.OnCloseAction += () =>
                {
                    try
                    {
                        dialog.OnShowCallback?.RemoveListener(onShow);
                        dialog.OnVisibleCallback?.RemoveListener(onVisible);
                        dialog.OnHideCallback?.RemoveListener(onHide);
                        HideSlider();
                        UnityEngine.Object.Destroy(slider.gameObject);
                        if (button != null && button.isActiveAndEnabled)
                            button.StartCoroutine(AfterClose(screen, button, dialog, manager, choice, select));
                    }
                    catch (Exception ex)
                    {
                        // PopupManager still needs to restore the previous input context.
                        Plugin.LogWarning($"Could not finish the calibration dialog: {ex.Message}");
                    }
                };
                // The game reuses this controller when another popup interrupts ours.
                // Keep its original navigation and layout intact for all other messages.
                dialog.OnShowCallback?.AddListener(onShow);
                dialog.OnVisibleCallback?.AddListener(onVisible);
                dialog.OnHideCallback?.AddListener(onHide);
                slider.onValueChanged.AddListener(Describe);
                ShowSlider();

                void Describe(float value)
                {
                    var description = (GraphicsProfile)value switch
                    {
                        GraphicsProfile.Performance => "Favors a higher frame rate.",
                        GraphicsProfile.Quality => "Favors finer visual detail.",
                        _ => "Balances frame rate and visual detail."
                    };
                    message.text = size + "\n" + description;
                }

                void ShowSlider()
                {
                    if (!ReferenceEquals(title.StringReference, popupTitle))
                    {
                        HideSlider();
                        return;
                    }
                    heading.text = "Calibrate Graphics";
                    applyLabel.text = "Apply";
                    cancelLabel.text = "Cancel";
                    Describe(slider.value);
                    slider.gameObject.SetActive(true);
                    var navigation = applyNavigation;
                    navigation.selectOnUp = slider;
                    apply.navigation = navigation;
                    navigation = cancelNavigation;
                    navigation.selectOnUp = slider;
                    cancel.navigation = navigation;
                }

                void FocusSlider()
                {
                    if (slider.isActiveAndEnabled && ReferenceEquals(title.StringReference, popupTitle))
                        slider.StartCoroutine(SelectAfterShow(slider));
                }

                void HideSlider()
                {
                    if (!slider.gameObject.activeSelf)
                        return;
                    slider.gameObject.SetActive(false);
                    apply.navigation = applyNavigation;
                    cancel.navigation = cancelNavigation;
                }
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not display calibration profiles: {ex.Message}");
                if (popup != null && manager != null && manager.DisplayingPopup)
                    manager.CloseMessage(popup);
                else if (slider != null)
                    UnityEngine.Object.Destroy(slider.gameObject);
            }
        }

        // An exception in a show/hide event blocks the game's remaining UI listeners.
        private static UnityAction PopupCallback(Action callback) => () =>
        {
            try { callback(); }
            catch (Exception ex) { Plugin.LogWarning($"Could not refresh calibration popup: {ex.Message}"); }
        };

        private static IEnumerator SelectAfterShow(Slider slider)
        {
            // The native popup selects Cancel immediately after OnVisibleCallback.
            yield return null;
            if (EventSystem.current != null && slider.IsInteractable())
                slider.Select();
        }

        private static IEnumerator AfterClose(DisplaySettingsUIScreen screen, Button button,
            Popup2ButtonContainerUIController dialog, PopupManager manager, GraphicsProfile? choice,
            Action<GraphicsProfile> select)
        {
            // The resolution prompt uses the same prefab. Wait for it to reset its labels.
            float deadline = Time.unscaledTime + dialog.DurationForHide + 1f;
            do { yield return null; }
            while (dialog != null && !dialog.IsHidden && !manager.DisplayingPopup && Time.unscaledTime < deadline);
            try
            {
                if (manager.DisplayingPopup || screen == null || !screen.IsVisible ||
                    button == null || !button.isActiveAndEnabled)
                    yield break;
                if (EventSystem.current != null)
                    button.Select();
                if (choice.HasValue)
                    select(choice.Value);
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Could not start graphics calibration: {ex}");
            }
        }

        private static T Field<T>(object owner, string name) where T : Component
        {
            var value = AccessTools.Field(owner.GetType(), name)?.GetValue(owner) as T;
            return value != null ? value : throw new MissingFieldException(owner.GetType().Name, name);
        }
    }

    // Stay out of the scrollable list and its masks. Follow the top visible row
    // when resizing the window, hiding handheld controls, or changing languages.
    internal sealed class CalibrationButtonPosition : MonoBehaviour
    {
        internal RectTransform Row = null!;
        internal RectTransform Canvas = null!;
        internal RectTransform? Viewport;

        private void LateUpdate()
        {
            if (Row == null || Canvas == null)
                return;
            var rect = (RectTransform)transform;
            var parent = rect.parent;
            Vector3 left = parent.InverseTransformPoint(Row.TransformPoint(Row.rect.min));
            Vector3 right = parent.InverseTransformPoint(Row.TransformPoint(Row.rect.max));
            float height = right.y - left.y;
            float width = right.x - left.x;
            if (height <= 0 || width <= 0)
                return;
            // Scrolling the first row above a mask must not move the button over the title.
            if (Viewport != null)
                right.y = Mathf.Min(right.y, parent.InverseTransformPoint(Viewport.TransformPoint(Viewport.rect.max)).y);
            float edge = parent.InverseTransformPoint(Canvas.TransformPoint(Canvas.rect.max)).x;
            float gap = height * .55f;
            float buttonWidth = Mathf.Min(width * .86f, edge - right.x - gap * 2);
            float x = right.x + gap;
            float y = right.y - height * .5f;
            if (buttonWidth < height * 3)
            {
                // Compact displays can have a single full-width settings column.
                // Use the right end of the header rather than covering a control.
                buttonWidth = width * .46f;
                x = right.x - buttonWidth;
                y = right.y + height;
            }
            var size = new Vector2(buttonWidth, height);
            var position = new Vector3(x + buttonWidth * .5f, y, left.z);
            if (rect.sizeDelta != size)
                rect.sizeDelta = size;
            if (rect.localPosition != position)
                rect.localPosition = position;
        }
    }
}
