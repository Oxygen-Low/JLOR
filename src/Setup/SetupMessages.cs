namespace JLOR.Setup
{
    /// <summary>
    /// Player-facing text for the BepInEx config check. Kept free of UnityEngine so wording
    /// can live next to the unit-tested pure setup logic.
    /// </summary>
    public static class SetupMessages
    {
        public const string PromptTitle = "BepInEx setting not enabled";
        public const string PromptBody =
            "HideManagerGameObject is not enabled in BepInEx\\config\\BepInEx.cfg. " +
            "Jumplight Odyssey removes BepInEx's helper object at startup, which can stop other mods from working. " +
            "JLOR still works without it, but enabling it is recommended.";
        public const string EnableAndRelaunch = "Enable and relaunch";
        public const string Ignore = "Ignore";

        public const string CouldNotSaveConfig = "JLOR could not update BepInEx.cfg. See BepInEx/LogOutput.log.";
        public const string RestartManually = "BepInEx.cfg was updated. Restart the game to apply it.";

        public static string Restarting(int secondsLeft)
        {
            string unit = secondsLeft == 1 ? "second" : "seconds";
            return $"Enabling BepInEx setting and restarting in {secondsLeft} {unit}...";
        }
    }
}
