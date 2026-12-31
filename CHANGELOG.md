# What's new

Only the changes you will notice. Each version's notes are shown in the app (Updates) and on the GitHub release.

## 2.6.71
- Reconnect is twice as fast: the game rejoins after about 5 seconds instead of 10. If you changed the block length yourself (Settings, Hearthstone), yours is kept; set both sliders to 3 for the faster one.
- Wrapped: a Share button on the last slide copies your summary as a picture, to paste in Discord or any chat. The slides also stay on screen longer.
- The "2026 Wrapped" button on the Battlegrounds screen is gone once you have watched it. "Your Wrapped" on the stats page plays it again any time.
- When you open the game's friends list, the panels and labels on the left step aside.

## 2.6.70
- The Wrapped popup is now a tall card at the bottom right of the Battlegrounds screen, above the ⚙ button. It no longer shows in the main menu. Once you have clicked it, it becomes a "▶ 2026 Wrapped" button in the same place, to watch it again.
- Wrapped opened from the card plays in a window of its own, with the music on from the start. On a PC without Microsoft Edge it opens in your browser and starts with one click.

## 2.6.69
- Your Battlegrounds Wrapped: the year as a short slide show with music, made from your own games. How often you won, your climb, your regular and best heroes, your biggest minion, your luckiest win, your best session and your Duos partner. Press "Your Wrapped" on the stats page (from 5 games on).
- In December and January a popup in the Hearthstone menu tells you when it is ready. It stays until you click it, which plays your Wrapped.

## 2.6.68
- Comps now include every tier on HSReplay, not only S and A (30 December): 12 new B comps, among them four Dragon ones (Battlecries, Dragonstorm, Nether Drake, APM Evoker), Beasts, Pirates and Mechs. Your list updates too unless you edited it.

## 2.6.67
- Stats page and Match history: a Duos game's last fight now shows both enemies' boards. If the second one never came into that fight, you see their board from the last time you met, with its turn. Games saved before this version still show one.
- Duos: the second enemy's remembered board no longer counts minions summoned during the fight.

## 2.6.66
- Bob's Grotto has a new logo: a frothy mug in a glowing crystal grotto, on the app, the tray icon and the stats page.
- Match history now stays on screen during a game too, not only in the menu. The ✕ hides it, the ⚙ menu brings it back.
- The stats page has a new Statistics tab: what goes better or worse than your average, your results by composition, hero, partner and trinket (click a column to sort), fights won by turn, your luck against the simulator's odds, lobby strength, time of day, sessions, streaks and more. The old Stats tab is now called Overview.
- The stats page has the same round look as the overlay: circles and rounded panels instead of hexagons.
- Hovering an enemy's portrait shows their board again. Sometimes it showed nothing, and their board appeared on your own portrait instead.
- Your final place is saved correctly: some games said 2nd when you were 3rd.
- Games saved with no MMR change because the app closed before the new rating came in now get their real change, older games included.
- A game is no longer saved twice, restarting the app during a game no longer leaves a nearly empty extra entry, and a game's last fight now has its result.
- Changing the theme now recolours the thin gold lines too.

## 2.6.65
- Moving the game to another monitor no longer puts panels you have moved (comps, Scam and the others) partly off the screen: they keep their place there, and return to it when you move back. The tier buttons stay fully on the screen too.
- The tribes at the top no longer stay at 3 or 4 for a whole game: every tribe shows as soon as the app knows it.
- The Aberration logo now shows N'Zoth in N'Zoth games, like it already did for C'Thun and Y'Shaarj, and N'Zoth Aberrations can be a favourite of their own.
- The lobby's tribes are now round medallions in one row, like the game's own type buttons, instead of hexagons; favourites have a glowing ring. Every tribe has the game's own logo now (Murlocs were wearing the Mech one, Mechs a picture of Lullabot), and so do All, Neutral and Spell in the minion list's filters.
- The rest of the overlay has the same round look: the gear, the S / A badges, the tavern tier numbers, the anomaly, the small buttons and dots, and rounded panel corners.

