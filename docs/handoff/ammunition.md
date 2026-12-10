# Handoff: package "ammunition" (AT17-AT25)

Arrow logistics in supplies of one soldier at exactly 1 denar. Branch `worktree-agent-a2b4f9157026e2354`. The feature
doc `docs/features/armour-ammo-tactics.md` (arrow logistics parts) is updated; this file lists what the lead adds to
the files this package must not edit.

## Settings: renamed keys (RE30)

The six keys whose unit or default changed get new names. The old lines in settings.ini and in saves are ignored
with the usual "unknown setting" warning, and the new keys start at their defaults. No key was removed without a
replacement; the other ammo keys keep their names, defaults and ranges (only their help texts now say "supplies").

| Old key (default) | New key | Default | Range |
|---|---|---|---|
| `ammo.troops_per_supply` (5) | `ammo.soldiers_per_supply` | 1 | 1-100 |
| `ammo.crate_value` (20) | `ammo.supply_price` | 1 | 1-10000 |
| `ammo.crate_weight` (4) | `ammo.supply_weight` | 0.8 | 0-20 |
| `ammo.town_stock` (25) | `ammo.town_supplies` | 125 | 0-5000 |
| `ammo.town_restock_per_day` (5) | `ammo.town_supplies_per_day` | 25 | 0-5000 |
| `ammo.player_start_supplies` (4) | `ammo.player_start_supply` | 20 | 0-5000 |

The new defaults keep the old totals in soldier loads (25 x 5 = 125, 5 x 5 = 25, 4 x 5 = 20, 4 / 5 = 0.8).
`ammo.restock_menu` keeps its name: still on/off, but the option now charges exactly `ammo.supply_price` per supply.

Generated files to refresh with `tools/gen-docs.ps1`: docs/SETTINGS.md, the README settings block,
workshop/description.bbcode. Hand-written lines that still say "crate" or name old keys (not edited here):

- README.md "### 3. Arrow logistics" (replacement below).
- workshop/description.template.bbcode line 10 "Ammunition crates limit arrows": suggest "Ammunition Supplies limit
  arrows (1 denar a soldier)". workshop/WorkshopCreate.xml still holds the old 1.0.0 text.
- DECISIONS.md AT6 and AT12 ("crates"), SG5 ("supply crates", "about 4 denars"), SG6 (`ammo.player_start_supplies`,
  4): see below.
- COMPATIBILITY.md lines 118-120, section "3. Arrow logistics" and the removal note "fractions of ammunition crates"
  (replacements below).
- PLAYTEST.md co-op rows on starting crates, selling every crate and restock (about lines 185-195) and the "Arrow
  logistics" section (replacements below).

## DECISIONS.md

New rows (per-feature decisions, after AT16):

