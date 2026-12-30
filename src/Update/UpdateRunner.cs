using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace JLOR.Update
{
    /// <summary>
    /// Lives on its own DontDestroyOnLoad object because the game destroys the BepInEx manager
    /// GameObject shortly after Plugin.Awake (see Plugin.cs comments).
    /// </summary>
    public class UpdateRunner : MonoBehaviour
    {
        private const string ReleasesUrl =
            "https://api.github.com/repos/Oxygen-Low/JLOR/releases?per_page=20";

        public static UpdateRunner? Instance { get; private set; }

        private bool _checkStarted;
        private bool _checkFinished;
        private bool _menuHandled;
        private bool _installStarted;
        private int _remoteVersion;
        private GitHubAsset? _pendingAsset;

        public static void Spawn()
        {
            if (Instance != null)
                return;

            var host = new GameObject("JLOR_UpdateHost");
            UnityEngine.Object.DontDestroyOnLoad(host);
            Instance = host.AddComponent<UpdateRunner>();
        }

        public static void OnMainMenuEntered()
        {
            // The game can destroy the host during startup. "?." skips Unity's null check and would
            // call StartCoroutine on the dead object, so compare with == (Spawn does) and respawn.
            Spawn();
            Instance!.HandleMainMenuEntered();
        }

        private void Start()
        {
            if (!UpdateSettings.Enabled)
            {
                Plugin.LogInfo("Auto-update is disabled; skipping the release check.");
                return;
            }

            StartCoroutine(CheckForUpdates());
        }

        private void HandleMainMenuEntered()
        {
            if (_menuHandled)
                return;

            _menuHandled = true;
            if (!UpdateSettings.Enabled)
                return;

            if (!_checkStarted)
                StartCoroutine(CheckForUpdates());

            StartCoroutine(InstallWhenReady());
        }

        private IEnumerator CheckForUpdates()
        {
            if (_checkStarted)
                yield break;

            _checkStarted = true;
            Plugin.LogInfo($"Checking GitHub for a newer JLOR build (running v{BuildInfo.Version})...");
            UpdateStatusOverlay.Show(UpdateMessages.Checking);

            string? body = null;
            string error = "unknown error";

            using (var request = UnityWebRequest.Get(ReleasesUrl))
            {
                request.timeout = 20;
                request.SetRequestHeader("User-Agent", "JLOR-AutoUpdate");
                request.SetRequestHeader("Accept", "application/vnd.github+json");
                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    body = request.downloadHandler.text;
                }
                else
                {
                    error = $"HTTP {request.responseCode}: {request.error}";
                }
            }

            GitHubRelease[]? releases = null;
            if (body != null)
            {
                try
                {
                    releases = GitHubReleaseFeed.Parse(body);
                }
                catch (Exception ex)
                {
                    error = $"could not read the GitHub release feed: {ex.Message}";
                }
            }

            if (releases == null)
            {
                Plugin.LogWarning($"JLOR update check failed ({error}). Continuing without updating.");
                _checkFinished = true;
                UpdateStatusOverlay.Show("Could not check for JLOR updates. See BepInEx/LogOutput.log.");
                yield return new WaitForSecondsRealtime(5f);
                if (!_installStarted)
                    UpdateStatusOverlay.Hide();
                yield break;
            }

            _checkFinished = true;
            Plugin.LogInfo($"Read {releases.Length} releases from GitHub.");

            if (ReleaseSelector.TryFindUpdate(releases, BuildInfo.Version, out var asset, out int version) &&
                asset != null)
            {
                _pendingAsset = asset;
                _remoteVersion = version;
                Plugin.LogInfo($"JLOR v{version} is available (running v{BuildInfo.Version}).");

                if (_menuHandled)
                    StartCoroutine(InstallWhenReady());

                yield break;
            }

            Plugin.LogInfo("JLOR is up to date.");
            UpdateStatusOverlay.Show($"JLOR v{BuildInfo.Version} is up to date.");
            yield return new WaitForSecondsRealtime(2f);
            if (!_installStarted)
                UpdateStatusOverlay.Hide();
        }

        private IEnumerator InstallWhenReady()
        {
            if (_installStarted)
                yield break;

            float waited = 0f;
            while (!_checkFinished && waited < 15f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            var pending = _pendingAsset;
            if (_installStarted || pending == null)
                yield break;

            _installStarted = true;
            yield return DownloadAndInstall(pending, _remoteVersion);
        }

        private IEnumerator DownloadAndInstall(GitHubAsset asset, int remoteVersion)
        {
            string targetFileName = ReleaseNaming.AssetFileName(remoteVersion);
            string stagingDirectory = UpdateInstaller.StagingDirectory;
            string stagedFilePath = Path.Combine(stagingDirectory, targetFileName);

            Plugin.LogInfo($"Downloading JLOR v{remoteVersion} from {asset.browser_download_url}");
            UpdateStatusOverlay.Show(UpdateMessages.Downloading);

            string? prepareError = null;
            try
            {
                Directory.CreateDirectory(stagingDirectory);
                if (File.Exists(stagedFilePath))
                    File.Delete(stagedFilePath);
            }
            catch (Exception ex)
            {
                prepareError = $"Could not prepare {stagingDirectory}: {ex.Message}";
            }

            if (prepareError != null)
            {
                // yield return is illegal inside catch, hence the flag.
                yield return Fail(prepareError);
                yield break;
            }

            bool success;
            using (var request = UnityWebRequest.Get(asset.browser_download_url))
            {
                request.timeout = 120;
                request.SetRequestHeader("User-Agent", "JLOR-AutoUpdate");
                request.downloadHandler = new DownloadHandlerFile(stagedFilePath) { removeFileOnAbort = true };
                yield return request.SendWebRequest();

                success = request.result == UnityWebRequest.Result.Success;
                if (!success)
                    Plugin.LogError($"JLOR download failed: HTTP {request.responseCode} {request.error}");
            }

            if (!success || !UpdateFiles.LooksLikeManagedAssembly(stagedFilePath))
            {
                yield return Fail("The downloaded file is not a valid plugin assembly.");
                yield break;
            }

            if (!UpdateInstaller.TryStartInstaller(stagedFilePath, targetFileName))
            {
                yield return Fail("Could not start the installer script.");
                yield break;
            }

            Plugin.LogInfo($"JLOR v{remoteVersion} downloaded; installer started. Restarting the game.");

            // The game closes itself for the DLL swap. Without a visible countdown that looks
            // like a crash, so show exactly what is happening and for how much longer.
            for (int secondsLeft = 3; secondsLeft > 0; secondsLeft--)
            {
                UpdateStatusOverlay.Show(UpdateMessages.PreparingToRestart(remoteVersion, BuildInfo.Version, secondsLeft));
                yield return new WaitForSecondsRealtime(1f);
            }

            Application.Quit();
        }

        private static IEnumerator Fail(string reason)
        {
            Plugin.LogError($"JLOR update failed: {reason}");
            UpdateStatusOverlay.Show("JLOR update failed. See BepInEx/LogOutput.log.");
            yield return new WaitForSecondsRealtime(5f);
            UpdateStatusOverlay.Hide();
        }
    }
}