## 2.6.64
- The pictures on the stats page are back: hero, minion and trinket pictures now come from your own PC, because the picture site stopped sending them to the page. The first time you open it, missing pictures fill in within a minute.
- Default comps list updated from HSReplay (22 December): Quilboar Keywords moves up to S, and Earthsong Shaman is now an add-on there. Lists you haven't edited update by themselves.

## 2.6.63
- The app window has a new look: every theme is now a place with its own picture. Classic is the fireside in Bob's tavern, Grotto a sunken ship on a glowing reef, Midnight a keep in the mountains under a full moon, and the new Crystal theme a cave of rose crystals. Pick one under Look > Theme.
- New Home page: your rating, your last 10 games and your latest results at a glance.
- The panels in the game follow the theme too: battle odds, minion lists, small buttons and the gear now take its colours, and every panel has a small picture on its top edge.
- The gain in the MMR panel no longer runs into the title.
- "Start with Windows" is back: turn it on or off under General in the settings, or by right-clicking the tray icon. It also works if you had turned the app off in Task Manager > Startup apps.

## 2.6.62
- Every comp now has a "How to play" (and when to go for it) under its cards in the comps panel, from HSReplay's comp guides of 17 December. Demon Shop Buff Demons moves up to S, Elemental Living Azerite down to A. Lists you haven't edited update by themselves; in your own comps.txt, lines starting with > under a comp are its how to play.

## 2.6.61
- Default comps list updated from HSReplay (14 December): Elemental Living Azerite and Murloc APM lead the S tier; new A comps Undead APM, Elemental Deathrattle and Demon Self Damage. Lists you haven't edited update by themselves.
- The "Start with Windows" option is gone. If you had it on, the app still starts with Windows; turn that off in Task Manager > Startup apps.

## 2.6.60
- Duos: the partner board saved for a game is again their board when their last fight started. Before, tokens summoned during the fight (with the dead minions gone) could replace it.

## 2.6.59
- Rally is now shown like in the game: a golden lightning bolt between the Attack and Health gems.

## 2.6.58
- Hovering a minion on the stats page now also shows what it does: its card text, Deathrattle included (the golden text for golden minions).

## 2.6.57
- Saved game boards (GameExtras.json) and the card data are now saved safely: a crash or power cut while saving can no longer make all past boards disappear, or leave the overlay without card data until the next day.
- The battle simulator's debug files no longer pile up: only the newest 40 fights are kept.
- Starting the app while Hearthstone has been open for hours no longer loads the whole game log (up to 80 MB) into memory.
- Player names with non-Latin letters (e.g. Cyrillic) no longer get garbled when the app catches up on a long game log at start.
- Stats page and match history boards: Resilient minions show a purple shield badge on the right of the frame (games played from now on).
- Stats page boards: hover a minion to see it drawn big, with its exact Attack and Health (and base stats), tier, every keyword and its Dark Gifts.
- Windfury shows bright pale green gusts across the middle of the portrait, as in the game; Stealth is a grey haze.
- Every Divine Shield is now drawn as the same golden bubble: the pale blue "empowered" one is gone, as no card has a stronger shield.
- Reborn looks more like the game: a cyan glow round the rim with crackling energy reaching in from the edge, the middle of the portrait left clear.

## 2.6.56
- Pointing at Card pool or Reconnect no longer lights up the Tracking switch, and a click between the buttons no longer switches Tracking.
- Stats page and match history boards: keywords now look like they do in the game. Divine Shield is a golden bubble over the whole minion (pale blue when empowered), Taunt a stone shield with a metal rim, Reborn a ghostly blue glow, Venomous a little green vial and Poisonous a green drop at the bottom of the portrait (they used to be hidden under the attack gem). New games also show Windfury (wind swirling round the minion) and Stealth (a smoky, darkened portrait).

## 2.6.55
- The Discoveries menu is now called "Card pool": its button next to Tracking and Reconnect has a book icon and lights up gold like the menu's frame.
- Card pool, Types column: this lobby's tribes come first; the other tribes are listed under "Not in this lobby".