| ID | Decision | Reason |
|---|---|---|
| AT17 | One Ammunition Supplies is one soldier's (or hero's) full load (`ammo.soldiers_per_supply` 1), replacing crates of five loads; the item id `sns_ammunition_supplies` stays. | The spec: "1 Archer ... will need 1 unit of ammunition to supply his quiver". Keeping the id keeps old saves loading. |
| AT18 | A supply costs exactly 1 denar (`ammo.supply_price`): the item's value and the exact per-supply price of *Restock ammunition*, which still takes the supplies from the town's market (fewer if it has fewer) and pays the town, trade tax included. The trade screen keeps the game's market price (1-2 denars to buy, 1 to sell). | The spec: "exactly 1 gold coin ... for any given soldier or player to fully replenish". Fixing the trade screen too would mean patching the price model for one item. |
| AT19 | The six keys whose unit or default changed are renamed (`ammo.soldiers_per_supply`, `ammo.supply_price`, `ammo.supply_weight`, `ammo.town_supplies`, `ammo.town_supplies_per_day`, `ammo.player_start_supply`); the defaults keep the old totals in soldier loads (125, 25 a day, 20, weight 0.8). | RE30: saves and the ini keep every key's value. Same amount of ammunition in the world as before. |
| AT20 | Existing saves are not converted: each old crate loads as one supply, and a carried-over fraction of a crate as the same fraction of a supply. | No save code; the loss (four loads per old crate) is one-off, and AI lords, towns (25 a day) and the restock option (1 denar a load) make it up. |
| AT21 | Point 2 keeps today's reading: the share is whole supplies over shooters; after a battle the shots are deducted and the winners recover `ammo.win_recovery_percent` (50%) of them. One archer with one supply who empties his quiver and wins is left with half a supply. A carried-over fraction is not taken off the next battle's share. | The user's example. Shares must come out the same on every machine, and the fractions live on the authority only. |
| AT22 | Only a win recovers anything. Every other end deducts the shots with nothing recovered: a loss, the player retreating from a battle he leads, "Try to get away", surrender, capture, an AI side that runs, and a party leaving a battle that goes on, charged when it leaves (void Prefix on the `PartyBase.MapEventSide` setter). | Spec point 4. A party that left a running battle (joined someone's battle and left; a co-op leave; peace mid-battle) used to be charged nothing. |
| AT23 | A second mission of the same battle (retreat, then attack again) starts from the stock minus the earlier missions' shots; single player only. | A retreat and a new attack refilled the quivers for free; only single player counts the shots. |
| AT24 | Players' parties never auto-buy supplies; on a Coop server the other players' parties are left out with Coop's player check. | The AI top-up only left out the server's own main hero, so the server bought supplies for co-op players with their gold. |
| AT25 | The supplies' tooltip gets the line "One supply fills one soldier's quivers." from a UI-only Postfix on `ItemMenuVM.RefreshItemTooltips`. | Items have no description field in v1.5.7. |

Rewordings of existing rows:

- AT6: "The crates sit in each lord's own inventory" -> "The supplies sit in each lord's own inventory".
- AT8: add "(every other end recovers nothing: AT22)".
- AT12: "skips the crates" -> "skips the supplies".
- SG5: "Players' heroes draw ammunition from the party's Ammunition Supplies first; fractions of a supply carry over
  per party. | Bug #2: javelins refilled for free. A hero's full load costs 1 denar."
- SG6: "the player's starting supplies (`ammo.player_start_supply`, 20)" and "gave the supplies only to the save's
  main party".

## PLAYTEST.md

Replace the co-op rows on starting crates, selling every crate and restock (about lines 185-195) with:

- [ ] **S1** B's new character, an in-game hour after joining: open the inventory. **Expect:** 20 *Ammunition
  Supplies* (the host's log: "Ammunition: 20 supplies given at the start to <B's character>'s party (a co-op
  player)."), and B's first battle with a bow, a crossbow or throwing weapons starts with full quivers.
- [ ] **S1** B's character carries a bow, a crossbow or throwing weapons, and B has sold every *Ammunition Supplies*
  in a town: fight a battle. **Expect:** "Your quivers are at 0%: buy Ammunition Supplies in a town." on B's screen,
  and B's character starts with empty quivers and no javelins or throwing axes. One supply fills one hero's quivers.
- [ ] **S1** B, in a town, with fewer supplies than B's heroes and ranged troops need: *Restock ammunition (N
  denars)*, right after *Trade*, N = the missing supplies x 1. **Expect:** green "Ammunition: buying K Ammunition
  Supplies for N denars (the host makes the trade).", then within a second or two B's gold drops by exactly N and
  the supplies are in B's inventory. A, in the same town, sees the market's stock K lower. The server log has
  "Ammunition: <B's name> bought K Ammunition Supplies in <town> for N denars." and a `[net] … ammo.restock …:
  applied` line.
- [ ] **S1** B enters a town with fewer supplies than B's ranged troops need and does nothing. **Expect:** B's
  supplies and gold don't change (players' parties never auto-buy).

Replace the rows of the "## Arrow logistics" section with:

- [ ] **S1** A: the server log, within the first in-game hour after hosting, has "Ammunition: starting supplies given
  to N lord parties (M supplies) …". After a re-host it does not appear again.
- [ ] **S1** Both: in a town market, hover *Ammunition Supplies* and buy a few. **Expect:** the tooltip has the line
  "One supply fills one soldier's quivers."; the price is 1-2 denars to buy, 1 to sell; weight 0.8 each. The
  supplies appear in your inventory, and the town's stock drops by the same number on the other player's trade
  screen. The next day the town has restocked by 25, up to 125.
