# JLOR settings tab freezes the entire UI — diagnosis and fix plan

Status: diagnosis complete, **no source files changed**. This document is the plan to approve before implementation.

## Symptom

Open Settings, click the `JLOR` category button. The JLOR panel opens (mostly empty), and from then on every button in the game's UI stops responding — tabs, Back, Escape, everything. The only way out is to quit.

## Evidence

Runtime logs from the last repro:

- `BepInEx/LogOutput.log`
  - line 71: `Cloning JLORSettingsUIScreen from template 'GRP_AudioSettings'...`
  - line 73: `JLORSettingsUIScreen instantiated. ParentStack=False, TransController=False, Container=True`
  - **no** `Successfully injected DiContainer into clonedScreenGo.` line (the injection block was skipped because the container reference was still null)
- `%LOCALAPPDATA%Low/League of Geeks/Jumplight Odyssey/Player.log`
  - line 714: `NullReferenceException` in `LBYUIControllerBase.TryUpdateRegisterInState` ← `UIScreen.OnShowEnd` ← `JLORSettingsUIScreen.OnShowEnd`, thrown inside `Doozy...UIContainer+<IsShowing>.MoveNext` during `SetVisibility(Visible)`
  - line 764: the same NRE on `OnHideStart`, thrown inside `UIContainer+<IsHiding>.MoveNext` during `SetVisibility(IsHiding)`
  - lines 816-846: `UIScreenStack: Push failed. Another action is in progress.` repeated on every subsequent click
  - lines 902/914: `UIScreen.OnDestroy` NRE at shutdown (same missing dependency)

## Root cause

### 1. The cloned screen is created before the game has injected it, and is never re-injected

`SettingsPatches.EnsureJLORCategory` is called from a postfix on `SettingsUIScreen.Initialize` (SettingsPatches.cs:104-114) **and** `OnShowStart` (116-126). The log proves the clone is created during `Initialize`, while the view hierarchy is still being injected by Zenject (`UIView`/`UIManager.InstantiateView` → `container.InjectGameObject`).

`Object.Instantiate` only copies serialized fields. Everything that is assigned at runtime is null on the clone:

- `UIScreen._parentStack`, `UIScreen._transitionController` (set by `UIScreenStack.Start` → `InitializeScreen`; the stack never sees this clone because it is created after `Start`)
- `LBYUIControllerBase._inputManager`, `_uiManager`, `_log`, `_diContainer`, `_view`
- `[InjectField]`/`[Inject]` fields on the clone's child components (`VisibilityOnControlSchemeChanged`, `InputActionSpriteString`, …)

The patch tries to cope:

- it copies `_transitionController`/`_parentStack` **from the clone's own old component** (SettingsPatches.cs:217-225), which are always null — hence `TransController=False, ParentStack=False` in the log;
- it copies `_inputManager` & co. **from the template instance** (227-233), but at `Initialize` time the template has not been injected yet, so those reads are also null;
- it calls `InitializeScreen` only `if (pStack != null && transCtrl != null)` (268-271) — never true;
- it calls `diContainer.InjectGameObject(clonedScreenGo)` only `if (diContainer != null)` (273-284) — the `_diContainer` read is null, so this never runs and no log is printed.

Result: a `JLORSettingsUIScreen` whose `_inputManager`, `_parentStack`, `_transitionController`, `_log`, `_uiManager` are null forever.

### 2. That null kills Doozy's show/hide coroutine and wedges the screen state machine

`UIScreen.OnShowEnd` → `LBYUIControllerBase.OnShowEnd` → `TryUpdateRegisterInState` dereferences `_inputManager` (for universal-cancel registration). The NRE is thrown inside `UIContainer.IsShowing`, at the `SetVisibility(Visible)` step. The coroutine dies there, so:

- `visibilityState` stays `IsShowing` — `isShowing == true`, `isVisible == false`, `isHidden == false`
- the next `OnHideStart` throws the same NRE inside `IsHiding`, so the state never reaches `Hidden` either

### 3. `UIScreenStack` then refuses every action forever

`PushScreenInternal` does:

```csharp
this._isIdle = false;
...
prevScreen.Hide();
while (!prevScreen.IsHidden)
    await UniTask.Yield();     // <- spins forever for the wedged JLOR screen
```

Because `IsHidden` never becomes true, `_isIdle` stays `false`. Every later `PushScreen`/`PopScreen` hits `if (!this._isIdle) { log "Another action is in progress"; return; }` — which is exactly the `Push failed` spam in Player.log, and why **all** buttons are dead, not just JLOR's.

`BackPressed` cannot rescue it either: `TryTransitionBack` bails on `if (!this.IsVisible) return false;`, and the container is stuck in `IsShowing`, never `Visible`. That is the 5 `BackPressed called` lines with no pop.

### 4. Contributing defects

- `TriggerTransition` pushes with `hidePreviousScreen: false` (SettingsPatches.cs:484) so `SettingsUIScreen` is never hidden. The empty JLOR clone sits over the settings content and keeps eating clicks; the first click on another tab is what triggers the fatal hide.
- No "already open" guard: the log shows the same screen object pushed 8 times in a row.
- Back is bound twice once injection works: `EnsureJLORSubScreen` adds `jlorScreen.BackPressed` to `_backButton` (291-297), and `UIScreen.OnShowEnd` → `RegisterBackInput` adds `this.BackPressed` again. After the fix, one Back press would trigger two pops.
- `JLORSettingsUIScreen.BackPressed` is `public new`, not an override (JLORSettingsUIScreen.cs:22). Calls through `UIScreen` (universal cancel, base back registration) bypass it; it should be `protected override`.
- `JLORSettingsUIScreen.Initialize()` is never called on the clone, so per-screen init (input-device subscription, story-object registration) never happens.
- The clone is created for both `FrontEndSettingsUIScreen` and `InGameSettingsUIScreen`, which can use different transition controllers (camera vs video) and different stacks. Only the front-end case was in the log.

