# Armour buffs and culture battle tactics

Work package D. Spec section 4 (expensive armour buffs) and the battle-tactics part of 5. Spec section 3, arrow
logistics, was removed in 1.4.0 (DECISIONS AT31): ammunition works as in the base game. 1.5.0 adds two armour parts:
heavy throwables break shields, and auto-resolve counts the armour curve (DECISIONS AT32, AT33).

Code: `src/ScarcityAndSteel.Core/{Armour,Tactics}` (pure maths, unit tested), `src/ScarcityAndSteel/Features/{Armour,Tactics}`
(game side), `module/ScarcityAndSteel/ModuleData/sns_strings.xml`, settings in
`src/ScarcityAndSteel.Core/Settings/Areas/ArmourAndTactics.cs`. What is left of arrow logistics:
`Features/Retired`, `Core/Retired` and `ModuleData/sns_items.xml`.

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

### Heavy throwables break shields (`armour.shield_damage`, 1.5.0)

A thrown javelin, throwing spear or throwing axe that hits a shield does more damage to the shield, so a few of them
break it (DECISIONS AT32). Throwing knives and stones, arrows, bolts and every melee hit are unchanged, and so is the
damage that reaches the man behind the shield.

How: `ShieldDamageModel` (`Features/Armour/ShieldDamageFeature.cs`), a damage-model decorator over
`CalculateShieldDamage`, registered after the other three (`Order` 30: horse charges 0, siege defence 10, cleave 20;
none of them changes shield damage) in the campaign, Coop included, and in custom battles. It multiplies the shield
damage the models before it computed, so a throwing axe gets the multiplier on top of the game's own bonus for axes,
if any. A weapon's thrown usage is told apart by its weapon class (Javelin, ThrowingAxe), which its melee usage
doesn't have: a javelin thrust in melee or a throwing axe swung by hand does normal shield damage. No Harmony patch.
If no damage model is registered before ours, the log says so and heavy throwables do vanilla shield damage.
`sns.status` shows the multipliers and counts the javelin and throwing-axe hits on shields since the game started.

| Setting | Default | Range | Meaning |
|---|---|---|---|
| `armour.shield_damage.enabled` | true | | Heavy throwables break shields |
| `armour.shield_damage.javelin_mult` | 2.5 | 1-10 | Shield damage from a thrown javelin or throwing spear |
| `armour.shield_damage.throwing_axe_mult` | 2.5 | 1-10 | Shield damage from a thrown throwing axe |

### Auto-resolve counts the armour curve (`armour.autoresolve`, 1.5.0)

The game's battle simulation (auto-resolve, and the battles AI parties fight among themselves) decides each simulated
hit from the troops' tiers only, so the curve that makes good armour much stronger in real battles changed nothing
there (DECISIONS AT33). Now a simulated hit on a troop does

  factor = (damage of a typical hit against its armour now / against its vanilla armour) ^ `armour.autoresolve.strength`

of its damage, never above 1 and never below 0.25. A typical hit is a solid cut or thrust of magnitude 75 (an average
soldier's sword cut or spear thrust), cut and pierce equally likely, on the head (15 %), body (55 %), arms (15 %) or
legs (15 %), through the game's absorption formula (the one behind the peasant-and-knight figures above). The armour
values are the sums over every armour piece the troop wears: a regular troop's are averaged over all its battle
outfits, a hero's are read from his battle equipment. Troops in clothing keep their damage (the curve leaves clothing
alone); the better the armour, the bigger the curve's boost and the smaller the factor. Strength 1 carries the whole
real-battle reduction over, 0.5 half of it on a log scale (×0.25 in battle becomes ×0.5), 0 none. Nothing changes
while `armour.enabled` is off.

How: `ArmourSimulationModel` (`Features/Armour/ArmourAutoResolveFeature.cs`), a decorator over the combat simulation
model's `SimulateHit` for the struck troop, on both sides; the maths in `Core/Armour/AutoResolveArmour.cs`. No
randomness of its own. Regular troops' factors are cached until the armour values or the strength change; heroes'
are worked out at each hit. `sns.status` shows the mean factor of the game's regular troops by tier ("strength 0.5,
damage taken by tier T1 x1.00, ...").

| Setting | Default | Range | Meaning |
|---|---|---|---|
| `armour.autoresolve.enabled` | true | | Armour counts in auto-resolve |
| `armour.autoresolve.strength` | 0.5 | 0-1.5 | Share of the real-battle damage reduction carried into auto-resolve, on a log scale (1 = all, 0 = none) |

### Arrow logistics (removed in 1.4.0)

Removed at the user's request ("logistics and resupplying was too complicated"; DECISIONS AT31). Ammunition works as
in the base game: every soldier and hero starts each battle with full quivers, and there is no Ammunition Supplies
item to buy, carry or restock, no *Restock ammunition* option, no AI purchases and no settings area for it.

