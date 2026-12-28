# Game values, simulator input, game memory

Read this only when working on counters, the battle simulator input (`BattleCapture`), game memory or Bob's shop.

## Player tags and enchantments

Prefer tags the game keeps on the player entity (`Core.Game.PlayerEntity`). Known ones:

- `TAVERN_SPELL_ATTACK_INCREASE/HEALTH_INCREASE` = tavern spell power
- `BACON_BLOODGEMBUFFATKVALUE/HEALTHVALUE` = Blood Gem extra (gem = +1/+1 + these)
- `BACON_ELEMENTAL_BUFFATKVALUE/HEALTHVALUE`, `BACON_PIRATE_BUFFATKVALUE/HEALTHVALUE` (Pirates → `PirateAttack/HealthBuff`)
- `BACON_PLAYER_EXTRA_GOLD_NEXT_TURN` minus `BACON_PLAYER_OVERDRAWN_GOLD_NEXT_TURN`
- `NUM_SPELLS_PLAYED_THIS_GAME` (sent as `SpellsCastThisGame` and `TavernSpellsCastThisGame`), `BACON_ELEMENTAL_PLAY_COUNTER`
- Free refreshes: `BACON_FREE_REFRESH_COUNT` on our `TB_BaconShop_8p_Reroll_Button` entity
- Spirit of the Beast: enchantment `BG34_Giant_362pe` on the player, `TAG_SCRIPT_DATA_NUM_1/2` (sim `GoldrinnBuffAtk/Health`)
- Cards discarded this game: player tag **4898** (no HearthDb name), sent as `CardsDiscardedThisGame`.
- Growing Ooze (`BG36_305`): enchantment `BG36_305pe` on the player, `TAG_SCRIPT_DATA_NUM_1` = Oozes discarded (n);
  the next discard gives +2(n+1)/+(n+1), so n discards gave +n(n+1) Attack and +n(n+1)/2 Health in all. Counter shows
  once n > 0 or one is in hand. Sim gets `GrowingOozeAttackBuff/HealthBuff` (the next buff) once n > 0.
- Gold spent: player tag 4212 (`BACON_GOLD_SPENT_THIS_GAME`; not `NUM_RESOURCES_SPENT_THIS_GAME`).
- Player tags with no HearthDb name (`BattleCapture` constants; numbers from Firestone's hs-reference-data
  `src/enums/game-tags.ts`, checked in Power.log): 2358 Pirates played, 3685 Pirates summoned, 3962 Beasts summoned,
  3670 Magnetized, 3873 Battlecries triggered, 2717 friendly minions died last turn, 2878 Elementals played
  (= FrostlingBonus), 3088 tavern spells, 4468/4469 Volumizer, 4639 Deathrattles triggered, 4799 golden minions played,
  4652 Mrrgltons, 4665 back-to-back, 4803 Tasty Lobster, 3491 spells this turn (→ TavernSpellsCastThisTurn);
  also NUM_CARDS_PLAYED_THIS_TURN.
