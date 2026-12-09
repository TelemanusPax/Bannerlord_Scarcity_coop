# Food & stockpiles: villages feed the towns, raids, refugees, hoarding, livestock and decrees

The user's asks: villages are the agricultural base and grow most of a town's food (defend the countryside or
starve); survivors of raided villages flee to the nearest friendly town and eat without working; raided villages'
fields recover over months; low approval makes townsfolk hoard food; the ruling lord can requisition it at an
approval cost; livestock is a separate reserve that doesn't spoil but eats fodder; in a siege or shortage the
governor can have it slaughtered into meat, which spoils fast. Lead design items 1-6 (food model, raid recovery,
refugees, hoarding and requisition, livestock and slaughter, Governance section).
Code: `src/ScarcityAndSteel/Features/Food/`. Pure logic: `src/ScarcityAndSteel.Core/Food/` (`FoodMath`, `FoodDay`,
`FoodDecrees`, `FoodPanel`, `FoodSerializer`, `FoodState`, `FoodRules`, `FoodText`). Settings:
`src/ScarcityAndSteel.Core/Settings/Areas/Food.cs`. Tests: `tests/ScarcityAndSteel.Tests/Food/`. Vanilla behaviour
quoted below was read from the v1.5.7 IL. No Harmony patches.

## Features and settings

"Approval" is `Town.Loyalty`. Percent settings are percents (60 = 60%).