Saves from earlier versions still load. Their Ammunition Supplies load under the item id, which stays defined
(`sns_items.xml`, no longer merchandise, so no market, caravan or trader deals in it), and `RetiredAmmunitionBehavior`
takes every copy out of every party, town market and stash when such a save is loaded, on the authority. It logs
"Arrow logistics was removed in 1.4.0: took N Ammunition Supplies out of ..." and, when the player's own party held
some, shows "Arrow logistics has been removed: your party's N Ammunition Supplies are gone, ...". No refund: a supply
cost 1 denar. The old `ammo.*` settings in settings.ini or a save are ignored with a log warning (as for any unknown
key) and dropped when the settings are next written; the old save keys (`sns_ammo_*`) are read by nothing and the game
drops them on the next save.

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
| Armour values | Every machine (static item data, from the settings in force) |
| Shield damage from heavy throwables (`ShieldDamageModel`, 1.5.0) | Every machine (damage-model decorator, campaign and custom battle); each hit is computed on the machine that controls the attacker |
| Auto-resolve armour factor (`ArmourSimulationModel`, 1.5.0) | Registered on every machine; used where battles are simulated: authority only (single player or Coop server) |
| Template tactics | The machine that runs the team's AI; teams containing Coop puppets stay vanilla on that machine |
| Battle-ready check (`TroopReadinessLogic`) | Every machine, for the AI soldiers it simulates (Coop puppets and the player's own character are skipped); field battles only |
| Removing the old Ammunition Supplies from older saves (`RetiredAmmunitionBehavior`) | Authority only (single player or Coop server), when a session starts |
| Messages | Machines with a local player |

## 3. How state reaches both players

* Settings: the campaign's settings travel in the save (infrastructure); clients load the host's save, so the armour
  curve and all thresholds are identical everywhere. A settings change re-applies the armour values.
* Tactics decisions use only mission time and battle counts (no randomness); each team is steered by one machine.
* The old supplies of an older save are removed on Coop's server when it loads the campaign, before any player joins,
  so players receive a world without them.
* Shield damage (1.5.0) is a function of the hit alone (the weapon's class) and the settings, so it gives the same
  result on whichever machine computes the hit; nothing of ours is sent.
* Auto-resolve (1.5.0): battles are simulated on the authority only; Coop replicates the casualties and the battle's
  outcome, as for the game's own simulation.

## 4. Save safety

* Nothing of this area is saved. Armour values and tier overrides are rebuilt from the item XML and settings at every
  load. 1.5.0's shield damage and auto-resolve factor save nothing either (no save keys, no saveable types): both are
  worked out from the hit or the troops' equipment and the settings. A campaign saved with 1.4.0 loads as before and
  gets both at their defaults.
* Saves from before 1.4.0 hold arrow logistics' keys (`sns_ammo_start_v1`, `sns_ammo_debt_v1`,
  `sns_ammo_per_soldier_v1`, `sns_ammo_start_players_v1`; a bool, an int and two strings): nothing reads them any
  more, and the game drops them on the next save. Their Ammunition Supplies load under the still-defined item id and
  are removed at once (AT31).
* A save made with 1.4.0 or later and loaded in an older version would get starting supplies again (the old keys are
  gone); going back is not supported.

## 5. Co-op risks and limits

* Teams that mix several machines' soldiers (shared battles) fall back to vanilla tactics on the hosting machine, so two
  machines never give conflicting orders. AI-only teams on the host use the templates.
* The battle-ready check (AT29) runs in each game for that game's own AI soldiers. Coop keeps the host's own troops
  AI-paused, on purpose, while the host is still deploying; the check starts only a second after that game's own
  deployment ends, so it never wakes them early. It has not run in a co-op battle yet (the automated test can't host
  one). The reported battle's logs could not show the soldiers' AI state, so the cause there is inferred from the
  reproduction; the next co-op battle's "Troop readiness:" lines show whether the check had to wake anyone.
* Both players need the same version: a game still on 1.3.x would cut its own troops' quivers and ask a 1.4.0 host for
  *Restock ammunition*, which the host refuses ("nothing in this game handles 'ammo.restock'"). Coop refuses a
  different module version, which the version number takes care of.
* Shield damage (1.5.0) is decided in the game that computes the hit (the thrower's), like every hit in Coop's
  battles; the decorator passes everything else to the previous model and adds no patch. How the shield's damage then
  shows in the other game is Coop's own handling of a shield hit. Not yet watched in a co-op battle.
* Auto-resolve (1.5.0) runs only where battles are simulated (single player or Coop's server); players' games never
  simulate, so nothing has to agree. A mod that replaces the combat simulation model after ours without calling the
  previous one switches it off, as it would siege auto-resolve.

## 6. Playtest checklist

1. New campaign, check `sns.status`: Armour "N of M armour items buffed (strength 1)", and no Ammunition line.
   Expect: in the encyclopedia/inventory, a Mail Shirt shows body armour 35 (was 25), a Heavy Scale Armor over Mail
   Hauberk 87; a Commoner Shirt still 3. Item tiers and prices unchanged.
2. Custom battle, a fully armoured knight vs. 3 unarmoured looters/peasants: the knight survives many blows and wins.
   Set `armour.strength` 0: values return to vanilla in the next battle.
3. Field battle against Vlandians with many knights: message "The enemy fights as Vlandian Knight Army: ...". Expect
   the knights to stay in one group, flank and charge repeatedly while the infantry advances. Against Battanians
   (archer-heavy): the infantry and archers move to high ground and hold; Khuzait horde: horse archers circle and
   shoot, melee cavalry waits and charges later. Once your side is clearly winning big, the enemy reverts to vanilla
   behaviour (retreat).
4. Co-op: host and client in one battle; both see the same armour values; no errors in the Scarcity & Steel log.
5. Arrow logistics removed (1.4.0): a party with archers starts every battle with full quivers, also after a battle
   in which they shot everything; no town has Ammunition Supplies or the *Restock ammunition* option; the settings
   screen has no Arrow logistics area. Load a save from 1.3.x whose party carried supplies: the message "Arrow
   logistics has been removed: your party's N Ammunition Supplies are gone, ...", none left in the party screen or a
   town market, and the log line "Arrow logistics was removed in 1.4.0: took ... out of ...". Save, reload: no
   message.
6. Bug report 1.3.1 (co-op and single player): early game, hire a few Sellswords in a tavern and fight looters. Put
    the infantry in a shield wall and wait. Expect javelins thrown as the looters come in range. Press F1 F3 (Charge):
    expect them to break formation and fight. The log has "Troop readiness: Charge ordered for Infantry (N AI
    soldier(s): N alerted, 0 paused)" and, when the battle ends, "Troop readiness: ... check(s) after deployment;
    ...". If it says "woke N soldier(s)", the check caught the reported fault; send that log.
7. Heavy throwables (1.5.0): a battle with javelin throwers or throwing-axe men against shield infantry. Expect shields
   to break after far fewer throws than with `armour.shield_damage.enabled` off (×2.5); throwing knives, arrows and
   melee hits wear shields as before, and a throw the shield stops does no extra damage to its bearer. `sns.status`:
   "shield damage x2.5 from javelins, x2.5 from throwing axes; damage model on; N javelin and M throwing-axe hit(s) on
   shields".
8. Auto-resolve (1.5.0): auto-resolve a battle of well-armoured tier 5-6 troops against a larger force of tier 1-2.
   Expect fewer of the armoured troops to fall than with `armour.autoresolve.enabled` off. `sns.status`: "strength
   0.5, damage taken by tier T1 x1.00, ..." with the factor falling as the tier rises; with `armour.enabled` off,
   "armour buffs off, auto-resolve unchanged".


## 7. Decisions

* Curve = monotone cubic (PCHIP) through the five editable anchors, linear above 57: hits the spec anchors exactly,
  never decreases, no overshoot, and the gap grows with tier.
* The same curve maps head, leg and arm values too: one rule for all "defence values", so full kits gain consistently.
* Item tier frozen at vanilla: the buff must not move prices, loot quality or which items troops get.
* Horse harness off by default: the spec talks about soldiers' armour; horses are a separate balance question.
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
* Arrow logistics removed (AT31): the user decided logistics and resupplying were too complicated. Ammunition is
  back to the base game; the old item stays defined only so older saves load, is no longer merchandise, and is taken
  out of the world when such a save loads, with no refund (a supply cost 1 denar).
* Heavy throwables break shields (AT32, 1.5.0): a thrown javelin, throwing spear or throwing axe does 2.5 times the
  damage to the shield it hits, one multiplier for each; the user asked that larger throwables such as throwing axes
  and javelins deal more damage to shields. Knives and stones are the small throwables. The man behind the shield
  takes the same damage as before. A decorator over `CalculateShieldDamage`, deterministic, so it gives the same
  result on whichever machine computes the hit.
* Auto-resolve counts the armour curve (AT33, 1.5.0): the factor comes from what the curve does to a typical real
  hit, so auto-resolve follows the same curve without a second tuning table; the user asked that higher-tier troops
  weigh more in auto-resolve now that armour is so much stronger. Strength 0.5 (half the effect on a log scale)
  because the simulation already favours higher tiers, and the full effect would count it twice; never below 0.25.
