# Decisions

Choices made where the brief left room, with the reason. Newest at the bottom of each section.

## Platform and packaging

| # | Decision | Why |
|---|---|---|
| P1 | Build for **Bannerlord v1.5.7** (changeset 125802) and **Coop v0.1.8**. | The brief said v1.4.8 but asked to trust the installed game. Steam has 1.5.7 installed. Coop's current Workshop release v0.1.8 (21 Nov 2026) targets 1.5.7. The Coop copy on this PC is still v0.1.7 (built for 1.4.8), so Steam needs to update it. |
| P2 | Module Id `ScarcityAndSteel`, name "Scarcity & Steel", version v1.0.0. | Working title kept. |
| P3 | Load order: `<DependedModule Id="Coop" Optional="true"/>`. | Optional dependencies only order modules. We load after Coop when it is enabled and still work without it. The module manager doesn't support `LoadBeforeThis` / `DependedModuleMetadatas`. |
| P4 | Dependencies: Native, SandBoxCore and Sandbox (v1.5.7), plus optional StoryMode and CustomBattle. | These are official modules only. |
| P5 | Ship `0Harmony.dll` 2.4.2.0 (net472) from the Lib.Harmony 2.4.2 NuGet package. | Coop ships the same build from the same commit; its copy is only additionally Authenticode-signed. Tested on the .NET Framework CLR: once Coop's copy is loaded, our assembly binds to it, so there is only ever one Harmony in the process. Without Coop, ours is used. Licence notice is in THIRD-PARTY-NOTICES.txt. |
| P6 | Binaries go in both `bin\Win64_Shipping_Client` and `bin\Win64_Shipping_Server`. | The Coop dedicated server runs its own engine copy, which may load modules from the server bin folder. |
| P7 | Projects: Core (netstandard2.0, no game refs), the mod (net472, refs to the installed game DLLs, `Private=false`), tests (net8.0, xunit). | Pure maths can be tested without the game and is portable to the .NET Core server. The mod is compiled against exactly the installed assemblies. |
| P8 | Decompiling: ildasm (Windows SDK) and a reflection dumper instead of ILSpy. | Installing ilspycmd was refused by the environment's safety check, so I used the tools already installed. |

## Settings and co-op architecture

| # | Decision | Why |
|---|---|---|
| S1 | Settings live in a catalogue in Core. Each value has a key, label, help text, type, default (the spec value) and range. | One list drives the INI file, the console, the settings screen and the docs. |
| S2 | Local defaults go in `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini`. It is rewritten on start so it always lists every setting with its description. | The file is easy to edit by hand and needs no extra mod (no MCM). |
| S3 | Every campaign stores its own copy of the settings in the save, as one string. In co-op the server creates or loads the campaign, and clients get the server's save on join. So the **host's settings are authoritative**. | No network code is needed, and settings can't diverge between players. |
| S4 | Mismatch display: on joining, every player sees the settings fingerprint. A co-op client is also told, in yellow, how many values differ from its own local defaults. Clients can't edit campaign settings. | Covers the brief's "host authoritative or mismatch shown clearly" requirement. Both apply. |
| S5 | Keys missing from a save or file take the catalogue default, never a local file. | Every machine resolves the same text to the same values. |
| S6 | Toggles are read at run time. Patches and models are always installed and check their toggle. | Switching a feature off works instantly and identically on all machines. |
| S7 | A feature that throws is logged and reported once on screen, but never switched off automatically. | Disabling it on one machine only would make co-op machines diverge. The player switches it off deliberately in the settings. |
| S8 | Roles: single-player and the Coop server are the "authority" and change campaign state. Coop clients only read. Models and mission rules are deterministic and run on every machine. | This matches Coop's design: the server simulates, AutoSync replicates vanilla API calls, and battles run on the mission host and owning clients. |
| S9 | Save data uses strings and primitives only, under versioned keys. No custom saveable types. | Saves still load if the mod is removed. |
| S10 | Our log is `ScarcityAndSteel_<role>.log` in `C:\ProgramData\Mount and Blade II Bannerlord\logs` (the folder the brief names), with a fallback to Documents. Errors are also written to the game's rgl log. | One file per role makes host/client comparison easy. |

## Feature defaults chosen where the spec gave no number

