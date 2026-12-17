# Government and approval: population approval, unrest and rebellion, fief taxes, noble tax, Governance window

Second feature list, item 1 ("Kingdom Government & City Management"). Settings area "Government and approval"
(`gov.*`). Code: `src/ScarcityAndSteel/Features/Governance/`. Pure logic: `src/ScarcityAndSteel.Core/Governance/`
(`Approval`, `TaxRates`, `AiTax`, `HearthTax`, `NobleTax`, `RebellionClock`, `GovState` and its save format).
Tests: `tests/ScarcityAndSteel.Tests/Governance/`. Window: `module/ScarcityAndSteel/GUI/Prefabs/SnsGovernance.xml`,
brushes `GUI/Brushes/SnsGovernanceBrushes.xml`. Vanilla behaviour quoted below was read from the v1.5.7 IL.

Off in Middle-earth since 1.10.0 (DECISIONS ME20): every `gov.*` setting gives way there, so loyalty, security and taxes
are the game's and TAOM's own and the Governance window is gone. In a Middle-earth save from 1.9.0 its government data
has no effect any more. Calradia is unchanged.

## Features and settings

**Approval is the game's loyalty** (`Town.Loyalty` of towns and castles, 0 to 100), shown as "Approval". Villages
show the approval of the town or castle they belong to. Nothing new is stored for it, so the game's own screens,
AI and rebellion code keep working on the same number.

