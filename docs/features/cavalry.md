# Cavalry and horse charges (area C)

Spec section 6. Two features: `cavalry.ai` (battle behaviour of AI riders, charge fear) and `cavalry.combat`
(horse-charge maths for every horse on both sides).

Code: `src/ScarcityAndSteel/Features/Cavalry/`. Maths: `src/ScarcityAndSteel.Core/Cavalry/` (tests in
`tests/ScarcityAndSteel.Tests/Cavalry/`). Settings: `src/ScarcityAndSteel.Core/Settings/Areas/Cavalry.cs`.

| Part | Type | File |
|---|---|---|
| Cavalry AI (gallop, lance switch, cycle charge, spread targets, push, Follow Me, fear) | `MissionLogic` added in `OnMissionBehaviorInitialize` | `CavalryAiFeature.cs`, `CavalryMissionLogic.cs`, `CavalryState.cs` |
| Full-speed flag | Harmony postfix on `HumanAIComponent.GetDesiredSpeedInFormation` | `CavalrySpeed.cs` |
| Charge impact | Harmony postfix on `MissionCombatMechanicsHelper.ComputeBlowMagnitudeFromHorseCharge` | `ChargeImpactPatch.cs` |
| Knockdown/push-back, weight and speed, horse vulnerability | `AgentApplyDamageModel` decorator added in `OnGameStart` (campaign and custom battle) | `CavalryCombatFeature.cs`, `CavalryDamageModel.cs` |

## Features and settings

Every toggle and number is a setting (`sns.settings cav.`). The AI reads them once per AI tick (default every
0.1 s), the combat code at every hit, so changes apply at once. `cav.ai.tick_interval` = 0.1 s (0.05–0.5).

**Full gallop** (`cav.gallop.enabled` = on). Vanilla holds charging riders back to keep formation
(`GetDesiredSpeedInFormation` < 1). When a formation under a Charge/charge-to-target order is within
`cav.gallop.distance` = 70 m of the enemy (front-to-front gap: centre distance minus half of both depths), its local
AI riders get a full-speed flag that lifts that limit to 1. Off again only beyond 70 + `cav.gallop.hysteresis` = 10 m.
In later cycle charges (from the re-form line) each rider's own gap to the enemy is used.

**Lance switch** (`cav.lance.enabled` = on). A local AI rider whose horse is faster than `cav.lance.speed` = 6 m/s and
who carries a couchable lance (an item usage that requires a mount and is passive, the game's couch usage) wields it,
unless he holds a bow, crossbow or throwing weapon and his formation is not on hold-fire. One try per
`cav.lance.cooldown` = 4 s per rider, so the game's own weapon choice is not fought every tick.

**Cycle charge** (`cav.cycle.enabled` = on). Runs while a formation with local AI riders has a Charge order (target:
the formation already being charged, else the nearest enemy formation on foot) or a charge-to-target order on an enemy
formation on foot (the player's right-click on infantry/archers, or the AI team's own charge orders, which in this
game version are always charge-to-target on the closest enemy formation). Any other movement order ends it at once
and hands every rider back to the game. Per formation a machine runs Off → Charging → Regrouping → Charging … :
* On each charge the axis is fixed (formation centre, later the re-form point, towards the enemy centre); every rider
  gets a slot in a re-form line `cav.cycle.reform_distance` = 80 m beyond the enemy's rear (files
  `cav.cycle.file_spacing` = 3 m apart, at most `cav.cycle.max_files` = 15 wide, ranks `cav.cycle.rank_spacing` = 5 m;
  inside the map by `cav.cycle.boundary_margin` = 15 m). Slots are assigned by position so riders do not cross.
* A rider who has clashed (enemy within `cav.cycle.clash_radius` = 5 m) or reached the enemy front rides through:
  scripted move to his slot, never slowing, full speed. `cav.cycle.clear_margin` = 10 m past the enemy's rear he
  turns to the slot, reins in within `cav.cycle.slow_radius` = 20 m and is ready within `cav.cycle.arrive_radius` =
  8 m (halts facing the enemy).
* When `cav.cycle.ready_fraction` = 0.6 of the cycling riders are ready, or `cav.cycle.regroup_timeout` = 15 s after
  the first went through, everyone in the cycle charges again (vanilla charge movement, couched lances).
* Only riders with a couchable lance cycle, and only if the formation has at least `cav.cycle.min_lancers` = 3; the
  others (e.g. cataphracts with two-handed lances) stay in melee as vanilla.