- [ ] **S1** Both: `sns.status`. **Expect:** the ammunition line "N Ammunition Supplies for M ranged troop(s), X% of a
  full load …(one supply fills one soldier's quivers)", and, when your character or a companion has a bow, a
  crossbow or throwing weapons, those heroes' share of a full load.
- [ ] **S2** With ranged troops, start a battle. **Expect:** on your own screen, "Ammunition: your ranged troops carry
  N% of a full load (X Ammunition Supplies)". Your heroes take full loads first, so N = (supplies − your heroes with
  ranged or throwing weapons) ÷ healthy ranged troops, at most 100%: 20 archers with 10 supplies and no hero with a
  bow carry 50%. Quivers hold that share. With 0 supplies, archers have no arrows and draw melee weapons.
- [ ] **S2** After a co-op battle with casualties. **Expect:** the supplies drop by an estimate (60% of the carried
  load, heroes included, is counted as shot; after a win, half of that comes back; after a loss, retreat or capture,
  nothing). There is no after-battle message in co-op.
- [ ] **S2** B's party joins a battle beside A's or an AI lord's party, fights, and leaves through Coop's leave while
  the battle goes on. **Expect:** the server log "Ammunition: <B's party> left a battle before it ended; N supplies
  used up, nothing recovered." and B's supplies lower on both screens; no error in either log.
- [ ] **S2** An AI lord's party (encyclopedia, or after fighting him) carries about one supply per archer, and still
  has them after entering a town.
- [ ] **S2** Single player: one archer (or the player alone with a bow) and 1 supply; win a battle shooting every
  arrow. **Expect:** "Ammunition: about 1 supply shot, part recovered from the field; 0 supplies used up, 1 left (0.5
  of a supply carried over)." A second such win removes the supply.
- [ ] **S2** Single player: join an allied lord's battle, fight with archers, retreat and choose *Leave* while the ally
  fights on. **Expect:** "Ammunition: you left the battle before it ended; about X supplies shot, nothing recovered;
  …", and no second charge when that battle ends.
- [ ] **S2** Single player: lead a battle, let the archers shoot most of their arrows, retreat, then attack again.
  **Expect:** the battle-start message adds "about M supplies of them already shot in this battle" and the quivers
  are filled only from what is left.
- [ ] **S1** Load a save from 1.1.x. **Expect:** every old crate shows as one *Ammunition Supplies* (same count),
  weight 0.8 each; the log warns "unknown setting" for `ammo.troops_per_supply`, `ammo.crate_value` and the other
  old ammo keys present in settings.ini or the save; the settings screen shows the new keys at their defaults.

## COMPATIBILITY.md

Feature table rows (lines 118-120):

| 3 Ammunition supplies (map) | `ammo.*` | authority; item data everywhere | Coop's inventory sync | `sns_ammo_start_v1`, item `sns_ammunition_supplies` | Medium |
| 3 Ammunition carried in battle | `ammo.*` | mission; leaving a running battle charged on authority (side setter Prefix) | read from synced inventories | – | Medium |
| 3 Heroes' ammunition, *Restock ammunition* | `ammo.heroes.*`, `ammo.restock_menu` | mission (each player's heroes); supplies used and purchases on authority (SnsNet); tooltip line UI only | Coop's inventory, gold and town sync | `sns_ammo_debt_v1`, `sns_ammo_start_players_v1` | Medium |

Section "3. Arrow logistics", changed points (the rest stays):

- *Ammunition Supplies on the campaign map*, where it runs: "… town restock, AI purchases (never for players'
  parties), the one-time starting supplies, supplies used and recovered after battles, supplies used by a party that
  leaves a battle before it ends, and keeping supplies out of AI lords' loot sales on the authority." One supply is
  one soldier's full load at 1 denar (`ammo.soldiers_per_supply`, `ammo.supply_price`).
- Save safety: "lords may get starting supplies once more (logged). The supplies are an ordinary module item,
  `sns_ammunition_supplies`, saved by id in inventories; a save from 1.1.x loads each old crate as one supply (no
  conversion)."
