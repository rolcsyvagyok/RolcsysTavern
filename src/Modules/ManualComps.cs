using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BGCompanion;

/// <summary>
/// The top compositions, written by hand (the app downloads none). They live in
/// %AppData%\RolcsysTavern\comps.txt, one comp per line, which can be edited in Notepad:
/// <code>S | Undead | APM Undead | Key minion, Another key minion</code>
/// Key minions are matched by their English card name; a comp without any still shows (by tribe).
/// </summary>
public static class ManualComps
{
	private const string DefaultList =
		"# Top compositions: tier | tribe | name | key minions | add-ons (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. Lines starting with > under a comp are its \"how to play\". The tracker re-reads this file when it changes.\r\n" +
		"# Source: HSReplay.net Battlegrounds comps (https://hsreplay.net/battlegrounds/comps/), tiers, cards and how to play as of 30 December 2026.\r\n" +
		"S | Demon | Shop Buff Demons | Nonchalant Napper, Balinda Stonehearth, Devilish Distractor, Batty Terrorguard | Twisted Wrathguard, Brann Bronzebeard, Tichondrius, Gorloc Gardener, Proud Privateer, Sky Admiral Rogers, Dream Inquisitor, Ashen Corruptor\r\n" +
		"> Make spells with a taunted Nonchalant Napper (or Sky Admiral Rogers + Proud Privateer). Buff the shop with Balinda Stonehearth + Devilish Distractor (or Dream Inquisitor + Ashen Corruptor), then let Batty Terrorguard eat it. Gorloc Gardener or Brann give more spells; Twisted Wrathguard or Tichondrius hold you until Terrorguard.\r\n" +
		"> Commit when: early Napper, a shop buff and Batty Terrorguard.\r\n" +
		"S | Murloc | APM | Gorloc Gardener, Brann Bronzebeard, Young Murk-Eye, Ambitious Recruit, Choral Mrrrglr | Diremuck Forager, Costume Enthusiast, Bubble Gunner, Shamanic Tidecaller, Greymist Infiltrator, Drakkari Enchanter, Primitive Painter\r\n" +
		"> Brann Bronzebeard + Gorloc Gardener give endless gold; early on, get a Brann's Blessing for a fight from Greymist Infiltrator. Hold with Primitive Painter, then scale with Young Murk-Eye + Ambitious Recruit, keeping in hand only the murlocs you want (Flighty Scout, Costume Enthusiast).\r\n" +
		"> Commit when: Brann + Gorloc Gardener.\r\n" +
		"S | Quilboar | Keywords | Sanguine Refiner, Temple Keeper, Voidtouched Geopriestess, Brutal Bristlethorn | Prickly Piper, Redtusk Thornraiser, Sanguine Champion, Efficient Engineer, Drakkari Enchanter, Earthsong Shaman\r\n" +
		"> Grow your Blood Gems with Prickly Piper, Sanguine Refiner, Sanguine Champion or by cycling Fearless Foodie. Voidtouched Geopriestess is very strong: any taunt spell gives the whole board 2 gems. Give Earthsong Shaman keywords: taunt is easy, divine shield from Hog Watcher, the rest from Temple Keeper. Drakkari Enchanter doubles end of turn; Efficient Engineer triggers the Shaman.\r\n" +
		"> Commit when: gem scaling (Sanguine Refiner) + Voidtouched Geopriestess.\r\n" +
		"A | Demon | Self Damage | Ashen Corruptor, Tichondrius, Nonchalant Napper, Dream Inquisitor | Malchezaar, Prince of Dance, Wrath Weaver, Efficient Engineer, Drakkari Enchanter, Batty Terrorguard\r\n" +
		"> Get Tichondrius early with a damage rewinder (Ashen Corruptor). Nonchalant Napper makes spells and Dream Inquisitor turns them into damage to your hero. Drakkari Enchanter and Efficient Engineer scale Tichondrius further; Malchezaar adds gold and damage.\r\n" +
		"> Commit when: Tichondrius + a damage rewinder (Ashen Corruptor) + a damage dealer (Dream Inquisitor).\r\n" +
		"A | Undead | APM Undead | Handless Forsaken, Forsaken Weaver, Proud Privateer, Sky Admiral Rogers | Brann Bronzebeard, Gorloc Gardener\r\n" +
		"> Sky Admiral Rogers + Proud Privateer give the gold; Gorloc Gardener and Brann help and can go once more undead are in. Cycle every free card (Tavern Tempest) to stay infinite, then scale undead attack with bounties and Forsaken Weaver. Play many golden reborn Handless Forsaken.\r\n" +
		"> Commit when: Sky Admiral Rogers + Proud Privateer + Forsaken Weaver.\r\n" +
		"A | Elemental | Deathrattle | Titus Rivendare, Effusive Dancer, Land Upheaver, Gentle Djinni, Monstrous Macaw | Crafty Cookfire, Desert Duelist\r\n" +
		"> Gentle Djinni + Titus Rivendare make elementals (Monstrous Macaw triggers the Djinni too). Land Upheaver adds lots of stats; reborn it with Effusive Dancer's spell or by cycling Thunder Knight. Crafty Cookfire makes the core elementals golden.\r\n" +
		"> Commit when: Land Upheaver + Gentle Djinni + Titus Rivendare.\r\n" +
		"A | Elemental | Living Azerite | Leyline Surfacer, Balinda Stonehearth, Brann Bronzebeard, Living Azerite | Sky Admiral Rogers, Wildfire Elemental, Proud Privateer, Titus Rivendare\r\n" +
		"> Living Azerite buffs the shop; Sky Admiral Rogers + Proud Privateer help cast many spells. Cash in by making many Arcane Absorption (Leyline Surfacer's spell) with Brann and reborns, doubled by Balinda Stonehearth. Wildfire Elemental is the best one to buff.\r\n" +
		"> Commit when: Brann + Living Azerite + good gold.\r\n" +
		"A | Aberration | Ooze | Shambling Shadowfiend, Faceless Necromancer, Underrot Infestor, Titus Rivendare, Ominous Ooze | Merciless Warden, Tainted Tormentor, Sickly Ooze\r\n" +
		"> Ominous Ooze + Titus Rivendare make many Growing Oozes; Faceless Necromancer reborns the Ominous Ooze. Discard the oozes with Shambling Shadowfiend. Underrot Infestor and Tainted Tormentor are the aberrations to buff.\r\n" +
		"> Commit when: Ominous Ooze + Shambling Shadowfiend.\r\n" +
		"A | Undead | Overflow | Catacomb Crasher, Titus Rivendare, Scaretaker, Wintergrasp Ghoul, Monstrous Macaw | Thundering Abomination, Balinda Stonehearth\r\n" +
		"> Stack deathrattles on one undead with Scaretaker (Balinda doubles it), then trigger it with Monstrous Macaw. Catacomb Crasher and Thundering Abomination grow for each overflowed card; Titus doubles it. Advanced: with a midgame Wintergrasp Ghoul, put the deathrattles on the Ghoul for many Tomb Turning spells; Mummifier and Maw Caster reuse Scaretaker.\r\n" +
		"> Commit when: Scaretaker + Catacomb Crasher, or Wintergrasp Ghoul + Titus Rivendare.\r\n" +
		"A | Any | Menagerie | Brann Bronzebeard, Balinda Stonehearth, Gatekeeper Amalgam | Felfire Conjurer, Ribbiting Magician, Flying Monkey\r\n" +
		"> Cast spells on Gatekeeper Amalgam to buff one minion of each type. Balinda Stonehearth doubles it; Brann gives more spells and gold. With Y'Shaarj as the Deity, a reborn Amalgam is strong.\r\n" +
		"> Commit when: Gatekeeper Amalgam + Balinda or spell power (Felfire Conjurer).\r\n" +
		"B | Dragon | Battlecries | Draconic Warden, Twilight Traverser, Brann Bronzebeard, Kalecgos, Arcane Aspect | Amber Guardian, Ignition Specialist, Persistent Poet\r\n" +
		"> With Brann Bronzebeard, each battlecry you play makes Kalecgos, Arcane Aspect give all your dragons +6/+6, so trigger as many as you can. Once set up, cycle only the best battlecries (Tavern Tempest, Draconic Warden).\r\n" +
		"> Commit when: Kalecgos, Arcane Aspect + Brann Bronzebeard.\r\n" +
		"B | Dragon | Dragonstorm | Drakkari Enchanter, Efficient Engineer, Felfire Conjurer, Scaled Sovereign, Twilight Traverser | Ignition Specialist\r\n" +
		"> Felfire Conjurer grows your spell power and Twilight Traverser makes dragons; Drakkari Enchanter doubles both, and Efficient Engineer on the Traverser makes even more. When everything is in place, spend those dragons on activating Scaled Sovereign as often as you can each turn.\r\n" +
		"> Commit when: Drakkari Enchanter + Twilight Traverser + Efficient Engineer (good economy and triples).\r\n" +
		"B | Any | Eclectic Lightfang | Drakkari Enchanter, Efficient Engineer, Eclectic Musician | Blade Collector, Defense Mechanism\r\n" +
		"> Eclectic Musician grows all your tribes at end of turn and Drakkari Enchanter doubles it. Roll for many Efficient Engineers to trigger the Musician again.\r\n" +
		"> Commit when: Eclectic Musician + Drakkari Enchanter or Efficient Engineer.\r\n" +
		"B | Beast | Goldrinn | Titus Rivendare, Banana Slamma, Sewer Lord, Goldrinn, the Great Wolf, Monstrous Macaw | Sewer Rat, Manasaber, Headhunter Gryphon\r\n" +
		"> Trigger Goldrinn, the Great Wolf again and again with Monstrous Macaw and Titus Rivendare, then let Sewer Lord summon beasts that get the buff. Banana Slamma multiplies their attack to beat big minions. Headhunter Gryphon gives beasts and helps your economy.\r\n" +
		"> Commit when: Goldrinn, the Great Wolf + Monstrous Macaw or Titus Rivendare.\r\n" +
		"B | Elemental | Keyword | Temple Keeper, Desert Duelist | Mantid Queen, Leeroy the Reckless, Effusive Dancer, Brutal Bristlethorn, Wave Watcher, Crafty Cookfire, Wildfire Elemental\r\n" +
		"> Scale with Desert Duelist in the midgame: every taunt spell you buy gives the board +6/+6. Put keywords on your best minions with Temple Keeper and Brutal Bristlethorn, then add Mantid Queen and Leeroy the Reckless over time.\r\n" +
		"> Commit when: Desert Duelist + a keyword source (Temple Keeper).\r\n" +
		"B | Beast | Moonbeast | Banana Slamma, Sewer Lord, Balinda Stonehearth, Flying Monkey, Elder Moonbeast | Titus Rivendare, Manasaber\r\n" +
		"> Flying Monkey makes bananas. Cast your spells on Elder Moonbeast with Balinda Stonehearth to buff your beasts. Sewer Lord summons beasts in the fight and Banana Slamma multiplies their attack.\r\n" +
		"> Commit when: Flying Monkey + Elder Moonbeast.\r\n" +
		"B | Dragon | Nether Drake | Nether Drake, Drakkari Enchanter, Efficient Engineer | Ignition Specialist, Twilight Traverser\r\n" +
		"> Find a Nether Drake early. Drakkari Enchanter doubles its scaling, and Efficient Engineer triggers it as many extra times as you can manage.\r\n" +
		"> Commit when: Nether Drake + Drakkari Enchanter or Efficient Engineer.\r\n" +
		"B | Quilboar | End of Turn | Young Murk-Eye, Sanguine Champion, Drakkari Enchanter, Earthsong Shaman, Temple Keeper | Efficient Engineer, Voidtouched Geopriestess, Brann Bronzebeard\r\n" +
		"> Young Murk-Eye + Sanguine Champion grow your Blood Gems, and Earthsong Shaman casts many of them at end of turn; Drakkari Enchanter doubles both. Give the Shaman keywords with Temple Keeper and trigger it again with Efficient Engineer.\r\n" +
		"> Commit when: Drakkari Enchanter + Earthsong Shaman + gem scaling (Sanguine Champion).\r\n" +
		"B | Murloc | Squirky Scholar | Drakkari Enchanter, Balinda Stonehearth, Bloodfin Scholar, Squirky | Efficient Engineer, Deepwater Chieftain\r\n" +
		"> Get a Deepwater clan spell in hand from Deepwater Chieftain and let Squirky buff it every turn. Bloodfin Scholar casts it at end of turn; Balinda Stonehearth and Drakkari Enchanter double that.\r\n" +
		"> Commit when: Bloodfin Scholar + Squirky.\r\n" +
		"B | Pirate | APM Bounties | Sky Admiral Rogers, Proud Privateer, Wizened Captain, Brann Bronzebeard | Gunpowder Courier, Timecap'n Hooktail, Freedom Fighter\r\n" +
		"> Sky Admiral Rogers + Proud Privateer give endless gold, and Brann Bronzebeard helps you get started. Wizened Captain scales with every spell you cast.\r\n" +
		"> Commit when: endless gold from Sky Admiral Rogers + Proud Privateer.\r\n" +
		"B | Dragon | APM Evoker | Persistent Poet, Fire-forged Evoker, Sky Admiral Rogers, Proud Privateer | Amber Guardian, Brann Bronzebeard\r\n" +
		"> Fire-forged Evoker grows with each spell cast, and the spells are bounties from Sky Admiral Rogers + Proud Privateer. You need endless gold: Brann Bronzebeard can help, and cycle every cheap card (Sellemental). Keep Persistent Poet on board so the Evoker's stats stay; Amber Guardian gives the Evoker a permanent divine shield.\r\n" +
		"> Commit when: Fire-forged Evoker + Sky Admiral Rogers + Proud Privateer.\r\n" +
		"B | Mech | Divine Shield | Balinda Stonehearth, Surging Sanctifier, Light Generator, Defense Mechanism, Deflect-o-Bot | Divine Sparkbot, Rescue Bot, Hammer Hero\r\n" +
		"> Light Generator with many divine shields raises your spells' attack, which makes Sanctify stronger. Cast targeted spells on Surging Sanctifier to get many Sanctifies; Balinda Stonehearth doubles the scaling. The best mechs to grow are Deflect-o-Bot and Defense Mechanism with an Annoy-o-Module attached.\r\n" +
		"> Commit when: Surging Sanctifier + Light Generator.\r\n";