* Enemy cavalry: when `cav.cycle.threat_count` = 8 enemy riders are within `cav.cycle.threat_radius` = 35 m of the
  formation (or of the re-form point while re-forming), the cycle stops and riders fight as vanilla; a new cycle
  starts only after the threat has been gone for `cav.cycle.threat_clear_time` = 3 s.
* If the AI re-targets mid-cycle, the new target is taken over at the next re-charge (at once if nobody has gone
  through yet or the old target is gone).

**Spread targets** (`cav.spread.enabled` = on). At the start of each charge every charging rider is assigned an enemy
of the charged formation: cost = sideways offset across the charge axis + `cav.spread.depth_weight` = 0.25 × distance
ahead; men behind the rider or more than `cav.spread.max_lateral` = 12 m to the side are not candidates; riders with
the clearest target choose first; at most `cav.spread.per_target` = 1 rider per enemy. The rider is locked on that man
(automatic target selection off, like the game's own task-force detachments) until he dies or the rider clashes.

**Push through crowds** (`cav.push.enabled` = on). A rider riding through or re-forming who is slower than
`cav.push.speed` = 3 m/s with `cav.push.count` = 3 enemy foot soldiers within `cav.push.radius` = 4 m spurs on for
`cav.push.duration` = 1.5 s towards a point `cav.push.distance` = 12 m ahead along the charge axis (never slow down,
no attacks, full speed).

**Follow Me** (`cav.follow.enabled` = on) = the vanilla Follow order on the player while he is mounted. Local AI riders
of the formation get slots in a column behind him (`cav.follow.back_offset` = 6 m, `cav.follow.file_spacing` = 2.5 m,
`cav.follow.rank_spacing` = 4 m, `cav.follow.max_files` = 5 wide), led by his velocity × `cav.follow.lead_time` =
0.6 s. They set off as soon as he moves faster than `cav.follow.moving_speed` = 1 m/s, ride at full speed while he
moves, never slow down while more than `cav.follow.slow_radius` = 12 m from their slot, and halt in their slot facing
his way when he stops. Slots are reassigned every 2 s or when the number of riders changes.

**Charge impact** (`cav.impact.enabled` = on). The horse-charge blow magnitude (speed² × squareness × charge damage) is
multiplied by factor², factor = `cav.impact.speed_factor` = 1.08 at or above `cav.impact.gallop_speed` = 7 m/s, 1 at or
below `cav.impact.min_speed` = 4 m/s, linear between (1.08² = 1.1664, about 17 % more).

**Knockdown and push-back** (`cav.knockdown.enabled` = on). For a charging horse hitting a man on foot: push-back cone
widened from the game's ±45.6° (contact squareness ≥ 0.7) to `cav.knockdown.push_angle` = ±60°; knockdown when
damage × `cav.knockdown.strength` = 1.5 ≥ health × (knockdown resistance − charge penetration) (the game's rule
at strength 1). As in the game, a man must be pushed back to be knocked down and a shrugged-off blow does neither.

**Weight and speed** (`cav.weight.enabled` = on). Charge weight = horse + horse harness/armour + rider's armour (spawn
equipment). Momentum ratio = weight / `cav.weight.ref_weight` = 450 kg × speed / `cav.weight.ref_speed` = 8 m/s.
Above 1 the push cone widens by `cav.weight.angle_gain` = 40° per unit, up to `cav.weight.max_angle` = 85° (heavy
knights push men aside with glancing hits). Knockdown = momentum × squareness × strength ≥
`cav.weight.knockdown_momentum` = 1 × (1 + resistance − penetration), which replaces the damage test (heavy knights
bowl men over even when slowed; fast light riders knock down men their weight alone would not). Damage is unchanged.

**Charge fear** (`cav.fear.enabled` = off, experimental). A local AI man on foot (not a hero, not a player) pushed back
or knocked down by a charging horse panics with chance by tier: `cav.fear.chance_recruit` = 0.5 at tier ≤ 1 to
`cav.fear.chance_veteran` = 0.05 at tier ≥ 6, × `cav.fear.side_mult` = 1.5 for side hits, × `cav.fear.rear_mult` = 2
for rear hits, × `cav.fear.formation_mult` = 0.4 in shield wall/square/circle, × `cav.fear.push_mult` = 0.6 if only
pushed. He runs `cav.fear.flee_distance` = 12 m away from the horse (no attacks) for a random
`cav.fear.min_duration` = 2 to `cav.fear.max_duration` = 5 s, starting after `cav.fear.knockdown_delay` = 2 s if knocked
down, then returns to his ranks. Morale is never touched.

