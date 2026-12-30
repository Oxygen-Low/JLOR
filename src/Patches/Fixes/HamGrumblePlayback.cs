namespace JLOR.Patches.Fixes;

// One timeline has several independent clips. Only the actual end of a sound
// makes room for the next one, even if the clock changes in the meantime.
internal sealed class HamGrumblePlayback
{
    public static bool Matches(string? sound, string? timeline) =>
        sound == "PigGrumble" && timeline is "Pig_MessTable_LeftSide_Loop"
            or "Pig_MessTable_RightSide_Loop" or "Pig_SodaMachine_Loop";

    public uint PlayingId { get; private set; }
    public bool Paused { get; private set; }

    public HamGrumbleCue BeginCue(float timeScale) => new(timeScale, PlayingId != 0);

    public bool TryStart(uint id)
    {
        if (PlayingId != 0 || id == 0 || id == uint.MaxValue) return false;
        PlayingId = id;
        return true;
    }

    public void End(uint id)
    {
        if (id != PlayingId) return;
        PlayingId = 0;
        Paused = false;
    }

    public bool SetPaused(bool paused)
    {
        if (PlayingId == 0 || Paused == paused) return false;
        Paused = paused;
        return true;
    }
}

// Decide once per bite. A skipped cue must not start halfway through when
// the previous sound finishes or the player returns to normal speed.
internal struct HamGrumbleCue
{
    private enum Mode { Original, Pending, Silent }
    private Mode _mode;

    internal HamGrumbleCue(float timeScale, bool busy) =>
        _mode = busy ? Mode.Silent : timeScale > 1f ? Mode.Pending : Mode.Original;

    public bool UseOriginal => _mode == Mode.Original;

    public bool TakeOver(float timeScale)
    {
        if (!UseOriginal || timeScale <= 1f) return false;
        _mode = Mode.Silent;
        return true;
    }

    public bool TryPlay(float deltaTime, float timeScale)
    {
        if (_mode != Mode.Pending || deltaTime <= 0f || timeScale <= 0f) return false;
        _mode = Mode.Silent;
        return true;
    }
}
