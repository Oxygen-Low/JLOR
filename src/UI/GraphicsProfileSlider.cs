using JLOR.Calibration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLOR.UI
{
    internal static class GraphicsProfileSlider
    {
        private static readonly Color Mint = new Color32(136, 251, 225, 255);
        private static readonly Color Muted = new Color32(173, 201, 211, 255);

        internal static Slider Create(TMP_Text message, Selectable apply)
        {
            // The native popup's vertical layout gives spare height to its description.
            // Insert our row between that description and the existing action buttons.
            var description = message.transform.parent;
            var root = new GameObject("JLOR_GraphicsProfile", typeof(RectTransform));
            root.SetActive(false);
            try
            {
                root.layer = message.gameObject.layer;
                root.transform.SetParent(description.parent, false);
                root.transform.SetSiblingIndex(description.GetSiblingIndex() + 1);
                var layout = root.AddComponent<LayoutElement>();
                layout.minHeight = 120f;
                layout.preferredHeight = 160f;
                // Clicks on a label and drags anywhere along the row use the same slider.
                root.AddComponent<Image>().color = Color.clear;
                var slider = root.AddComponent<Slider>();
                slider.wholeNumbers = true;
                slider.minValue = (int)GraphicsProfile.Performance;
                slider.maxValue = (int)GraphicsProfile.Quality;
                slider.value = (int)GraphicsProfile.Balanced;
                slider.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = apply };

                // Center the three stops in equal columns so the outer labels fit.
                var track = ImageAt(root.transform, "Track", new Vector2(1f / 6f, .72f),
                    new Vector2(5f / 6f, .72f), new Vector2(0, 6), new Color32(136, 251, 225, 125));
                var labels = new TMP_Text[3];
                for (int i = 0; i < labels.Length; i++)
                {
                    var point = new Vector2(i * .5f, .5f);
                    var stop = ImageAt(track.transform, "Stop", point, point, new Vector2(22, 22), Mint);
                    stop.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                    var label = new GameObject(((GraphicsProfile)i).ToString(), typeof(RectTransform),
                        typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                    label.gameObject.layer = root.layer;
                    label.transform.SetParent(root.transform, false);
                    label.rectTransform.anchorMin = new Vector2(i / 3f, 0);
                    label.rectTransform.anchorMax = new Vector2((i + 1) / 3f, .4f);
                    label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                    label.font = message.font;
                    label.fontSharedMaterial = message.fontSharedMaterial;
                    label.fontStyle = FontStyles.UpperCase;
                    label.alignment = TextAlignmentOptions.Center;
                    label.enableAutoSizing = true;
                    label.fontSizeMax = message.fontSize;
                    label.fontSizeMin = message.fontSize * .55f;
                    label.raycastTarget = false;
                    label.text = label.gameObject.name;
                    labels[i] = label;
                }

                // Keep the handle itself axis-aligned for Unity's pointer drag offsets.
                var handle = ImageAt(track.transform, "Handle", Vector2.zero, Vector2.one,
                    new Vector2(48, 42), Color.clear);
                var center = new Vector2(.5f, .5f);
                var thumb = ImageAt(handle.transform, "Thumb", center, center, new Vector2(46, 46), Color.white);
                thumb.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                ImageAt(thumb.transform, "Inset", center, center, new Vector2(26, 26), new Color32(43, 40, 76, 255));
                slider.handleRect = handle.rectTransform;
                slider.targetGraphic = thumb;
                var colors = ColorBlock.defaultColorBlock;
                colors.normalColor = Mint;
                colors.highlightedColor = colors.selectedColor = Color.white;
                colors.pressedColor = new Color32(88, 222, 198, 255);
                slider.colors = colors;
                slider.onValueChanged.AddListener(UpdateLabels);
                UpdateLabels(slider.value);
                return slider;

                void UpdateLabels(float value)
                {
                    for (int i = 0; i < labels.Length; i++)
                    {
                        labels[i].color = i == (int)value ? Mint : Muted;
                        labels[i].fontStyle = i == (int)value ? FontStyles.UpperCase | FontStyles.Bold : FontStyles.UpperCase;
                    }
                }
            }
            catch
            {
                Object.Destroy(root);
                throw;
            }
        }

        private static Image ImageAt(Transform parent, string name, Vector2 min, Vector2 max, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.gameObject.layer = parent.gameObject.layer;
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = min;
            image.rectTransform.anchorMax = max;
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = Vector2.zero;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