- Co-op risk, add: "A party that leaves a battle that goes on is charged when it leaves, by a Prefix on
  `PartyBase.MapEventSide`'s setter, a method Coop patches too (Prefix, Postfix, Finalizer). Ours is void and never
  skips the original or Coop's code; on the server it runs inside Coop's leave flow and changes that party's
  inventory, which Coop replicates. check-coop: RESULT PASS, 13 shared methods."
- *Ammunition carried in battle*: "the after-battle supplies message only in single-player"; "each machine reads the
  party's supplies from the synchronised inventory when the battle starts". Add: "Single player: a second mission of
  the same battle (retreat, then attack again) starts from the stock minus the earlier missions' shots. Not in co-op
  (the server sees no shots), where it starts from the whole stock as before."
- *Heroes' ammunition and Restock ammunition*: "draw on the supplies before the troops"; "supplies used after a
  battle, and the carried-over fraction of a supply: authority"; the purchase "is carried out at exactly
  `ammo.supply_price` per supply: the supplies move from the market to the party (`ItemRoster.AddToCounts`), the hero
  pays the town (`GiveGoldAction`), and the town passes the trade tax on to its owner as in a vanilla purchase, all
  calls Coop replicates; no more than the party needs, the market holds and the gold covers." State: "supplies and
  gold change on the server through vanilla calls …; only whole supplies count, so the shares agree." Save safety:
  "unpaid fractions of a supply"; "had their starting supplies". Co-op risk: "`ammo.player_start_supply` (20)"; log
  text "Ammunition: 20 supplies given at the start to <name>'s party (a co-op player)."; add "Tooltip line: UI only."
- Removal note (about line 948): "carried-over fractions of ammunition supplies".

## README feature list

Replace the bullets of "### 3. Arrow logistics" with:

**Ammunition Supplies** is a new trade good: one supply fills one soldier's quivers and costs 1 denar
(`ammo.supply_price`). Your ranged troops go into battle with the share of a full load your supplies cover (supplies ÷
ranged troops, at most 100%), and you and your companions draw on them first, javelins included
(`ammo.heroes.*`), so nothing refills for free. Battles use them up, counted in your own battles and estimated
elsewhere; only a win gives back half of what was shot, while a loss, retreat, flight, surrender or capture gives
nothing. *Restock ammunition* after *Trade* in a town buys just the missing supplies at exactly 1 denar each. Towns
restock 25 a day up to 125, AI lords buy their own, and you start with 20 (`ammo.player_start_supply`).

## Point 4: how each end was checked

Read in the game's IL (TaleWorlds.CampaignSystem) and Coop v0.1.8's source; none of it watched in play.

- Lost battle: the map event ends with a winner while the loser's parties are still on their side when
  `MapEventEnded` fires (parties are removed after it) -> charged, `won` false, nothing recovered.
