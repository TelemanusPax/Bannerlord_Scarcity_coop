# Recruitment, captivity and economy (work package A)

Spec sections 1 (recruitment scarcity), 2 (ransom, escape) and 8 (party size, wages, upgrades, workshops).
Code: `src/ScarcityAndSteel/Features/Recruitment/`, `src/ScarcityAndSteel/Features/Economy/`; pure maths in
`src/ScarcityAndSteel.Core/Recruitment/` and `src/ScarcityAndSteel.Core/Economy/` (tests in
`tests/ScarcityAndSteel.Tests/Recruitment/` and `/Economy/`). Vanilla formulas below were read from the v1.5.7 IL.

## Features and settings

| Feature (id) | What it does | Settings (default) |
|---|---|---|
| Slow refill (`recruit.slow_refill`) | Scales only the daily *fill* roll of an empty volunteer slot so the mean expected refill time over a notable's slots equals the setting: one in-game year (84 days) per slot by default (Imp #4). Vanilla: `p(i) = 0.75 * num^(i+1)` with `num` 0.7 (large realm) to 0.9 (one-town realm), i.e. about 5.6 days (large realm) or 2 days (tiny realm) on average. The factor is computed per realm with vanilla's own realm score, so every realm gets the setting; with more slots each group of slots has its vanilla slot's chance, so the average is the same. Upgrade rolls, the Cantons policy, the Cavalry Tactics perk and the campaign recruitment-rate option still apply relatively. Vanilla while a new campaign is created (initial volunteers). | `recruit.slow_refill.enabled` (true), `recruit.slow_refill.days_per_slot` (84; renamed from `days_per_recruit`, 63) |
| More recruit slots (`recruit.slots`) | Playtest Imp #4: each notable in towns and villages offers `mult` × vanilla's 6 recruit slots (30 by default). Each vanilla slot becomes a group of `mult` slots (slots 0–4 are vanilla slot 0, 5–9 slot 1, …): every slot of a group refills with that slot's daily chance (then slow refill applies per slot), and relation, perks and faction open whole groups exactly where vanilla opens that slot (the screen's relation hint names the same relation as vanilla's for that slot). The daily ordering by level runs over all slots. AI lords and garrisons reach the same groups; AI parties take up to `mult` recruits per notable each time they recruit (vanilla: one), and their settlement scoring counts the first 4 × `mult` slots (2 × `mult` in another realm) instead of 4 (2). The recruitment screen shows each notable's slots in a grid of 10 columns (three rows for 30) with smaller portraits; cart, prices, *Recruit all* and the rights rules are unchanged. Lowering `mult` or switching the feature off keeps the troops in the higher slots (hidden, not refilled, not recruited) until it is raised again. If the game's recruiting loops can't be patched (another game version or mod), everything stays at 6 slots. | `recruit.slots.enabled` (true), `recruit.slots.mult` (5, 1 to 10) |
| No spawning (`recruit.no_spawn`) | After the campaign has started: lord parties (AI, minor-faction and rebel clans; respawned or new) start with only their lord instead of their clan's template troops; garrisons get no free daily troops (rebel +2/day, issue effects; capped at 0, losses stay); the 50 + 25 troops vanilla adds to a garrison taken by rebels are removed; minor-faction parties no longer hire "from the map"; a completed smithing order no longer gives the noble a troop; kingdoms give new vassals no troops (equipment stays). Unchanged: starting armies, bandits, looters, deserters, caravans, villagers, militia, patrol parties, quest parties, prisoner recruitment, garrison auto-recruitment from notables (paid), lords taking troops from their own garrisons (vanilla already does this, keeping 75 / 125 men in castles / towns). | `recruit.no_spawn.enabled` (true) |
| Tavern mercenaries (`recruit.mercenaries`) | **Supply:** vanilla always has one tavern group per town and rolls a fresh one when the group is gone and every second day. A fresh group appears only with the chance setting (else the town has none until the next roll, the next day), and fresh groups and their daily growth are multiplied by the size setting (randomised rounding). Both default to vanilla (playtest Imp #3: "more common"); at the vanilla values the patch draws no random numbers. `TavernMercenaryTroopsModel.RegularMercenariesSpawnChance` only chooses between the regular-mercenary and caravan-guard lines, so it is left alone. **Price:** hiring a tavern troop costs `price_mult` × the price (PartyWageModel decorator, tooltip line "Tavern mercenary price (Scarcity & Steel)"), for the player (tavern menu and mercenary conversation), AI lords and caravans (`CheckRecruiting`) and Coop's server-side hire alike. Tavern troops = every culture's `BasicMercenaryTroops` and `CaravanGuard` upgrade trees (what `UpdateCurrentMercenaryTroopAndCount` picks from). Not applied inside upgrade costs, ransom values, garrison auto-recruitment, AI volunteer recruiting, or to a troop a notable where the human buyer stands offers. | `recruit.mercenaries.enabled` (true), `.appear_chance` (1 = vanilla; was `.chance_mult` 0.25), `.size_mult` (1 = vanilla, up to 3; was `.count_mult` 0.5), `.price_mult` (3, new) |
| Recruiting rights (`recruit.rights`) | The settlement's own lord (owner clan leader) decides, never the faction leader unless that is the owner. Order: own clan → always; player below clan tier → refused; no owner → free; at war → refused; other human player's fief → their in-game answer (granted → free, refused → refused), with no answer the partner policy (unless relation based); relation ≥ 10 → free; ≥ −10 → paid (fee = 100% of the recruit price, added to the price, passed to the lord, also for co-op player purchases); else refused. Player: the town/village *Recruit troops* option is shown disabled with the reason in plain words: "Lord/Lady X has not granted you the rights to recruit from this fief/village." followed by the reason ("Scarcity & Steel: you are at war with his realm." / "...your relation with him is −15; he sells recruiting rights from −10 and grants them free from 10." / "...she refused your request for recruiting rights." / the partner policy), or "Scarcity & Steel: your clan needs tier 2 to recruit in towns and villages; it is tier 0 now (renown raises the clan tier)."; the notables' slots are locked, and a rights-locked slot's hint gives the same reason (instead of vanilla's relation text). AI: no slot without rights, fees in the price, and settlements without rights score no volunteers when AI parties choose where to go. | `recruit.rights.enabled` (true), `.player_min_tier` (2), `.free_relation` (10), `.paid_relation` (−10), `.fee_percent` (100), `.partner_policy` (Relation based / Always grant / Never grant; the fallback until the owner answers), `.partner_requests` (true, new), `.ai_respects` (true) |
| In-game partner rights (`recruit.rights.partner`, co-op) | The other human player grants or refuses rights in-game. Requester: town/village menu option *Ask {LORD} for recruiting rights* sends a direct chat message to the lord's player (natural text plus a short tag such as `[sns:ask:town_V1:lord_1:Created_17]`, hidden in the chat box). Owner: a pop-up offers *Grant rights at {fief}* / *Grant rights at all my fiefs* / *Refuse rights at {fief}*; closing it (*Later*) changes nothing. Later changes: owner's fief menu option *Recruiting rights for other players* (grant / refuse here or at all fiefs, withdraw one or all answers) or typing `!grant`, `!refuse` or `!withdraw` with an optional fief name (unique prefix is enough) or `all` in a direct chat with that player. A fief answer beats the all-fiefs answer; a new all-fiefs answer replaces the earlier fief answers to that player. Withdrawing one fief removes only that fief's own answer, so an all-fiefs answer (`!grant all` / `!refuse all`) still applies there; the withdraw message says which answer now applies. Nobody waits: until an answer is confirmed, `partner_policy` applies, and the requester's menu tooltip says what applies now. | `recruit.rights.partner_requests` (true) |
| Ransom (`captivity.ransom`) | Lords' ransom value ×5 (`RansomValueCalculationModel`): ransom barters, selling lords, AI "let them go" scoring, prison-break prices. Human players' own characters, companions and regular troops unchanged. | `captivity.ransom.enabled` (true), `.mult` (5) |
| Escape (`captivity.escape`) | Vanilla rolls a captured hero's escape once a day (base 4%, party size and perk modifiers). For captured lords the roll now happens only with probability 1/mult: daily chance p/mult, expected captivity ×mult (×3 in a party, ×10 in a town or castle dungeon). Human players' own captivity and the over-capacity escape of excess prisoners stay vanilla. | `captivity.escape.enabled` (true), `.party_mult` (3), `.dungeon_mult` (10) |
| Party size (`party.size`) | Replaces vanilla's clan-tier bonus (25/tier for the clan leader, 15/tier for members). Leader base size (20 + tier bonus) follows a geometric curve 20, 47, 109, 255, 596, 1391, **3250** at tiers 0–6 (exactly the setting at `ClanTierModel.MaxClanTier`); other clan members get the member share of the leader's bonus. Steward skill, perks and the faction-leader bonus stay additive on top. Players and AI; garrisons, caravans, villagers, prisoners, battle size and reinforcements unchanged. Vanilla during new-campaign creation so starting armies keep vanilla size. | `party.size.enabled` (true), `.top_tier_limit` (3250), `.member_share` (0.6, new) |
| Wages (`economy.wages`) | Party wage total ×0.2, players and AI, garrisons included (exact scaling of the `GetTotalWage` ExplainedNumber; a tooltip line shows it). Per-troop wage displays stay vanilla. | `economy.wages.enabled` (true), `.mult` (0.2) |
| Upgrade cost (`economy.upgrade`) | Troop upgrade gold cost ×7, players and AI (exact scaling of `GetGoldCostForUpgrade`). | `economy.upgrade.enabled` (true), `.mult` (7) |
| Workshop revenue (`economy.workshop`) | Vanilla pays the clan leader `max(0, capital − initial capital) / RevenueSmoothenFraction` per workshop per day and withdraws the same from the workshop. The withdrawal stays vanilla; the clan's daily income gets a "Workshop revenue bonus" line of (mult − 1) × that payout, so the owner receives ×15. | `economy.workshop.enabled` (true), `.mult` (15) |

"Defeat is crippling" is the combined effect: a defeated lord's new party starts empty (no-spawn), refills only
from slow volunteer pools he has rights to, mercenaries at three times the vanilla price and his own garrisons, pays ×7 to upgrade, and lords
sit in captivity ×3 / ×10 longer and cost ×5 to ransom.

## Where each part runs

| Part | Runs |
|---|---|
| Model decorators: VolunteerModel ×3 (slots, refill, rights), PartySizeLimitModel ×2, SettlementGarrisonModel, VassalRewardsModel, PartyWageModel ×3 (wages, rights fee, mercenary price), PartyTroopUpgradeModel, RansomValueCalculationModel, SettlementAccessModel, ClanFinanceModel | Every machine; deterministic (settings + synchronised state, no randomness). |
| Mercenary count postfix, escape prefix, rebellion postfix, map-recruit and smithing-troop prefixes, rights fee to the lord (troop-recruited event) | Authority only (the vanilla code they patch runs only on the server in co-op). They use MBRandom only where vanilla does, on the authority. |
| AI visit scoring postfix, recruiting context around `RecruitVolunteersFromNotable`, "no fee" scopes around upgrade cost / ransom / garrison auto-recruitment | Wherever vanilla runs them (server in co-op); no state changes of their own. |
| Rights-locked slot hint (`RecruitVolunteerTroopVM.ExecuteBeginHint` postfix) | The machine showing the recruitment screen; UI only. |
| More recruit slots: enlarging `Hero.VolunteerTypes` (game initialised, settings changed, `Hero()` constructor postfix, postfix on Coop's `HeroRegistry.OnClientCreated` by reflection) | Every machine, each on its own copy; arrays never shrink. |
| More recruit slots: transpilers on `UpdateVolunteersOfNotablesInSettlement` (2 constants 6) and `RecruitVolunteersFromNotable` (3), with a prefix that enlarges the settlement's notables first; extra AI passes in a last-priority finalizer | Authority (the methods only run there in co-op). The transpilers only change the loop bounds; Coop's own transpiler and snapshot on these methods are untouched. |
| More recruit slots: AI visit window (high-priority postfix, before the rights postfix) | Wherever vanilla runs it (server in co-op); read only. |
| More recruit slots: player list (`HeroHelper.GetVolunteerTroopsOfHeroForRecruitment` postfix) and screen (`GauntletMenuRecruitVolunteersView.OnInitialize` transpiler loading `SnsRecruitmentPopup`) | The machine showing the recruitment screen; UI only. |
| Single-player player fee to the lord (`RecruitmentVM.OnDone`) | Single-player only (Coop replaces OnDone with a server request). |
| Co-op player fee to the lord: prefix/postfix on Coop's `TroopRosterInterface.HandleOnRecruitmentDone` (reflection) | Server only. The prefix replays Coop's checks read-only before the purchase (party, seller, troop and slot, each slot once; ids through Coop's object manager) and adds up `FeeFor` per settlement; the postfix pays each lord (`PayOwner`) only if the buyer's gold dropped. |
| Partner rights, requester client: *Ask {LORD}* menu option, sends a tagged direct chat message (Coop's `ChatService` network, by reflection) | Co-op client of the player who asks. Changes nothing itself. |
| Partner rights, server: prefix on Coop's `ServerChatHandler.RouteMessage` | Coop server. Checks every tagged message (sender plays the hero who may send it, recipient plays the other hero, the fief exists and the owner still holds it, or holds at least one fief for "all"; a client-made confirmation stamp is forged); records answers in the server's table and stamps the message (`:d{day}`) before Coop routes it to both players; drops anything else and tells the sender why in a system chat line (only logged if Coop's `SendSystemMessage` is missing). Tagged messages outside direct chat are dropped too. Messages without a tag pass untouched. Skill pool requests (`[sns:skill:...]`, see [skills-ui.md](skills-ui.md)) are handled by the same prefix first and never reach this check. |
| Partner rights, both clients: prefix on Coop's `ChatService.Receive` | Co-op clients. Hides the tag, records stamped answers in the local table (same entry as the server), queues stamped requests for the owner's pop-up. Unstamped tags never count. |
| Partner rights, owner client: pop-up, fief menu option, typed `!grant` / `!refuse` / `!withdraw` (prefix on Coop's `ChatVM.ActionSend`) | Co-op client of the fief's lord. Sends the answer as a tagged direct message; it counts when the stamped copy comes back. |
| Partner rights in the rules (`RightsService.Decide`) | Every machine, from its copy of the answers table; the server's copy decides the price Coop charges. |
| Who is a human player | Single-player: the main hero. Co-op: Coop's player registry (`HeroExtensions.IsPlayerHero`, by reflection). |

## How state reaches both players

* Volunteer slots, garrison and party rosters, gold: changed on the server by vanilla code (or vanilla APIs:
  `TroopRoster.AddToCounts`, `GiveGoldAction`), which Coop replicates.
* Extra recruit slots: Coop v0.1.8 sends a notable's whole slot array (every change becomes a snapshot of all its
  slots) and a client applies it up to its own array's length; its server purchase checks the slot index against the
  array and the troop in it, nothing assumes 6. So every machine enlarges its own arrays to the same size (the
  campaign's settings, the host's in co-op): on load and when a new game is ready, for heroes the game constructs,
  and for heroes Coop creates on a client (`HeroRegistry.OnClientCreated` gives them 6 slots). Settings can't change
  during a co-op session (the host's apply), so the sizes stay equal.
* Mercenary stock: Coop diffs each town's stock around `DailyTickTown` / `CheckRecruiting` on the server and sends
  changes, plus a snapshot on join; our postfix runs inside those calls.
* Prices, limits, wages, ransom values, menu state and tooltips: computed by the decorators on each machine from the
  same synchronised state and the campaign's settings (stored in the save, the server's copy in co-op).
* Partner-rights answers: Coop's own direct chat (no custom network messages). The server records an answer when it
  confirms the message and Coop delivers the confirmed copy to both players, whose machines record the same entry;
  a player who joins later gets the server's table with the save. The table is the only custom save data.
* Co-op rights fees: the lord's gold is changed on the server with `GiveGoldAction`, which Coop replicates.

## Save safety

One string is saved: the partner-rights answers table, key `sns_partner_rights_v1` in a campaign behaviour
(`v1;owner|requester|settlement|G or R|day;...`, hero and settlement StringIds, `*` for all fiefs). Single-player
saves hold an empty table. Without the mod the string is simply ignored, so the save stays loadable; an unknown
format or unreadable entries are skipped with a log warning (the partner policy decides there). Nothing else is
saved (no saveable types); values already applied (smaller mercenary stock, emptier garrisons and parties, paid
fees) simply stay as they are. Turning a toggle off takes effect immediately (`partner_requests` off ignores the
recorded answers without deleting them).

More recruit slots changes no save format: the game saves `Hero.VolunteerTypes` itself, now with 30 entries. A save
loads without the mod; checked against the v1.5.7 code, every game use of the array stays within the first 6 slots
or within the array's length (daily refill and ordering, AI recruiting, the player's list, AI scoring, garrison
auto-recruitment, the purchase, the Naval DLC's fix-up, the story-mode tutorial), so slots 6–29 are simply ignored
and kept. Their recruits come back if the mod returns.

## Co-op risks and limits

* **In-game partner rights depend on Coop's chat internals (written against v0.1.8):** `ServerChatHandler.RouteMessage`
  (+ its `playerManager`, `SendSystemMessage`), `ChatService.Receive` / `Initialize` (+ `network`,
  `controllerIdProvider`), `ChatVM.ActionSend` / `WrittenText` / `selectedChannel`, the `NetworkSendChatMessage` /
  `NetworkChatMessage` structs and `PlayerManager.TryGetControlledObjectInfo`, all found by reflection. A missing
  member is logged once and that part stays off; the partner policy then decides, as before. A hook that throws is
  logged once and Coop's chat carries on. If the host lacks the server hook, a client's tagged message comes back
  unconfirmed: nothing is recorded anywhere and the sender is told once. If only typed commands are missing, the
  pop-up and the fief menu still work. All machines should run the same mod and Coop versions; a client whose own
  hooks are missing doesn't see answers and keeps the policy view in its menus.
* Answers are recorded only when Coop can deliver them (both players connected); otherwise Coop's "That player is
  not currently connected." note appears and the policy keeps deciding. A request arriving while the owner is in a
  battle, scene or conversation waits for the map; requests don't survive a restart of the owner's game (ask again).
  Muting a player in Coop's chat hides their chat lines but not their requests (note and pop-up still appear; the
  requester's one-minute cooldown per fief limits repeats).
* Stale window: an answer applies from the moment its confirmed copy is processed on each machine; a purchase
  already on its way to the server is priced with the server's table at that moment.
* Answers belong to the owner hero: when a fief changes hands, the new lord's answers (or the policy) apply.
  Refusals are enforced like every rights refusal, in the client UI (see the client-UI bullet below).
* Detection of "the other player" depends on Coop's player registry being readable by reflection on both machines;
  if not, the relation rule applies (logged once).
* **Fee to the lord for co-op player purchases** depends on Coop's `TroopRosterInterface.HandleOnRecruitmentDone`
  (v0.1.8; ids resolved through its `objectManager`, else by StringId with or without a `MobileParty_` / `Hero_` /
  `CharacterObject_` prefix). If it isn't found (logged once) the fee is still charged but stays a gold sink. Fees
  are passed on only for slots Coop's own checks accept and only if the buyer's gold dropped (a purchase refused for
  lack of gold pays nobody).
* Player recruiting is blocked in the client UI (menu option and locked slots). Coop's server validates slots and
  gold but not relation-based slot limits, so a modified client could bypass it (same as vanilla relation limits).
* The rights fee is recognised for a player only while standing in the settlement whose notable offers that troop
  type; a mercenary of exactly the same troop type as a local volunteer would also be charged the fee (vanilla
  troop lines don't overlap).
* Very large party limits would make AI parties look under-strength (`PartySizeRatio`), which blocks army creation.
  Handled by the lead after the merge (DECISIONS F5, `party.size.ai_vanilla_judgement`): AI lords judge their
  strength, and their garrison take, against the vanilla limit, while the large limit stays their hard cap.
  `GetAssumedPartySizeForLordParty` is only read by the player's "create clan party" screen in v1.5.7, so it feeds no
  AI strength estimate.
* Rebel and minor-faction clans spawned after the start begin with only their lords and recruit like everyone
  else; expect rebellions and minor factions to fade faster.
* **More recruit slots in co-op** relies on every machine having arrays of the same size, because Coop applies a
  slot snapshot only up to the receiving array's length. Covered: loads, new games, heroes the game constructs, and
  heroes Coop creates on a client through `HeroRegistry.OnClientCreated` (v0.1.8, by reflection; if it isn't found
  the checker shows "Coop part not found" and such a notable's extra slots reach a client after the next load, or
  once the client has opened their recruitment screen, which enlarges the array, and the notable's slots next
  change on the server). All machines must run the same mod version and settings
  (the host's settings apply, as for everything else).
* More recruit slots patches two game loops by their constant 6 (2 in `UpdateVolunteersOfNotablesInSettlement`, 3 in
  `RecruitVolunteersFromNotable`) and the screen's movie name. A game version with different code fails these patch
  classes at load (check-patches reports it); another mod's transpiler that changes the same constants turns the
  feature off (logged). Either way notables keep 6 slots. Another mod's VolunteerModel that runs outside ours sees
  scaled slot indices; one inside ours sees vanilla ones.
* AI parties may take up to `mult` recruits per notable per recruiting call (extra passes of the game's own method,
  each with every mod's patches on it); each pass checks the game's own gate (party not full, wage limit) and stops
  as soon as a pass recruits nothing.
* Chaining: the culture package's VolunteerModel decorator (troop type) and AI-recruitment patches chain with ours.
  If another decorator of `FindAppropriateInitialRosterForMobileParty` builds rosters itself instead of calling its
  base model, it must respect `recruit.no_spawn` after the campaign has started.

## Playtest checklist

| Do | Expect |
|---|---|
| New sandbox campaign, look at AI lord parties and town garrisons on day 1. | Vanilla-sized starting armies and garrisons; notables offer recruits as in vanilla, but in each of their 30 slots (about five times as many). |
| Bug #1: new character without a kingdom (clan tier 0–1), open a village or town, hover *Recruit troops*. | Option visible but disabled: "Scarcity & Steel: your clan needs tier 2 to recruit in towns and villages; it is tier 0 now (renown raises the clan tier)." The screen does not open, so "You have 0. You need 0." never appears. |
| Tier 2+, relation < −10 with the town's lord (or at war). | Option disabled: "Lord X has not granted you the rights to recruit from this fief." plus the reason (relation and thresholds, or war); "Lady" for a female owner, "village" in villages. |
| Relation between −10 and 9. | Recruit prices doubled; tooltip shows "Recruiting rights fee"; after buying (single-player) the lord's gold rises by the fees. |
| Relation ≥ 10, or own fief. | Vanilla prices. |
| Recruit a notable empty and wait 30 days, then until a year (84 days) has passed (`sns.status` shows the setting). | Slots refill one by one: about a third of the 30 after 30 days, about two thirds after a year (84 days per slot on average; the first five fill fastest, in 4 to 9 weeks, the last five slowest, in 1 to 2 years, depending on the realm's size). |
| Imp #4: open *Recruit troops* in a town and a village (new campaign, or an old save with the mod updated). | Each notable shows a grid of 30 slots (10 per row, three rows) under his portrait and name; the list scrolls; empty, locked and in-cart slots look as in vanilla, only smaller; prices under each portrait; clicking a recruit moves it to the cart, *Done* takes exactly the clicked ones. An old save starts with its old recruits in the first slots; the rest fill over time. |
| Imp #4: low relation with a notable (e.g. 0), then raise it past 5, 10 and 20. Hover a locked slot. | Slots open in groups of five where vanilla opens single slots (where vanilla opens its first two slots, the first ten are open); the hint on a locked slot names the relation vanilla's hint names for the vanilla slot of its group; rights refusals still show the Scarcity & Steel reason. |
| Imp #4: set `recruit.slots.mult` to 2 (main-menu settings, new campaign) and to 1. | 12 slots in two grid rows; with 1 (or `recruit.slots.enabled` off) the vanilla screen and 6 slots. |
| Imp #4: watch AI lords recruit in a town with full notables (`sns.status`, or follow a lord). | Lords and garrisons recruit as before but can take several recruits per notable in one visit; parties don't exceed their limit or wage budget; full towns attract recruiting lords. |
| Imp #4, co-op: host and client open *Recruit troops* in the same village; one buys from slots 10–20. | Both see the same 30 slots; the bought slots empty on both screens; the price charged matches. Client log: no "was not found" for Coop's hero registry. |
| Visit several taverns over a few days; hire some mercenaries; compare with `recruit.mercenaries.enabled` off. | Every town has a group as in vanilla, of vanilla size; the hire price is three times vanilla (menu text, conversation and gold taken agree); AI lords hire fewer of them. Co-op client: the same price as the host, and the gold taken matches it. |
| Defeat an AI lord, follow him after release / escape. | His new party starts with only him and grows slowly. |
| Watch a town after a rebellion succeeds. | Rebel garrison has only the converted militia and no new basic troops. |
| Party screen tooltip of party size at different clan tiers. | Clan tier line ≈ 27 / 89 / 235 / 576 / 1371 / 3230 for a clan leader at tiers 1–6. |
| Clan finance with a workshop. | Daily income shows "Workshop revenue bonus" = 14 × the workshop's payout. |
| Daily wages tooltip; upgrade a troop. | Wages show a "Scarcity & Steel wage rate" line (×0.2); upgrade costs ×7. |
| Capture a lord; offer ransom / check prisoner value. | Lord ransom ×5; companions and soldiers unchanged. Captured lords escape much later. |
| Co-op: player B tries to recruit in player A's fief before A answers. | Behaviour follows `recruit.rights.partner_policy`; price shown = price charged; B's menu has *Ask {A} for recruiting rights* with a tooltip saying what applies now. |
| Co-op: B chooses *Ask {A} for recruiting rights*. | B: green "Request sent to A…", the option is disabled for a minute; both chat boxes show the direct line "May I have recruiting rights at X?" without the tag. A: a yellow note, then (on the map) the pop-up *Grant rights at X / Grant rights at all my fiefs / Refuse rights at X*. |
| A picks *Grant rights at X*. | Both get a green note; B's *Recruit troops* option at X is enabled at once (menu refreshes), vanilla price, the *Ask* option disappears. |
| A picks *Refuse rights at X* (or `!refuse X` in a direct chat with B). | B: red note; *Recruit troops* at X disabled with "Lord/Lady A has not granted you the rights to recruit from this fief/village."; B can ask again. |
| A picks *Grant rights at all my fiefs*, then refuses one village in the fief menu. | Free at every fief of A except that village (refused). |
| A closes the pop-up with *Later*. | Nothing changes; the policy keeps deciding; A can still answer from the fief menu or by typing. |
| In a direct chat with B, A types `!grant all`, `!refuse X`, `!withdraw X`, `!withdraw all`, `!grant` (standing in own fief), `!grant` plus a start of name two of A's fiefs share; then `!grant` in the global chat. | Granted at all fiefs / refused at X only / X's own answer withdrawn, so the all-fiefs grant applies at X again and the withdraw message says so / no answers left, the policy decides everywhere / granted at the current fief / "Several of your fiefs match…" / "Type !grant in a direct chat…". The typed command never appears in the chat; a sent answer shows as a readable line ("I grant you recruiting rights at all my fiefs."). |
| Save on the host, reload; or B leaves and rejoins. | Answers kept (from the save); B's menus show them. |
| Co-op: B (relation between −10 and 9 with an AI lord, or with A under `Relation based`) buys paid recruits in that lord's town. | B pays the doubled price once; the lord's gold rises by the fee (A sees it in their own gold when A is the lord). A purchase refused for lack of gold pays nobody. |
| Co-op host log (`ScarcityAndSteel_server.log`). | No "was not found" warnings for Coop's chat, player registry or recruitment purchase; each confirmed answer is logged. |

## Decisions

| Decision | Reason |
|---|---|
| Refill factor = vanilla mean expected days over the 6 slots (per realm) ÷ setting. | Makes the average equal the setting in every realm, as the spec asks; keeps vanilla's slot ordering. |
| Scale only the fill roll; leave upgrade rolls vanilla. | The spec is about replenishment; upgrade rolls share the same probability in vanilla. |
| All no-spawn and size changes start at `Campaign.GameStarted`. | False only during new-campaign creation; keeps starting armies, initial volunteers and the initial party top-up vanilla. |
| Patrol parties left vanilla. | They are a settlement-defence feature bought with a building, closer to militia than to lord armies. |
| No cap on troops lords take from garrisons. | Vanilla already keeps a garrison minimum; capping would make rebuilding even harder. |
| Mercenary supply via the count (fresh-group chance + size), not `RegularMercenariesSpawnChance`; defaults back to vanilla. | That model value only selects the troop line, not whether a group exists. The playtest asked for more common mercenaries at a higher price. |
| Mercenary price via a PartyWageModel decorator keyed on the tavern troop lines (not on the calling code). | Every vanilla tavern hire and Coop's client and server hire price through `GetTroopRecruitmentCost`, so one decorator gives the same price on every machine with no patches of Coop. The recruiting-context and "no fee" scopes keep it out of volunteer purchases and yardstick uses. |
| Keys whose default changed were renamed (`chance_mult` → `appear_chance`, `count_mult` → `size_mult`, `slow_refill.days_per_recruit` → `slow_refill.days_per_slot`). | Saves and `settings.ini` store every key with its value, so a changed default under the old key would never reach an existing campaign or ini file. The old lines are ignored with a log warning. |
| More slots = groups of each vanilla slot (slot i takes vanilla slot i / mult's chance and access), not a new formula. | Keeps vanilla's shape (early slots fill first, relation opens slots step by step) and every other rule (perks, policies, refill setting, rights) exactly as it was; "everything else stays the same". |
| The slots key is `recruit.slots.mult` (the brief said `recruit.slots_mult`), with `recruit.slots.enabled` as its toggle. | Every key follows `<area>.<feature>.<name>` and every feature has a toggle. |
| Enlarge `Hero.VolunteerTypes` itself on every machine instead of a parallel store or per-slot stacks. | Vanilla and Coop already save, sync and buy by slot index over the whole array (Coop v0.1.8 snapshots whole arrays and checks only the index against the length), so 30-entry arrays need no network or save code of our own. |
| Patch the loops' constants 6 (transpilers checked against the v1.5.7 IL in `Prepare`), not reimplement the methods. | Vanilla, Coop (its own transpiler and postfix on the same methods) and the other packages' patches keep running unchanged; a different game version fails loudly at load and leaves 6 slots. |
| The screen's relation hint and AI recruiting read the scaled maximum exclusively, the screen's lock inclusively. | That is how vanilla reads each of them (`index < max` vs `index <= max`); scaling each the vanilla way opens the same whole group in every place. |
| AI parties take up to `mult` recruits per notable per recruiting call (extra passes after every patch's finalizer). | The game lets a lord recruit when he arrives and hourly while he stays, at most one recruit per notable each time: a sixth of a vanilla pool. `mult` passes keep that share of the larger pool, so lords passing through still rebuild, while the slow refill keeps the total supply down. Each pass is the game's own method with every mod's patches (rights, army templates, Coop), so nothing else changes. |
| The game's model is asked about the vanilla slot while that slot briefly holds the asking slot's troop. | Vanilla's production chance also checks the troop in the slot (Cavalry Tactics for mounted volunteers); this keeps that check about the right troop. The array is restored before returning, outside Coop's synced methods. |
| Recruits in slots above the current setting are kept, not deleted. | Lowering the setting or turning it off and on again loses nothing; vanilla ignores them like a save without the mod. |
| Recruitment screen: own prefab copy with a 10-column grid and two-thirds-size portraits. | 30 portraits at vanilla size would need five rows per notable; ten columns of 80 px fit the width vanilla's six used, so a town's notables stay within about two screens of scrolling. |
| Bug #1: the rights access model returns `false` when it disables *Recruit troops*. | `MenuHelper.SetOptionProperties` ignores the disable flag and text when the model returns `true`; the option stayed enabled and the screen showed vanilla's relation hint with the default "You need 0" for slots the rights lock. |
| Ownership beats the clan-tier gate. | The user settled that the owner's clan always has rights at its own settlements. |
| Partner policy only between human players; AI lords asking a player use the relation rule. | The spec's partner rule is about the other human player. |
| Fee charged through the recruit price; AI fees passed on via the troop-recruited event, single-player via the recruit screen, co-op player purchases around Coop's server-side purchase. | Shows the real price everywhere and lets Coop's server charge it without new messages. |
| Co-op fee pass-through replays Coop's checks before the purchase and pays only if the buyer's gold dropped. | Slots are emptied by the purchase, so the sellers and fees must be read before it; the gold drop is the only sign that Coop committed. |
| Partner answers travel over Coop's direct chat with a short machine tag after readable text. | Coop has no generic client→server channel for mods; chat is server-routed, reaches exactly the two players and stays readable for them. |
| The server validates, records and stamps; clients record only stamped answers. | One authority; a modified client can't forge an answer, and without the server hook nothing is recorded anywhere (all machines keep the policy, no divergence). |
| A fief answer beats the all-fiefs answer; a new all-fiefs answer replaces earlier fief answers to that player; withdrawing one fief removes only that fief's own answer. | "Latest answer wins" without the owner having to clean up old answers; withdrawing an exception keeps the general answer. |
| The owner's answer beats relation and policy, but not own clan, clan tier or war. | The answer replaces the partner policy, nothing else; keeps the rule order. |
| The pop-up offers grant here / grant all / refuse here; refuse-all and withdraw only in the fief menu and typed commands. | Matches the requested three choices; less risk of a misclick refusing everything. |
| Answers are recorded only when Coop delivers the message (recipient connected). | The two players' tables never disagree; the policy covers the offline case. |
| Requests wait for the map before the pop-up opens; closing it changes nothing. | Never interrupts a battle or conversation and never leaves the requester waiting (the policy applies meanwhile). |
| No fee inside upgrade costs, ransom values and garrison auto-recruitment. | Vanilla uses recruit prices as a yardstick there; a fee would distort them. |
| Ransom and escape changes for lords only; players' own captivity vanilla. | The spec names lords; a player stuck ×10 longer would stall a two-player campaign. |
| Party size curve geometric from 20 to the setting; perks/steward additive; members 0.6 share. | Grows at every tier, exact at the top, close to vanilla early, vanilla member ratio. |
| Wages scale the total, not per-troop wages. | ×0.2 of small integer wages would round most troops to 0. |
| Scaling via `Add(base × (mult − 1))`, not `AddFactor`. | ExplainedNumber factors add up; a −80% factor plus perks could reach 0. |
| Workshop bonus paid on top of an unchanged withdrawal. | Withdrawing ×15 from the workshop would bankrupt it. |
