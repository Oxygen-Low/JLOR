# Agent instructions for Jumplight Odyssey Recontinued (JLOR)

Read this before changing anything.

## What this repo is

A BepInEx 5 plugin (C#, netstandard2.0, HarmonyX) that patches the Unity game *Jumplight
Odyssey*. Output is a single DLL loaded from `BepInEx/plugins`.

- Source: `src/` (`Plugin.cs` entry point, `Patches/`, `UI/`, `Update/`)
- Game reference assemblies: `refs/` — **git-ignored, never commit them**
- Build does **not** deploy to the game. The auto-updater installs new releases into
  `D:\SteamLibrary\steamapps\common\Jumplight Odyssey\BepInEx\plugins`. Never copy a locally built
  DLL there as part of an agent task or release; pass `-p:DeployToPlugins=true` only when the user
  explicitly asks for a local test deploy.
- No CI: the game assemblies are not in the repo, so releases are built locally

## MANDATORY: bump the version for every shipped change

1. `version.txt` contains exactly one integer. It is the build number and the only source of truth.
2. **Increment it by exactly 1 in the same commit as any change that will ship.** New build = new
   number. Never reuse, never decrement, never skip ahead to "reserve" numbers.
3. Why: the auto-updater only installs a build whose version is strictly greater than the running
   one. If you forget to bump, your fix is invisible to users, and the next release can overwrite
   their install with code that no longer matches the version they think they have.
4. The csproj derives everything from it:
   - assembly/file name `JumplightOdysseyRecontinuedv<N>.dll`
   - `<Version>0.<N>.0</Version>`
   - `AssemblyMetadata("JlorVersion", "<N>")`, read at runtime by `JLOR.Update.BuildInfo`
5. Never rename the built DLL by hand and never add a version file to a release. The updater reads
   the version from the asset file name.

## Release checklist

1. `version.txt` shows `N`, and `git log` shows the bump.
2. `dotnet build -c Release -v q --nologo`
3. `dotnet test tests/JLOR.Tests/JLOR.Tests.csproj -v q` → `Passed! - Failed: 0`
4. Confirm `bin/Release/netstandard2.0/JumplightOdysseyRecontinuedv<N>.dll` exists.
5. `gh release create v<N> "bin/Release/netstandard2.0/JumplightOdysseyRecontinuedv<N>.dll" --title "JLOR v<N>"`
6. The release must have exactly one asset, named `JumplightOdysseyRecontinuedv<N>.dll`.
   Do not upload a `.json`/`.txt` version file, a `.pdb`, or a `.zip`.
7. Do not copy the built DLL into `BepInEx/plugins`; leave deployment to the auto-updater. The
   installer removes old DLLs in `BepInEx/plugins` when applying an update.

## Auto-update invariants (do not break these)

- `src/Update/UpdateRunner.cs` runs on a `DontDestroyOnLoad` host because the game destroys the
  BepInEx manager object after `Plugin.Awake`. Never move this work onto the plugin MonoBehaviour.
- Checks run only when `Updates/AutoUpdate` is true (config entry, default true).
- The installer is a detached `cmd` script: the game cannot overwrite its own loaded DLL. It retries
  deleting every `JumplightOdysseyRecontinued*.dll`, copies the new file in, and relaunches
  `jumplight odyssey.exe`.
- The batch file may use **only cmd built-ins plus `ping.exe`**. `find.exe` and `timeout.exe` get
  shadowed by MSYS/Git installations on many players' PATHs, which silently aborts the script.
  `src/Update/InstallerScript.cs` builds the script and `tests/JLOR.Tests/UpdatePlumbingTests.cs`
  asserts those tools stay out.
- Asset name pattern is enforced by `JLOR.Update.ReleaseNaming`: `^JumplightOdysseyRecontinuedv([0-9]+)\.dll$`.
- Never make the check block the main thread or the UI stack; it is coroutine-based on purpose.

## Testing rules

- Pure update logic lives in `src/Update/` files without `UnityEngine` references and is covered by
  `tests/JLOR.Tests` (xunit, net8.0). Add a failing test before changing it.
- Anything touching Unity/Doozy cannot be unit tested here: verify with `dotnet build` plus the
  manual log checklist below.
- Log check: `BepInEx/LogOutput.log` must show `Checking GitHub for a newer JLOR build` and either
  `JLOR is up to date.` or `JLOR vN is available`.
- Settings UI must never throw inside `OnShow*`/`OnHide*` — see `docs/plans/jlor-settings-freeze.md`
  for why that wedges the whole `UIScreenStack`.
