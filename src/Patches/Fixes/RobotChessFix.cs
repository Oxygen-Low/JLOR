#nullable disable
using HarmonyLib;
using LoG.LBY.Game;

namespace JLOR.Patches.Fixes;

// Robots have no chess animation, yet the game considers them as players and
// retries constantly. Keep them out of the chess behaviours.
[HarmonyPatch(typeof(WorkManager), "CheckPerCharacterPreconditionsForSpecificTask")]
internal static class RobotChessPatch
{
    private static readonly NameMatch Chess = new("PlayChess");

    private static bool Prefix(ITask task, CharacterHandle character, ref bool __result)
    {
        var behaviour = task?.CharacterBehaviour;
        if (behaviour == null || !Chess.Matches(behaviour))
        {
            return true;
        }
        if (!Robots.Is(character))
        {
            return true;
        }
        __result = false;
        return false;
    }
}
