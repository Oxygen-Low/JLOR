using System;
using System.Diagnostics;
using HarmonyLib;
using JLOR.Patches;
using JLOR.Update;
using LoG.LBY.Game;
using UnityEngine;
using UnityEngine.Profiling;

namespace JLOR.Performance;

internal sealed class PerformanceRunner : MonoBehaviour
{
    private static PerformanceRunner? _instance;
    private static Timing _work, _hauling;
    private long _lastFrame;
    private int _collections;
    private Timing _frames;
    private int _slow;
    private bool _graphics, _monitor;

    internal static void Spawn()
    {
        if (_instance != null) return;
        bool graphics = PerformanceSettings.AdaptiveResolution || PerformanceSettings.ReduceDistantAnimations ||
                        PerformanceSettings.LimitCosmeticParticles;
        if (!graphics && !PerformanceSettings.Monitor) return;
        try
        {
            var host = new GameObject("JLOR Performance");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<PerformanceRunner>();
            _instance._graphics = graphics;
            _instance._monitor = PerformanceSettings.Monitor;
            if (_instance._monitor) _instance._collections = GC.CollectionCount(0);
        }
        catch (Exception ex) { Plugin.LogWarning($"Performance host unavailable: {ex}"); }
    }

    private void Update()
    {
        if (_graphics)
        {
            try { GraphicsPerformancePatches.Tick(); }
            catch (Exception ex)
            {
                GraphicsPerformancePatches.Restore();
                _graphics = false;
                Plugin.LogWarning($"Stopped graphics adjustments after an error: {ex}");
            }
        }
        if (!_monitor) return;
        try { RecordFrame(); }
        catch (Exception ex)
        {
            _monitor = false;
            Plugin.LogWarning($"Stopped performance sampling after an error: {ex}");
        }
    }

    private void OnDestroy()
    {
        if (_graphics) GraphicsPerformancePatches.Restore();
    }

    private void RecordFrame()
    {
        long now = Stopwatch.GetTimestamp();
        long previous = _lastFrame;
        _lastFrame = now;
        if (previous == 0) return;
        double milliseconds = (now - previous) * 1000d / Stopwatch.Frequency;
        _frames.Add(milliseconds);
        if (milliseconds > 50) _slow++;
        if (_frames.Total < 10000) return;

        int collections = GC.CollectionCount(0);
        Plugin.LogInfo($"Performance v{BuildInfo.Version} | {1000 / _frames.Mean:F1} FPS, peak {_frames.Peak:F1} ms, " +
                       $"{_slow} frames >50 ms | managed {GC.GetTotalMemory(false) / 1048576} MiB, " +
                       $"Unity {Profiler.GetTotalAllocatedMemoryLong() / 1048576} MiB, GC {collections - _collections} | " +
                       $"jobs {_work} | hauling {_hauling}");
        _collections = collections;
        _frames = _work = _hauling = default;
        _slow = 0;
    }

    internal static void InstallTimings(Harmony harmony)
    {
        TimeMethod(typeof(WorkManagerSupervisor), "EvaluateWorkManagers", nameof(WorkFinished));
        TimeMethod(typeof(ResourceAllotmentDistributionManager), "CalculateAndAddNewAllotments", nameof(HaulingFinished));
        TimeMethod(typeof(GameSaveManager), nameof(GameSaveManager.RequestSaveGame), nameof(SaveQueued));
        TimeMethod(typeof(GameSaveManager), "PrepareSaveRequest", nameof(SavePrepared));

        void TimeMethod(Type type, string name, string postfix)
        {
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(type, name),
                    prefix: new HarmonyMethod(typeof(PerformanceRunner), nameof(Begin)),
                    postfix: new HarmonyMethod(typeof(PerformanceRunner), postfix));
            }
            catch (Exception ex) { Plugin.LogWarning($"Cannot time {type.Name}.{name}: {ex.Message}"); }
        }
    }

    private static void Begin(out long __state) => __state = Stopwatch.GetTimestamp();
    private static double Elapsed(long start) => (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;
    private static void WorkFinished(long __state) => _work.Add(Elapsed(__state));
    private static void HaulingFinished(long __state) => _hauling.Add(Elapsed(__state));

    private static void SavePrepared(GameSaveReason __1, long __state) =>
        LogSave(__1, "preparation", __state);

    private static void SaveQueued(GameSaveManager.RequestedSaveAction? __result, GameSaveReason __0, long __state)
    {
        // The request returns before disk I/O. Observe its own completion, including queued saves.
        if (__result != null) __result.OnComplete += () => LogSave(__0, "request to completion", __state);
    }

    private static void LogSave(GameSaveReason reason, string stage, long start)
    {
        try { Plugin.LogInfo($"Performance v{BuildInfo.Version} | {reason} save {stage} {Elapsed(start):F1} ms"); }
        catch { /* Diagnostics must never interrupt a save callback. */ }
    }

    private struct Timing
    {
        private int _count;
        public double Total, Peak;
        public double Mean => _count == 0 ? 0 : Total / _count;
        public void Add(double milliseconds)
        {
            _count++;
            Total += milliseconds;
            Peak = Math.Max(Peak, milliseconds);
        }
        public override string ToString() => $"{_count} calls, mean {Mean:F2} ms, peak {Peak:F2} ms";
    }
}
