using System.IO;
using System.Text;

namespace JLOR.Setup
{
    /// <summary>
    /// Detached cmd script that waits briefly for the old game process to exit, then starts
    /// the game again. Only cmd built-ins and ping.exe are used (see InstallerScript).
    /// </summary>
    public static class RelaunchScript
    {
        public const string FileName = "relaunch-jlor.bat";

        public static string Build(string gameExecutablePath)
        {
            string gameDirectory = Path.GetDirectoryName(gameExecutablePath) ?? "";
            var sb = new StringBuilder();
            void Line(string text) => sb.Append(text).Append("\r\n");

            Line("@echo off");
            Line("chcp 65001 >nul");
            Line("ping -n 3 127.0.0.1 >nul");
            Line("cd /d \"" + gameDirectory + "\"");
            Line("start \"\" \"" + gameExecutablePath + "\"");
            Line("exit /b 0");

            return sb.ToString();
        }
    }
}
