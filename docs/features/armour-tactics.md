# Armour buffs and culture battle tactics

Work package D. Spec section 4 (expensive armour buffs) and the battle-tactics part of 5. Spec section 3, arrow
logistics, was removed in 1.4.0 (DECISIONS AT31): ammunition works as in the base game. 1.5.0 adds two armour parts:
heavy throwables break shields, and auto-resolve counts the armour curve (DECISIONS AT32, AT33). 1.6.0 carries the
whole curve into auto-resolve (AT34) and adds two battle behaviours: spears first (AT35) and veteran infantry keep
together (AT36).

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

### Auto-resolve counts the armour curve (`armour.autoresolve`, 1.5.0; whole curve 1.6.0)

The game's battle simulation (auto-resolve, and the battles AI parties fight among themselves) decides each simulated
hit from the troops' tiers only, so the curve that makes good armour much stronger in real battles changed nothing
there (DECISIONS AT33). Now a simulated hit on a troop does

  factor = (damage of a typical hit against its armour now / against its vanilla armour) ^ `armour.autoresolve.weight`

of its damage, never above 1 and never below 0.25. A typical hit is a solid cut or thrust of magnitude 75 (an average
soldier's sword cut or spear thrust), cut and pierce equally likely, on the head (15 %), body (55 %), arms (15 %) or
legs (15 %), through the game's absorption formula (the one behind the peasant-and-knight figures above). The armour
values are the sums over every armour piece the troop wears: a regular troop's are averaged over all its battle
outfits, a hero's are read from his battle equipment. Troops in clothing keep their damage (the curve leaves clothing
alone); the better the armour, the bigger the curve's boost and the smaller the factor. Weight 1 (the default since
1.6.0, AT34) carries the whole real-battle reduction over, 0.5 (1.5.0's strength) half of it on a log scale (×0.25 in
battle becomes ×0.5), 0 none. Nothing changes while `armour.enabled` is off.

So the better-armoured side takes less damage from every simulated hit: it wins more auto-resolved fights and loses
fewer men, and the higher the tiers, the bigger the difference. Troop strength (the number the AI weighs before it
seeks or avoids a fight, and the bars shown before a battle) stays the game's: counting armour there too would change
every AI decision built on strength across the campaign, which goes beyond the request (AT34).

How: `ArmourSimulationModel` (`Features/Armour/ArmourAutoResolveFeature.cs`), a decorator over the combat simulation
model's `SimulateHit` for the struck troop, on both sides; the maths in `Core/Armour/AutoResolveArmour.cs`. No
randomness of its own. Regular troops' factors are cached until the armour values or the weight change; heroes' are
worked out each time. `sns.status` shows the mean factor of the game's regular troops by tier ("weight 1, damage taken
by tier T1 x1.00, ...").

| Setting | Default | Range | Meaning |
|---|---|---|---|
| `armour.autoresolve.enabled` | true | | Armour counts in auto-resolve |
| `armour.autoresolve.weight` | 1 | 0-1.5 | Share of the real-battle damage reduction carried into auto-resolve, on a log scale (1 = all, 0 = none); replaces 1.5.0's `armour.autoresolve.strength` (0.5) |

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

### Spears first (`tactics.spears`, 1.6.0)

The user's request: troops always prefer spears over other melee weapons, and "Troops can switch to their sidearms if
the number of dismounted enemies who are closer than 2m is greater than the number of mounted enemies who are closer
than 50m" (DECISIONS AT35). Every half second of a battle or siege, once deployment is over, `SpearsFirstLogic` looks at
each AI soldier the machine runs that carries a polearm (spear, pike, glaive, lance; a javelin is a throwing weapon)
and a sidearm (sword, axe, mace, dagger). It counts the enemies on foot within `tactics.spears.close_range` and the
mounted enemies within `tactics.spears.cavalry_range`; the sidearm is allowed while the first number is the larger,
and for `tactics.spears.hold_seconds` after that last held, so nobody switches back and forth while an enemy steps in
and out of reach. Otherwise the soldier is in polearm mode:

