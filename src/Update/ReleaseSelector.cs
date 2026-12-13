using System.Collections.Generic;

namespace JLOR.Update
{
    public static class ReleaseSelector
    {
        /// <summary>
        /// Picks the lowest build number that is greater than <paramref name="localVersion"/>.
        /// Drafts are ignored; pre-releases are considered so the maintainer can publish a
        /// test build (v999) and let testers pick it up.
        /// </summary>
        public static bool TryFindUpdate(
            IEnumerable<GitHubRelease>? releases,
            int localVersion,
            out GitHubAsset? asset,
            out int remoteVersion)
        {
            asset = null;
            remoteVersion = 0;

            if (releases == null)
                return false;

            foreach (var release in releases)
            {
                if (release == null || release.draft || release.assets == null)
                    continue;

                foreach (var candidate in release.assets)
                {
                    if (candidate == null || !ReleaseNaming.TryParseAssetVersion(candidate.name, out int version))
                        continue;

                    if (version <= localVersion)
                        continue;

                    if (remoteVersion == 0 || version < remoteVersion)
                    {
                        remoteVersion = version;
                        asset = candidate;
                    }
                }
            }

            return asset != null;
        }
    }
}
