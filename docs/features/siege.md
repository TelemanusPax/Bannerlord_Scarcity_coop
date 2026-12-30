# Sieges: stronger defenders, a 1:2 auto-resolve, a patient AI, more ammunition, gentler hand stones, captures

Sieges work package. The user's request: in a siege the defenders are worth two attackers each ("a lower ratio of
1:2"), in auto-resolve outcomes and in battle, where every defender gets +100 % health and +100 % damage.
(Stockpiles and refugees belong to the food package.) 1.7.0 adds the user's requests "For sieges, defensive
ammunition should be increased by 5x. This includes arrows, fireballs, stones. This would additionally be cool if the
ammunition also scaled based on a city upgrade. So maybe a range of like 4x-8x ammo." and "Regular stones thrown by
hand should barley have any AOE and kill/deal damage to 1-2 Units Max. Stones launched by catapult should remain the
same as vanilla. Fireball should also remain same as vanilla for both thrown and launched". 1.7.5 adds "Make so that when
mercenaries (The player) take castles by themselves, they take it for themselves and not the empire they are with."

Code: `src/ScarcityAndSteel.Core/Siege/SiegeBalance.cs`, `SiegeAmmo.cs` and `MercenaryCapture.cs` (pure rules, unit tested in
`tests/ScarcityAndSteel.Tests/Siege`), `src/ScarcityAndSteel/Features/Siege` (game side), settings in
`src/ScarcityAndSteel.Core/Settings/Areas/Siege.cs` (area "Sieges").

"Siege assault" below means the besieged settlement's side fighting off an assault on its walls (map event type
Siege; in battle a mission with siege team AI, or the lord's hall fight that follows it). Sally-outs and battles
outside the walls (relief armies, ambushes of the siege camp) are ordinary battles. "Defenders" are everyone on the
besieged side: troops, heroes and players.

## 1. Features and settings

### Stronger defenders in battle (`siege.defence`)

* Regular defenders are built with `siege.defender.health_mult` (1.25; 2 until 1.7.3) x their health limit and health, on every machine
  when the agent is built (`SiegeDefenceMissionLogic.OnAgentBuild`).
* Defending heroes (the player, companions, lords) keep their normal health bar and take damage divided by
  `siege.defender.health_mult` from any source instead (same number of hits to bring them down). Reason: a hero's
  health is written back to the campaign (vanilla when he leaves the battle, Coop after every blow and at the end), and
  a doubled health bar would come back as healed wounds.
* Every hit a defender lands on an attacker (or on an attacker's horse) does `siege.defender.damage_mult` (1.1; 2 until 1.7.3) x damage,
  after all other damage rules (armour, cavalry), in a damage-model decorator (`SiegeDefenceDamageModel`).
* Unchanged: walls, gates and siege engines (hits without a victim agent), shields (shield damage is a separate
  calculation), friendly fire, horses' health. Missiles from a siege engine that a defender operates (ballista,
  mangonel) count as his hits: the game passes them through the same damage calculation with the operator as attacker.
* Applies in campaign and custom-battle sieges.
* Message (`siege.defender.notify`): at the start of the assault, "Siege assault: the defenders fight with 2x health and
  deal 2x damage to the attackers."

### Defenders' ammunition by wall level (`siege.ammo`, 1.7.0)

* Siege assaults only (campaign and custom battle; not sally-outs or battles outside the walls), defenders only.
* Multiplier from the walls the battle is fought at: the scene's level tag ("level_1" to "level_3"; the campaign picks
  it from the settlement's wall upgrade, a custom battle from the chosen level). Level 1 gets
  `siege.ammo.level1_mult` (4), level 3 `siege.ammo.level3_mult` (8), level 2 halfway (6). An unknown level counts as 1.
* Stone piles (stones and fire pots) and the defenders' engines (mangonels, ballistas and their fire versions): each
  one's stock is multiplied once (rounded, at most 999), while it is untouched: a pile still at its starting count, an
  engine still at its starting count less the shot the game loads at the start. Looked at every 5 seconds, because
  engines are set up after the battle starts. A pile or engine already used, or already set by Coop, is left alone.
