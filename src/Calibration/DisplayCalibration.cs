using System;
using System.Collections.Generic;
using HarmonyLib;
using LoG;
using LoG.LBY.Game;
using UnityEngine;

namespace JLOR.Calibration
{
    // One settings session, including repeat calibrations before Save or Revert.
    internal sealed class DisplayCalibration
    {
        private readonly DisplaySettingsUIScreen _screen;
        private readonly DropdownUIElement _resolution;
        private GraphicsQualitySettings? _pending;
        private LiveSettings? _original;

        private sealed class LiveSettings
        {
            internal readonly int Width = Screen.width;
            internal readonly int Height = Screen.height;
            internal readonly FullScreenMode Mode = Screen.fullScreenMode;
            internal readonly int Fps = Application.targetFrameRate;
            internal readonly int Sync = QualitySettings.vSyncCount;
            internal readonly int Refresh;

            internal LiveSettings(int refresh) => Refresh = refresh;

            internal void RestoreSize() => Screen.SetResolution(Width, Height, Mode, Refresh);
        }

        internal DisplayCalibration(DisplaySettingsUIScreen screen)
        {
            _screen = screen;
            _resolution = Get<DropdownUIElement>(screen, "_resolutionElement");
        }

        internal bool HasChanges => _pending != null;

        internal void Reopen()
        {
            if (_pending != null)
                ShowQuality(_screen, _pending);
        }

        // The native Revert reloads saved settings. Restore live values first so
        // that cancellation also works on the first run without a saved profile.
        internal void Revert()
        {
            if (_original == null)
                return;
            Application.targetFrameRate = _original.Fps;
            QualitySettings.vSyncCount = _original.Sync;
            if (_original.Width != Screen.width || _original.Height != Screen.height || _original.Mode != Screen.fullScreenMode)
                _original.RestoreSize();
        }

        internal void Start(GraphicsProfile profile)
        {
            try
            {
                bool known = DesktopMonitor.TryGet(out int width, out int height, out int hz);
                var before = new LiveSettings(hz);
                if (known && (width != before.Width || height != before.Height) && CanResize(width, height, out int index))
                    PreviewResolution(profile, before, width, height, index);
                else
                    ApplyProfile(profile, before);
            }
            catch (Exception ex)
            {
                Plugin.LogError($"Could not calibrate graphics: {ex}");
            }
        }