- Other player enchantments → sim fields: `BattleCapture.PlayerEnchantFields` (Undead `BG25_011pe`, Eternal Knight,
  Beetle, Volumizer, Whelp, Astral Automaton, Frostling, Haunted Carapace, San'layn; script data 1/2). Checked in logs:
  Undead (3, 6, 9... = attack bonus), Automaton (count). Goldrinn = `BGS_018pe` + `BG34_Giant_362pe`; Deep Blue =
  `BG26_502pe`; Choral = `BG26_354e` on a board minion (script data 1/2, halved if its creator is golden).

## Simulator input details

- Which `globalInfo` fields the sim reads: grep `globalInfo.` in `sim/app/node_modules/@firestone-hs/simulate-bgs-battle/dist`
  (2.6.35 found Aberrations missing that way). Saved inputs in `%APPDATA%/RolcsysTavern/sim/battles` can be re-run
  through `sim/app/runner.js` (JSON lines `{id, battle, tribes}` on stdin).
- Magnetics (`EnchantmentsOf`): a Magnetic leaves a `MAGNETIC` enchantment on its target with CREATOR = the magnetic.
  Magnetics stacked on that minion earlier stay attached to it (off the board), so they are followed recursively (as
  Firestone does), skipping any the target already has (same id, `COPIED_FROM_ENTITY_ID`, or same card + creator).
  In fight copies every enchantment is re-created on the copy, so those are flat.
- Hero powers (`HeroPowerJson`): used = `BACON_HERO_POWER_ACTIVATED == 1`, info..info6 = script data 1-6,
  scoreValue1-3, locked = `LOCK_VISUAL`. Embrace Your Rage → card id of the minion it created (CREATOR = hero power),
  Lock and Load → that minion as a whole minion object, Reborn Rites → `CARD_TARGET` when info is 0.
- Secrets (`SecretsJson`, `OnSecretPlaced`): sent per player. A fight's copies of secrets are in the SECRET zone only
  while the fight is logged, so `GameTracker` calls `OnSecretPlaced` on every ZONE→SECRET; the owner is the nearest
  earlier hero with the same CREATOR (copies are built hero, hero power, secrets). Kept per PLAYER_ID for the turn
  and merged into the capture.
- Secret Deity (`BG_OldGod`): script data 1 = Aberration deaths left before it wakes (4 → 0, reset in the shop).
  Stats are player tags BACON_OLD_GOD_ATTACK/HEALTH, the deity is the game entity's BACON_GLOBAL_OLD_GOD_DBID; all
  three go onto the secret (script data 2/3/6 and its tags), where the sim reads them.
- Quests: rewards with script data 1 (`questRewardEntities`), quests in progress (`questEntities`). Trinkets:
  script data 2, ordered by script data 6.
- Still not sent: Mutated Lasher, hero damage taken (no source found yet). The opponent's counters are only what
  their player entity shows (discards are not shown).
- Damage cap: sent to the sim (`options.applyDamageCap`, `gameState.numberOfPlayersAlive`), which caps each fight;
  `BattleCapture.DamageCap` only says which cap is shown. Solo 5 (turns 1-3), 10 (4-7), 15 (8+) until 4 players are
  left, then none. Duos: 15 while more than 2 teams are alive.
- Duos: `GameTracker` calls `OnFighterChanged` on BACON_CURRENT_COMBAT_PLAYER_ID; the second board and its secrets
  are on the table then, before its first attack (old settle-for-300-ms watch stays as a fallback). A teammate board
  from an earlier turn is Unknown (no odds until both boards are seen this turn).

Firestone's reference: Zero-to-Heroes/hs-game-converter-csharp-port,
`HearthstoneReplays/Events/Parsers/BattlegroundsPlayerBoardParser.cs` (`BuildGlobalInfo`, hero powers).
To find a new value: stage the owner's Power.log and grep `TAG_CHANGE Entity=<player name>` or the card name.

## Game memory

- `Memory.Image()` connects in the background (seconds); callers get null until then, as when the game is not
  running, so every reader must retry later. Never connect on the UI thread.
- Duos teammate view: `Teammate.IsViewingTeammate()` reads `TeammateBoardViewer.m_viewingTeammate`.
- Player names for MMR (`MmrTracker.ScanPlayerIds`): from `m_playerInfoMap`, some load late. The scan finishes only
  when every leaderboard opponent has a name (else it keeps reading up to 5 min, every 3 s after the first minute).
  Fought opponents also come from Power.log (`GameTracker.OpponentNames`). Unnamed shows "?". Log lines: "Mapped
  player id", "found late", "Player id scan finished (x/y) ... Unnamed: player N".

## Bob's shop and shop tags

- During the recruit phase the shop minions are the AI side's minions in play (`Tier7Data.ReadOpponentBoard()` while
  not `InCombat()`), ordered by ZONE_POSITION. n also counts tavern spells on offer (right of the minions;
  `ShopTagsModule.ShopSpellCount`).
- Tag kinds (`ShopTagsModule.TagKind`): Key, Add-on, Mine, Scam. Scam = setting `trackScam` (off by default; Scam panel
  "Add to tracked", `ScamModule.ToggleTrack`). The "Tracking" switch pill (`TrackButtonModule`, `MakeSwitch`, drawn at
  1.35x; default x = width/2 - 0.69*height, y = 0.875*height) is setting `trackMinions`, default on; off = no stars.
  It tags scam minions even with no comp pinned or the Scam panel hidden. While on, `CompsPanel.Details` lists
  `ScamModule.InLobby()` under My minions (display only, never written to comps.txt).
- Every tag looks the same: one gold star badge (`TagColor`, not the theme accent; a Polygon so it is centred, long
  gold point as the leg); the kind is only logged.
- Spots: x = centre + (slot - (n-1)/2) * `shopTagStep` * height, tip at `shopTagY` * height (defaults 0.13 / 0.285;
  0.13 measured in 2.6.32, `shopTagLayout` 1 moved an untouched 0.12 to it). The owner can line them up in Move &
  resize by dragging a sample tag.
