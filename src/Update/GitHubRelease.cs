using System;
using System.IO;
using Newtonsoft.Json;

namespace JLOR.Update
{
    [Serializable]
    public class GitHubRelease
    {
        public string tag_name = "";
        public bool draft;
        public bool prerelease;
        public GitHubAsset[] assets = Array.Empty<GitHubAsset>();
    }

    [Serializable]
    public class GitHubAsset
    {
        public string name = "";
        public string browser_download_url = "";
        public long size;
    }

    public static class GitHubReleaseFeed
    {
        public static GitHubRelease[] Parse(string json)
        {
            // Unity's JsonUtility silently returned zero items for the live GitHub
            // response. Read the top-level array directly with the game's Json.NET.
            using var input = new JsonTextReader(new StringReader(json));
            var serializer = new JsonSerializer { CheckAdditionalContent = true };
            var releases = serializer.Deserialize<GitHubRelease[]>(input);
            bool foundPlugin = false;
            foreach (var release in releases ?? Array.Empty<GitHubRelease>())
            {
                if (release == null || release.draft || release.assets == null)
                    continue;
                foreach (var asset in release.assets)
                {
                    if (asset == null || !ReleaseNaming.TryParseAssetVersion(asset.name, out _))
                        continue;
                    if (string.IsNullOrWhiteSpace(asset.browser_download_url))
                        throw new JsonSerializationException($"Missing download URL for {asset.name}.");
                    foundPlugin = true;
                }
            }

            if (releases == null || !foundPlugin)
                throw new JsonSerializationException("No published JLOR plugin assets found in the release feed.");
            return releases;
        }
    }
}
