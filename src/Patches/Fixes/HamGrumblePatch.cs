using HarmonyLib;
using UnityEngine;
using UnityEngine.Playables;

namespace JLOR.Patches.Fixes;

[HarmonyPatch(typeof(AkTimelineEventPlayable), nameof(AkTimelineEventPlayable.CreatePlayable))]
internal static class HamGrumblePatch
{
    private static void Postfix(AkTimelineEventPlayable __instance, PlayableGraph graph, GameObject owner,
        ref Playable __result)
    {
        if (!__result.IsValid()) return;
        var director = graph.GetResolver() as PlayableDirector ?? owner?.GetComponent<PlayableDirector>();
        if (director == null || !HamGrumblePlayback.Matches(__instance.akEvent?.Name, director.playableAsset?.name) ||
            __result.GetPlayableType() != typeof(AkTimelineEventPlayableBehavior))
            return;

        var player = director.GetComponent<HamGrumblePlayer>() ?? director.gameObject.AddComponent<HamGrumblePlayer>();
        player.Director = director;

        // The track hasn't connected the clip yet. Keep its configured Wwise
        // behaviour for normal speed and give only these clips a new graph node.
        var clip = ScriptPlayable<HamGrumbleClip>.Create(graph);
        var behaviour = clip.GetBehaviour();
        behaviour.Original = ((ScriptPlayable<AkTimelineEventPlayableBehavior>)__result).GetBehaviour();
        behaviour.Player = player;
        graph.DestroyPlayable(__result);
        __result = clip;
    }
}

internal sealed class HamGrumbleClip : PlayableBehaviour
{
    internal AkTimelineEventPlayableBehavior Original = null!;
    internal HamGrumblePlayer Player = null!;
    private HamGrumbleCue _cue;
    private uint _normalId;

    public override void OnBehaviourPlay(Playable playable, FrameData info)
    {
        _normalId = 0;
        _cue = Player.Playback.BeginCue(Time.timeScale);
        if (_cue.UseOriginal) Original.OnBehaviourPlay(playable, info);
    }

    public override void PrepareFrame(Playable playable, FrameData info)
    {
        TakeOverIfAccelerated();
        if (_cue.UseOriginal) Original.PrepareFrame(playable, info);
    }

    public override void ProcessFrame(Playable playable, FrameData info, object playerData)
    {
        TakeOverIfAccelerated();
        if (_cue.UseOriginal)
        {
            var before = Original.akEvent.PlayingId;
            Original.ProcessFrame(playable, info, playerData);
            if (Original.akEvent.PlayingId != before) _normalId = Original.akEvent.PlayingId;
            return;
        }

        if (_cue.TryPlay(info.deltaTime, Time.timeScale))
            Player.Play(Original, playerData as GameObject ?? Original.eventObject);
    }

    private void TakeOverIfAccelerated()
    {
        if (_cue.TakeOver(Time.timeScale) && _normalId != 0)
            Player.Adopt(Original.akEvent, _normalId);
    }

    public override void OnBehaviourPause(Playable playable, FrameData info)
    {
        TakeOverIfAccelerated();
        if (_cue.UseOriginal) Original.OnBehaviourPause(playable, info);
    }

    public override void OnPlayableDestroy(Playable playable)
    {
        if (Player != null) Player.Stop();
    }
}

// Shared across the clips on one director, including the gaps between bites.
internal sealed class HamGrumblePlayer : MonoBehaviour
{
    internal PlayableDirector Director = null!;
    internal readonly HamGrumblePlayback Playback = new();
    private uint _adoptedEvent;

    internal void Play(AkTimelineEventPlayableBehavior clip, GameObject emitter)
    {
        if (Playback.PlayingId != 0 || emitter == null) return;
        var handler = clip.callbackHandler;
        var flags = (uint)AkCallbackType.AK_EndOfEvent | (handler?.CallbackFlags ?? 0u);
        // Post directly. Event.Post queues an untracked replay if its bank is
        // still loading, which could play well after the interaction ends.
        var id = AkSoundEngine.PostEvent(clip.akEvent.Id, emitter, flags, (cookie, type, info) =>
        {
            if (type == AkCallbackType.AK_EndOfEvent && info is AkEventCallbackInfo end)
                Playback.End(end.playingID);
            if (handler != null && handler.HandlesCallbackOfType(type))
                handler.OnCallback(cookie, type, info);
        }, null);
        Playback.TryStart(id);
    }

    // The native callback still owns a sound that began at 1x. Check that
    // specific instance instead of restarting it when fast-forward begins.
    internal void Adopt(AK.Wwise.Event sound, uint id)
    {
        if (AkSoundEngine.GetEventIDFromPlayingID(id) == sound.Id && Playback.TryStart(id))
            _adoptedEvent = sound.Id;
    }

    private void Update()
    {
        uint id = Playback.PlayingId;
        if (id == 0) return;
        if (_adoptedEvent != 0 && AkSoundEngine.GetEventIDFromPlayingID(id) != _adoptedEvent)
        {
            Playback.End(id);
            _adoptedEvent = 0;
            return;
        }

        bool paused = Time.timeScale == 0f || Director.state == PlayState.Paused;
        if (Playback.SetPaused(paused))
            AkSoundEngine.ExecuteActionOnPlayingID(paused ? AkActionOnEventType.AkActionOnEventType_Pause
                : AkActionOnEventType.AkActionOnEventType_Resume, id);
    }

    private void OnDisable() => Stop();

    internal void Stop()
    {
        uint id = Playback.PlayingId;
        if (id == 0) return;
        Playback.End(id);
        _adoptedEvent = 0;
        AkSoundEngine.StopPlayingID(id);
    }
}