| Feature (id) | What it does | Settings (default) |
|---|---|---|
| Population approval (`governance.approval`) | `SettlementLoyaltyModel` decorator (class `SnsApprovalLoyaltyModel`, innermost: Order −100). Each day approval moves toward a **target**: up by 10% of the gap, down by 15%, at most 5 points, never past it. The target is the sum of: **living conditions** 46 (poorest) to 78 (richest) by prosperity on a scale per type (towns 1,500 to 7,500, castles 400 to 1,400); **food** (fed: nothing; stores falling and running out within 14 days: up to 40% of the living conditions, growing as the last day nears; stores empty: 90%); **security** (50 neutral, 0 costs 10, 100 adds 4); **taxes** (below); **realm policies** (the game's daily policy effects × 10 × 50%); **buildings, notables, issues and governor perks** (the game's daily effects × 10 × 50%; includes daily projects such as festivals); **foreign rule** (−10 × the share of the people not of the realm's culture × the culture area's conquest multiplier; without the culture mixture: −10 while the owner clan's culture differs from the settlement's, the game's rule). Clamped to 0..100. The governor's Honor bonus on a rising approval is kept (game rule). Results with defaults, security 50 and nothing else: a fed town settles at 46 (poorest) to 78 (richest); a starving one at 5 to 8, falling from fed to below 15 in 9 days (1,000 prosperity), 13 (4,500) or 17 (the richest); the poorest starting town, fed, fully foreign and at security 30 settles at 33, above the unrest line. The tooltip line reads "Approval moving toward 58 (fed, modest living)". | `gov.approval.enabled` (on), `.rate_up` (0.10), `.rate_down` (0.15), `.max_daily_move` (5), `.living_poor` (46), `.living_rich` (78), `.town_poor_prosperity` (1500), `.town_rich_prosperity` (7500), `.castle_poor_prosperity` (400), `.castle_rich_prosperity` (1400), `.low_food_days` (14), `.low_food_share` (0.4), `.starving_share` (0.9), `.security_pivot` (50), `.security_low` (10), `.security_high` (4), `.policy_strength` (0.5), `.other_strength` (0.5), `.poverty_hardship` (0.6), `.foreign_rule` (10), `.content_from` (60) |
| Taxes in approval (part of the above) | Rate 100% or below never costs approval. Above 100% the cost is 30 × (rate − 1) × (0.15 + 0.85 × hardship); below 100% the gain is 10 × (1 − rate) × (0.3 + 0.7 × hardship). Hardship = 1 − (1 − food hardship) × (1 − poverty): food hardship is 1 when starving and up to 0.44 while the stores run out; poverty = 0.6 × (1 − prosperity share). At 200%: a rich fed town −4.5, a poor fed town −19.8, a starving town −30. At 0%: +3, +7.2, +10. | `gov.tax.high_weight` (30), `.min_hardship` (0.15), `.low_weight` (10), `.low_base_share` (0.3) |
| Unrest and rebellion (`governance.rebellion`) | The game's lines move: unrest (the game's rebellious state, `Town.InRebelliousState`) at approval **at or below 30**, rebellion possible at or below **15** (with the campaign option "high rebellion": 45 and 25; vanilla 35/25 and 60/50). A rebellion also needs **14 days in a row** at or below the rebellion line, counted daily on the authority and saved; a change of owner restarts the count. After that the game's own daily check decides (by chance, and only when the militia are at least 1.4 times as strong as the garrison and the realm's lords in the town), and the game's rebellion runs as usual. Castles never get the rebellious state or a rebellion (game rule). Warnings to the player of their own towns: unrest starts, the rebellion line is reached, calm again (2 points of margin, so a town resting on a line does not repeat them). | `gov.rebellion.enabled` (on), `.unrest_line` (30), `.rebellion_line` (15), `.days` (14), `.high_unrest_line` (45), `.high_rebellion_line` (25), `.warnings` (on) |
| Fief tax rates (`governance.tax`) | Each town, castle and village has a tax rate, 0% to 200% of the game's tax in steps of 10%, default 100%. Set by the leader of the clan that owns it (slider in the Governance window). Towns and castles: the daily tax (`CalculateTownTax`, what the owner and the realm's share collect) × rate, shown as a "Tax rate 120%" line. Villages: the owner's share of the villagers' sales and income (`GetVillageTaxRatio`, which the game's `CalculateVillageTaxFromIncome` also reads) × rate; above 100% hearth growth is up to 25% slower (at 200%), below 100% up to 10% faster (at 0%); a shrinking village is left alone. Market tariffs are unchanged. A village's rate does not change approval (its people share their town's). | `gov.tax.enabled` (on), `.default_rate` (100), `.max_rate` (200), `.step` (10), `.village_hearth_high` (0.25), `.village_hearth_low` (0.10) |
| AI tax rates (`gov.tax.ai.enabled`) | Daily, on the authority, for fiefs whose owner clan is not led by a player: below 35 approval or with food running short the lord heads for 60%; above 70 and fed for 130%; otherwise a rate below 100% returns to 100% and a higher one stays. One step (10%) a day. A village follows its town's or castle's approval and food. A player's fief never changes by itself. | `gov.tax.ai.enabled` (on), `.low_approval` (35), `.high_approval` (70), `.low_rate` (60), `.high_rate` (130) |
| Noble tax (`governance.noble_tax`) | Each vassal clan of a realm pays the ruling clan a share of its positive daily gold change (default 3%, a player ruler sets 0% to 10%; AI rulers keep the default). Mercenaries and the ruling clan pay nothing; a clan with a loss that day pays nothing. `ClanFinanceModel` decorator, outermost (Order 1000), so the taxed income includes every other area's lines: vassals see "Crown tax", the ruler "Taxes from nobles". | `gov.noble_tax.enabled` (on), `.default_rate` (3), `.max_rate` (10) |
| Saved state and requests (`governance.state`) | No toggle: keeps tax rates, noble tax decrees, rebellion days and the noble tax ledger in the save and answers `gov.tax`, `gov.noble_tax` and `gov.state`, so switching a part off loses nothing. | none |
| Governance window (`governance.window`) | Gauntlet movie `SnsGovernance`: "Governance" in the town, castle and village menus (before "Wait here for some time", with a readout "Governance (approval 63, content)"), the governance hotkey on the campaign map (default Ctrl+F7: the settlement you are in, else your realm; `ui.hotkey_governance`), and `GovernancePanels.Open` from other areas. A settlement page and a realm page (tabs), each listing every registered section by Order: text, lines, meters (tone colours), sliders (committed once when let go, the value shown while dragging), buttons (confirmation when the section asks for one; a disabled control shows why on hover). Refresh lets the sections ask for fresh state; the window rebuilds when a section reports a change, when an answer arrives and every half hour of campaign time, in place when the layout is unchanged (the scroll position stays). Esc or Close shuts it. | `gov.window.enabled` (on), `.menu_readout` (on), hotkey in the Interface area |

Sections of this area: **Approval** (settlement, Order 0: meter with zones rebellion risk / unrest / content and a
mark at the target; today's change with the game's lines; the target and its parts with tooltips; tax collected
because of approval (game rule: from 75 up to +20%, at or below 50 down to −50%, below 25 none); the unrest effects;
days at or below the rebellion line), **Taxes** (settlement, Order 10: slider; today's tax or a village's taxed share
and hearth growth; effect on approval; what the AI lord does), **Approval of the realm's fiefs** (realm, Order 0:
the realm's towns and castles, lowest approval first (up to 40, then a count of the rest), with each one's target on
hover) and **Noble tax** (realm, Order 10: slider; what reaches the ruling clan today; each vassal clan's payment and
income). Sections of other areas (for example the diplomacy area's Wars and War goals) appear in the same window
without any code here.

Console: `sns.status` shows each feature (approval: how many of the game's five loyalty parts it found, which should
be 5/5; rates, decrees, gold on its way to rulers, the state's fingerprint, the hotkey and the number of sections).

## Where each part runs

| Part | Runs |
|---|---|
| Loyalty, tax, hearth and clan finance decorators | Every machine; deterministic functions of synchronised game state, the campaign settings, the replayed culture mixture and the saved tax rates (no randomness, clocks or files). The game applies their results on the authority; elsewhere they feed tooltips and the window. |
| Rebellion clock (`RebellionClockPatch`, postfix on `RebellionsCampaignBehavior.CheckRebellionEvent`) | Authority only (checked; Coop also registers `RebellionsCampaignBehavior` on the server only). It only turns a "rebels rise" answer into "not yet" while the town has fewer than the required days. |
| `GovernanceBehavior` daily tick: rebellion days, AI tax rates, noble tax owed to fallen realms | Authority only. |
| Noble tax payment | The game's daily clan tick (`CalculateClanGoldChange` with withdrawals), authority only: a vassal's "Crown tax" goes into the realm's ledger (saved), the ruling clan's own tick takes the whole ledger as "Taxes from nobles". Elsewhere the same lines are estimates on today's incomes. |
| Requests `gov.tax`, `gov.noble_tax`; query `gov.state` | Handled on the authority (single-player: inside the call). Refused unless the sender leads the clan that owns the fief / rules the realm. |
| Window, menus, hotkey, unrest warnings | Every machine with a player; display only. Warnings cover the local player's own clan. |

## How state reaches both players

* Approval, prosperity, security, food stocks, the rebellious state, owners, governors: game state Coop synchronises
  (`Town.Loyalty`, `Town.Security`, `Town._prosperity`, `Town.InRebelliousState` and so on are in its town sync).
  The meter, zones and warnings read only those.
* Tax rates, noble tax decrees, rebellion days and the ledger live in `GovState` on the authority. A player's game
  has the values from the save it loaded on joining, plus the answers to `gov.state` queries, sent when the window
  opens or is refreshed (for the settlement shown and, on a village's page, its town; for the realm shown). After a
  player changes a rate the game shows it at once and asks the host again, so a refusal puts it back.
* Culture shares for foreign rule: the culture area's mixture, replayed on every machine (read-only here).
* Settings: the campaign's copy (the host's in co-op), as everywhere.

## Save safety

* One string under the key `sns_gov_v1`: header `sns_gov 1`, then lines `t <settlement> <rate>`, `n <kingdom> <rate>`,
  `d <town> <days>`, `l <kingdom> <gold owed>`. Fiefs at the default rate and towns with no days are not written.
  No saveable types, no fields on game objects.
* No data (new campaign, or a save from before this area): every fief at the default rate, no decrees, no days (logged).
  An unreadable header: a fresh start with a warning. Unreadable lines are skipped with a warning.
* Removing the mod: loyalty stays where it was (a normal game value) and the game's own rules take over; taxes are the
  game's again. Noble tax already paid by vassals but not yet taken by the ruler's daily tick (at most about a day's
  worth, or more while a co-op player ruler waits, see below) is lost.
* Switching a part off takes effect at once and keeps its saved data: tax rates return when fief taxes are switched on
  again; gold in a ledger is still delivered while the noble tax is off; rebellion days are cleared while the
  rebellion part is off.
* A realm destroyed with gold still in its ledger: the authority pays it to the last ruler if alive, else drops it
  (logged).

## Co-op risks and limits

* **Stale rates in a player's game.** AI lords change tax rates on the host; a player's game learns them only from the
  next `gov.state` answer (opening or refreshing the window on that settlement). Until then its tooltips and window
  estimates for that fief use the old rate. Gold, approval and rebellions are decided on the host with the right
  rate, and the window asks when it opens and rebuilds when the answer arrives, so the window is current a moment
  later.
* **Noble tax and Coop's paused gold.** Coop's own prefix on `DefaultClanFinanceModel.CalculateClanGoldChange` skips a
  player clan's daily gold change while its leader is in a settlement or a battle (or disconnected), depending on
  Coop's options. A player vassal's income is then zero, so it pays nothing that day. A player ruler's ledger is not
  touched while the ruler is in a settlement or a battle (whatever Coop's options say) and is paid in full on a later
  day; nothing is lost. A disconnected player ruler out on the map still receives it (Coop pauses the rest of their
  gold change, not this line). A save taken while a ledger waits carries it.
* **Requests travel over Coop's chat** (SnsNet). While it can't be reached, the sliders are read-only with the reason
  on hover. A refused request shows a red message in the player's game.
* **Other areas' daily loyalty pushes.** An outer decorator that adds a fixed amount every day still works, but against
  approval's pull it moves the resting point by about ten times its daily size (+0.5 a day ≈ +5 approval). Areas that
  want a lasting effect on approval should become a part of the target instead (ask this area).
* **The game's own rebellion code is unchanged** (militia, garrison, the rebel clan, the recruitment area's
  no-free-troops postfix on `ApplyRebellionConsequencesToSettlement`). Only the start condition gains the day count.
* **Thresholds on day one.** A fresh campaign starts with loyalty 49 on average and 30 at the lowest (the lead's
  measurement). A town exactly at 30 counts as in unrest until its first daily move, which takes it above the line:
  every starting town that is fed and has security 30 or more has a target of at least 40 (tested for the starting
  prosperity range of towns and castles).

## Playtest checklist

| Do | Expect |
|---|---|
| New sandbox campaign; open a town's menu. | "Governance (approval NN, steady)" above "Wait here for some time"; its tooltip names the window. Castles and villages have it too (villages show their town's approval). |
| Choose it (or press Ctrl+F7 on the map inside a settlement). | The Governance window: a tab for the settlement and one for your realm (if you have one); sections Approval, Taxes, then other areas' sections by their Order. Esc closes it. `sns.status` lists `governance.approval` with "game loyalty parts bound 5/5". Hover every row: each line, meter and slider explains itself. |
| Approval section of a fed town. | The meter with red / amber / green bands under it and a gold mark at the target; "Heading toward NN (fed, modest living)"; Food "fed"; Living conditions between 46 and 78. "Change today" matches the town's loyalty tooltip in the game's own screens. |
| A town whose food runs out (besiege it, or watch one under siege). | Food turns negative while the stores run out, then "starving"; approval falls 15% of the gap a day (at most 5) and goes below 15 within 9 to 17 days, depending on prosperity. |
| Your own town: drag Taxes to 200% and let go. | The value shows while dragging; on release one change: "Tax today" grows, "Effect on approval" turns negative (small in a rich fed town, large in a poor one). Taxes at 50% give a small bonus. A town you don't own: slider greyed, hover says who sets it. |
| Your village at 200%, then 0%. | "Share taxed" doubles / goes to 0; "Hearths" shows the rate line, growth a quarter slower / a tenth faster. |
| Let a town fall to 30 or below. | A yellow message "Unrest in X: approval 29 …"; the town's tournament stops and notables there raise no new volunteers (game rules). Back above 32: a green "X is calm again". |
| Keep it at or below 15. | A red "X may rebel …" message; the Approval section counts "Days at or below 15: N of 14". No rebellion before day 14; after that one comes only when the militia outnumber the garrison 1.4 to 1. A strong garrison keeps it. |
| Realm page as a vassal. | "Approval of the realm's fiefs" (lowest first) and "Noble tax": 3%, your clan's daily payment; your clan finance tooltip shows "Crown tax". |
| Become ruler (or start a kingdom); set the noble tax to 10%. | "To the ruling clan today" rises; next day your gold change shows "Taxes from nobles" equal to the sum the vassals paid ("Crown tax" lines). Mercenary clans pay nothing. |
| Save and reload. | Rates, decrees and rebellion days are as before (log: "Loaded N tax rate(s) …"). |
| Co-op: the client sets a tax rate on their own fief. | Applied on the host (the host's window shows it after a refresh); a rate on someone else's fief is refused in red. The client's window after Refresh shows the AI lords' current rates and the host's rebellion days. |
| Co-op: the client rules a realm while inside a town for a few days. | "Taxes from nobles" is paid on the first day the ruler is back on the map, in full. |
| Settings: switch "Population approval" off. | Loyalty follows the game's rules again at once (tooltip shows the game's lines); the window says approval is off but still shows the meter. |

## Decisions

| Decision | Reason |
|---|---|
| Approval is `Town.Loyalty`, not a new number. | The game's screens, AI, tax and rebellion code already use it; Coop already synchronises it; nothing new to save. |
| A target and a daily step toward it, instead of the game's daily pushes plus drift. | Bounded and readable ("moving toward 58"); every lasting influence is a target part, so nothing runs away; rises 10% and falls 15% of the gap (hardship is felt quickly), capped at 5 a day. |
| Living conditions 46 to 78 by prosperity per settlement type. | Spec: poorer people approve less even when fed, but a fed poor town stays far above unrest; castles have their own prosperity scale. |
| Food dominates: up to 40% of living conditions lost as stores run low, 90% when empty. | Spec: basic needs first; a starving town reaches the rebellion line within about two weeks, a fed one never comes near it. |
| Taxes scale with hardship; 100% or less never costs approval. | Spec: taxes hurt only when they keep people from affording necessities; low taxes are a small bonus. |
| Policies and the game's other daily effects at 50%, as target points (daily × 10 × strength). | Spec: "leniently on relevant policies"; the same conversion the game's drift implies (a daily +1 settles 10 higher). |
| Foreign rule is a target part; the culture area's daily term is skipped while approval is on. | Lead's request: a daily push would move the resting point tenfold. Same fading formula as the culture area (realm share and its multiplier). One check added to `Features/Culture/SnsSettlementLoyaltyModel.cs`, nothing else there. |
| Vanilla loyalty sources: food stocks → replaced by the Food part; security → replaced by the Security part; owner culture → replaced by Foreign rule; loyalty drift → replaced by the step; policies, projects (festivals and games and other daily projects), issues, notables' support, governor perks → folded in at 50% (read from the game's own part methods on a private copy of its model); the governor's Honor bonus on a rising change → kept. | Lead's checklist: every source is either a part of the target or deliberately replaced; none is lost silently. |
| The decorator does not call the inner loyalty models while approval is on. | Works whichever decorator wraps the other; inner daily terms (culture's) can't push the resting point. Outer ones still add to the result (documented risk). |
| Lines "at or below", 30 / 15, high-rebellion 45 / 25, read back from the model chain for display. | Same comparison as the game's `InRebelliousState`; the window and warnings always agree with the game's state. |
| Rebellion needs 14 days at or below the line, counted on the authority and saved; postfix on `CheckRebellionEvent` only. | Spec: rebellions only after sustained misery; the rest of the game's rebellion (and the recruitment area's patch on its consequences) stays untouched. |
| Castles: no unrest or rebellion, "unhappy" zones only. | The game never gives castles the rebellious state; low approval still costs their tax. |
| Tax rates in the area's own state, applied by scaling `CalculateTownTax` and `GetVillageTaxRatio`; tariffs unchanged. | A slider per fief without new saveable types; the game's village income code reads the ratio through the model chain. |
| AI rates: one 10% step a day toward 60% (approval < 35 or food short) or 130% (approval > 70 and fed). | Deterministic on the authority; lords ease off before unrest and squeeze content towns; slow enough to watch. |
| Noble tax through a saved ledger: vassals pay into it in their tick, the ruling clan's tick empties it. | Clans tick at different moments; this moves exactly what was paid, creates and loses no gold, counts nothing twice. A ±0.25 correction keeps the game's rounding of the day's change exact. A depth guard stops recursion when estimating. |
| Noble tax on the positive daily gold change, outermost decorator. | Spec: a small share of a noble family's income; outermost so every other area's income and costs are in it. |
| Generic window: every section's rows rendered by kind, rebuilt in place when the layout is unchanged. | Other areas add sections without touching this code; scroll position and slider drags survive rebuilds. |
| Villages show their town's or castle's approval; a village's tax rate doesn't change it. | The game has no village loyalty; villagers belong to their town's people (the game also stops their volunteers during its unrest). |
| An extra realm section, "Approval of the realm's fiefs". | Not asked for; cheap, and a ruler sees the troubled fiefs at a glance. |
| Menu readout in the option's own label, not the menu's description text. | Clean: no patch to the game's menu text; one option in three menus. |
| Unrest warnings poll the local clan's towns every two seconds with a 2-point margin to calm down. | Synchronised loyalty only, so it works the same in co-op players' games; no message spam at a line. |