## 2.6.54
- Discoveries: hover a card to see it big beside it, and its golden copy after a moment, like in the game's own minion pool.
- Discoveries, Darkmoon prizes tab: playing Silas Darkmoon, the line under the tabs shows the turn, how many turns until the next prize (and on which turn), and how many prizes you got so far and the tier of the last ones offered.

## 2.6.53
- New "Discoveries" menu: a big window over the game, laid out like its own minion pool, with tabs for Timewarps, Quests, Buddies, Trinkets and Darkmoon prizes. Groups on the left, tribe filters on the right, a search box, and the cards as the game draws them. Open and close it with the new Discoveries button next to Tracking and Reconnect. While it is open, the other panels step aside.
- Timewarps shows what this lobby's Timewarp shops can offer. The other tabs show every card of that kind and name the heroes that get them (E.T.C. buddies, Silas Darkmoon prizes, Marin and Buttons trinkets, Sire Denathrius quests). Play one of those heroes and the menu opens on its tab.
- The small Timewarp pool panel is gone: Timewarps live in the Discoveries menu now.

## 2.6.52
- Timewarp pool: now sits on the right, just under the minion tier buttons (moved once back to this spot). While it is open, panels it covers step aside, like they do for the minion list.

## 2.6.51
- The Timewarp pool panel is now on by default, and this update switches it on once for everyone. Turn it off with its ✕ or in the ⚙ menu.
- Timewarp pool: starts folded to its title bar (click the title to open or fold it), slimmer rows in the minion list's look (hover one to see the card), and a search box that looks through Minor and Major together.

## 2.6.50
- New "Timewarp pool" panel: the Timewarped minions this lobby's Timewarp shop can offer, with Minor (tier 3) and Major (tier 5) tabs, grouped by tribe. Hover one to see the card. Off at first: switch it on in the ⚙ menu or in Settings > Overlays, and move or resize it in Move & resize like the other panels.

## 2.6.49
- Reconnect: pressing it again while it is still blocking ended the block early, so pressing it a few times in a row skipped nothing. Extra presses are now ignored until the block is over. Press it once and wait about 10 seconds.

## 2.6.48
- Reconnect works again. Hearthstone moved its game servers to a new port on 8 December, so Reconnect blocked nothing and the fight went on. It now blocks the game server itself, whatever port it uses. Battle.net stays connected.

