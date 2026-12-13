using System;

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

    [Serializable]
    public class GitHubReleaseList
    {
        public GitHubRelease[] items = Array.Empty<GitHubRelease>();
    }
}