        private void PreviewResolution(GraphicsProfile profile, LiveSettings before, int width, int height, int index)
        {
            int originalIndex = _resolution.CurrentIndex;
            var popups = LBYAppManager.Instance.LBYUIManager.GameplayPopupManager;
            bool keep = false;
            // Timeout and Escape can close this popup without calling its Cancel action.
            var popup = popups.NewMessage2Button(LocalizationKeys.Settings.Display.ResolutionChange,
                LocalizationKeys.Settings.Generic.DoYouWantToKeepChangesTimed,
                okAction: () => keep = true, duration: _screen._applyChangesDuration);
            popup.OnCloseAction += () =>
            {
                try
                {
                    if (keep && _screen != null && _screen.isActiveAndEnabled &&
                        Screen.width == width && Screen.height == height && Screen.fullScreenMode == before.Mode)
                    {
                        _resolution.SelectIndex(index);
                        ApplyProfile(profile, before);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Plugin.LogError($"Could not apply graphics after changing resolution: {ex}");
                }

                try
                {
                    before.RestoreSize();
                    if (_resolution != null)
                        _resolution.SelectIndex(originalIndex);
                }
                catch (Exception ex)
                {
                    Plugin.LogError($"Could not restore the previous resolution: {ex}");
                }
            };
            Screen.SetResolution(width, height, before.Mode, before.Refresh);
        }

        private bool CanResize(int width, int height, out int index)
        {
            index = -1;
            if (!_resolution.gameObject.activeInHierarchy)
                return false;

            // A desktop-sized window can put the title bar or controls offscreen.
            if (Screen.fullScreenMode == FullScreenMode.Windowed)
            {
                var area = Screen.mainWindowDisplayInfo.workArea;
                if (width >= area.width || height >= area.height)
                    return false;
            }

            var resolutions = Get<List<Resolution>>(_screen, "_resolutions");
            index = resolutions.FindIndex(r => r.width == width && r.height == height);
            return index >= 0 && Array.Exists(Screen.resolutions, r => r.width == width && r.height == height);
        }

        private void ApplyProfile(GraphicsProfile profile, LiveSettings before)
        {
            var hardware = new GraphicsHardware(SystemInfo.graphicsDeviceName, SystemInfo.graphicsDeviceVendor,
                SystemInfo.graphicsMemorySize, SystemInfo.graphicsShaderLevel, SystemInfo.systemMemorySize,
                SystemInfo.processorCount, SystemInfo.processorFrequency);
            DesktopMonitor.TryGet(out _, out _, out int hz);
            int maximum = Get<int>(_screen, "_unlimitedRefreshRateValue") - 1;
            var result = GraphicsCalibration.Calculate(profile, hardware, Screen.width, Screen.height, hz, maximum);
            var previous = Get<GraphicsQualitySettings>(_screen, "_tempQualitySettings");
            var quality = new GraphicsQualitySettings(previous)
            {
                ShadowQuality = (GraphicsShadowQuality)result.Shadows,
                ReflectionQuality = (GraphicsReflectionsQuality)result.Reflections,
                AmbientOcclusionQuality = (GraphicsAmbientOcclusionQuality)result.AmbientOcclusion,
                AntiAliasingQuality = (GraphicsAntiAliasingQuality)result.AntiAliasing,
                BloomQuality = (GraphicsBloomQuality)result.Bloom,
                RenderScale = result.RenderScale,
                FSREnabled = result.UseFsr
            };

            try
            {
                ShowQuality(_screen, quality);
                if (result.FpsLimit is int limit && result.VSync is bool sync)
                    SetFrameRate(limit, sync ? 1 : 0);
                _screen.SettingDirtied?.Invoke();
                _original ??= before;
                _pending = quality;
            }
            catch
            {
                SetFrameRate(before.Fps, before.Sync);
                ShowQuality(_screen, previous);
                throw;
            }
            Plugin.LogInfo($"Graphics calibration: {profile}, {Screen.width}x{Screen.height} at {hz} Hz, " +
                $"scale {quality.RenderScale:0.0}, FSR {quality.FSREnabled}, FPS limit {Application.targetFrameRate}, " +
                $"VSync {QualitySettings.vSyncCount}. Awaiting settings confirmation.");
        }

        private void SetFrameRate(int fps, int sync)
        {
            Application.targetFrameRate = fps;
            QualitySettings.vSyncCount = sync;
            Get<CycleUIElement>(_screen, "_vSyncCountElement").CycleToOption(sync == 0 ? 0 : 1);
            var limit = Get<SliderUIElement>(_screen, "_targetFramerateElement");
            limit.SetValue(fps == -1 ? Get<int>(_screen, "_unlimitedRefreshRateValue") : fps);
            if (fps == -1)
                limit.Slider.SetCustomLocalization(LocalizationKeys.Settings.Display.UnlimitedFramerate);
            else
                limit.Slider.RestoreDefaultNumberString();
        }

        private static void ShowQuality(DisplaySettingsUIScreen screen, GraphicsQualitySettings quality)
        {
            // Display builds these lists in enum order. Bloom and MSAA skip levels,
            // so the raw enum value isn't necessarily the corresponding option index.
            void SetOption<T>(string field, T value) where T : struct, Enum
            {
                int index = Array.IndexOf(Enum.GetValues(typeof(T)), value);
                if (index < 0)
                    throw new ArgumentException($"Invalid {field} value: {value}");
                Get<CycleUIElement>(screen, field).CycleToOption(index);
            }

            SetOption("_ambientOcclusionQualityElement", quality.AmbientOcclusionQuality);
            SetOption("_bloomQualityElement", quality.BloomQuality);
            SetOption("_shadowQualityElement", quality.ShadowQuality);
            SetOption("_reflectionsQualityElement", quality.ReflectionQuality);
            SetOption("_antiAliasingQualityElement", quality.AntiAliasingQuality);
            SetOption("_chromaticAberrationQualityElement", quality.ChromaticAberrationQuality);
            Get<CycleUIElement>(screen, "_filmGrainModeElement").CycleToOption(quality.FilmGrainEnabled ? 1 : 0);
            Get<CycleUIElement>(screen, "_upscalingMethodElement").CycleToOption(quality.FSREnabled ? 1 : 0);
            var scale = Get<SliderUIElement>(screen, "_resolutionScaleElement");
            scale.SetValue(quality.RenderScale);
            scale.Slider.RestoreDefaultNumberString();
            AccessTools.Field(typeof(DisplaySettingsUIScreen), "_tempQualitySettings").SetValue(screen, quality);
        }

        private static T Get<T>(DisplaySettingsUIScreen screen, string field)
        {
            if (AccessTools.Field(typeof(DisplaySettingsUIScreen), field)?.GetValue(screen) is T value)
                return value;
            throw new MissingFieldException(nameof(DisplaySettingsUIScreen), field);
        }
    }
}