## 2.6.47
- The comps panel only follows your board in the shop. During a fight (also your Duos teammate's) the comp shown no longer jumps around.
- Duos fight results on the stats page are right now: a fight where nobody took damage was often saved as a win (or a loss), because the hero on each side changes when the teammates' boards come in. Fights with no damage now count as ties.
- Default comps list updated from HSReplay (8 December): Wintergrasp Ghoul is now a key minion in Undead Overflow; Nonchalant Napper a key minion and Gorloc Gardener a new add-on in Demon APM Shop Buff. Lists you haven't edited update by themselves.

## 2.6.46
- Stats page and Session: the last fight's opponent was saved as Bartender Bob instead of their hero, in solo and Duos. It now saves the real hero (older games show "Opponent"). The opponent boards panel shows the right hero too.
- Duos: your teammate's board is now saved from their own fights, so the stats page shows it without opening their board in the game. Before, their board could even be saved as yours when they fought last.
- Each Scam panel tab (Scam, Spell power, Economy) has its own "Add to tracked": that tab's minions join My minions and get the gold star in Bob's shop.

## 2.6.45
- After Reconnect, the opponents' boards and the battle odds are still there. The game starts the match over in its log when it rejoins, so the app keeps what it had seen and puts it back.
- Reconnect blocks can now be as short as 1 second. The game retries every 5 seconds, so a block of up to 5 seconds rejoins after 5 seconds, and the default 8-10 seconds rejoins after 10.
- Session panel: a game whose new MMR reached the game minutes late showed +0, and Current kept the rating from before that game. Both now update when the rating comes in.
- The tribes strip sometimes showed only 3 of the lobby's 5 tribes (and no left-out tribes) for the whole game. It now shows all 5 as soon as they are known.
- The Scam panel has tabs: Scam, Spell power (minions that make Tavern spells give more, like Shoalfin Mystic and Enchanted Sentinel) and Economy (gold, free or cheaper Refreshes, discounts and free Bounties, like Accord-o-Tron, Crooked Banker and Sky Admiral Rogers; Duos ones in Duos games). It remembers the last tab.

## 2.6.44
- Reconnect no longer crashes the game. It blocked all of Hearthstone's traffic, which also cut its Battle.net connection, and the game gave up with an error. Now only the connection to the game server is cut, so the game rejoins the fight.
- "Admin" button next to Reconnect: reopens the app as admin (Windows asks once), so Reconnect works without asking each time. It hides once the app runs as admin.
- The Tracking switch is smaller, and Reconnect and Admin now match its look: a round icon, a title with a short caption, and a coloured glow when you point at them.

## 2.6.43
- New "Reconnect" button next to the Tracking switch: cuts the game's connection so Hearthstone rejoins and skips the fight, the way HsReconnectTool does. It blocks the game in Windows Firewall for a random 8-10 seconds (change the shortest and longest block in Settings, Hearthstone), or, if the firewall rule can't be made, closes the game's connections. Windows asks for admin each time you press it.

## 2.6.42
- Duos battle odds: when a second board comes into the fight, the odds are worked out again for the whole fight from its start (as HDT does), not from the minions still standing. They showed 99% win for a fight HDT put at 48%.
- Battle odds panel laid out like HDT's: average damage boxes on both sides, LETHAL, WIN, TIE, LOSS and LETHAL in the middle with the likeliest one lit, and the status bar under the odds.
- The damage range is now the middle 80% of simulated fights (as in HDT), not the single smallest and biggest hit.

## 2.6.41
- Minion list: the search box sat under the turn counter, away from the list, when the tier buttons are on the right half of the screen. It now sits on top of the list.

## 2.6.40
- Minion list: an "All" button next to tiers 1-7 lists every tier at once, grouped by tier, so "All" + Battlecry shows every Battlecry minion in the lobby.
- Minion list: a search box above the list finds minions and spells by name or card text ("taunt", "gain divine") across all tiers. Esc clears it, a second Esc gives the keyboard back to the game.
- Minion list: a filter now stays on when you switch tiers, and each tier button shows how many minions match it (tiers with none fade out).
- The ALL, NEUTRAL and SPELL filter buttons now have pictures, like the tribes.

## 2.6.39
- Player MMRs: a player who is not on the leaderboard could show "?" instead of "<8000", and the Duos teammate's label could go missing. A wrong name from the game log (the ghost "Kel'Thuzad", or one name on two players) no longer takes the place of the real one.
- The turn counter called the first Timewarp "Major Timewarp"; it now says "Minor Timewarp".
- Battle odds: under WIN and LOSS you now see the smallest and biggest damage of all simulated fights, under the average.
- Battle odds: when the boards could not be read as a fight started, the odds and notes of the fight before stayed up (like "board from 2 turns ago" for an opponent you had just fought). The app now reads again, and never shows the old fight as the new one.
- Match history: games showed no MMR change, because the new rating reaches the game only minutes after a game ends. The app now keeps watching for 5 minutes and fills it in.

## 2.6.38
- Comps: minions you add with "+ Add minions" or take out with ✕ now count for that game only. Your comps list file is no longer changed, so the next game starts from your list as it is.

## 2.6.37
- Comps: HSReplay's list of 5 December. Menagerie no longer lists Magicfin Mycologist as an add-on; every other comp is unchanged. An untouched comps list updates by itself.
- Move & resize: every box now has a handle on its bottom-right corner. Drag it out to make the panel bigger, in to make it smaller, like a window. Before, only scrolling over a box resized it, and dragging the corner did nothing.
- Battle odds: the damage cap is now applied to each simulated fight. Before, only the average was cut at the cap, so in the early turns the "avg dmg" and lethal odds could be too high.
- Updates: an automatic update now waits until the game you just finished is saved (that takes until your new rating arrives). Before, an update right after a game could lose that game from the match history.
- Updates: if an update fails halfway, the old files are put back, so the app still starts.
- Duos: the Partner gifts panel and your partner's Dark Gift count now notice when you look at your teammate's board. Without HDT they never did.
- Games, the match history and your comps list are saved through a temporary file, so a crash while saving can no longer leave them cut off.
- Shop stars: the app's log now records every shop (with each minion's card id, so golden copies show) and how many of its minions are tracked, so a missing star can be told apart from a shop with nothing tracked in it.