	/// <summary>The default list of 2.6.64 to 2.6.67.</summary>
	private const string DefaultList2664 =
		"# Top compositions: tier | tribe | name | key minions | add-ons (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. Lines starting with > under a comp are its \"how to play\". The tracker re-reads this file when it changes.\r\n" +
		"# Source: HSReplay.net Battlegrounds comps (https://hsreplay.net/battlegrounds/comps/), tiers, cards and how to play as of 22 December 2026.\r\n" +
		"S | Demon | Shop Buff Demons | Nonchalant Napper, Balinda Stonehearth, Devilish Distractor, Batty Terrorguard | Twisted Wrathguard, Brann Bronzebeard, Tichondrius, Gorloc Gardener, Proud Privateer, Sky Admiral Rogers, Dream Inquisitor, Ashen Corruptor\r\n" +
		"> Make spells with a taunted Nonchalant Napper (or Sky Admiral Rogers + Proud Privateer). Buff the shop with Balinda Stonehearth + Devilish Distractor (or Dream Inquisitor + Ashen Corruptor), then let Batty Terrorguard eat it. Gorloc Gardener or Brann give more spells; Twisted Wrathguard or Tichondrius hold you until Terrorguard.\r\n" +
		"> Commit when: early Napper, a shop buff and Batty Terrorguard.\r\n" +
		"S | Murloc | APM | Gorloc Gardener, Brann Bronzebeard, Young Murk-Eye, Ambitious Recruit, Choral Mrrrglr | Diremuck Forager, Costume Enthusiast, Bubble Gunner, Shamanic Tidecaller, Greymist Infiltrator, Drakkari Enchanter, Primitive Painter\r\n" +
		"> Brann Bronzebeard + Gorloc Gardener give endless gold; early on, get a Brann's Blessing for a fight from Greymist Infiltrator. Hold with Primitive Painter, then scale with Young Murk-Eye + Ambitious Recruit, keeping in hand only the murlocs you want (Flighty Scout, Costume Enthusiast).\r\n" +
		"> Commit when: Brann + Gorloc Gardener.\r\n" +
		"S | Quilboar | Keywords | Sanguine Refiner, Temple Keeper, Voidtouched Geopriestess, Brutal Bristlethorn | Prickly Piper, Redtusk Thornraiser, Sanguine Champion, Efficient Engineer, Drakkari Enchanter, Earthsong Shaman\r\n" +
		"> Grow your Blood Gems with Prickly Piper, Sanguine Refiner, Sanguine Champion or by cycling Fearless Foodie. Voidtouched Geopriestess is very strong: any taunt spell gives the whole board 2 gems. Give Earthsong Shaman keywords: taunt is easy, divine shield from Hog Watcher, the rest from Temple Keeper. Drakkari Enchanter doubles end of turn; Efficient Engineer triggers the Shaman.\r\n" +
		"> Commit when: gem scaling (Sanguine Refiner) + Voidtouched Geopriestess.\r\n" +
		"A | Demon | Self Damage | Ashen Corruptor, Tichondrius, Nonchalant Napper, Dream Inquisitor | Malchezaar, Prince of Dance, Wrath Weaver, Efficient Engineer, Drakkari Enchanter, Batty Terrorguard\r\n" +
		"> Get Tichondrius early with a damage rewinder (Ashen Corruptor). Nonchalant Napper makes spells and Dream Inquisitor turns them into damage to your hero. Drakkari Enchanter and Efficient Engineer scale Tichondrius further; Malchezaar adds gold and damage.\r\n" +
		"> Commit when: Tichondrius + a damage rewinder (Ashen Corruptor) + a damage dealer (Dream Inquisitor).\r\n" +
		"A | Undead | APM Undead | Handless Forsaken, Forsaken Weaver, Proud Privateer, Sky Admiral Rogers | Brann Bronzebeard, Gorloc Gardener\r\n" +
		"> Sky Admiral Rogers + Proud Privateer give the gold; Gorloc Gardener and Brann help and can go once more undead are in. Cycle every free card (Tavern Tempest) to stay infinite, then scale undead attack with bounties and Forsaken Weaver. Play many golden reborn Handless Forsaken.\r\n" +
		"> Commit when: Sky Admiral Rogers + Proud Privateer + Forsaken Weaver.\r\n" +
		"A | Elemental | Deathrattle | Titus Rivendare, Effusive Dancer, Land Upheaver, Gentle Djinni, Monstrous Macaw | Crafty Cookfire, Desert Duelist\r\n" +
		"> Gentle Djinni + Titus Rivendare make elementals (Monstrous Macaw triggers the Djinni too). Land Upheaver adds lots of stats; reborn it with Effusive Dancer's spell or by cycling Thunder Knight. Crafty Cookfire makes the core elementals golden.\r\n" +
		"> Commit when: Land Upheaver + Gentle Djinni + Titus Rivendare.\r\n" +
		"A | Elemental | Living Azerite | Leyline Surfacer, Balinda Stonehearth, Brann Bronzebeard, Living Azerite | Sky Admiral Rogers, Wildfire Elemental, Proud Privateer, Titus Rivendare\r\n" +
		"> Living Azerite buffs the shop; Sky Admiral Rogers + Proud Privateer help cast many spells. Cash in by making many Arcane Absorption (Leyline Surfacer's spell) with Brann and reborns, doubled by Balinda Stonehearth. Wildfire Elemental is the best one to buff.\r\n" +
		"> Commit when: Brann + Living Azerite + good gold.\r\n" +
		"A | Aberration | Ooze | Shambling Shadowfiend, Faceless Necromancer, Underrot Infestor, Titus Rivendare, Ominous Ooze | Merciless Warden, Tainted Tormentor, Sickly Ooze\r\n" +
		"> Ominous Ooze + Titus Rivendare make many Growing Oozes; Faceless Necromancer reborns the Ominous Ooze. Discard the oozes with Shambling Shadowfiend. Underrot Infestor and Tainted Tormentor are the aberrations to buff.\r\n" +
		"> Commit when: Ominous Ooze + Shambling Shadowfiend.\r\n" +
		"A | Undead | Overflow | Catacomb Crasher, Titus Rivendare, Scaretaker, Wintergrasp Ghoul, Monstrous Macaw | Thundering Abomination, Balinda Stonehearth\r\n" +
		"> Stack deathrattles on one undead with Scaretaker (Balinda doubles it), then trigger it with Monstrous Macaw. Catacomb Crasher and Thundering Abomination grow for each overflowed card; Titus doubles it. Advanced: with a midgame Wintergrasp Ghoul, put the deathrattles on the Ghoul for many Tomb Turning spells; Mummifier and Maw Caster reuse Scaretaker.\r\n" +
		"> Commit when: Scaretaker + Catacomb Crasher, or Wintergrasp Ghoul + Titus Rivendare.\r\n" +
		"A | Any | Menagerie | Brann Bronzebeard, Balinda Stonehearth, Gatekeeper Amalgam | Felfire Conjurer, Ribbiting Magician, Flying Monkey\r\n" +
		"> Cast spells on Gatekeeper Amalgam to buff one minion of each type. Balinda Stonehearth doubles it; Brann gives more spells and gold. With Y'Shaarj as the Deity, a reborn Amalgam is strong.\r\n" +
		"> Commit when: Gatekeeper Amalgam + Balinda or spell power (Felfire Conjurer).\r\n";

