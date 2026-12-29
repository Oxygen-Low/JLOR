#nullable disable
using BepInEx.Configuration;

namespace JLOR.Patches.Fixes;

// Settings, read from BepInEx\config\com.jlor.jumplightodysseyrecontinued.cfg
internal static class Tuning
{
    internal static bool KitchenFirst = true;
    internal static float HaulMaxWait = 60f;

    internal static void Bind(ConfigFile config)
    {
        HaulMaxWait = config.Bind("Fixes", "HaulMaxWaitSeconds", 60f,
            "A same-deck haul waiting longer than this moves up a tier (0 = off)").Value;
        KitchenFirst = config.Bind("Fixes", "KitchenHaulingFirst", true,
            "Deliveries into kitchens are hauled with order priority").Value;
    }
}
