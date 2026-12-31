# Recruitment, captivity and economy (work package A)

Spec sections 1 (recruitment scarcity), 2 (ransom, escape) and 8 (party size, wages, upgrades, workshops). 1.5.0 adds
a larger companion limit for the players' clans and every sandbox start unlocked (DECISIONS RE41, RE42). 1.6.0 makes
tavern mercenaries five times rarer (RE43). 1.7.6 lets a player keep the recruits of their fiefs to their own clan, with a
switch in the Clan screen's Fiefs section (RE45). Since 1.9.0 the same rules hold in Middle-earth, in its castles too (ME6,
[middle-earth.md](middle-earth.md)); since 1.10.0 Middle-earth has a simpler rule for recruiting rights and lists of whom a
player allows (ME18). 1.10.0 also makes forced recruits come back over a year, in both worlds (RE46, CO45).
Code: `src/ScarcityAndSteel/Features/Recruitment/`, `src/ScarcityAndSteel/Features/Economy/`,
`src/ScarcityAndSteel/Features/Starts/`; pure maths in `src/ScarcityAndSteel.Core/Recruitment/` and
`src/ScarcityAndSteel.Core/Economy/` (tests in `tests/ScarcityAndSteel.Tests/Recruitment/` and `/Economy/`). Vanilla
formulas below were read from the v1.5.7 IL.

## Features and settings