## Fix plan

### Step 0 — stop the bleeding

Make it impossible for a failed clone to take the settings screen down:

- only register the JLOR tab when the clone is fully initialized (all dependency checks below pass);
- if anything fails, log and do not add the button;
- wrap `JLORSettingsUIScreen`'s `OnShowStart/OnShowEnd/OnHideStart/OnHideEnd/BackPressed` overrides in `try/catch` that log and always call `base`, so an exception can never escape into Doozy's `IsShowing`/`IsHiding` coroutine again.

Also gate creation to `FrontEndSettingsUIScreen` for now (in-game settings needs separate verification / a video-transition template).

### Step 1 — create the clone at the right time

- Remove the `SettingsUIScreen.Initialize` postfix (or make it a no-op) — never build UI while the view is still being injected.
- Build the screen lazily from the `OnShowStart` postfix (first time Settings is shown). At that point `_diContainer`, `_inputManager`, `_uiManager`, `_log`, `_parentStack` and `_transitionController` are populated on the live `SettingsUIScreen`.

### Step 2 — initialise the clone properly (exact approach)

In `EnsureJLORSubScreen(SettingsUIScreen screen)`:

```csharp
// runtime refs from the LIVE settings screen, not from the clone
var pStack      = ParentStackField?.GetValue(screen)       as UIScreenStack;
var transCtrl   = TransitionControllerField?.GetValue(screen) as UIScreenTransitionControllerBase;
var uiManager   = UiManagerField?.GetValue(screen);
var inputMgr    = InputManagerField?.GetValue(screen);
var log         = LogField?.GetValue(screen);
var diContainer = DiContainerField?.GetValue(screen) as DiContainer;
var view        = ViewField?.GetValue(screen);
```

After `AddComponent<JLORSettingsUIScreen>()`:

1. `diContainer.InjectGameObject(clonedScreenGo)` — the same call `UIManager.InstantiateView` uses (line 306). This fills the clone **and its children** (`[InjectField]`), which also removes the `VisibilityOnControlSchemeChanged.Start` / `InputActionSpriteString.Start` NREs.
2. Verify `_inputManager`, `_uiManager`, `_log`, `_parentStack`, `_transitionController` are non-null; abort and delete the clone otherwise.
3. Copy the remaining injected fields as a belt-and-braces fallback.
4. `jlorScreen.Initialize()` once (after injection).
5. `jlorScreen.InitializeScreen(pStack, transCtrl)` **unconditionally** — this sets the fields and performs the initial `InstantHide`, which no longer throws.
6. Keep `_subSettingUIScreens.Add(jlorScreen)`.

### Step 3 — navigation

- In `TriggerTransition`: bail if `targetScreen.IsVisible || targetScreen.IsShowing` (stops duplicate pushes); use `pStack.PushScreen(targetScreen)` with the default `hidePreviousScreen: true`. That is safe once `Hide()` completes, and it is how the game's own tabs work.
- Remove the custom back-button binding in `EnsureJLORSubScreen` (lines 291-297) and let `UIScreen.OnShowEnd → RegisterBackInput` own it; change `JLORSettingsUIScreen.BackPressed` to `protected override void BackPressed()` with logging.
- Keep `RebuildSettingsListNavigation` + layout rebuild after adding the button.

### Step 4 — verify (no unit-test harness; use logs + manual matrix)

Build and copy to `BepInEx/plugins`, then:

1. Main menu → Settings → JLOR. Expect: one push, screen shows, `Player.log` has **no** `NullReferenceException` and no `Push failed. Another action is in progress`.
2. Back / Escape → returns to Settings; Settings → each built-in tab still works; back to main menu works.
3. Open/close JLOR several times; confirm exactly one push per click and the stack does not grow.
4. Repeat for in-game Settings (separate stack/transition controller) — if the clone/visual data is wrong there, keep the tab front-end-only and file follow-up work.
5. Shutdown; confirm `UIScreen.OnDestroy` no longer NREs for the clone.

Log assertions:

```bash
grep -c "Another action is in progress" Player.log        # must be 0
grep -n "JLORSettingsUIScreen" Player.log                  # one push per click
grep -n "NullReferenceException" Player.log                # no JLOR frames
```

### Step 5 — longer term (not required for the freeze fix)

The clone approach inherits the Audio settings screen's camera visual data, transitions, child components and layout. Once JLOR has real settings content, build the screen from a dedicated prefab/definition instead of cloning a live game screen, so every serialized reference (camera data, transitions, back glyphs) is intentional.

## Files to change

- `src/Patches/SettingsPatches.cs` — creation timing, injection, live-reference wiring, navigation guard, back binding, failure gating.
- `src/UI/JLORSettingsUIScreen.cs` — `protected override BackPressed`, try/catch lifecycle overrides.
- `docs/plans/jlor-settings-freeze.md` — this document (keep updated if the plan changes).
