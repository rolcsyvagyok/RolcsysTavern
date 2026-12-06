namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// Our small Node program around Firestone's simulator: one JSON request per stdin line, JSON answers on stdout.
	/// Written to %AppData%\RolcsysTavern\sim\app\runner.js.
	/// </summary>
	internal static class SimRunnerScript
	{
		public const string Text = @"'use strict';
// Bob's Grotto battle simulator runner. Talks JSON lines over stdin/stdout.
// Simulation by Firestone's @firestone-hs/simulate-bgs-battle (MIT), downloaded from npm on this PC.
const fs = require('fs');
const path = require('path');
const readline = require('readline');

const send = (o) => process.stdout.write(JSON.stringify(o) + '\n');
// Keep stdout for answers only: libraries' logging goes to stderr.
const toErr = (...a) => process.stderr.write(a.map((x) => (typeof x === 'string' ? x : safe(x))).join(' ') + '\n');
function safe(x) { try { return JSON.stringify(x); } catch (e) { return String(x); } }
console.log = toErr; console.info = toErr; console.debug = toErr; console.warn = toErr; console.trace = toErr;

let sim, ref, CardsData, simVersion = '?';
try {
  sim = require('@firestone-hs/simulate-bgs-battle');
  ref = require('@firestone-hs/reference-data');
  CardsData = require('@firestone-hs/simulate-bgs-battle/dist/cards/cards-data').CardsData;
  try { simVersion = require('@firestone-hs/simulate-bgs-battle/package.json').version; } catch (e) {}
} catch (e) {
  send({ type: 'fatal', error: String((e && e.stack) || e) });
  process.exit(2);
}

const cacheFile = path.join(__dirname, '..', 'sim-cards.json');
let cards = null;
const cardsDataCache = new Map();

async function loadRemote() {
  const fresh = new ref.AllCardsService();
  await fresh.initializeCardsDb();
  const list = fresh.getCards();
  if (!list || !list.length) throw new Error('no cards from the card service');
  try { fs.writeFileSync(cacheFile, JSON.stringify(list)); } catch (e) { toErr('cannot cache cards', String(e)); }
  return fresh;
}

async function initCards() {
  let local = null;
  try { local = JSON.parse(fs.readFileSync(cacheFile, 'utf8')); } catch (e) {}
  if (local && local.length && typeof ref.AllCardsService.prototype.initializeCardsDbFromCards === 'function') {
    const c = new ref.AllCardsService();
    c.initializeCardsDbFromCards(local);
    cards = c;
    // Refresh in the background; new cards are used from the next fight on.
    loadRemote().then((c2) => { cards = c2; cardsDataCache.clear(); toErr('cards refreshed', c2.getCards().length); })
      .catch((e) => toErr('card refresh failed', String(e)));
    return 'cache';
  }
  cards = await loadRemote();
  return 'remote';
}

// Our tribe names come from HearthstoneJSON; the simulator's Race enum spells a few differently.
const ALIASES = { MECHANICAL: ['MECH'], MECH: ['MECHANICAL'], ALL: [] };
function raceIds(names) {
  const out = [];
  for (const n of names || []) {
    for (const k of [n].concat(ALIASES[n] || [])) {
      const v = ref.Race ? ref.Race[k] : undefined;
      if (typeof v === 'number') { out.push(v); break; }
    }
  }
  return out;
}

function cardsDataFor(races, anomalies) {
  const key = races.slice().sort().join(',') + '|' + (anomalies || []).join(',');
  let cd = cardsDataCache.get(key);
  if (!cd) {
    cd = new CardsData(cards, false);
    cd.inititialize(races, anomalies || []);
    cardsDataCache.set(key, cd);
  }
  return cd;
}

const FIELDS = ['won', 'tied', 'lost', 'wonLethal', 'lostLethal', 'wonPercent', 'tiedPercent', 'lostPercent',
  'wonLethalPercent', 'lostLethalPercent', 'averageDamageWon', 'averageDamageLost'];
function slim(r) {
  const o = {};
  if (!r) return o;
  for (const f of FIELDS) if (typeof r[f] === 'number') o[f] = r[f];
  if (r.damageWonRange) { o.minDamageWon = r.damageWonRange.min; o.maxDamageWon = r.damageWonRange.max; }
  if (r.damageLostRange) { o.minDamageLost = r.damageLostRange.min; o.maxDamageLost = r.damageLostRange.max; }
  return o;
}

function run(req) {
  const t0 = Date.now();
  const battle = req.battle;
  const races = raceIds(req.tribes);
  battle.options = battle.options || {};
  battle.gameState = battle.gameState || {};
  // The real smallest / biggest damage, not the simulator's default 10th-90th percentile.
  battle.options.damageConfidence = 0.99999;
  battle.options.validTribes = races;
  battle.gameState.validTribes = races;
  const cd = cardsDataFor(races, battle.gameState.anomalies);
  const it = sim.simulateBattle(battle, cards, cd);
  let step = it.next();
  let last = Date.now();
  let result = null;
  while (!step.done) {
    result = step.value;
    if (Date.now() - last > 300) { send({ type: 'progress', id: req.id, result: slim(result) }); last = Date.now(); }
    step = it.next();
  }
  if (step.value) result = step.value;
  send({ type: 'result', id: req.id, result: slim(result), ms: Date.now() - t0 });
}

(async () => {
  let source;
  try { source = await initCards(); } catch (e) {
    send({ type: 'fatal', error: 'cards: ' + String((e && e.stack) || e) });
    process.exit(3);
  }
  send({ type: 'ready', version: simVersion, node: process.version, cards: cards.getCards().length, source,
    exports: Object.keys(sim), races: ref.Race ? Object.keys(ref.Race).filter((k) => isNaN(+k)) : [] });
  const rl = readline.createInterface({ input: process.stdin });
  rl.on('line', (line) => {
    if (!line.trim()) return;
    let req;
    try { req = JSON.parse(line); } catch (e) { send({ type: 'error', id: null, error: 'bad request' }); return; }
    try { run(req); } catch (e) { send({ type: 'error', id: req.id, error: String((e && e.stack) || e) }); }
  });
  rl.on('close', () => process.exit(0));
})();
";
	}
}
