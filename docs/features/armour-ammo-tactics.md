# Armour buffs, arrow logistics and culture battle tactics

Work package D. Spec sections 3 (arrow logistics), 4 (expensive armour buffs) and the battle-tactics part of 5.

Code: `src/ScarcityAndSteel.Core/{Armour,Ammunition,Tactics}` (pure maths, unit tested),
`src/ScarcityAndSteel/Features/{Armour,Ammunition,Tactics}` (game side), `module/ScarcityAndSteel/ModuleData/sns_items.xml`
and `sns_strings.xml`, settings in `src/ScarcityAndSteel.Core/Settings/Areas/AmmunitionArmourTactics.cs`.

## 1. Features and settings

### Expensive armour buffs (`armour.buffs`)

Every armour item's head, body, leg and arm defence values are mapped through one curve: a monotone piecewise-cubic
(PCHIP) through the spec anchors, linear above the last anchor, identity for clothing (values 0-3). Spec anchors
(vanilla -> new): 3->3, 14->17, 18->22, 25->35, 36->56, 57->87 (unit test: all six within 1 point; in fact exact).
The gap grows with tier (+3 at 14, +4 at 18, +10 at 25, +20 at 36, +30 at 57; about +21 % low, +50 % high). Items
keep their vanilla tier (prices, loot and troop equipment choices do not move); the AI's cached item effectiveness is
recalculated.

Peasant vs. knight (vanilla body-armour formula, 100 HP, body hits): a peasant's pitchfork thrust (pierce 35) does about
32 damage to a shirt, 4.1 to vanilla heavy armour (57) and 3.2 to the buffed 87; a hatchet cut (35) 1.3; a club (blunt 30)
6.6 instead of 9.5. That is 15+ blows from a club and 30+ from anything sharp before the knight goes down.

| Setting | Default | Range | Meaning |
|---|---|---|---|
| `armour.enabled` | true | | Feature toggle (off = vanilla values written back) |
| `armour.strength` | 1 | 0-3 | 0 = vanilla, 1 = spec curve, 2 = twice the gain |
| `armour.anchor_14` / `_18` / `_25` / `_36` / `_57` | 17 / 22 / 35 / 56 / 87 | 0-300 | New value for that vanilla value |
| `armour.horse` | false | | Also buff horse harness |

### Arrow logistics (`ammo.logistics`)

* New trade item **Ammunition Supplies** (`sns_ammunition_supplies`, crate mesh, category "arrows", campaigns only).
  One crate gives `ammo.troops_per_supply` (5) ranged troops a full load.
* A lord's party (and the player's) has an ammunition-supply percentage = crates x 5 / healthy ranged troops, capped at
  100 %. When a soldier of that party enters a battle his arrows, bolts and sling stones are cut to that share (rounded
  per quiver; 0 crates = empty quivers unless `ammo.min_percent`). Parties without a stock (bandits, caravans,
  villagers, militia, garrisons) and custom battles use `ammo.unsupplied_percent` (100 %).
