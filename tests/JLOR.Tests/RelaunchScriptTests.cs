using JLOR.Setup;
using Xunit;

public class RelaunchScriptTests
{
    [Fact]
    public void BuildsAQuotedRelaunchScript()
    {
        string exe = @"C:\Games\Jumplight Odyssey\jumplight odyssey.exe";
        string script = RelaunchScript.Build(exe);

        Assert.Contains("chcp 65001", script);
        Assert.Contains("ping -n 3 127.0.0.1", script);
        Assert.Contains("cd /d \"C:\\Games\\Jumplight Odyssey\"", script);
        Assert.Contains("start \"\" \"" + exe + "\"", script);
        Assert.Contains("\r\n", script);
        Assert.DoesNotContain("find ", script);
        Assert.DoesNotContain("timeout", script);
    }

    [Fact]
    public void PromptTextNamesTheSettingAndBothChoices()
    {
        Assert.Contains("HideManagerGameObject", SetupMessages.PromptTitle + SetupMessages.PromptBody);
        Assert.Equal("Enable and relaunch", SetupMessages.EnableAndRelaunch);
        Assert.Equal("Ignore", SetupMessages.Ignore);
        Assert.Contains("in 1 second...", SetupMessages.Restarting(1));
        Assert.Contains("in 2 seconds...", SetupMessages.Restarting(2));
    }
}