## 2.6.36
- Counters: new game-style icons. Each is a medallion with a bevelled gold rim and a glassy centre: violet spark for tavern spells, blue spellbook for spells cast, teal arrows for free refreshes, a gold coin for gold next turn, and card or tribe art for Blood Gem, Growing Ooze and the tribes. Numbers are white with a dark outline, on a dark stone pill with a thin gold edge.
- Counters: "Spells cast" shows only when a card of yours grows with it (Abyssal Bruiser, Faceless Converter, Fire-Forged Evoker, Photobomber, Spellbound Soul, Ucha the Mighty, Thaumaturgy, Ensorcelled Fungus, Vash'jir Anemone, Spell Siphon), on the board, in hand or as a trinket. Its tooltip names the card.
- Battle odds count secrets: Akazamzarak's (and any other) secrets and this season's Secret Deity. Before, no secrets were sent at all, so traps never went off and no Deity ever woke up mid-fight. One lost "100%" against Akazamzarak replays as 0% with his two secrets counted; boards with a big Deity went from about 12% to over 99%.
- Duos: when the other team's second board comes in, the odds are now worked out again straight away. Before, the app waited for the board to settle, and a short fight could be over by then: the odds stayed at "100%" against an empty board.
- Battle odds also get Deathrattles triggered and golden minions played this game, spells and cards played this turn, Mrrgltons, back-to-back casts, Tasty Lobster, trinket counters and quests in progress.
- Battle odds with Mechs: a Magnetic minion that had other Magnetics on it before you magnetized it now brings their effects along (Deathrattles, Divine Shield, Reborn...). Before, only the last Magnetic's effect counted, so stacked Mech builds were underrated or overrated, by up to 13 points in a test fight.

## 2.6.35
- Battle odds with Aberrations: the simulator now gets how many cards you have discarded this game, the Growing Ooze buff and your spell count. Before they counted as 0, so boards with Tainted Tormentor, Timewarped Converter, Timewarped Replicator, Growing Ooze or Faceless Converter were badly underrated (one of your fights showed 2% to win; with the discards counted it is 77%).
- Battle odds also get: your Pirate buffs, the Undead Attack bonus, Eternal Knights that died, Beetle, Volumizer, Whelp, Astral Automaton, Flourishing Frostling, Haunted Carapace and San'layn Scribe counters, and gold spent (Malorne). Before, all were 0, so minions summoned during a fight (Undead, Beetles, Whelps, Automatons...) came out too small.
- Battle odds now know your hero power: whether you used it this turn, what it holds (Embrace Your Rage's minion, Reborn Rites' target, Lock and Load's minion, and the numbers other hero powers count) and whether it is locked. Before, every hero power counted as empty.
- Rarer counters reach the battle odds too: Pirates played and summoned, Beasts summoned, Magnetizes, Battlecries triggered, minions that died last fight, Choral Mrrrglr's buff, Deep Blue Crooners and Goldrinn's own buff. Gold spent (Malorne), tavern spells, Volumizer and Flourishing Frostling now come from the counters the game itself shows, which are the correct ones.

## 2.6.34
- Comps: a minion of the comp you have gets its tick straight away, also when it is still in your hand and when it is an add-on or one of My minions (before, only minions on the board counted, and add-ons and My minions sometimes stayed unticked).

## 2.6.33
- Tracking switch: a third bigger, and it sits just below the leaderboard, lined up with it, whatever the window size (it could drift to the right in wide windows).
- Counters: Growing Ooze. Once you have discarded one (or have one in hand), the counter shows what the next discard gives your minions and Deity (+2/+1 more for each one discarded this game); hover it for how many you have discarded.

## 2.6.32
- Shop tags: the pins sit right over the middle of each card (the spacing between them was a little too small, so they drifted off towards the sides). If you had not moved them yourself, this fixes itself.
- Tracking: the "TRACKING" text is now a proper "Tracking" switch (bottom left): a dark pill with the gold star, ON / OFF and a slider, glowing gold while on. It turns the tracking of your minions on or off: the gold stars in Bob's shop on the pinned comp's minions (and the scam minions, if added). On by default.
- Scam panel: "Add to tracked" adds the lobby's scam minions to your tracked minions (My minions and the stars); it is the only scam switch now.

## 2.6.31
- Shop tags: the gold star pin is bigger, the star sits exactly in the middle, and its point is longer, reaching down to the minion.
- Track scam: while it is on, the lobby's scam minions also show under "My minions" of every comp (marked "Scam", not saved: they go when Track goes off).
- Track scam: the button beside Bob's shop is replaced by a "TRACKING: [on]" / "TRACKING: [off]" text at the bottom left, next to your name. Click it to switch; it shows all game. Move or resize it in Move & resize. The Scam panel's button is now called "Add to tracked" ("In tracked" while on) and does the same.

## 2.6.30
- Scam: a "Track scam" button beside Bob's shop (shop phase only): one click puts a star on the lobby's scam minions in the shop, also with no comp pinned. Off by default. The Scam panel's title bar has the same button ("Track"). Move or hide the button in Move & resize.
- Shop tags: one gold star marker for every minion worth buying (key, add-on, your own minions, tracked scam), easy to spot whatever theme you use.

## 2.6.29
- Shop tags: fixed tags sitting half a slot to the right when Bob's shop also offered a tavern spell.
- Comps search: searching for a minion that is already in the comp now says so, instead of "no minion matches".

## 2.6.28
- Comps: fixed clicks in the comps panel (adding minions, opening the pool) not working after you had used the search box.
- Comps: minions you add go to the comp's own "My minions" list, with no key/add-on choice. In Bob's shop they get a "Mine" tag.
- Faster start: the app no longer freezes for a few seconds after it starts while it connects to the game. The panels can be clicked right away.

## 2.6.27
- Comps: "+ Add minions" has a search box. Type part of a name to search this game's pool across all tiers; Enter adds the top match, Esc clears it. Click back in the game to give the keyboard back.
- Comps: adding a minion to a comp while none is pinned pins that comp, so its minions get tagged in Bob's shop straight away (before, nothing was tagged until you pinned it).
- Comps: "Replace with my board" and "Edit list" are gone (one click on Replace overwrote a comp's minions, your own edits included).
- Every panel with a title bar (Scam, Comps, Match history, Partner's Dark Discovery) has a ✕ to hide it.
- Player MMRs: a player whose name the game had not loaded yet got no label for the whole game. The app now keeps looking, and shows "?" until it finds the name.
- Battle odds: bigger and wider, with the average damage right under WIN (dealt when you win) and LOSS (taken when you lose).
- Every overlay hides as soon as Hearthstone is not the window in front, also when one of the app's own windows is. The tools and saved-games windows no longer stay on top of other apps.

## 2.6.26
- Hide any overlay right where it is: in Move & resize every box has a "Hide" button on its top-right corner. Hidden overlays are listed under "Hidden" in the Move & resize bar; click one to bring it back (the ⚙ menu tiles still work too).
- "Hide all" in the ⚙ menu clears the screen in one click, leaving only the ⚙ button. "Show all" brings back exactly the overlays it hid.
- Fixed: building the app from source failed because of the build-check tools added in 2.6.24.

## 2.6.25
- Pin a comp (the pin on its row in the comps panel): it goes to the top of the list for this game, also when the panel is folded.
- Edit a comp from the panel: ✕ takes a minion out, "+ Add minions" opens this lobby's minion pool by tavern tier; click one to add it as a key minion or an add-on (saved in your comps list).
- Shop tags: while a comp is pinned, its minions get a gold tag ("Key" or "Add-on") when they show up in Bob's shop. On/off as "Shop tags" in the menu; line them up with the shop in Move & resize (drag a sample tag, scroll to resize).

## 2.6.24
- No changes in the app: developer notes (DEVELOPMENT.md) and build tools added to the repository.

## 2.6.23
- Fixed comps that sometimes could not be clicked: a faded-out panel (e.g. the Scam list stepping aside for the comps) still lay invisibly over them and took the clicks. Hidden panels no longer catch clicks.
- Comps show their tribe first, e.g. "Undead - Overflow" (mixed comps keep their name).

## 2.6.22
- Spirit of the Beast (Goldrinn, Elder Moonbeast): shown in the Counters with the Beast icon, and the battle odds now count it (it was left at 0).

## 2.6.21
- Counters now sit by default in the empty stone panel right of your hero power (above the gold), wrapping to fit it. Your old spot is reset once.
- The Blood Gem counter only shows once gems are bigger than +1/+1.
- Comps show at least 8 comps without clicking: lower tiers fill in when there are fewer S and A comps.

## 2.6.20
- When Hearthstone runs in a window smaller than the screen, the whole overlay shrinks with it: every panel keeps its place and size relative to the game (Settings → Look: "Shrink with the game window").
- Every panel can be resized with the mouse wheel in Move & resize mode: fixed the minion list (its list took the wheel), and the menu button and the anomaly icon can now be resized too. Reset positions also resets their sizes.

## 2.6.19
- Comps show S and A tiers by default (best fit to your board first); B tier opens from the line below.
- New Counters panel, a small strip of icons with numbers (hover one for its name): Blood Gem size, tavern spell power, free refreshes, gold next turn, Elemental and Pirate buffs and spells cast. Only the ones in play show (Blood Gem whenever Quilboar are in the lobby).
- The Scam panel no longer covers the comps: by default it sits below them, and it steps aside while the comps are over it.

## 2.6.18
- The MMR and level labels on the leaderboard hide while the game's Guide (journal) is open.
- Comps updated (3 December): new S comps Demons APM Shop Buff and APM Murlocs; Menagerie back in A; Eclectic Lightfang in B.

## 2.6.17
- The golden card on hover now shows (it was an empty space).
- A card preview no longer stays on screen when the panel redraws under the mouse.

## 2.6.16
- The Scam panel sits in the right-hand column (below the comps).
- Hovering a minion in the Scam panel, a comp's cards or the minion list shows the whole card; stay on it a moment and the golden version shows beside it (for every minion, including older ones like Brann).

## 2.6.15
- Minion list: a "Scam" group at the top with the Venomous / Poisonous minions, the ones that give it, and Leeroy (they stay in their tribe too). Also a filter.

## 2.6.15
- New "Scam" panel: the Venomous / Poisonous minions in this lobby, the ones that give it, Leeroy and Heroic Underdog, by tier. Movable; on/off in the in-game menu.

## 2.6.14
- The turn counter, minion list, comps, Team MMR, tribes and anomaly stay on screen during fights.
- Comps: a quick second click (or a double click) no longer closes the comp the first click opened.

## 2.6.13
- Battle odds take the damage cap into account (Solo: 5 damage on turns 1-3, 10 on turns 4-7, 15 from turn 8, none once four players are left; Duos: 15 until two teams are left), so lethal only counts against a hero at or under the cap.
- Duos: no odds are shown during a fight until every board in it has been seen ("Waiting for the second board..."); then they appear.

## 2.6.12
- Panels react to a click straight away: moving onto a comp (or any panel) and clicking at once no longer clicks the game instead.
- At the start of a season, player and team MMRs are marked "last season" (and greyed out): Blizzard's leaderboard lists hardly anyone yet, so the only ratings there are from last season.
- The minion list opens on top of the other panels; panels it would cover step aside while it is open.
- The tribe tiles follow the theme (favourites in its accent colour, the others with a light rim and a soft glow).

## 2.6.11
- Panels are no longer all stacked on the left: comps go back to the right, match history to the left, and they can be moved again ("Move overlays").
- The Team MMR panel follows the theme.
- "Panels in one column" (Settings, Look) is now off by default; when on, dragging any of its panels moves the whole column.
- Duos odds: a teammate board last seen in an earlier turn no longer counts as up to date (it has grown since). The odds show as a bound (≤ / ≥) and are worked out again when that board comes in.

## 2.6.10
- Grotto reworked: deep blue-green stone with a softer turquoise, darker sidebar and raised cards.
- Midnight is now graphite grey instead of pure black and white.

## 2.6.9
- In the shop, the last fight's odds stay as a small bar at the top and open when you hover it.

## 2.6.8
- Fixed: choosing the Grotto or Midnight theme did nothing (and logged an error).

## 2.6.7
- Comps updated to HSReplay's new list (2 December): S Undead Overflow; A Goldrinn, Quilboar Keyword/End of Turn, Nether Drake, Ooze; B tier added. Your list updates too unless you edited it.
- Themes: Classic (gold), Grotto (cave teal) and Midnight (black and white), for the overlays and the settings window (Settings, Look).
- The battle odds move below the enemy board while it shows, instead of being covered.
- The minion list buttons no longer shift when the Timewarp line appears.
- A long comps list (A comps opened) scrolls instead of running off the screen.
- The lobby's anomaly: a purple hexagon after the tribe strip (hover it for the card), and a short banner at the start of the game saying what it does. Can be turned off in the in-game menu.
- New comps lists from updates reach you automatically, as long as you have not edited your list.

## 2.6.6
- The app is now called Bob's Grotto (shortcuts are renamed too). Settings and history stay as they are.
- Comps: clicking a comp opens its minions (clicks were lost before); "more comps for this lobby" lists the A tier ones too.
- Update check no longer stops at "GitHub is limiting requests": it then checks GitHub's release page instead.

## 2.6.5
- Share your comps list with a friend: Settings, Overlays, Top compositions: "Share as file" / "Import file", or "Copy" / "Paste" (e.g. through Discord).
- A rating of 0 (start of a season) shows as 0 instead of a dash; right after a game the current rating shows "…" until the new one arrives.
- Minions on the boards look closer to the game: bevelled frame, health drop, the picture fills the oval; bigger and less cramped.
- Battle odds count the minions in your hand (Choral / Timewarped Mrrrglr, Diremuck Forager and other hand-buff murlocs were simulated with an empty hand).
- Comps show their key minions and add-ons, from HSReplay.net's comp guides (S and A tiers).
- Battle odds sit at the very top of the screen. After a fight, move the mouse to the top to see your odds again; or set them to always open (in-game menu, "Odds always open").
- Click a comp to see its key minions; a comp without any gets a "Use my board" button that saves your board as its key minions.

## 2.6.4
- Top compositions are back, from your own list (the current S and A comps), editable (Settings, Overlays, "Edit comps list").
- Only S comps show at first; once your board points somewhere, the comps it fits come first, and A comps show when no S comp fits.
- The turn counter shows when the next Timewarp opens (gold the turn before).
- The board at the top is a little see-through.
- The in-game menu is tidier: on/off tiles in two columns, a big Move button, Duos options only in Duos.
- Minion list: clicking the tier buttons quickly no longer makes the panel jump.
- Minions have a thinner, darker frame, so it no longer looks like a Divine Shield.

## 2.6.3
- The board at the top keeps the same size for every player.

## 2.6.2
- Hovering an enemy shows their board in a band across the top of the screen (in Duos the whole team), easier to read.
- Settings window reorganised: overlays grouped by when you see them, each with its own size; new Look page.
- Updates: "Check now" answers straight away ("You have the latest version"), and you can read what's new.

## 2.6.0
- Panels only show when they are useful (menu, shop, combat) and fade in and out.
- Left-hand panels line up in one column.
- One overall size, panel opacity, and a glass style.
- Match history shows hero art and placement colours.

## 2.5.13
- Your Solo and Duos rating is read from the game again.

## 2.5.11
- Match history follows the Solo/Duos choice in the game's menu.

## 2.5.8
- Minion list: every tier is ready before you click, pictures are saved on your PC, smooth scrolling.

## 2.5.3
- Duos battle odds no longer show a false 100% when a board was never seen; they update when it appears.

## 2.5.2
- Updates can be installed during a match; boards and odds are kept.

## 2.5.0
- Battle odds, using Firestone's battle simulator.
