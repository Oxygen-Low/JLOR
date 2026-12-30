#nullable disable
using LoG.LBY.Game;

namespace JLOR.Patches.Fixes;

internal static class Robots
{
    private static readonly NameMatch Robot = new("Robot");

    public static bool Is(CharacterHandle character)
    {
        var division = character?.DivisionConfig;
        return division != null && Robot.Matches(division);
    }
}
