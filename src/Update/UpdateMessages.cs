namespace JLOR.Update
{
    /// <summary>
    /// Player-facing update text. Kept free of UnityEngine so the wording is unit tested.
    /// </summary>
    public static class UpdateMessages
    {
        public const string Checking = "Getting latest JLOR version.";
        public const string Downloading = "Updating JLOR.";

        /// <summary>
        /// Shown while the game is about to close so the exit does not look like a crash.
        /// Example: "JLOR updating to v5 from v4 in 3 seconds..."
        /// </summary>
        public static string PreparingToRestart(int remoteVersion, int localVersion, int secondsLeft)
        {
            string unit = secondsLeft == 1 ? "second" : "seconds";
            return $"JLOR updating to v{remoteVersion} from v{localVersion} in {secondsLeft} {unit}...";
        }
    }
}
