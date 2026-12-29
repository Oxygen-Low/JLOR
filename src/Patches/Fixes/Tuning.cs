#nullable disable
using BepInEx.Configuration;

namespace JLOR.Patches.Fixes;

// Settings, read from BepInEx\config\com.jlor.jumplightodysseyrecontinued.cfg
internal static class Tuning
{
    internal static bool KitchenFirst = true;
    internal static int MaxSounds = 2;
    internal static float HaulMaxWait = 60f;

    internal static void Bind(ConfigFile config)
    {
        MaxSounds = config.Bind("Fixes", "MaxSoundsPerMachineType", 2,
            "How many machines of the same type are audible at once (0 = original)").Value;
        HaulMaxWait = config.Bind("Fixes", "HaulMaxWaitSeconds", 60f,
            "A same-deck haul waiting longer than this moves up a tier (0 = off)").Value;
        KitchenFirst = config.Bind("Fixes", "KitchenHaulingFirst", true,
            "Deliveries into kitchens are hauled with order priority").Value;
    }
}