| Feature (id) | What it does | Settings (default) |
|---|---|---|
| Food & stockpiles (`food`) | Always registered: the food model decorator, the behaviour that owns the food state, the SnsNet topics and the Governance section. Each part checks its own toggle every time it runs. Console: `sns.food` (every town and castle: stocks/limit, change, hoard, herd, meat, refugees, data source) and `sns.food <part of a name or id>` (also village records). | - |
| Villages feed their towns (`food.villages`) | Vanilla gives each bound village (hearth level + 1) × 6 food a day while it is Normal (6/12/18), 15 for a town's lands (10 for a castle) and the food items its market consumed. Now a working village gives base + per-100-hearths × hearths / 100: farming villages (main product by value is food or livestock: 149 on the map) in full, the others (125) at the other-village percent. A 300-hearth farming village gives 40 (vanilla 12), another kind 24. Lands × lands multiplier, market food × market multiplier, and the market is cut further so the villages' peacetime food is at least the minimum share of what the town grows (villages + lands + market). Nothing comes from villages or lands under siege (as vanilla). The tooltip keeps one line per village and per market category, under the game's names. | `food.villages` (on), `food.village_base` (10), `food.village_per_100_hearth` (10), `food.village_other_percent` (60), `food.village_min_share` (60), `food.lands_mult` (0.5), `food.market_mult` (0.5) |
| Raid recovery (`food.raid_recovery`) | When a village is looted its loot day is kept. Once it works again it yields 1 − penalty × (1 − days since looting / recovery days) of its food: 20% right after, 60% after 21 days, full after 42. Tooltip line "<village>: fields recovering from a raid". Its livestock deliveries are scaled the same way. Works on vanilla amounts too when `food.villages` is off. | `food.raid_recovery` (on), `food.raid_penalty` (80), `food.raid_recovery_days` (42) |
| Refugees (`food.refugees`) | When a village is looted, hearths lost (since the raid began; else estimated: a full raid leaves about 60.7%) × refugee share × people per hearth flee to the nearest town (not castle, not besieged) of its realm, else the nearest town whose realm isn't at war with it. A town takes at most cap-per-100-prosperity people; the rest move on. Refugees eat refugee-food per 100 people a day (2.5 = what 100 prosperity eats) and produce nothing (line "Refugees"). Each day the settle rate of each group settles: the home share goes home (1 hearth per people-per-hearth), the rest join the town (1 prosperity each, so they keep eating as townsfolk). Example: a 500-hearth village fully looted loses about 197 hearths; 295 refugees eat 7.4 food a day; after 30 days 55% of them are left. | `food.refugees` (on), `food.refugee_share` (30), `food.refugee_people_per_hearth` (5), `food.refugee_food_per_100` (2.5), `food.refugee_settle_rate` (2), `food.refugee_home_share` (50), `food.refugee_cap_per_100_prosperity` (25) |
| Hoarding (`food.hoarding`) | Towns only. Below the start approval, max rate × (start − approval) / start of the stocks vanish into the townsfolk's hoard each day (approval 20: 1.5%; 0: 3%); line "Hoarding". From the return approval the hoard comes back at the return rate a day; line "Hoarded food returning". In between nothing moves. Turned off, the hoard stays frozen. | `food.hoarding` (on), `food.hoard_start_approval` (40), `food.hoard_max_rate` (3), `food.hoard_return_approval` (60), `food.hoard_return_rate` (5) |
| Requisition decree (`food.requisition`) | The leader of the clan that owns a town seizes the requisition share of the hoard into the stores (only as much as fits), for an approval cost, at most once per cooldown. Needs hoarding on. Refusals: switched off, castle, not the owner's leader, cooldown (days left), nothing worth seizing, stores full. | `food.requisition` (on), `food.requisition_share` (80), `food.requisition_cost` (10), `food.requisition_cooldown_days` (30) |
| Livestock (`food.livestock`) | Towns and castles keep a herd outside the food stocks; it doesn't spoil. Cap: cap-per-100-prosperity × prosperity / 100 (prosperity 3700: 74 head); a herd above the cap (the town shrank) stops growing but keeps its animals. Working, not besieged bound villages add fill-per-100-hearths head a day per 100 hearths when their main product is livestock, the minor percent of that when they raise some livestock besides (also scaled by raid recovery). Every head eats fodder from the stocks each day (line "Livestock fodder"); when the stocks can't pay it, the starve-loss share of the herd dies that day instead. A fief starts at the start share of its cap the first time the mod sees it. | `food.livestock` (on), `food.livestock_cap_per_100_prosperity` (2), `food.livestock_fill_per_100_hearth` (0.5), `food.livestock_minor_percent` (25), `food.livestock_start_share` (50), `food.livestock_fodder` (0.03), `food.livestock_starve_loss` (10) |
| Slaughter (`food.slaughter`) | During a siege or a shortage (starving, or food for fewer than the shortage days at today's change), the owner clan's leader, the governor or the governor's clan leader slaughters 25, 50 or 100% of the herd: meat-per-head food each into the stocks (only as much as fits). That meat is part of the stocks: eaten first, and the spoil rate of what is left spoils each day (line "Meat spoiling"). | `food.slaughter` (on), `food.meat_per_head` (5), `food.meat_spoil_rate` (10), `food.shortage_days` (10) |
| AI decisions (`food.ai_decisions`) | Fiefs whose owner clan leader and governor are not players: when besieged or short of food, the owner requisitions a hoard of at least the minimum hoard if approval stays at least the minimum after the cost; when besieged and food lasts fewer than the slaughter days, a share of the herd is slaughtered each day. | `food.ai_decisions` (on), `food.ai_slaughter_days` (5), `food.ai_slaughter_share` (25), `food.ai_requisition_min_hoard` (50), `food.ai_requisition_min_approval` (20) |
| Governance section (`food.panel`) | "Food & stockpiles" (Order 20) on a town's or castle's page: stocks meter (fresh meat in its tooltip), daily change with the full breakdown, days the food lasts (warning below the shortage days), share grown by the villages, raided villages and how far they have recovered, refugees by village, hoard with what approval is doing to it, livestock meter, fresh meat, a Requisition button and three Slaughter buttons with confirmations and reasons when disabled. A co-op player's game asks the host's game for its own fiefs every refresh-days days and when the section opens. | `food.panel` (on), `food.client_refresh_days` (1) |

### Balance at the campaign start (simulated from the v1.5.7 map, garrisons 200/100)

| | Towns (53) | Castles (67) |
|---|---|---|
| Daily balance min / median / max | -65.8 / +21.5 / +105.8 | +9.3 / +47.4 / +120.1 |
| In deficit | 12 (5 below -20: town_V1 -65.8, town_EW1 -44.6, town_EW5 -43.5, town_EN3 -38.0, town_EN1 -20.3) | 0 |
| Villages' share of the food grown | min 60%, median 72% | median 93% |
| Balance with every village lost (median) | -64 | -18 |

The towns in deficit have few or small villages; the share floor makes them grow less (without it the worst is
-33.2). Villages under 300 hearths grow 4 hearths a day in vanilla, so within one or two months only 5 towns are
still short (worst town_EW1 -27.8); they then lose some prosperity until their food balances. The vanilla market
term was estimated (what keeps each town level in vanilla), so the real numbers will differ.

## Where each part runs

| Part | Runs |
|---|---|
| Food model decorator (`SettlementFoodModel`, `SnsSettlementFoodModel`) | Every machine. Deterministic: synchronised state (hearths, village states, sieges, sold items, prosperity), the settings and the best food state that machine has (`FoodView`). The daily food change is applied only by `Town.DailyTick`, which Coop runs only on the server; players' games use the model for tooltips and the section. |
| Daily step (`DailyTickSettlementEvent`, towns and castles) | Authority only: refugees settle (`Village.Hearth`, `Town.Prosperity`), the day's plan (herd growth, fodder, meat, hoarding), AI decrees. |
| Raid listeners (`VillageBeingRaided`, `VillageLooted`, `VillageBecomeNormal`) | Authority only: hearths at the raid's start, loot day, refugees. |
| Old village records cleanup (`DailyTickEvent`) | Authority only. On a co-op player's game the same event refreshes its own fiefs (query). |
| Requests `food.requisition` (key: settlement id) and `food.slaughter` (key: settlement id, body: percent) | Sent from the player's game (the section's buttons); checked (`request.Sender`, the same rules as the buttons) and applied on the authority. |
| Query `food.state` (key: settlement id) | Answered on the authority: that fief's record and its bound villages' records. |
| Governance section | Players' games only; never changes campaign state. |

