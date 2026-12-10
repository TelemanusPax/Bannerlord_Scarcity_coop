# Culture: army templates on the campaign map and settlement culture mixture (work package E)

Spec sections 5 (campaign side: culture templates, recruit rarities) and 9 (settlements and culture). The battle side
of section 5 (commander tactics) belongs to work package D.
Code: `src/ScarcityAndSteel/Features/Culture/` and `src/ScarcityAndSteel/Features/ArmyTemplates/` (namespace
`ScarcityAndSteel.Features.CultureArmies`, so it shadows neither `Core.Army.ArmyTemplates` nor TaleWorlds' `Army`).
Pure logic: `src/ScarcityAndSteel.Core/Culture/` (drift, map, notables, save format, display, loyalty) and
`src/ScarcityAndSteel.Core/Army/` (`TroopGraph`, `RecruitMix`, `RecruitPreference`; `ArmyTemplates.cs` unchanged).
Tests: `tests/ScarcityAndSteel.Tests/Culture/` (drift, notables, save format, display/loyalty) and `/Army/` (troop
trees, rarity maths, recruit preference). Vanilla behaviour quoted below was read from the v1.5.7 IL.

## Features and settings

| Feature (id) | What it does | Settings (default) |
|---|---|---|
| Culture mixture (`culture.mixture`) | Every town, castle and village holds a share of each culture (integer parts per million). Once a day each new mixture is the normalised sum of: its own mixture × inertia (town 2, castle 1.5, village 1); every settlement within the radius: pull × closeness (1 − d²/R²)² × its source weight (town 1, castle 0.6, village 0.3) × its share² per culture (a settlement strongly of one culture radiates more of it); village ↔ its town or castle, both ways, with the same emission; the governor's culture (villages feel their town's or castle's governor at half strength); the realm's culture with pull = base + growth × uninterrupted days of tenure. The realm is the holder's map faction (kingdom, or a clan without one). Tenure counts days the land has been held by a realm *of the same culture*: granting the fief to another lord, or another kingdom of that culture, keeps the clock; passing to a realm of another culture restarts it. The realm weight never stops growing, so the realm always wins; a border that keeps changing hands never turns. Start (new campaign or first load of an existing save): 100% the current culture, built by it; land held by a realm of its own culture counts 840 days of tenure already, foreign-held land starts at 0. On the real map with defaults (simulation during development): no settlement turns without a conquest, border shares settle at ≤ 22.5% foreign; a conquered lone town turns in about 1.3–2.9 years; in a conquered region half the settlements have turned after about 1.6 years and all after about 2.1; land swapping realms every 42 or 84 days never turns. | `culture.mixture.enabled` (on), `.radius` (50), `.neighbour_pull` (0.025), `.bound_pull` (0.02), `.town_source` (1.0), `.castle_source` (0.6), `.village_source` (0.3), `.town_inertia` (2.0), `.castle_inertia` (1.5), `.village_inertia` (1.0), `.governor_pull` (0.006), `.village_governor_factor` (0.5), `.realm_base` (0.002), `.realm_growth` (0.00012), `.initial_tenure_days` (840) |
| The people change (`culture.population`) | `Settlement.Culture` (the culture the game shows and uses) = the mixture's leading culture; an exact tie keeps the current one. Everything the game derives from it follows: militia, villagers and their carts, townsfolk, shopkeepers and the tavern crowd in scenes, tournament fighters, notables born there, music. A message announces each flip. Off: builders' cultures everywhere, the mixture still drifts. | `culture.population.enabled` (on) |
| The stones stay (`culture.stones`) | Where the people's culture differs from the builders', these keep the builders' culture: tavern, arena and keep menu backgrounds; the map conversation scene inside the settlement (`conv_<culture>_…`); meeting scenes outside the walls (siege encounter and parley; a builders' scene picked by a hash of the settlement id); the settlement's weather atmosphere (`semicloudy_<culture>`). Town and village scenes come from each settlement's own data and never change. | `culture.stones.enabled` (on) |
| Fading conquest penalty (`culture.loyalty`) | `SettlementLoyaltyModel` decorator. Vanilla adds −3 loyalty/day ("Owner Culture") whenever the owner clan's birth culture differs from the settlement's culture. Now the effect is −3 × mult × (1 − the realm culture's share of the settlement), whoever the lord is: full on the day of conquest, falling a little each day as the realm's share grows, no jump when the leading culture flips, nothing for a lord born abroad on a fief of his realm's culture. Shown in the same "Owner Culture" tooltip line. | `culture.loyalty.enabled` (on), `.penalty_mult` (1.0) |
| Notables come over (`culture.notables`) | Daily, per settlement: each culture's fair number of notables = its share × the number of notables. When the culture most short of its fair number is short by at least the threshold, the least powerful notable of the most over-represented culture adopts it (ties by id); at most one notable per settlement per day. With 6 notables the first comes over at a 12.5% share and the last at 95.8%; on a frontier that stays at a few percent nobody changes. The 0.75 threshold gives hysteresis (no flipping back and forth). | `culture.notables.enabled` (on), `.threshold` (0.75) |
| Recruits change with their notable (`culture.notables.recruits.enabled`) | After the game's daily volunteer update of a town or village, recruits a notable offers that belong to another main culture's basic or noble line become the troop of the notable's culture in the same line, at most the same tier, with the closest role (khuzait horse archer → vlandian cavalry, vlandian crossbowman → khuzait hunter, …). New recruits already follow the notable's culture (vanilla). | `culture.notables.recruits.enabled` (on) |
| Nameplate (`culture.nameplate`) | The map nameplate shows the mixture and the day's movement, e.g. "Pravend (Vla 62% Emp 38%, moved 0.4% today)", when the leading culture is below 99.5% or the mixture moved at least 0.05% today; up to 3 cultures of at least 0.5%. Unmixed settlements keep their plain name. | `culture.nameplate.on_map` (off since 1.1.0), `.mixed_below` (0.995), `.moved_from_percent` (0.05), `.max_cultures` (3) |
| Culture army templates (`army.templates`) | AI lord parties (not parties of human players or of clans a human player leads, also on Coop's server (DECISIONS CO21); not garrisons, caravans or villagers) follow one of their clan culture's two templates, chosen once per clan (`ArmyTemplates.ChooseFor(culture, clan id)`). A troop's role is the role mix of the troops at the end of its upgrade tree (`DefaultFormationClass`; crossbowmen by weapon), so a recruit counts as what it becomes. Fill = members ÷ size limit; while `party.size.ai_vanilla_judgement` is on (default) that is the lord's vanilla limit, as for his strength (DECISIONS F5), so templates apply at normal party sizes despite the large limits. Below the "take anything" fill (war 0.5, peace 0.25) the lord recruits whatever he finds (vanilla). Above it, the template's gaps are template × (troops + 1) − composition per role; a recruit fits when at least `fit_share` of its line falls on roles in deficit. At war he passes over unfitting recruits only while a fitting one is within his reach at that settlement; in peace he always passes them over. | `army.templates.enabled` (on), `.war_free_fill` (0.5), `.peace_free_fill` (0.25), `.fit_share` (0.5) |
| Upgrade toward the template (`army.templates.upgrades.enabled`) | `PartyTroopUpgradeModel` decorator: when a troop can upgrade along several branches and one fills the template's gaps better by at least half a troop, AI lords take that branch (weight 9999 : 1); otherwise the game's choice stands. | `army.templates.upgrades.enabled` (on) |
| Template recruit rarities (`army.rarity`) | `VolunteerModel` decorator, `GetBasicVolunteer` only (the type, never the number or refill rate). Vanilla offers a culture's noble line (e.g. Khuzait Noble's Son) only from rural notables of castle villages. Each culture now gets the noble share (within 10–70%) that brings its recruit pool closest to the mean of its two templates: with vanilla trees empire 20%, aserai 37%, sturgia 10%, vlandia 33%, battania 55%, khuzait 60%. Castle villages still give nobles first; the rest of the share is spread over every other notable so the culture-wide share matches. Vanilla draws one type per notable per day; the draw is a hash of notable and day. Strength blends from vanilla (0) to the template share (1). Any other troop the base model returns (other mods) is kept. | `army.rarity.enabled` (on), `.min_elite_share` (0.10), `.max_elite_share` (0.70), `.strength` (1.0) |

Console: `sns.culture` (summary, the 15 most mixed settlements, fingerprint) and `sns.culture <settlement name or id>`
(full mixture, builders, realm, tenure, last movement, notables with culture and power). `sns.status` lists every
feature; `army.rarity` shows the noble shares in force.

## Where each part runs

| Part | Runs |
|---|---|
| `CultureMixtureBehavior`: daily step, notable conversion, `Settlement.Culture` | Every machine (server and each client), replayed from the same state and inputs. Hourly catch-up only when more than a day behind (at most 84 days, more are skipped with a warning). |
| Loyalty decorator (`SettlementLoyaltyModel`) | Every machine; deterministic. The daily loyalty change itself is applied on the server; clients use it for tooltips. |
| Rarity decorator (`VolunteerModel.GetBasicVolunteer`) | Registered everywhere; called by vanilla volunteer generation, which in co-op runs only on the server. Deterministic hash, no `MBRandom`. |
| Upgrade decorator (`PartyTroopUpgradeModel.GetUpgradeChanceForTroopUpgrade`) | Registered everywhere; called by the party upgrader, server only in co-op. |
| Recruit conversion (postfix on `UpdateVolunteersOfNotablesInSettlement`), template recruiting (prefix + finalizer on `RecruitVolunteersFromNotable`, prefix on `ApplyInternal`) | Authority only (checked, and Coop runs these methods only on the server). High priority, before Coop's default-priority postfixes. |
| Stones patches, nameplate | Display only, wherever a player looks; the nameplate text is published only where there is a local player. |

## How state reaches both players

* The mixture is never sent. Every machine starts from the same state (the save; clients load the server's save on
  join) and replays the same deterministic step: integer parts per million, doubles combined only by + − × ÷ in a
  fixed (ordinal id) order, largest-remainder rounding, no randomness. Its inputs are synchronised game state: each
  settlement's map faction culture, its town's governor, the notables and their power. `sns.culture` prints a
  fingerprint of the whole state to compare between machines.
* `Settlement.Culture`: written locally on each machine from its own replay. Coop does not replicate our direct field
  writes and does not need to. The game does not save this field (it is re-read from the map XML on load), so it is
  re-applied when the session starts. No vanilla code changes it at run time (checked in the IL: only the XML loader
  writes it).
* Notables' `Hero.Culture`: each machine converts the same notable in its replay. The game saves this field, so a
  joining client gets the server's values.
* Recruits (rarity, conversion, template preference) are decided on the server and reach clients through Coop's
  volunteer sync: its snapshot postfix on the daily update runs after our high-priority conversion postfix. During
  template recruiting the unwanted slots are hidden only for that call. Coop sends a snapshot of a notable's whole
  volunteer array when a recruit taken from him is applied, so his hidden slots are put back just before that
  (`ApplyInternal` prefix; the game takes at most one recruit per notable per call). Every other hidden slot is put
  back by a finalizer before anything reads it. Clients never see a hidden slot.
* Party rosters and upgrades: vanilla code on the server; Coop replicates rosters.
* Settings: the campaign's copy (in the save; in co-op the server's) on every machine.