* Soldiers: after deployment, every second, each defender (the AI soldiers this machine runs and its own player) whose
  quiver, bag of bolts or stack of throwing weapons (javelins, axes, knives, throwing stones) is down to a third is
  filled up again from an extra supply of (multiplier - 1) full loads per stack, given when the soldier is first seen.
  A stack cannot hold more than its item's maximum, hence the refills. Stones and fire pots carried from the piles are
  not refilled (the piles hold the extra). The attackers' ammunition is unchanged.
* A pile's and an engine's look (the pile of stones, the shots beside an engine) follow the count through a shader
  value; a count above the normal full one only shows a full pile.
* Nothing is saved; this is not the retired arrow logistics (AT31), only the siege battle's own ammunition.
* Log: one line when the assault starts ("defenders' ammunition x6; 9 stone pile(s) 108 -> 648, ...") and a summary
  when it ends ("Siege ammunition (walls level 2, x6): ...; topped up N time(s) with M item(s)").

### Hand-thrown stones hurt one or two men (`siege.hand_stones`, 1.7.0)

* The game's splash damage (`Mission.MissileAreaDamageCallback`) first lists every man within 1.2 m of where a missile
  with a small area effect landed (2.8 m for a big one such as a fire pot), leaving out the man it hit directly, the
  thrower and the dead, then hurts each of them. A transpiler inserts one call between the two: for a hand-thrown
  stone the list keeps only the men closest to where it landed, so the stone hurts at most
  `siege.hand_stones.max_hurt` (2) men, the one hit directly included (1 hit directly + 1 nearby; with no direct hit,
  the 2 closest).
* A hand-thrown stone is an item a stone pile on the walls hands out (`boulder`) that the game does not mark as burning;
  the catapults' stones are a separate item (`boulder_projectile`, same class and flags, so only the item tells them
  apart) and pass unchanged, as do fire pots, thrown or launched.
* The damage itself (to the men who are still hurt) is the game's own.
* Log: a summary per battle ("Hand-thrown stones: N landed among men, M of them would have hurt more than 2; K men
  spared").
* The autotest's siege builds six soldiers in a ring a metre across, puts a pile stone into the game's table of
  missiles in flight, and calls the game's own splash damage for it landing on the head of one of them (the engine's
  call when such a stone lands): the game lists the men in reach, the hook cuts the list, the game hurts those left.
  2026-12-13: 5 others in reach, 4 spared, 1 hurt. Stones launched with the siege engines' call to land among the
  soldiers made no splash (with a rigid body the stone left the table at once, without one it never hit them), hence
  the direct call. The campaign's item file (SandBoxCore) gives both stones `AffectsArea`, the small splash.

### Siege auto-resolve at 1:2 (`siege.autoresolve`)

The game simulates a battle in rounds of "ticks"; each tick a random troop of one side hits a random troop of the
other (damage about 40 x (0.5..1) x (power ratio)^0.7 x advantage; a regular troop is knocked out with probability
damage / max hit points, a hero loses the damage from his hit points). For a field battle the ticks per round are the
same function of (own count, enemy count) for both sides. For a siege assault the game instead uses a formula driven
by the settlement's walls and built siege engines, adds -10 % to the attackers' advantage and gives side-specific
troop-type modifiers (archers +30 % defending, -20 % attacking; horse archers alike; cavalry -10 % both).

With the feature on, a siege assault map event (not naval) is simulated as a field battle between the attackers and
`siege.autoresolve.defender_ratio` (2) x the defenders (`SiegeSimulationModel`, a decorator over the combat
simulation model):

* ticks per round: the game's field formula with ratio x the remaining defenders on the defenders' side;
* a hit on a defender does 1/ratio of its damage (the game truncates first; halves round to even);
* the -10 % siege attacker advantage is cancelled;
* troop-type modifiers become the same for both sides (the mean of the attacking and defending value: archers +5 %,
  cavalry -10 %), so a defender's whole edge is the ratio.

