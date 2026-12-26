using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace JLOR.Setup
{
    /// <summary>
    /// Reads and enables [Chainloader] HideManagerGameObject in BepInEx's own BepInEx.cfg.
    /// Kept free of UnityEngine so the parsing and text edits are unit tested.
    /// </summary>
    public static class BepInExConfigFile
    {
        public const string FileName = "BepInEx.cfg";
        public const string SectionName = "Chainloader";
        public const string KeyName = "HideManagerGameObject";

        /// <summary>
        /// True only if BepInEx.cfg exists and sets HideManagerGameObject = true inside
        /// the [Chainloader] section. Missing files and missing keys mean BepInEx's default
        /// (false).
        /// </summary>
        public static bool IsHideManagerGameObjectEnabled(string? configPath)
        {
            if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath))
                return false;

            try
            {
                return IsEnabledInText(File.ReadAllText(configPath));
            }
            catch
            {
                return false;
            }
        }

        public static bool IsEnabledInText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            bool inSection = false;
            bool enabled = false;

            foreach (string rawLine in SplitLines(text))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith(";", StringComparison.Ordinal))
                    continue;

                if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
                {
                    inSection = string.Equals(line.Substring(1, line.Length - 2).Trim(), SectionName, StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                if (!inSection)
                    continue;

                int equals = line.IndexOf('=');
                if (equals <= 0)
                    continue;

                string key = line.Substring(0, equals).Trim();
                if (!string.Equals(key, KeyName, StringComparison.OrdinalIgnoreCase))
                    continue;

                string value = line.Substring(equals + 1).Trim();
                int comment = value.IndexOf('#');
                if (comment >= 0)
                    value = value.Substring(0, comment).Trim();

                bool.TryParse(value, out enabled);
            }

            return enabled;
        }

        /// <summary>
        /// Writes HideManagerGameObject = true into the [Chainloader] section while keeping
        /// every other line and the file's line endings intact. Takes effect on the next launch.
        /// </summary>
        public static bool TryEnableHideManagerGameObject(string? configPath, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(configPath))
            {
                error = "No BepInEx.cfg path was found.";
                return false;
            }

            try
            {
                if (!File.Exists(configPath))
                {
                    error = "BepInEx.cfg does not exist.";
                    return false;
                }

                string original = File.ReadAllText(configPath);
                if (IsEnabledInText(original))
                    return true;

                string updated = EnableInText(original);
                File.WriteAllText(configPath, updated, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static string EnableInText(string text)
        {
            text ??= "";
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            bool hadTrailingNewline = text.EndsWith("\n", StringComparison.Ordinal);

            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            var lines = new List<string>(normalized.Split('\n'));
            if (hadTrailingNewline && lines.Count > 0 && lines[lines.Count - 1].Length == 0)
                lines.RemoveAt(lines.Count - 1);

            int sectionStart = -1;
            int sectionEnd = lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = lines[i].Trim();
                if (!trimmed.StartsWith("[", StringComparison.Ordinal) || !trimmed.EndsWith("]", StringComparison.Ordinal))
                    continue;

                string name = trimmed.Substring(1, trimmed.Length - 2).Trim();
                if (sectionStart < 0)
                {
                    if (string.Equals(name, SectionName, StringComparison.OrdinalIgnoreCase))
                        sectionStart = i;
                }
                else
                {
                    sectionEnd = i;
                    break;
                }
            }

            if (sectionStart < 0)
            {
                if (lines.Count > 0 && lines[lines.Count - 1].Trim().Length > 0)
                    lines.Add("");
                lines.Add("[" + SectionName + "]");
                lines.Add(KeyName + " = true");
            }
            else
            {
                for (int i = sectionStart + 1; i < sectionEnd; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal) || trimmed.StartsWith(";", StringComparison.Ordinal))
                        continue;

                    int equals = trimmed.IndexOf('=');
                    if (equals <= 0)
                        continue;

                    string key = trimmed.Substring(0, equals).Trim();
                    if (string.Equals(key, KeyName, StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i] = KeyName + " = true";
                        return Join(lines, newline, hadTrailingNewline);
                    }
                }

                int insertAt = sectionEnd;
                while (insertAt > sectionStart + 1 && lines[insertAt - 1].Trim().Length == 0)
                    insertAt--;
                lines.Insert(insertAt, KeyName + " = true");
            }

            return Join(lines, newline, hadTrailingNewline);
        }

        private static string Join(List<string> lines, string newline, bool trailingNewline)
        {
            string joined = string.Join(newline, lines);
            return trailingNewline ? joined + newline : joined;
        }

        private static string[] SplitLines(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }
    }
}
