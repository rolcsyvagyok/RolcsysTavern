# Bob's Grotto: developer notes

This file is the memory for future work on the app. Read it first (and `CLAUDE.md` for the release checklist);
it should save re-discovering things from the code.

## What it is

- Standalone WPF overlay for Hearthstone Battlegrounds (net48, C#), formerly the "Rolcsy's Tavern" HDT plugin.
  It still carries small HDT-style shims (`src/Compat`: `Core`, `Entity`, `GameTag` enums) so old plugin code runs.
- Repo: github.com/rolcsyvagyok/RolcsysTavern. Owner's local copy: `C:\RolcsysTavern`.
- Exe/folder names still say RolcsysTavern (`%LOCALAPPDATA%\RolcsysTavern`, data in
  `%APPDATA%\RolcsysTavern`). Only the display name is "Bob's Grotto".
- Namespace `BGCompanion` (modules) and `RolcsysBGHelper.*` (game/app). Log tags: `[Tier7]` = comps, `[Core]`,
  `[Session]`, etc.

## Rules from the owner (do not break)

- **Never release until the owner says "release".** Keep committing locally meanwhile. A push = a release
  (see Release), so never push either; ignore the "unpushed commits" hook.
- Before a release: the comps refresh step in `CLAUDE.md` (only if last checked > 3 days ago).
- No copying Nomi's Kitchen code. No Firestone comp-guide data (ToS).
- HSReplay comp pages may be used for the default comps list, credited ("# Source: HSReplay.net" line).
  WebFetch can't read them; use the built-in browser on the owner's PC (hsreplay.net is allowed there).
- No personal name in the app (that is why it was renamed).

## Layout of the code

| Where | What |
|---|---|
| `src/App/Program.cs` | start-up, `Theme.ApplyLook`, shortcut renames |
| `src/App/OverlayWindow.cs` | transparent topmost window over the game; follows the HS window; click-through timer (15 ms); **Fit** (shrinks the whole canvas when the game is windowed) |
| `src/App/MainWindow.cs` | settings window (pages: Overlays, Look, Comps...); `OverlayRow`, `Toggle`, `Slider` helpers |
| `src/App/Updater.cs` | self-updater from GitHub releases |
| `src/Game/PowerLogReader.cs`, `GameTracker.cs` | Power.log parsing into entities/tags; `GameTracker.TagId(name)` for tags not in the enum |
| `src/Game/BattleCapture.cs` | builds the simulator input from both boards; damage cap; `GlobalInfo` (player-wide buffs) |
| `src/Game/Simulator.cs`, `SimRuntime.cs` | battle simulator runner (results shown by `BattleSimModule`) |
| `src/Game/Memory.cs` | reads game memory (UnitySpy, `src/Vendor`) e.g. MMR, `GuideOpen()` |
| `src/Game/CardDb.cs` | cards.json (HearthstoneJSON), `ByName`, `GoldenDbfId` |
| `src/Modules/*Module.cs` | each overlay feature is a `Module` (OnStart/OnUpdate/OnHide/OnStop), registered in `BGCompanionPlugin.cs` |
| `src/Modules/OverlayLayout.cs` | scenes (Menu/Shop/Combat/Game), fading, blockers, overall scale, dock column |
| `src/Modules/EditMode.cs` | "Move & resize" mode: outlines, snapping, `Preview(name)` |
| `src/Modules/Theme.cs` | themes (classic, grotto, midnight), shared brushes, `Frame`/`Shell` panel builders |
| `src/Modules/Settings.cs` | all settings (XML in `%APPDATA%\RolcsysTavern\BGCompanionSettings.xml`) + one-time migrations |
| `src/Modules/ManualComps.cs` | default comps list (`DefaultList`), `PreviousDefaults`, import/export, `Fit`, `DisplayName` |
| `src/Modules/CompsPanel.cs` | comps panel (S/A first, at least 8 rows, expand a comp to see cards) |
| `src/Modules/ShopTagsModule.cs` | tags the pinned comp's minions in Bob's shop ("Key" / "Add-on" above the minion) |
| `src/Modules/CountersModule.cs` | Counters strip (Blood Gem, tavern spells, free refreshes, gold, Elemental/Pirate/Beast buffs, Growing Ooze) |
| `src/Modules/ScamModule.cs` | Scam list (venomous/poisonous, Leeroy, Heroic Underdog...) |
| `src/Modules/DiscoveriesModule.cs` | "Card pool" big menu (Card pool pill beside Tracking/Reconnect; class still DiscoveriesModule): tabs Timewarps (this lobby's pool: cards.json `battlegroundsTimewarpCard`, tier 3 Minor / 5 Major), Quests, Buddies, Trinkets, Darkmoon prizes (every card of the kind; game entity tags `BACON_QUESTS_ACTIVE`, `BACON_BUDDY_ENABLED`, `BACON_TRINKETS_ACTIVE`, `DARKMOON_FAIRE_PRIZES_ACTIVE` say if the season has it; `Givers` = heroes whose hero power gives them) |
| `src/Modules/CardPreview.cs` | hover card preview + golden version after 0.7 s (`{goldenId}_triple.png`) |
| `src/Modules/MmrTracker.cs`, `TileLabels.cs`, `LeaderBoardPanel.*` | MMR, labels on leaderboard tiles, Team MMR |
| `CHANGELOG.md` | one section per version; the updater shows it |

## Patterns to follow

- **New panel**: copy `ScamModule`/`CountersModule`: root `Border` with `LayoutTransform = scale`, add to
  `Core.OverlayCanvas`, `OverlayLayout.Register(root, scene)`, `OverlayExtensions.SetIsOverlayHitTestVisible(root, true)`,
  `EditMode.Register(root, Name)`, drag in edit mode, **resize with `PreviewMouseWheel`** (not `MouseWheel`: inner
  lists swallow it). The corner handle (`EditMode.MakeSizeChip`) works by sending wheel notches to the panel (or,
  if nothing takes one, to the parts inside it), so a wheel handler that sets `e.Handled` is all a panel needs. Settings `showX`, `xLeft/xTop` (-1 = default spot), `xScale`. Add a tile in `OverlayMenu.cs`,
  a row in `MainWindow.cs`, and reset lines in `OverlayMenu` "reset positions".
- **Positions**: use `Core.OverlayWindow.ViewWidth/ViewHeight` (never the window's `Width/Height`: the canvas is
  scaled when the game is windowed). Default spots are fractions of the height (e.g. `height * 0.56`).
  Cursor points: `Core.OverlayCanvas.PointFromScreen(...)`.
- **Changing a default position** of an existing panel: add a `xLayout` int setting and a one-time migration in
  `Settings.cs` that resets `xLeft/xTop` (see `scamLayout`, `countersLayout`, `dockLayout`).
- **Blockers**: `OverlayLayout.SetBlocker(owner, area, affects)` hides panels covered by an open panel (minion list
  hides what it covers; comps hide Scam/Counters). Faded panels get `IsHitTestVisible=false` so they can't eat clicks.
- **Hiding overlays**: `Hiding.Items` (`src/Modules/Hiding.cs`) is the one list of what can be hidden (label,
  Move & resize name, show setting). The ⚙ menu tiles, the "Hide" chips on Move & resize boxes, the bar's "Hidden"
  row and "Hide all"/"Show all" (setting `hideAllRestore` = the labels it hid) all use it. New overlay: add it there.
  A panel with a title bar gets its ✕ from `Hiding.HeaderButton(overlayName, hideNow)` (pass it as the
  `Theme.Frame` header-right element); don't build a ✕ by hand.
- **Overlay visibility**: the overlay shows only while Hearthstone (or the overlay itself, while typing) is the
  foreground window (`OverlayWindow.OurAppOrGameInFront`); the app's own windows don't count (owner's rule: every
  overlay hides when HS is not on top). Extra windows open with `Topmost = true` and drop it on `ContentRendered`,
  so they never float over other apps.
- **Typing in the overlay**: the overlay is `WS_EX_NOACTIVATE` (keys go to the game). A text box calls
  `Core.OverlayWindow.BeginTyping(box)` from its `PreviewMouseLeftButtonDown` (that click lets Windows give us the
  foreground) and `EndTyping()` on Esc/close; clicking back in the game ends it (`Deactivated`). A panel that
  redraws must keep the same `TextBox` instance and move it into the new drawing (see `CompsPanel.SearchField`).
- **Theme brushes**: never put `Theme.*` brushes into styles/templates/setters (that freezes them and theme switching
  breaks). Assign them in code. `Theme.Set` skips frozen brushes and logs "locked colour <name>".
- **Clicks in the overlay** act on mouse-down outside edit mode (mouse-up was sometimes lost over the game), with a
  400 ms repeat guard.
- **Game values**: prefer tags the game keeps on the player entity (`Core.Game.PlayerEntity`). Known ones:
  - `TAVERN_SPELL_ATTACK_INCREASE/HEALTH_INCREASE` = tavern spell power
  - `BACON_BLOODGEMBUFFATKVALUE/HEALTHVALUE` = Blood Gem extra (gem = +1/+1 + these)
  - `BACON_ELEMENTAL_BUFFATKVALUE/HEALTHVALUE`, `BACON_PIRATE_BUFFATKVALUE/HEALTHVALUE`
  - `BACON_PLAYER_EXTRA_GOLD_NEXT_TURN` minus `BACON_PLAYER_OVERDRAWN_GOLD_NEXT_TURN`
  - `NUM_SPELLS_PLAYED_THIS_GAME`, `BACON_ELEMENTAL_PLAY_COUNTER`
  - Free refreshes: `BACON_FREE_REFRESH_COUNT` on our `TB_BaconShop_8p_Reroll_Button` entity
  - Spirit of the Beast: enchantment `BG34_Giant_362pe` attached to the player, `TAG_SCRIPT_DATA_NUM_1/2`
    (fed to the sim as `GoldrinnBuffAtk/Health`)
  - Cards discarded this game: player tag **4898** (no HearthDb name), sent as `CardsDiscardedThisGame`.
    `NUM_SPELLS_PLAYED_THIS_GAME` is sent as `SpellsCastThisGame` and `TavernSpellsCastThisGame`.
  - Growing Ooze (`BG36_305`): enchantment `BG36_305pe` attached to the player, `TAG_SCRIPT_DATA_NUM_1` = Growing
    Oozes discarded this game (n); the next discard gives +2(n+1)/+(n+1) (seen on the card in hand, script data 1/2),
    so n discards gave +n(n+1) Attack and +n(n+1)/2 Health in all. Counter shows once n > 0 or one is in hand. Sent to
    the sim as `GrowingOozeAttackBuff/HealthBuff` (the next buff) once n > 0.
  - To see which `globalInfo` fields the sim reads: grep `globalInfo.` in `sim/app/node_modules/@firestone-hs/simulate-bgs-battle/dist`
    (2.6.35 found Aberrations missing that way). Saved inputs in `%APPDATA%/RolcsysTavern/sim/battles` can be re-run
    through `sim/app/runner.js` (JSON lines `{id, battle, tribes}` on stdin).
  - Other player enchantments → sim fields: `BattleCapture.PlayerEnchantFields` (Undead `BG25_011pe`, Eternal Knight,
    Beetle, Volumizer, Whelp, Astral Automaton, Frostling, Haunted Carapace, San'layn; script data 1/2). Checked in logs:
    Undead (3, 6, 9... = attack bonus), Automaton (count). Pirates: `BACON_PIRATE_BUFF*VALUE` → `PirateAttack/HealthBuff`.
    Gold spent: player tag 4212 (`BACON_GOLD_SPENT_THIS_GAME`; not `NUM_RESOURCES_SPENT_THIS_GAME`).
  - Player tags with no HearthDb name (`BattleCapture` constants; numbers from Firestone's hs-reference-data
    `src/enums/game-tags.ts`, checked in the owner's Power.log): 2358 Pirates played, 3685 Pirates summoned, 3962 Beasts
    summoned, 3670 Magnetized, 3873 Battlecries triggered, 2717 friendly minions died last turn, 2878 Elementals played
    (= FrostlingBonus), 3088 tavern spells, 4468/4469 Volumizer. Goldrinn = `BGS_018pe` + `BG34_Giant_362pe`; Deep Blue
    = `BG26_502pe`; Choral = `BG26_354e` on a board minion (script data 1/2, halved if its creator is golden).
  - Magnetics (`EnchantmentsOf`): a Magnetic minion leaves a `MAGNETIC` enchantment on its target with CREATOR =
    the magnetic minion. Magnetics stacked on that minion earlier stay attached to it (off the board), so they are
    followed recursively (as Firestone does), skipping any the target already has (same id, `COPIED_FROM_ENTITY_ID`,
    or same card + creator). In fight copies the game re-creates every enchantment on the copy, so those are flat.
  - Hero powers (`HeroPowerJson`): used = `BACON_HERO_POWER_ACTIVATED == 1`, info..info6 = script data 1-6,
    scoreValue1-3, locked = `LOCK_VISUAL`. Embrace Your Rage → card id of the minion it created (CREATOR = hero power),
    Lock and Load → that minion as a whole minion object, Reborn Rites → `CARD_TARGET` when info is 0.
  - More player tags: 4639 Deathrattles triggered, 4799 golden minions played, 4652 Mrrgltons, 4665 back-to-back,
    4803 Tasty Lobster, 3491 spells this turn (→ TavernSpellsCastThisTurn), NUM_CARDS_PLAYED_THIS_TURN.
  - Secrets (`SecretsJson`, `OnSecretPlaced`): sent per player. A fight's copies of a player's secrets are in the
    SECRET zone only while the fight is being logged (used up before a later read), so `GameTracker` calls
    `OnSecretPlaced` on every ZONE→SECRET; the owner is the nearest earlier hero with the same CREATOR (copies are
    built hero, hero power, secrets). Kept per PLAYER_ID for the turn and merged into the capture.
  - Secret Deity (`BG_OldGod`, every player has one this season): script data 1 = Aberration deaths left before it
    wakes (4 → 0, reset in the shop). Stored stats are player tags BACON_OLD_GOD_ATTACK/HEALTH, the deity is the game
    entity's BACON_GLOBAL_OLD_GOD_DBID; all three go onto the secret (script data 2/3/6 and its tags), where the sim
    reads them.
  - Duos hand-off: `GameTracker` calls `OnFighterChanged` on BACON_CURRENT_COMBAT_PLAYER_ID; the second board and
    its secrets are on the table then, before its first attack. The old settle-for-300-ms watch stays as a fallback.
  - Quests: rewards with script data 1 (`questRewardEntities`), quests in progress (`questEntities`). Trinkets:
    script data 2, ordered by script data 6.
  - Still not sent: Mutated Lasher, hero damage taken (no source found yet). The opponent's counters can only be what their player entity shows us (discards are not shown).
  Firestone's reference for all of this: Zero-to-Heroes/hs-game-converter-csharp-port,
  `HearthstoneReplays/Events/Parsers/BattlegroundsPlayerBoardParser.cs` (`BuildGlobalInfo`, hero powers).
  To find a new one: stage the owner's Power.log and grep `TAG_CHANGE Entity=<player name>` or the card name.
- **Damage cap** (`BattleCapture.DamageCap`): Solo 5 (turns 1-3), 10 (4-7), 15 (8+) until 4 players are left,
  then none. Duos: 15 while more than 2 teams are alive.
- **Duos**: a teammate board from an earlier turn is Unknown (no odds until both boards are seen this turn).
- **Pinned comp**: `ManualComps.Pin/Pinned/PinnedName` (settings `pinnedComp` + `pinnedCompGame` = the game's
  `StartTime.Ticks`, so a pin lasts one game). The comps panel puts it first; `ManualComps.AddMinion/RemoveMinion`
  change it for this game only (`GameEdits` in memory, keyed by `GameKey`, laid over comps.txt in `Load`; the
  panel never writes comps.txt, the owner asked for that. Edited from the panel: pin icon on each row, "+ Add minions" picker of the lobby's
  pool by tier, ✕ on each card). Clickable bits in the comps panel use `Act(element, key, action)` (Tag "act:key",
  run on mouse-down in `OnDown`, then `Refresh()`).
  Shop tags follow the pinned comp only, so adding a minion from the picker pins the comp when none is pinned.
  The picker has a search box (all tiers, Enter adds the top match). "Replace with my board" and "Edit list" were
  removed on purpose (2.6.27: Replace wiped the owner's edits in one click); don't bring them back.
  Minions added from the picker go to "My minions" (`CompGuideInfo.Mine`, comps.txt **column 6** when the owner
  types them into the file), never to key/add-on: the owner asked for no choice. Shop tag label "Mine".
  The comps list's `ScrollViewer` must stay `Focusable = false`: once the overlay can be active (typing), a
  focusable one swallows every mouse-down and the panel's clicks die.
  Ticks (and their "n/m" counts) use `CompsPanel.owned`: board + hand minions (`Tier7Data.ReadHandMinionDbfs`),
  and the redraw key includes that set, so any gained or lost minion redraws (the key had only core-on-board counts).
- **Game memory** (`Memory.Image()`): connects in the background (it takes seconds); callers get null until then,
  exactly as when the game is not running, so every reader must try again later. Never connect on the UI thread.
- **Player names for MMR** (`MmrTracker.ScanPlayerIds`): names come from game memory (`m_playerInfoMap`), and some
  load late. The scan is done only when every opponent on the leaderboard has a name (else it keeps reading for up
  to 5 minutes, every 3 s after the first minute). Fought opponents also come from Power.log
  (`GameTracker.OpponentNames`). An unnamed player shows "?". Log lines: "Mapped player id", "found late",
  "Player id scan finished (x/y) ... Unnamed: player N".
- **Bob's shop**: during the recruit phase the shop minions are the AI side's minions in play
  (`Tier7Data.ReadOpponentBoard()` while not `InCombat()`), ordered by ZONE_POSITION. n counts the tavern spells on offer too
  (they sit right of the minions; `ShopTagsModule.ShopSpellCount`). Tag kinds (`ShopTagsModule.TagKind`): Key, Add-on,
  Mine, Scam (setting `trackScam`, off by default: Scam panel "Add to tracked", `ScamModule.ToggleTrack`; the `TrackButtonModule` "Tracking" switch pill (`MakeSwitch`, drawn at 1.35x; default spot below the leaderboard: x = width/2 - 0.69*height, y = 0.875*height) is setting `trackMinions`, default on; off = no stars at all; tags scam minions even with no comp pinned or the Scam panel hidden). Every tag looks the same:
  one gold star badge (`TagColor`, not the theme accent; star drawn as a Polygon so it is centred, a long gold point as the leg); the kind is only logged. While Track is on, `CompsPanel.Details` lists `ScamModule.InLobby()` under My minions (display only, never written to comps.txt). Shop tag spots are computed:
  x = centre + (slot - (n-1)/2) * `shopTagStep` * height, tip at `shopTagY` * height (defaults 0.13 / 0.285; 0.13 measured on the game's cards in 2.6.32, `shopTagLayout` 1 moved an untouched 0.12 to it;
  the owner can still line them up in Move & resize by dragging a sample tag).
- **Saving user data** (Games.xml, MatchHistory.json, comps.txt, settings): `SafeFile.Write/WriteAllText`
  (`src/Compat/Core.cs`) writes a `.tmp` and swaps it in, so a crash never leaves a cut-off file. Use it for new files.
- **Viewing the Duos teammate's board**: `Teammate.IsViewingTeammate()` reads `TeammateBoardViewer.m_viewingTeammate`
  from game memory (HDT's overlay flag it used before does not exist in the standalone app).
- **Damage cap in the odds**: sent to the simulator (`options.applyDamageCap`, `gameState.numberOfPlayersAlive`),
  which caps each fight; `BattleCapture.DamageCap` only says which cap is shown.
- **Golden cards**: `Card.GoldenDbfId` (battlegroundsPremiumDbfId); image `{goldenId}_triple.png`.

## Owner's PC (through the desktop app link)

- Folders granted: `C:\RolcsysTavern`, `C:\Program Files (x86)\Hearthstone` (Logs),
  `C:\Users\Rolcsy\AppData\Roaming\RolcsysTavern`.
- App log: `%APPDATA%\RolcsysTavern\BGCompanion-YYYY-MM-DD.log` (first place to look for any bug).
  Game logs: `C:\Program Files (x86)\Hearthstone\Logs\Hearthstone_<date>\Power.log`.
- Weekly scheduled task "Bob's Grotto comps update" (Mondays 19:23 Budapest) writes
  `C:\RolcsysTavern\comps-latest.txt` and updates the owner's `comps.txt`; it never pushes.

## Build check (cloud session, no Windows)

The real build is `build.bat` on Windows (`dotnet build`). In the cloud a compile-only check is used:

```
/tmp/claude-0/pwsh/pwsh -NoProfile -File tools/checkbuild/compile.ps1 "<repo>/src;<repo>/tools/checkbuild/stubs"
```

It needs (rebuild in a new session; they live in /tmp): PowerShell 7.4.6 for Linux in `/tmp/claude-0/pwsh`
(provides Roslyn), and the PowerShell 7.4.6 **win-x64** zip unpacked in `/tmp/claude-0/pwshwin` (provides the WPF
reference assemblies), both from github.com/PowerShell/PowerShell releases. XAML `x:Name` fields must be added by
hand to `tools/checkbuild/stubs/LeaderBoardPanel.g.cs` when the XAML gets a new name. Expect "errors: 0".

## Build check on the owner's PC (desktop app session)

`dotnet build RolcsysTavern.csproj -c Release -o <scratch folder> -nologo -v minimal`. Not `build.bat`: it kills
the running app and installs over it. Any `.cs` file outside `src/` must be excluded in the csproj
(`DefaultItemExcludes`): `tools/checkbuild` once broke the GitHub release builds of 2.6.24 and 2.6.25 unnoticed.

Self-check: `<scratch folder>\RolcsysTavern.exe --selfcheck` (run with `Start-Process ... -Wait -PassThru
-RedirectStandardOutput`) saves games and boards through the real save code into a temporary data folder
(`TAVERN_DATA`) and reads them back; exit code 0 = OK. It never touches `%APPDATA%\RolcsysTavern`. The release
workflow runs it and stops the release if it fails. A new keyword or saved field: add it to `src/App/SelfCheck.cs`.

## Release (only on "release")

From a desktop app session on the owner's PC no bundle is needed: `git push origin main`, `git tag vX.Y.Z`,
`git push origin vX.Y.Z`, with `GH_TOKEN`/`GITHUB_TOKEN` unset (`unset GH_TOKEN GITHUB_TOKEN;` first: the shell
has an empty `GH_TOKEN` that makes the push fail with 403; `release.ps1` clears it too). Then
`gh run list -L 2` must show the Release run as success, and `gh release view vX.Y.Z` the two assets.

From a cloud session:

1. Bump `<Version>` in `RolcsysTavern.csproj`, add a `## x.y.z` section at the top of `CHANGELOG.md`, commit
   (trailer: `Co-Authored-By` + `Claude-Session` lines).
2. `git fetch origin && git bundle create tavern-update.bundle origin/main..main`
3. Send the bundle to the owner and write it to `C:\RolcsysTavern\tavern-update.bundle` (device_commit_files, force).
4. `release-watcher.bat` on the PC (stops after 5 h; `release.bat` = one run) pushes and tags; GitHub Actions builds
   the release. Check with `git ls-remote origin refs/tags/vX.Y.Z`, then `git fetch`.
   Not picked up: read `C:\RolcsysTavern\watcher-log.txt`, ask the owner to start `release-watcher.bat`.

## Open items

- Journal ("guide") detection for hiding MMR labels is a guess (`Memory.GuideOpen`); check the log line
  "memory: guide button ..." if it misbehaves.
- Counters default spot (right of the hero power) was placed from screenshots; adjust if the owner reports it off.
- Ideas offered but not asked for: hold Alt to freeze the enemy board band; full internal rename of exe/folders;
  point the updater at a renamed repo.
