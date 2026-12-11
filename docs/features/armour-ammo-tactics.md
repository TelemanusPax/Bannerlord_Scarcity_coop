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
  **One supply fills one soldier's quivers**: one full load of arrows, bolts or sling stones
  (`ammo.soldiers_per_supply`, 1), for **1 denar** (`ammo.supply_price`), weight 0.8 (`ammo.supply_weight`; the
  game's item weight is a float, so weights below 1 work). Items have no description in v1.5.7, so its inventory and
  trade tooltip gets one line, "One supply fills one soldier's quivers." (`SupplyTooltipPatch`). (AT17, AT18)
* A lord's party (and the player's) has an ammunition-supply percentage = supplies x `ammo.soldiers_per_supply` /
  healthy ranged troops, capped at 100 %: 20 archers with 10 supplies carry half quivers, 1 archer with 1 supply a
  full one. When a soldier of that party enters a battle his arrows, bolts and sling stones are cut to that share
  (rounded per quiver; 0 supplies = empty quivers unless `ammo.min_percent`). Parties without a stock (bandits,
  caravans, villagers, militia, garrisons) and custom battles use `ammo.unsupplied_percent` (100 %).
* **Heroes of a player's party** (`ammo.heroes.enabled`; the player and his companions, in co-op every player's party)
  draw on the same supplies, before the troops (bug #2: the player's javelins no longer refill for free). Heroes are
  counted when healthy and their battle equipment holds arrows, bolts, sling stones or bullets, or, with
  `ammo.heroes.thrown` (on), javelins, throwing axes and knives (independent of the troops' `ammo.thrown`). Heroes get
  the stock's full loads / heroes (capped at 100 %, at least `ammo.min_percent`); the troops share what is left.
  Without supplies a hero's quivers and throwing stacks start empty. One supply fills one hero, so a hero's full
  reload costs 1 denar ("for a single unit, basically free"). AI lords' heroes keep their own kit.
* After every battle with casualties: the ammunition shot is converted to supplies (full loads / soldiers per supply)
  and removed. In the player's single-player battles the shots are counted, troops' and heroes' alike
  (`ammo.measure_player_battles`); otherwise (AI battles, auto-resolve, Coop) it is estimated: (ranged troops x their
  carried share + heroes with ammunition in the battle x the heroes' share) x `ammo.battle_use_percent` (60 %).
  **Only a won battle gives anything back**: the winning side gets `ammo.win_recovery_percent` (50 %) of what it shot.
  One archer with one supply who empties his quiver and wins has used half a supply: his supply is at 50 %. (AT21)
* **Every other end recovers nothing and still deducts what was shot** (spec point 4, AT22): a lost battle; the player
  retreating and leaving a battle he leads (it ends with no winner, both sides charged); "Try to get away"; surrender
  (the other side wins); capture (the battle ends as a loss; the captured party's supplies are looted with the rest
  of its inventory, so there is no free refill after an escape either, bug #2); an AI side that runs (the other side
  wins).
* **Leaving a battle that goes on** (AT22): when the player joined someone else's battle and leaves it, or a co-op
  player's party leaves through Coop, or peace is made mid-battle, or a party leaves its army mid-battle, the party is
  no longer on a side when the battle ends, so it used to be charged nothing. Now it is charged when it leaves,
  nothing recovered: its counted shots, or the estimate if it fought (a troop killed, wounded or routed, or scoring a
  hit). `LeaveBattlePatch`, a Prefix on the `PartyBase.MapEventSide` setter that never skips it.
* **A second mission of the same battle** (single player, AT23): after a retreat, attacking again in the same battle
  starts from the stock minus the shots of the earlier missions (deducted when the battle ends), so a retreat and a
  new attack no longer refill the quivers; the battle-start message adds "about N supplies of them already shot in
  this battle".
* Whole supplies only leave the inventory. A player's party is counted exactly: the fraction of a supply a battle
  used is carried over (saved) and added to the next battle's, and a supply goes when the fractions reach a whole one,
  so a hero's few arrows cost little and nothing is lost to rounding. In single player the next battle's quivers are
  filled from what is left once that fraction is taken off: the user's archer whose one supply is half used goes into
  his next battle with half a quiver (AT26). In co-op the fractions live on the server, so shares there stay whole
  supplies, the same on every machine (at most one soldier's load more). AI lords' fractions are rounded with a stable
  hash (party, day, battle) as before, so every run gives the same result.
* Towns restock their market by `ammo.town_supplies_per_day` (25) a day up to `ammo.town_supplies` (125) (not while
  besieged). On the trade screen a supply costs exactly `ammo.supply_price` (1 denar) to buy or to sell, where the
  game's market factor would make it 1 or 2 (AT27: the trade price model is decorated for this one item). The town
  menu option **Restock ammunition (N
  denars)** (`ammo.restock_menu`), right after Trade, buys just the supplies the party's heroes and ranged troops need
  for full loads at **exactly** `ammo.supply_price` (1 denar) each, so N = missing supplies x 1: from the market's
  stock (fewer if it has fewer), the denars paid to the town, which passes the trade tax on to its owner as in any
  purchase. Disabled with a tooltip when the gold is short or the market is empty; hidden when nothing is missing.
  (AT18)
* AI lords top up to `ammo.ai_target_percent` (100 %), one supply per ranged troop, when they enter or stay in a
  friendly town, at the market's price, keeping at least `ammo.ai_keep_gold` (1000) denars. Their loot sale (vanilla
  sells all non-food items on entering a town) skips the supplies. Players' parties never buy on their own: in co-op
  the other players' parties are now left out on the server too (AT24).
* Once per campaign (first hour after the mod is active, also in an existing save) every lord party gets supplies for
  `ammo.start_percent` (100 %) of its ranged troops and the player `ammo.player_start_supply` (20); on a Coop server
  each player's party gets the 20 once.
* Messages (`ammo.notify`): at battle start "Ammunition: your ranged troops carry N% of a full load (M Ammunition
  Supplies)." and, once per battle when they are not full, "Your quivers are at N%: buy Ammunition Supplies in a
  town."; after the battle (single player) "Ammunition: about X supplies shot, part recovered from the field (or:
  nothing recovered); N supplies used up, M left, 0.5 of it already used (M - 0.5 for the next battle)." with "you
  left the battle before it
  ended; " in front when it did. `sns.status`: "20 Ammunition Supplies for 15 ranged troop(s), 100% of a full load;
  1 hero(es) with ammunition, 100% of a full load (one supply fills one soldier's quivers)".
* **Existing saves** (AT28, replacing AT20): a save from before 1.2.0 has no unit marker (`sns_ammo_per_soldier_v1`).
  Once, when its session starts, on the authority, every party's and settlement's crates become the supplies that hold
  as many loads: the save's own `ammo.troops_per_supply` (read from its stored settings; 5 if absent) over
  `ammo.soldiers_per_supply`, so 12 crates become 60 supplies. A player's carried-over fraction of a crate becomes
  supplies too (0.6 of a crate = 3 supplies, removed at once). The log says how many crates in how many parties and
  settlements were converted; in single player a message tells the player ("Scarcity & Steel 1.2: one Ammunition
  Supply now fills one soldier's quivers (a crate filled 5). Your 12 crates are now 60 supplies."). Every later save
  carries the marker, so it happens once. The six old keys' lines in settings.ini and in the save are ignored with a
  log warning ("unknown setting"), and the new keys start at their defaults (AT19).

| Setting | Default | Range | Notes |
|---|---|---|---|
| `ammo.enabled` | true | | |
| `ammo.win_recovery_percent` | 50 | 0-100 | won battles only |
| `ammo.soldiers_per_supply` | 1 | 1-100 | replaces `ammo.troops_per_supply` (5) |
| `ammo.min_percent` | 0 | 0-100 | |
| `ammo.unsupplied_percent` | 100 | 0-100 | |
| `ammo.thrown` | false | | also scale troops' javelins, throwing axes/knives |
| `ammo.battle_use_percent` | 60 | 0-100 | |
| `ammo.measure_player_battles` | true | | |
| `ammo.town_supplies` | 125 | 0-5000 | replaces `ammo.town_stock` (25) |
| `ammo.town_supplies_per_day` | 25 | 0-5000 | replaces `ammo.town_restock_per_day` (5) |
| `ammo.ai_target_percent` | 100 | 0-200 | |
| `ammo.ai_keep_gold` | 1000 | 0-1000000 | |
| `ammo.start_percent` | 100 | 0-200 | |
| `ammo.player_start_supply` | 20 | 0-5000 | replaces `ammo.player_start_supplies` (4) |
| `ammo.supply_price` | 1 | 1-10000 | replaces `ammo.crate_value` (20); item value and exact restock price |
| `ammo.supply_weight` | 0.8 | 0-20 | replaces `ammo.crate_weight` (4) |
| `ammo.notify` | true | | |
| `ammo.heroes.enabled` | true | | heroes of player parties use the supplies |
| `ammo.heroes.thrown` | true | | heroes' javelins, throwing axes/knives too |
| `ammo.restock_menu` | true | | town menu option |

The new defaults keep the old totals in soldier loads: 125 = 25 crates x 5, 25 a day = 5 x 5, 20 = 4 x 5, and the
weight of a load is unchanged (4 / 5 = 0.8).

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

### Battle-ready troops (`tactics.troop_wake`)

A bug fix with its own switch (1.3.1; DECISIONS AT29-AT30). While a field battle deploys, the game keeps every AI
soldier unalerted with the AI paused. When deployment ends it wakes everyone in a formation: it alerts them,
un-pauses their AI, refreshes their picture of the enemy and their behaviour values. Soldiers who miss that wake stay
AI-controlled but unalerted. They keep their place in the formation and their shields up in a shield wall, but never
throw, charge or swing, even under Charge, and let the enemy cut them down. A player saw exactly that in a co-op
battle: tavern Sellswords in a shield wall threw no javelins and stood still after F1 F3. The automated squad test
(`tools\autotest.ps1 -Squad`) reproduces it with men left unalerted, and nothing in the game alerts them again.

`TroopReadinessLogic` repeats the game's own wake, step by step, for any soldier in a formation who is unalerted or
AI-paused. It checks every `tactics.troop_wake_seconds` (1 s) from a second after the local deployment ends, and at
once for the formations the player orders to charge. Alerted, unpaused soldiers and all orders are left alone, so
troops behave as the game intends. Only the machine's own AI-controlled soldiers count (Coop puppets and the
player's own character are never touched), and only field battles (open field, caravans, sally-outs). Hideouts, dialogue fights, sieges and naval
battles keep soldiers unalerted on purpose and are left alone. No Harmony patch.

The log shows the first six wakes of a battle with the soldiers' state before them ("Troop readiness: woke 4
soldier(s) (4 unalerted, 0 with the AI paused) in Defender (player) Infantry, 1.1 s after deployment (regular check);
before: eastern_mercenary unalerted, eastern_mercenary unalerted, eastern_mercenary unalerted and 1 more."), the
ordered men's state on the first three Charge orders ("Troop readiness: Charge ordered for Infantry (4 AI soldier(s):
4 alerted, 0 paused)."), and one line when the battle ends ("Troop readiness: 180 check(s) after deployment; every
soldier was battle-ready each time.", or how many were woken).

| Setting | Default | Range | Meaning |
|---|---|---|---|
| `tactics.troop_wake` | true | | Keep troops battle-ready |
| `tactics.troop_wake_seconds` | 1 | 0.25-10 | Seconds between two checks |

## 2. Where each part runs

| Part | Runs on |
|---|---|
| Armour values, supply value/weight | Every machine (static item data, from the settings in force) |
| Supplies tooltip line (Harmony Postfix on `ItemMenuVM.RefreshItemTooltips`) | The machine showing the tooltip (UI only, no campaign state) |
| Ammo cut at spawn (troops, and heroes of player parties) | The machine that simulates the soldier (Coop puppets are skipped) |
| Shot counting, second-mission start from the stock minus earlier shots | Single-player authority only |
| Battle consumption, carried-over fractions, town restock, AI purchases, starting supplies | Authority only (single player or Coop server) |
| Charge on leaving a battle that goes on (Harmony Prefix on the `PartyBase.MapEventSide` setter, never skips) | Runs wherever the setter runs; acts on the authority only (single player or Coop server) |
| Restock menu option | Machines with a player (shown); the purchase runs on the authority (request `ammo.restock`) at exactly `ammo.supply_price` per supply |
| Loot-sale skip (Harmony Prefix on `SellItemsAction.ApplyInternal`) | Wherever the campaign AI runs (authority) |
| Template tactics | The machine that runs the team's AI; teams containing Coop puppets stay vanilla on that machine |
| Battle-ready check (`TroopReadinessLogic`) | Every machine, for the AI soldiers it simulates (Coop puppets and the player's own character are skipped); field battles only |
| Messages | Machines with a local player |

## 3. How state reaches both players

* Settings: the campaign's settings travel in the save (infrastructure); clients load the host's save, so the armour
  curve, supply value, weight and all thresholds are identical everywhere. A settings change re-applies the armour
  values and the supply's value and weight.
* Supplies live in party and town item rosters. The server changes them only through `ItemRoster.AddToCounts`,
  `SellItemsAction` (AI purchases) and `GiveGoldAction` plus the town's gold and trade tax (restock), which Coop
  replicates (it syncs item rosters, hero gold, settlement gold and `Town.TradeTaxAccumulated`); clients never change
  campaign state.
* Ammo percentages are read from the (replicated) rosters at battle start on each machine: supplies, healthy ranged
  troops, and for player parties the healthy heroes and their battle equipment. Only whole supplies count, so every
  machine gets the same shares; the carried-over fractions stay on the authority (in co-op they only decide when a
  supply is removed and are not taken off the next battle's share; single player takes them off, AT26).
* A party leaving a battle that goes on: the server charges it the moment Coop's leave flow takes it off its side
  (the same setter); clients run the same setter when Coop applies the leave there, but do nothing (not the
  authority) and get the roster change from the server.
* Restock: the client sends a request over the mod's channel (SnsNet, Coop chat); the server checks that the sender's
  party is in that town, buys at most what the party needs, the market holds and the gold covers at exactly
  `ammo.supply_price` each: the supplies move from the market to the party (`ItemRoster.AddToCounts`), the hero pays
  the town (`GiveGoldAction.ApplyForCharacterToSettlement`), and the town's trade tax goes from its gold to
  `Town.TradeTaxAccumulated` as in a vanilla purchase (the tax rounded with a stable hash instead of `MBRandom`).
  Coop replicates the items and the gold. A refusal is shown to the player.
* Tactics decisions use only mission time and battle counts (no randomness); each team is steered by one machine.

## 4. Save safety

* Save data: one bool, `sns_ammo_start_v1` (starting supplies given), via the feature's own CampaignBehaviorBase. If
  unreadable it starts fresh (lords may get starting supplies once more) with a log warning.
* `sns_ammo_debt_v1`: one string, "partyId=fraction;..." (player parties' carried-over fractions of a supply, each
  below 1). Missing in older saves = nothing owed. Unreadable entries are skipped, an unreadable value starts fresh,
  both with a log warning; at worst a player's party loses less than one supply's worth of accounting. A save from
  the time of crates has its fractions converted with its crates (AT28).
* `sns_ammo_per_soldier_v1`: one int, 1 in every save made since 1.2.0 (supplies are soldier loads). Missing = a save
  from before 1.2.0, whose crates are converted once when it is loaded (AT28); unreadable = left as it is, with a log
  warning.
* `sns_ammo_start_players_v1`: one string, "heroId;..." (co-op players whose parties have had the player's starting
  supplies). Missing in older saves = none yet, so each player's party is topped up to `ammo.player_start_supply`
  once; unreadable = the same, with a log warning.
* Supplies are an ordinary module item saved by id in rosters; the id `sns_ammunition_supplies` is unchanged, so a
  save's old crates load under it and are then converted (AT28). Removing the mod: the game drops or replaces unknown items on
  load (standard for module items; to be confirmed in the removal playtest). No custom saveable types, no new
  saveable fields, no new save keys in this change.
* The new patches keep nothing: the measured shots of a battle (`AmmoLedger`) are not saved, as before; a battle
  interrupted by save and load falls back to the estimate.
* Armour values and tier overrides are not saved; they are rebuilt from the item XML and settings at every load.

## 5. Co-op risks and limits

* Shot counting needs the mission, which runs on a client; the server cannot see it, so in Coop every battle uses the
  estimate (`ammo.battle_use_percent`), heroes included. The after-battle supplies message (and its "you left the
  battle before it ended" form) appears only in single player; a co-op player sees the supplies drop.
* No second-mission correction in co-op: the server keeps no record of a mission's shots, so a co-op player who
  retreats and attacks again in the same battle starts the new mission from the whole stock (as before this change);
  the battle is still charged once, by the estimate, when it ends.
* `LeaveBattlePatch` sits on a method Coop patches too (`PartyBase.MapEventSide` setter: Coop's Prefix, Postfix and
  Finalizer). Ours is a void Prefix: it never skips the original or Coop's code (check-coop: RESULT PASS, 13 shared
  methods, none skippable). On the server it runs inside Coop's leave flow and changes the leaving party's item
  roster there, a change Coop replicates like any other. Coop clients run the setter too and do nothing.
* A party that leaves a battle and rejoins the same battle is charged its estimate when it leaves and again when the
  battle ends (only with the estimate, which cannot tell the two parts apart; rare).
* Co-op players' parties are lord parties on the server, and the AI top-up only left out the server's own main hero,
  so the server bought supplies for the other players with their gold when they entered a town. They are now left
  out with Coop's player check (`PlayerHeroes.IsHumanPlayer`), like the main party (AT24).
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
* The battle-ready check (AT29) runs in each game for that game's own AI soldiers. Coop keeps the host's own troops
  AI-paused, on purpose, while the host is still deploying; the check starts only a second after that game's own
  deployment ends, so it never wakes them early. It has not run in a co-op battle yet (the automated test can't host
  one). The reported battle's logs could not show the soldiers' AI state, so the cause there is inferred from the
  reproduction; the next co-op battle's "Troop readiness:" lines show whether the check had to wake anyone.
* The loot-sale skip is a Prefix returning false on the server: the sale never happens, so there is no roster or gold
  change to replicate (Coop 0.1.8 does not patch `SellItemsAction`; it replicates the roster and `Hero.Gold` changes).
* Players' parties on the server are lord parties. The campaign's start gives the player's supplies to the server's
  own main party, which is no player's, so each player's party gets `ammo.player_start_supply` (20) once, recorded by
  hero, the first in-game hour it exists on the server (a character that joins later included). Without them a new
  co-op character's heroes would draw on an empty stock and start their first battle with empty quivers.
* The supplies' tooltip line is UI only: each machine adds it to its own tooltip, from the campaign's
  `ammo.soldiers_per_supply`.

## 6. Playtest checklist

1. New campaign, let one in-game hour pass, check `sns.status`: Armour "N of M armour items buffed (strength 1)";
   Ammunition "20 Ammunition Supplies for N ranged troop(s), ... (one supply fills one soldier's quivers)". Expect:
   in the encyclopedia/inventory, a Mail Shirt shows body armour 35
   (was 25), a Heavy Scale Armor over Mail Hauberk 87; a Commoner Shirt still 3. Item tiers and prices unchanged.
2. Custom battle, a fully armoured knight vs. 3 unarmoured looters/peasants: the knight survives many blows and wins.
   Set `armour.strength` 0: values return to vanilla in the next battle.
3. Campaign, recruit about 20 archers, unequip the player's own bow or javelins, keep 20 supplies (100 %):
   battle-start message 100 %, full quivers. Sell 10 supplies: message 50 %, quivers half full. Sell all: 0 %,
   archers draw melee weapons.
4. Fight a battle where your archers shoot a lot and win: after-battle message "Ammunition: about X supplies shot,
   part recovered from the field; Y supplies used up, Z left". Y is about half of X. Lose, or retreat and leave:
   "nothing recovered", Y about X.
5. In a town market find Ammunition Supplies: hover it, the tooltip has the line "One supply fills one soldier's
   quivers."; the price is exactly 1 denar to buy and 1 to sell; the weight 0.8 each. Buy some; next day the stock refills by
   25 up to 125.
6. Watch an AI lord (encyclopedia party inventory, or after a battle against one): he carries about one supply per
   archer; after entering a town he still has them (not sold as loot) and tops up.
7. Field battle against Vlandians with many knights: message "The enemy fights as Vlandian Knight Army: ...". Expect
   the knights to stay in one group, flank and charge repeatedly while the infantry advances. Against Battanians
   (archer-heavy): the infantry and archers move to high ground and hold; Khuzait horde: horse archers circle and
   shoot, melee cavalry waits and charges later. Once your side is clearly winning big, the enemy reverts to vanilla
   behaviour (retreat).
8. Co-op: host and client in one battle; both see the same armour values; each sees his own ammo share; no errors in
   the Scarcity & Steel log; supplies bought by the host appear on the client's party screen.
9. Load a save made before the mod: lords receive supplies within the first in-game hour; save, reload, no second
   gift.
10. Bug #2 (heroes): give the player javelins (or a bow) and sell every supply. Next battle: message "Your quivers are
    at 0%: ...", the javelin stack (quiver) starts empty, and it stays empty battle after battle, also after losing or
    being captured and escaping. Buy 1 supply: next battle full stack (one supply fills one hero) and no quiver
    message. With 10 supplies and 10 archers: the troops' message shows 90 % (the hero took one of the ten loads
    first).
11. Exact accounting and the user's example: 1 supply, the player alone with a bow, win a battle shooting all his
    arrows (picking none up): after-battle message "Ammunition: about 1 supply shot, part recovered from the field; 0 supplies used up,
    1 left, 0.5 of it already used (0.5 for the next battle)". Next battle (single player) the quiver is half full,
    the battle-start message says 50%, and shooting it all removes the supply. Save and reload in between: the
    fraction is kept. In co-op the next battle's quiver is full (whole supplies) and a second such win removes it.
12. Restock menu: in a town with a market, after losing supplies, the town menu shows "Restock ammunition (N denars)"
    right after Trade, N = the missing supplies x 1; its tooltip names the count and "1 denar(s) each". Click: gold
    drops by exactly N, the supplies appear, the market's stock drops by the same, the option disappears (nothing
    missing). With too little gold the option is greyed out with a tooltip; with an empty market too.
13. Co-op: the client's own hero with javelins and no supplies starts empty (his machine); the client's restock click
    buys on the host at 1 denar each (gold and supplies update on both machines); a co-op battle charges the client's
    party an estimated fraction for its heroes (server log, `sns.status`). The client's party never gains supplies on
    entering a town by itself (no auto-buy for players).
14. Leaving a battle that goes on (single player): join an allied lord's battle with archers, fight, retreat from the
    mission and choose Leave while the ally fights on. Expect the message "Ammunition: you left the battle before it
    ended; about X supplies shot, nothing recovered; Y supplies used up, Z left", and no second charge when the ally's
    battle ends. Log: "<party> left a battle before it ended; Y supplies used up, nothing recovered."
15. Second mission of a battle (single player): lead a battle with archers, let them shoot most of their arrows,
    retreat, then attack again from the encounter menu. Expect the battle-start message "... (N Ammunition Supplies,
    about M supplies of them already shot in this battle)" and quivers filled only from what is left; the battle is
    charged once, when it ends.
16. Old save from 1.1.x (crates): load it. Expect the message "Scarcity & Steel 1.2: one Ammunition Supply now fills
    one soldier's quivers (a crate filled 5). Your N crates are now 5N supplies.", five times the old count in the
    party screen, weight 0.8 each, the log line "this save is from before 1.2.0 ... crate(s) in ... parties and
    settlements became ... Ammunition Supplies", the log warning "unknown setting" for `ammo.troops_per_supply`,
    `ammo.crate_value` and the other old keys found in settings.ini or the save, and the new keys at their defaults in
    the settings screen. Save, reload: no second conversion.
17. Co-op: the client's party joins a battle with the host's party, fights and leaves through Coop's leave while the
    battle goes on. Expect the server log "<client's party> left a battle before it ended; ..." and the client's
    supplies dropping on both machines; no error in either log.
18. Bug report 1.3.1 (co-op and single player): early game, hire a few Sellswords in a tavern and fight looters. Put
    the infantry in a shield wall and wait. Expect javelins thrown as the looters come in range. Press F1 F3 (Charge):
    expect them to break formation and fight. The log has "Troop readiness: Charge ordered for Infantry (N AI
    soldier(s): N alerted, 0 paused)" and, when the battle ends, "Troop readiness: ... check(s) after deployment;
    ...". If it says "woke N soldier(s)", the check caught the reported fault; send that log.

## 7. Decisions

* Curve = monotone cubic (PCHIP) through the five editable anchors, linear above 57: hits the spec anchors exactly,
  never decreases, no overshoot, and the gap grows with tier.
* The same curve maps head, leg and arm values too: one rule for all "defence values", so full kits gain consistently.
* Item tier frozen at vanilla: the buff must not move prices, loot quality or which items troops get.
* Horse harness off by default: the spec talks about soldiers' armour; horses are a separate balance question.
* Supplies are a real trade item in the party inventory: restocking in towns, buying, carrying weight and looting all
  work through vanilla systems, and Coop already replicates item rosters.
* Per party, not pooled across an army: the supplies sit in each lord's own inventory, which is where they are bought.
* One supply = one soldier's (or hero's) full load (AT17): the spec's "1 Archer ... 1 unit of ammunition". It replaces
  crates of five loads; `ammo.soldiers_per_supply` can still make a supply fill several soldiers.
