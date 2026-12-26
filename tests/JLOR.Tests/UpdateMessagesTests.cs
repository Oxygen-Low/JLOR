using JLOR.Update;
using Xunit;

public class UpdateMessagesTests
{
    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    public void CountsDownWithPluralSeconds(int secondsLeft)
    {
        string text = UpdateMessages.PreparingToRestart(5, 4, secondsLeft);

        Assert.Equal($"JLOR updating to v5 from v4 in {secondsLeft} seconds...", text);
    }

    [Fact]
    public void UsesSingularForTheLastSecond()
    {
        Assert.Equal(
            "JLOR updating to v12 from v3 in 1 second...",
            UpdateMessages.PreparingToRestart(12, 3, 1));
    }

    [Fact]
    public void UsesTheRequestedStartupWording()
    {
        Assert.Equal("Getting latest JLOR version.", UpdateMessages.Checking);
        Assert.Equal("Updating JLOR.", UpdateMessages.Downloading);
    }
}