**Horse vulnerability** (`cav.horse_damage.enabled` = on). Damage to horses × `cav.horse_damage.polearm_mult` = 6 from
polearm thrusts/pierce/passive hits (spears, pikes, lances, couched or braced), × `cav.horse_damage.javelin_mult` = 6
(0–20) from thrown javelins and throwing spears (1.5.0; DECISIONS CV20) and × `cav.horse_damage.missile_mult` = 3.5
from arrows and bolts. A thrown javelin is told apart by the weapon class of its thrown usage (the game's javelin
class); thrust in melee, a javelin is a polearm and takes the polearm multiplier, as before. Throwing axes, knives and
stones, swung polearms and swords do normal damage.

**Horse crashes** (`cav.crash.enabled` = on, 1.3.0; DECISIONS CV15–CV19). Every horse with a rider, on both sides, in
field battles, sieges, sally-outs and, since 1.6.0, tournament matches (CV21: before, a tournament never counted, so a
horse stopped dead against a wall there without harm).
* *Dead stop:* the horse was galloping (above `cav.crash.gallop_share` = 0.6 of its own top speed, at least 5 m/s) and
  is below `cav.crash.stop_speed` = 1.5 m/s within `cav.crash.stop_time` = 0.5 s of its last galloping moment. A
  rider reining in takes longer, so he never crashes.
* *Cause* (one is needed): a spear, pike or lance point hit the horse within the stop time + 0.5 s (thrust, piercing
  or passive, as for horse vulnerability), or an object is within 2.5 m of the horse's centre, ahead: 0.25 m thick
  probes at chest height (1.4 m: trees, walls) and knee height (0.6 m: rocks, fences) count objects only, never the
  ground, however steep (a horse also stops dead where the ground it may cross ends, at the foot of a hill or the
  battlefield's edge, without running into anything). Soldiers and horses ahead count only with `cav.crash.men` on
  (it is off). One crash per horse per 3 s.
* *Protection p* = average of three equal parts in 0..1: horse tier and saddle tier (harness slot, empty = tier 0),
  each `clamp((tier − 1) / 5)`, and Riding, `clamp((riding − cav.crash.riding_low) / (cav.crash.riding_high −
  cav.crash.riding_low))` with 25 and 200.
* *Horse damage* = speed² × the horse's charge damage (`MountChargeDamage`, the game's charge formula for an
  unarmoured man hit squarely) × the charge impact bonus (when `cav.impact` is on) × (1 − p) ×
  `cav.crash.damage_mult` = 1.
* *Throw chance* = `cav.crash.throw_chance` = 0.95 × (1 − p) × severity, severity = `clamp(speed / full)²` with full
  = `cav.crash.full_gallop_share` = 0.9 × top speed.
* Worst case (tier 0/1 horse and saddle, Riding ≤ 25, full gallop): all the damage, 95% throw. Best case (tier 6 horse
  and saddle, Riding ≥ 200): nothing, at any speed.
* Applied as two silent blows the horse and the rider deal themselves (like the game's fall damage): damage on the
  horse; on the rider, the dismount flag with 1 damage, so the game's own dismount throws him (the game applies a
  blow's flags only when it deals damage).
* The log has one "cavalry: horse crashes this battle:" line per battle ("this tournament:" for a tournament match)
  with counts (horses watched, top speeds, stops from a gallop by the time they took, dead stops, causes, riders
  thrown, damage).

## Where it runs

* Damage model and impact patch: every machine (they are inputs to hits, computed on whichever machine controls the
  attacker). Deterministic: only the hit's own data, spawn equipment and settings; no randomness. The javelin
  multiplier (1.5.0) is part of the same decorator and toggle, so a javelin hit on a horse is decided on the machine
  of the man who threw it.
* Cavalry AI: every machine, each steering only the agents it simulates (`MissionAgents.IsLocalAi`): single player
  steers all AI; in Coop the mission host steers NPC parties' riders and each player's client its own riders. Puppets
  are never touched. Active in field battles and sally-outs; in siege assaults only gallop, lance switch, spread
  targets and, if switched on, charge fear (its short panic run is the only scripted movement there: no cycle charge,
  push or Follow Me next to walls). Nothing runs during deployment.
* Full-speed flags are read by the game's parallel AI update (byte array, no locks, no allocations).
* Fear: rolled with `MBRandom` only on the machine that simulates the victim (Coop routes the blow there, so
  `OnAgentHit` fires there).
* Horse crashes: mission logic on every machine, watching only horses whose rider that machine simulates (controller
  AI or Player); puppets are skipped. The throw is rolled with `MBRandom` there.

## How state reaches both players

No state of ours is sent anywhere. The AI's results are ordinary agent movement, weapon wielding and speed, which the
game/Coop already replicate from the controlling machine. Combat results are computed once on the attacker's machine
and Coop transfers the whole blow (incl. knockdown/push-back flags) to the victim's machine; a thrown javelin's hit on
a horse (1.5.0) is one more such blow. Settings in force are the campaign's copy (the server's in Coop), so every
machine computes hits the same way.