* **Heroes of a player's party** (`ammo.heroes.enabled`; the player and his companions, in co-op every player's party)
  draw on the same crates, before the troops (bug #2: the player's javelins no longer refill for free). Heroes are
  counted when healthy and their battle equipment holds arrows, bolts, sling stones or bullets, or, with
  `ammo.heroes.thrown` (on), javelins, throwing axes and knives (independent of the troops' `ammo.thrown`). Heroes get
  crates x 5 / heroes (capped at 100 %, at least `ammo.min_percent`); the troops share what is left. Without crates a
  hero's quivers and throwing stacks start empty. One crate fills five heroes, so a hero's full reload costs a fifth
  of a crate, about 4 denars. AI lords' heroes keep their own kit.
* After every battle with casualties: the ammunition shot is converted to crates and removed. In the player's
  single-player battles the shots are counted, troops' and heroes' alike (`ammo.measure_player_battles`); otherwise
  (AI battles, auto-resolve, Coop) it is estimated: (ranged troops x their carried share + heroes with ammunition in
  the battle x the heroes' share) x `ammo.battle_use_percent` (60 %). The winning side gets
  `ammo.win_recovery_percent` (50 %) of its spent crates back; losers and retreating parties get nothing back.
* Whole crates only leave the inventory. A player's party is counted exactly: the fraction of a crate a battle used is
  carried over (saved) and added to the next battle's, and a crate goes when the fractions reach a whole one, so a
  hero's few arrows cost little and nothing is lost to rounding. AI lords' fractions are rounded with a stable hash
  (party, day, battle) as before, so every run gives the same result.
* Towns restock their market by `ammo.town_restock_per_day` (5) up to `ammo.town_stock` (25) crates a day (not
  while besieged). Price about 20 denars: cheap. The player buys them on the trade screen, or with the town menu option
  **Restock ammunition (N denars)** (`ammo.restock_menu`), right after Trade: it buys just the crates the party's heroes
  and ranged troops need for full loads, at the market's price (fewer if the market has fewer; disabled with a tooltip
  if the gold is short; hidden when nothing is missing).
* AI lords top up to `ammo.ai_target_percent` (100 %) when they enter or stay in a friendly town, keeping at least
  `ammo.ai_keep_gold` (1000) denars. Their loot sale (vanilla sells all non-food items on entering a town) skips the
  crates.
* Once per campaign (first hour after the mod is active, also in an existing save) every lord party gets crates for
  `ammo.start_percent` (100 %) and the player `ammo.player_start_supplies` (4).
* Messages (`ammo.notify`): at battle start your ranged troops' share and, once per battle when they are not full,
  "Your quivers are at N%: buy Ammunition Supplies in a town."; after the battle (single player) crates used and left,
  and the fraction carried over. `sns.status` shows the main party's supply, heroes included.

| Setting | Default | Range |
|---|---|---|
| `ammo.enabled` | true | |
| `ammo.win_recovery_percent` | 50 | 0-100 |
| `ammo.troops_per_supply` | 5 | 1-100 |
| `ammo.min_percent` | 0 | 0-100 |
| `ammo.unsupplied_percent` | 100 | 0-100 |
| `ammo.thrown` | false | (also scale javelins, throwing axes/knives) |
| `ammo.battle_use_percent` | 60 | 0-100 |
| `ammo.measure_player_battles` | true | |
| `ammo.town_stock` | 25 | 0-1000 |
| `ammo.town_restock_per_day` | 5 | 0-1000 |
| `ammo.ai_target_percent` | 100 | 0-200 |
| `ammo.ai_keep_gold` | 1000 | 0-1000000 |
| `ammo.start_percent` | 100 | 0-200 |
| `ammo.player_start_supplies` | 4 | 0-1000 |
| `ammo.crate_value` | 20 | 1-10000 |
| `ammo.crate_weight` | 4 | 0-100 |
| `ammo.notify` | true | |
| `ammo.heroes.enabled` | true | (heroes of player parties use the crates) |
| `ammo.heroes.thrown` | true | (heroes' javelins, throwing axes/knives too) |
| `ammo.restock_menu` | true | (town menu option) |

### Culture battle tactics (`tactics.templates`)

In field battles every AI-led team gets one more tactic option, `TemplateTactic`. It takes the commander's culture
(general agent, else the team's majority culture), counts the army on the field by role (infantry, archers,
crossbowmen, cavalry, horse archers) and picks that culture's template closest to it (L1 distance; ties: spec order).
Each of the 12 templates has a plan (six styles: shield wall, hammer and anvil, fire line, high-ground archers,
horse-archer swarm, combined arms) with orders per formation for three phases:

* **Opening**: the template's set-up (e.g. Legion: infantry holds, archers behind it, cavalry guards the flanks;
  Fians: infantry holds high ground with the archers; horde: horse archers harass, melee cavalry in reserve).
* **Commit** once the enemy has lost `tactics.commit_enemy_loss` (30 %) or after `tactics.commit_seconds` (150 s),
  both scaled by the plan (shock armies x0.6-0.8, Fians x1.3): e.g. Battanian infantry advances, knights make repeated
  flank charges, Khuzait melee cavalry charges.
* **Assault** at `tactics.assault_enemy_loss` (60 %) or `tactics.assault_seconds` (300 s), scaled by the plan like
  the commit thresholds (`TacticBrain`): infantry, cavalry and horse archers charge; foot archers and crossbowmen
  skirmish, shooting while they have ammunition.
* **Fallback**: when the own/enemy strength ratio is below `tactics.fallback_ratio` (0.35) and falling, the plan gives
  the team back to the vanilla tactics (including retreat) for the rest of the battle.

Orders are the game's own formation behaviours (defend, hold high ground, advance, skirmish behind formation,
skirmish line, protect flank, cavalry screen, flank, tactical charge, horse-archer skirmish, reserve, charge) with the
vanilla always-available ones (charge, pull back, stop) kept. While the plan is active its weight (5) beats the vanilla
options (about 0-3, switching needs 1.5x). With `tactics.announce` each army's template is shown once.

| Setting | Default | Range | Meaning |
|---|---|---|---|
| `tactics.enabled` | true | | |
| `tactics.player_team` | true | | Also for the AI-controlled formations of the player's team |
| `tactics.other_cultures` | false | | Cultures without templates (bandits, minor factions) borrow the closest one |
| `tactics.commit_enemy_loss` | 30 | 0-100 | % |
| `tactics.commit_seconds` | 150 | 0-3600 | |
| `tactics.assault_enemy_loss` | 60 | 0-100 | % |
| `tactics.assault_seconds` | 300 | 0-3600 | |
| `tactics.fallback_ratio` | 0.35 | 0-2 | |
| `tactics.announce` | true | | |

## 2. Where each part runs

| Part | Runs on |
|---|---|
| Armour values, crate value/weight | Every machine (static item data, from the settings in force) |
| Ammo cut at spawn (troops, and heroes of player parties) | The machine that simulates the soldier (Coop puppets are skipped) |
| Shot counting | Single-player authority only |
| Battle consumption, carried-over fractions, town restock, AI purchases, starting supplies | Authority only (single player or Coop server) |
| Restock menu option | Machines with a player (shown); the purchase runs on the authority (request `ammo.restock`) |
| Loot-sale skip (Harmony Prefix on `SellItemsAction.ApplyInternal`) | Wherever the campaign AI runs (authority) |
| Template tactics | The machine that runs the team's AI; teams containing Coop puppets stay vanilla on that machine |
| Messages | Machines with a local player |

## 3. How state reaches both players

* Settings: the campaign's settings travel in the save (infrastructure); clients load the host's save, so the armour
  curve, crate stats and all thresholds are identical everywhere. A settings change re-applies the armour values.
* Crates live in party and town item rosters. The server changes them only through `ItemRoster.AddToCounts` and
  `SellItemsAction` (gold), which Coop replicates; clients never change campaign state.
* Ammo percentages are read from the (replicated) rosters at battle start on each machine: crates, healthy ranged
  troops, and for player parties the healthy heroes and their battle equipment. Only whole crates count, so every
  machine gets the same shares; the carried-over fractions stay on the authority (they only decide when a crate is
  removed).
* Restock: the client sends a request over the mod's channel (SnsNet, Coop chat); the server checks that the sender's
  party is in that town, buys at most what the party needs, the market holds and the gold covers, through
  `SellItemsAction` (the same trade the AI uses), and Coop replicates the items and the gold. A refusal is shown to the
  player.
* Tactics decisions use only mission time and battle counts (no randomness); each team is steered by one machine.

## 4. Save safety

* Save data: one bool, `sns_ammo_start_v1` (starting supplies given), via the feature's own CampaignBehaviorBase. If
  unreadable it starts fresh (lords may get starting crates once more) with a log warning.
* `sns_ammo_debt_v1`: one string, "partyId=fraction;..." (player parties' carried-over fractions of a crate, each
  below 1). Missing in older saves = nothing owed. Unreadable entries are skipped, an unreadable value starts fresh,
  both with a log warning; at worst a player's party loses less than one crate's worth of accounting.
* `sns_ammo_start_players_v1`: one string, "heroId;..." (co-op players whose parties have had the player's starting
  crates). Missing in older saves = none yet, so each player's party is topped up to `ammo.player_start_supplies`
  once; unreadable = the same, with a log warning.
* Crates are an ordinary module item saved by id in rosters. Removing the mod: the game drops or replaces unknown
  items on load (standard for module items; to be confirmed in the removal playtest). No custom saveable types, no
  new saveable fields.
* Armour values and tier overrides are not saved; they are rebuilt from the item XML and settings at every load.

## 5. Co-op risks and limits

* Shot counting needs the mission, which runs on a client; the server cannot see it, so in Coop every battle uses the
  estimate (`ammo.battle_use_percent`), heroes included. The after-battle crate message appears only in single player.
* Each player's heroes are cut on that player's own machine (his agents); everyone else sees them as puppets with the
  game's full quivers, which only matters for looks: only the owner's machine decides when they can shoot.
* Which parties count as a player's: the main party, or a party led by a hero Coop marks as a player
  (`PlayerHeroes.IsHumanPlayer`, the same check the loot-sale skip uses). If Coop's check is unavailable, other players'
  heroes count as AI heroes on the server (estimate without them) while their own machines still cut their quivers.
* The restock request needs Coop's chat to be hooked (`SnsNet.Available`); until then the option is disabled with a
  tooltip and the market works as usual.
* A battle-start message shows each player his own party's share; the share is read from replicated rosters, so a
  late roster update could make one machine cut ammo from a slightly older stock (only affects that player's troops).
* Teams that mix several machines' soldiers (shared battles) fall back to vanilla tactics on the hosting machine, so two
  machines never give conflicting orders. AI-only teams on the host use the templates.
* The loot-sale skip is a Prefix returning false on the server: the sale never happens, so there is no roster or gold
  change to replicate (Coop 0.1.8 does not patch `SellItemsAction`; it replicates the roster and `Hero.Gold` changes).
* Players' parties on the server are lord parties. The campaign's start gives the player's crates to the server's
  own main party, which is no player's, so each player's party gets `ammo.player_start_supplies` once, recorded by
  hero, the first in-game hour it exists on the server (a character that joins later included). Without them a new
  co-op character's heroes would draw on an empty stock and start their first battle with empty quivers.

## 6. Playtest checklist

1. New campaign, let one in-game hour pass, check `sns.status`: Armour "N of M armour items buffed (strength 1)";
   Ammunition "your party 4 crate(s) ...". Expect: in the encyclopedia/inventory, a Mail Shirt shows body armour 35
   (was 25), a Heavy Scale Armor over Mail Hauberk 87; a Commoner Shirt still 3. Item tiers and prices unchanged.
2. Custom battle, a fully armoured knight vs. 3 unarmoured looters/peasants: the knight survives many blows and wins.
   Set `armour.strength` 0: values return to vanilla in the next battle.
3. Campaign, recruit about 20 archers, keep 4 crates (100 %): battle-start message 100 %, full quivers. Sell 2 crates:
   message 50 %, quivers half full. Sell all: 0 %, archers draw melee weapons.
4. Fight a battle where your archers shoot a lot and win: after-battle message "about X crates shot, part recovered;
   Y used up". Lose or retreat: "nothing recovered".
5. In a town market find Ammunition Supplies (about 20 denars), buy some; next day the stock refills by 5 up to 25.
6. Watch an AI lord (encyclopedia party inventory, or after a battle against one): he carries crates; after entering a
   town he still has them (not sold as loot) and tops up.
7. Field battle against Vlandians with many knights: message "The enemy fights as Vlandian Knight Army: ...". Expect
   the knights to stay in one group, flank and charge repeatedly while the infantry advances. Against Battanians
   (archer-heavy): the infantry and archers move to high ground and hold; Khuzait horde: horse archers circle and
   shoot, melee cavalry waits and charges later. Once your side is clearly winning big, the enemy reverts to vanilla
   behaviour (retreat).
8. Co-op: host and client in one battle; both see the same armour values; each sees his own ammo share; no errors in
   the Scarcity & Steel log; crates bought by the host appear on the client's party screen.
9. Load a save made before the mod: lords receive crates within the first in-game hour; save, reload, no second gift.
10. Bug #2 (heroes): give the player javelins (or a bow) and sell every crate. Next battle: message "Your quivers are at
    0%: ...", the javelin stack (quiver) starts empty, and it stays empty battle after battle, also after losing or
    being captured. Buy 1 crate: next battle full stack (one crate fills five heroes) and no quiver message. With 2
    crates and 10 archers: the troops' message shows 90 % (the hero took one of the ten loads first).
11. Exact accounting: 1 crate, player alone with a bow, win a battle shooting about half a quiver: after-battle message
    "about 0.1 crate(s) shot ...; 0 crate(s) used up, 1 left (0.05 of a crate carried over)". Repeat: the crate goes
    only once the carried fractions reach a whole crate. Save and reload in between: the fraction is kept.
12. Restock menu: in a town with a market, after losing crates, the town menu shows "Restock ammunition (N denars)"
    right after Trade; its tooltip names the crates and the unit price. Click: gold drops by about N, the crates
    appear, the option disappears (nothing missing). With too little gold the option is greyed out with a tooltip.
13. Co-op: the client's own hero with javelins and no crates starts empty (his machine); the client's restock click
    buys on the host (gold and crates update on both machines); a co-op battle charges the client's party an estimated
    fraction for its heroes (server log, `sns.status`).

## 7. Decisions

* Curve = monotone cubic (PCHIP) through the five editable anchors, linear above 57: hits the spec anchors exactly,
  never decreases, no overshoot, and the gap grows with tier.
* The same curve maps head, leg and arm values too: one rule for all "defence values", so full kits gain consistently.
* Item tier frozen at vanilla: the buff must not move prices, loot quality or which items troops get.
* Horse harness off by default: the spec talks about soldiers' armour; horses are a separate balance question.
* Supplies are a real trade item in the party inventory: restocking in towns, buying, carrying weight and looting all
  work through vanilla systems, and Coop already replicates item rosters.
* Per party, not pooled across an army: the crates sit in each lord's own inventory, which is where they are bought.
* Heroes of player parties use the crates (bug #2): the player's quiver refilled for free after every battle; AI lords'
  heroes keep their kit so the AI is not weakened by a rule it cannot see.
* Heroes before troops: the player and companions fight in person, a few crates should go to their quivers first.
* Heroes' throwing weapons on by default, separate from `ammo.thrown`: the bug report is about the player's javelins,
  while troops' javelins stay as balanced before.
* A hero's demand counts every healthy hero with ammunition in the party, not only those in the battle: the share is
  fixed before the battle on every machine from replicated data.
* Exact (carried-over) accounting only for player parties: a single hero's shots are tiny and must not randomly cost a
  whole crate; AI lords keep the existing stochastic rounding (no new save data for hundreds of parties).
* Unpayable whole crates are forgiven, the fraction kept: a party cannot owe more than it can carry.
* Restock as a menu option on top of the market: it charges exactly the missing crates ("a small fee depending on how
  much needs replenishing") with the vanilla trade action, so Coop replicates it like any purchase.
* Win recovery = share of the spent ammunition comes back ("partly replenished"); a loss or retreat recovers nothing.
* Measured shots in single player, estimate elsewhere: exact where the mission is visible, deterministic everywhere.
* Unsupplied parties carry 100 %: bandits, caravans and garrisons have no logistics in the spec; a setting allows less.
* Starting supplies once per campaign (flag in the save): existing saves work and lords start equipped.
* Loot-sale Prefix instead of buying back: avoids AI lords losing money on every town visit.
* Template = commander's culture template closest to the army on the field: follows the spec's culture templates and
  copes with armies that differ from their template (e.g. a Vlandian army that lost its knights fights as combined arms).
* Fixed plan weight (5) and a fallback ratio instead of patching the vanilla decision code: no Harmony patch, vanilla
  retreat logic still works, and tactics stay deterministic.
* Field battles only: siege and naval AI use dedicated vanilla team AIs with siege engines and walls.
* Cautious advance and shield-wall shape use the vanilla advance behaviour; the formation shape is left to vanilla.