## How state reaches both players

* Vanilla state this area changes, only on the authority and only through properties Coop synchronises (checked in
  Coop's v0.1.8 source): `Fief.FoodStocks` (the daily tick, requisition, slaughter), `Town.Loyalty` (requisition),
  `Town.Prosperity` (refugees joining the town), `Village.Hearth` (refugees going home).
* The area's own state (refugees, hoards, herds, meat, last requisition day, the day's plans, loot days, hearths at
  a raid's start) lives on the authority and in the save. A co-op player's game has it from the save it joined
  with. The Governance section asks the authority (`food.state`) when it opens and after each decree, and the
  player's own fiefs are asked every `food.client_refresh_days` days. The answer (one fief plus its villages,
  format `food1;d,<day>;T,...;V,...`) replaces the save's data for that fief until the next answer.
* Players' tooltips and the section use the best data they have: the last answer, else the joined save. The
  section says which ("Asking the host's game...", "The host's game can't be asked in this session..."). Vanilla
  terms are always current because their inputs are synchronised.
* The day's plan: right after a town's daily tick the authority works out tomorrow's flows (fodder, meat spoiling,
  hoarding or its return) and updates herd, meat and hoard at once; the food model shows them as lines, and the
  town's next daily tick applies them to the stocks through the game's own food change. Our listener and the
  game's town tick listen to the same per-settlement event; in v1.5.7 the game's runs first (added last, and the
  event calls the newest listener first), so each plan is applied by exactly one tick. A plan more than two days old
  is not applied (the step failed for that fief; logged).
* Settings: the campaign's copy (in the save; in co-op the server's) on every machine.

## Save safety

* One string under the key `sns_food_v1`: header `food1`, a `d,<day>` record, one `T,` record per town or castle
  (hoard, herd, meat, last requisition day, the plan, refugees per village) and one `V,` record per village with a
  raid on record (loot day, hearths when the raid began). Invariant-culture numbers, ordinal order. No saveable
  types, no fields on game objects.
* No data (new campaign or a save from before the mod): every fief starts fresh with herds at half their cap
  (logged). Unknown header: everything starts fresh (warning). A malformed or negative record: that fief or village
  starts fresh (warning with the count). Any exception while loading: fresh, logged.
* Village records are dropped once long recovered (max(recovery days, 84) + 1 days after looting).
* Removing the mod: the save loads; food stocks stay where they are and the vanilla food model takes over. Hoards,
  herds, meat bookkeeping and refugees vanish (they were never in the stocks); refugees who already settled stay as
  hearths and prosperity.
* Turning a part off removes its lines at once; its state stays in the save and is used again when it is turned
  back on.

## Co-op risks and limits

* **Stale numbers on a player's game.** For fiefs it hasn't asked about, a player's tooltips use the save it joined
  with: refugees, hoards and herds there can be weeks out of date. Only tooltips and the section are affected; the
  host applies the real numbers. Own fiefs are refreshed daily, any fief when its Governance page opens.
* **No message on the player's screen when a decree succeeds** in co-op (the host's log has it); the section
  refreshes with the new numbers. Refusals show as messages (SnsNet). A button enabled on stale data can still be
  refused by the host.
* **AI decrees need to tell players apart.** Single-player: the main hero. Co-op: Coop's
  `HeroExtensions.IsPlayerHero`, found by reflection (`FoodPlayers`, a local copy of the lookup recruitment uses). If
  it can't be found (another Coop version) AI owners don't requisition or slaughter at all, and the log says so once.
* **Settings changed mid-session** (`sns.set` on the host) apply on the host at once; players' tooltips follow when
  they rejoin.
* **Other mods' food models.** Our decorator adjusts the lines of the model registered before it by name, from the
  vanilla formulas; a mod that changes the village or lands amounts before us would be partly overridden.
* Refugees pick the nearest town in a straight line, not by road. A raid broken off before looting gives no refugees
  and no recovery penalty (vanilla hearth loss still applies).
* Successful decrees change only the fief they target; requisitioned food and meat fit only in the free room of the
  stores (anything else would be lost at the next tick).

## Playtest checklist