	/// <summary>The default list of 2.6.62 and 2.6.63.</summary>
	private const string DefaultList2662 =
		"# Top compositions: tier | tribe | name | key minions | add-ons (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. Lines starting with > under a comp are its \"how to play\". The tracker re-reads this file when it changes.\r\n" +
		"# Source: HSReplay.net Battlegrounds comps (https://hsreplay.net/battlegrounds/comps/), tiers, cards and how to play as of 17 December 2026.\r\n" +
		"S | Demon | Shop Buff Demons | Nonchalant Napper, Balinda Stonehearth, Devilish Distractor, Batty Terrorguard | Twisted Wrathguard, Brann Bronzebeard, Tichondrius, Gorloc Gardener, Proud Privateer, Sky Admiral Rogers, Dream Inquisitor, Ashen Corruptor\r\n" +
		"> Make spells with a taunted Nonchalant Napper (or Sky Admiral Rogers + Proud Privateer). Buff the shop with Balinda Stonehearth + Devilish Distractor (or Dream Inquisitor + Ashen Corruptor), then let Batty Terrorguard eat it. Gorloc Gardener or Brann give more spells; Twisted Wrathguard or Tichondrius hold you until Terrorguard.\r\n" +
		"> Commit when: early Napper, a shop buff and Batty Terrorguard.\r\n" +
		"S | Murloc | APM | Gorloc Gardener, Brann Bronzebeard, Young Murk-Eye, Ambitious Recruit, Choral Mrrrglr | Diremuck Forager, Costume Enthusiast, Bubble Gunner, Shamanic Tidecaller, Greymist Infiltrator, Drakkari Enchanter, Primitive Painter\r\n" +
		"> Brann Bronzebeard + Gorloc Gardener give endless gold; early on, get a Brann's Blessing for a fight from Greymist Infiltrator. Hold with Primitive Painter, then scale with Young Murk-Eye + Ambitious Recruit, keeping in hand only the murlocs you want (Flighty Scout, Costume Enthusiast).\r\n" +
		"> Commit when: Brann + Gorloc Gardener.\r\n" +
		"A | Demon | Self Damage | Ashen Corruptor, Tichondrius, Nonchalant Napper, Dream Inquisitor | Malchezaar, Prince of Dance, Wrath Weaver, Efficient Engineer, Drakkari Enchanter, Batty Terrorguard\r\n" +
		"> Get Tichondrius early with a damage rewinder (Ashen Corruptor). Nonchalant Napper makes spells and Dream Inquisitor turns them into damage to your hero. Drakkari Enchanter and Efficient Engineer scale Tichondrius further; Malchezaar adds gold and damage.\r\n" +
		"> Commit when: Tichondrius + a rewinder (Ashen Corruptor, Soul Rewinder) + a damage dealer (Dream Inquisitor).\r\n" +
		"A | Undead | APM Undead | Handless Forsaken, Forsaken Weaver, Proud Privateer, Sky Admiral Rogers | Brann Bronzebeard, Gorloc Gardener\r\n" +
		"> Sky Admiral Rogers + Proud Privateer give the gold; Gorloc Gardener and Brann help and can go once more undead are in. Cycle every free card (Tavern Tempest) to stay infinite, then scale undead attack with bounties and Forsaken Weaver. Play many golden reborn Handless Forsaken.\r\n" +
		"> Commit when: Sky Admiral Rogers + Proud Privateer + Forsaken Weaver.\r\n" +
		"A | Elemental | Deathrattle | Titus Rivendare, Effusive Dancer, Land Upheaver, Gentle Djinni, Monstrous Macaw | Crafty Cookfire, Desert Duelist\r\n" +
		"> Gentle Djinni + Titus Rivendare make elementals (Monstrous Macaw triggers the Djinni too). Land Upheaver adds lots of stats; reborn it with Effusive Dancer's spell or by cycling Thunder Knight. Crafty Cookfire makes the core elementals golden.\r\n" +
		"> Commit when: Land Upheaver + Gentle Djinni + Titus Rivendare.\r\n" +
		"A | Quilboar | Keywords | Sanguine Refiner, Earthsong Shaman, Temple Keeper, Voidtouched Geopriestess, Brutal Bristlethorn | Prickly Piper, Redtusk Thornraiser, Sanguine Champion, Efficient Engineer, Drakkari Enchanter\r\n" +
		"> Grow your Blood Gems with Prickly Piper, Sanguine Refiner, Sanguine Champion or by cycling Fearless Foodie. Voidtouched Geopriestess is very strong: any taunt spell gives the whole board 2 gems. Give Earthsong Shaman keywords: taunt is easy, divine shield from Hog Watcher, the rest from Temple Keeper. Drakkari Enchanter doubles end of turn; Efficient Engineer triggers the Shaman.\r\n" +
		"> Commit when: gem scaling (Sanguine Refiner) + Voidtouched Geopriestess.\r\n" +
		"A | Elemental | Living Azerite | Leyline Surfacer, Balinda Stonehearth, Brann Bronzebeard, Living Azerite | Sky Admiral Rogers, Wildfire Elemental, Proud Privateer, Titus Rivendare\r\n" +
		"> Living Azerite buffs the shop; Sky Admiral Rogers + Proud Privateer help cast many spells. Cash in by making many Arcane Absorption (Leyline Surfacer's spell) with Brann and reborns, doubled by Balinda Stonehearth. Wildfire Elemental is the best one to buff.\r\n" +
		"> Commit when: Brann + Living Azerite + good gold.\r\n" +
		"A | Aberration | Ooze | Shambling Shadowfiend, Faceless Necromancer, Underrot Infestor, Titus Rivendare, Ominous Ooze | Merciless Warden, Tainted Tormentor, Sickly Ooze\r\n" +
		"> Ominous Ooze + Titus Rivendare make many Growing Oozes; Faceless Necromancer reborns the Ominous Ooze. Discard the oozes with Shambling Shadowfiend. Underrot Infestor and Tainted Tormentor are the aberrations to buff.\r\n" +
		"> Commit when: Ominous Ooze + Shambling Shadowfiend.\r\n" +
		"A | Undead | Overflow | Catacomb Crasher, Titus Rivendare, Scaretaker, Wintergrasp Ghoul, Monstrous Macaw | Thundering Abomination, Balinda Stonehearth\r\n" +
		"> Stack deathrattles on one undead with Scaretaker (Balinda doubles it), then trigger it with Monstrous Macaw. Catacomb Crasher and Thundering Abomination grow for each overflowed card; Titus doubles it. Advanced: with a midgame Wintergrasp Ghoul, put the deathrattles on the Ghoul for many Tomb Turning spells; Mummifier and Maw Caster reuse Scaretaker.\r\n" +
		"> Commit when: Scaretaker + Catacomb Crasher, or Wintergrasp Ghoul + Titus Rivendare.\r\n" +
		"A | Any | Menagerie | Brann Bronzebeard, Balinda Stonehearth, Gatekeeper Amalgam | Felfire Conjurer, Ribbiting Magician, Flying Monkey\r\n" +
		"> Cast spells on Gatekeeper Amalgam to buff one minion of each type. Balinda Stonehearth doubles it; Brann gives more spells and gold. With Y'Shaarj as the Deity, a reborn Amalgam is strong.\r\n" +
		"> Commit when: Gatekeeper Amalgam + Balinda or spell power (Felfire Conjurer).\r\n";