* the game's weights for choosing a weapon (the engine reads them; every soldier's are 1) become ×4 for the polearm and
  ÷4 for the sidearm (`tactics.spears.weight`); a postfix on the game's method that resets them keeps them while the
  soldier stays in polearm mode. For a soldier who also carries a bow, crossbow or throwing weapons only the sidearm's
  weight changes, so the choice between shooting and the polearm stays the game's;
* a soldier holding the sidearm is made to take the polearm back up, at most every 3 seconds. Nobody is made to put a
  ranged weapon away.

When the sidearm is allowed, the game's weights come back. The log has one line per battle ("Spears first
(steering): N soldier(s) with a polearm and a sidearm; in polearm mode X% of M look(s) with the polearm in hand, ...").

In sieges and sally-outs (1.7.0, DECISIONS AT37) soldiers are only weighted: nobody is made to take the polearm back
up, and a soldier working a siege engine, a stone pile or a ladder, or waiting in a ladder's queue, is left to the game
entirely (his weights come back). The user's request: the battle tactics "should not alter the AI during sieges"; in
the user's co-op siege on 1.6.0 soldiers were made to take the polearm up 475 times.

| Setting | Default | Range | Meaning |
|---|---|---|---|
| `tactics.spears.enabled` | true | | Spears first |
| `tactics.spears.close_range` | 2 | 0.5-10 | Enemies on foot closer than this (m) count towards the sidearm |
| `tactics.spears.cavalry_range` | 50 | 0-200 | Mounted enemies closer than this (m) count against it |
| `tactics.spears.weight` | 4 | 1-10 | The polearm's weight is multiplied and the sidearm's divided by this in polearm mode |
| `tactics.spears.hold_seconds` | 3 | 0-20 | How long the sidearm stays allowed after the rule last allowed it |

### Veteran infantry keep together (`tactics.cohesion`, 1.6.0)

