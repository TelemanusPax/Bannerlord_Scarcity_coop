# Siege defence: stronger defenders, a 1:2 auto-resolve, a patient AI

Sieges work package. The user's request: in a siege the defenders are worth two attackers each ("a lower ratio of
1:2"), in auto-resolve outcomes and in battle, where every defender gets +100 % health and +100 % damage.
(Stockpiles and refugees belong to the food package.)

Code: `src/ScarcityAndSteel.Core/Siege/SiegeBalance.cs` (pure maths, unit tested in `tests/ScarcityAndSteel.Tests/Siege`),
`src/ScarcityAndSteel/Features/Siege` (game side), settings in `src/ScarcityAndSteel.Core/Settings/Areas/Siege.cs`
(area "Sieges").

"Siege assault" below means the besieged settlement's side fighting off an assault on its walls (map event type
Siege; in battle a mission with siege team AI, or the lord's hall fight that follows it). Sally-outs and battles
outside the walls (relief armies, ambushes of the siege camp) are ordinary battles. "Defenders" are everyone on the
besieged side: troops, heroes and players.

## 1. Features and settings

### Stronger defenders in battle (`siege.defence`)

* Regular defenders are built with `siege.defender.health_mult` (2) x their health limit and health, on every machine
  when the agent is built (`SiegeDefenceMissionLogic.OnAgentBuild`).
* Defending heroes (the player, companions, lords) keep their normal health bar and take damage divided by
  `siege.defender.health_mult` from any source instead (same number of hits to bring them down). Reason: a hero's
  health is written back to the campaign (vanilla when he leaves the battle, Coop after every blow and at the end), and
  a doubled health bar would come back as healed wounds.
* Every hit a defender lands on an attacker (or on an attacker's horse) does `siege.defender.damage_mult` (2) x damage,
  after all other damage rules (armour, cavalry), in a damage-model decorator (`SiegeDefenceDamageModel`).
* Unchanged: walls, gates and siege engines (hits without a victim agent), shields (shield damage is a separate
  calculation), friendly fire, horses' health. Missiles from a siege engine that a defender operates (ballista,
  mangonel) count as his hits: the game passes them through the same damage calculation with the operator as attacker.
* Applies in campaign and custom-battle sieges.
* Message (`siege.defender.notify`): at the start of the assault, "Siege assault: the defenders fight with 2x health and
  deal 2x damage to the attackers."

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

| Setting | Default | Range |
|---|---|---|
| `siege.defender.enabled` | true | |
| `siege.defender.health_mult` | 2 | 1-5 |
| `siege.defender.damage_mult` | 2 | 1-5 |
| `siege.defender.notify` | true | |
| `siege.autoresolve.enabled` | true | |
| `siege.autoresolve.defender_ratio` | 2 | 1-5 (attackers per defender) |
| `siege.ai.enabled` | true | |
| `siege.ai.assault_ratio` | 2 | 0.5-10 |
| `siege.ai.require_engine` | true | |

`sns.status` shows the three features with their numbers and how often the AI held an assault back this session.

## 2. Where each part runs

| Part | Runs on |
|---|---|
| Defender health at agent build | Every machine, every agent (puppets too), from the mission type and the agent's team |
| Defender damage (damage-model decorator) | Wherever a hit is computed (in Coop the attacker's machine) |
| Battle-start message | Machines with a local player |
| Auto-resolve decorator | Where battles are simulated: single player or the Coop server (Coop's clients do not simulate) |
| AI assault Postfix | Where the campaign AI runs (the authority); guarded with `NetworkRole.IsAuthority` |

## 3. How state reaches both players

* No new campaign state. Everything is a function of the settings in force (the campaign's copy, the server's in
  co-op) and of synchronised game state (mission type, agent teams, map event counts, party strengths).
* Health: each machine doubles the regular defenders it builds. Coop copies a puppet's health from its owner after
  the agent is built and clamps a returning troop to its health from the previous round of the same battle, both
  after our change and both in the same doubled units, so all machines agree.
* Damage: Coop computes a hit on the attacker's machine and sends the result to the victim's owner, which applies it
  as is; the decorator is deterministic, so whichever machine computes the hit gets the same number.
* Auto-resolve and the AI change campaign results only on the authority; Coop replicates the casualties and the
  siege's progress as it does for vanilla.

## 4. Save safety

* No save data, no saveable types. Removing the mod restores vanilla sieges immediately.

## 5. Co-op risks and limits

* The battle multipliers depend on Coop's siege battles being missions with siege team AI on every machine (Coop
  0.1.8 launches them with the game's siege mission and the siege team AI). Coop has no lord's hall fight; the
  lord's hall rule is single-player only.
* Heroes' health stays normal on purpose (see 1). Coop's per-blow health report therefore stays correct.
* The AI Postfix shares its method with Coop's Prefix (Coop replaces the vanilla check with the same rules written
  for its dedicated server). Harmony runs our Postfix on Coop's result, so the rule holds in co-op;
  `check-coop.ps1` lists it among the shared methods (12 with 1.1.0's other packages, none skippable by us). The Postfix never reads the main party
  (absent on a dedicated server).
* If another mod replaces the combat simulation or damage model without calling the previous one, our decorator may
  not be reached; the log says when the damage model could not be registered.

## 6. Playtest checklist

1. Single player, defend a besieged castle or town and fight the assault: message "Siege assault: the defenders fight
   with 2x health and deal 2x damage to the attackers." Your troops' health bars (party/formation health) are twice
   their usual length; attackers fall to about half as many hits from your side; your own hero takes about half the
   damage per hit, and after the battle his wounds (hit points on the character screen) match the damage you saw.
2. Attack a settlement and fight the assault: the same message; the defenders take about twice as many hits; your
   troops die about twice as fast. Hitting the gate with a ram, or the walls, takes the usual number of blows.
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