	/// <summary>The default list of 2.6.61.</summary>
	private const string DefaultList2661 =
		"# Top compositions: tier | tribe | name | key minions | add-ons (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. The tracker re-reads this file when it changes.\r\n" +
		"# Source: HSReplay.net Battlegrounds comps (https://hsreplay.net/battlegrounds/comps/), tiers and cards as of 14 December 2026.\r\n" +
		"S | Elemental | Living Azerite | Leyline Surfacer, Balinda Stonehearth, Brann Bronzebeard, Living Azerite | Sky Admiral Rogers, Wildfire Elemental, Proud Privateer, Titus Rivendare\r\n" +
		"S | Murloc | APM | Gorloc Gardener, Brann Bronzebeard, Young Murk-Eye, Ambitious Recruit, Choral Mrrrglr | Diremuck Forager, Costume Enthusiast, Bubble Gunner, Shamanic Tidecaller, Greymist Infiltrator, Drakkari Enchanter, Primitive Painter\r\n" +
		"A | Demon | Self Damage | Ashen Corruptor, Tichondrius, Nonchalant Napper, Dream Inquisitor | Malchezaar, Prince of Dance, Wrath Weaver, Efficient Engineer, Drakkari Enchanter, Batty Terrorguard\r\n" +
		"A | Undead | APM Undead | Handless Forsaken, Forsaken Weaver, Proud Privateer, Sky Admiral Rogers | Brann Bronzebeard, Gorloc Gardener\r\n" +
		"A | Elemental | Deathrattle | Titus Rivendare, Effusive Dancer, Land Upheaver, Gentle Djinni, Monstrous Macaw | Crafty Cookfire, Desert Duelist\r\n" +
		"A | Quilboar | Keywords | Sanguine Refiner, Earthsong Shaman, Temple Keeper, Voidtouched Geopriestess, Brutal Bristlethorn | Prickly Piper, Redtusk Thornraiser, Sanguine Champion, Efficient Engineer, Drakkari Enchanter\r\n" +
		"A | Aberration | Ooze | Shambling Shadowfiend, Faceless Necromancer, Underrot Infestor, Titus Rivendare, Ominous Ooze | Merciless Warden, Tainted Tormentor, Sickly Ooze\r\n" +
		"A | Demon | Shop Buff Demons | Nonchalant Napper, Balinda Stonehearth, Devilish Distractor, Batty Terrorguard | Twisted Wrathguard, Brann Bronzebeard, Tichondrius, Gorloc Gardener, Proud Privateer, Sky Admiral Rogers, Dream Inquisitor, Ashen Corruptor\r\n" +
		"A | Undead | Overflow | Catacomb Crasher, Titus Rivendare, Scaretaker, Wintergrasp Ghoul, Monstrous Macaw | Thundering Abomination, Balinda Stonehearth\r\n" +
		"A | Any | Menagerie | Brann Bronzebeard, Balinda Stonehearth, Gatekeeper Amalgam | Felfire Conjurer, Ribbiting Magician, Flying Monkey\r\n";

	/// <summary>The default list of 2.6.47 to 2.6.60.</summary>
	private const string DefaultList2647 =
		"# Top compositions: tier | tribe | name | key minions | add-ons (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. The tracker re-reads this file when it changes.\r\n" +
		"# Source: HSReplay.net Battlegrounds comps (https://hsreplay.net/battlegrounds/comps/), tiers and cards as of 8 December 2026.\r\n" +
		"S | Undead | Overflow | Titus Rivendare, Catacomb Crasher, Scaretaker, Wintergrasp Ghoul | Thundering Abomination, Balinda Stonehearth, Monstrous Macaw\r\n" +
		"S | Demon | APM Shop Buff | Batty Terrorguard, Ashen Corruptor, Dream Inquisitor, Sky Admiral Rogers, Proud Privateer, Nonchalant Napper | Twisted Wrathguard, Brann Bronzebeard, Tichondrius, Gorloc Gardener\r\n" +
		"S | Murloc | APM Murlocs | Primitive Painter, Gorloc Gardener, Brann Bronzebeard | Diremuck Forager, Costume Enthusiast, Bubble Gunner, Shamanic Tidecaller, Choral Mrrrglr, Greymist Infiltrator\r\n" +
		"A | Beast | Goldrinn | Titus Rivendare, Banana Slamma, Sewer Lord, Goldrinn, the Great Wolf, Monstrous Macaw | Sewer Rat, Manasaber, Headhunter Gryphon\r\n" +
		"A | Quilboar | Keyword / End of Turn | Drakkari Enchanter, Efficient Engineer, Sanguine Refiner, Earthsong Shaman, Temple Keeper | Sanguine Champion, Prickly Piper, Redtusk Thornraiser, Voidtouched Geopriestess\r\n" +
		"A | Dragon | Nether Drake | Nether Drake, Drakkari Enchanter, Efficient Engineer | Ignition Specialist, Twilight Traverser\r\n" +
		"A | Aberration | Ooze | Titus Rivendare, Underrot Infestor, Shambling Shadowfiend, Faceless Necromancer, Ominous Ooze | Tainted Tormentor, Merciless Warden, Sickly Ooze\r\n" +
		"A | Any | Menagerie | Balinda Stonehearth, Gatekeeper Amalgam, Brann Bronzebeard | Felfire Conjurer, Ribbiting Magician, Flying Monkey\r\n" +
		"B | Dragon | Dragonstorm | Drakkari Enchanter, Efficient Engineer, Felfire Conjurer, Scaled Sovereign, Twilight Traverser | Ignition Specialist\r\n" +
		"B | Pirate | APM Bounties | Sky Admiral Rogers, Proud Privateer, Wizened Captain, Brann Bronzebeard | Gunpowder Courier, Timecap'n Hooktail, Freedom Fighter\r\n" +
		"B | Dragon | APM Evoker | Persistent Poet, Fire-forged Evoker, Sky Admiral Rogers, Proud Privateer | Amber Guardian, Brann Bronzebeard\r\n" +
		"B | Any | Eclectic Lightfang | Drakkari Enchanter, Efficient Engineer, Eclectic Musician | Blade Collector, Defense Mechanism\r\n" +
		"B | Mech | Divine Shield | Balinda Stonehearth, Surging Sanctifier, Light Generator, Defense Mechanism, Deflect-o-Bot | Divine Sparkbot, Rescue Bot, Hammer Hero\r\n";

