# Rolcsy's Tavern

Runs on its own, without Hearthstone Deck Tracker's plugin system.

## Install
Download **RolcsysTavernSetup.exe** from the [latest release](../../releases/latest) and run it. It installs for
your Windows user (no admin needed), adds a Start menu shortcut, can add a desktop shortcut and start with
Windows, and comes with an uninstaller (Settings > Apps).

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
- Windows 10/11 with .NET Framework 4.8 (already part of Windows) and the .NET SDK to build.
- Hearthstone Deck Tracker installed (it does not need to be running). Its memory-reading libraries
  are used for lobby MMRs, your BattleTag, the Solo/Duos menu choice, the lobby's tribes and the
  partner's Dark Gift screen, and its fonts and card frames are used for the Hearthstone look.
  Without HDT everything else still works.

## Where things are saved
Same folder as before (`%APPDATA%\HearthstoneDeckTracker\BGCompanion`), so settings, match history and
achievements carry over. New games are saved to `Games.xml` there; HDT's old `BgsLastGames.xml` is still read.

## Credits
- Game enums from HearthDb (MIT, HearthSim): src/Compat/HearthDbEnums.cs
- Card data from HearthstoneJSON (api.hearthstonejson.com)
- The minion dancing fix is Nomi's Kitchen's BepInEx mod; this app only turns an installed copy on or off.
  BepInEx mods change the Hearthstone client, which Blizzard's terms do not allow. Use at your own risk.