| # | Decision | Why |
|---|---|---|
| F1 | An empty volunteer slot refills in **84 days** on average (one in-game year; was 63 days until 1.1.0). | The second feature list: "set the default replenish rate for recruits to be 1 in game year". |
| F2 | Recruiting rights: free at relation ≥ 10. Between −10 and 10 rights cost a fee of 100% of the recruit's price, paid to the settlement's lord. Below −10, or at war, rights are refused. Players need clan tier 2. | "Good relations, or pays them". The thresholds sit near vanilla's friend/enemy bands. |
| F3 | Tavern mercenaries: ×0.25 chance to appear and ×0.5 group size. | "Much rarer than vanilla", while still the player's main early source of troops. |
| F4 | Army templates: a dash in the spec's table means 0%. Each AI clan uses one of its culture's two templates, chosen by a stable hash of the clan id. Battle tactics use the template closest to the army's actual make-up. | Deterministic on every machine, and a lord's doctrine stays the same between sessions. |
| F5 | AI lords keep the large party limit as a hard cap but **judge their strength against the vanilla limit**. A Harmony postfix on `MobileParty.PartySizeRatio` reports members ÷ (limit − the mod's extra tier bonus) for AI lord parties. The troops they share with their own garrisons follow the vanilla size too: v1.5.7 splits a lord's and a garrison's troops in proportion to their "ideal sizes", and an AI lord's ideal is capped at its vanilla limit. Their wish to visit a fief for troops is scaled the same way. So is their army-template fill (the point where they start preferring recruits that suit their template), so template recruiting applies at normal party sizes. Players' parties and co-op players' parties are untouched. Setting `party.size.ai_vanilla_judgement`, on by default. | With limits of 1,391 or 3,250, a normal 150-troop lord reads as 5–10% full. The army code needs the founder and every called lord above `AIMobilePartySizeRatioToCallToArmy`, so no armies (and no sieges) would form. Lords would also keep running home to refill, and would strip each garrison to its floor (125 in a town, 75 in a castle) on their first visit: the first 30-day soak lost 23% of all garrison troops on day 1. Under the no-spawn rule those troops never come back. Lords still recruit, take prisoners and hire mercenaries up to the large limit, because that code reads the limit directly. Patching the getter also covers Coop's own copies of the army code, which read the same property. |

## Per-feature decisions

Short versions of the decisions recorded in the area notes, which give the full reasons:
RE = [recruitment-economy](docs/features/recruitment-economy.md), CA = [campaign-ai](docs/features/campaign-ai.md),
AT = [armour-ammo-tactics](docs/features/armour-ammo-tactics.md), CU = [culture](docs/features/culture.md),
CV = [cavalry](docs/features/cavalry.md), SK = [skills-ui](docs/features/skills-ui.md). CO rows are about co-op
set-up, settings, testing and the docs. From the second feature list (version 1.1.0): GV =
[governance](docs/features/governance.md), FD = [food](docs/features/food.md), WD =
[diplomacy](docs/features/diplomacy.md), SG = [siege](docs/features/siege.md), TW = [towns](docs/features/towns.md).

| # | Decision | Why |
|---|---|---|
| RE1 | Refill factor = vanilla's mean expected days over a notable's 6 slots (per realm) ÷ the setting. | The average equals the setting in every realm, and vanilla's slot order stays. |
| RE2 | Scale only the fill roll of an empty slot; upgrade rolls stay vanilla. | The spec is about replenishment. |
| RE3 | No-spawn and party-size changes start once `Campaign.GameStarted` is true. | Starting armies, initial volunteers and the initial top-up stay vanilla. |
| RE4 | Patrol parties stay vanilla. | They are a settlement defence bought with a building, closer to militia than to lord armies. |
| RE5 | No cap on the troops lords take from their own garrisons. | Vanilla already keeps a garrison minimum; a cap would make rebuilding harder. (F5 later sizes the lord's share.) |
| RE6 | Mercenary rarity through the fresh-group chance and size, not `RegularMercenariesSpawnChance`. | That model value only picks the troop line, not whether a group exists. |
| RE7 | Ownership beats the clan-tier gate. | The user settled that a clan always has rights at its own settlements. |
| RE8 | The partner policy applies only between human players; AI lords asking a player use the relation rule. | The spec's partner rule is about the other human player. |
| RE9 | The rights fee is part of the recruit price. It reaches the lord through the troop-recruited event (AI), the recruit screen (single-player) and a prefix and postfix around Coop's server-side purchase (co-op players). | The real price shows everywhere, and Coop's server charges it without new messages. |
| RE10 | The co-op fee pass-through replays Coop's checks before the purchase and pays only if the buyer's gold dropped. | The purchase empties the slots, and the gold drop is the only sign that Coop committed. |
| RE11 | Answers between the two players travel over Coop's direct chat: readable text plus a short machine tag, which both chat boxes hide. | Coop has no generic client-to-server channel for mods; its chat is routed by the server, reaches exactly the two players and stays readable for them. |
| RE12 | The server checks, records and stamps each answer (`:d{day}`) before Coop delivers it; clients record only stamped answers. | One authority: a modified client can't forge an answer, and without the server hook nothing is recorded anywhere, so machines can't disagree. |
| RE13 | A fief answer beats the all-fiefs answer; a new all-fiefs answer replaces the earlier fief answers to that player. | The latest answer wins without the owner cleaning up old ones. |
| RE14 | The owner's answer beats relation and policy, but not own clan, clan tier or war. | It replaces only the partner policy and keeps the rule order. |
| RE15 | The pop-up offers grant here, grant at all fiefs and refuse here; refuse-all and withdraw are in the fief menu and typed commands only. | The three requested choices, with less risk of a misclick refusing everything. |
| RE16 | Answers are recorded only when Coop delivers the message (both players connected). | The two tables never disagree; the policy covers the offline case. |
| RE17 | Requests wait for the campaign map before the pop-up opens; closing it changes nothing. | Never interrupts a battle or conversation, and nobody waits meanwhile. |
| RE18 | No rights fee inside upgrade costs, ransom values and garrison auto-recruitment. | Vanilla uses recruit prices as a yardstick there. |
| RE19 | Ransom and escape changes for lords only; players' own captivity stays vanilla. | The spec names lords, and a long captivity would stall a two-player campaign. |
| RE20 | Party size follows a geometric curve from 20 to the setting; perks and Steward stay additive; members get a 0.6 share. | Grows at every tier, exact at the top, close to vanilla early, vanilla's member ratio. |
| RE21 | Wages scale the party's total, not each troop's wage. | ×0.2 of small whole-number wages would round most troops to 0. |
| RE22 | Multipliers are added as `base × (mult − 1)`, not with `AddFactor`. | ExplainedNumber factors add up; −80% plus perks could reach 0. |
| RE23 | The workshop bonus is paid on top of an unchanged withdrawal. | Withdrawing ×15 from the workshop would bankrupt it. |
| RE24 | Withdrawing one fief's answer removes only that fief's own answer; an all-fiefs answer still applies there, and the withdraw message says which answer now applies. | Fits RE13: the owner can drop an exception without losing the general answer. |
| RE25 | Each of the game's 6 volunteer slots becomes a group of 5 (30 per notable): a slot refills with its group's chance, and relation and perks open whole groups. The notables' own slot arrays grow to 30 on every machine. | "Five times more recruits"; Coop sends a notable's whole slot array and checks purchases only against its length, so equal arrays need no network or save code. A save still loads without the mod. |
| RE26 | AI lords may take up to 5 recruits per notable each time they recruit. | The game allows one per notable per visit, which would leave most of the bigger pool unused. |
| RE27 | The recruitment screen is the mod's own copy of the game's, with a 10-column grid at two-thirds size; with 6 slots the game's screen is used. | 30 recruits at the game's size would need five rows per notable. |
| RE28 | Tavern mercenaries as common and as many as in the game, at 3× the price for everyone. | The user: "more common, but 3x more recruitment costs". |
| RE29 | Bug #1: a refused *Recruit troops* is disabled and says why; a locked recruit's hint gives our reason. The clan tier 2 rule stays. | The game ignored our disable flag and printed its relation hint with a meaningless "You need 0". Tier 2 was in the first feature list; `recruit.rights.player_min_tier` 0 removes it. |
| RE30 | Keys whose default changed were renamed (`appear_chance`, `size_mult`, `days_per_slot`). | Saves and the ini keep every key's value, so a new default only reaches players under a new name. |
| CA1 | An appended `CampaignEventReceiver`, not a behaviour listener. | It runs after every vanilla behaviour has scored, so it sees every option. |
| CA2 | Only reweight scores or add options; no Harmony patches. | Vanilla's selection, army logic and `SetPartyAiAction` stay in charge, and Coop already replicates their effects. |
| CA3 | "Safe" means no enemy forces near, not distance from the border. | A front line needs lone lords at the border. |
| CA4 | Compare forces: own plus friendly troops against enemy troops. | A careful commander fights only where he isn't outnumbered; company counts by destination, so lords converge. |
| CA5 | Healthy troops count for the small-party threshold. | Wounded men don't fight. |
| CA6 | Rules apply in wartime only, and only to kingdoms. | The spec is about war; peacetime and minor factions stay vanilla. |
| CA7 | Boosted and added options are capped just below the best army-gathering option. | The spec's "unless gathering into an army"; penalties still apply. |
| CA8 | Army leaders and members are never judged. | Vanilla disbands an army whose leader picks a non-army option, and the army steers its members. |
| CA9 | Small parties follow an army by escorting it, without joining. | The spec's "even without formally joining it"; escorting is vanilla behaviour that Coop syncs, with no cohesion or influence cost. |
| CA10 | Regroup weight 0.9, below the follow weight 1.2. | Regrouping competes with retreating into a town; the penalties already push lords away from danger. |
| CA11 | No regrouping from inside a town or castle. | Walls are safer than the road. |
| CA12 | Lords follow only parties seen thinking for themselves in the last 24 hours. | The only vanilla-visible way to keep Coop players' parties out on the server without referencing Coop. |
| CA13 | An hourly, double-buffered map snapshot. | Linear scans without allocations per think, and readers always see a complete snapshot. |
| CA14 | Settings are read as an immutable snapshot, refreshed when the settings object changes. | Changes apply at the next think without re-reading 18 keys per party. |
| CA15 | Errors are rate-limited (5 logged, the rest counted). | One bad party must not flood the log. |
| CA16 | Visits to towns and castles are not judged. | They are resupply trips behind walls, and the spec lets lords split up to resupply. |
| AT1 | The armour curve is a monotone cubic (PCHIP) through five editable anchors, linear above 57. | Hits the spec's anchors exactly, never decreases, no overshoot, and the gap grows with tier. |
| AT2 | The same curve maps head, leg and arm values. | One rule for every defence value, so full kits gain consistently. |
| AT3 | Item tiers stay vanilla. | The buff must not move prices, loot quality or troop equipment. |
| AT4 | Horse harness is off by default (`armour.horse`). | The spec is about soldiers' armour; horses are a separate balance question. |
| AT5 | Ammunition Supplies is a real trade item in the party inventory. | Buying, restocking, weight and looting work through vanilla systems, and Coop already replicates item rosters. |
| AT6 | Supplies are per party, not pooled across an army. | The crates sit in each lord's own inventory, where they are bought. |
| AT7 | Heroes keep their own ammunition. | The spec targets ranged troops; the player controls his own quiver. |
| AT8 | A win gives back a share of the spent ammunition; a loss or retreat gives nothing. | The spec's "partly replenished". |
| AT9 | Shots are counted in the player's single-player battles and estimated everywhere else. | Exact where the mission is visible, deterministic everywhere. |
| AT10 | Parties without supplies carry 100%. | Bandits, caravans and garrisons have no logistics in the spec; a setting allows less. |
| AT11 | Starting supplies are given once per campaign, with a flag in the save. | Existing saves work, and lords start equipped. |
| AT12 | A prefix skips the crates in AI lords' loot sales, instead of buying them back. | AI lords don't lose money on every town visit. |
| AT13 | The battle plan is the commander culture's template closest to the army on the field. | Follows the culture templates and copes with armies that differ from theirs. |
| AT14 | A fixed plan weight (5) and a fallback ratio, instead of patching the vanilla decision code. | No Harmony patch, vanilla retreat still works, and tactics stay deterministic. |
| AT15 | Battle plans in field battles only. | Siege and naval battles use dedicated vanilla team AIs. |
| AT16 | Cautious advance and shield-wall shape use the vanilla advance behaviour. | The formation shape is left to vanilla. |
| CU1 | The culture mixture uses whole parts per million, largest-remainder rounding, a fixed order and no randomness. | Bit-identical replay on every machine; shares always add up to exactly 100%. |
| CU2 | Every machine replays the mixture instead of receiving it. | Coop has no channel for our data, and every input is already synchronised. |
| CU3 | A neighbour radiates its share squared. | A settlement strongly of one culture radiates more of it. |
| CU4 | The realm's pull grows without limit with tenure, and tenure belongs to the realm's culture. | The realm gets there in the end; same-culture transfers keep the clock; a contested border never accumulates. |
| CU5 | 840 days of tenure at the start for land held by its own culture's realm, 0 for foreign-held land. | The starting map stays stable, and foreign-held land behaves like a recent conquest. |
| CU6 | Notables convert at a 0.75-notable shortfall, one per settlement per day, least powerful first, ties by id. | The spec's "one by one, least powerful first", with hysteresis, deterministic. |
| CU7 | Recruits convert through the troop trees: same line, tier at most the same, closest role. | Works for any culture's trees without a hand-written table. |
| CU8 | `Settlement.Culture` follows the leading culture; architecture-like choices point back at the builders. | "The stones stay, the people change"; an exact tie keeps the current culture, so nothing flickers. |
| CU9 | Music and ambient sound follow the people. | They belong to who lives there; the scenes don't change. |
| CU10 | Vanilla features that compare a settlement's culture see the people's culture. | It is the culture the game shows; story-mode counts may shift. |
| CU11 | Conquest loyalty penalty = vanilla penalty × setting × (1 − the realm culture's share), in vanilla's "Owner Culture" line. | Follows the realm's share and falls a little each day, in one tooltip line. |
| CU12 | One template per clan through `ArmyTemplates.ChooseFor`; player clans excluded. | The spec; players build their own armies. |
| CU13 | A recruit counts as the role mix of what it becomes. | The spec: role from the troop tree. |
| CU14 | Take anything below a fill ratio, prefer at war, be strict in peace. | Scarce troops mean recruiting what you find, especially well below full size. |
| CU15 | Preference works by hiding unfitting slots for one recruiting call, restored before each recruit is applied and in a finalizer. | Vanilla's choice, prices, rights fees and Coop's sync run unchanged; clients never see a hidden slot. |
| CU16 | An upgrade branch is preferred only when it fills the gaps better by at least half a troop. | Otherwise the game's (or another mod's) choice stands. |
| CU17 | Recruit rarity: a per-culture noble share fitted to its templates, castle villages first, a hash per notable and day. | Changes the mix, never the number, and matches vanilla's one draw per notable per day. |
| CU18 | The volunteer patches run at high Harmony priority. | They run before Coop's postfixes, so its snapshots carry our changes. |
| CV1 | The cycle charge starts and stops on the formation's movement order only (Charge, or charge-to-target on foot). | The one signal shared by the player, the vanilla team AI and the battle plans, so we never fight their orders. |
| CV2 | An AI target change mid-cycle waits for the next re-charge. | Riders don't turn around each time the "closest formation" flips. |
| CV3 | Any formation that isn't cavalry or horse archers counts as infantry for cycle charges. | The aim is riding through men on foot. |
| CV4 | Only riders with a couchable lance cycle, and a formation needs at least 3. | A lone lancer cycling looks silly and achieves nothing. |
| CV5 | Riders ride through without the no-attack flag; pushing riders use it. | They strike in passing; pushers must get out, not fight. |
| CV6 | Riders furthest ahead take the deepest re-form slots. | Later arrivals don't cross them. |
| CV7 | Gallop lifts the game's speed limit (postfix) instead of scripting movement. | Riders keep the game's charge behaviour and targeting. |
| CV8 | Charge impact is multiplied by factor², ramping in with speed. | Impact grows with speed squared, and slow bumps stay unchanged. |
| CV9 | When on, weight and speed replace the damage-based knockdown test. | Damage stays unchanged, so only this lets heavy riders bowl men over when slowed. |
| CV10 | Thrown weapons don't get the horse-damage missile multiplier. | The spec names arrows and bolts. |
| CV11 | Polearm hits count when thrust, piercing or passive (couched or braced); swung cuts do normal damage. | Matches spears, pikes and lances as the spec describes them. |
| CV12 | Circle formation counts as square for charge fear. | It is the same anti-cavalry arrangement. |
| CV13 | Charge fear is a short scripted run, not the game's retreat or rout. | Rout affects morale and battle results, which the spec rules out. |
| CV14 | The cavalry AI runs at 10 Hz per formation with reusable buffers and cached delegates. | No allocation per frame or per tick. |
| SK1 | The skill pool is the XP above each skill's level in vanilla's own storage. | Coop syncs it, and saves need nothing new. |
| SK2 | Pooled heroes never level by themselves (`GetSkillLevelChange` = 0). | Levels come only from spending, so XP is really shared. |
| SK3 | Spending writes through `SetSkillXp` and `ChangeSkillLevelFromXpChange`. | The exact calls vanilla uses for a level-up, for sync and notifications. |
| SK4 | ×4 applies to skill XP; character-level XP stays vanilla. | Focus and attribute pacing stay unchanged. |
| SK5 | "+N levels" grants are neither boosted nor paid from the pool. | They add the level's cost on top. |
| SK6 | Level cap 2332, continuing the vanilla XP formula past 1024. | 2334 is the most an Int32 XP value can hold. |
| SK7 | No decay ignores the over-limit learning penalty for player clans only. | The learning limit itself is shown unchanged. |
| SK8 | Co-op manual spending rides Coop's chat: a hidden tag sent as a direct message without a recipient, handled and dropped by the server's router prefix. | No new network messages and no compile-time Coop reference; the other player never sees a request. |
| SK9 | A skill request tag is the whole message: one tag, ASCII ids, 1–100 levels. | It can't hide in normal chat and never parses as a recruiting-rights tag. |
| SK10 | The server decides from its own game state and spends with the single-player screen's calls; the client sends only ids and a count. | Sync, notifications and maths are identical to single-player. |
| SK11 | Answers are Coop's system lines to the sender; the screen refreshes from synced values; one request in flight per client. | The screen never shows numbers the server hasn't sent, and requests can't pile up. |
| SK12 | Automatic spending falls back to everyone whenever the server can't take requests. | No pool piles up unspendable; focus points steer it. |
| SK13 | Each player's own character is spent by hand by default; companions and family automatically. | The spec's "can be spent on any skill"; co-op players get the same split while requests work. |
| SK14 | Control-group presets are keyed by troop id (type and tier) and stored per campaign and hero on the local machine. | Co-op needs no sync. |
| SK15 | Presets apply after spawn and again when deployment ends, through the game's own "transfer troops" steps. | Orders and positions are copied into empty groups the way the game does it. |
| SK16 | Presets move only the player's own party's regular troops, and only when the player commands the battle. | Heroes, banner bearers and detached agents are left alone. |
| SK17 | The settings window is a Gauntlet layer over the current screen. | One code path for the main menu, map and party screen. |
| SK18 | Interface settings are personal and editable even on co-op clients. | Hotkeys must never depend on the host. |
| SK19 | The main-menu entry always stays. | So the settings screen can always be switched back on. |
| SK20 | The skill tree is a window over the map (like the settings window) that replaces the Skill pool window and, by default, the game's character screen (C, the character button, the navigation bar); *Classic view* opens the game's screen. | The user asked for a real tree with the pool mechanics. One code path with the settings window and nothing new for Coop to replicate; missions keep the game's screen. |
| SK21 | No attribute or focus effects for player-clan heroes: one flat learning rate, and the level cap as the learning limit. | The user: "There shouldn't be attribute points or anything." |
| SK22 | Victory XP into the pool on the authority: 400 per point of the defeated side's strength to each of the clan's heroes in the winning parties, 6,000 for a tournament win, 4,000 for a quest. | The user: "you should just get a lot of XP from doing stuff, like winning battles". The pool's XP is synchronised by Coop. |
| SK23 | Perk picks ride on the existing skill request protocol and are applied with the game's own `HeroDeveloper.AddPerk`. | Keeps the tested round trip; Coop already sends perk changes from the host to every player. |
| SK24 | `skills.pool.auto_pick` (the skill that earned it, or the best three) replaces `skills.pool.auto_mode`. | Focus points no longer mean anything. |
| GV1 | Approval is `Town.Loyalty`, shown as "Approval"; villages show their town's or castle's. | The game's screens, AI, taxes and rebellion already use it, Coop synchronises it, and nothing new is saved. |
| GV2 | Approval moves each day toward a target (10% of the gap up, 15% down, at most 5 points) instead of the game's daily pushes and drift. | Bounded and readable; every lasting influence is a part of the target, so nothing runs away. A fixed daily push from elsewhere would move the resting point about tenfold. |
| GV3 | Target: living conditions 46–78 by prosperity, food up to −40% of it when stores run low and −90% when starving, security, taxes by hardship, policies and the game's other effects at half, foreign rule up to −10. | The user: basic needs first, policies leniently, taxes only when they keep people from necessities, poorer towns less happy but never driven to constant rebellion. |
| GV4 | Unrest at or below 30, rebellion possible at or below 15 after 14 days in a row there (45/25 with the game's high-rebellion option); the rest is the game's own rebellion. | Rebellions only after sustained misery; the game's state, the meter and the warnings use the same lines. |
| GV5 | Per-fief tax 0–200% in 10% steps, by scaling the game's town tax and village tax ratio; AI lords step toward 60% when unhappy or hungry and 130% when content and fed. | A slider per fief without new saveable types; deterministic AI on the authority. |
| GV6 | Noble tax 0–10% (default 3%) of each vassal's positive daily gold change, through a saved ledger the ruling clan's tick empties. | "A very small share of the nobles' income"; clans tick at different moments, so a ledger moves exactly what was paid. |
| GV7 | One generic Governance window renders every package's sections (text, lines, meters, sliders, buttons). | Areas add sections without touching the window. |
| FD1 | Villages grow at least 60% of a fief's peacetime food; in peace no fief has less food than in the game itself: food is moved from the lands and market to the villages, never removed. | The user: villages are the agricultural base and losing them causes famine. A first version cut town food and left 12 of 53 towns short at the start (lead review). |
| FD2 | 7 food per 100 hearths by default (not 10). | A scarcity mod: with 10, 38 of 53 towns and every castle grew well above the game's food. With 7 the median town starts at the game's level. |
| FD3 | Under siege the market keeps only its own part. | A siege starves a town faster than in the game, which is how the patient siege AI (SG3) takes towns. |
| FD4 | Raid recovery −80% over 42 days; refugees 30% of the lost people, 2% settling a day; hoarding below 40 approval; requisition 80% for 10 approval every 30 days; meat spoils 10% a day. | The lead's design numbers for "several months", "a portion of the population", "low approval" and "spoils faster" (a year is 84 days). |
| FD5 | Custom food flows are planned by the authority after each town's tick and applied by the game's next tick through the food model. | Stocks change only through the game's own tick, which Coop already synchronises. |
| WD1 | Exhaustion from the game's own per-war statistics: town lost 25, castle 10, village looted 1, 1 per 1,000 casualties, 0.5 a week, −10 per fortification taken. | Saved by the game and synchronised by Coop, so every machine computes the same; town losses dominate so wars end with borders moved. |
| WD2 | Claims: the attacker claims the 2 enemy towns nearest its towns and castles, the defender 1; picked on the authority, delivered to players by query. | "Claims on bordering cities" without map regions, deterministic. |
| WD3 | Reunify the Empire by kingdom id (`empire`, `empire_w`, `empire_s`) on empire-built towns; no peace between them below 70, no alliances, back to war below 30 leftover exhaustion. | The user's civil war goal; robust to rulers changing. |
| WD4 | AI biases are added to the game's own peace and war scores in units of its decision threshold, and refusals go through "is peace suitable". | The game still makes every decision; one consent check covers AI proposals, votes and the peace permission. |
| WD5 | A player who started a war can propose peace; the AI won't offer it while that player's claims are untaken below 60. | Models can't tell machines' players apart; the game's peace permission checks the other side's consent only. |
| WD6 | AI war goals: sieges of claimed towns ×1.5, raids ×1.3, defending own claimed towns ×1.4, unclaimed targets over a day from home ×0.6. | The user: war goals direct the AI and avoid overextension, on offence and defence. |
| SG1 | Regular defenders in an assault get ×2 health at agent build on every machine; defending heroes take half damage instead. | Health set before Coop copies it is the same everywhere; heroes' health is written back to the campaign. |
| SG2 | Defenders deal ×2 damage, applied after armour and cavalry rules; walls, gates, engines and shields unchanged. | "Twice as strong against an attacker unit"; the request is about units against units. |
| SG3 | Auto-resolve runs an assault as a field battle against twice the defenders, replacing the game's wall bonus. | An even fight at exactly 2:1 for every army size (1,000 simulated battles per case); adding the walls on top would overshoot. |
| SG4 | The AI assaults only at twice the defenders' strength with a ram, tower or breach; a Postfix that can only say no. | Engines and starvation matter, as the user described; Coop's own replacement of the check keeps working. |
| SG5 | Players' heroes draw ammunition from the supply crates first; fractions of a crate carry over per party. | Bug #2: javelins refilled for free. A hero's full load costs about 4 denars. |
| TW1 | Tournaments in every town: start chance 1, no early end; besieged and revolting towns keep the game's none. | "Running constantly" with the game's 15-day tournaments; Coop broadcasts the host's tournaments. |
| TW2 | Development = building levels completed beyond each building's start level, on the map's names. | A fresh castle reads [0]; built from synchronised building levels. |
| TW3 | Culture leaves the map's names by default for the Governance window and the Manage town screen. | The user asked; the setting stays for players who liked it on the map. |
| CO1 | Co-op checks move to the first two-player playtest ([PLAYTEST.md](PLAYTEST.md)). | Steam serves Coop v0.1.7, the build for game v1.4.8, to this PC's v1.5.7 install, so no co-op game can start here. |
| CO2 | (Replaced by CO3.) The docs told single-player players to switch Coop off. | With Coop enabled, every game except Coop's server ran this mod as a client, so the authority rules and skill spending didn't run. |
| CO3 | The mod counts a game as co-op only while a Coop session runs (Coop's session container is active) or in Coop's server process. With Coop enabled but no session, it runs as single-player. If it can't find Coop's session state, it falls back to the old rule (Coop enabled = co-op client). Switching Coop off is still recommended for pure single-player play. | Coop's host screen lists only existing Sandbox saves, so the host creates the campaign in single-player first, and the old rule left the mod inert there. Coop's own patches are active whenever Coop is enabled (corrected in CO9: they start with a session). |
| CO4 | A co-op campaign's settings are changed by loading it in single-player, changing them and saving; the read-only note on clients says so. New campaigns take the main-menu settings or `settings.ini`. | No network code is needed, and CO3 makes that single-player session editable. |
| CO5 | The yellow "value(s) differ" count on co-op clients ignores the personal Interface settings (`ui.*`). | They are personal by design (SK18), so a different hotkey isn't a mismatch. |
| CO6 | The mod's hooks into Coop (the chat router, chat receive and initialize, the chat box, the recruitment purchase) are patched in every game that has Coop loaded, and each one checks the role when it runs. A Harmony `Prepare()` gate never reads the session role; a unit test (PatchGateTests) enforces this. | Harmony applies patches once, when the module loads, before anyone can host or join, so the role is still single-player then. CO3 first gated these hooks on a running session, which would have left them off in both players' games for the whole run. `check-patches.ps1 -CoopBin` caught it. |
| CO7 | The log file's role (S10) is chosen when the module loads, from whether Coop is enabled: `client` for every player's game with Coop enabled, `server` for Coop's server process, `local` without Coop. | The name can't follow a role that changes later, when a player hosts or joins. Under CO3 it had become `local` for both players' games, which the playtest instructions don't expect, and the host's PC still needs separate files for its server and its own game. |
| CO8 | Coop v0.1.8's GitHub release was downloaded, checked outside the game with `tools/dev/check-coop.ps1`, and then, at the user's request, installed by hand into the game's `Modules\Coop` folder after they unsubscribed from Coop's Workshop item. | Steam serves this install Coop v0.1.7, the build for game v1.4.8. The brief rules out writing into the game's folder unless the user says so; the user chose the hand install over waiting for Steam. Unsubscribing first leaves a single module with the Id `Coop`. |
| CO9 | The docs still advise switching Coop off for single-player play, now because Coop's game patches stay active from the first host or join until the game closes. `tools\autotest.ps1 -WithCoop` tests a game with Coop loaded and no session. | Coop v0.1.8 applies its game patches only when a session starts and its unpatching is switched off (source), and the in-game test with Coop loaded and no session ran normally. CO3's reason, that Coop's patches are active whenever it is enabled, was wrong. |
| CO10 | New player choices (tax sliders, decrees, slaughter, perk picks) and the authority's own state for windows travel through one channel, `SnsNet`: requests from a player's game to the authority, and queries the authority answers. In co-op they ride on Coop's chat as hidden tagged lines (`[snsnet:...]`, at most 256 characters, long answers split), the same route the recruiting-rights answers and skill pool requests already take. There is no push from the server: players' games have the state from the save they loaded on joining, plus their queries' answers. | Coop has no channel for a mod's data (DEV_GUIDE 5); its chat is the only path both ways. One channel with one tested message format instead of a new protocol per feature. Pushing every change to every player would mean many lines over the chat; windows ask when they open instead. |

## Co-op setup (ScarcityAndSteel-Setup.exe)

Added at the user's request: one file both players run to check, fix and start the game for co-op.

| # | Decision | Why |
|---|---|---|
| ST1 | A console exe for .NET Framework 4.7.2 (`src/ScarcityAndSteel.Setup`) that carries the module inside it as a zip. The host sends the friend the same file. | One file to send. Windows 10 and 11 include .NET Framework 4.8, so nothing needs installing. |
| ST2 | Setup starts `bin\Win64_Shipping_Client\Bannerlord.exe` itself with `/singleplayer _MODULES_*Native*SandBoxCore*Sandbox*StoryMode*CustomBattle*Coop*ScarcityAndSteel*_MODULES_` and never edits the launcher's settings. | Coop needs the same modules in the same order on both PCs, and the launcher's list on this PC still ticks 35 mods from game v1.4.8. The game finds Steam through `steam_appid.txt` in that folder: a test launch logged Coop's "Steam integration active". Leaving `LauncherData.xml` alone keeps each player's single-player list. |
| ST3 | Coop is pinned to v0.1.8 from the Coop team's GitHub release. Setup carries the zip's size and SHA-256 and the SHA-256 of each of its 88 files; an installed `Modules\Coop` passes only if every file matches. | Steam can serve a Coop build for another game version (CO1), and the per-file check also catches a partial or changed copy. Both PCs end up with identical Coop files. |
| ST4 | A Steam Workshop copy of Coop or Scarcity & Steel is a TODO for the player: setup opens its Workshop page and waits for them to unsubscribe. It never deletes Workshop content. | The game would find two modules with the same Id. Steam owns the Workshop folder and would put back what setup deleted. |
| ST5 | Setup replaces `Modules\Coop` and `Modules\ScarcityAndSteel` as whole folders. First, as the player, it copies the old folder to `%LOCALAPPDATA%\ScarcityAndSteelSetup\backup\<time>`. It unpacks the new one into its work folder `Modules\.sns-setup-temp` and checks every file there, then swaps by renaming: the old folder moves into the work folder, the new one takes its name, and the old one is deleted. If the new one can't move in, the old one moves back. The next run deletes whatever an interrupted run left in the work folder. Setup leaves a module folder that is a link alone (a STOP) and doesn't follow links inside one. | A half-copied module is worse than an old one, and a rename is one step. Windows won't rename a folder while a file in it is open, so a locked file stops the swap before anything changes; deleting file by file would stop half-way. A program running from the folder doesn't stop a rename, so setup also holds every fix back while the game or one of its tools runs. The work folder is in `Modules`, so it is on the same drive with the same rights, and it has no `SubModule.xml`, so the game doesn't take it for a module: a test launch with a dummy module inside it loaded only the seven modules. Backups outside the game folder aren't seen by the game. Following a link inside a module folder could read or change files elsewhere, or loop. |
| ST6 | When `Modules` isn't writable (a game under Program Files), setup downloads Coop and makes the backups as the player, then starts a copy of itself through Windows' administrator prompt. That copy is given the game, Steam and data folders and the download, checks again, changes nothing if that check stops, and only installs and unblocks. Setup never starts Steam or the game as administrator: when it runs as administrator, it says so and leaves both to the player. | The game should run as the player, as it does from Steam, and a Steam started as administrator would start the game that way. The administrator may be another Windows account, which wouldn't find this player's Steam, downloads or backups. |
| ST7 | Setup shows a **mod build**: the first 8 hex digits of the SHA-256 of its module's file list. Builds no longer stamp the git commit into the assemblies (`IncludeSourceRevisionInInformationalVersion` false in Directory.Build.props). | The version number (v1.0.0) stays the same between builds, so players need another way to see they run the same files. With the stamp, every commit changed the DLLs even when the code hadn't changed. |
| ST8 | For the "server", setup prints the host's steps instead of starting one. | Coop v0.1.8 starts its server from the game's Host Co-op Sandbox, with the save and visibility the host picks there. |
| ST9 | `tools/deploy.ps1` also replaces a module folder setup installed (marker `.sns-setup`). | On this PC, dev deploys and setup installs take turns in the same folder. |
| ST10 | The administrator step trusts the player's own folders, as any installer started from Downloads does. Within that, it doesn't widen what the prompt allows: it writes only inside the game's `Modules` folder (and refuses a `Modules` that is a link), plus its own log in the player's setup folder; it follows no links; and it reads the Coop zip into memory and checks the SHA-256 there, so the files it unpacks are the bytes it checked. | Something already running as the player could change setup itself before the prompt, so setup can't defend against that. What it can control is that answering the prompt changes nothing but the two module folders. |
| ST11 | Setup stops when the game folder has no `bin\Win64_Shipping_Client\steam_api64.dll`, and suggests verifying the game's files in Steam. | Co-op here goes through Steam: Coop v0.1.8 hosts and joins through Steam lobbies (COMPATIBILITY), and setup finds the game through Steam's library list. That file is the game's link to Steam. |
| ST12 | One setup at a time: a second copy says another one is running and stops. It is a `Local\ScarcityAndSteelSetup` mutex, which the administrator step doesn't take because its first copy holds it. | Two copies would share the download and backup folders and could replace the same module folder together. |
| ST13 | Players get Scarcity & Steel only through `ScarcityAndSteel-Setup.exe`: no Steam Workshop upload and no GitHub release (the user's decision, 2026-12-08, replacing the brief's Friends Only upload). Every change to the mod raises its version (`ModuleVersion` in Directory.Build.props and `<Version>` in SubModule.xml, 1.0.1, 1.0.2 and so on; a unit test keeps the two equal), and every change ends with a solution build, so `artifacts\setup\ScarcityAndSteel-Setup.exe` always carries the latest mod. The host sends the friend each new exe. | When a player joins, Coop compares the full version of every unofficial module, its last number included, and refuses a mismatch with "Wrong version of module … Server uses …, client uses …" (v0.1.8 source, `ModuleValidator`). So a friend on an older setup gets a clear message instead of playing with different code. Setup's "mod build" alone shows the difference only to someone who compares it. |