	/// <summary>The default list of 2.6.37 to 2.6.46.</summary>
	private const string DefaultList2637 =
		"# Top compositions: tier | tribe | name | key minions | add-ons (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. The tracker re-reads this file when it changes.\r\n" +
		"# Source: HSReplay.net Battlegrounds comps (https://hsreplay.net/battlegrounds/comps/), tiers and cards as of 5 December 2026.\r\n" +
		"S | Undead | Overflow | Titus Rivendare, Catacomb Crasher, Scaretaker | Thundering Abomination, Wintergrasp Ghoul, Balinda Stonehearth, Monstrous Macaw\r\n" +
		"S | Demon | APM Shop Buff | Batty Terrorguard, Ashen Corruptor, Dream Inquisitor, Sky Admiral Rogers, Proud Privateer | Twisted Wrathguard, Nonchalant Napper, Brann Bronzebeard, Tichondrius\r\n" +
		"S | Murloc | APM Murlocs | Primitive Painter, Gorloc Gardener, Brann Bronzebeard | Diremuck Forager, Costume Enthusiast, Bubble Gunner, Shamanic Tidecaller, Choral Mrrrglr, Greymist Infiltrator\r\n" +
		"A | Beast | Goldrinn | Titus Rivendare, Banana Slamma, Sewer Lord, Goldrinn, the Great Wolf, Monstrous Macaw | Sewer Rat, Manasaber, Headhunter Gryphon\r\n" +
		"A | Quilboar | Keyword / End of Turn | Drakkari Enchanter, Efficient Engineer, Sanguine Refiner, Earthsong Shaman, Temple Keeper | Sanguine Champion, Prickly Piper, Redtusk Thornraiser, Voidtouched Geopriestess\r\n" +
		"A | Dragon | Nether Drake | Nether Drake, Drakkari Enchanter, Efficient Engineer | Ignition Specialist, Twilight Traverser\r\n" +
		"A | Aberration | Ooze | Titus Rivendare, Underrot Infestor, Shambling Shadowfiend, Faceless Necromancer, Ominous Ooze | Tainted Tormentor, Merciless Warden, Sickly Ooze\r\n" +
		"A | Any | Menagerie | Balinda Stonehearth, Gatekeeper Amalgam, Brann Bronzebeard | Felfire Conjurer, Ribbiting Magician, Flying Monkey\r\n" +
		"B | Dragon | Dragonstorm | Drakkari Enchanter, Efficient Engineer, Felfire Conjurer, Scaled Sovereign, Twilight Traverser | Ignition Specialist\r\n" +
		"B | Pirate | APM Bounties | Sky Admiral Rogers, Proud Privateer, Wizened Captain, Brann Bronzebeard | Gunpowder Courier, Timecap'n Hooktail, Freedom Fighter\r\n" +
		"B | Dragon | APM Evoker | Persistent Poet, Fire-forged Evoker, Sky Admiral Rogers, Proud Privateer | Amber Guardian, Brann Bronzebeard\r\n" +
		"B | Any | Eclectic Lightfang | Drakkari Enchanter, Efficient Engineer, Eclectic Musician | Blade Collector, Defense Mechanism\r\n" +
		"B | Mech | Divine Shield | Balinda Stonehearth, Surging Sanctifier, Light Generator, Defense Mechanism, Deflect-o-Bot | Divine Sparkbot, Rescue Bot, Hammer Hero\r\n";

	/// <summary>The default list of 2.6.18 to 2.6.36.</summary>
	private const string DefaultList2618 =
		"# Top compositions: tier | tribe | name | key minions | add-ons (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. The tracker re-reads this file when it changes.\r\n" +
		"# Source: HSReplay.net Battlegrounds comps (https://hsreplay.net/battlegrounds/comps/), tiers and cards as of 3 December 2026.\r\n" +
		"S | Undead | Overflow | Titus Rivendare, Catacomb Crasher, Scaretaker | Thundering Abomination, Wintergrasp Ghoul, Balinda Stonehearth, Monstrous Macaw\r\n" +
		"S | Demon | APM Shop Buff | Batty Terrorguard, Ashen Corruptor, Dream Inquisitor, Sky Admiral Rogers, Proud Privateer | Twisted Wrathguard, Nonchalant Napper, Brann Bronzebeard, Tichondrius\r\n" +
		"S | Murloc | APM Murlocs | Primitive Painter, Gorloc Gardener, Brann Bronzebeard | Diremuck Forager, Costume Enthusiast, Bubble Gunner, Shamanic Tidecaller, Choral Mrrrglr, Greymist Infiltrator\r\n" +
		"A | Beast | Goldrinn | Titus Rivendare, Banana Slamma, Sewer Lord, Goldrinn, the Great Wolf, Monstrous Macaw | Sewer Rat, Manasaber, Headhunter Gryphon\r\n" +
		"A | Quilboar | Keyword / End of Turn | Drakkari Enchanter, Efficient Engineer, Sanguine Refiner, Earthsong Shaman, Temple Keeper | Sanguine Champion, Prickly Piper, Redtusk Thornraiser, Voidtouched Geopriestess\r\n" +
		"A | Dragon | Nether Drake | Nether Drake, Drakkari Enchanter, Efficient Engineer | Ignition Specialist, Twilight Traverser\r\n" +
		"A | Aberration | Ooze | Titus Rivendare, Underrot Infestor, Shambling Shadowfiend, Faceless Necromancer, Ominous Ooze | Tainted Tormentor, Merciless Warden, Sickly Ooze\r\n" +
		"A | Any | Menagerie | Balinda Stonehearth, Gatekeeper Amalgam, Brann Bronzebeard | Felfire Conjurer, Magicfin Mycologist, Ribbiting Magician, Flying Monkey\r\n" +
		"B | Dragon | Dragonstorm | Drakkari Enchanter, Efficient Engineer, Felfire Conjurer, Scaled Sovereign, Twilight Traverser | Ignition Specialist\r\n" +
		"B | Pirate | APM Bounties | Sky Admiral Rogers, Proud Privateer, Wizened Captain, Brann Bronzebeard | Gunpowder Courier, Timecap'n Hooktail, Freedom Fighter\r\n" +
		"B | Dragon | APM Evoker | Persistent Poet, Fire-forged Evoker, Sky Admiral Rogers, Proud Privateer | Amber Guardian, Brann Bronzebeard\r\n" +
		"B | Any | Eclectic Lightfang | Drakkari Enchanter, Efficient Engineer, Eclectic Musician | Blade Collector, Defense Mechanism\r\n" +
		"B | Mech | Divine Shield | Balinda Stonehearth, Surging Sanctifier, Light Generator, Defense Mechanism, Deflect-o-Bot | Divine Sparkbot, Rescue Bot, Hammer Hero\r\n";

