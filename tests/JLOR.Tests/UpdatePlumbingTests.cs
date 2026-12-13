using System.Collections.Generic;
using System.IO;
using JLOR.Update;
using Xunit;

public class UpdatePlumbingTests
{
    [Fact]
    public void FindsTheGameExecutableNextToTheDataFolder()
    {
        string root = Path.Combine("C:", "Games", "Jumplight Odyssey");
        string dataPath = Path.Combine(root, "jumplight odyssey_Data");
        var candidates = new List<string>
        {
            Path.Combine(root, "crashpad_handler.exe"),
            Path.Combine(root, "UnityCrashHandler64.exe"),
            Path.Combine(root, "jumplight odyssey.exe"),
        };

        string? exe = GamePathResolver.FindGameExecutable(dataPath, candidates);

        Assert.Equal(Path.Combine(root, "jumplight odyssey.exe"), exe);
    }

    [Fact]
    public void ReturnsNullWithoutCandidates()
    {
        Assert.Null(GamePathResolver.FindGameExecutable(null, null));
        Assert.Null(GamePathResolver.FindGameExecutable("", new string[0]));
    }

    [Fact]
    public void DetectsPeFiles()
    {
        string path = Path.GetTempFileName();
        try
        {
            var bytes = new byte[2048];
            bytes[0] = (byte)'M';
            bytes[1] = (byte)'Z';
            File.WriteAllBytes(path, bytes);
            Assert.True(UpdateFiles.LooksLikeManagedAssembly(path));

            File.WriteAllBytes(path, new byte[8]);
            Assert.False(UpdateFiles.LooksLikeManagedAssembly(path));
        }
        finally
        {
            File.Delete(path);
        }

        Assert.False(UpdateFiles.LooksLikeManagedAssembly(null));
        Assert.False(UpdateFiles.LooksLikeManagedAssembly(@"C:\definitely\missing.dll"));
    }

    [Fact]
    public void BuildsAQuotedInstallerScript()
    {
        string pluginDir = @"C:\Games\Jumplight Odyssey\BepInEx\plugins";
        string staged = Path.Combine(pluginDir, ".jlor-update", "JumplightOdysseyRecontinuedv2.dll");
        string exe = @"C:\Games\Jumplight Odyssey\jumplight odyssey.exe";

        string script = InstallerScript.Build(pluginDir, staged, "JumplightOdysseyRecontinuedv2.dll", exe);

        Assert.Contains("chcp 65001", script);
        Assert.Contains("ping -n 2 127.0.0.1", script);
        Assert.DoesNotContain("find ", script);
        Assert.DoesNotContain("timeout", script);
        Assert.Contains("del /f /q \"" + pluginDir + "\\JumplightOdysseyRecontinued*.dll\"", script);
        Assert.Contains("copy /y \"" + staged + "\" \"" + Path.Combine(pluginDir, "JumplightOdysseyRecontinuedv2.dll") + "\"", script);
        Assert.Contains("start \"\" \"" + exe + "\"", script);
        Assert.Contains("\r\n", script);
    }
}