## Save safety

Nothing is saved. All state (rider records, formation sessions, panic list, speed flags) lives in the mission
behaviour and is dropped at mission end. Removing the mod leaves saves untouched. The javelin multiplier (1.5.0) adds
one setting and nothing else: a campaign saved with 1.4.0 loads as before and uses its default, 6.

## Co-op risks and limits

* Formations with riders simulated on two machines (if Coop ever mixes them) run two independent cycle machines,
  one per machine, each with its own riders; the halves may re-charge at different moments.
* Host migration mid-battle: the old host hands its riders back (scripted moves and target locks cleared) as soon as
  they stop being local AI there; the new host picks them up from their current state and starts a fresh charge
  cycle, so a re-form under way at that moment is lost.
* Follow Me only follows the local player's own agent (a remote player's agent is a puppet here).
* Both Harmony patches are postfixes on methods Coop does not patch (checked for v0.1.8 and v0.1.9). The damage model
  is a decorator that passes everything it does not change to the previous model, so Coop's own blow handling
  (computing on the attacker's machine, applying on the victim's) is unaffected.
* Horse crashes: the two blows are self-dealt on the machine that owns the horse and rider. Coop applies blows on its
  own agents (and a horse carrying its own rider) locally and never forwards a self-dealt blow, so a crash happens
  once; Coop's mount sync carries the dismount, and its death replication a horse killed by the crash, to the other
  game. Not yet watched in a co-op battle.
* Javelins on horses (1.5.0) need nothing new from Coop: the same decorator decides the hit on the thrower's machine
  and Coop transfers the blow, as for spears and arrows. Not yet watched in play.

## Known limits (engine)

* A horse contact that does no damage never reaches the knockdown/push-back decision (the game only asks the model
  for damaging blows), so it cannot push or panic anyone.
* The game's weapon AI may switch a rider back to a sword in melee; the lance switch retries at most every 4 s.
* Scripted moves (ride through, re-form, push, Follow Me, panic run) override the formation's own movement for those
  agents; another mod scripting the same agents at the same time would conflict.
* Cycle charge targets formations on foot only; charges on cavalry are vanilla (gallop and lance switch still apply).

## Playtest checklist

1. Custom battle, your heavy cavalry (lances) vs. enemy infantry, order the cavalry to Charge: riders hold formation,
   then speed up sharply about 70 m out with lances couched; each rides at a different man (no clumps on one soldier).
2. Same battle, watch after the clash: lancers ride through and out the far side, form a line about 80 m beyond the
   enemy facing it, then charge again; this repeats. Swordsmen/cataphracts without couchable lances stay in melee.
3. During (2) give a Move order: every rider stops cycling immediately and obeys. Right-click the enemy infantry: the
   cycle resumes. Right-click enemy cavalry: plain vanilla fight.
4. Charge infantry while a large enemy cavalry group (8+) closes in: riders turn on the cavalry; cycling resumes a few
   seconds after the threat has gone.
5. Charge dense spearmen: riders stuck in the crowd spur forward and burst out instead of standing still.
6. Mounted, give your cavalry the Follow Me order and gallop off: they set off at once and keep up; stop: they ride up
   fast and halt in a column right behind you, facing your way.
7. AI-only battle (both sides AI cavalry vs infantry): AI cavalry also gallops in, rides through, re-forms, re-charges.
8. Horse archers with bows during a charge do not swap to lances; give them hold-fire and charge: they take lances.
9. Charge infantry at full gallop: noticeably more men knocked down and pushed aside than vanilla, including glancing
   hits by heavy knights; light riders at a trot knock few down. Charge damage rises with speed, up to ×1.1664
   (about 17 % more) at full gallop (`cav.impact`); the knockdown and weight rules themselves don't change damage.