| Do | Expect |
|---|---|
| New sandbox campaign; console `sns.food`. | All towns and castles listed; herds about half their cap; hoards, meat and refugees 0; source Live. |
| Open the Governance window of a town, "Food & stockpiles". | Stocks meter, daily change (tooltip: one line per village, larger than vanilla; market categories smaller; "Livestock fodder"), "Food lasts", "Grown by the villages" at least 60%, livestock "x / y head". |
| Watch town_V1 or town_EW1 for a few weeks. | A deficit at first; stocks fall; prosperity starts falling once starving; the deficit shrinks as the small villages grow. |
| Loot a village bound to a town. | `sns.food <village>`: looted; the nearest town of its realm shows refugees ("From <village>: N") and a "Refugees" line; once the village is Normal again its town shows "<village>: fields recovering from a raid" (-80%, -40% after 21 days, gone after 42). |
| Watch the refugees' town for a month. | Refugees fall about 2% a day; the village's hearths and the town's prosperity rise a little. |
| Cheats on: `campaign.set_loyalty_of_settlement` to bring an owned town below 40 approval. | "Hoarding" line; the hoard grows about 1.5% of the stocks a day at 20 approval. |
| Click "Requisition hoarded food". | Confirmation with the amount; stocks +80% of the hoard (what fits), approval -10; then disabled: "won't stand another requisition for 30 days". |
| Raise approval to 60 or more. | "Hoarded food returning" line; the hoard shrinks 5% a day. |
| Own town or castle not besieged and not short: look at the Slaughter buttons. | Disabled: "Only during a siege or a food shortage (food for fewer than 10 days)". |
| Besieged: "Slaughter 25% of the livestock". | Confirmation (animals, food); herd -25%, stocks +5 per animal; "Fresh meat" row; next day a "Meat spoiling" line. |
| Follow an AI town under a long siege. | `sns.food <town>`: herd -25% a day once food lasts under 5 days; log "AI slaughter in ...". |
| Save, reload, `sns.food`. | Same numbers. |
| Load a save made without the mod. | Log "No food data in this save..."; herds at half their cap. |
| `sns.set food.villages off`. | Village and market lines back to vanilla in the tooltip at once. |
| Co-op: the client opens its own fief's food section. | Briefly "Refreshing the host's numbers...", then the host's numbers (compare with `sns.food` on the host). |
| Co-op: the client requisitions or slaughters in its own fief. | Stocks and approval change on both screens; the host's log shows the decree; the client's section refreshes. |
| Co-op: the client opens a fief it doesn't own. | Buttons disabled with the owner/governor reason. |

## Decisions

| Decision | Reason |
|---|---|
| Food model decorator; each change added as a delta under the game's own line name. | One tooltip line per village, lands and market category; other mods' models keep working underneath. |
| Village food = base + per hearth; farming villages full, others 60%. | "Villages are the agricultural base", scaled by size and kind; the median town gets about 72% of its food from villages. |
| Village kind from the village type's main product by value (food or livestock = farming). | Works for any village type, also modded ones, without a hand-written list. |
| The 60% rule is a cap on market food, measured against the villages' peacetime potential and peacetime lands. | Lead design ("villages at least 60% in peace"); a raid or siege lowers the food instead of letting the market make it up. |
| Raid recovery as a linear factor from the loot day, worked out when used. | Lead design (-80% over 42 days); no daily state; the same on every machine with the same data. |
| Refugees counted in people (5 a hearth, 30% of lost hearths), eating like the same number of prosperity points. | "More mouths without workforce" in one unit with the townsfolk; joining the town is then exactly 1 prosperity each. |
| Refugees settle 2% a day, half home, half town; capped by town size. | Lead design; a looted region refills slowly; a small town can't take a whole province. |
| Hoarding only in towns; castles have no townsfolk. | The ask is about civilians. |
| Custom flows planned on the authority right after each town's tick and applied by the game's next tick through the food model. | Stocks change only through the game's own tick (which Coop already synchronises); the tooltip shows exactly what will be applied; no double counting whatever the listener order. |
| Requisition and slaughter put in only what fits in the stores. | Food above the limit would be thrown away at the next tick. |
| Meat inside the stocks, eaten first, 10% of what is left spoils a day. | "Meat spoils faster" while vanilla stocks don't spoil; eating it first keeps the loss fair. |
| Herd outside the stocks, cap from prosperity, filled by herding villages, fodder from the stocks, 10% die when unpaid. | "Separate non-spoiling reserve needing daily fodder"; the countryside matters for it too. |
| Slaughter: owner clan leader, governor or the governor's clan leader; requisition: owner clan leader only. | "Governors can authorize slaughter"; requisition is the ruling lord's decree. |
| AI decrees only when players can be told apart. | Never decide for a human player's fief. |
| Herds start at half their cap. | New campaigns and old saves have a reserve from day one. |
| No Harmony patches; one behaviour, one model, SnsNet topics, one Governance section. | Least coupling with the game and Coop. |
| Texts inline as `{=sns_food_*}` TextObjects. | Brief: `sns_strings.xml` belongs to the lead. |
