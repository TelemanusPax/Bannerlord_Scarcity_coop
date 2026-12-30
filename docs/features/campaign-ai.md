# Campaign AI (strategy on the campaign map)

Feature id `campaign_ai`, settings area "Campaign AI" (`ai.*`). Code: `src/ScarcityAndSteel/Features/CampaignAi/`
(game side) and `src/ScarcityAndSteel.Core/CampaignAi/` (pure rules, unit-tested). Since 1.5.0 the area also holds a
second feature, id `ai.looters`: looters keep away from settlements (section 5; DECISIONS CA17). Version 1.7.6 adds a
third, id `ai.fleeing`: lords keep running from a player's army (section 6; DECISIONS CA19).

Soldiers are scarce, so AI lords should campaign like careful commanders: in wartime they keep together, hold the
border villages, do not send small parties alone into enemy land, and fight for their realm's war goals instead of
spreading over the whole map. Recruiting-trip avoidance and ransom/escape belong to other areas; the war goals
themselves (claims, exhaustion, Reunify the Empire) are the diplomacy area's (`docs/features/diplomacy.md`).

## How it works

Every AI lord re-plans every few hours (vanilla `AiPartyThinkBehavior.PartyHourlyAiTick`). Each vanilla AI behaviour
scores its options (patrol, visit, raid, besiege, defend, engage, gather an army), and the party picks the best.
We add a `CampaignEventReceiver` to the campaign. Its `AiHourlyTick` runs after every vanilla behaviour has scored and
before the party picks. It does two things:

* **Reweights** existing options: multiplies their scores.
* **Adds** up to two "escort" options: follow an army, or regroup with a friendly lord.

Vanilla then picks and applies the option as usual. We never move a lord's party ourselves. (The looter rule,
section 5, does move looters, and section 6 corrects where a party runs that the game lets flee.)

Facts come from a map snapshot taken once per in-game hour. It records:

* factions and the war matrix;
* every active lord party and army, with healthy troops (an army leader carries his whole army), position and
  destination;
* towns, castles and villages with their owner;
* each settlement's distance to the nearest settlement of an enemy of its owner (the front line);
* which kingdoms claim each settlement (from the diplomacy area's war ledger: claims of ongoing wars, and Reunify the
  Empire claims on imperial towns held by a realm the claimant is at war with); a village carries its town's claims;
* on demand, how deep an enemy settlement lies: its distance to the nearest settlement of the judging realm (cached
  per realm and settlement for the hour).

Distances are set in days of travel for an average lord party, so they stay meaningful on any map.

Who is judged: independent AI lord parties of a kingdom that is at war with another kingdom, and, for the war-goal
rule only, AI army leaders. The rules skip:

* the player;
* army members (the army leader decides for the army);
* army leaders for every rule but the war goals (the army logic keeps the army together);
* parties in a battle, at sea, disbanding, held by a quest, or shut in a besieged settlement;
* for the war goals, parties besieging a settlement (the goals pick targets; they don't call off a siege);
* clan and minor-faction parties outside a kingdom;
* every kingdom that is not at war with another kingdom.

Army-gathering options are touched only by the war-goal rule, and never lifted above the best army-gathering option
the game gave. A boosted or added option is capped just below the best army-gathering option. So a lord about to
gather an army still gathers it; the war goals only change which target he gathers for.

Sections 1 to 4 are these lord rules. Section 5, the looter rule, is a separate feature with its own receiver, model
and patch; nothing above applies to it.

### 1. Vassals stay together in war (`ai.cohesion.*`)

Each judged option gets facts about its target place:

* **Enemy land:** the place belongs to an enemy, or the nearest settlement does.
* **Enemy troops:** enemy lords and armies within the *safe depth*.
* **Friendly troops:** friendly lords and armies that are, or are heading, within the *company radius*.

A place is **safe** when it is not enemy land and no enemy is within the safe depth. Options at safe places are left
alone, so deep in friendly territory lords split up freely to resupply and recruit. At a **contested** place:

| Situation at the target | Score factor |
|---|---|
| Outnumbered: enemy troops > outnumbered ratio × (own troops + friendly troops there) | × alone penalty (0.5) |
| Friends there or heading there | × company bonus (1.25) |
| Alone in enemy land | × alone penalty (0.5) |
| Alone in own land, enemies near but not outnumbering | unchanged, so lone lords can still man the border |

The rule judges these option types:

* patrols, raids, sieges and defending;
* recruiting visits to villages.

Visits to towns and castles are not judged, because walls are safe.

**Regroup:** a lord in danger where he stands may ride to join a friendly lord or army that has been seen thinking for
itself. In danger means outnumbered, or in enemy land with no friends near. He picks the target by size and closeness,
within the *regroup range*. The option's score is *regroup priority* × his best field score. A lord inside a town or
castle does not regroup.

### 2. Lords defend villages and hold a front line (`ai.frontline.*`)

* Riding to the aid of a raided own village: × *village defence priority* (1.5).
* Patrolling around an own settlement within the *front line depth* of an enemy settlement: × *border patrol
  priority* (1.3).

Together with cohesion (×1.25 with company), lords spread along the border in groups instead of wandering inland.
Boosts never lift an option above the best army-gathering option. An outnumbered lone lord is still held back by the
cohesion penalty: he does not ride alone into a much larger raiding army.

### 3. Small parties avoid enemy land and follow armies (`ai.small_party.*`)

A party with fewer healthy troops than the *small party size* (50) is small.

* Any option of a small party whose target is in enemy land: × *enemy land penalty* (0.2). The penalty does not apply
  when a friendly army or non-small party is, or is heading, within the *escort radius* of the target.
* **Follow an army:** a small party gets an escort option for the best friendly army within the *follow range*.
  "Best" means larger and closer. The option's score is *follow army priority* (1.2) × its best field score, so it
  usually wins. The party follows the army without joining it: it is not an army member and has no cohesion cost. It
  can stop following at its next re-plan, for example once it has recruited above the threshold.

### 4. Lords pursue war goals (`ai.goals.*`)

The diplomacy area gives each war its claims (towns), and the three empire kingdoms claim every imperial town held by
another realm. This rule points the war effort at them, on the offensive and on the defensive:

| Option | Target | Score factor |
|---|---|---|
| Siege | An enemy town the realm claims | × *claimed town siege priority* (1.5) |
| Raid | A village of an enemy town the realm claims | × *claimed land raid priority* (1.3) |
| Siege or raid | An enemy settlement nobody of the realm claims, more than the *overextension depth* (1 day) from every settlement of the realm | × *deep target penalty* (0.6) |
| Defend or patrol | An own settlement (or a village of an own town) that an enemy at war claims | × *defend claimed towns priority* (1.4) |

It applies to independent lords (multiplied with the other rules' factors, and capped like them) and to army leaders,
whose choice of target is the army's: claimed towns become the armies' objectives, armies don't wander deep into
enemy land for targets nobody claims, and a realm defends the towns its enemy came for first. Army leaders have no
army-gathering options to protect, so their boosts are not capped. Army-gathering options of independent lords get
the factor too, but a boost never lifts one above the best gathering score the game gave.

Claims are read from the snapshot, so a new war's claims count from the next hourly snapshot. With war goals off in
the diplomacy area (`war.claims.enabled` false) only Reunify claims remain; with both off, this rule changes nothing.

### 5. Looters keep away from settlements (`ai.looters.*`)

New in 1.5.0 (DECISIONS CA17). Looters never come within the *town distance* (20 map units, about 5 hours of looter
travel; towns are about 50 apart) of a town's gate. A looter party with fewer healthy troops than the *large party*
size (50) also keeps the *village distance* (10, about 2.5 hours; villages are about 20 apart) from a village's gate;
a large one may go near villages, never near towns. Distances are straight lines on the map. These areas are the
zones. They are built once from the gates of every town and village and rebuilt when a distance setting changes (log
line "[ai.looters] zones around N towns and M villages.").

Only looters are judged: active parties of the game's looter faction, except boss parties and parties held by a
quest. Castles, hideouts, other bandits and all other parties are not affected.

The game's only hourly order for looters is to patrol around the town or village they spawned at, so they crowd its
gates. The rule acts in four places:

* **Options.** A receiver's `AiHourlyTick`, after the game has scored, drops every looter option that leads into a
  zone: a patrol around a town (or, for a small party, a village), a settlement whose gate is within 6 of a zone (the
  *wander radius*), and any other target within 3 of a zone (the *margin*). Parties in a battle, in a settlement or
  in a siege are skipped.
* **New patrol.** A looter inside a zone, heading for a settlement it may not approach, or patrolling or heading to a
  point within 6 of a zone gets a new patrol centre at least 9 clear of every zone it may not enter (wander radius +
  margin), through the game's own `SetMovePatrolAroundPoint`. The centre is looked for on rings of 6, 12, 20, 30, 45
  and 65 around the party (6 tries each), then straight away from the nearest zone (a point kept inside the map's
  borders). A new centre needs more clearance than the test, so parties don't flip back and forth. If none is found
  ("no safe point" in `sns.status`), the party is tried again at its next think. The looters of a loaded save leave
  the zones within an hour.
* **Searches only from the walkable map (1.6.0, CA18).** Every point search goes through the game's
  `NavigationHelper.FindPointAroundPosition`, which hands the centre's navigation-mesh face to the engine's path query
  without checking it. A point in the sea, on a mountain or past the map's edge has no face, and the engine then reads
  a garbage one and the game crashes (`TaleWorlds.Native.dll`, 0xc0000005 at offset 0x4fd478). 1.5.0's "straight away
  from the nearest zone" point could be such a point near a coast. Now a search starts only from a point the game
  counts as valid land; any other is refused ("searches from off the map refused N" in `sns.status`, and a warning for
  the first three in the log), and that way of finding a centre is skipped. A 5-day test refused 152 such searches,
  the first three within a second of the new campaign's start, and passed.
* **Chases.** A decorator of the party AI model (`ShouldConsiderAttacking`): a looter does not start or keep chasing a
  party that is within 3 of a zone's edge, nor anyone while it is inside a zone itself. Its patrol radius around a
  point (not a settlement) is at least 6 (`GetPatrolRadius`), so it wanders a little instead of parking on the point.
  Everything else goes to the previous model.
* **Spawns.** A postfix on the game's bandit spawn behaviour (`GetSpawnPositionAroundSettlement`): when the spawn
  point the game picked for new looters (near the gate of a random town or village) is less than 9 clear of every
  zone, up to 20 points are tried around that settlement, between its zone's radius + 9 and 40 further out, out of
  the main party's sight as the game requires. If none fits, the game's point stays and the hourly check moves the
  party.

`sns.status` shows "looters keep 20 from towns and 10 from villages (below 50 troops); moved N, options dropped N,
chases refused N, spawns moved N".

### 6. Lords keep running from a player's army (`ai.fleeing.enabled`)

New in 1.7.6 (DECISIONS CA19). The user walked up to lords with a far larger army and they stood still, or ran for a
moment and stopped. *Whether* a party runs is still the game's decision: it looks for enemies within 9 map units and
weighs strength, distance and speed. What it then does is full of holes, in single-player too, and in co-op each party
got a turn to decide only every second or two (see `coop.map_reactions` in [coop](coop.md), DECISIONS CO35). When the
pursuer is a player's party, or an army a player marches in, this rule corrects the flight:

| What the game does | Since 1.7.6 |
|---|---|
| **He turns round.** While it decides, the game works out the party's road to its own destination (`MobileParty.RecalculateLongTermPath`) and stores it over the road the party is walking. When the place he runs to is the same as before, as a castle's gate is, nobody works out the right road again: he walks to his own errand, through the army if need be. | After every decision the party looks its road up again before its next step. |
| **He forgets.** He notices an army at 9 units and forgets it at 9 units, so as soon as he is ahead he stops or turns back to his errand, then runs again. | He runs on until the army is more than 12 units behind or comes after him no longer. |
| **He stops on the way.** A party faster than the army, even by a hair, works its way round it towards its own destination in steps that can be shorter than what it walks until its next decision. With the ground in the way blocked it gets its own position as the place to run to. With both ways round blocked it goes 10 units to one side, possibly towards the army, and decides again only about two hours later. | He looks three hours ahead on the map's own roads, in seven directions from straight away to square off to either side, and takes the one that leaves the army furthest behind. He goes on with his journey only while the army can't get near him there, and round the army only when he is half as fast again. When every direction ends in a corner (a road that ends more than an hour too soon, with the army soon upon him) he tries to get out past the army, on either side, as long as it can't cut him off there. |
| **He runs to a castle he can't reach.** A castle or town nearby is taken for a refuge without a look at the road, and he doesn't look again for about two hours. | Only a refuge he reaches before the army can cut him off counts, and he looks again at every decision. |
| **He patrols on.** A party that patrols a place keeps patrolling, or waits, while the army is right there. | He runs. |
| **He hovers.** A lord on his way to defend a place never runs from the party that attacked it last, for a day after the raid or siege is over. | While the place is under attack nothing changes: he waits nearby for others, as in the game. Afterwards he runs when that army comes at him and is too strong. |

How parties run from anybody but a player is unchanged, except that a party near a hostile player's party (25 units) is
never left without a decision for two hours and looks its road up again too. Bandits are left as they are: the game
makes them think less often on purpose, so that they can be caught. Land only; parties at sea follow the game.

Measured on a Coop server with a copy of the user's campaign: a player's party of 1,124 men, strengthened for the test,
was sent at 56 lords one after another as Coop and the game do it, and at 56 as 1.7.6 does it.

| The army | Caught before | Caught with 1.7.6 |
|---|---|---|
| a quarter slower than the lord, fast-forward | 8 of 12 | 0 of 12 |
| as fast as the lord, fast-forward | 8 of 12 | 0 of 12 |
| an army of four parties, slower, fast-forward | 9 of 12 | 0 of 12 |
| slower, has just raided the lord's village, fast-forward | 8 of 12 | 0 of 12 |
| slower, normal speed | 2 of 8 | 0 of 8 |

Before, lords near the army stood still for up to a third of the time and walked towards it for up to half of it; with
1.7.6 they stand still for less than 2% of the time.

In a fresh single-player campaign, on fast-forward and with a slower army, the game alone let 12 of 36 lords be caught (4
of 12 by a party, 3 by an army of four, 5 by one that had just raided their village), with 1.7.6 none of 36.

A lord can still be caught: in a dead end between mountains, a river or the coast, by a faster party, or when he is in
a battle or siege. `sns.status` shows on the line `ai.fleeing` how often each case came up and what looking up the
roads costs.

### 7. Lords look after themselves (`ai.caution.*`, 1.13.0; DECISIONS CA21-CA23)

`AiThreats` lists, once an hour on the authority, every party and army with its strength, speed and heading; `Caution`
works out for each lord who could reach a place within `warning_hours` of that enemy's own travel. From that:

* **Options are weighed.** A place where the enemies near it are more than `danger_ratio` times the lord and his friends
  there counts for a tenth.
* **He runs early.** `CautionFeature` adds to the game's own quick decision: flee from a stronger enemy who comes at him,
  up to four hours of that enemy's travel away. A friendly town or castle is safe.
* **Raids and sieges are left in time.** A raider or besieger whom a stronger enemy could reach goes to a town or castle he
  can get to first. An army that is storming, and a raid that is already a battle, go on.
* **Relief gathers out of reach.** All lords who want to relieve the same place go to one own town or castle that the enemy
  needs `rally_hours` to reach, and leave it together once they have `relief_ratio` times his strength. New armies gather by the
  same rule.

### 8. Lords help a friend who was caught (`ai.help.*`, 1.13.0; CA24)

A lord near a friend's battle joins when both together have enough of the enemy's strength: `ratio_few` in a realm of one or
two parties, `ratio_many` from `many_parties` on, evenly between. A friend with a handful of men is only helped when the
battle would be won without him.

### 9. Garrisons go to the front (`ai.muster.*`, 1.13.0; CA25)

`Muster` adds visits to safe towns and castles with men to spare to the options of lords at war, and does the exchange when
the lord is there: the best men above `keep_town` or `keep_castle`, up to `fill_percent` of his party's limit, no more than he can feed and
pay. Near the front the garrison the game wants stays, and a weak place gets men instead. Two prefixes keep the game's own
exchange from putting them back. An army goes for men as a whole. A postfix on the game's weighing of visits to garrisons
(`AiVisitSettlementBehavior.CalculateBeingSettlementOwnerScores`) keeps lords with large parties from riding back to fill the
places they have just emptied. Fiefs of players' clans are never touched. The log's `campaign_ai` line at the end of a session
lists, for every realm at war, its armies with their lords and men.

### 10. Few large armies (`ai.armies.*`, 1.13.0; CA26)

A realm at war raises one army, and another only per further enemy at its border who is at least `second_front_share` as strong as
the strongest, `most` at once. Leaders call lords from `join_days` away, and lords on their own join later, two an hour, until
`lords_percent` of the realm's lords are in armies.

### 11. Daily troop XP (`ai.troop_xp.*`, 1.13.0; CA20)

`AiTroopXp` gives each tier 1 soldier in an AI lord's own party `base` XP a day, more with the lord's Leadership and Tactics
and his clan's tier; each further tier gets `kept_per_tier` of the one below. The difficulty multiplies it.

## Settings

All of them live
 in the "Campaign AI" area. Change them with `sns.set <key> <value>`, list them with
`sns.settings ai.`. Changes take effect at each party's next re-plan.

| Key | Default | Range | Meaning |
|---|---|---|---|
| `ai.cohesion.enabled` | true | | Toggle: vassals stay together in war (incl. regroup). |
| `ai.cohesion.radius_days` | 0.5 | 0.05–5 | Company radius. |
| `ai.cohesion.safe_depth_days` | 1.0 | 0.1–5 | Enemies within this make a place contested. |
| `ai.cohesion.danger_ratio` | 1.0 | 0.25–4 | Outnumbered ratio. |
| `ai.cohesion.alone_penalty` | 0.5 | 0–1 | Factor when outnumbered, or alone in enemy land. |
| `ai.cohesion.together_bonus` | 1.25 | 1–3 | Factor for contested places with company. |
| `ai.cohesion.regroup_weight` | 0.9 | 0–3 | Regroup priority (0 = off). |
| `ai.cohesion.regroup_max_days` | 2.0 | 0.1–10 | Regroup range. |
| `ai.frontline.enabled` | true | | Toggle: defend villages, patrol the front line. |
| `ai.frontline.defend_village_mult` | 1.5 | 0.1–5 | Village defence priority. |
| `ai.frontline.border_patrol_mult` | 1.3 | 0.1–5 | Border patrol priority. |
| `ai.frontline.border_depth_days` | 0.75 | 0.1–5 | Front line depth. |
| `ai.small_party.enabled` | true | | Toggle: small parties avoid enemy land and follow armies. |
| `ai.small_party.threshold` | 50 | 0–1000 | Small party size, in healthy troops (0 = no party is small). |
| `ai.small_party.support_radius_days` | 0.5 | 0.05–5 | Escort radius. |
| `ai.small_party.enemy_land_penalty` | 0.2 | 0–1 | Factor for going into enemy land alone. |
| `ai.small_party.follow_weight` | 1.2 | 0–3 | Follow army priority (0 = off). |
| `ai.small_party.follow_max_days` | 1.5 | 0.1–10 | Follow range. |
| `ai.goals.enabled` | true | | Toggle: lords pursue war goals (incl. army leaders). |
| `ai.goals.claim_siege_mult` | 1.5 | 0.1–5 | Claimed town siege priority. |
| `ai.goals.claim_raid_mult` | 1.3 | 0.1–5 | Claimed land raid priority. |
| `ai.goals.defend_claimed_mult` | 1.4 | 0.1–5 | Defend claimed towns priority. |
| `ai.goals.overextension_days` | 1.0 | 0.1–10 | Overextension depth. |
| `ai.goals.overextension_mult` | 0.6 | 0–1 | Deep target penalty (1 = off). |
| `ai.looters.enabled` | true | | Toggle: looters keep away from settlements (1.5.0). |
| `ai.looters.town_radius` | 20 | 5–60 | Town distance, in map units from the gate (about 5 hours of looter travel). |
| `ai.looters.village_radius` | 10 | 0–40 | Village distance for small looter parties (0 = villages open to all looters). |
| `ai.looters.large_party` | 50 | 0–1000 | Large party size, in healthy troops (0 = no looter party is large). |
| `ai.fleeing.enabled` | true | | Toggle: lords keep running from players (1.7.6). |

The settings of 1.13.0 (`ai.caution.*`, `ai.help.*`, `ai.muster.*`, `ai.armies.*`, `ai.troop_xp.*`) are listed with their
ranges in [SETTINGS.md](../SETTINGS.md).

With the four lord-rule toggles off, the receiver returns at once and vanilla AI is untouched; with
`ai.looters.enabled` off, the looter receiver, model and spawn postfix leave everything to the game as well, and with
`ai.fleeing.enabled` off the four flight patches do.
`general.debug_log` = true adds (lord rules):

* one log line per follow or regroup option added;
* one log line per army leader think whose options the war goals reweighted;
* a daily status line with the counters.

## Where it runs

| Part | Runs on | Notes |
|---|---|---|
| Receiver registration (`OnCampaignGameStart`) | every machine | Cheap. It is only registered; nothing else happens on clients. |
| Map snapshot (`HourlyTick`) | authority only (single-player, Coop server) | Main thread, once per in-game hour. Reads the authority's own war ledger for claims. |
| Score changes and added options (`AiHourlyTick`) | authority only | On clients Coop does not register vanilla's AI think at all, and our receiver also checks `NetworkRole.IsAuthority`. |
| Pure rules (Core) | wherever called | No game state, no randomness. |
| Looter receiver (`AiHourlyTick`) and party AI model decorator (1.5.0) | registered on every machine; act on the authority only | Both check `NetworkRole.IsAuthority` (with the toggle); elsewhere the model passes everything to the previous one. The receiver sets new patrols with the game's `SetMovePatrolAroundPoint`. |
| Looter spawn postfix on `BanditSpawnCampaignBehavior.GetSpawnPositionAroundSettlement` (private, found by name; 1.5.0) | authority only | Checks the same switch. The game's spawn sight radius is read by reflection. |
| Flight postfixes (1.7.6) on `DefaultMobilePartyAIModel.GetBestInitiativeBehavior` and `MobilePartyAi.CalculateFleePosition`, `GetFleeBehavior` and `GetDefendSettlementBehavior` (the last two private, found by name) | authority only, inside one party's decision on the game's AI thread | They change only the answer of the decision the game is making: the place, the refuge, or that it runs. The roads are asked of the map with the game's own arguments, into a path of our own. |

Coop's server party-AI batch runner only replaces the per-frame party AI tick (`Campaign.PartiesThink`, i.e.
`MobilePartyAi.Tick`). It runs parties one after another on the calling thread and does not touch the hourly think.
So the lord rules and the looters' hourly check run sequentially on the main thread. The looter model is asked inside
the game's party AI, wherever the game or Coop runs it; it changes no game state.

## How state reaches both players

We do not create or own any synchronised state. On the server we only change option scores, inside vanilla's think.
Vanilla then applies the chosen option through its own `SetPartyAiAction` (for example
`MobilePartyAi.SetMoveEscortParty`). Coop already replicates those AI behaviour changes, escort targets included, to
every client. Both players therefore see NPC lords move as the server decided.

The looter rule (1.5.0) also works only on the server: it drops looters' options before the game picks, gives a
looter a new patrol with the game's own `SetMovePatrolAroundPoint` and moves the spawn point of new looters. Coop
sends the looters' movements to the players, as for every party the server's AI moves. Nothing of ours is sent.

The flight rule (1.7.6) changes decisions the server makes anyway, before they are applied. Coop sends the resulting
movement to the players as before; nothing of ours is sent.

The settings in force are the campaign's copy: stored in the save, and in co-op the server's. The AI runs only on the
server, so only the server's settings matter. Clients' local settings do not affect this feature.

## Save safety

* The rules of 1.13.0 save nothing. Men they moved and XP they gave are the game's own data and stay without the mod.
* Nothing is saved: no `SyncData`, no saveable types, no new fields. The snapshot and "seen thinking" list are rebuilt
  after load (the receiver is re-added on every new or loaded game).
* An escort chosen through our option is ordinary vanilla AI state. A save made while a lord follows an army loads
  fine without the mod, and the lord simply re-plans.
* Removing the mod mid-campaign is safe. Adding it to a running campaign is safe too: the rules start at the next
  re-plan.
* The looter rule (1.5.0) saves nothing either: the zones are rebuilt from the settlements and the counters start at
  0. A patrol centre it set is ordinary vanilla AI state, so such a save loads fine without the mod. A campaign saved
  with 1.4.0 loads as before; its looters leave the zones within an hour of loading.
* The flight rule (1.7.6) saves nothing. The list of players' parties is let go of at the campaign's end.

## Co-op risks and limits

* **Rules of 1.13.0.** They act on the server only, and never on players' parties, armies or fiefs. Players' forces do count as
  enemies and as friends. Coop passes on what the lords then do, and the men who change place.
* **Coop players' parties.** On the server they look like AI lords. Coop skips their AI think, so we never judge them.
  We only let NPCs follow or regroup with parties whose own AI think we saw in the last 24 hours. A player's party or
  player-led army is therefore never a follow target.

  Players' troops still count as friendly company or as enemies, because they are real forces. After a load, follow
  and regroup targets appear within about 6 in-game hours, as lords re-plan.
* **Traffic.** An escorting party re-targets as its target moves, which is vanilla behaviour, and Coop syncs those
  changes. A few more lords escorting means a little more AI-behaviour sync traffic. No other traffic is added.
* **Staleness.** Facts are at most about 1 in-game hour old. This is a deliberate cost cap. Follow targets are
  re-checked live before an option is added.
* **Not counted:** garrisons and militia (threat and safety come from lord parties and armies only), bandits, and
  minor-faction parties that are not lords. Own fortifications are not counted as support for small parties.
* **Other AI mods:** these rules only reweight options. A mod that replaces the think or the party selection, or that
  adds its own receiver, can change their order or effect. We do not read other mods.
* **Error behaviour:** every hook is wrapped. The first 5 errors are logged, later ones are only counted (`sns.status`).
  On an error, vanilla's own scores stand for that think.
* **Looters (1.5.0).** The rule runs on the server only and judges only looters, so players' parties are never
  judged. Players see looters keep away through Coop's normal movement sync; looters don't chase a player inside a
  zone or within 3 of its edge. On a Coop client the looter counters stay 0. The rule logs its first 5 errors and
  then stays quiet; on an error that check leaves the game's choice in place.
* **Looter spawns.** The spawn postfix is on a private method of the game's bandit spawn behaviour, found by name. A
  game version without it fails that patch class at load (check-patches reports it); new looters then spawn at the
  game's points, and the hourly check moves them out. If the game's spawn sight radius can't be read (a warning in
  the log), moved spawns ignore the main party's sight. Looters spawned by other code start where that code puts
  them, and the hourly check moves them out too.