## Save safety

* One string under the key `sns_culture_v1`: header `sns_culture 1`, a `day N` line, one line per settlement
  (`s <id> <builder> <realm|-> <tenure> <moved> <culture>=<ppm>,…`). No saveable types, no fields on game objects.
* No data (new campaign, or an existing save without the mod's data): every settlement starts 100% its current
  culture (logged). A malformed line is skipped and that settlement starts fresh (warning). An unreadable header
  means a fresh start.
* Removing the mod: settlements show their builders' cultures again (the game re-reads them from its XML). Converted
  notables keep their new culture (a normal vanilla state). Offered recruits stay valid troops.
* Turning `culture.mixture.enabled` off shows the builders' cultures again at once and pauses drift and tenure. Turning
  it back on resumes where it stopped; a change of realm while off restarts the clock.

## Co-op risks and limits

* **Replay drift.** A synchronised change can land on a client on the other side of its daily step than on the
  server: an owner or governor change around midnight, or a notable's power on a near tie. That client's mixture can
  then differ slightly from then on. Effects stay on that client: nameplates, loyalty tooltips, a notable's shown
  culture, townsfolk in its own scenes. The server stays authoritative for militia, recruits and loyalty. Detect it
  by comparing `sns.culture` fingerprints; fix it by rejoining (the client reloads the server's save).
* **Settings changed mid-session** (`sns.set` on the host) reach clients only when they rejoin. Until then their
  replay uses the old values and drifts. Change culture settings, then have the other player rejoin.
* **Missed day boundaries** (for example a client's clock jumping to catch up with the server) are stepped at the
  next daily tick, or at the next hourly tick when more than a day behind. Those steps use that moment's inputs, the
  same as the server unless something changed in between.
* **Recruiting chain.** Main's recruitment package (recruiting rights, slow refill) decorates `VolunteerModel` and
  wraps `RecruitVolunteersFromNotable` too. Ours delegates every member except `GetBasicVolunteer` and asks the full
  model chain (`MaximumIndexHeroCanRecruitFromHero`) what is within a lord's reach. A lord without rights at a
  settlement gets no preference there: nothing to recruit anyway. No-spawn parties start empty, so they take
  anything until half (war) or a quarter (peace) of their size limit (the vanilla limit by default, see above).
* Templates steer only AI recruiting from notables and upgrades. Prisoners, mercenaries and garrison transfers are
  untouched. Templates exist for the six main cultures only. Human parties are never steered. Single-player excludes
  the player clan, and in co-op Coop itself blocks AI recruiting and automatic upgrades for every player's party.
* Notable conversion follows `Hero.Power`. If Coop does not sync it exactly, a client may show a different notable
  converting; recruits still come from the server.

## Playtest checklist

| Do | Expect |
|---|---|
| New sandbox campaign, console `sns.culture`. | "day N, … settlements, 0 mixed, 0 turned …, fingerprint …". |
| Wait 2–4 weeks; look at border settlements on the map. | Nameplates like "Name (Vla 96% Bat 4%, moved 0.1% today)"; inland ones plain. Foreign shares stay small (≤ ~22%) and nothing turns without a conquest. |
| Conquer a town (or follow an AI conquest), check `sns.culture <town>` every few weeks. | Realm share grows slowly, then faster; the town turns in roughly 1.3–2.9 years (lone town); a message "X: most of its people are now Y (…)". |
| Loyalty tooltip of a freshly conquered town, then weeks later. | "Owner Culture" ≈ −3 at first, shrinking day by day; no jump when the culture flips. A lord born abroad holding a fief of his realm's culture: 0. |
| Grant a fief to another lord of the same kingdom. | `sns.culture <fief>`: tenure keeps counting. |
| A settlement changing hands every few weeks. | Never turns; tenure restarts at each change of realm culture. |
| A turning town: `sns.culture <town>` lists notables. | The least powerful adopt the new culture one at a time as its share grows; their recruits switch to the new culture's line within a day. |
| Visit a town whose leading culture flipped. | Militia, townsfolk and tavern crowd of the new culture; tavern, arena and keep backgrounds, conversation and meeting scenes still the builders'. |
| Recruit screens in Khuzait towns and villages over a few days. | Noble's Sons outside castle villages too (about 60% of Khuzait recruits); Sturgian nobles stay rare (10%). Recruit counts unchanged. |
| Follow AI lords at war above half their vanilla party size, and in peace above a quarter. | Their parties drift toward their template (e.g. Khuzait horse-archer heavy); in peace they pass over unfitting recruits. Below those levels they take anything. |
| Co-op: both players run `sns.culture`. | Same fingerprint. After the host changes a culture setting they may differ until the client rejoins. |
| `sns.status`. | Lines for `army.templates`, `army.rarity` (noble shares) and the `culture.*` features. |

## Decisions

| Decision | Reason |
|---|---|
| Mixture in integer parts per million, largest-remainder rounding, fixed order, no randomness. | Bit-identical replay on every machine; shares always add up to exactly 100%. |
| Replay on every machine instead of sending state. | Coop has no channel for our data. Every input is already synchronised, so the save on join plus a deterministic step keeps machines together. |
| A neighbour emits its share squared. | "A settlement strongly of one culture radiates more of it"; a mixed one radiates less of everything. |
| Realm pull grows linearly and without limit with tenure; tenure belongs to the realm's culture. | "The realm gets there in the end", wherever the settlement is; same-culture transfers keep the clock; a contested border never accumulates. |
| 840 days of tenure at the start for land held by its own culture's realm, 0 for foreign-held land. | Keeps the start-of-game map stable (borders mix a little, nothing turns); land held by a foreign realm at the start behaves like a recent conquest. |
| Notable threshold 0.75 of a notable; one per settlement per day; least powerful first; ties by id. | Spec ("one by one, least powerful first"); hysteresis; deterministic. |
| Recruit conversion through the troop trees (same line, tier at most the same, closest role by a role-similarity table). | Works for any culture's trees without a hand-written table. |
| `Settlement.Culture` follows the leading culture; architecture-like choices are pointed back at the builders. | "The stones stay, the people change"; an exact tie keeps the current culture, so nothing flickers. |
| Music and ambient sound follow the people. | They come from the settlement's culture and belong to who lives there; the scenes don't change. |
| Vanilla features that compare a settlement's culture (Citizenship policy, notables and rebels born there, quest targets) see the people's culture. | It is the culture the game shows; story-mode quest counts based on culture may shift accordingly. |
| Loyalty: vanilla penalty × mult × (1 − realm share), in the vanilla "Owner Culture" line. | Spec ("follows the realm's share", "falls a little each day"); one tooltip line. |
| Template per clan via `ArmyTemplates.ChooseFor`; player clans excluded. | Spec; players build their own armies. |
| A recruit is judged by the role mix of what it becomes. | Spec: role from the troop tree, upgrade targets and `DefaultFormationClass`. |
| Free / prefer (war) / strict (peace) by fill ratio. | Spec: scarce troops mean recruiting what you find, especially well below maximum size; stricter in peace. |
| Preference by hiding unfitting slots for one recruiting call, restored before each applied recruit and in a finalizer. | Vanilla's choice, prices, rights fees and Coop's sync all run unchanged; hidden slots never reach a client. |
| Upgrade preference only when one branch is better by at least half a troop of gap. | Otherwise the game's (and other mods') choice stands. |
| Rarity: per-culture noble share fitted to the templates' mean, castle villages first, hash per notable and day. | Changes the mix, never the number (chains with the slow-refill rate decorator); matches vanilla's one draw per notable per day. |
| Volunteer patches at high priority. | They run before Coop's default-priority postfixes, so its snapshots carry our changes. |
