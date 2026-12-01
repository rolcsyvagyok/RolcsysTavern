# Rolcsy's Tavern

A Battlegrounds companion for Hearthstone that runs on its own.

## Install
Download **RolcsysTavernSetup.exe** from the [latest release](../../releases/latest) and run it. It installs for
your Windows user (no admin needed), adds a Start menu shortcut, can add a desktop shortcut and start with
Windows, and comes with an uninstaller (Settings > Apps).

The setup can also install the **minion dancing fix** (optional, unticked by default; see Credits).
It finds your Hearthstone folder by itself and only adds BepInEx if it is not there yet. Close Hearthstone first.
The tray menu's "Fix minion dancing" turns it on or off later.

Windows may show "Windows protected your PC" because the installer is not code-signed: click
More info > Run anyway.

## Updates
The app checks GitHub for a new release every few hours and installs it between games (never during a match),
then restarts itself. Tray menu: "Update automatically" turns this off, "Check for updates" checks right away.
The repository has to be public for this to work.

## Making a release
Bump `<Version>` in `RolcsysTavern.csproj`, commit, then tag and push:

    git tag v2.0.1
    git push origin main --tags

GitHub Actions (`.github/workflows/release.yml`) builds the app and publishes `RolcsysTavernSetup.exe` and
`RolcsysTavern.zip` on the release; every installed copy updates itself from the zip.

## Build it yourself
Double-click `build.bat`. It builds the app into `%LOCALAPPDATA%\RolcsysTavern` and starts it.
The app lives in the tray (gold hexagon next to the clock): right-click it for settings, the stats page,
"Fix minion dancing", "Start with Windows", the log folder and a status check.

The first time, restart Hearthstone once: the app turns on Hearthstone's game log (log.config) and the
game only reads that file when it starts.

## What it needs
Windows 10/11 (.NET Framework 4.8 is part of Windows) and Hearthstone. Nothing else: it does not use
Hearthstone Deck Tracker. It works from:
- **Hearthstone's log files:** the game, boards, fights, opponents' names as you fight them.
- **Hearthstone's memory, read only** (built on [UnitySpy](https://github.com/hackf5/unityspy), MIT): the lobby's
  tribes from the loading screen, every lobby player's name (so their MMR from the start), your BattleTag and exact
  rating. Like other trackers (HDT, Firestone) it only reads and never changes anything; reading the game's memory
  is still something Blizzard's terms do not allow on paper.
- **Public data:** card data from HearthstoneJSON, ratings from the public Battlegrounds leaderboard.
- **Battle odds:** the first time, the app downloads [Node.js](https://nodejs.org) (only `node.exe`) and Firestone's
  open-source battle simulator, [@firestone-hs/simulate-bgs-battle](https://www.npmjs.com/package/@firestone-hs/simulate-bgs-battle)
  (MIT), with its dependencies from the npm registry, about 35 MB in all. Every download is checked against its
  published hash. A newer simulator is picked up once a day. In Duos the odds use your and your teammate's boards
  against both opponents'; a board that is not on the table yet comes from the last fight it was seen in.

If the memory reader cannot read something after a Hearthstone patch, the app falls back to the log files
(tribes from the minions you see, your rating from the leaderboard). Settings > General > "Write dump"
saves what it can see, for fixing it.

## Where things are saved
`%APPDATA%\RolcsysTavern`: settings, logs, match history (`Games.xml`) and achievements. The simulator lives in
`sim` there (Node, the npm packages, `runner-log.txt`, and the last fights' boards in `sim\battles`). The first start
copies them over from the old HDT plugin folder, and HDT's old `BgsLastGames.xml` is still read for older games.

## Credits
- Game enums from HearthDb (MIT, HearthSim): src/Compat/HearthDbEnums.cs
- Card data from HearthstoneJSON (api.hearthstonejson.com)
- **Battle simulator: [Firestone](https://www.firestoneapp.com)'s `@firestone-hs/simulate-bgs-battle` (MIT)**, run with
  Node.js (MIT). Neither is included in the installer: both are downloaded from their official sources on your PC.
- **Minion dancing fix: "Nomi Can't Dance" by RainWritesCode, from [Nomi's Kitchen](https://github.com/RainWritesCode/NomisKitchenHDT)**
  (MIT NON-AI License). The installer includes their DLL unchanged, plus BepInEx to load it, as an optional
  component that is off by default. All credit for the fix goes to them. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
  BepInEx mods change the Hearthstone client, which Blizzard's terms do not allow. Use at your own risk.