The user's request: higher-tier infantry should stay close to the allies of their own unit even when charging, still
charge as fast as they can, and a lone veteran among recruits should not run ahead and get picked off (DECISIONS AT36).
Field battles only since 1.7.0 (AT37): siege assaults and sally-outs run as the game has them unless
`tactics.cohesion.sieges` is on, as the user asked ("on previous mod changes for tighter unit formations based on troop
tiers, this should not alter the AI during sieges"). In the user's co-op siege on 1.6.0 it slowed veterans 119 times and
each half-second check took 37.7 ms (crowded walls and ladders), against 0.6-0.9 ms in the autotest's field battles.
Every half second of a field battle, once deployment is over, `VeteranCohesionLogic` looks at each AI foot soldier the
machine runs of battle tier `tactics.cohesion.min_tier` (4) or more (heroes count as 7) in an infantry formation of at
least `tactics.cohesion.allies` + 2 soldiers. It holds the veteran to `tactics.cohesion.slow_speed` (35%) of its speed
while all of these are true:

* fewer than `tactics.cohesion.allies` (2) soldiers of its own formation are within `tactics.cohesion.radius` (5 m);
* it leads the others: it is more than half the radius (2.5 m) ahead of the centre of its formation's soldiers within
  four times the radius (20 m), measured along its own movement (with none of them within 20 m: it is farther than
  the radius from the formation's average position and moving further from it);
* it is moving (0.5 m/s or more);
* no enemy is within 2.5 m.

Any other time it runs at the game's speed: with its unit, level with or behind the others, or fighting. The first
1.6.0 build measured every veteran from the formation's average position. In a line of 120 men the flank soldiers are
15-30 m from it by design, so that rule slowed flank veterans advancing with the line, and in the autotest veterans
were alone more often with it than without (AT36). With the rule above, over 10 autotest battles (odd ones steered,
even ones only counted), veterans were isolated (fewer than 2 of their formation within 10 m) in 10.2% of their moving
looks against 13.3%, and led alone in 6.9% against 9.1%. The effect is modest and varies from battle to battle: two of
the five pairs of battles halved isolation, two were about even, one went the other way. The game's formation
movement sets every soldier's speed limit each time it runs (for a charging formation: none), so a transpiler swaps
that one call in `HumanAIComponent.ParallelUpdateFormationMovement` for ours, which keeps a slowed veteran's share (or
the game's own limit when that is lower) and passes everything else through. The log has one line per battle
("Veteran cohesion (steering): N veteran foot soldier(s) in infantry formations; of M look(s) while
moving: alone (fewer than 2 of their formation within 5 m) X%, isolated (within 10 m) Y%, leading alone Z%; still
leading alone half a second later at W% of full speed (L look(s)); slowed K time(s), ...").

| Setting | Default | Range | Meaning |
|---|---|---|---|
| `tactics.cohesion.enabled` | true | | Veteran infantry keep together |
| `tactics.cohesion.min_tier` | 4 | 1-7 | Lowest battle tier that counts as a veteran |
| `tactics.cohesion.radius` | 5 | 2-15 | Allies of the same formation closer than this (m) count as with the veteran |
| `tactics.cohesion.allies` | 2 | 1-8 | Fewer allies than this within the radius means alone |
| `tactics.cohesion.slow_speed` | 0.35 | 0.1-1 | Share of its speed a veteran leading alone is held to |
| `tactics.cohesion.sieges` | false | | Also in siege assaults and sally-outs (1.7.0; a battle against the besiegers' camp is a field battle) |

### Horse archers keep their distance (`tactics.horse_archers`, 1.13.0; DECISIONS AT38, AT39)

The user's report: horse archers "approach dense infantry formations", "allow themselves to be caught by enemy Cavalry" and
"fail to maintain separation from slower enemies". The game rides them in to 20 m and has them charge a formation that stands
alone. `HorseArcherFeature` corrects the order of the game's two behaviours for them, in field battles, while 30% of the
formation still has arrows:

* they ride round the nearest enemy foot `tactics.horse_archers.distance` (55 m) from its edge, or closer if their bows
  don't reach, and turn round before they come near another formation;
* when enemy cavalry comes at them and is, or in three seconds will be, within `tactics.horse_archers.cavalry_distance` (45 m),
  they fall back behind their own infantry, or to where most room is if there is none or the enemy's foot is already at it.
  Cavalry that is busy elsewhere doesn't drive them off. With the enemy's foot far away they shoot at the cavalry instead;
* on such an order they ride as fast as their horses can. The game holds a formation that moves to a place to a trot of
  4-6 m/s, and cavalry in a charge does twice that, so it always caught them.

Measured in test battles of 250 against 250 (COMPATIBILITY, "Testing status"): an enemy rider is within 10 m of them about a third
less of the time. They lose about as many men as before: a formation that fights until its arrows are gone still charges.

It runs on the machine that runs the team's AI, saves nothing, and sends nothing: the soldiers' movement is what Coop sends.

## 2. Where each part runs

| Part | Runs on |
|---|---|
| Armour values | Every machine (static item data, from the settings in force) |
| Shield damage from heavy throwables (`ShieldDamageModel`, 1.5.0) | Every machine (damage-model decorator, campaign and custom battle); each hit is computed on the machine that controls the attacker |
| Auto-resolve armour factor (`ArmourSimulationModel`, 1.5.0) | Registered on every machine; used where battles are simulated: authority only (single player or Coop server) |
| Spears first and veteran cohesion (`SpearsFirstLogic`, `VeteranCohesionLogic`, 1.6.0) | Every machine, for the AI soldiers it simulates (Coop puppets and the player's own character are skipped); battles and sieges |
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
* Spears first and veteran cohesion (1.6.0) act on each machine's own AI soldiers; what they then do (the weapon in
  hand, where they run) reaches the other players the way Coop sends any soldier's state.

## 4. Save safety

* Nothing of this area is saved. Armour values and tier overrides are rebuilt from the item XML and settings at every
  load. 1.5.0's shield damage and auto-resolve factor save nothing either (no save keys, no saveable types): both are
  worked out from the hit or the troops' equipment and the settings. A campaign saved with 1.4.0 loads as before and
  gets both at their defaults. 1.6.0's spears first and veteran cohesion save nothing either; the
  renamed weight key (`armour.autoresolve.weight`) gives running campaigns, PreDef among them, the new default of 1,
  and the old `armour.autoresolve.strength` in a save is ignored with a parse warning.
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
* Spears first and veteran cohesion (1.6.0) steer only the soldiers a machine runs itself, so in a shared battle each
  player's game steers its own troops and the host's game the AI's. Not yet watched in a co-op battle.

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
9. Whole curve (1.6.0): `sns.status` reads "weight 1, damage taken by tier T1 x1.00, ..." with lower factors than
   1.5.0's 0.5 gave. Auto-resolve the battle of item 8 again: the armoured side loses fewer men than in 1.5.0.
10. Spears first (1.6.0): a battle with spearmen who also carry swords or axes (Vlandian, Sturgian or Imperial
   infantry). Expect them to fight with their spears, also in the melee, and to draw the sidearm only when pressed by
   more footmen within arm's reach than there are horsemen around. Log: "Spears first (steering): ...".
11. Veteran cohesion (1.6.0): a few tier 5-6 infantry in one formation with many recruits; order a charge. Expect the
   veterans to run with the recruits instead of far ahead of them, and to charge at full speed once they're among
   them. Log: "Veteran cohesion (steering): ... slowed K time(s)".
12. Sieges (1.7.0): defend or attack a siege assault. Expect no "Veteran cohesion" line for it (turn
   `tactics.cohesion.sieges` on and it comes back); the "Spears first" line reports no soldier made to take the polearm
   up; men at engines, stone piles and ladders keep at them.

13. Horse archers (1.13.0): a field battle against Khuzaits. Expect their horse archers to circle at about 55 m, to ride off
   when your cavalry comes at them, and to charge only once their arrows are gone.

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
* Whole curve (AT34, 1.6.0): the user asked again that auto-resolve account for the improved armour "in terms of
  scaling and favoring the fights". The factor compares the curve with the troop's own vanilla armour, so the whole of
  it adds only what the simulation never saw: weight 1 under a renamed key. Counting the same factor in troop strength
  was tried in a test build and left out: it changes every AI decision built on strength (which fights parties seek or
  avoid, sieges, flight), more than was asked.
* Spears first (AT35, 1.6.0): the user's own rule for the sidearm, with a short hold against flicking between
  weapons. The engine's use of the weapon weights is undocumented, so a soldier holding the sidearm against the rule
  is also made to take the polearm back up; ranged weapons stay the game's choice.
* Veteran cohesion (AT36, 1.6.0): only the veteran who is alone and ahead of the others of his formation around him
  is slowed, so veterans with their unit still charge at full speed. He is measured against the soldiers around him,
  not the formation's middle, which flank soldiers are always far from. The game's speed-limit call is swapped in its
  caller, since the small method itself can be inlined there.
* Out of sieges (AT37, 1.7.0): the user asked that the tier-based formation change not alter the AI during sieges.
  Veteran cohesion runs in field battles only unless `tactics.cohesion.sieges` is on (a new key, off: nothing changes
  for anyone who never set it). Spears first keeps only its weights in sieges and never forces a weapon change there,
  and leaves anyone at an engine, a stone pile or a ladder entirely to the game: forcing a weapon change can take a man
  off the object he is working, and the siege AI expects those men to stay put. The attackers who froze on the ladders
  in the user's co-op siege froze after a player's game left the battle (CO33); this keeps the mod's steering out of
  the siege AI as asked whatever the cause.
