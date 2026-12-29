#nullable disable
using HarmonyLib;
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

// A robot's only real need is its battery. Everything else (morale,
// socialisation) stays full, so no threshold of those needs can fire.
[HarmonyPatch(typeof(CharacterNeeds), nameof(CharacterNeeds.SetNeed))]
internal static class RobotMoralePatch
{
    private static readonly NameMatch Battery = new("Battery");

    private static void Prefix(CharacterNeeds __instance, int index, ref float value, CharacterHandle ____characterHandle)
    {
        if (!Robots.Is(____characterHandle))
        {
            return;
        }
        var config = __instance.GetNeedConfigByIndex(index);
        if (config != null && !Battery.Matches(config))
        {
            value = config.MaxValue;
        }
    }
}

// Despair can also be handed out directly, not only through morale
[HarmonyPatch(typeof(CharacterTags), nameof(CharacterTags.AddTag), typeof(CharacterTagConfig), typeof(bool))]
internal static class RobotDespairPatch
{
    private static readonly NameMatch Despair = new("Despair");

    private static bool Prefix(CharacterTagConfig tagConfig, CharacterHandle ____characterHandle)
    {
        return tagConfig == null || !Despair.Matches(tagConfig) || !Robots.Is(____characterHandle);
    }
}
