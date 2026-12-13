using BepInEx.Configuration;

namespace JLOR.Update
{
    public static class UpdateSettings
    {
        private static ConfigFile? _configFile;
        private static ConfigEntry<bool>? _autoUpdateEnabled;

        public static bool Enabled => _autoUpdateEnabled?.Value ?? false;

        public static void Initialize(ConfigFile configFile)
        {
            _configFile = configFile;
            _autoUpdateEnabled = configFile.Bind(
                "Updates",
                "AutoUpdate",
                true,
                "Check GitHub for a newer JLOR build on startup, install it and restart the game.");
        }

        public static void SetEnabled(bool value)
        {
            if (_autoUpdateEnabled == null)
                return;

            _autoUpdateEnabled.Value = value;
            _configFile?.Save();
        }
    }
}
