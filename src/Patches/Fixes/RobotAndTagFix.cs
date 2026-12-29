#nullable disable
using System.Threading;
using HarmonyLib;
using LoG.LBY.Game;

namespace JLOR.Patches.Fixes;

// Robots have no chess animation, yet the game considers them as players and
// retries constantly. Keep them out of the chess behaviours.
[HarmonyPatch(typeof(WorkManager), "CheckPerCharacterPreconditionsForSpecificTask")]
internal static class RobotChessPatch
{
    private static bool Prefix(ITask task, CharacterHandle character, ref bool __result)
    {
        var behaviour = task?.CharacterBehaviour;
        if (behaviour == null || !behaviour.name.Contains("PlayChess"))
        {
            return true;
        }
        var division = character?.DivisionConfig;
        if (division == null || !division.name.Contains("Robot"))
        {
            return true;
        }
        __result = false;
        return false;
    }
}

// A tag added twice (e.g. underwear) started a second task whose cancel token was
// never stored, so it could not be stopped. Cancel the old one first.
[HarmonyPatch(typeof(Tag_ModularTask), "StartModularTask")]
internal static class DuplicateModularTagPatch
{
    private static void Prefix(Tag_ModularTask __instance, CharacterHandle character)
    {
        if (character.Tags.GetCustomTagData(__instance.Guid) is CancellationTokenSource running)
        {
            running.Cancel();
            character.Tags.TryRemoveCustomTagData(__instance.Guid);
        }
    }
}
