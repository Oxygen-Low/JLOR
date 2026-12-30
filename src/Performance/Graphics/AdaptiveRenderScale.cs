using System;
using System.Reflection;
using HarmonyLib;
using JLOR.Performance;
using UnityEngine;
using UnityEngine.Rendering;

namespace JLOR.Patches;

// The game saves CurrentGraphicsQualitySettings. Leave that object, FSR,
// display resolution and frame caps untouched. Only alter the runtime URP scale.
internal static class AdaptiveRenderScale
{
    private static readonly FrameTiming[] Timings = new FrameTiming[1];
    private static RenderPipelineAsset? _asset;
    private static PropertyInfo? _scale;
    private static RenderScalePolicy? _policy;
    private static float _applied;
    private static float _elapsed, _gpuTime;
    private static int _frames, _gpuFrames, _missingGpuSamples;
    private static ulong _lastTiming;
    private static bool _failed, _noGpu;

    internal static void Tick(bool gameplay)
    {
        if (_failed) return;
        try
        {
            if (!gameplay)
            {
                if (_policy != null || _frames != 0) Restore();
                return;
            }

            float seconds = Time.unscaledDeltaTime;
            // Don't respond to loading stalls, saves or loss of focus.
            if (seconds <= 0 || seconds >= 0.25f) return;
            _elapsed += seconds;
            _frames++;
            if (!_noGpu) SampleGpu();
            if (_elapsed < 1.5f || _frames < 12) return;

            float frameMs = _elapsed * 1000f / _frames;
            float gpuMs = _gpuFrames >= 4 ? _gpuTime / _gpuFrames : 0f;
            ResetWindow();
            var asset = GraphicsSettings.currentRenderPipeline;
            if (asset == null || asset.GetType().Name != "UniversalCustomRenderPipelineAsset")
            {
                Restore();
                return;
            }
            if (_asset != asset || _policy == null)
            {
                Restore();
                _scale = AccessTools.Property(asset.GetType(), "renderScale");
                if (_scale == null || !_scale.CanRead || !_scale.CanWrite || _scale.PropertyType != typeof(float))
                    throw new MissingMemberException(asset.GetType().Name, "renderScale");
                _asset = asset;
                _applied = Read();
                _policy = new RenderScalePolicy(_applied);
            }
            else if (!Mathf.Approximately(Read(), _applied))
            {
                // A display option or another mod took ownership. Never write
                // our old value back over the new one.
                Forget();
                return;
            }
            float desired = _policy.Observe(frameMs, gpuMs, Time.unscaledTime, Screen.currentResolution.refreshRate,
                QualitySettings.vSyncCount, Application.targetFrameRate);
            if (!Mathf.Approximately(desired, _applied)) Apply(desired);
        }
        catch (Exception ex)
        {
            _failed = true;
            Restore();
            Plugin.LogWarning($"Stopped adaptive resolution: {ex.Message}");
        }
    }

    private static void SampleGpu()
    {
        try
        {
            // A player built without timing statistics may always return zero.
            if (++_missingGpuSamples > 90)
            {
                _noGpu = true;
                return;
            }
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, Timings) == 0) return;
            var timing = Timings[0];
            if (timing.cpuTimeFrameComplete == _lastTiming) return;
            _lastTiming = timing.cpuTimeFrameComplete;
            if (timing.gpuFrameTime > 0 && timing.gpuFrameTime < 250)
            {
                _missingGpuSamples = 0;
                _gpuTime += (float)timing.gpuFrameTime;
                _gpuFrames++;
            }
        }
        catch { _noGpu = true; } // Some Unity players do not expose GPU timers.
    }

    private static float Read() => (float)_scale!.GetValue(_asset);

    private static void Apply(float value)
    {
        _scale!.SetValue(_asset, value);
        _applied = value;
        if (PerformanceSettings.Monitor)
            Plugin.LogInfo($"Runtime render scale {_applied:F2} (Display {_policy!.Maximum:F2}).");
    }

    private static void ResetWindow()
    {
        _elapsed = _gpuTime = 0f;
        _frames = _gpuFrames = 0;
    }

    internal static void Restore()
    {
        try
        {
            if (_asset != null && _policy != null && !Mathf.Approximately(_applied, _policy.Maximum) &&
                Mathf.Approximately(Read(), _applied))
                Apply(_policy.Maximum);
        }
        catch (Exception ex) { Plugin.LogWarning($"Could not restore render scale: {ex.Message}"); }
        finally { Forget(); }
    }

    private static void Forget()
    {
        _asset = null;
        _policy = null;
        ResetWindow();
    }
}