	/// <summary>The default list of 2.6.7 to 2.6.17.</summary>
	private const string DefaultList267 =
		"# Top compositions: tier | tribe | name | key minions | add-ons (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. The tracker re-reads this file when it changes.\r\n" +
		"# Source: HSReplay.net Battlegrounds comps (https://hsreplay.net/battlegrounds/comps/), tiers and cards as of 2 December 2026.\r\n" +
		"S | Undead | Overflow | Titus Rivendare, Catacomb Crasher, Scaretaker | Thundering Abomination, Wintergrasp Ghoul, Balinda Stonehearth, Monstrous Macaw\r\n" +
		"A | Beast | Goldrinn | Titus Rivendare, Banana Slamma, Sewer Lord, Goldrinn, the Great Wolf, Monstrous Macaw | Sewer Rat, Manasaber, Headhunter Gryphon\r\n" +
		"A | Quilboar | Keyword / End of Turn | Drakkari Enchanter, Efficient Engineer, Sanguine Refiner, Earthsong Shaman, Temple Keeper | Sanguine Champion, Prickly Piper, Redtusk Thornraiser, Voidtouched Geopriestess\r\n" +
		"A | Dragon | Nether Drake | Nether Drake, Drakkari Enchanter, Efficient Engineer | Ignition Specialist, Twilight Traverser\r\n" +
		"A | Aberration | Ooze | Titus Rivendare, Underrot Infestor, Shambling Shadowfiend, Faceless Necromancer, Ominous Ooze | Tainted Tormentor, Merciless Warden, Sickly Ooze\r\n" +
		"B | Dragon | Dragonstorm | Drakkari Enchanter, Efficient Engineer, Felfire Conjurer, Scaled Sovereign, Twilight Traverser | Ignition Specialist\r\n" +
		"B | Pirate | APM Bounties | Sky Admiral Rogers, Proud Privateer, Wizened Captain, Brann Bronzebeard | Gunpowder Courier, Timecap'n Hooktail, Freedom Fighter\r\n" +
		"B | Dragon | APM Evoker | Persistent Poet, Fire-forged Evoker, Sky Admiral Rogers, Proud Privateer | Amber Guardian, Brann Bronzebeard\r\n" +
		"B | Mech | Divine Shield | Balinda Stonehearth, Surging Sanctifier, Light Generator, Defense Mechanism, Deflect-o-Bot | Divine Sparkbot, Rescue Bot, Hammer Hero\r\n";

	/// <summary>The default list of 2.6.5 and 2.6.6.</summary>
	private const string DefaultList265 =
		"# Top compositions: tier | tribe | name | key minions | add-ons (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. The tracker re-reads this file when it changes.\r\n" +
		"# Source: HSReplay.net Battlegrounds comps (https://hsreplay.net/battlegrounds/comps/), tiers and cards as of December 2026.\r\n" +
		"S | Undead | APM Undead | Handless Forsaken, Sky Admiral Rogers, Proud Privateer, Forsaken Weaver, Snazzy Phantom | Enterprising Escapee, Brann Bronzebeard\r\n" +
		"S | Elemental | Living Azerite | Living Azerite, Leyline Surfacer, Balinda Stonehearth, Kelp Keeper, Brann Bronzebeard | Felboar, Sky Admiral Rogers, Proud Privateer, Wildfire Elemental\r\n" +
		"S | Quilboar | APM Shop Buff | Felboar, Balinda Stonehearth, Brann Bronzebeard | Hot-Air Surveyor, Sky Admiral Rogers, Proud Privateer, Twisted Wrathguard, Victorious Geomant, Enterprising Escapee, Gatekeeper Amalgam, Devilish Distractor\r\n" +
		"S | Murloc | Keyword Murlocs | Hackerfin, Bile Spitter, Sewer Escapee, Kelp Keeper, Brann Bronzebeard | Young Murk-Eye, Bubble Gunner, Gormling Gourmet\r\n" +
		"S | Beast | Tasty Lobstah | Titus Rivendare, Tasty Lobster, Headhunter Gryphon, Deathstrider | Sin'dorei Straight Shot, Lurking Lionfish, Hoarding Hyena\r\n" +
		"A | Mech | APM Magnetic | Polarizing Beatboxer, Sky Admiral Rogers, Proud Privateer, Auto Reveille, Spark Snapper | Drone Duplicator, Enterprising Escapee, Brann Bronzebeard\r\n" +
		"A | Undead | Attack Scaling | Handless Forsaken, Mummifier, Drustfallen Butcher, Dead Bellringer, Snazzy Phantom | Eternal Summoner, Titus Rivendare, Deathly Striker, Friendly Geist, Barrier Banshee\r\n" +
		"A | Beast | Leviathan | Banana Slamma, Lurking Leviathan, Sewer Lord, Headhunter Gryphon | Ravaging Scorpid\r\n" +
		"A | Any | Menagerie | Hot-Air Surveyor, Balinda Stonehearth, Gatekeeper Amalgam, Brann Bronzebeard | Felboar, Felfire Conjurer, Magicfin Mycologist, Dark Puppeteer, Victorious Geomant, Enterprising Escapee\r\n" +
		"A | Demon | Self Damage | Ashen Corruptor, Balinda Stonehearth, Eredar Escapist, Devilish Distractor, Brann Bronzebeard | Tichondrius, Malchezaar, Prince of Dance, Wrath Weaver\r\n" +
		"A | Demon | Shop Buff Demons | Felboar, Balinda Stonehearth, Imp-lusionist, Devilish Distractor | Insatiable Ur'zul, Soul Rewinder, Hot-Air Surveyor, Ashen Corruptor, Twisted Wrathguard, Brann Bronzebeard\r\n" +
		"A | Elemental | Unbound Tempest | Air Revenant, Unbound Tempest, Kelp Keeper, Brann Bronzebeard, Tavern Tempest | Living Azerite, Flaming Enforcer\r\n" +
		"A | Aberration | APM Deity | Sky Admiral Rogers, Proud Privateer, The Shadow of Doubt, Sha of Fear | Faceless Converter, Enterprising Escapee, Brann Bronzebeard\r\n" +
		"A | Beast | Beetles | Banana Slamma, Turquoise Skitterer, Headhunter Gryphon, Ravaging Scorpid | Forest Rover, Buzzing Vermin, Lurking Leviathan, Sewer Lord\r\n" +
		"A | Demon | Deathrattle Shop Buff | Titus Rivendare, Sacrificial Wrathguard, Imp-lusionist | Twisted Wrathguard, Balinda Stonehearth, Soulkeeping Jailer\r\n" +
		"A | Aberration | Deathrattle Spells | Titus Rivendare, Headhunter Gryphon, Deathstrider, Faceless Converter | Sin'dorei Straight Shot, Sky Admiral Rogers, Proud Privateer, Unwilling Slacker, N'raqi Sapper, The Shadow of Doubt, Nightmare Corroder\r\n" +
		"A | Murloc | Magicfin | Young Murk-Eye, Drakkari Enchanter, Felfire Conjurer, Magicfin Apprentice, Magicfin Mycologist, Brann Bronzebeard | Azsharan Cutlassier, Draconic Warden\r\n" +
		"A | Mech | Magnetics Spells | Utility Drone, Hot-Air Surveyor, Balinda Stonehearth, Glambot | Drakkari Enchanter, Victorious Geomant, Rescue Bot\r\n" +
		"A | Murloc | Venom Scam | Leeroy the Reckless, Bile Spitter, Sewer Escapee | Diremuck Forager, Heroic Underdog, Sky-hatch Runaway, Deadly Spore\r\n" +
		"A | Pirate | APM Golden | Sky Admiral Rogers, Hooktusk, Master Marauder, Enterprising Escapee | Blade Collector, Proud Privateer, Brann Bronzebeard\r\n" +
		"A | Quilboar | Gem Barrage | Razorfen Flapper, Trench Fighter | Titus Rivendare, Drakkari Enchanter, Felboar\r\n";

	/// <summary>The list 2.6.4 wrote (names only): replaced by the full one when it was never edited.</summary>
	private const string OldDefaultList =
		"# Top compositions: tier | tribe | name | key minions (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. The tracker re-reads this file when it changes.\r\n" +
		"S | Undead | APM Undead |\r\n" +
		"S | Elemental | Living Azerite | Living Azerite\r\n" +
		"S | Quilboar | APM Shop Buff |\r\n" +
		"S | Murloc | Keyword Murlocs |\r\n" +
		"S | Beast | Tasty Lobstah | Tasty Lobstah\r\n" +
		"A | Mech | APM Magnetic |\r\n" +
		"A | Undead | Attack Scaling |\r\n" +
		"A | Beast | Leviathan |\r\n" +
		"A | Any | Menagerie |\r\n" +
		"A | Demon | Self Damage |\r\n" +
		"A | Demon | Shop Buff Demons |\r\n" +
		"A | Elemental | Unbound Tempest | Unbound Tempest\r\n" +
		"A | Aberration | APM Deity |\r\n" +
		"A | Beast | Beetles |\r\n" +
		"A | Demon | Deathrattle Shop Buff |\r\n" +
		"A | Aberration | Deathrattle Spells |\r\n" +
		"A | Murloc | Magicfin | Magicfin\r\n" +
		"A | Mech | Magnetics Spells |\r\n" +
		"A | Murloc | Venom Scam |\r\n" +
		"A | Pirate | APM Golden |\r\n" +
		"A | Quilboar | Gem Barrage |\r\n";

