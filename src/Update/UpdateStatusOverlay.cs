using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLOR.Update
{
    /// <summary>
    /// Minimal always-on-top text for startup messages. Deliberately no GraphicRaycaster and
    /// raycastTarget = false so it can never eat clicks while the game boots.
    /// </summary>
    public static class UpdateStatusOverlay
    {
        private static GameObject? _root;
        private static TextMeshProUGUI? _label;

        public static void Show(string message)
        {
            try
            {
                EnsureCreated();
                if (_root == null || _label == null)
                    return;

                _label.text = message;
                _root.SetActive(true);
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Update status overlay failed to show: {ex.Message}");
            }
        }

        public static void Hide()
        {
            try
            {
                if (_root != null)
                    _root.SetActive(false);
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Update status overlay failed to hide: {ex.Message}");
            }
        }

        private static void EnsureCreated()
        {
            if (_root != null)
                return;

            _root = new GameObject("JLOR_UpdateStatus", typeof(Canvas), typeof(CanvasScaler));
            UnityEngine.Object.DontDestroyOnLoad(_root);

            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;

            var scaler = _root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(_root.transform, false);
            textGo.layer = 5; // Unity "UI" layer

            var rect = textGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 64f);
            rect.sizeDelta = new Vector2(1400f, 48f);

            _label = textGo.GetComponent<TextMeshProUGUI>();
            _label.font = FindFont();
            _label.fontSize = 24f;
            _label.alignment = TextAlignmentOptions.Center;
            _label.color = Color.white;
            _label.raycastTarget = false;
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _label.text = "Getting latest JLOR version.";
        }

        private static TMP_FontAsset? FindFont()
        {
            if (TMP_Settings.defaultFontAsset != null)
                return TMP_Settings.defaultFontAsset;

            var fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            if (fonts != null)
            {
                foreach (var font in fonts)
                {
                    if (font != null)
                        return font;
                }
            }

            return null;
        }
    }
}
