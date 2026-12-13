using System;
using System.Text.RegularExpressions;

namespace JLOR.Update
{
    /// <summary>
    /// Release assets are named JumplightOdysseyRecontinuedv&lt;N&gt;.dll.
    /// The build number in the file name is the source of truth for the updater, so a release
    /// needs no separate version file.
    /// </summary>
    public static class ReleaseNaming
    {
        public const string AssetPrefix = "JumplightOdysseyRecontinuedv";
        public const string AssetExtension = ".dll";

        private static readonly Regex AssetPattern = new Regex(
            "^JumplightOdysseyRecontinuedv([0-9]+)\\.dll$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex TagPattern = new Regex(
            "^v([0-9]+)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string AssetFileName(int version) => AssetPrefix + version + AssetExtension;

        public static bool TryParseAssetVersion(string? assetName, out int version)
        {
            version = 0;
            if (assetName == null || string.IsNullOrWhiteSpace(assetName))
                return false;

            var match = AssetPattern.Match(assetName.Trim());
            return match.Success
                && int.TryParse(match.Groups[1].Value, out version)
                && version > 0;
        }

        public static bool TryParseTagVersion(string? tagName, out int version)
        {
            version = 0;
            if (tagName == null || string.IsNullOrWhiteSpace(tagName))
                return false;

            var match = TagPattern.Match(tagName.Trim());
            return match.Success
                && int.TryParse(match.Groups[1].Value, out version)
                && version > 0;
        }
    }
}
