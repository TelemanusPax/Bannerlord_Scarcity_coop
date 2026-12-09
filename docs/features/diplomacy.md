# War and diplomacy (exhaustion, war goals, Reunify the Empire)

Feature id `war` (plus toggle-only features `war.exhaustion`, `war.claims`, `war.reunify`, `war.ai`, `war.messages`),
settings area "Diplomacy" (`war.*`). Code: `src/ScarcityAndSteel/Features/Diplomacy/` (game side) and
`src/ScarcityAndSteel.Core/Diplomacy/` (pure rules, unit-tested in `tests/ScarcityAndSteel.Tests/Diplomacy/`). The AI's
military focus on war goals lives in the campaign AI (`docs/features/campaign-ai.md`, rule 4, `ai.goals.*`).

Wars should end with borders moved, not with a stalemate bought off with tribute. Each war has stated goals (claimed
towns), kingdoms tire mostly by losing towns, and the AI fights for its goals and makes peace when it is spent. The
three empire kingdoms fight to reunify the Empire and stay hostile to each other until one of them is badly exhausted.

## 1. War exhaustion (`war.exhaustion.*`)

Each kingdom has an exhaustion from 0 (fresh) to 100 (spent) in each of its wars with another kingdom:

| Event in this war | Exhaustion |
|---|---|
| Each own town the enemy took in a siege | +25 |
| Each own castle the enemy took in a siege | +10 |
| Each own village the enemy looted | +1 |
| Every 1,000 own troops killed or wounded | +1 |
| Each week the war lasts | +0.5 |
| Each town or castle taken from this enemy | −10 |

Example: two towns and a castle lost, five villages looted, 3,000 men lost, four weeks of war: 50 + 10 + 5 + 3 + 2 = 70.

