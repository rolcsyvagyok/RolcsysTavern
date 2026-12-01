# Third-party components

Rolcsy's Tavern's own code is in this repository. The installer can also put these components on your PC:

## Nomi Can't Dance (minion dancing fix), optional
`installer/nomi/com.community.hs.NomiCantDance.dll`, by **RainWritesCode**, from
[Nomi's Kitchen](https://github.com/RainWritesCode/NomisKitchenHDT). Included unchanged, byte for byte
the same file as in their repository.
Copyright (c) 2026 RainWritesCode. MIT NON-AI License: see `licenses/NomisKitchen-LICENSE.txt`.
All credit for the fix goes to its author. Problems with the fix itself belong on their GitHub page.

## BepInEx 5 and the libraries it loads, optional (installed only with the fix above)
`installer/bepinex/`, the same set Nomi's Kitchen installs into Hearthstone's folder:
- [BepInEx](https://github.com/BepInEx/BepInEx) and Unity Doorstop (`winhttp.dll`): LGPL-2.1. Source code: https://github.com/BepInEx/BepInEx
- [HarmonyX](https://github.com/BepInEx/HarmonyX) (`0Harmony*.dll`): MIT
- [MonoMod](https://github.com/MonoMod/MonoMod): MIT
- [Mono.Cecil](https://github.com/jbevain/cecil): MIT
- `BepInEx/unstripped_corlib`: unstripped Mono class libraries (MIT, from the [Mono project](https://github.com/mono/mono)),
  [Newtonsoft.Json](https://github.com/JamesNK/Newtonsoft.Json) (MIT) and [UniTask](https://github.com/Cysharp/UniTask) (MIT),
  in the build that Hearthstone mods use (Firestone engine revision 3).

## UnitySpy
`src/Vendor/UnitySpy/` from [UnitySpy](https://github.com/hackf5/unityspy) (MIT License, Copyright (c) 2019 brian t,
see `licenses/UnitySpy-LICENSE.txt`), used to read Hearthstone's memory (read only). Trimmed to the Windows parts;
the Unity version is read from UnityPlayer.dll instead of through PeNet.

## ChunkFive font
`src/Resources/Fonts/ChunkFive-Regular.ttf` by [The League of Moveable Type](https://github.com/theleagueof/chunk),
SIL Open Font License 1.1: see `licenses/ChunkFive-OFL.md`.

## HearthDb enums
`src/Compat/HearthDbEnums.cs` from [HearthDb](https://github.com/HearthSim/HearthDb), MIT License, Copyright (c) 2016 HearthSim.

## Battle simulator (downloaded at runtime, not included)
Firestone's `@firestone-hs/simulate-bgs-battle` (MIT) and the packages it depends on, such as
`@firestone-hs/reference-data`, are downloaded from registry.npmjs.org into `%APPDATA%\RolcsysTavern\sim\app`
under their own licenses (each package's license file is kept with it). Node.js (MIT, plus the licenses in its
LICENSE file) is downloaded from nodejs.org into `sim\node`. Our own glue code is `src/Game/SimRunnerScript.cs`.

## Card data and art
Downloaded at runtime from [HearthstoneJSON](https://hearthstonejson.com/).

## Leaderboard ratings
Downloaded at runtime from the public Battlegrounds leaderboard mirror at bgrank.fly.dev.

## Note
BepInEx mods change the Hearthstone client, which Blizzard's terms of service do not allow.
The minion dancing fix is off unless you tick it in the installer, and the app can turn it on or off at any time.
Rolcsy's Tavern is a fan project and is not affiliated with or endorsed by Blizzard Entertainment.
