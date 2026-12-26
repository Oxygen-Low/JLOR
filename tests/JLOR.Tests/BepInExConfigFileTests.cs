using System.IO;
using JLOR.Setup;
using Xunit;

public class BepInExConfigFileTests
{
    private const string SampleConfig =
        "[Caching]\r\n" +
        "EnableAssemblyCache = true\r\n" +
        "\r\n" +
        "[Chainloader]\r\n" +
        "\r\n" +
        "## If enabled, hides BepInEx Manager GameObject from Unity.\r\n" +
        "HideManagerGameObject = false\r\n" +
        "\r\n" +
        "[Logging]\r\n" +
        "UnityLogListening = true\r\n";

    [Fact]
    public void MissingFileIsNotEnabled()
    {
        Assert.False(BepInExConfigFile.IsHideManagerGameObjectEnabled(null));
        Assert.False(BepInExConfigFile.IsHideManagerGameObjectEnabled(""));
        Assert.False(BepInExConfigFile.IsHideManagerGameObjectEnabled(Path.Combine(Path.GetTempPath(), "does-not-exist-jlor", "BepInEx.cfg")));
    }

    [Fact]
    public void ReadsValueFromChainloaderSection()
    {
        Assert.False(BepInExConfigFile.IsEnabledInText(SampleConfig));
        Assert.True(BepInExConfigFile.IsEnabledInText(SampleConfig.Replace("HideManagerGameObject = false", "HideManagerGameObject = true")));
        Assert.True(BepInExConfigFile.IsEnabledInText(SampleConfig.Replace("HideManagerGameObject = false", "hidemanagergameobject=true")));
    }

    [Fact]
    public void IgnoresCommentedEntriesAndOtherSections()
    {
        string commented = "[Chainloader]\r\n# HideManagerGameObject = true\r\nHideManagerGameObject = false\r\n";
        Assert.False(BepInExConfigFile.IsEnabledInText(commented));

        string wrongSection = "[Other]\r\nHideManagerGameObject = true\r\n[Chainloader]\r\nHideManagerGameObject = false\r\n";
        Assert.False(BepInExConfigFile.IsEnabledInText(wrongSection));

        string missingKey = "[Chainloader]\r\n";
        Assert.False(BepInExConfigFile.IsEnabledInText(missingKey));
    }

    [Fact]
    public void EnablesExistingEntryAndKeepsTheRestOfTheFile()
    {
        string updated = BepInExConfigFile.EnableInText(SampleConfig);

        Assert.True(BepInExConfigFile.IsEnabledInText(updated));
        Assert.Contains("HideManagerGameObject = true\r\n", updated);
        Assert.Contains("## If enabled, hides BepInEx Manager GameObject from Unity.\r\n", updated);
        Assert.Contains("EnableAssemblyCache = true\r\n", updated);
        Assert.Contains("UnityLogListening = true\r\n", updated);
        Assert.DoesNotContain("\n", updated.Replace("\r\n", ""));
    }

    [Fact]
    public void InsertsEntryIntoExistingSection()
    {
        string config = "[Chainloader]\r\n\r\n[Logging]\r\nUnityLogListening = true\r\n";
        string updated = BepInExConfigFile.EnableInText(config);

        Assert.True(BepInExConfigFile.IsEnabledInText(updated));
        Assert.Contains("HideManagerGameObject = true\r\n\r\n[Logging]", updated);
    }

    [Fact]
    public void AppendsSectionWhenMissing()
    {
        string config = "[Caching]\nEnableAssemblyCache = true\n";
        string updated = BepInExConfigFile.EnableInText(config);

        Assert.True(BepInExConfigFile.IsEnabledInText(updated));
        Assert.Contains("[Caching]\nEnableAssemblyCache = true\n\n[Chainloader]\nHideManagerGameObject = true\n", updated);
        Assert.DoesNotContain("\r\n", updated);
    }

    [Fact]
    public void TryEnableWritesTheFile()
    {
        string path = Path.Combine(Path.GetTempPath(), "jlor-config-test-" + System.Guid.NewGuid().ToString("N") + ".cfg");
        try
        {
            File.WriteAllText(path, SampleConfig);
            Assert.True(BepInExConfigFile.TryEnableHideManagerGameObject(path, out string error));
            Assert.Equal("", error);
            Assert.True(BepInExConfigFile.IsHideManagerGameObjectEnabled(path));

            // Already enabled is a no-op that still reports success.
            Assert.True(BepInExConfigFile.TryEnableHideManagerGameObject(path, out _));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryEnableReportsMissingFile()
    {
        Assert.False(BepInExConfigFile.TryEnableHideManagerGameObject("", out string error));
        Assert.NotEqual("", error);

        string missing = Path.Combine(Path.GetTempPath(), "missing-jlor-" + System.Guid.NewGuid().ToString("N") + ".cfg");
        Assert.False(BepInExConfigFile.TryEnableHideManagerGameObject(missing, out error));
        Assert.NotEqual("", error);
    }
}
