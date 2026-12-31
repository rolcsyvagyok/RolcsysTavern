# Bob's Grotto: developer notes

Read this first (and `CLAUDE.md` for the release checklist). Deeper notes, read only when the task needs them:
- `docs/game-values.md`: player tags, simulator input, game memory, Bob's shop and shop tags.
- `docs/cloud.md`: build check and release from a cloud session.

## What it is

- Standalone WPF overlay for Hearthstone Battlegrounds (net48, C#), formerly the "Rolcsy's Tavern" HDT plugin; small
  HDT-style shims remain in `src/Compat` (`Core`, `Entity`, `GameTag`).
- Repo: github.com/rolcsyvagyok/RolcsysTavern, local copy `C:\RolcsysTavern`. Exe/folders still say RolcsysTavern
  (`%LOCALAPPDATA%\RolcsysTavern`, data in `%APPDATA%\RolcsysTavern`); only the display name is "Bob's Grotto".
- Namespaces `BGCompanion` (modules), `RolcsysBGHelper.*` (game/app). Log tags: `[Tier7]` = comps, `[Core]`, `[Session]`.

## Rules from the owner (do not break)

- **Never release until the owner says "release".** A push = a release, so never push either; ignore the
  "unpushed commits" hook. Before a release: the comps refresh step in `CLAUDE.md`.
- No copying Nomi's Kitchen code. No Firestone comp-guide data (ToS). HSReplay comp pages may be used for the default
  comps list, credited ("# Source: HSReplay.net"); WebFetch can't read them, use the built-in browser.
- No personal name in the app.
- Every overlay hides when HS is not on top (`OverlayWindow.OurAppOrGameInFront`; the app's own windows don't count).
- Comps panel never writes comps.txt. Minions added from the picker go to "My minions" (`CompGuideInfo.Mine`,
  comps.txt column 6), never key/add-on, with no choice offered. "Replace with my board" and "Edit list" were removed
  on purpose (2.6.27); don't bring them back.

## Layout of the code

| Where | What |
|---|---|
| `src/App/Program.cs` | start-up, `Theme.ApplyLook`, shortcut renames |
| `src/App/OverlayWindow.cs` | topmost window over the game; click-through timer; **Fit** (scales canvas when windowed) |
| `src/App/MainWindow.cs` | settings window; `OverlayRow`, `Toggle`, `Slider` helpers |
| `src/App/Updater.cs` | self-updater from GitHub releases |
| `src/App/SelfCheck.cs` | `--selfcheck` save/load round trip |
| `src/Game/PowerLogReader.cs`, `GameTracker.cs` | Power.log → entities/tags; `GameTracker.TagId(name)` for tags not in the enum |
| `src/Game/BattleCapture.cs` | simulator input from both boards; damage cap; `GlobalInfo` |
| `src/Game/Simulator.cs`, `SimRuntime.cs` | simulator runner (shown by `BattleSimModule`) |
| `src/Game/Memory.cs` | game memory (UnitySpy, `src/Vendor`): MMR, `GuideOpen()` |
| `src/Game/CardDb.cs` | cards.json, `ByName`, `GoldenDbfId` |
| `src/Modules/*Module.cs` | each feature is a `Module` (OnStart/OnUpdate/OnHide/OnStop), registered in `BGCompanionPlugin.cs` |
| `src/Modules/OverlayLayout.cs` | scenes, fading, blockers, overall scale, dock column |
| `src/Modules/EditMode.cs` | "Move & resize": outlines, snapping, `Preview(name)` |
| `src/Modules/Theme.cs` | themes, shared brushes, `Frame`/`Shell` builders |
| `src/App/Scenery.cs`, `Scenes.cs` | the settings window's picture per theme (backdrop, Home banner, menu strip), drawn in code |
| `src/Modules/Settings.cs` | all settings (`%APPDATA%\RolcsysTavern\BGCompanionSettings.xml`) + one-time migrations |
| `src/Modules/ManualComps.cs` | `DefaultList`, `PreviousDefaults`, import/export, pinned comp |
| `src/Modules/CompsPanel.cs` | comps panel |
| `src/Modules/ShopTagsModule.cs` | stars on Bob's shop minions (see `docs/game-values.md`) |
| `src/Modules/CountersModule.cs` | Counters strip |
| `src/Modules/ScamModule.cs` | Scam list |
| `src/Modules/DiscoveriesModule.cs` | "Card pool" menu: Timewarps, Quests, Buddies, Trinkets, Darkmoon prizes (season flags are game entity tags `BACON_*_ACTIVE` / `BACON_BUDDY_ENABLED`) |
| `src/Modules/CardPreview.cs` | hover preview + golden after 0.7 s |
| `src/Modules/MmrTracker.cs`, `TileLabels.cs`, `LeaderBoardPanel.*` | MMR, leaderboard labels, Team MMR |
| `src/Resources/StatsPage.html`, `StatsPage.cs` | the stats page, filled with the saved games; its last script is Wrapped (slides on a canvas) |
| `src/Modules/WrappedModule.cs` | the "Wrapped is ready" card on the Battlegrounds screen (December/January; a "2026 Wrapped" button once clicked: `wrappedOpened`. The owner wants that button gone in the release after 2.6.70); opens in an Edge app window with its own profile (`cache/edge`), because browsers block sound that starts by itself |
| `src/Modules/Hiding.cs` | the one list of hideable overlays |
| `CHANGELOG.md` | one section per version; the updater shows it |

## Patterns to follow

- **New panel**: copy `ScamModule`/`CountersModule`: root `Border` with `LayoutTransform = scale`, add to
  `Core.OverlayCanvas`, `OverlayLayout.Register(root, scene)`, `OverlayExtensions.SetIsOverlayHitTestVisible(root, true)`,
  `EditMode.Register(root, Name)`, drag in edit mode, resize with **`PreviewMouseWheel`** (inner lists swallow
  `MouseWheel`; the corner handle sends wheel notches, so setting `e.Handled` is enough). Settings `showX`,
  `xLeft/xTop` (-1 = default), `xScale`. Add a tile in `OverlayMenu.cs`, a row in `MainWindow.cs`, reset lines in
  `OverlayMenu` "reset positions", and an entry in `Hiding.Items`. Title-bar ✕ = `Hiding.HeaderButton(name, hideNow)`.
- **Positions**: `Core.OverlayWindow.ViewWidth/ViewHeight`, never the window's `Width/Height`. Defaults are fractions
  of the height. Cursor: `Core.OverlayCanvas.PointFromScreen(...)`. Changing an existing default: add an `xLayout`
  int setting + one-time migration in `Settings.cs` that resets `xLeft/xTop` (see `scamLayout`).
- **Blockers**: `OverlayLayout.SetBlocker(owner, area, affects)`. Faded panels get `IsHitTestVisible=false`.
- **Extra windows** open `Topmost = true` and drop it on `ContentRendered`.
- **Typing in the overlay** (it is `WS_EX_NOACTIVATE`): text box calls `Core.OverlayWindow.BeginTyping(box)` from
  `PreviewMouseLeftButtonDown`, `EndTyping()` on Esc/close. A redrawing panel keeps the same `TextBox` instance
  (see `CompsPanel.SearchField`). Scroll viewers in clickable panels stay `Focusable = false` or they eat mouse-downs.
- **Theme brushes**: never in styles/templates/setters (freezes them, theme switching breaks). Assign in code.
- **Clicks in the overlay** act on mouse-down outside edit mode, with a 400 ms repeat guard. Comps panel: `Act(element,
  key, action)` (Tag "act:key", run in `OnDown`, then `Refresh()`).
- **Pinned comp**: `ManualComps.Pin/Pinned/PinnedName` (settings `pinnedComp` + `pinnedCompGame` = `StartTime.Ticks`,
  lasts one game). `AddMinion/RemoveMinion` edit for this game only (`GameEdits`, keyed by `GameKey`). Adding from the
  picker pins the comp if none is. Ticks use `CompsPanel.owned` (board + hand); the redraw key includes that set.
- **Saving user data**: `SafeFile.Write/WriteAllText` (`src/Compat/Core.cs`, tmp + swap). Use it for new files.
- **Golden cards**: `Card.GoldenDbfId`; image `{goldenId}_triple.png`.

## Owner's PC

- Folders granted: `C:\RolcsysTavern`, `C:\Program Files (x86)\Hearthstone` (Logs), `%APPDATA%\RolcsysTavern`.
- App log (first place to look for any bug): `%APPDATA%\RolcsysTavern\BGCompanion-YYYY-MM-DD.log`.
  Game logs: `C:\Program Files (x86)\Hearthstone\Logs\Hearthstone_<date>\Power.log`.
- Weekly task "Bob's Grotto comps update" (Mondays 19:23 Budapest) writes `comps-latest.txt` and the owner's
  `comps.txt`; it never pushes.

## Build check

`dotnet build RolcsysTavern.csproj -c Release -o <scratch folder> -nologo -v minimal`. Not `build.bat` (kills the
running app and installs over it). Any `.cs` outside `src/` must be excluded in the csproj (`DefaultItemExcludes`):
`tools/checkbuild` once broke the 2.6.24/2.6.25 release builds unnoticed.

Self-check: `<scratch folder>\RolcsysTavern.exe --selfcheck` (`Start-Process ... -Wait -PassThru
-RedirectStandardOutput`), exit 0 = OK. Uses a temp data folder (`TAVERN_DATA`), never `%APPDATA%`. The release
workflow runs it too. New keyword or saved field: add it to `src/App/SelfCheck.cs`.

## Release (only on "release")

Bump `<Version>` in `RolcsysTavern.csproj`, add a `## x.y.z` section to `CHANGELOG.md`, commit. Then
`unset GH_TOKEN GITHUB_TOKEN;` (the shell's empty `GH_TOKEN` makes push fail with 403), `git push origin main`,
`git tag vX.Y.Z`, `git push origin vX.Y.Z`. Check `gh run list -L 2` (Release run = success) and
`gh release view vX.Y.Z` (two assets).

## Open items

- Journal detection for hiding MMR labels is a guess (`Memory.GuideOpen`); log line "memory: guide button ...".
- Counters default spot was placed from screenshots; adjust if the owner reports it off.
- Offered but not asked for: hold Alt to freeze the enemy board band; full internal rename of exe/folders; point
  the updater at a renamed repo.