In these equations one defender is exactly `ratio` attackers (as many ticks as that many attackers, `ratio` times the
hit points), so equal troops at 2 attackers per defender are an even fight at every army size. The walls and engines
no longer change the auto-resolve outcome; that advantage is what the ratio replaces (engines still matter for the
AI's decision below and in battle).

Proof (`SiegeAutoResolveTests`, a copy of the game's simulation loop with a seeded random source, 1000 battles each):
attackers' win rate at exactly 2:1 with identical troops 49-51 % for 20/40, 60/120, 150/300 and 200/400; 51 % at
1.5:1 with ratio 1.5, 50 % at 3:1 with ratio 3; at 1.6:1 under 1 %, at 2.5:1 over 99 %. The same copy of the game's
own siege rules shows why it is replaced. The game's settlement advantage is (5 + wall level - 1) / (1 + the
besiegers' built rams, towers and artillery), a quarter of the wall part once the walls are down: about 7 for intact
level-3 walls with nothing built, 3-4.5 once a ram and a tower stand, 1-2.5 through breached walls. 150 defenders
against 300 attackers lose every time at 1.2-4, nine times out of ten at 5, and win three times out of four only at 7;
a castle with 30 defenders (below its threshold the game uses the field formula) loses every time to 60 attackers.

### Patient besieging AI (`siege.ai`)

* The AI's private "is assaulting now logical" check (`BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical`,
  reached only through `IsReadyToBesiege`) gets a Postfix that can only turn a yes into a no: the besiegers' strength
  must be at least `siege.ai.assault_ratio` (2) x the defenders' strength, and with `siege.ai.require_engine` a
  battering ram or siege tower must be built or a wall section be down. Otherwise the AI keeps the siege up and the
  defenders go hungry (food is the food package's).
* Strength = `PartyBase.CalculateCurrentStrength()` over the same parties the game counts (defenders: mobile parties
  inside the settlement that fight, militia and garrison; attackers: the parties of the besieger camp).
* Which settlement to besiege is the war package's; only the assault decision changes. The vanilla decision (with its
  growing impatience after four days) still decides when, within the new limits.

### Defenders watch the gate and the ladders (`siege.watch`, 1.13.0; DECISIONS SG11, SG12)

The user's request: defenders "much quicker and more reactive at pushing down ladders", "prepared for players to attempt to
rush through defensive positions and try to open the main gates from inside", and "quick to attempt to re-close the gate".
`SiegeWatchMissionLogic` runs in every siege assault, for the formations an AI commands on the defenders' side:

* **Gate.** `siege.gate_guards.count` men (one in ten at most) stand at the inner gate. Enemies inside within 35 m double them (or bring three for every two of them),
  within 14 m they are attacked. A gate an attacker opens is shut by the nearest three as soon as its wings stand still.
  A gate the defenders opened themselves stays open.
* **Ladders.** The nearest man takes the fork while the ladder is still going up, pushes `siege.ladder_watch.push_speed` times as
  fast, and a new fork is there after `siege.ladder_watch.fork_seconds`. In the game a ladder can't be pushed once a man is past 55% of its height; `siege.ladder_watch.push_height` makes that 88%.

Every machine does this for the soldiers it runs; nothing is patched, nothing is saved. In co-op Coop gives a gate to the
machine that used it last, so the defenders can shut a gate a co-op client opened about two seconds after they let go of it.

### Mercenary players keep what they take (`siege.mercenary_capture`, 1.7.5)

* The game gives every castle or town that a kingdom's clan takes to the kingdom (its ruler holds it) and opens a vote on an
  owner, which leaves mercenaries out. Only a clan without a kingdom keeps what it takes.
* With the feature on, a capture belongs to the clan that led the siege, at once and with no vote, when that clan is a
  player's, serves the kingdom as a mercenary, and every party among the attackers belongs to a player's clan (companions'
  parties and the other player's included). Otherwise the game's rule stands; if a lord helped, the log names the party.
* The attackers are everyone in the siege camp and everyone on the captor's side of the battle. They are read in a prefix
  on `KingdomManager.SiegeCompleted`, because the game empties the camp before it changes the owner. A prefix on
  `ChangeOwnerOfSettlementAction.ApplyBySiege` then names the captor's clan leader as the new owner, and its postfix clears
  the mark (`Town.IsOwnerUnassigned`) that would open the vote the next day.
* Messages: "{castle} is yours." for the captor and "{castle} is taken. It belongs to {clan}." for the other player, in place
  of the game's "Election is started".
* Such a fief is not proposed for annexation by AI lords (a postfix on `KingdomDecisionProposalBehavior.ConsiderAnnex`).
* Captures from before the rule: when a campaign is loaded that hasn't been gone through yet, every castle or town that a
  player's clan took last is listed in the log. One that its kingdom holds with the vote still open goes to the captor
  (`ChangeOwnerOfSettlementAction.ApplyByGift`), provided that the captor still serves that kingdom as a mercenary. If the
  vote has been decided, nothing changes.
* From the game, unchanged: a mercenary clan keeps its castles and towns when the contract ends, and a player who owns one
  can't sign a new mercenary contract.

| Setting | Default | Range |
|---|---|---|
| `siege.defender.enabled` | true | |
| `siege.defender.health_mult` | 1.25 | 1-5 |
| `siege.defender.damage_mult` | 1.1 | 1-5 |
| `siege.defender.notify` | true | |
| `siege.autoresolve.enabled` | true | |
| `siege.autoresolve.defender_ratio` | 2 | 1-5 (attackers per defender) |
| `siege.ai.enabled` | true | |
| `siege.ai.assault_ratio` | 2 | 0.5-10 |
| `siege.ai.require_engine` | true | |
| `siege.ammo.enabled` | true | |
| `siege.ammo.level1_mult` | 4 | 1-20 |
| `siege.ammo.level3_mult` | 8 | 1-20 |
| `siege.hand_stones.enabled` | true | |
| `siege.hand_stones.max_hurt` | 2 | 1-10 |
| `siege.mercenary_capture.enabled` | true | |
| `siege.gate_guards.enabled` | true | |
| `siege.gate_guards.count` | 8 | |
| `siege.ladder_watch.enabled` | true | |
| `siege.ladder_watch.fork_seconds` | 3 | |
| `siege.ladder_watch.push_speed` | 1.6 | |
| `siege.ladder_watch.push_height` | 1.6 | How much higher men may be on a ladder that is pushed (x the game's limits) |

`sns.status` shows the features with their numbers, how often the AI held an assault back and how many captures players kept
this session.

## 2. Where each part runs

| Part | Runs on |
|---|---|
| Defender health at agent build | Every machine, every agent (puppets too), from the mission type and the agent's team |
| Defender damage (damage-model decorator) | Wherever a hit is computed (in Coop the attacker's machine) |
| Battle-start message | Machines with a local player |
| Auto-resolve decorator | Where battles are simulated: single player or the Coop server (Coop's clients do not simulate) |
| AI assault Postfix | Where the campaign AI runs (the authority); guarded with `NetworkRole.IsAuthority` |
| Ammunition: piles and engines | Every machine, on its own copy of each pile and engine, when untouched |
| Ammunition: refills | The machine that runs the soldier (its own player and its AI soldiers) |
| Hand-thrown stones | Where the splash is computed: the thrower's machine (Coop's prefix lets it run only there) |
| Who keeps a capture; captures from before the rule | The authority (single player or the Coop server) |
| The capture message | Machines with a local player |

## 3. How state reaches both players

* No new campaign state. Everything is a function of the settings in force (the campaign's copy, the server's in
  co-op) and of synchronised game state (mission type, agent teams, map event counts, party strengths).
* Health: each machine multiplies the health of the regular defenders it builds by `siege.defender.health_mult`. Coop copies a puppet's health from its owner after
  the agent is built and clamps a returning troop to its health from the previous round of the same battle, both
  after our change and both in the same multiplied units, so all machines agree.
* Damage: Coop computes a hit on the attacker's machine and sends the result to the victim's owner, which applies it
  as is; the decorator is deterministic, so whichever machine computes the hit gets the same number.
* Auto-resolve and the AI change campaign results only on the authority; Coop replicates the casualties and the
  siege's progress as it does for vanilla.
* Ammunition: every machine raises the same untouched piles and engines by the same multiplier (the host's settings),
  so the counts Coop sends between machines (pile counts, the mangonels' shared supply, which Coop only ever lowers)
  agree. Refills change a soldier's weapon amounts on the machine that runs him; the other machines' copies of him get
  their amounts from Coop's own equipment sync, which sets them with each of his actions.
* Hand-thrown stones: Coop computes a splash only on the thrower's machine and sends the resulting hits; the trimmed
  list is what it sends.
* Captures: the owner is replaced before the game's own change of owner, which Coop's server broadcasts, so every player
  gets the captor's clan as the owner, and Coop ties the sack, pillage or mercy choice to that owner.
  The one-time step waits until Coop's server has restored its list of players (seconds after the campaign is loaded).
  A player who joins later gets the new owner with the campaign; with someone already in, the server sends the change.

## 4. Save safety

* One short text, `sns_mercenary_capture_v1` ("done": the earlier captures have been gone through), no saveable types.
  Owners are the game's own data: a castle that a player kept stays theirs without the mod.
* Removing the mod restores vanilla sieges immediately.

## 5. Co-op risks and limits

* The battle multipliers depend on Coop's siege battles being missions with siege team AI on every machine (Coop
  launches them with the game's siege mission and the siege team AI, v0.1.8 and v0.1.9). Since v0.1.9 a siege that
  players attack can go on in the lord's hall, as in single-player; the lord's hall rule applies there too. Players
  never defend a hall in co-op. Not yet seen with two players.
* Heroes' health stays normal on purpose (see 1). Coop's per-blow health report therefore stays correct.
* The AI Postfix shares its method with Coop's Prefix (Coop replaces the vanilla check with the same rules written
  for its dedicated server). Harmony runs our Postfix on Coop's result, so the rule holds in co-op;
  `check-coop.ps1` lists it among the shared methods (12 with 1.1.0's other packages, none skippable by us). The Postfix never reads the main party
  (absent on a dedicated server).
* If another mod replaces the combat simulation or damage model without calling the previous one, our decorator may
  not be reached; the log says when the damage model could not be registered.
* Hand-thrown stones share `Mission.MissileAreaDamageCallback` with Coop's prefix (`check-coop.ps1`: 15 shared methods
  with 1.7.0). Our transpiler changes the body that Coop's prefix lets run; neither can skip the other. If the game's
  method changes so that the insertion point is not found, the patch is not installed, the log warns, and stones are
  vanilla (`sns.status` says "splash hook NOT installed").
* Ammunition in co-op: a pile Coop has already synchronised to a used count before our first look stays as Coop set
  it (not raised). Not seen in play yet.
* Captures: none of the four patched methods is one that Coop patches (`check-coop.ps1` still lists 15 shared methods).
  A siege won by two real players under the rule has not been played yet.

## 6. Playtest checklist

1. Single player, defend a besieged castle or town and fight the assault: message "Siege assault: the defenders fight
   with 2x health and deal 2x damage to the attackers." Your troops' health bars (party/formation health) are twice
   their usual length; attackers fall to about half as many hits from your side; your own hero takes about half the
   damage per hit, and after the battle his wounds (hit points on the character screen) match the damage you saw.
2. Attack a settlement and fight the assault: the same message; the defenders take about 1.25 times as many hits;
   your troops die about 1.1 times as fast. Hitting the gate with a ram, or the walls, takes the usual number of blows.
3. Sally out from a besieged settlement, or relieve one from outside: no message, normal battle.
4. Custom battle, siege: the same multipliers. Set `siege.defender.health_mult` 1 and `damage_mult` 1: no message, vanilla.
5. Auto-resolve ("send troops") a siege assault with about twice the defenders' numbers of similar troops: wins and
   losses come out roughly even over several tries (reload); with 3x the defenders you win clearly, with 1.5x you lose.
   Under vanilla rules 2x attackers usually won.
6. Watch an AI siege (`sns.status` counts held-back assaults; with verbose logging the log names the settlement and
   both strengths): the AI builds a ram or tower before assaulting and does not assault below 2x the defenders'
   strength; it keeps the siege up instead.
7. Co-op, host and client together defend (and in another test attack) a settlement: both see the message; a
   defender's health bar is the same length on both machines; a client's hero defending takes half damage and keeps
   the right hit points after the battle; no errors in the Scarcity & Steel log on either machine or the server.
8. Turn each toggle off in the campaign settings: the next battle, simulation tick or AI check is vanilla again.
9. 1.7.0, defend a town with level 1 walls, then one with level 3 walls: the log's first siege line says x4, then x8.
   Stone piles last about four (eight) times as long; a mangonel fires about four (eight) times as many shots; your
   own quiver fills up again when it is down to a third, about three (seven) times; the attackers' quivers are normal.
10. 1.7.0, throw stones by hand from the walls into a crowd on a ladder: each stone hurts the man it hits and at most one
   more; a stone launched by a mangonel and a fire pot (thrown or launched) still hurt everyone in reach. The battle's
   summary line counts the stones that would have hurt more. With `siege.hand_stones.max_hurt` 1 a stone hurts only
   the man it hits (or, with no direct hit, the one closest).

11. 1.7.5, under a mercenary contract, take a castle with your own party (and the other player's) and no lord of the
   kingdom in the siege: "{castle} is yours.", no election, the castle is in your clan's list of fiefs, and the log on the
   host's server says "was taken by players alone". With a lord of the kingdom in the siege: "Election is started", as
   in the game.

12. 1.13.0, attack a town or castle, climb in alone and run for the main gate: men stand at it and more come at you. Open it
   and step back: defenders shut it again within seconds, as long as some are alive near it.
13. 1.13.0, watch a ladder go up beside defenders: one of them has the fork in hand before it stands, and pushes at once.

## 7. Decisions

* Ratio as "field battle against ratio x defenders": one rule that gives an even fight at the ratio for every army
  size, proven against a copy of the game's loop, instead of fudge factors on the wall formula.
* The game's walls and engines advantage is replaced, not added to: the user asked for 1:2 overall.
* Troop-type modifiers averaged between the sides: archers on the walls would otherwise push the ratio towards 1:2.5;
  averaging keeps cavalry's siege penalty and makes the ratio hold for any army mix.
* Hits on defenders divided (halves to even) rather than defenders' hit points multiplied: the game stores no hit
  points for regular troops in a simulation (a knock-out is a dice roll on one hit's damage), so dividing the damage is
  the same as more hit points, for heroes too.
* Regular defenders get real extra health (what the user and the lead asked for, visible in health bars); heroes get
  divided damage instead, because their health bar is written back to the campaign by vanilla and by Coop.
* Health multiplied at agent build on every machine, before Coop copies or clamps health: the one moment that is the
  same everywhere and precedes every other health change.
* Damage multiplied last (after armour and cavalry rules): "twice the damage" of whatever the hit would do.
* Shields, walls, gates and engines unchanged: the request is about units against units.
* Custom battles included: the rule is "defenders in a siege", and the cavalry and armour rules apply there too.
* The AI Postfix only vetoes: the vanilla timing and Coop's own replacement keep working; no MainParty access.
* AI ratio 2 by default, as specified: at exactly 2:1 an auto-resolved assault is a coin toss, so AI assaults happen at
  2:1 or (because the vanilla decision is random and grows more willing with time) usually somewhat above it.
* Engine or breach required: the siege camp's work keeps mattering after the auto-resolve stopped rewarding it.
* 1.7.0 ammunition by wall level (SG7): the wall level is "the city upgrade" a siege scene shows; 4x at level 1 to 8x at
  level 3 is the range the user named, with level 2 at 6x near the 5x first asked for. Raising the untouched current
  count (not the starting count) because the game sets an engine's count to its start less one when the battle begins
  and Coop may have set a pile before we look; refills from a supply because a stack cannot exceed its item's maximum.
* 1.7.0 hand-thrown stones (SG8): trimming the list of victims leaves the game's damage, the direct hit and every other
  missile untouched; the pile's item id is the only thing that tells a hand-thrown stone from a catapult's.
* 1.7.5 captures (SG10): the owner is chosen before the game changes it, not handed back afterwards, so Coop sends the
  right owner once and no vote has to be cancelled. Both players count as "by themselves".
