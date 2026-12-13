using System;
using LoG.LBY.Game;
using UnityEngine;
using UnityEngine.UI;

namespace JLOR.UI
{
    /// <summary>
    /// Custom sub-settings screen for JLOR.
    /// Inherits from SettingsScreenBase so that SettingsUIScreen can observe dirty events
    /// and participate in the game's standard UIScreenCamera navigation stack.
    /// </summary>
    /// <remarks>
    /// Every container lifecycle callback is wrapped in try/catch. Doozy's UIContainer runs
    /// these callbacks inside its IsShowing/IsHiding coroutines; an exception escaping one of
    /// them aborts the coroutine and leaves the container stuck in IsShowing/IsHiding, which in
    /// turn leaves UIScreenStack._isIdle false and disables the whole UI.
    /// </remarks>
    public class JLORSettingsUIScreen : SettingsScreenBase
    {
        public const string ScreenObjectName = "JLOR_SettingsScreen";

        /// <summary>VerticalLayoutGroup inside this screen that used to hold the audio rows.</summary>
        public Transform? ContentParent { get; set; }

        /// <summary>Clone source for the auto-update row (a live settings option button).</summary>
        public GameObject? ButtonTemplate { get; set; }

        /// <summary>Must run before SettingsPatches.CleanSubScreenContent destroys the audio rows.</summary>
        public void CaptureContentRoot(GameObject clonedScreenGo)
        {
            try
            {
                var slider = clonedScreenGo.GetComponentInChildren<SliderUIElement>(true);
                Transform? cursor = slider != null ? slider.transform : null;

                while (cursor != null && cursor != clonedScreenGo.transform)
                {
                    if (cursor.GetComponent<VerticalLayoutGroup>() != null)
                    {
                        ContentParent = cursor;
                        break;
                    }

                    cursor = cursor.parent;
                }

                if (ContentParent == null)
                {
                    var layout = clonedScreenGo.GetComponentInChildren<VerticalLayoutGroup>(true);
                    if (layout != null)
                        ContentParent = layout.transform;
                }

                if (ContentParent == null)
                    Plugin.LogWarning("No JLOR settings content layout found; the auto-update row will be unavailable.");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLORSettingsUIScreen.CaptureContentRoot failed: {ex}");
            }
        }

        public override void Initialize()
        {
            try
            {
                base.Initialize();
                Plugin.LogInfo("JLORSettingsUIScreen.Initialize executed.");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLORSettingsUIScreen.Initialize failed: {ex}");
            }
        }

        public override void Show()
        {
            try
            {
                Plugin.LogInfo("JLORSettingsUIScreen.Show called.");
                base.Show();
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLORSettingsUIScreen.Show failed: {ex}");
            }
        }

        public override void Hide()
        {
            try
            {
                Plugin.LogInfo("JLORSettingsUIScreen.Hide called.");
                base.Hide();
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLORSettingsUIScreen.Hide failed: {ex}");
            }
        }

        protected override void OnShowStart()
        {
            try
            {
                base.OnShowStart();
                Plugin.LogInfo("JLORSettingsUIScreen.OnShowStart called.");
                JLORAutoUpdateRow.Ensure(this);
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLORSettingsUIScreen.OnShowStart failed: {ex}");
            }
        }

        protected override void OnShowEnd()
        {
            try
            {
                base.OnShowEnd();
                Plugin.LogInfo("JLORSettingsUIScreen.OnShowEnd called.");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLORSettingsUIScreen.OnShowEnd failed: {ex}");
            }
        }

        protected override void OnHideStart()
        {
            try
            {
                base.OnHideStart();
                Plugin.LogInfo("JLORSettingsUIScreen.OnHideStart called.");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLORSettingsUIScreen.OnHideStart failed: {ex}");
            }
        }

        protected override void OnHideEnd()
        {
            try
            {
                base.OnHideEnd();
                Plugin.LogInfo("JLORSettingsUIScreen.OnHideEnd called.");
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLORSettingsUIScreen.OnHideEnd failed: {ex}");
            }
        }

        protected override void BackPressed()
        {
            try
            {
                Plugin.LogInfo("JLORSettingsUIScreen: BackPressed called.");
                base.BackPressed();
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLORSettingsUIScreen.BackPressed failed: {ex}");
            }
        }
    }
}
