using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using JLOR.Update;

namespace JLOR.Setup
{
    /// <summary>
    /// Starts a detached cmd script that waits for this process to exit and then launches the
    /// game again. The game cannot replace its own process cleanly, so it hands that to the script.
    /// </summary>
    public static class GameRelauncher
    {
        public static string RelaunchDirectory => Path.Combine(Path.GetTempPath(), "jlor-relaunch");

        public static bool TryScheduleRelaunch()
        {
            try
            {
                string gameExecutable = UpdateInstaller.ResolveGameExecutable();
                if (string.IsNullOrEmpty(gameExecutable))
                {
                    Plugin.LogError("JLOR relaunch failed: could not find the game executable.");
                    return false;
                }

                string directory = RelaunchDirectory;
                Directory.CreateDirectory(directory);
                string scriptPath = Path.Combine(directory, RelaunchScript.FileName);
                File.WriteAllText(scriptPath, RelaunchScript.Build(gameExecutable), new UTF8Encoding(false));

                var startInfo = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c \"" + scriptPath + "\"",
                    WorkingDirectory = directory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                };

                using (var process = Process.Start(startInfo))
                    return process != null;
            }
            catch (Exception ex)
            {
                Plugin.LogError($"JLOR relaunch script failed to start: {ex}");
                return false;
            }
        }
    }
}
