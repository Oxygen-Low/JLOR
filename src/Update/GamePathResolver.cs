using System;
using System.Collections.Generic;
using System.IO;

namespace JLOR.Update
{
    public static class GamePathResolver
    {
        /// <summary>
        /// Resolves the player executable from Application.dataPath ("...\jumplight odyssey_Data")
        /// and the *.exe files in the game root. Skips crash handlers.
        /// </summary>
        public static string? FindGameExecutable(string? dataPath, IEnumerable<string>? candidates)
        {
            if (dataPath == null || string.IsNullOrWhiteSpace(dataPath) || candidates == null)
                return null;

            string trimmed = dataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string? root = Path.GetDirectoryName(trimmed);
            if (string.IsNullOrEmpty(root))
                return null;

            foreach (string? candidate in candidates)
            {
                if (candidate == null || string.IsNullOrWhiteSpace(candidate))
                    continue;

                string fileName = Path.GetFileName(candidate);
                if (string.IsNullOrEmpty(fileName) || !fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (fileName.Equals("UnityCrashHandler64.exe", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (fileName.IndexOf("crashpad", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                return Path.Combine(root, fileName);
            }

            return null;
        }
    }
}
