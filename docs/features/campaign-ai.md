# Campaign AI (strategy on the campaign map)

Feature id `campaign_ai`, settings area "Campaign AI" (`ai.*`). Code: `src/ScarcityAndSteel/Features/CampaignAi/`
(game side) and `src/ScarcityAndSteel.Core/CampaignAi/` (pure rules, unit-tested).

Soldiers are scarce, so AI lords should campaign like careful commanders: in wartime they keep together, hold the
border villages, and do not send small parties alone into enemy land. Recruiting-trip avoidance and ransom/escape
belong to other areas.

## How it works

Every AI lord re-plans every few hours (vanilla `AiPartyThinkBehavior.PartyHourlyAiTick`). Each vanilla AI behaviour
scores its options (patrol, visit, raid, besiege, defend, engage, gather an army), and the party picks the best.
We add a `CampaignEventReceiver` to the campaign. Its `AiHourlyTick` runs after every vanilla behaviour has scored and
before the party picks. It does two things:

* **Reweights** existing options: multiplies their scores.
* **Adds** up to two "escort" options: follow an army, or regroup with a friendly lord.

Vanilla then picks and applies the option as usual. We never move a party ourselves.

Facts come from a map snapshot taken once per in-game hour. It records:

* factions and the war matrix;
* every active lord party and army, with healthy troops (an army leader carries his whole army), position and
  destination;
* towns, castles and villages with their owner;
* each settlement's distance to the nearest settlement of an enemy of its owner (the front line).

Distances are set in days of travel for an average lord party, so they stay meaningful on any map.

Who is judged: independent AI lord parties of a kingdom that is at war with another kingdom. The rules skip:

* the player;
* army leaders and army members (the army logic steers them);
* parties in a battle, at sea, disbanding, held by a quest, or shut in a besieged settlement;
* clan and minor-faction parties outside a kingdom;
* every kingdom that is not at war with another kingdom.

Army-gathering options are never touched, and a boosted or added option is capped just below the best
army-gathering option. So a lord about to gather an army still gathers it.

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

## Settings

All of them live in the "Campaign AI" area. Change them with `sns.set <key> <value>`, list them with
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

With every toggle off, the receiver returns at once and vanilla AI is untouched. `general.debug_log` = true adds:

* one log line per follow or regroup option added;
* a daily status line with the counters.

## Where it runs

| Part | Runs on | Notes |
|---|---|---|
| Receiver registration (`OnCampaignGameStart`) | every machine | Cheap. It is only registered; nothing else happens on clients. |
| Map snapshot (`HourlyTick`) | authority only (single-player, Coop server) | Main thread, once per in-game hour. |
| Score changes and added options (`AiHourlyTick`) | authority only | On clients Coop does not register vanilla's AI think at all, and our receiver also checks `NetworkRole.IsAuthority`. |
| Pure rules (Core) | wherever called | No game state, no randomness. |

Coop's server party-AI batch runner only replaces the per-frame party AI tick (`Campaign.PartiesThink`, i.e.
`MobilePartyAi.Tick`). It runs parties one after another on the calling thread and does not touch the hourly think.
So all of our code runs sequentially on the main thread.

## How state reaches both players

We do not create or own any synchronised state. On the server we only change option scores, inside vanilla's think.
Vanilla then applies the chosen option through its own `SetPartyAiAction` (for example
`MobilePartyAi.SetMoveEscortParty`). Coop already replicates those AI behaviour changes, escort targets included, to
every client. Both players therefore see NPC lords move as the server decided.

The settings in force are the campaign's copy: stored in the save, and in co-op the server's. The AI runs only on the
server, so only the server's settings matter. Clients' local settings do not affect this feature.

## Save safety

* Nothing is saved: no `SyncData`, no saveable types, no new fields. The snapshot and "seen thinking" list are rebuilt
  after load (the receiver is re-added on every new or loaded game).
* An escort chosen through our option is ordinary vanilla AI state. A save made while a lord follows an army loads
  fine without the mod, and the lord simply re-plans.
* Removing the mod mid-campaign is safe. Adding it to a running campaign is safe too: the rules start at the next
  re-plan.

## Co-op risks and limits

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
| 6 | Let a kingdom gather an army. | Lords still gather; members and leader are never judged. |
| 7 | `sns.set ai.small_party.enabled false`, `sns.set ai.cohesion.enabled false` and `sns.set ai.frontline.enabled false`. (A threshold of 0 isn't enough: with the toggle on, thinks are still judged and counted.) | Counters stop growing. Behaviour returns to vanilla within a few in-game hours. |
| 8 | Save during a war, reload. | No errors. Counters restart from 0. Follow options reappear within about 6 hours. |
| 9 | Co-op: one player leads a small party or an army in a war. | No NPC lord starts following the player's party or army. NPC moves look identical on both clients. No new errors in either log. |
| 10 | Co-op: change a setting with `sns.set` where it applies (server). | Both players see the changed behaviour. Client-side settings have no effect. |

## Decisions

* **Use an appended `CampaignEventReceiver`, not a behaviour listener.** Behaviour listeners run newest-first, so ours
  would score before vanilla. A receiver runs after all of them, so we see every option.
* **Only reweight scores or add options.** Vanilla's own selection, army logic and `SetPartyAiAction` stay in charge,
  and Coop already replicates their effects. There are no Harmony patches.
* **Define "safe" as no enemy forces near, not just distance from the border.** A front line needs lone lords at the
  border. Holding back every border trip stopped lines forming in design checks. Danger is enemy troops.
* **Compare force ratios, own plus friendly against enemy.** A careful commander fights only where he is not
  outnumbered. Company counts by destination too, so lords converge.
* **Use healthy troops for the small-party threshold.** Wounded men do not fight.
* **Apply every rule in wartime only, and only for kingdoms.** The spec is about war. Peacetime and minor factions stay
  vanilla.
* **Cap boosts and added options just below the best army-gathering option.** The spec says "unless gathering into an
  army". Penalties still apply.
* **Skip army leaders and members.** Vanilla disbands an army whose leader picks a non-army option, and members are
  steered by the army.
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
  think without re-reading 18 keys per party.
* **Rate-limit errors.** One bad party must not flood the log.
* **Leave town and castle visits unjudged.** Those are resupply trips behind walls; the spec lets lords split up to
  resupply.
