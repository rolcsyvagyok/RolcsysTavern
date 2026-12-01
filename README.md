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
Hearthstone Deck Tracker and does not read the game's memory. It works from Hearthstone's own log files,
public card data (HearthstoneJSON) and the public Battlegrounds leaderboard:
- **Your MMR** comes from the leaderboard, by your name from the game log. It only works if you are on the
  leaderboard, and the leaderboard updates with a delay, so a game's change can show up a game later.
- **Lobby tribes** are worked out from the minions you see (Bob's shop, boards), usually within the first turns.
- **Not available without memory reading:** the other players' MMRs in the lobby, the Solo/Duos choice in the
  menu, and the partner's Dark Gift screen.

## Where things are saved
`%APPDATA%\RolcsysTavern`: settings, logs, match history (`Games.xml`) and achievements. The first start
copies them over from the old HDT plugin folder, and HDT's old `BgsLastGames.xml` is still read for older games.

## Credits
- Game enums from HearthDb (MIT, HearthSim): src/Compat/HearthDbEnums.cs
- Card data from HearthstoneJSON (api.hearthstonejson.com)
- **Minion dancing fix: "Nomi Can't Dance" by RainWritesCode, from [Nomi's Kitchen](https://github.com/RainWritesCode/NomisKitchenHDT)**
  (MIT NON-AI License). The installer includes their DLL unchanged, plus BepInEx to load it, as an optional
  component that is off by default. All credit for the fix goes to them. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
  BepInEx mods change the Hearthstone client, which Blizzard's terms do not allow. Use at your own risk.