| Feature (id) | What it does | Settings (default) |
|---|---|---|
| Slow refill (`recruit.slow_refill`) | Refill window (playtest 1.1 and Imp: "minimum 1 year up to 1/2 years"): every empty volunteer slot of a town or village notable (the active slots, 6 × `recruit.slots.mult`) refills no sooner than `min_days` (84, one in-game year) and no later than `max_days` (126) after it was emptied, on a uniformly random whole day of that window (counted from the settlement's first daily update that finds the slot empty, so up to a day later than the purchase). Vanilla instead rolls `p(i) = 0.75 * num^(i+1)` per empty slot per day (about 2 to 6 days on average). How: each notable has a list of due days on the authority; before the game's daily volunteer update a prefix gives every newly empty slot a due day (today + a random day of the window) and drops the earliest due days when fewer slots are empty, then the volunteer model lets exactly the slots that are due fill that day (chance 1) and no other empty slot (chance 0). The game's own fill code still writes the slots (lowest empty slot first), so its recruit type, ordering and Coop's sync stay. Filled slots keep the game's chance (upgrade rolls). The game's own modifiers of an empty slot's chance scale the window by the same factor (the campaign's recruitment-rate option, −90%: about 840 to 1260 days; vanilla's Cantons bonus reads the notable's own clan, which notables normally don't have). Slots already empty in an existing save or a new campaign start a full window at the first daily update; the initial volunteers of a new campaign stay vanilla. Single-player: hovering an empty slot says roughly when its recruit arrives ("…in about 37 days"). Fallback if the daily update can't be patched: the old scaled daily roll, averaging the window's middle (logged). | `recruit.slow_refill.enabled` (true), `.min_days` (84, 1 to 1000, new), `.max_days` (126, 1 to 1000, new; below `min_days` counts as `min_days`); `.days_per_slot` (84) removed |
| More recruit slots (`recruit.slots`) | Playtest Imp #4: each notable in towns and villages offers `mult` × vanilla's 6 recruit slots (30 by default). Each vanilla slot becomes a group of `mult` slots (slots 0–4 are vanilla slot 0, 5–9 slot 1, …): every slot of a group refills with that slot's daily chance (with slow refill on, every empty slot instead refills on its own day of the refill window), and relation, perks and faction open whole groups exactly where vanilla opens that slot (the screen's relation hint names the same relation as vanilla's for that slot). The daily ordering by level runs over all slots. AI lords and garrisons reach the same groups; AI parties take up to `mult` recruits per notable each time they recruit (vanilla: one), and their settlement scoring counts the first 4 × `mult` slots (2 × `mult` in another realm) instead of 4 (2). The recruitment screen shows each notable's slots in a grid of 10 columns (three rows for 30) with smaller portraits; cart, prices, *Recruit all* and the rights rules are unchanged. Lowering `mult` or switching the feature off keeps the troops in the higher slots (hidden, not refilled, not recruited) until it is raised again. If the game's recruiting loops can't be patched (another game version or mod), everything stays at 6 slots. | `recruit.slots.enabled` (true), `recruit.slots.mult` (5, 1 to 10) |
| No spawning (`recruit.no_spawn`) | After the campaign has started: lord parties (AI, minor-faction and rebel clans; respawned or new) start with only their lord instead of their clan's template troops; garrisons get no free daily troops (rebel +2/day, issue effects; capped at 0, losses stay); the 50 + 25 troops vanilla adds to a garrison taken by rebels are removed; minor-faction parties no longer hire "from the map"; a completed smithing order no longer gives the noble a troop; kingdoms give new vassals no troops (equipment stays). Unchanged: starting armies, bandits, looters, deserters, caravans, villagers, militia, patrol parties, quest parties, prisoner recruitment, garrison auto-recruitment from notables (paid), lords taking troops from their own garrisons (vanilla already does this, keeping 75 / 125 men in castles / towns). | `recruit.no_spawn.enabled` (true) |
| Tavern mercenaries (`recruit.mercenaries`) | **Supply:** vanilla always has one tavern group per town and rolls a fresh one when the group is gone and every second day. Since 1.6.0 (RE43) a tavern has a group on only 1 in `rarity` days on average (5: one day in five): a roll finds a fresh group only with the chance c for which c(3 - c)/2 = 1/rarity (rarity 5: c = 0.14; a group rolled on an even day lasts one or two days), else the town has none until the next roll, the next day. Fresh groups and their daily growth are multiplied by the size setting (randomised rounding), vanilla by default. At rarity 1 and size 1 the patch draws no random numbers. `TavernMercenaryTroopsModel.RegularMercenariesSpawnChance` only chooses between the regular-mercenary and caravan-guard lines, so it is left alone. **Price:** hiring a tavern troop costs `price_mult` × the price (PartyWageModel decorator, tooltip line "Tavern mercenary price (Scarcity & Steel)"), for the player (tavern menu and mercenary conversation), AI lords and caravans (`CheckRecruiting`) and Coop's server-side hire alike. Tavern troops = every culture's `BasicMercenaryTroops` and `CaravanGuard` upgrade trees (what `UpdateCurrentMercenaryTroopAndCount` picks from). Not applied inside upgrade costs, ransom values, garrison auto-recruitment, AI volunteer recruiting, or to a troop a notable where the human buyer stands offers. | `recruit.mercenaries.enabled` (true), `.rarity` (5, 1-50; 1 = vanilla; replaces 1.5.0's `.appear_chance` 1, which replaced `.chance_mult` 0.25), `.size_mult` (1 = vanilla, up to 3; was `.count_mult` 0.5), `.price_mult` (3) |
| Recruiting rights (`recruit.rights`) | The settlement's own lord (owner clan leader) decides, never the faction leader unless that is the owner. Order: own clan → always; player below clan tier → refused; no owner → granted; at war → refused; other human player's fief → their in-game answer (granted, or refused), with no answer the partner policy (unless relation based); relation ≥ 10 → granted without a fee; ≥ −10 → granted for a fee (fee = 100% of the recruit price); else refused. **Recruiting premium (spec 1.7):** wherever another lord grants the rights (by relation, the other player's answer or the partner policy, or for a fee) the recruit costs `premium_percent` (50%) more; in the fee band the fee comes on top (250% of the price by default). Premium and fee are added to the price (tooltip lines "Recruiting premium (Scarcity & Steel)" and "Recruiting rights fee") and passed to the lord: AI purchases via the troop-recruited event, single-player purchases via the recruit screen, co-op player purchases around Coop's server purchase. None at settlements without an owner or in one's own fiefs. Player: the town/village *Recruit troops* option is shown disabled with the reason in plain words: "Lord/Lady X has not granted you the rights to recruit from this fief/village." followed by the reason ("Scarcity & Steel: you are at war with his realm." / "...your relation with him is −15; he sells recruiting rights from −10 and grants them without a fee from 10." / "...she refused your request for recruiting rights." / the partner policy), or "Scarcity & Steel: your clan needs tier 2 to recruit in towns and villages; it is tier 0 now (renown raises the clan tier)."; the notables' slots are locked, and a rights-locked slot's hint gives the same reason (instead of vanilla's relation text). AI (with `ai_respects`): no slot without rights, premium and fee in the price, and settlements without rights score no volunteers when AI parties choose where to go; with `ai_respects` off AI lords pay neither. | `recruit.rights.enabled` (true), `.player_min_tier` (2), `.free_relation` (10; label now "Relation for rights without a fee", key unchanged), `.paid_relation` (−10), `.fee_percent` (100), `.premium_percent` (50, 0 to 500, new), `.partner_policy` (Relation based / Always grant / Never grant; the fallback until the owner answers), `.partner_requests` (true), `.ai_respects` (true) |
| Own-fief price (`recruit.own_fief`) | Spec 1.6: a recruit in the buyer's own fief (the buyer's clan owns the town; a village belongs to the owner of its town or castle) costs `price_percent` (25%) of the price, at least 1 gold; nothing at all while the owner clan's kingdom has the **Serfdom** or **Noble Retinues** policy (`free_by_policy`; the mod adds no laws, so these game laws about lords raising their tenants stand in for the spec's "government policies / laws"). Clans without a kingdom pay the percentage. Players and AI lords alike (the same PartyWageModel decorator as the premium, tooltip line "Own fief (Scarcity & Steel)"; a free price lifts the game's 1-gold minimum). Works with recruiting rights on or off; nobody receives the discount. | `recruit.own_fief.enabled` (true, new), `.price_percent` (25, 0 to 100, new; 0 = free), `.free_by_policy` (true, new) |
| In-game partner rights (`recruit.rights.partner`, co-op) | The other human player grants or refuses rights in-game. Requester: town/village menu option *Ask {LORD} for recruiting rights* sends a direct chat message to the lord's player (natural text plus a short tag such as `[sns:ask:town_V1:lord_1:Created_17]`, hidden in the chat box). Owner: a pop-up offers *Grant rights at {fief}* / *Grant rights at all my fiefs* / *Refuse rights at {fief}*; closing it (*Later*) changes nothing. Later changes: owner's fief menu option *Recruiting rights for other players* (grant / refuse here or at all fiefs, withdraw one or all answers) or typing `!grant`, `!refuse` or `!withdraw` with an optional fief name (unique prefix is enough) or `all` in a direct chat with that player. A fief answer beats the all-fiefs answer; a new all-fiefs answer replaces the earlier fief answers to that player. Withdrawing one fief removes only that fief's own answer, so an all-fiefs answer (`!grant all` / `!refuse all`) still applies there; the withdraw message says which answer now applies. Nobody waits: until an answer is confirmed, `partner_policy` applies, and the requester's menu tooltip says what applies now. | `recruit.rights.partner_requests` (true) |
| Allow or deny lords in your fiefs (`recruit.lord_access`, 1.7.6) | DECISIONS RE45. A panel *Recruiting by lords* on the right of the Clan screen's Fiefs page, below the governor, has **Allow** and **Deny** for *All my fiefs* and, below it, for the selected town and each village of the selected town or castle (more than five places scroll, 1.9.0). Nothing is denied until the player does it. Where it is denied, lords of every other clan (the player's own realm included) get no volunteers and don't count any when they choose where to go, and neither they nor other clans' caravans hire in the tavern. The owner's clan always recruits there. The other human player may only where the owner has granted them recruiting rights in-game; the tavern menu stays open to them. The choice for all fiefs replaces earlier choices for single ones and also holds for fiefs won later; a fief that changes hands follows its new owner's choice. Works with the recruiting rights rules on or off | `recruit.lord_access.enabled` (true) |
| Forced recruits (`recruit.forced`, 1.10.0) | DECISIONS RE46. The game's hostile action *Force notables to give you volunteers* gives ceil(hearth / 30) basic troops (plus one per notable with the Roguery perk In Best Light), then lowers the village's hearth by half that number; its own wait between hostile actions at one village is 10 days. Now a village gives that full number only when it gave none for `refill_days`; sooner it gives floor(full × days since / refill_days), and the hearth loss follows what it gives. Each forcing starts the count again (`ForcedRecruits`, `ForcedRecruitLedger` in Core). The menu option is greyed out with the days until the village has recruits again while it has none, and its tooltip says how many it can give. Single-player: a transpiler on the game's consequence; co-op: a transpiler on Coop's server-side outcome (CO45). | `recruit.forced.enabled` (true), `.refill_days` (84) |
| Ransom (`captivity.ransom`) | Lords' ransom value ×5 (`RansomValueCalculationModel`): ransom barters, selling lords, AI "let them go" scoring, prison-break prices. Human players' own characters, companions and regular troops unchanged. | `captivity.ransom.enabled` (true), `.mult` (5) |
| Escape (`captivity.escape`) | Vanilla rolls a captured hero's escape once a day (base 4%, party size and perk modifiers). For captured lords the roll now happens only with probability 1/mult: daily chance p/mult, expected captivity ×mult (×3 in a party, ×10 in a town or castle dungeon). Human players' own captivity and the over-capacity escape of excess prisoners stay vanilla. | `captivity.escape.enabled` (true), `.party_mult` (3), `.dungeon_mult` (10) |
| Capture (`captivity.capture`, 1.16.0) | The winners capture every noble and, by `captivity.capture.soldiers`, all soldiers of a beaten army. Players take the nobles in turn, allied lords by what they did (`Core/Economy/NobleShares.cs`). `Features/Economy/CaptureFeature.cs`: a decorator of `BattleRewardModel` and two patches of the game that both its own battle results and Coop's go through. Co-op server: a noble whom a player never got to answer is theirs after two minutes. DECISIONS RE47 |
| Party size (`party.size`) | Replaces vanilla's clan-tier bonus (25/tier for the clan leader, 15/tier for members). Leader base size (20 + tier bonus) follows a geometric curve 20, 47, 109, 255, 596, 1391, **3250** at tiers 0–6 (exactly the setting at `ClanTierModel.MaxClanTier`); other clan members get the member share of the leader's bonus, except human players' heroes, who count as leaders (a co-op player who joined the other player's clan keeps a leader's party size; DECISIONS CO20). Steward skill, perks and the faction-leader bonus stay additive on top. Players and AI; garrisons, caravans, villagers, prisoners, battle size and reinforcements unchanged. Vanilla during new-campaign creation so starting armies keep vanilla size. | `party.size.enabled` (true), `.top_tier_limit` (3250), `.member_share` (0.6, new) |
| Wages (`economy.wages`) | Party wage total ×0.2, players and AI, garrisons included (exact scaling of the `GetTotalWage` ExplainedNumber; a tooltip line shows it). Per-troop wage displays stay vanilla. | `economy.wages.enabled` (true), `.mult` (0.2) |
| Upgrade cost (`economy.upgrade`) | Troop upgrade gold cost ×7, players and AI (exact scaling of `GetGoldCostForUpgrade`). | `economy.upgrade.enabled` (true), `.mult` (7) |
| Workshop revenue (`economy.workshop`) | Vanilla pays the clan leader `max(0, capital − initial capital) / RevenueSmoothenFraction` per workshop per day and withdraws the same from the workshop. The withdrawal stays vanilla; the clan's daily income gets a "Workshop revenue bonus" line of (mult − 1) × that payout, so the owner receives ×10 (×15 until 1.7.3). | `economy.workshop.enabled` (true), `.mult` (10) |
| More companions (`party.companions`, 1.5.0) | DECISIONS RE41. A human player's clan (the main hero's in single-player; either player's in co-op, Coop's *join clan* included: the clan counts when its leader is a human player) gets the game's companion limit × `limit_mult`. Vanilla (`DefaultClanTierModel.GetCompanionLimit`): clan tier + 3, plus the clan leader's Leadership perk *We Pledge Our Swords* and Charm perk *Camaraderie*. The whole limit is multiplied, so at 5 every clan tier adds 5 companions instead of 1: 15 at tier 0, 20 at tier 1 … 45 at tier 6, and the perks' bonus is multiplied too. Rounded to whole companions and never below vanilla; a multiplier of 1 or less keeps vanilla. A `ClanTierModel` decorator over `GetCompanionLimit`, the only source of `Clan.CompanionLimit`, which the hiring dialogs and the clan screen read. AI clans keep vanilla. | `party.companions.enabled` (true, new), `.limit_mult` (5, 1 to 20, new) |
| All sandbox starts (`economy.starts`, 1.5.0) | DECISIONS RE42. Every start on the new-campaign screen can be picked: the king, vassal and mercenary starts (and the naval DLC's fleet admiral, when present) are no longer greyed out until a campaign has reached that stage once. A postfix on `ListAdvancedStartOption.GetItemCondition` answers "enabled" for the screen's start list (`StartType`); the world-scenario and kingdom lists keep their own conditions. The game's unlock flags in the player's game config are never written, so switching the setting off brings the locks back. The game applies the chosen start as usual and doesn't check the lock again. It only matters when a campaign is created, so it changes nothing in a running campaign. | `economy.starts.unlock_all` (true, new) |

"Defeat is crippling" is the combined effect: a defeated lord's new party starts empty (no-spawn), refills only
from slow volunteer pools he has rights to (paying a premium outside his own fiefs), mercenaries at three times the vanilla price and his own garrisons, pays ×7 to upgrade, and lords
sit in captivity ×3 / ×10 longer and cost ×5 to ransom.

## Where each part runs

| Part | Runs |
|---|---|
| Model decorators: VolunteerModel ×3 (slots, refill, rights), PartySizeLimitModel ×2, SettlementGarrisonModel, VassalRewardsModel, PartyWageModel ×3 (wages, recruit price: own fief, premium and fee, mercenary price), PartyTroopUpgradeModel, RansomValueCalculationModel, SettlementAccessModel, ClanFinanceModel | Every machine; deterministic (settings + synchronised state, no randomness). The refill decorator's empty-slot answer comes from the authority's due-day list and is only asked by the authority's daily update (any other caller gets 0 for an empty slot). |
| Refill window: prefix (low priority, after the slots prefix) and finalizer on `RecruitmentCampaignBehavior.UpdateVolunteersOfNotablesInSettlement` | Authority only (the method only runs there; Coop removes the behaviour on clients). The prefix reconciles each notable's due days with its empty active slots, drawing a new slot's day with `MBRandom` on the authority, and sets today's allowances; the finalizer clears them and puts back a due day that was used without a slot filling. Never skips the original, so Coop's transpiler and snapshot run unchanged. |
| Refill hint on an empty slot (`RecruitVolunteerTroopVM.ExecuteBeginHint` postfix, high priority so the rights hint still wins on a rights-locked slot) | Single-player only (where the due days live); UI only. Co-op players keep the game's hint. |
| Mercenary count postfix, escape prefix, rebellion postfix, map-recruit and smithing-troop prefixes, premium and fee to the lord (troop-recruited event) | Authority only (the vanilla code they patch runs only on the server in co-op). They use MBRandom only where vanilla does, on the authority. |
| AI visit scoring postfix, recruiting context around `RecruitVolunteersFromNotable`, "no fee" scopes around upgrade cost / ransom / garrison auto-recruitment (no own-fief price, premium or fee there) | Wherever vanilla runs them (server in co-op); no state changes of their own. |
| Rights-locked slot hint (`RecruitVolunteerTroopVM.ExecuteBeginHint` postfix) | The machine showing the recruitment screen; UI only. |
| More recruit slots: enlarging `Hero.VolunteerTypes` (game initialised, settings changed, `Hero()` constructor postfix, postfix on Coop's `HeroRegistry.OnClientCreated` by reflection) | Every machine, each on its own copy; arrays never shrink. |
| More recruit slots: transpilers on `UpdateVolunteersOfNotablesInSettlement` (2 constants 6) and `RecruitVolunteersFromNotable` (3), with a prefix that enlarges the settlement's notables first; extra AI passes in a last-priority finalizer | Authority (the methods only run there in co-op). The transpilers only change the loop bounds; Coop's own transpiler and snapshot on these methods are untouched. |
| More recruit slots: AI visit window (high-priority postfix, before the rights postfix) | Wherever vanilla runs it (server in co-op); read only. |
| More recruit slots: player list (`HeroHelper.GetVolunteerTroopsOfHeroForRecruitment` postfix) and screen (`GauntletMenuRecruitVolunteersView.OnInitialize` transpiler loading `SnsRecruitmentPopup`) | The machine showing the recruitment screen; UI only. |
| Single-player player premium and fee to the lord (`RecruitmentVM.OnDone`) | Single-player only (Coop replaces OnDone with a server request). |
| Co-op player premium and fee to the lord: prefix/postfix on Coop's `TroopRosterInterface.HandleOnRecruitmentDone` (reflection) | Server only. The prefix replays Coop's checks read-only before the purchase (party, seller, troop and slot, each slot once; ids through Coop's object manager) and adds up `PaidToLordFor` (premium + fee) per settlement; the postfix pays each lord (`PayOwner`) only if the buyer's gold dropped. |
| Partner rights, requester client: *Ask {LORD}* menu option, sends a tagged direct chat message (Coop's `ChatService` network, by reflection) | Co-op client of the player who asks. Changes nothing itself. |
| Partner rights, server: prefix on Coop's `ServerChatHandler.RouteMessage` | Coop server. Checks every tagged message (sender plays the hero who may send it, recipient plays the other hero, the fief exists and the owner still holds it, or holds at least one fief for "all"; a client-made confirmation stamp is forged); records answers in the server's table and stamps the message (`:d{day}`) before Coop routes it to both players; drops anything else and tells the sender why in a system chat line (only logged if Coop's `SendSystemMessage` is missing). Tagged messages outside direct chat are dropped too. Messages without a tag pass untouched. Skill pool requests (`[sns:skill:...]`, see [skills-ui.md](skills-ui.md)) are handled by the same prefix first and never reach this check. |
| Partner rights, both clients: prefix on Coop's `ChatService.Receive` | Co-op clients. Hides the tag, records stamped answers in the local table (same entry as the server), queues stamped requests for the owner's pop-up. Unstamped tags never count. |
| Partner rights, owner client: pop-up, fief menu option, typed `!grant` / `!refuse` / `!withdraw` (prefix on Coop's `ChatVM.ActionSend`) | Co-op client of the fief's lord. Sends the answer as a tagged direct message; it counts when the stamped copy comes back. |
| Fiefs closed to lords: the rule in `RightsService.Check`, and a prefix on `RecruitmentCampaignBehavior.ApplyRecruitMercenary` (1.7.6) | The authority decides for AI lords and caravans; a player's game shows the same answer from its copy of the choices |
| Fiefs closed to lords: panel `FiefRecruitingPanel` (own small layer on the Clan screen, movie `SnsFiefRecruiting`) | Players' games, while the Fiefs page is in front. Takes the mouse only over the panel itself |
| Partner rights in the rules (`RightsService.Decide`) | Every machine, from its copy of the answers table; the server's copy decides the price Coop charges. |
| Who is a human player | Single-player: the main hero. Co-op: Coop's player registry (`HeroExtensions.IsPlayerHero`, by reflection). |
| Companion limit: `ClanTierModel` decorator over `GetCompanionLimit` (1.5.0); every other `ClanTierModel` member goes straight to the previous model | Every machine; deterministic (clan leader, clan tier, perks, settings), so every machine gives a clan the same limit. A client counts its own main hero as a player directly and the other player through Coop's registry. |
| All sandbox starts: postfix on `ListAdvancedStartOption.GetItemCondition` (1.5.0) | The machine showing the new-campaign screen; UI only. In co-op that is the host's single-player screen: Coop's joiners create their characters without it, and a host's single-player hero is not the one the host plays. |

## How state reaches both players

* Volunteer slots, garrison and party rosters, gold: changed on the server by vanilla code (or vanilla APIs:
  `TroopRoster.AddToCounts`, `GiveGoldAction`), which Coop replicates.
* Extra recruit slots: Coop sends a notable's whole slot array (every change becomes a snapshot of all its
  slots) and a client applies it up to its own array's length; its server purchase checks the slot index against the
  array and the troop in it, nothing assumes 6. So every machine enlarges its own arrays to the same size (the
  campaign's settings, the host's in co-op): on load and when a new game is ready, for heroes the game constructs,
  and for heroes Coop creates on a client (`HeroRegistry.OnClientCreated` gives them 6 slots). Settings can't change
  during a co-op session (the host's apply), so the sizes stay equal.
* Mercenary stock: Coop diffs each town's stock around `DailyTickTown` / `CheckRecruiting` on the server and sends
  changes, plus a snapshot on join; our postfix runs inside those calls.
* Refill window: the due-day lists exist only on the authority (and in its save). Clients never need them: the
  refills themselves are written into the slots by the game's own daily update on the server, which Coop already
  sends (its transpiler and snapshot on that method). A client that loads the host's save holds a stale copy it
  never uses. That is also why the "recruit arrives in about N days" hint is single-player only.
* Prices, limits, wages, ransom values, menu state and tooltips: computed by the decorators on each machine from the
  same synchronised state and the campaign's settings (stored in the save, the server's copy in co-op). The own-fief
  price reads the settlement's owner clan, the buyer's clan and the owner kingdom's active policies (Coop
  syncs policy changes); the premium reads the same rights decision as the fee (relation, war, the partner answers).
* Partner-rights answers: Coop's own direct chat (no custom network messages). The server records an answer when it
  confirms the message and Coop delivers the confirmed copy to both players, whose machines record the same entry;
  a player who joins later gets the server's table with the save. The table is the only custom save data.
* Co-op premiums and rights fees: the lord's gold is changed on the server with `GiveGoldAction`, which Coop
  replicates.
* Fiefs closed to lords (1.7.6): the server keeps the choices. A player's press of Allow or Deny is a `recruit.access`
  request over `SnsNet`; the server takes it only from the leader of the clan that owns the fief. The player's own game
  shows it at once and then reads the clan's choices back. A joining player has everybody's choices with the save, and a
  game that shows another player's fief asks for that player's choices again, at most every 15 s.
* Companion limit (1.5.0): nothing travels. Each machine computes the limit from the synchronised clan (leader, tier,
  perks) and the host's settings. Hiring itself is unchanged: the game's own hiring, which Coop handles as before.
* All sandbox starts (1.5.0): nothing to send; the screen exists only before a campaign is created.

## Save safety

These strings are saved, each by its own campaign behaviour, no saveable types:

* the partner-rights answers table, key `sns_partner_rights_v1` (`v1;owner|requester|settlement|G or R|day;...`,
  hero and settlement StringIds, `*` for all fiefs). Single-player saves hold an empty table. An unknown format or
  unreadable entries are skipped with a log warning (the partner policy decides there).
* the refill window's due days, key `sns_refill_due_v1`, saved in pieces when too long for one saved string (since
  1.5.0, DECISIONS S12) (`v1;notable|day,day;...`: the notable's StringId,
  percent-escaped where it holds a separator, and whole campaign days, earliest first; notables that have died are
  left out). An unknown format or unreadable entries are skipped with a log warning; those notables' empty slots then
  get a full window at the next daily update. A save from before this version has no such string: every empty slot
  gets a full window at the first daily update. The host's save holds the lists in co-op.

* the fiefs closed to lords (1.7.6), key `sns_fief_recruiting_v1` (`v1;clan|settlement|C or O;...`, `*` for all fiefs). A
  save from before this version has none: every fief is open. Unreadable entries are skipped with a log warning; those
  fiefs are open again. In Middle-earth (1.10.0) a human player's fiefs are closed without an entry, so the string holds
  what they opened.

* Middle-earth only (1.10.0): whom a player allows in all their fiefs, key `sns_recruit_allowed_v1`
  (`v1;owner clan|K, C or H|realm, clan or lord;...`). A save without it allows nobody by name.

* the day each village last gave forced recruits (1.10.0), key `sns_forced_recruits_v1` (`v1;village|day;...`, days more
  than `refill_days` back dropped daily). A save without it lets every village give its full number once.

Without the mod these strings are simply ignored, so the save stays loadable (the game's own daily refill resumes
for the empty slots). Values already applied (smaller mercenary stock, emptier garrisons and parties, paid fees and
premiums, filled slots) simply stay as they are. Turning a toggle off takes effect immediately
(`partner_requests` off ignores the recorded answers without deleting them; `slow_refill` off returns to the
game's daily roll and clears the due days, so turning it on again starts a full window for every empty slot).

More recruit slots changes no save format: the game saves `Hero.VolunteerTypes` itself, now with 30 entries. A save
loads without the mod; checked against the v1.5.7 code, every game use of the array stays within the first 6 slots
or within the array's length (daily refill and ordering, AI recruiting, the player's list, AI scoring, garrison
auto-recruitment, the purchase, the Naval DLC's fix-up, the story-mode tutorial), so slots 6–29 are simply ignored
and kept. Their recruits come back if the mod returns.

The companion limit and the sandbox starts (1.5.0) save nothing: a model and a screen condition, no save keys, no
saveable types. A campaign saved with 1.4.0 loads as before and gets the larger limit at once. The game's unlock
flags for the starts live in the player's game config, which the mod never writes. If the limit is lowered again
(setting off, a smaller multiplier, the mod removed), the mod dismisses nobody; the clan just has more companions than
its limit.

## Co-op risks and limits

* **In-game partner rights depend on Coop's chat internals (written against v0.1.8, the same in v0.1.9):** `ServerChatHandler.RouteMessage`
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
* **Premium and fee to the lord for co-op player purchases** depend on Coop's
  `TroopRosterInterface.HandleOnRecruitmentDone` (v0.1.8 and v0.1.9; ids resolved through its `objectManager`, else by StringId
  with or without a `MobileParty_` / `Hero_` / `CharacterObject_` prefix). If it isn't found (logged once) they are
  still charged but stay a gold sink. They are passed on only for slots Coop's own checks accept and only if the
  buyer's gold dropped (a purchase refused for lack of gold pays nobody). Coop prices the purchase before it empties
  any slot, with the same decorator, so the price shown on the client is the price charged (a free own-fief recruit
  costs 0 on both).
* Player recruiting is blocked in the client UI (menu option and locked slots). Coop's server validates slots and
  gold but not relation-based slot limits, so a modified client could bypass it (same as vanilla relation limits).
* The own-fief price, the premium and the fee are recognised for a player only while standing in the settlement
  whose notable offers that troop type; a mercenary of exactly the same troop type as a local volunteer would also
  get them (vanilla troop lines don't overlap).
* The own-fief price depends on kingdom policies being the same on every machine (Coop syncs policy
  changes); a policy change that hasn't reached a client yet shows that client the old price for a moment, and the
  server's price is the one charged.
* **Refill window and other mods:** the window works through the volunteer model the game's daily update asks, from
  the outermost of the mod's decorators. Another mod's VolunteerModel added after ours, or a patch that skips or
  replaces `UpdateVolunteersOfNotablesInSettlement`, can change the outcome: a due day used without a fill is put
  back for the next day, a fill without a due day trims the list, so the lists heal, but the timing is then theirs.
  If our prefix isn't on the method (another game version), the model falls back to the old scaled daily roll and
  says so once in the log and in `sns.status`.
* The refill hint is single-player only; the due days stay on the host and are not sent to clients.
* Very large party limits would make AI parties look under-strength (`PartySizeRatio`), which blocks army creation.
  Handled by the lead after the merge (DECISIONS F5, `party.size.ai_vanilla_judgement`): AI lords judge their
  strength, and their garrison take, against the vanilla limit, while the large limit stays their hard cap.
  `GetAssumedPartySizeForLordParty` is only read by the player's "create clan party" screen in v1.5.7, so it feeds no
  AI strength estimate.
* Rebel and minor-faction clans spawned after the start begin with only their lords and recruit like everyone
  else; expect rebellions and minor factions to fade faster.
* **More recruit slots in co-op** relies on every machine having arrays of the same size, because Coop applies a
  slot snapshot only up to the receiving array's length. Covered: loads, new games, heroes the game constructs, and
  heroes Coop creates on a client through `HeroRegistry.OnClientCreated` (v0.1.8 and v0.1.9, by reflection; if it isn't found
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
* **Companion limit (1.5.0)** tells the players' clans apart with Coop's `HeroExtensions.IsPlayerHero` (by
  reflection, as above). If a Coop update renames it, the server gives every clan the vanilla limit, while each
  client still shows the larger limit for the clan its own character leads (logged once). A player who joined the
  other player's clan counts through that clan's leader. Another mod's `ClanTierModel` added after ours that doesn't
  call the previous one replaces the larger limit.
* **All sandbox starts (1.5.0)** is single-player only in practice: Coop's joiners create their characters without
  the new-campaign screen, so it changes nothing in a co-op session. A game version whose start list has another id
  than `StartType` keeps its locks (the patch finds nothing to unlock).

* **Fiefs closed to lords (1.7.6).** Lords hardly visit closed places any more, because the men waiting there were what they
  came for. That also takes volunteers away from the player's own realm: its armies refill elsewhere. Garrisons and
  militia don't depend on it. A press in a player's game that can't reach the server (Coop's chat not ready) says so and
  changes nothing.

## Playtest checklist

| Do | Expect |
|---|---|
| New sandbox campaign, look at AI lord parties and town garrisons on day 1. | Vanilla-sized starting armies and garrisons; notables offer recruits as in vanilla, but in each of their 30 slots (about five times as many). |
| Bug #1: new character without a kingdom (clan tier 0–1), open a village or town, hover *Recruit troops*. | Option visible but disabled: "Scarcity & Steel: your clan needs tier 2 to recruit in towns and villages; it is tier 0 now (renown raises the clan tier)." The screen does not open, so "You have 0. You need 0." never appears. |
| Tier 2+, relation < −10 with the town's lord (or at war). | Option disabled: "Lord X has not granted you the rights to recruit from this fief." plus the reason (relation and thresholds, or war); "Lady" for a female owner, "village" in villages. |
| Relation between −10 and 9 with another lord. | Recruit prices 2.5 × vanilla (100% fee + 50% premium); after buying (single-player) the lord's gold rises by 1.5 × the vanilla price per recruit. |
| Relation ≥ 10 with another lord (or a lordless settlement). | Prices 1.5 × vanilla (premium), the lord's gold rises by the premium; a settlement without an owner charges vanilla prices. |
| Own fief: your town, and a village bound to your town or castle; kingdom without Serfdom and Noble Retinues, or no kingdom. | Recruits cost a quarter of the vanilla price (at least 1 gold); nobody receives anything. `sns.status`: "recruits in own fiefs: 25% of the price, free under Serfdom or Noble Retinues". |
| Own fief while your kingdom has Serfdom or Noble Retinues (pass the policy, or test as a vassal of a kingdom that has it). | Recruits show price 0; *Done* takes no gold; the recruits join. With `recruit.own_fief.free_by_policy` off: a quarter of the price again. |
| Check a troop's upgrade cost (party screen) and a captured lord's ransom value while standing in your own fief, then in a town where you pay the fee; hire tavern mercenaries in your own town. | Upgrade costs and ransom values are the same in both places (no own-fief price, premium or fee in them); the mercenaries cost their tavern price (no own-fief price). |
| Recruit a notable's open slots empty, note the day; come back after 83 days, then between days 84 and 126 (`sns.status` shows the window and how many slots are timed). | Nothing refills before day 84; between days 84 and 126 the slots refill on scattered days; by day 126 every slot emptied that day is full again. With the campaign's recruitment-rate option on: ten times as long. |
| Single-player: hover an empty recruit slot (open, and one still locked by relation). | The game's text plus "Scarcity & Steel: a new recruit should appear here in about N days." (N counts down day by day; "84 to 126 days from now" for a slot emptied since the last daily update); the locked slot also keeps the game's relation line. A slot the recruiting rights lock shows the rights reason instead. |
| Load a save from 1.1.1 (or older) with empty slots; also keep `recruit.slow_refill.days_per_slot = 20` in settings.ini. | The log warns once that the unknown setting `days_per_slot` is ignored; no refill-data warning; every empty slot refills 84 to 126 days after the load (none sooner). |
| Save, reload; then remove the mod and load the same save. | The refill days are kept (the countdown in the hint continues); without the mod the save loads and the game's own daily refill resumes. |
| Imp #4: open *Recruit troops* in a town and a village (new campaign, or an old save with the mod updated). | Each notable shows a grid of 30 slots (10 per row, three rows) under his portrait and name; the list scrolls; empty, locked and in-cart slots look as in vanilla, only smaller; prices under each portrait; clicking a recruit moves it to the cart, *Done* takes exactly the clicked ones. An old save starts with its old recruits in the first slots; the rest fill over time. |
| Imp #4: low relation with a notable (e.g. 0), then raise it past 5, 10 and 20. Hover a locked slot. | Slots open in groups of five where vanilla opens single slots (where vanilla opens its first two slots, the first ten are open); the hint on a locked slot names the relation vanilla's hint names for the vanilla slot of its group; rights refusals still show the Scarcity & Steel reason. |
| Imp #4: set `recruit.slots.mult` to 2 (main-menu settings, new campaign) and to 1. | 12 slots in two grid rows; with 1 (or `recruit.slots.enabled` off) the vanilla screen and 6 slots. |
| Imp #4: watch AI lords recruit in a town with full notables (`sns.status`, or follow a lord). | Lords and garrisons recruit as before but can take several recruits per notable in one visit; parties don't exceed their limit or wage budget; full towns attract recruiting lords. |
| Imp #4, co-op: host and client open *Recruit troops* in the same village; one buys from slots 10–20. | Both see the same 30 slots; the bought slots empty on both screens; the price charged matches. Client log: no "was not found" for Coop's hero registry. |
| Visit several taverns over a few days; hire some mercenaries; compare with `recruit.mercenaries.enabled` off. | About one tavern in five has a group on a given day (1.6.0; with the feature off, every one), of vanilla size; the hire price is three times vanilla (menu text, conversation and gold taken agree); AI lords hire fewer of them. Co-op client: the same price as the host, and the gold taken matches it. |
| Defeat an AI lord, follow him after release / escape. | His new party starts with only him and grows slowly. |
| Watch a town after a rebellion succeeds. | Rebel garrison has only the converted militia and no new basic troops. |
| Party screen tooltip of party size at different clan tiers. | Clan tier line ≈ 27 / 89 / 235 / 576 / 1371 / 3230 for a clan leader at tiers 1–6. |
| Clan finance with a workshop. | Daily income shows "Workshop revenue bonus" = 14 × the workshop's payout. |
| Daily wages tooltip; upgrade a troop. | Wages show a "Scarcity & Steel wage rate" line (×0.2); upgrade costs ×7. |
| Capture a lord; offer ransom / check prisoner value. | Lord ransom ×5; companions and soldiers unchanged. Captured lords escape much later. |
| Co-op: player B tries to recruit in player A's fief before A answers. | Behaviour follows `recruit.rights.partner_policy`; price shown = price charged; B's menu has *Ask {A} for recruiting rights* with a tooltip saying what applies now, with the cost (e.g. "now: granted; recruits cost 150% of the price (the 50% premium goes to the lord)"). |
| Co-op: B chooses *Ask {A} for recruiting rights*. | B: green "Request sent to A…", the option is disabled for a minute; both chat boxes show the direct line "May I have recruiting rights at X?" without the tag. A: a yellow note, then (on the map) the pop-up *Grant rights at X / Grant rights at all my fiefs / Refuse rights at X*. |
| A picks *Grant rights at X*. | Both get a green note; B's *Recruit troops* option at X is enabled at once (menu refreshes), at 1.5 × the vanilla price (A receives the premium), the *Ask* option disappears. |
| A picks *Refuse rights at X* (or `!refuse X` in a direct chat with B). | B: red note; *Recruit troops* at X disabled with "Lord/Lady A has not granted you the rights to recruit from this fief/village."; B can ask again. |
| A picks *Grant rights at all my fiefs*, then refuses one village in the fief menu. | Granted (premium only) at every fief of A except that village (refused). |
| A closes the pop-up with *Later*. | Nothing changes; the policy keeps deciding; A can still answer from the fief menu or by typing. |
| In a direct chat with B, A types `!grant all`, `!refuse X`, `!withdraw X`, `!withdraw all`, `!grant` (standing in own fief), `!grant` plus a start of name two of A's fiefs share; then `!grant` in the global chat. | Granted at all fiefs / refused at X only / X's own answer withdrawn, so the all-fiefs grant applies at X again and the withdraw message says so / no answers left, the policy decides everywhere / granted at the current fief / "Several of your fiefs match…" / "Type !grant in a direct chat…". The typed command never appears in the chat; a sent answer shows as a readable line ("I grant you recruiting rights at all my fiefs."). |
| Save on the host, reload; or B leaves and rejoins. | Answers kept (from the save); B's menus show them. |
| Co-op: B (relation between −10 and 9 with an AI lord, or with A under `Relation based`) buys paid recruits in that lord's town. | B pays 2.5 × the price once (the client's screen showed the same); the lord's gold rises by fee + premium, 1.5 × the price (A sees it in their own gold when A is the lord). A purchase refused for lack of gold pays nobody. |
| Co-op: B recruits in B's own fief (both with and without Serfdom / Noble Retinues in B's kingdom). | Host and client show the same price (a quarter, or 0); the gold taken matches; with 0 the recruits still join. |
| Co-op: empty a notable on the client, then play on for 84 to 126 days. | The slots refill on the host and on the client together (Coop's slot sync), never before day 84; the client's hint on an empty slot stays the game's own. Host `sns.status` shows the timed slots; the client's says "timed by the host". |
| Co-op host log (`ScarcityAndSteel_server.log`). | No "was not found" warnings for Coop's chat, player registry or recruitment purchase; each confirmed answer is logged. |
| (1.5.0) Clan screen and tavern companions at clan tier 0 and after the clan reaches tier 1. | Companion limit 15 at tier 0, 20 at tier 1 (plus the perks' bonus, times 5), and you can hire companions up to it. `sns.status`: "companion limit x5 for players' clans (your clan: 15 at tier 0)". AI clans keep the vanilla limit. Co-op: both players' clans get the larger limit, and each player can hire up to it; the host's log has no "Coop's IsPlayerHero not found" warning. |
| (1.5.0) Start a new sandbox campaign. | The king, vassal and mercenary starts (and the naval DLC's fleet admiral, if installed) can all be picked, none greyed out; the chosen start is applied. With `economy.starts.unlock_all` off (main-menu settings) the game's locks are back. |
| (1.7.6) Clan screen, Fiefs, a fief of yours: *Deny* on *All my fiefs*; wait some days near one of your villages. | The panel shows every row denied. Lords of other clans, your realm's too, take no men there; the volunteers stay for you. The host log has "[recruit.lord_access] <clan>: all fiefs kept to the clan's own recruiters." |
| (1.7.6) Then *Allow* on one village. | That row allows, the top row says the fiefs differ; lords recruit in that village again, nowhere else. |
| (1.7.6) Co-op: A denies all; B opens the village's menu. | *Recruit troops* is greyed out for B; its hint ends with "lets only his own clan recruit here" ("her" for a lady). It works again once A grants B recruiting rights. |

## Decisions

| Decision | Reason |
|---|---|
| (RE45) Closing a fief is the owner's choice per town and village, open by default, and shuts out every other clan, the own realm's too. | The user: "I dont want anyone but me to be able to recruit from my villages/towns". Open by default: closing every fief starves the realm's armies, so it should be pressed, not found. |
| (RE45) Lords don't count closed volunteers when they choose where to go. | Otherwise they would keep riding there for nothing. |
| (RE45) The panel is the mod's own layer on the Clan screen, not a change of the game's screen. | The game's own screen file stays untouched, so other mods and game updates don't clash with it. |
| (RE31) Refill window: an empty slot refills on a uniformly random whole day between `min_days` (84) and `max_days` (126) after it emptied; replaces the scaled daily roll and its `days_per_slot`. | Playtest 1.1 / Imp: "minimum 1 year up to 1/2 years". A daily chance, however small, can refill a slot the next day and leaves a long tail; a window bounds both ends. |
| (RE32) One list of due days per notable on the authority, reconciled with the empty active slots before the game's daily update (a newly empty slot gets a due day, surplus goes earliest first); the volunteer model then allows exactly the due fills (chance 1, else 0). | The game reorders a notable's recruits after every fill, so per-slot timers would follow the wrong slot; empty slots are interchangeable. The game's own fill code (recruit type, ordering) and Coop's transpiler and snapshot on it keep running, so no sync code is needed. |
| (RE33) The game's own modifiers of an empty slot's chance scale the window (factor = the game's chance ÷ the plain vanilla chance of the same slot, kept within 0.05 to 20). | Keeps the campaign's recruitment-rate option (−90% → ten times longer) and other mods' modifiers relative, as the old setting did. |
| (RE34) Due days are saved under the new key `sns_refill_due_v1` (one string, whole days, dead notables left out); missing or unreadable data gives a log warning and full windows; switching the feature off clears them; the initial volunteers of a new campaign stay vanilla. | Save-safe without the mod (no saveable types); old saves and new campaigns start every empty slot's window at the first daily update, so nothing refills sooner than a year. |
| (RE35) The "recruit arrives in about N days" hint is single-player only. | The due days live only on the host; sending them to clients would need new network messages for a hint. |
| Only empty slots are windowed; filled slots keep the game's chance (upgrade rolls). | The spec is about replenishment; upgrade rolls share the same probability in vanilla. |
| All no-spawn and size changes start at `Campaign.GameStarted`. | False only during new-campaign creation; keeps starting armies, initial volunteers and the initial party top-up vanilla. |
| Patrol parties left vanilla. | They are a settlement-defence feature bought with a building, closer to militia than to lord armies. |
| No cap on troops lords take from garrisons. | Vanilla already keeps a garrison minimum; capping would make rebuilding even harder. |
| Mercenary supply via the count (fresh-group chance + size), not `RegularMercenariesSpawnChance`; defaults back to vanilla. | That model value only selects the troop line, not whether a group exists. The playtest asked for more common mercenaries at a higher price. |
| Mercenary price via a PartyWageModel decorator keyed on the tavern troop lines (not on the calling code). | Every vanilla tavern hire and Coop's client and server hire price through `GetTroopRecruitmentCost`, so one decorator gives the same price on every machine with no patches of Coop. The recruiting-context and "no fee" scopes keep it out of volunteer purchases and yardstick uses. |
| Keys whose default changed were renamed (`chance_mult` → `appear_chance` → `rarity` (1.6.0), `count_mult` → `size_mult`, `slow_refill.days_per_recruit` → `slow_refill.days_per_slot`, which the refill window then replaced with `min_days` / `max_days`). | Saves and `settings.ini` store every key with its value, so a changed default under the old key would never reach an existing campaign or ini file. The old lines are ignored with a log warning. |
| More slots = groups of each vanilla slot (slot i takes vanilla slot i / mult's chance and access), not a new formula. | Keeps vanilla's shape (early slots fill first, relation opens slots step by step) and every other rule (perks, policies, refill setting, rights) exactly as it was; "everything else stays the same". |
| The slots key is `recruit.slots.mult` (the brief said `recruit.slots_mult`), with `recruit.slots.enabled` as its toggle. | Every key follows `<area>.<feature>.<name>` and every feature has a toggle. |
| Enlarge `Hero.VolunteerTypes` itself on every machine instead of a parallel store or per-slot stacks. | Vanilla and Coop already save, sync and buy by slot index over the whole array (Coop snapshots whole arrays and checks only the index against the length), so 30-entry arrays need no network or save code of our own. |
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
| (RE36) Own fief: 25% of the price (at least 1 gold), free at 0% or under Serfdom / Noble Retinues (`free_by_policy`); clans without a kingdom pay the percentage; players and AI alike; a free price lifts the game's 1-gold minimum. | Spec 1.6: "heavily reduced and may even be free based on the government policies / laws". |
| (RE37) The mod adds no laws: the game's Serfdom and Noble Retinues policies stand in for the spec's "policies / laws". | Both are about lords raising troops from their tenants; new policies would need new save data, texts and AI voting. |
| (RE38) Premium (50%) wherever another lord grants the rights, also by the other player's answer or the partner policy; in the fee band the fee comes on top (250%); premium and fee go to the lord through the fee's paths. None in one's own fiefs, at settlements without an owner, or where rights are refused. | Spec 1.7. Reusing the fee's paths (price decorator, troop-recruited event, recruit screen, Coop's server purchase) needs no new patches or messages. |
| (RE39) The premium follows `recruit.rights.enabled` and, for AI lords, `ai_respects`; the own-fief price has its own toggle and works with the rights off; none of them in upgrade costs, ransom values, garrison auto-recruitment or tavern hires. | The premium is part of the rights' terms; the own-fief price is a separate feature. The yardstick scopes would be distorted, and mercenaries have their own price. |
| (RE40) "Free" rights are now "granted" / "without a fee" in texts (refusal message, partner fallback and tooltip, `free_relation` label and help); the key `free_relation` keeps its name. The composed price is made exactly whole gold. | With the premium no granted recruit is free; the key still means the relation from which there is no fee, so no rename (RE30). Exact whole gold makes the premium and fee the lord receives exactly what the buyer paid on top (the game rounds halves to even). |
| Co-op fee pass-through replays Coop's checks before the purchase and pays only if the buyer's gold dropped. | Slots are emptied by the purchase, so the sellers and fees must be read before it; the gold drop is the only sign that Coop committed. |
| Partner answers travel over Coop's direct chat with a short machine tag after readable text. | Coop has no generic client→server channel for mods; chat is server-routed, reaches exactly the two players and stays readable for them. |
| The server validates, records and stamps; clients record only stamped answers. | One authority; a modified client can't forge an answer, and without the server hook nothing is recorded anywhere (all machines keep the policy, no divergence). |
| A fief answer beats the all-fiefs answer; a new all-fiefs answer replaces earlier fief answers to that player; withdrawing one fief removes only that fief's own answer. | "Latest answer wins" without the owner having to clean up old answers; withdrawing an exception keeps the general answer. |
| The owner's answer beats relation and policy, but not own clan, clan tier or war. | The answer replaces the partner policy, nothing else; keeps the rule order. |
| The pop-up offers grant here / grant all / refuse here; refuse-all and withdraw only in the fief menu and typed commands. | Matches the requested three choices; less risk of a misclick refusing everything. |
| Answers are recorded only when Coop delivers the message (recipient connected). | The two players' tables never disagree; the policy covers the offline case. |
| Requests wait for the map before the pop-up opens; closing it changes nothing. | Never interrupts a battle or conversation and never leaves the requester waiting (the policy applies meanwhile). |
| No fee (nor own-fief price or premium) inside upgrade costs, ransom values and garrison auto-recruitment. | Vanilla uses recruit prices as a yardstick there; a fee would distort them. |
| Ransom and escape changes for lords only; players' own captivity vanilla. | The spec names lords; a player stuck ×10 longer would stall a two-player campaign. |
| Party size curve geometric from 20 to the setting; perks/steward additive; members 0.6 share. | Grows at every tier, exact at the top, close to vanilla early, vanilla member ratio. |
| Wages scale the total, not per-troop wages. | ×0.2 of small integer wages would round most troops to 0. |
| Scaling via `Add(base × (mult − 1))`, not `AddFactor`. | ExplainedNumber factors add up; a −80% factor plus perks could reach 0. |
| Workshop bonus paid on top of an unchanged withdrawal. | Withdrawing ×15 from the workshop would bankrupt it. |
| (RE41) 1.5.0: a human player's clan (Coop's *join clan* included) gets the game's companion limit × 5: 15 at clan tier 0, 5 more at every tier, 45 at tier 6, the perks' bonus multiplied too; a `ClanTierModel` decorator over `GetCompanionLimit`; AI clans keep vanilla. | The user asked to increase the companion limit "by 5x per level". Multiplying the whole limit makes it 5 times vanilla at every tier and makes each tier add 5 instead of 1, which fits both readings. The limit belongs to the clan, so it counts companions leading their own parties too, as in vanilla. |
| (RE42) 1.5.0: every start on the new-campaign screen can be picked (`economy.starts.unlock_all`); the screen's start list is answered "enabled", the game's unlock flags are never written, and the world-scenario and kingdom lists keep their conditions. | The user asked to unlock all sandbox starts, vassal and king included. The game applies the chosen start as usual and doesn't check the lock again. It only matters when a campaign is created, so it changes nothing in the running campaign, and in co-op it is the host's single-player screen only. |