	private static readonly Dictionary<string, int> Tribes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
	{
		{ "Beast", 20 }, { "Demon", 15 }, { "Dragon", 24 }, { "Elemental", 18 }, { "Mech", 17 }, { "Murloc", 14 },
		{ "Naga", 92 }, { "Pirate", 23 }, { "Quilboar", 43 }, { "Undead", 11 }, { "Aberration", 126 }
	};

	/// <summary>The comp's tribe as a word ("Undead"), or null for mixed comps.</summary>
	public static string TribeName(CompGuideInfo comp)
	{
		if (comp == null || comp.PrimaryTribe == 0)
		{
			return null;
		}
		foreach (var kv in Tribes)
		{
			if (kv.Value == comp.PrimaryTribe)
			{
				return kv.Key;
			}
		}
		return null;
	}

	/// <summary>How a comp is named on the panel: its tribe first ("Undead - Overflow").</summary>
	public static string DisplayName(CompGuideInfo comp)
	{
		string tribe = TribeName(comp);
		return tribe == null ? comp.Name : tribe + " - " + comp.Name;
	}

	/// <summary>
	/// How well a board fits a comp: each key minion on the board counts 3, each minion of the comp's tribe 1
	/// (a Menagerie counts the different tribes beyond two). 0 = nothing points to it yet.
	/// </summary>
	public static int Fit(CompGuideInfo comp, List<BoardMinion> board)
	{
		if (board == null || board.Count == 0)
		{
			return 0;
		}
		int score = 3 * comp.Core.Count(dbf => board.Any(m => m.Dbf == dbf));
		string tribe = Tribes.FirstOrDefault(t => t.Value == comp.PrimaryTribe && comp.PrimaryTribe > 0).Key;
		var races = board.Select(m => RolcsysBGHelper.Game.CardDb.ById(m.NormalId ?? m.CardId)?.Races ?? new string[0]).ToList();
		if (tribe != null)
		{
			score += races.Count(r => r.Any(x => string.Equals(x, tribe, StringComparison.OrdinalIgnoreCase) || x == "ALL"));
		}
		else if (comp.Name.IndexOf("Menagerie", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			int distinct = races.SelectMany(r => r).Where(x => x != "ALL" && x != "INVALID").Distinct().Count();
			score += Math.Max(0, distinct - 2);
		}
		return score;
	}

	public static string FilePath => Path.Combine(Hearthstone_Deck_Tracker.Config.AppDataPath, "comps.txt");

	private static DateTime loadedStamp;

	private static int loadedCards = -1;

	private static List<CompGuideInfo> cached;

	private static DateTime lastCheck;

	public static List<CompGuideInfo> Load()
	{
		if (cached != null && (DateTime.UtcNow - lastCheck).TotalSeconds < 2.0)
		{
			return cached;
		}
		lastCheck = DateTime.UtcNow;
		try
		{
			if (!File.Exists(FilePath) || IsOldDefault(File.ReadAllText(FilePath)))
			{
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				File.WriteAllText(FilePath, DefaultList);
			}
			var stamp = File.GetLastWriteTimeUtc(FilePath);
			// Re-read when the file changes, once the card list has loaded (names become cards then), or when this
			// game's own edits change (a new game drops them).
			int cards = RolcsysBGHelper.Game.CardDb.Count;
			var edits = GameEdits;
			if (cached != null && stamp == loadedStamp && cards == loadedCards && edits.Count == loadedEdits)
			{
				return cached;
			}
			loadedStamp = stamp;
			loadedCards = cards;
			loadedEdits = edits.Count;
			cached = Parse(LinesWithGameEdits());
			Log.Core.Info($"comps: {cached.Count} from comps.txt");
			return cached;
		}
		catch (Exception ex)
		{
			Log.Core.Error("comps: reading comps.txt failed", ex);
			return cached;
		}
	}

	/// <summary>Goes up each time the list is read again (the comps panel redraws when it changes).</summary>
	public static int Version { get; private set; }

	/// <summary>The game the comp was pinned in: a pin lasts for that game only.</summary>
	private static long GameKey => Hearthstone_Deck_Tracker.API.Core.Game?.StartTime.Ticks ?? 0;

	/// <summary>The name of the comp pinned for this game ("the comp we go for"), or null.</summary>
	public static string PinnedName
	{
		get
		{
			var s = Settings.Instance;
			return !string.IsNullOrEmpty(s.pinnedComp) && s.pinnedCompGame == GameKey ? s.pinnedComp : null;
		}
	}

	/// <summary>The pinned comp as it is in the list now, or null.</summary>
	public static CompGuideInfo Pinned()
	{
		string name = PinnedName;
		return name == null ? null : Load()?.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
	}

	public static bool IsPinned(CompGuideInfo comp) => comp != null && string.Equals(comp.Name, PinnedName, StringComparison.OrdinalIgnoreCase);

	/// <summary>Pins a comp for this game (null unpins).</summary>
	public static void Pin(string compName)
	{
		var s = Settings.Instance;
		s.pinnedComp = compName ?? "";
		s.pinnedCompGame = compName == null ? 0 : GameKey;
		Settings.Save();
		Log.Core.Info(compName == null ? "comps: unpinned" : "comps: pinned " + compName);
	}

	/// <summary>
	/// Minions added or taken out from the comps panel, in order. They last for this game only and never change
	/// comps.txt (the owner's choice: the file is edited by hand only).
	/// </summary>
	private static readonly List<(string Comp, string Card, bool Add)> gameEdits = new List<(string, string, bool)>();

	private static long gameEditsKey;

	private static int loadedEdits = -1;

	/// <summary>This game's edits; a new game starts with none.</summary>
	private static List<(string Comp, string Card, bool Add)> GameEdits
	{
		get
		{
			if (gameEditsKey != GameKey)
			{
				gameEdits.Clear();
				gameEditsKey = GameKey;
			}
			return gameEdits;
		}
	}

	/// <summary>comps.txt as it is, with this game's edits applied on top.</summary>
	private static List<string> LinesWithGameEdits()
	{
		var lines = File.ReadAllLines(FilePath).ToList();
		foreach (var (comp, card, add) in GameEdits)
		{
			EditComp(lines, comp, Change(card, add, _ => { }));
		}
		return lines;
	}

	/// <summary>
	/// Adding goes to a comp's "my minions" (column 6), kept apart from the key minions and add-ons (the owner's
	/// choice: no key/add-on choice when adding by hand). Taking out removes it from all three.
	/// </summary>
	private static Action<List<string>, List<string>, List<string>> Change(string cardName, bool add, Action<bool> already)
	{
		return (core, addons, mine) =>
		{
			if (!add)
			{
				core.RemoveAll(n => Same(n, cardName));
				addons.RemoveAll(n => Same(n, cardName));
				mine.RemoveAll(n => Same(n, cardName));
				return;
			}
			bool there = core.Any(n => Same(n, cardName)) || addons.Any(n => Same(n, cardName));
			already(there);
			if (!there)
			{
				mine.RemoveAll(n => Same(n, cardName));
				mine.Add(cardName);
			}
		};
	}

	/// <summary>Adds a minion to a comp's "my minions" for this game.</summary>
	public static bool AddMinion(string compName, string cardName)
	{
		bool already = false;
		bool done = Edit(compName, cardName, true, b => already = b);
		Log.Core.Info(!done ? $"comps: {compName} is not in comps.txt, nothing changed"
			: already ? $"comps: {cardName} is already in {compName}" : $"comps: {cardName} added to {compName} (my minions, this game only)");
		return done && !already;
	}

	/// <summary>Takes a minion out of a comp (key minions, add-ons or my minions) for this game.</summary>
	public static bool RemoveMinion(string compName, string cardName)
	{
		bool done = Edit(compName, cardName, false, _ => { });
		Log.Core.Info(done ? $"comps: {cardName} taken out of {compName} (this game only)" : $"comps: {compName} is not in comps.txt, nothing changed");
		return done;
	}

	/// <summary>Checks the edit against the list as it is now, then keeps it for this game.</summary>
	private static bool Edit(string compName, string cardName, bool add, Action<bool> already)
	{
		Load();
		if (!File.Exists(FilePath))
		{
			return false;
		}
		bool there = false;
		if (!EditComp(LinesWithGameEdits(), compName, Change(cardName, add, b => { there = b; already(b); })))
		{
			return false;
		}
		if (!(add && there))
		{
			GameEdits.Add((compName, cardName, add));
			lastCheck = DateTime.MinValue;
		}
		return true;
	}

	private static bool Same(string a, string b)
	{
		if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		var ca = Find(a);
		var cb = Find(b);
		return ca != null && cb != null && ca.DbfId == cb.DbfId;
	}

	/// <summary>Rewrites one comp's line (tier | tribe | name | key minions | add-ons | my minions) in <paramref name="lines"/>.</summary>
	private static bool EditComp(List<string> lines, string compName, Action<List<string>, List<string>, List<string>> change)
	{
		for (int i = 0; i < lines.Count; i++)
		{
			string[] parts = lines[i].Split('|');
			if (lines[i].TrimStart().StartsWith("#") || parts.Length < 3 || !string.Equals(parts[2].Trim(), compName, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			var core = parts.Length > 3 ? Names(parts[3]).ToList() : new List<string>();
			var addons = parts.Length > 4 ? Names(parts[4]).ToList() : new List<string>();
			var mine = parts.Length > 5 ? Names(parts[5]).ToList() : new List<string>();
			change(core, addons, mine);
			// (An empty add-ons column is still written when there are "my minions", so they stay in column 6.)
			lines[i] = parts[0].Trim() + " | " + parts[1].Trim() + " | " + parts[2].Trim() + " | " + string.Join(", ", core)
				+ (addons.Count > 0 || mine.Count > 0 ? " | " + string.Join(", ", addons) : "")
				+ (mine.Count > 0 ? " | " + string.Join(", ", mine) : "");
			return true;
		}
		return false;
	}

	private static Dictionary<string, Hearthstone_Deck_Tracker.Hearthstone.Card> poolByName;

	private static int poolCount = -1;

	/// <summary>The Battlegrounds minion with this name (the game has other cards with the same names).</summary>
	private static Hearthstone_Deck_Tracker.Hearthstone.Card Find(string name)
	{
		if (poolByName == null || poolCount != RolcsysBGHelper.Game.CardDb.Count)
		{
			poolCount = RolcsysBGHelper.Game.CardDb.Count;
			poolByName = new Dictionary<string, Hearthstone_Deck_Tracker.Hearthstone.Card>(StringComparer.OrdinalIgnoreCase);
			foreach (var c in RolcsysBGHelper.Game.CardDb.All.Where(c => c.IsBaconPoolMinion && !string.IsNullOrEmpty(c.Name)).OrderBy(c => c.DbfId))
			{
				if (!poolByName.ContainsKey(c.Name))
				{
					poolByName[c.Name] = c;
				}
			}
		}
		return poolByName.TryGetValue(name, out var card) ? card : RolcsysBGHelper.Game.CardDb.ByName(name);
	}

	/// <summary>Splits "A, B, C" into names, keeping names that contain a comma ("Malchezaar, Prince of Dance").</summary>
	private static IEnumerable<string> Names(string text)
	{
		var tokens = text.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
		for (int i = 0; i < tokens.Count; i++)
		{
			if (i + 1 < tokens.Count && Find(tokens[i] + ", " + tokens[i + 1]) != null)
			{
				yield return tokens[i] + ", " + tokens[i + 1];
				i++;
				continue;
			}
			yield return tokens[i];
		}
	}

	/// <summary>The list as text, to send to someone (Export / Copy).</summary>
	public static string ExportText()
	{
		Load();
		return File.Exists(FilePath) ? File.ReadAllText(FilePath) : DefaultList;
	}

	/// <summary>
	/// Replaces the list with someone else's (Import / Paste). The old one is kept as comps.backup.txt.
	/// Returns how many comps it has, or 0 (and changes nothing) when the text is not a comps list.
	/// </summary>
	public static int Import(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return 0;
		}
		var lines = text.Replace("\r\n", "\n").Split('\n').Select(l => l.TrimEnd()).Where(l => !l.TrimStart().StartsWith("```")).ToList();
		int comps = lines.Count(l => !l.TrimStart().StartsWith("#") && l.Split('|').Length >= 3 && l.Split('|')[2].Trim().Length > 0
			&& "SABCD".IndexOf(char.ToUpperInvariant(l.TrimStart().FirstOrDefault())) >= 0);
		if (comps == 0)
		{
			return 0;
		}
		Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
		if (File.Exists(FilePath))
		{
			File.Copy(FilePath, Path.Combine(Path.GetDirectoryName(FilePath), "comps.backup.txt"), true);
		}
		Hearthstone_Deck_Tracker.SafeFile.WriteAllText(FilePath, string.Join("\r\n", lines).TrimEnd() + "\r\n");
		lastCheck = DateTime.MinValue;
		Log.Core.Info($"comps: imported a list of {comps} comps");
		return comps;
	}

	/// <summary>
	/// Lists earlier versions shipped as their default. A file that still is one of them (never edited) gets the
	/// current default, so new comps reach everyone with the update. When the default changes, its old text goes here.
	/// </summary>
	private static readonly string[] PreviousDefaults = { OldDefaultList, DefaultList265, DefaultList267, DefaultList2618, DefaultList2637, DefaultList2647, DefaultList2661, DefaultList2662, DefaultList2664 };

	private static string Normal(string text) => string.Join("\n", (text ?? "").Replace("\r\n", "\n").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));

	private static bool IsOldDefault(string text)
	{
		string t = Normal(text);
		return t != Normal(DefaultList) && PreviousDefaults.Any(d => Normal(d) == t);
	}

	/// <summary>Where the list comes from (its "# Source:" line), shown under the comps panel.</summary>
	public static string Source { get; private set; }

	private static List<CompGuideInfo> Parse(IEnumerable<string> lines)
	{
		var list = new List<CompGuideInfo>();
		Source = null;
		foreach (string raw in lines)
		{
			string line = raw.Trim();
			if (line.StartsWith("# Source:", StringComparison.OrdinalIgnoreCase))
			{
				string src = line.Substring(9).Trim();
				int paren = src.IndexOf(" (", StringComparison.Ordinal);
				Source = paren > 0 ? src.Substring(0, paren) : src.Split(',')[0];
			}
			if (line.Length == 0 || line.StartsWith("#"))
			{
				continue;
			}
			// "> text" under a comp line: that comp's "how to play" (one line per paragraph).
			if (line.StartsWith(">"))
			{
				var last = list.LastOrDefault();
				if (last != null && line.Length > 1)
				{
					last.HowToPlay = (last.HowToPlay == null ? "" : last.HowToPlay + "\n") + line.Substring(1).Trim();
				}
				continue;
			}
			string[] parts = line.Split('|').Select(p => p.Trim()).ToArray();
			if (parts.Length < 3 || parts[2].Length == 0)
			{
				continue;
			}
			string letter = parts[0].ToUpperInvariant();
			int tier = "SABCD".IndexOf(letter.Length > 0 ? letter[0] : '?') + 1;
			var comp = new CompGuideInfo
			{
				Name = parts[2],
				Tier = tier,
				Letter = tier > 0 ? letter.Substring(0, 1) : null,
				PrimaryTribe = Tribes.TryGetValue(parts[1], out int race) ? race : 0
			};
			// Column 4: key (core) minions; column 5 (optional): add-ons that go well with them;
			// column 6 (optional): "my minions", added by the player from the comps panel.
			for (int col = 3; col <= 5 && col < parts.Length; col++)
			{
				var ids = col == 3 ? comp.Core : col == 4 ? comp.Addon : comp.Mine;
				var cards = col == 3 ? comp.CoreCards : col == 4 ? comp.AddonCards : comp.MineCards;
				foreach (string name in Names(parts[col]))
				{
					var card = Find(name);
					if (card == null || comp.Core.Contains(card.DbfId) || (col == 5 && comp.Addon.Contains(card.DbfId)) || !ids.Add(card.DbfId))
					{
						continue;
					}
					cards.Add(new GuideCard { Dbf = card.DbfId, Id = card.Id, Name = card.Name, Tier = card.TechLevel, Attack = card.Attack, Health = card.Health });
				}
			}
			comp.RepId = comp.CoreCards.FirstOrDefault()?.Id;
			comp.Json = "{\"name\":" + Json.Str(comp.Name) + ",\"tier\":" + tier + ",\"letter\":" + Json.Str(comp.Letter)
				+ ",\"repId\":" + Json.Str(comp.RepId) + ",\"coreIds\":[" + string.Join(",", comp.Core) + "],\"addonIds\":[]}";
			list.Add(comp);
		}
		Version++;
		return list;
	}
}