**Built on the game's war statistics.** v1.5.7 keeps per-war statistics for both sides of every war in `StanceLink`:
troop casualties, sieges won, of which town sieges, raids won, and the war's start date. The game's own war progress
score (`DiplomacyModel.GetWarProgressScore`, "Kills / Town Sieges / Castle Sieges / Raids") is a relative score built
from the same numbers, and it still drives the game's own peace scores and tribute, untouched. Exhaustion reads those
statistics directly (towns lost = the enemy's town sieges won; castles lost = the enemy's other sieges won; villages =
the enemy's raids won). The game counts a siege as won when the besiegers win the siege battle (or beat a sally), which
in practice is when the fortification falls. Because the game saves these statistics and Coop synchronises them,
every machine computes the same exhaustion at any moment, with no traffic of our own.

The game resets a war's statistics when peace is made, before announcing it, so the final exhaustion of both sides is
taken just before (a read-only Harmony prefix on `MakePeaceAction.ApplyInternal`) and kept with the ended war.
After peace, the exhaustion a war left behind fades by 5 per week (`recovery_per_week`); it makes kingdoms slow to start
new wars (section 4). A new war always starts at 0.

## 2. War goals: claims (`war.claims.*`)

When a war between two kingdoms starts, by any path (a kingdom vote, a player ruler's declaration, a call to war, a
new kingdom), claims are set at once:

* The **declarer** claims up to 2 (`per_war`) towns of the defender: the ones nearest to its own towns and castles,
  i.e. on the border between the two realms. Distance ties go to the lower settlement id, so it is deterministic.
* The **defender** counter-claims 1 (`counter`) town of the declarer, chosen the same way.
* A war the mod did not see start (wars at the start of a new campaign, wars in a save made without the mod, wars
  started while war goals were off) gets claims within the hour; since the declarer is unknown, both sides claim 2
  towns as attackers.
* A player ruler's wars get claims automatically, like anyone's (choosing them by hand is not offered).

Each claim is **held** (the side that held it when claimed still does), **taken** (the claimant holds it) or **held by**
a third realm. Taken claims count while the war goes on, so a kingdom's goals are met when it holds its claims at peace.

When the war ends, the peace message names the claims taken. **Tribute follows the land**: the daily tribute the game
sets for the side asking for peace is cut by 50% (`tribute_cut`) for each claimed town the receiving side took from it;
two claimed towns taken mean no tribute at all. The game's own tribute formula is otherwise unchanged (it sees the
game's own peace scores, not the biases of section 4).

## 3. Reunify the Empire (`war.reunify.enabled`)

The claimants are the game's three empire kingdoms, by their ids `empire` (Northern), `empire_w` (Western) and
`empire_s` (Southern), whoever rules them; a new kingdom of imperial culture (a player's or a rebel one) is not a
claimant. A claimant that is destroyed drops out.

Each claimant claims **every town the Empire built that another realm holds**. "Built by the Empire" is the
settlement's founding culture: the culture area keeps each settlement's builders' culture in its saved mixture
(`Settlement.Culture` follows the people and drifts, the builders' culture never changes). Without that record (the
culture area missing or off) the settlement's own culture is used, which then is the builders' culture. Vanilla Calradia
has 19 empire-built towns, so each claimant starts with claims on the 12 to 13 it does not hold. Castles are not
claimed.

These claims count wherever claims count: the AI's peace and war scores (section 4), the AI's military focus against
the holder when at war with it (campaign AI rule 4), the Wars section, and the War goals section of each such town.
On top of that:

* **No peace between two empire kingdoms** until one of them has at least 70 exhaustion (`war.ai.imperial_peace_at`).
* **No alliances between two empire kingdoms** (the alliance model refuses: "Rival claimants to the Empire will not
  ally."). An alliance made before stays until it ends.
* **New wars soon after peace**: an empire kingdom strongly wants war with another one once the exhaustion left from
  their last war is below 30 (`war.ai.imperial_rewar_below`). The game itself allows no new war within 20 days of a
  peace.

External threats do not stop this: the three stay hostile to each other while they are fresh, which is the intent.

## 4. AI war and peace decisions (`war.ai.*`)

The game's AI proposes peace when its peace score passes its decision threshold (the value of its settlements / 6)
and the other side finds peace "suitable", and proposes war when its war score passes the threshold. Kingdom votes
and the player's own options read the same functions. A decorator of the game's `DiplomacyModel` adds biases in units
of that threshold, so they mean the same for small and large realms:

| Situation | Bias on the kingdom's score of making peace |
|---|---|
| Exhaustion at or above 60 (`peace_at`) | + 2 (`seek_peace_weight`), rising to + 4 at 100 |
| Exhaustion below 60 | − 1 (`fight_on_weight`) at 0, fading to 0 at 60 |
| Its claims on the enemy (war claims and reunify claims) | from − 1 (all still held by the enemy) to + 1 (all taken) (`claims_weight`) |

Both the kingdom score and the per-clan score used in votes get the same bias. From 60 exhaustion the game's own
score counts as no less than 0 before the bias is added: the game scores a fresh war's peace about 3 thresholds below
zero, so without this an exhausted kingdom would propose peace only near 80 (soak of 2026-12-09).

**Refusing peace** ("is peace suitable", the other side's consent, used by the AI's proposals, by votes and by the
game's permission to propose peace at all):

* Two empire kingdoms refuse peace while both are below 70 exhaustion (with Reunify on).
* A side that started the war (its own claims, not counter-claims; both sides in a war whose start was not seen)
  refuses peace while any of its claims is still held by the enemy, its exhaustion is below 60 and the enemy's is
  below 80 (`surrender_at`). A claim held by a third realm no longer counts. So an attacker fights until it has its
  goals, is spent, or has beaten the enemy (a 90-day soak held a 94-exhaustion Khuzait in its war for two months
  before this limit).

These refusals need exhaustion on, since exhaustion is what eventually ends such a war.

**Accepting peace** comes first: unless it refuses, the side asked accepts once its claims are all taken (war goals
met), once the proposer has reached 80 exhaustion (`surrender_at`), or once it has itself reached 60. Only otherwise
does the game's own test decide, which refuses while the side asked scores peace far below zero, as a winner always
does, until the war is 150 days old. In the full-build soak (2026-12-09) the southern Empire stayed at war at 100
exhaustion with an Aserai that held both its claims and four towns.

**Declaring war** (`GetScoreOfDeclaringWar`):

* An empire kingdom wants war with another empire kingdom while its exhaustion left from their last war is below 30
  and no war it is fighting has brought it to 60 (always, if exhaustion is off). It then gets + 3
  (`imperial_war_weight`), and the game's own score counts as no less than 0 first: the game scores a war on an
  imperial rival 2.5 to 5 thresholds below zero while the kingdom fights abroad, and in a 90-day soak no imperial war
  started at all with the bias alone.
* Exhaustion holds any kingdom back: − 1 (`exhausted_war_weight`) × the higher of its exhaustion left from the last war
  with the target and its worst ongoing war, / 100.

The game's own scores, influence costs and its 20-day truce all still apply; the mod never declares war or makes
peace itself. The game's "always" and "never" scores (peace with a realm that cannot reach you, a war that cannot
happen) are left alone.

## 5. Governance window, messages, console

* **Realm page, "Wars"** (order 50): each war of the realm, oldest first, with its length and who declared it; both
  sides' exhaustion as meters (tooltip: the breakdown, towns, castles, villages, men, weeks, places taken); every claim
  of the war with its state ("taken", "held", "lost", "held by ..."), ours first; the Reunify goal against that enemy
  ("Reunify the Empire: Vlandia holds 2 imperial towns") and the enemy's reunify claims on us; for a claimant, a
  "Reunify the Empire" line ("7 of 19 imperial towns held", tooltip: every imperial town held by others); peace made in
  the last 30 days with the exhaustion left and the claims taken. At peace: "Vlandia is at war with no other realm."
* **Settlement page, "War goals"** (order 50, towns with claims only): "Claimed by Vlandia in its war with Sturgia",
  "Counter-claimed by ...", "Claimed by the Western Empire (Reunify the Empire)". Green when the claimant is the
  viewer's realm, amber when the viewer's realm holds the town.
* **Messages** (`war.messages.enabled`), in addition to the game's own notifications:
  "Vlandia declares war on Sturgia. Claims: Sargot, Tyal. Sturgia claims Ocs Hall in return." (plus "The Western Empire
  fights to reunify the Empire (3 towns)." when it applies) and "Vlandia and Sturgia make peace. Claims taken: Sargot
  (Vlandia). Exhaustion: Vlandia 34, Sturgia 72."
* **Console**: `sns.wars` lists every tracked war (origin, days, exhaustion, each claim with its state and holder) and
  each claimant's reunify targets. `sns.status` has a one-line summary for `war` with a fingerprint of the ledger.

## Settings

All in the "Diplomacy" area; change with `sns.set <key> <value>`, list with `sns.settings war.`. Everything is read at
use time, so changes apply at the next decision or window refresh. Claims already chosen stay.

| Key | Default | Range | Meaning |
|---|---|---|---|
| `war.exhaustion.enabled` | true | | Toggle: war exhaustion. Off: exhaustion is 0 everywhere and the refusals of section 4 stop. |
| `war.exhaustion.town_lost` | 25 | 0–100 | Per own town lost. |
| `war.exhaustion.castle_lost` | 10 | 0–100 | Per own castle lost. |
| `war.exhaustion.village_looted` | 1 | 0–20 | Per own village looted. |
| `war.exhaustion.per_1000_casualties` | 1 | 0–20 | Per 1,000 own troops killed or wounded. |
| `war.exhaustion.per_week` | 0.5 | 0–10 | Per week of war. |
| `war.exhaustion.fort_taken` | 10 | 0–100 | Removed per town or castle taken from this enemy. |
| `war.exhaustion.recovery_per_week` | 5 | 0–100 | Fall per week of peace of the exhaustion a war left. |
| `war.claims.enabled` | true | | Toggle: war goals (claims, tribute cut, claim display, claim refusal). |
| `war.claims.per_war` | 2 | 0–5 | Towns the declarer claims. |
| `war.claims.counter` | 1 | 0–5 | Towns the defender counter-claims. |
| `war.claims.tribute_cut` | 0.5 | 0–1 | Tribute cut per claimed town the receiver took. |
| `war.reunify.enabled` | true | | Toggle: Reunify the Empire. |
| `war.ai.enabled` | true | | Toggle: AI war and peace scores and refusals (section 4). |
| `war.ai.peace_at` | 60 | 0–100 | Exhaustion from which a kingdom seeks peace; below it an attacker with untaken claims refuses. |
| `war.ai.imperial_peace_at` | 70 | 0–100 | Two empire kingdoms make peace only once one is at least this exhausted. |
| `war.ai.seek_peace_weight` | 2 | 0–10 | Peace bias at `peace_at` (doubles at 100). |
| `war.ai.fight_on_weight` | 1 | 0–10 | Bias against peace at exhaustion 0. |
| `war.ai.claims_weight` | 1 | 0–10 | Claims bias range (− all untaken, + all taken). |
| `war.ai.imperial_war_weight` | 3 | 0–10 | War bias between empire kingdoms when rested. |
| `war.ai.imperial_rewar_below` | 30 | 0–100 | "Rested" for the imperial war bias. |
| `war.ai.exhausted_war_weight` | 1 | 0–10 | War bias against an exhausted kingdom's new wars (full at 100). |
| `war.messages.enabled` | true | | Toggle: war and peace messages. |

## Where it runs

| Part | Runs on | Notes |
|---|---|---|
| `WarBehavior`: recording wars, choosing claims, closing wars, hourly reconcile, save | authority (single-player, Coop server) | Registered everywhere; a co-op player's game only keeps a view (below). |
| `MakePeaceSnapshotPatch` (prefix, read only) | authority | Checks `NetworkRole.IsAuthority`; never skips the game's code. |
| `SnsDiplomacyModel`, `SnsAllianceModel` | every machine | Deterministic: synchronised game state (war statistics, owners, kingdom ids), settings, and the ledger this machine sees. The AI decides on the authority only. |
| Exhaustion | every machine | Computed from the synchronised war statistics. |
| Reunify claims | every machine | From settlement owners and founding cultures (both the same everywhere). |
| "war.state" answer | authority | SnsNet query handler: ongoing wars and those ended in the last 30 days. |
| Sections, messages | where a player is | Single-player at once; a co-op player's game after the host's answer; the Coop server shows none. |
| AI military focus | authority | Campaign AI receiver (rule 4). |

## How state reaches both players

* **Exhaustion**: nothing to send. The war statistics it is computed from are vanilla state that the game saves and
  Coop synchronises; both players see the same live numbers. Final exhaustion of ended wars travels with the ledger.
* **Claims (the ledger)**: kept on the authority and saved there. A co-op player's game has the ledger from the save it
  joined with and asks the host for the current one (SnsNet query `war.state`, key `all`) when it opens the Governance
  window (at most once an in-game hour) and whenever Coop replays a war or a peace (at once, coalesced to one query per
  two seconds). Until the answer arrives the Wars section shows "Claims: asking the host..." for a war it doesn't know.
* **Messages**: a co-op player's game sees the war or peace through Coop's replay, queries, and shows our message when
  the answer has it (usually within a second or two; dropped after a day if no answer comes). The game's own
  notification shows first, as usual.
* **Settings**: the campaign's copy (the server's in co-op); the AI decisions only use the authority's.

## Save safety

* One text entry, `sns_war_v1`, in our own behaviour's `SyncData`: a header line `sns_war 1`, one line per war and
  per claim (StringIds and invariant numbers). No saveable types, no fields on game objects.
* A save without the entry (new mod user, or made before this feature) loads with an empty ledger; the wars going on
  are found when the session starts and get claims (both sides as attackers).
* Unreadable data (any malformed line): a warning in the log and a fresh start, then the same reconcile.
* Removing the mod: the game ignores the entry; vanilla diplomacy resumes. The patch only reads, so nothing of ours
  stays in game state.
* Only ongoing wars and the last ended war of each pair of kingdoms are kept, so the entry stays small.

## Co-op risks and limits

* **A player's view lags the host** by one query round trip, and between queries a player's game doesn't learn of
  claims taken or changed. Claim states (held/taken) are computed live from synchronised owners, so they are current;
  only the list of claims can be stale, and only after a war starts or ends while the window is closed.
* **Kingdom screen numbers on a player's game** (vanilla's support numbers for war and peace) are computed locally with
  the player's ledger view. If it is stale, the shown numbers can differ slightly from the host's; the host's decide.
* **No Coop chat hook, no answer**: if SnsNet can't reach the host, the player's game keeps the joined save's ledger and
  shows no war messages from us (the game's own notifications still appear). Exhaustion still works.
* **Answer size**: one answer is one SnsNet message; with a realistic number of wars it is a few kilobytes (a few dozen
  chat lines). If it ever exceeded about 12,000 characters, the recently ended wars would be left out.
* **AI refusals apply to player-ruled kingdoms too**, because models must not depend on which hero is "the player" on a
  machine: an AI kingdom will not offer peace to a player ruler whose own claims are untaken while the player's realm is
  below 60 exhaustion, and an empire kingdom ruled by a player stays in the Reunify rules. The player can still propose
  peace (the other side then judges by its own exhaustion and claims).
* **Peace forced by Coop or other mods** without `MakePeaceAction` would skip the final-exhaustion snapshot; the ledger
  then keeps the last hourly values.
* **Other mods that replace the diplomacy or alliance model** registered after ours win; we then decorate nothing.
  Mods registered earlier are decorated (we call whatever model was there as `BaseModel`).
* **Rebellions**: rebel clans are not kingdoms, so their wars get no claims. A rebellion that becomes a kingdom does.
* **Errors**: every hook is wrapped; models fall back to the game's own result; the first 5 errors per part are logged.

## Playtest checklist

Single-player first, then co-op with two players. Use `sns.wars` (authority, or a player's game for its view) and
`sns.status`.

| # | Do | Expect |
|---|---|---|
| 1 | Start a new campaign; run `sns.wars`. | Every war already going on is listed with origin "unknown" and 2 claims per side, nearest the other's land. The three empire kingdoms show their reunify targets. |
| 2 | Wait for (or cause) a war declaration between two AI kingdoms. | Message: "X declares war on Y. Claims: A, B. Y claims C in return." `sns.wars` shows the war with its origin. |
| 3 | Open the Governance window, realm page, during a war of your kingdom. | "Wars" lists the war: days, both exhaustion meters with breakdown tooltips, claims with states. |
| 4 | Open a claimed town's settlement page. | "War goals": "Claimed by X in its war with Y". An imperial town held by a non-empire realm also lists the empire claimants. |
| 5 | Watch a claimed town change hands (or take one). | Its claim shows "taken"; the loser's exhaustion meter jumps by about 25. |
| 6 | Let a war run until one side passes 60 exhaustion. | That side proposes peace within days; peace happens unless the other side is an attacker with untaken claims below 60 (or the pair is imperial and both are below 70). |
| 7 | Make peace (any way). | Message names claims taken and both exhaustion values. Tribute (kingdom diplomacy screen / encyclopedia) is smaller than usual when the receiver took claimed towns. "Peace with ..." appears in the Wars section for 30 days. |
| 8 | Watch two empire kingdoms at war. | No peace until one reaches 70. No alliance between them. After a peace, the less exhausted one declares war again within weeks (after the game's 20-day truce). |
| 9 | Try to propose peace as a player ruler at war with an attacker that has untaken claims. | The game's peace option is unavailable (vanilla reason text) until their exhaustion reaches 60 or their claims are taken. |
| 10 | `sns.set war.ai.enabled false`. | Kingdoms make war and peace as in vanilla; claims and exhaustion still shown. |
| 11 | `sns.set war.claims.enabled false`, start a war, then switch it back on. | No claims while off; within the hour after switching on, the war gets claims. |
| 12 | Save during a war, reload. `sns.wars` before and after. | Same wars, claims and fingerprint. |
| 13 | Load a save made without the mod. | Log: "No war data in this save"; `sns.wars` lists the ongoing wars with claims. |
| 14 | Co-op: player opens the Governance window during a war. | Claims appear (after "asking the host..." for a moment). `sns.status` on the player's game says "host's state received". |
| 15 | Co-op: a war starts and a peace is made. | Both players get the messages a moment after the game's own notifications; the server log has the "declares war" / "make peace" lines. |

## Decisions

* **Exhaustion from the game's own per-war statistics.** They are saved by the game and synchronised by Coop, so every
  machine computes the same value with no new state; v1.5.7's war progress score uses the same numbers.
* **Town losses dominate (25 vs 10 vs 1).** The user wants wars to end with borders moved.
* **Snapshot exhaustion in a prefix on `MakePeaceAction.ApplyInternal`.** The game resets the statistics before
  announcing peace; this is the last moment they are readable.
* **Claims on the authority, delivered by query.** SnsNet has no push; the query runs when a player looks or when Coop
  replays a war or a peace, which is when the data matters.
* **Claims nearest the claimant's towns and castles.** That is "on the border" without needing map regions, and it is
  deterministic.
* **Unseen wars: both sides claim as attackers.** The declarer is unknown; symmetry is fairer than a guess.
* **Empire claimants by kingdom id, not culture or ruler.** Robust to rulers changing and to new imperial-culture
  kingdoms; the user's goal names the three imperial kingdoms.
* **Founding culture from the culture area's builders' culture.** `Settlement.Culture` drifts with the people.
* **Biases in units of the game's decision threshold.** Same meaning for small and large realms; the game still makes
  every decision.
* **Refusals through "is peace suitable".** It is the game's own consent check, read by AI proposals, votes and the
  peace-permission model, so one rule covers all of them.
* **The game's tribute formula sees its own peace scores.** Otherwise an exhausted payer would always land in its top
  tribute tier; claims then shape the tribute instead.
* **Exhaustion per war starts at 0; the residual only damps new wars.** "Per kingdom per war", as designed; the residual
  makes a beaten kingdom slow to start the next war.
* **No alliances between empire claimants.** Rival claimants to one throne stay hostile.
* **Messages in addition to the game's notifications.** They carry what the game's don't: claims and exhaustion.
* **No hand-picked claims for players.** It would need new UI; automatic claims follow the same border rule.
