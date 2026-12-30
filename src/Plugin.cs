using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using JLOR.Patches;
using JLOR.Performance;
using JLOR.UI;
using JLOR.Update;
using LoG.LBY.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JLOR
{
    [BepInPlugin(PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_NAME, PluginInfo.PLUGIN_VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PLUGIN_GUID = "com.jlor.jumplightodysseyrecontinued";
        public const string PLUGIN_NAME = "Jumplight Odyssey Recontinued";
        // BepInEx metadata string only. The authoritative build number comes from version.txt
        // (see JLOR.Update.BuildInfo). Do not keep this in sync by hand.
        public const string PLUGIN_VERSION = "0.1.0";

        public static Plugin Instance { get; private set; } = null!;
        public static new ManualLogSource Logger { get; private set; } = null!;

        // Static so the patches outlive this MonoBehaviour.
        // Jumplight Odyssey destroys the BepInEx manager GameObject during startup,
        // which destroys this plugin instance shortly after Awake.
        private static Harmony? _harmony;

        public static void LogInfo(string message)
        {
            Logger?.LogInfo(message);
            Debug.Log($"[JLOR] {message}");
        }

        public static void LogWarning(string message)
        {
            Logger?.LogWarning(message);
            Debug.LogWarning($"[JLOR] {message}");
        }

        public static void LogError(string message)
        {
            Logger?.LogError(message);
            Debug.LogError($"[JLOR] {message}");
        }

        private void Awake()
        {
            Instance = this;
            Logger = base.Logger;

            string banner = $"=== {PLUGIN_NAME} (build {BuildInfo.Version}) Initializing ===";
            LogInfo(banner);

            try { PerformanceSettings.Initialize(Config); }
            catch (Exception ex) { LogWarning($"Could not read all performance options. Using remaining defaults. {ex.Message}"); }

            try
            {
                _harmony = new Harmony(PLUGIN_GUID);
                PatchManager.ApplyPatches(_harmony);
                LogInfo("All Harmony patches registered successfully.");
            }
            catch (Exception ex)
            {
                LogError($"Error in Harmony PatchManager: {ex}");
            }

            // Static handlers: these keep firing even after the game destroys this MonoBehaviour.
            SceneManager.sceneLoaded += OnSceneLoaded;

            LogInfo("SceneManager.sceneLoaded registered.");

            // Must be initialised before UpdateRunner.Start() runs on the next frame.
            UpdateSettings.Initialize(Config);
            LogInfo($"Auto-update is {(UpdateSettings.Enabled ? "enabled" : "disabled")} (config: Updates/AutoUpdate).");
            UpdateRunner.Spawn();
            PerformanceRunner.Spawn();
            JLOR.Setup.BepInExSetupPrompt.Initialize();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            PerformanceRunner.Spawn();
            LogInfo($"SceneLoaded: '{scene.name}' (mode: {mode})");
            if (!string.IsNullOrEmpty(scene.name) && scene.name.IndexOf("MainMenu", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                PatchManager.ScanMainMenu();
            }
        }

        private void OnDestroy()
        {
            // Do NOT unpatch here. The game destroys the BepInEx manager GameObject early in startup;
            // unpatching at that point silently removed every fix before the main menu even loaded.
            LogWarning("Plugin MonoBehaviour destroyed by the game. Harmony patches and static hooks remain active.");
        }
    }

    public static class PluginInfo
    {
        public const string PLUGIN_GUID = "com.jlor.jumplightodysseyrecontinued";
        public const string PLUGIN_NAME = "Jumplight Odyssey Recontinued";
        public const string PLUGIN_VERSION = "0.1.0";
    }
}