* One supply costs exactly 1 denar (AT18): the spec's "exactly 1 gold coin for any given soldier or player to fully
  replenish". It is the item's value and the Restock option's exact price per supply; the trade screen charges it
  exactly too (AT27), through a TradeItemPriceFactorModel decorator for this one item (no Harmony patch).
* New key names for the six keys whose unit or default changed (AT19, RE30); the defaults keep the old totals in
  soldier loads (125, 25 a day, 20, weight 0.8 a load).
* Existing saves are converted once (AT28, replacing AT20's "no conversion"): a 1.1 campaign keeps its ammunition
  (each old crate becomes five supplies) instead of dropping to a fifth, which mattered most for AI lords in the field.
* Point 2 (AT21): the share is whole supplies over shooters; after a battle the shots are deducted, and the winners
  recover `ammo.win_recovery_percent` (50 %) of what they shot. In single player the fraction carried over is taken
  off the next battle's share (AT26, the document's "down to 50% usage"); in co-op it is not, because shares must come
  out the same on every machine and the fractions live on the authority only.
* Point 4 (AT22): only a win recovers anything; every other end deducts the shots with nothing recovered, including a
  party that leaves a battle that goes on, which is charged when it leaves (a void Prefix on the side setter, the one
  place every such exit passes through; it never skips Coop's own code there).
* Second mission of a battle (AT23): the stock minus the earlier missions' shots, so a retreat and a new attack don't
  refill the quivers. Single player only (the measured shots exist only there).
* Players' parties never auto-buy (AT24): the server bought supplies for co-op players with their gold.
* Tooltip line instead of an item description (AT25): items have no description field in v1.5.7; a UI-only Postfix
  adds one line to the item's tooltip.
* Heroes of player parties use the supplies (bug #2): the player's quiver refilled for free after every battle; AI
  lords' heroes keep their kit so the AI is not weakened by a rule it cannot see.
* Heroes before troops: the player and companions fight in person, a few supplies should go to their quivers first.
* Heroes' throwing weapons on by default, separate from `ammo.thrown`: the bug report is about the player's javelins,
  while troops' javelins stay as balanced before.
* A hero's demand counts every healthy hero with ammunition in the party, not only those in the battle: the share is
  fixed before the battle on every machine from replicated data.
* Exact (carried-over) accounting only for player parties: a single hero's shots are tiny and must not randomly cost a
  whole supply; AI lords keep the existing stochastic rounding (no new save data for hundreds of parties).
* Unpayable whole supplies are forgiven, the fraction kept: a party cannot owe more than it can carry.
* Restock as a menu option on top of the market: it buys exactly the missing supplies at exactly 1 denar each, from
  the market's stock, through calls Coop replicates (roster, gold, the town's trade tax as in a vanilla purchase).
* Win recovery = share of the spent ammunition comes back ("partly replenished"); a loss, retreat, flight, surrender,
  capture or early exit recovers nothing.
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
* Battle-ready safeguard (AT29): soldiers left unalerted or AI-paused after deployment are woken exactly as the game
  wakes everyone when deployment ends. The mod may change neither Coop nor the game's files, and the safeguard fixes
  the state whatever left it. Only that broken state is touched, so troops behave as the game intends.
* Its log lines (AT30) say in the next co-op battle whether it was needed and what state the ordered men were in.