10. Shoot horses with arrows and hit them with spears: they go down far faster (×3.5, ×6); swords unchanged.
11. `sns.set cav.fear.enabled 1`, charge recruits from the flank: some knocked-over recruits run a dozen metres and come
    back within ~2–5 s; veterans almost never; shield wall/square fewer; lords/companions/player never.
12. Toggle each `cav.*.enabled` off mid-battle: the behaviour stops within a tick and units revert to vanilla.
13. Co-op battle (two players): both players' cavalry and the host's NPC cavalry show the behaviours above, positions
    look consistent on both screens, no rubber-banding; `sns.status` shows steered riders on each machine.
14. On a tier 1 horse with no saddle and low Riding, gallop into a tree or a rock: the horse stops dead and is hurt,
    and you're thrown almost always. On a tier 6 horse with a tier 6 saddle and Riding above 200: nothing happens.
    Reining in hard never crashes; a gallop into a shield wall doesn't either (unless `cav.crash.men` is on).
15. Cheap cavalry charging braced spears or pikes: some horses stop dead on the points, are hurt more and throw their
    riders.
16. (1.5.0) Throw javelins or throwing spears at horses: ×6 damage, like a spear thrust; throwing axes and knives do
    normal damage. A javelin thrust in melee still counts as a spear (×6). `sns.set cav.horse_damage.javelin_mult 1`:
    thrown javelins back to normal damage.
17. (1.6.0) A mounted tournament match (an arena with horses): gallop into the arena wall. A tournament horse and
    saddle are low or middle tier, so with modest Riding the horse is hurt and you're often thrown; the log has
    "cavalry: horse crashes this tournament: ...". With a tier 6 horse and saddle and Riding above 200, nothing
    happens, as in battle.

## Decisions

* Cycle eligibility comes from the formation's movement order only (Charge / charge-to-target on foot): this is the
  one signal shared by the player, the vanilla team AI and other packages' tactics, so we never fight their orders.
* A target change by the AI mid-cycle waits for the next re-charge: avoids riders turning around every time the
  "closest formation" flips while they ride through.
* "Infantry" targets include archers and skirmishers (any formation that is not cavalry or horse archers): the spec's
  aim is riding through men on foot.
* Only riders with a couchable lance cycle; a formation needs 3 such riders: a lone lancer cycling looks silly and
  achieves nothing.
* Riders ride through the enemy without the no-attack flag (they strike in passing); pushing riders do use it (they
  must get out, not fight).
* Re-form slots: riders furthest ahead go deepest into the line so later arrivals do not cross them.
* Gallop is a speed-limit lift (postfix on the game's limiter) rather than scripted movement: riders keep the game's
  charge behaviour and targeting.
* Charge impact multiplies by factor² (impact ∝ speed²) and ramps in with speed so slow bumps are unchanged.
* Weight and speed replaces the damage-based knockdown test when on (damage stays unchanged, so a weight rule could
  not otherwise "bowl over men even when slowed").
* Thrown weapons do not get the missile multiplier: the spec names arrows and bolts. Since 1.5.0 thrown javelins and
  throwing spears get their own multiplier, 6 by default like spears, pikes and lances (DECISIONS CV20): the user asked
  that javelins hurt horses like spears and lances. Throwing axes, knives and stones stay unchanged. Same decorator
  and toggle as the other horse hits, so it is decided where the hit is computed and is the same on both machines.
* Tournament matches count for horse crashes (CV21, 1.6.0): the user charged walls in tournaments, saw the horse stop
  abruptly, and never saw charge damage or a thrown rider. The crash logic only watched field battles, sieges and
  sally-outs, and the game gives a tournament match none of those types; the game's tournament behaviour in the
  mission now marks it. Protection is unchanged, so top-tier horses, saddles and riders are still safe.
* Polearm hits count when thrust, pierce or passive (couched/braced); swung polearm cuts are normal damage.
* Circle counts as square for charge fear: it is the same anti-cavalry arrangement.
* Fear moves the man with a short scripted run (no attacks) instead of the game's retreat/rout: the rout state
  affects morale and battle results, which the spec rules out.
* AI work runs at 10 Hz per formation with reusable buffers and cached delegates: no per-frame or per-tick allocation.
