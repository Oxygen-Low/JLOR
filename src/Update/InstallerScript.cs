using System.Text;

namespace JLOR.Update
{
    /// <summary>
    /// The running game has the plugin DLL mapped, so it can never overwrite itself.
    /// A detached cmd script waits for the file lock to drop, swaps the DLL, and relaunches.
    /// Only cmd built-ins and ping.exe are used: find.exe/timeout.exe can be shadowed by
    /// MSYS/Git installations on the player's PATH, which silently kills the script.
    /// </summary>
    public static class InstallerScript
    {
        public const string FileName = "apply-update.bat";

        public static string Build(
            string pluginDirectory,
            string stagedFilePath,
            string targetFileName,
            string gameExecutablePath)
        {
            var sb = new StringBuilder();
            void Line(string text) => sb.Append(text).Append("\r\n");

            Line("@echo off");
            Line("chcp 65001 >nul");
            Line("setlocal EnableExtensions");
            Line("set /a tries=0");
            Line("");
            Line(":delete");
            Line("del /f /q \"" + pluginDirectory + "\\JumplightOdysseyRecontinued*.dll\" >nul 2>&1");
            Line("if not exist \"" + pluginDirectory + "\\JumplightOdysseyRecontinued*.dll\" goto copy");
            Line("set /a tries+=1");
            Line("if %tries% GEQ 60 goto launch");
            Line("ping -n 2 127.0.0.1 >nul");
            Line("goto delete");
            Line("");
            Line(":copy");
            Line("set /a tries=0");
            Line("");
            Line(":copy_retry");
            Line("copy /y \"" + stagedFilePath + "\" \"" + pluginDirectory + "\\" + targetFileName + "\" >nul");
            Line("if not errorlevel 1 goto launch");
            Line("set /a tries+=1");
            Line("if %tries% GEQ 60 goto launch");
            Line("ping -n 2 127.0.0.1 >nul");
            Line("goto copy_retry");
            Line("");
            Line(":launch");
            Line("del /f /q \"" + stagedFilePath + "\" >nul 2>&1");
            string? gameDirectory = System.IO.Path.GetDirectoryName(gameExecutablePath);
            Line("cd /d \"" + (gameDirectory ?? "") + "\"");
            Line("start \"\" \"" + gameExecutablePath + "\"");
            Line("exit /b 0");

            return sb.ToString();
        }
    }
}
