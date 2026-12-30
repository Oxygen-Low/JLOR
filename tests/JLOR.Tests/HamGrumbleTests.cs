using JLOR.Patches.Fixes;

namespace JLOR.Tests;

public class HamGrumbleTests
{
    [Theory]
    [InlineData("PigGrumble", "Pig_MessTable_LeftSide_Loop", true)]
    [InlineData("PigGrumble", "Pig_MessTable_RightSide_Loop", true)]
    [InlineData("PigGrumble", "Pig_SodaMachine_Loop", true)]
    [InlineData("PigGrunt", "Pig_SodaMachine_Loop", false)]
    [InlineData("PigGrumble", "Pig_HotTub_Loop", false)]
    [InlineData("PigGrumble", null, false)]
    public void OnlyTargetsHamsEatingAndDrinking(string sound, string? timeline, bool expected) =>
        Assert.Equal(expected, HamGrumblePlayback.Matches(sound, timeline));

    [Theory]
    [InlineData(2f, 800, "1,3,5")]
    [InlineData(2f, 1300, "1,3")]
    [InlineData(4f, 800, "1,4")]
    [InlineData(4f, 1300, "1,5")]
    public void MessTableCuesWaitForTheActualSoundLength(float speed, int durationMs, string expectedBites)
    {
        // Both sides of the mess table use these cue times in game milliseconds.
        int[] starts = { 217, 1667, 3167, 4467, 5417 };
        var player = new HamGrumblePlayback();
        var played = new List<int>();
        float end = 0;
        for (int i = 0; i < starts.Length; i++)
        {
            float now = starts[i] / speed;
            if (now >= end) player.End(player.PlayingId);
            var cue = player.BeginCue(speed);
            if (!cue.TryPlay(0.01f, speed)) continue;
            Assert.True(player.TryStart((uint)i + 1));
            played.Add(i + 1);
            end = now + durationMs;
        }
        Assert.Equal(expectedBites, string.Join(",", played));
    }

    [Theory]
    [InlineData(2f)]
    [InlineData(4f)]
    public void SkipsTheEntireOverlappingBiteWithoutReplayingItLater(float speed)
    {
        var player = new HamGrumblePlayback();
        var first = player.BeginCue(speed);
        Assert.False(first.UseOriginal);
        Assert.True(first.TryPlay(0.02f, speed));
        Assert.True(player.TryStart(41));
        Assert.False(first.TryPlay(0.02f, speed));

        var second = player.BeginCue(speed);
        Assert.False(second.TryPlay(0.02f, speed));
        Assert.False(player.TryStart(42));
        Assert.Equal(41u, player.PlayingId);
        player.End(41);
        Assert.False(second.TryPlay(0.02f, speed));
        Assert.False(second.TryPlay(0.02f, 1f));
        Assert.True(player.BeginCue(speed).TryPlay(0.02f, speed));
    }

    [Fact]
    public void ChangingSpeedDuringASipDoesNotRestartTheSound()
    {
        var player = new HamGrumblePlayback();
        var sip = player.BeginCue(1f);
        Assert.True(sip.UseOriginal);
        Assert.False(sip.TakeOver(1f));
        Assert.True(sip.TakeOver(2f));
        Assert.False(sip.TakeOver(2f));
        Assert.False(sip.TryPlay(0.02f, 2f));
        Assert.True(player.TryStart(12));

        var overlappingSip = player.BeginCue(1f);
        Assert.False(overlappingSip.UseOriginal);
        Assert.False(overlappingSip.TryPlay(0.02f, 1f));
        player.End(12);
        Assert.True(player.BeginCue(1f).UseOriginal);
    }

    [Fact]
    public void PauseAndResumeOnlyAffectTheCurrentSoundOnce()
    {
        var player = new HamGrumblePlayback();
        var cue = player.BeginCue(2f);
        Assert.False(cue.TryPlay(0f, 2f));
        Assert.False(cue.TryPlay(0.01f, 0f));
        Assert.True(cue.TryPlay(0.01f, 2f));
        Assert.True(player.TryStart(3));
        Assert.True(player.SetPaused(true));
        Assert.False(player.SetPaused(true));
        Assert.True(player.SetPaused(false));
        Assert.False(player.SetPaused(false));
        Assert.False(cue.TryPlay(0.01f, 2f));
        Assert.Equal(3u, player.PlayingId);
    }

    [Fact]
    public void StaleCompletionAfterCancellationCannotReleaseANewerSound()
    {
        var player = new HamGrumblePlayback();
        Assert.False(player.TryStart(0));
        Assert.False(player.TryStart(uint.MaxValue));
        Assert.True(player.TryStart(7));
        player.SetPaused(true);
        player.End(7);
        Assert.False(player.Paused);
        Assert.False(player.SetPaused(true));
        Assert.True(player.TryStart(8));
        player.End(7);
        Assert.Equal(8u, player.PlayingId);
    }
}