- Surrender (`DoSurrender`): the other side wins -> as a loss.
- Captured: `StartCaptivity` does not take the party off the map event, so it is charged at the end; its inventory,
  supplies included, is looted, so after an escape the heroes start empty (bug #2 stays fixed).
- Retreat and *Leave* / "Try to get away" when the player leads his side: `PlayerEncounter.LeaveBattle` calls
  `FinalizeEvent` with no winner -> both sides charged, nothing recovered. "Try to get away" sacrifices troops through
  the party roster (no fake casualties) and drops 15% of each goods stack (supplies too, vanilla).
- AI side running away: the other side wins -> as a loss.
- Leaving a battle that goes on (the player joined someone's battle and leaves: `LeaveBattle` sets the side to null;
  Coop's server leave sets it to null too; peace mid-battle; leaving an army): was never charged. Fixed with
  `LeaveBattlePatch`; ended battles (`IsFinalized`) are skipped there, so nothing is charged twice.
- Retreat and attack again in the same battle: the second mission refilled the quivers from the whole stock. Fixed
  (single player).

## Other findings

- Co-op: the AI top-up bought supplies for the other players' parties on the server with their gold
  (`IsHumanPlayerCharacter` is only the server's own hero). Fixed (AT24).
- Trade screen: a value-1 item in the "arrows" category shows 1-2 denars to buy (usually 2: the game rounds a buying
  price up, never below 1) and 1 to sell. Only the restock option charges exactly 1.
- A weight of 0.8 works: the item's weight is a float and is written from the setting at load.

## Limitations (documented in the feature doc)

- A carried-over fraction is not taken off the next battle's share: one archer with one supply who empties his
  quiver and wins still starts the next battle with a full quiver; the supply goes after the second such win.
- A party that leaves a battle and rejoins the same battle may be charged its estimate twice (rare).
- In co-op there is no after-battle message and no second-mission correction.

## Patches added

- `LeaveBattlePatch`: void Prefix on `PartyBase.set_MapEventSide`, shared with Coop (never skips).
- `SupplyTooltipPatch`: Postfix on `ItemMenuVM.RefreshItemTooltips` (private), UI only.

check-patches with Coop's assemblies: 54 patch classes, 54 applied, 0 skipped, 0 failed. check-coop: RESULT PASS,
13 shared methods (was 12; the new one is `PartyBase.set_MapEventSide`), no skipping prefix on a shared method.

## Lead additions after review (AT26-AT28)

Made on main after merging (not in the package's branch). Apply these with the rest; where they contradict the rows and
lines above (AT18's trade-screen price, AT20, AT21's last sentence, the PLAYTEST price "1-2 denars" and the old-save
row), these win.

### DECISIONS.md (after AT25)

| AT26 | In single player the fraction of a supply the player's party already used (carried over, AT21) is taken off before the next battle's quivers are filled: one archer whose one supply is half used goes into his next battle with half a quiver. The after-battle message says what is left for the next battle ("1 left, 0.5 of it already used (0.5 for the next battle)"). Co-op keeps whole-supply shares. | The document's own example: "the 1 unit of ammunition supply will be down to 50% usage". In co-op the fractions live on the server and players' games hold the copy they loaded when joining, so shares there stay whole supplies to come out the same on every machine; the difference is at most one soldier's load. |
| AT27 | The trade screen also charges exactly `ammo.supply_price` (1 denar) per supply, buying and selling, through a TradeItemPriceFactorModel decorator that changes this one item's price. | "It costs exactly 1 gold coin": the game's market factor made the 1-denar item cost 1 or 2 to buy. A model decorator needs no Harmony patch and gives the same price on every machine. |
| AT28 | Replaces AT20. A save from before 1.2.0 (no `sns_ammo_per_soldier_v1` marker) is converted once, when its session starts, on the authority: every party's and settlement's crates become the supplies that hold as many loads (the save's own `ammo.troops_per_supply`, read from its stored settings, else 5), and a player's carried-over fraction of a crate becomes supplies (whole ones removed at once). A log line counts what was converted; in single player a message tells the player. Every later save carries the marker. | Without it a 1.1 campaign continued in 1.2 drops to a fifth of its ammunition, AI lords in the field included. It runs before anyone joins a co-op session (Coop's server loads the save first), so players receive the converted counts. |

### PLAYTEST.md ("New in 1.2.0")

Co-op:
- [ ] **S1** A hosts the 1.1.x co-op save. **Expect:** in the server log "Ammunition: this save is from before 1.2.0, when
  a crate held 5 full loads ...: N crate(s) in M parties and settlements became 5N Ammunition Supplies"; both players'
  party screens show five times their old supply count. Save on the host, both rejoin: no second conversion.
- [ ] **S1** Either, in a town's trade screen: Ammunition Supplies cost exactly 1 denar to buy and 1 to sell.

Either player (real game):
- [ ] **S2** Single player, the document's example: one supply, the player alone with a bow, win a battle after
  shooting every arrow and picking none up. **Expect:** "... 0 supplies used up, 1 left, 0.5 of it already used (0.5
  for the next battle)."; the next battle's start message says 50% and the quiver is half full.

### COMPATIBILITY.md (arrow logistics)

- Where it runs: add "A TradeItemPriceFactorModel decorator sets the supplies' trade price (every machine,
  deterministic; other items keep the game's price)."
- Save safety: add the key `sns_ammo_per_soldier_v1` (int, 1 since 1.2.0; missing = a save from before 1.2.0, whose
  crates are converted once on the authority when it loads). Replace "old crates load as supplies, one each" with
  "old crates are converted, five supplies each (the save's own crate size)".

### README feature list

Add to the arrow logistics paragraph: "A 1.1 campaign keeps its ammunition: each old crate becomes five supplies when
the save is loaded."
