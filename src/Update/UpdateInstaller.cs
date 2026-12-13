using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;

namespace JLOR.Update
{
    public static class UpdateInstaller
    {
        public static string StagingDirectory => Path.Combine(BepInEx.Paths.PluginPath, ".jlor-update");

        public static bool TryStartInstaller(string stagedFilePath, string targetFileName)
        {
            try
            {
                string pluginDirectory = BepInEx.Paths.PluginPath;
                string gameExecutable = ResolveGameExecutable();
                if (string.IsNullOrEmpty(gameExecutable))
                {
                    Plugin.LogError("JLOR update failed: could not find the game executable.");
                    return false;
                }

                Directory.CreateDirectory(StagingDirectory);
                string scriptPath = Path.Combine(StagingDirectory, InstallerScript.FileName);
                string script = InstallerScript.Build(
                    pluginDirectory,
                    stagedFilePath,
                    targetFileName,
                    gameExecutable);

                File.WriteAllText(scriptPath, script, new UTF8Encoding(false));

                var startInfo = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c \"" + scriptPath + "\"",
                    WorkingDirectory = StagingDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                };

                using (var process = Process.Start(startInfo))
                    return process != null;
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLOR update installer failed to start: {ex}");
                return false;
            }
        }

        private static string ResolveGameExecutable()
        {
            try
            {
                var mainModule = Process.GetCurrentProcess().MainModule;
                if (mainModule != null &&
                    !string.IsNullOrEmpty(mainModule.FileName) &&
                    File.Exists(mainModule.FileName))
                {
                    return mainModule.FileName;
                }
            }
            catch
            {
                // fall through to the directory scan
            }

            try
            {
                string? root = Directory.GetParent(Application.dataPath)?.FullName;
                if (root == null)
                    return "";

                string? exe = GamePathResolver.FindGameExecutable(
                    Application.dataPath,
                    Directory.GetFiles(root, "*.exe"));

                return exe ?? "";
            }
            catch (Exception ex)
            {
                Plugin.LogWarning($"Could not scan for the game executable: {ex.Message}");
                return "";
            }
        }
    }
}
