using System.Text;

namespace JLOR.Update
{
    /// <summary>
    /// The running game has the plugin DLL mapped, so it can never overwrite itself.
    /// A detached cmd script waits for the game process to exit, swaps the DLL, and relaunches.
    /// </summary>
    public static class InstallerScript
    {
        public const string FileName = "apply-update.bat";

        public static string Build(
            string pluginDirectory,
            string stagedFilePath,
            string targetFileName,
            string gameExecutablePath,
            int gameProcessId)
        {
            var sb = new StringBuilder();
            void Line(string text) => sb.Append(text).Append("\r\n");

            Line("@echo off");
            Line("chcp 65001 >nul");
            Line("setlocal EnableExtensions");
            Line("set /a tries=0");
            Line("");
            Line(":wait");
            Line("tasklist /FI \"PID eq " + gameProcessId + "\" /NH 2>nul | find /I \"jumplight\" >nul");
            Line("if not errorlevel 1 (");
            Line("  timeout /t 1 /nobreak >nul");
            Line("  goto wait");
            Line(")");
            Line("");
            Line(":delete");
            Line("del /f /q \"" + pluginDirectory + "\\JumplightOdysseyRecontinued*.dll\" >nul 2>&1");
            Line("if not exist \"" + pluginDirectory + "\\JumplightOdysseyRecontinued*.dll\" goto copy");
            Line("set /a tries+=1");
            Line("if %tries% GEQ 60 goto launch");
            Line("timeout /t 1 /nobreak >nul");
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
            Line("timeout /t 1 /nobreak >nul");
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