* **Other AI mods and looters:** a mod whose party AI model is added after ours and doesn't call the previous one
  removes the chase and wander parts; the hourly check still sends looters back out of the zones.
* **Flight (1.7.6).** Two of the four patched methods are private and found by name. A game version without one fails
  that patch class at load (check-patches reports it), and that case is left to the game. Coop patches none of the
  four. The rule logs its first error and then stays quiet; on an error the game's own decision stands. Lords who run
  well are harder to catch: bring a faster party (cavalry, spare horses, less baggage), trap them against water or
  mountains, or besiege the place they ran to.

## Playtest checklist

Use a sandbox campaign in single-player, then co-op with two players. Set `general.debug_log` = true and speed time
up. Run `sns.status` on the authority (single-player, or check `ScarcityAndSteel_server.log` in co-op): the
`campaign_ai` line shows rule states, kingdoms at war, and counters for thinks judged, scores changed, and follow and
regroup options. On a Coop client the counters stay 0. That is expected: the server does the work.

| # | Do | Expect |
|---|---|---|
| 1 | Peace everywhere, run 5 days. | Counters "thinks judged" stay 0; AI as vanilla. |
| 2 | Declare war (or wait for one); watch two neighbouring kingdoms' border for 10–20 days. | Lords gather near threatened border villages in twos and threes. Raided villages get defenders sooner than in vanilla. Few lone lords deep in enemy land. |
| 3 | Watch an enemy lord raid a village. | Nearby friendly lords ride to defend unless they are badly outnumbered. With several friends near, they converge together. |
| 4 | Find a lord with fewer than 50 troops during a war (encyclopedia or map). | He stays in friendly land or near a friendly army or large party. If an army is within about 1.5 days, he trails it without joining: he moves with the army leader but is not listed as an army member. The log shows "may follow army of". |
| 5 | Watch a lord left alone in enemy land (for example after his army disperses there), or caught near a larger enemy force. | He heads for a friendly group or a town instead of carrying on alone. The log shows "may regroup with". |
| 6 | Let a kingdom gather an army. | Lords still gather; members are never judged, the leader only by the war goals (the army stays together). |
| 7 | `sns.set ai.small_party.enabled false`, `sns.set ai.cohesion.enabled false`, `sns.set ai.frontline.enabled false` and `sns.set ai.goals.enabled false`. (A threshold of 0 isn't enough: with the toggle on, thinks are still judged and counted.) | Counters stop growing. Behaviour returns to vanilla within a few in-game hours. |
| 8 | Save during a war, reload. | No errors. Counters restart from 0. Follow options reappear within about 6 hours. |
| 9 | Co-op: one player leads a small party or an army in a war. | No NPC lord starts following the player's party or army. NPC moves look identical on both clients. No new errors in either log. |
| 10 | Co-op: change a setting with `sns.set` where it applies (server). | Both players see the changed behaviour. Client-side settings have no effect. |
| 11 | Start a war (`sns.wars` lists its claims); watch the attacker for 10–20 days. | Its armies besiege the claimed towns before others and raid their villages; few sieges deep in enemy land for unclaimed targets. `sns.status` shows "army leaders" and "by war goals" counters growing and "settlements claimed" in the snapshot. |
| 12 | Watch the defender of that war. | Its lords defend and patrol the claimed towns and their villages first; it besieges its counter-claimed town when it can. |
| 13 | Watch two empire kingdoms at war. | Their armies go for imperial towns held by the other. |
| 14 | `sns.set ai.goals.enabled false`. | "by war goals" counter stops growing; target choice as in vanilla (other rules unchanged). |
| 15 | (1.5.0) Watch the country around a town and a few villages for several days. | No looters within about 20 of a town's gate (5 hours of their travel), and no small looter party within about 10 of a village. Looters patrol open country between settlements and keep moving. The `ai.looters` line in `sns.status` shows "moved", "options dropped" and "spawns moved" growing. |
| 16 | (1.5.0) Load a campaign saved with 1.4.0 that has looters near towns. | Within an in-game hour they head out of the zones ("moved" grows). The log has "[ai.looters] zones around N towns and M villages." and no errors. |
| 17 | (1.5.0) With a weak party, wait just inside a town's zone while looters roam outside it. | They don't chase you into the zone ("chases refused" grows); leave the zone and they chase as usual. |
| 18 | (1.5.0) Find a looter party of 50 or more healthy troops. | It may patrol near villages, never near towns. |
| 19 | (1.5.0) `sns.set ai.looters.village_radius 0`, then `sns.set ai.looters.enabled false`. | First, looters of any size go near villages again, still not near towns. Then they behave as in vanilla (patrolling around the settlement they spawned at) and the counters stop growing. |
| 20 | (1.5.0) Co-op: both players watch the same town. | Both see looters keep away from it and its villages, and the same looters in the same places. On a client the looter counters stay 0: the server does the work. |
| 21 | (1.7.6) Walk a large army at an enemy lord with a few dozen men, at normal speed and on fast-forward. | He turns away as soon as you are about 9 units from him and keeps running while you follow, without stopping or turning back. Stop following, and he goes back to his business. |
| 22 | (1.7.6) The same near one of his castles or towns. | He runs inside when he can get there before you, otherwise away from it. He never comes back towards you on the way. |
| 23 | (1.7.6) Raid a village and wait for its owner; when the raid is over, walk at him. | He comes near, waits, and runs once you come at him. |
| 24 | (1.7.6) Chase a lord with a faster, equally strong party; then one against a coast or a mountain. | You can still catch him. |

| 25 | (1.13.0) Besiege an enemy castle and watch its realm's lords. | They gather in a town or castle some hours away instead of beside you, and come together or not at all. |
| 26 | (1.13.0) Walk a stronger party at a lord who raids a village, then at an army that besieges. | Both leave before you are there. |
| 27 | (1.13.0) Catch one lord with a friend of his near. | The friend joins if the two are about your match, otherwise he goes. |
| 28 | (1.13.0) After some weeks of war, compare garrisons deep in a realm with those at its front (encyclopedia). | About 125 men in towns and 75 in castles far behind, more at the front; one large army per realm. |

## Decisions

* **Use an appended `CampaignEventReceiver`, not a behaviour listener.** Behaviour listeners run newest-first, so ours
  would score before vanilla. A receiver runs after all of them, so we see every option.
* **Only reweight scores or add options.** Vanilla's own selection, army logic and `SetPartyAiAction` stay in charge,
  and Coop already replicates their effects. Rules 1 to 4 have no Harmony patches; the looters, the flight and
  the rules of 1.13.0 have some.
* **Define "safe" as no enemy forces near, not just distance from the border.** A front line needs lone lords at the
  border. Holding back every border trip stopped lines forming in design checks. Danger is enemy troops.
* **Compare force ratios, own plus friendly against enemy.** A careful commander fights only where he is not
  outnumbered. Company counts by destination too, so lords converge.
* **Use healthy troops for the small-party threshold.** Wounded men do not fight.
* **Apply every rule in wartime only, and only for kingdoms.** The spec is about war. Peacetime and minor factions stay
  vanilla.
* **Cap boosts and added options just below the best army-gathering option.** The spec says "unless gathering into an
  army". Penalties still apply.
* **Skip army members, and army leaders except for the war goals.** Vanilla disbands an army whose leader picks an
  option other than raid, siege, defend, patrol, a settlement visit or engaging a party, and members are steered by
  the army. The war-goal rule only reweights an army leader's raid, siege, defend and patrol options and adds none, so
  it never causes a disband; it is the only rule that steers where armies go, which is what war goals are for.
* **War goals: multiply, don't force.** Claimed targets get a factor, deep unclaimed ones a penalty; vanilla's
  strength, distance and food judgements still decide whether a target is feasible at all.
* **Depth measured from the realm's nearest settlement, cached per hour.** Taking a town moves the front, so the next
  targets beyond it become reachable; the cache keeps per-think cost low.
* **Leave sieges under way alone.** Penalising a deep siege in progress would make an army abandon it half done; the
  besieger's assault-or-wait choice belongs to the sieges area.
* **Villages carry their town's claims.** Raiding a claimed town's villages weakens it before the siege; defending them
  protects a threatened town.
* **Follow by escorting, without joining.** The spec says "even without formally joining it". Escorting is vanilla
  behaviour with existing Coop sync, and has no army cohesion or influence cost.
* **Regroup weight 0.9, below follow 1.2.** Regroup competes with retreating into a town. The penalties already push
  away from danger.
* **Do not regroup from inside fortifications.** Walls are safer than the road.
* **Follow only parties seen thinking for themselves.** This is the only vanilla-visible way to exclude Coop players'
  parties on the server without referencing Coop.
* **Take an hourly double-buffered snapshot.** It keeps per-think cost to linear scans with no allocations, and
  readers always see a complete snapshot.
* **Read settings as an immutable snapshot, refreshed when the settings object changes.** Changes apply at the next
  think without re-reading 24 keys per party.
* **Rate-limit errors.** One bad party must not flood the log.
* **Leave town and castle visits unjudged.** Those are resupply trips behind walls; the spec lets lords split up to
  resupply.
* **Looters keep out of zones around towns and villages (CA17, 1.5.0).** The user asked that looters stay a
  reasonable distance from cities and villages, and that only parties of 50 or more troops may go near villages,
  never near cities. The game's only hourly order for looters is to patrol around the settlement they spawned at, so
  they crowd its gates. The distances are settings; the defaults keep looters out of a town's and a village's
  immediate surroundings without emptying the map between them.
* **Looters: drop options, then move them if needed.** With the patrol around its home settlement dropped a looter
  would have no order left, so the rule gives it a new patrol centre outside the zones with the game's own
  `SetMovePatrolAroundPoint`; Coop sends the movement that follows, as for any party. A new centre needs more
  clearance (9) than the test that moves a party (6), so parties don't flip back and forth.
* **Looters: a model for chases and wandering, a postfix for spawns.** The game asks the party AI model whether to
  chase each party near a looter, so refusing there stops chases into a zone without a patch. Left on a plain patrol
  point the game parks looters on it; a wander radius of 6 keeps them moving. New looters appear at a point the bandit
  spawn behaviour picks near a settlement's gate, and only a postfix there keeps them out of the zones from the start.
* **Looters only.** Castles, hideouts and other bandits are not affected, and boss and quest parties are left alone:
  the request was about looters.
* **Correct the flight, don't replace it (CA19, 1.7.6).** The game's judgement of when to run is sound; what fails is
  the way out. Postfixes on its own decision keep everything else (battles, sieges, armies, quests) as it is.
* **Only for players' armies.** Wars between the AI lords would change if they all escaped each other better, and the
  cost stays small: roads are looked up only for parties near a player.
* **Look at roads, not at straight lines.** A run straight away from the army can end between mountains or at the coast:
  the last lords still caught while this was built had both run into the same dead end. Three hours is as far as the
  game's own straight run.
