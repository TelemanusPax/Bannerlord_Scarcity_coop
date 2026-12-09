# Compatibility and co-op notes

What Scarcity & Steel needs, where each feature runs, how its state reaches both players in co-op, what it stores in
the save, and how much co-op risk each part carries. The features themselves are described in
[README.md](README.md); every setting is listed in [docs/SETTINGS.md](docs/SETTINGS.md).

## Testing status

**Co-op has not been tested.** Steam serves Coop v0.1.7, the build for game v1.4.8, to the development PC's v1.5.7
install. Coop v0.1.8 was installed there by hand from its GitHub release on 2026-12-08. With it loaded, the mod
passed the automated in-game test, but no co-op game has been played yet. Every co-op statement on this page comes from reading Coop v0.1.8's source. The mod's hooks into Coop
were also checked outside the game against the DLLs of Coop v0.1.8, the build for v1.5.7, and of Steam's v0.1.7
(table below). The co-op checks move to the first two-player playtest: [PLAYTEST.md](PLAYTEST.md).

| Check | Status |
|---|---|
| Builds against the installed v1.5.7 game; unit tests of the pure maths | Done |
| Single-player soak: 30 in-game days at fast speed plus 3 field battles, automated, without Coop (code as of commit aae68ed, before co-op skill-pool spending by hand was added) | Passed: 0 mod errors, all 35 Harmony patch classes applied, no exceptions in the game's log |
| A shorter soak on build 0ea74b4 (7 days, 1 battle, after the co-op skill-pool change) | Passed: 0 errors, all 35 Harmony patch classes applied, the battle won with 0 mission errors, no exceptions in the game's log, no warnings in the mod's log; all 30 features loaded |
| Soak on build 8df7189, with the fixes made after that soak (Coop session detection, template fill against the vanilla limit, players' ransom, the settings notes, the partner-rights withdraw message): 30 in-game days plus 1 field battle, without Coop | Passed: 0 mod errors, all 35 Harmony patch classes applied, the battle won with 0 mission errors, no exceptions in the game's log, no warnings in the mod's log |
| The Coop session check on its own | Needs Coop, so it can't run in a game here. Checked outside the game against the GameInterface.dll of Coop v0.1.7 and v0.1.8: the check is found; with no session it reads false, with a session container set it reads true, and after Coop clears the container false again. |
| The mod's hooks into Coop's own code, outside the game (`tools/dev/check-patches.ps1 -CoopBin`, Coop v0.1.7 loaded with no session, as a player's game stands when the mod loads) | Passed after a fix: all 35 Harmony patch classes applied. The 5 Coop-only ones bind to `ServerChatHandler.RouteMessage`, `ChatService.Initialize` and `Receive`, `ChatVM.ActionSend` and `TroopRosterInterface.HandleOnRecruitmentDone`. This check found that since 8df7189 these hooks waited for a running session when the mod loads, before anyone can host or join, so both players' games would have skipped them; fixed in the final build. |
| Coop v0.1.8, the build for game v1.5.7, outside the game (`tools/dev/check-coop.ps1`; the GitHub release, checksum-verified, checked unpacked in a scratch folder and again as installed in the game's Modules folder) | Passed, and the same against Steam's v0.1.7. Coop's 0Harmony is the same 2.4.2 build as ours. Every Coop member the mod looks up by reflection is found, the session check reads false / true / false, and all 35 Harmony patch classes apply. Coop patches 3,122 game methods. This mod patches 9 of them too (volunteers and the recruitment screen, garrison recruitment, rebellions, prisoner ransom value, party size ratio, the escape menu), and no prefix of ours on them can skip the original method, which would also skip Coop's changes inside it. |
| Build 8eed75e (readable partner-policy labels): 3 in-game days plus 1 field battle | Passed: 0 errors, all 35 Harmony patch classes applied, the battle won, no exceptions in the game's log; a settings.ini written with the old label (`RelationBased`) was read without a warning |
| Final build, staged for the Workshop (71fab18: Coop hooks patched whenever Coop is loaded, log name from Coop being enabled): 3 in-game days plus 1 field battle, without Coop | Passed: 0 errors and 0 warnings in the mod's log, all 35 Harmony patch classes applied, the battle won with 0 mission errors, no exceptions in the game's log |
| The same build with Coop v0.1.8 loaded and no session, as each player's game stands before hosting or joining (`tools\autotest.ps1 -WithCoop`): 1 in-game day, then 3 days plus 1 field battle | Passed both: 0 errors and 0 warnings in `ScarcityAndSteel_client.log`, role local with Coop enabled, all 35 Harmony patch classes applied through Coop's copy of 0Harmony, the battle won with 0 mission errors and all four mission logics attached, no exceptions in the game's log. Coop applies its game patches only when a session starts, so this covers running alongside Coop, not Coop's patches (checked outside the game, rows above). |
| Battles in a live mission | The soak's 3 battles against looters (341 men against 256, lancers included) were all won, with 0 errors in the missions; the ammunition, cavalry, control-group and tactics mission logics were attached. How armour, charges, cavalry AI and battle plans look in play is still to be checked by eye. |
| Saving and loading a campaign with the mod, and removing it from a save | Not tested in game (the automated test never saves) |
| Settings screen, Skill pool screen and control-group editor | Not tested in game (the automated test doesn't open them) |
| Co-op (two players), including everything sent over Coop's chat (recruiting rights between players, skill-pool spending by hand) | Not tested; first playtest |

What the 30-day soak showed about the campaign (start → day 30): lord parties 200 → 173, troops in lord parties
23,265 → 11,893, garrisons 21,014 → 19,447 troops, volunteers waiting at notables 1,803 → 1,296. Kingdoms formed 4
armies (43 lord parties in armies), and 12 towns and castles changed owner, 6 of them by siege. Attrition is steep
by design, because AI lords get no free troops. Whether it is too steep for a long campaign is a playtest question.

## Requirements

- **Game:** Mount & Blade II: Bannerlord **v1.5.7** (Steam) on every machine.
- **Coop:** Bannerlord Coop **v0.1.8**, needed only for co-op. Coop v0.1.7 and older are built for game v1.4.8.
  If Steam gives you v0.1.7, the [co-op setup](README.md#co-op-setup) installs v0.1.8 from the Coop team's GitHub
  release; [PLAYTEST.md](PLAYTEST.md#before-the-session) also says how to do it by hand.
- **Official modules only.** Required: Native, SandBoxCore and Sandbox. Optional: StoryMode and CustomBattle. The mod
  doesn't use ButterLib, UIExtenderEx or MCM. Coop itself recommends running no other mods, and so do we.
- **Turn off** War Sails (NavalDLC). Coop also refuses Birth and Aging Options (BirthAndDeath) and Fast Mode
  (FastMode), so turn those off on every machine as well.
- **Load order:** `SubModule.xml` declares Coop as an *optional* dependency. Optional dependencies only order
  modules, so the launcher always loads Scarcity & Steel after Coop when both are on, and on its own when Coop is
  off. A typical co-op list: `Native, SandBoxCore, Sandbox, StoryMode, CustomBattle, Coop, Scarcity & Steel`.
  Use the same modules, in the same order and with the same versions, on every machine: Coop refuses a player whose
  modules or module versions differ from the host's.
- **One Harmony:** the module ships one `0Harmony.dll` (2.4.2.0, net472), the same build Coop ships. When Coop is
  loaded first, our assembly binds to Coop's copy, so only one Harmony runs in the game. Without Coop, ours is used.
- **Single-player works with Coop enabled or not.** The mod counts a game as co-op only while a Coop session is
  running (a hosted or joined game), or in Coop's server process. With Coop enabled but no session, such as a plain
  single-player campaign or the one the host creates for hosting (see [Hosting](#hosting)), the mod runs as
  ordinary single-player: every rule is on and the campaign settings can be edited. If a future Coop version
  renames the session state the mod looks for, it falls back to the old rule: with Coop enabled, every game except
  Coop's server counts as a co-op client, so a single-player campaign would have the *authority* rules below off,
  its skill pools unspent and its settings read-only. The check was verified outside the game against Coop v0.1.7's
  and v0.1.8's GameInterface.dll (no session reads false, an active session true) but hasn't run in a live co-op session yet. For pure
  single-player play, switching Coop off is still recommended. Coop v0.1.8 applies its game patches only when you
  host or join, and keeps them until the game closes. A campaign started before that plays normally (the automated
  test with Coop loaded passed), but one started after a co-op session runs under Coop's patches, so restart the
  game first.

## How to read the feature sections

Each feature has four items:

- **Where it runs**
  - *Every machine:* a deterministic rule (usually a game model). The server and each client compute the same answer
    from the same synchronised game state and the campaign's settings.
  - *Authority:* single-player, or the Coop server only. It changes campaign state through the game's own code or
    vanilla calls.
  - *Mission:* in battle, the machine that simulates a soldier. In co-op the mission host (a player's game chosen by
    the server) runs the NPC parties' soldiers, and each player's game runs that player's own troops. Soldiers run
    elsewhere are "puppets" and are never steered.
  - *Local UI:* only on a machine with a player. It changes nothing on the server.
- **How state reaches both players:** the same rule on every machine; Coop's AutoSync of vanilla calls on the server
  (rosters, gold, volunteers, inventories, hero XP and skills, AI actions); the save, which every client receives
  from the server when it joins; a deterministic replay; or Coop's chat.
- **Save safety:** what is stored and under which key, and what happens if the mod is removed mid-campaign. The mod
  stores only plain strings and primitives under versioned keys, with no custom save types, so a save made with it
  still loads without it.
- **Co-op risk:** low, medium or high, and why.

## Summary

| Feature | Settings | Where it runs | Both players get the same state through | Saved | Co-op risk |
|---|---|---|---|---|---|
| Settings and fingerprint | all | every machine | the save (host's copy) | `sns_settings_v1` | Low |
| 1 Slow volunteer refill | `recruit.slow_refill.*` | every machine; refill on authority | Coop's volunteer sync | – | Low |
| 1 No AI troop spawning | `recruit.no_spawn.enabled` | every machine and authority | Coop's roster sync | – | Low |
| 1 Rare tavern mercenaries | `recruit.mercenaries.*` | authority | Coop's mercenary sync | – | Low |
| 1 Recruiting rights, fee, clan tier | `recruit.rights.*` | every machine; UI local; AI and fees on authority | same rule; gold via Coop | – | Medium |
| 1 Rights between the two players | `recruit.rights.partner_*` | both clients and the Coop server | Coop's direct chat, server-stamped | `sns_partner_rights_v1` | High (fails safe) |
| 2 Campaign AI | `ai.*` | authority | Coop's sync of vanilla AI actions | – | Low |
| 2 Ransom ×5 | `captivity.ransom.*` | every machine | same model; gold via Coop | – | Low |
| 2 Slower lord escapes | `captivity.escape.*` | authority | Coop's captivity sync | – | Low |
| 3 Ammunition supplies (map) | `ammo.*` | authority; item data everywhere | Coop's inventory sync | `sns_ammo_start_v1`, item `sns_ammunition_supplies` | Medium |
| 3 Ammunition carried in battle | `ammo.*` | mission | read from synced inventories | – | Medium |
| 4 Armour curve | `armour.*` | every machine | same settings everywhere | – | Low |
| 5 Army templates (recruiting, upgrades) | `army.templates.*` | authority | Coop's roster and volunteer sync | – | Medium |
| 5 Template recruit rarities | `army.rarity.*` | every machine (called on authority) | Coop's volunteer sync | – | Low |
| 5 Battle tactics | `tactics.*` | mission | battle sync | – | Medium |
| 6 Cavalry AI | `cav.gallop/lance/cycle/spread/push/follow/fear.*` | mission | battle sync | – | Medium |
| 6 Charge combat and horse damage | `cav.impact/knockdown/weight/horse_damage.*` | every machine (attacker's machine per hit) | Coop's blow transfer | – | Low |
| 7 Skills | `skills.*` | every machine; spending on authority (co-op: players' requests over Coop's chat) | Coop's hero XP and skill sync | – (vanilla data) | Medium |
| 8 Party size and AI judgement | `party.size.*` | every machine and authority | same model; Coop's roster sync | – | Low |
| 8 Wages, upgrades, workshops | `economy.*` | every machine | same model; gold via Coop | – | Low |
| 8 Control-group presets | `control_groups.*` | local UI and mission (own troops) | not shared (local files) | local files | Low |
| 9 Settlement culture | `culture.*` | every machine (replay); recruits on authority | deterministic replay | `sns_culture_v1` | Medium |
| Settings screen and hotkeys | `ui.*` | local UI | not shared (personal) | `settings.ini` | Low |

## Settings (all features)

- **Where it runs:** every machine reads the settings in force: the campaign's copy while a campaign runs, otherwise
  the local defaults in `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini`. The
  Interface settings (`ui.*`) are personal and always come from the local file.
- **How state reaches both players:** the campaign's copy is one string in the save. In co-op the server creates or
  loads the campaign, and every client receives the server's save when it joins, so **the host's settings apply to
  everyone**. Keys missing from a save take the catalogue default, never a local value, so every machine reads the
  same text the same way. On joining, every player sees the settings' fingerprint; a co-op client whose own local
  defaults differ also sees a yellow note with how many values differ. The personal Interface settings don't count
  there.
- **Save safety:** key `sns_settings_v1` (`key = value` lines). Without the mod the string is ignored. A save made
  before the mod was added uses the local defaults and stores them on the next save.
- **Co-op risk: Low.** Clients can't edit the campaign's settings (the settings screen is read-only there, except
  the personal Interface tab); its note tells the host how to change them. To change a co-op campaign's settings,
  the host loads the save in single-player (Coop can stay enabled), changes them (Esc → *Scarcity & Steel*, or
  Ctrl+F10 on the map), saves and hosts that save again; players get the new settings when they join. New campaigns
  take the local defaults (main menu → *Scarcity & Steel*, or `settings.ini`). Neither has been tried with a co-op
  save yet. A change made on the server during a session (`sns.set` in the server process) would reach clients only
  when they rejoin, and is untested; until then clients would compute tooltips and replays with the old values.

## 1. Recruitment scarcity

### Slow volunteer refill (`recruit.slow_refill.*`)

- **Where it runs:** every machine (a volunteer-model decorator, deterministic). The refill itself is the game's daily
  volunteer update, which in co-op runs only on the server.
- **How state reaches both players:** Coop syncs each notable's volunteer slots from the server.
- **Save safety:** nothing saved. Without the mod, slots refill at vanilla speed again.
- **Co-op risk: Low.**

### No troop spawning for lords, clans, kingdoms and garrisons (`recruit.no_spawn.enabled`)

- **Where it runs:** model decorators on every machine (a new or respawned lord party starts with only its lord, no
  free daily garrison troops, no troops for new vassals); patches on the authority (the rebels' garrison bonus,
  minor factions hiring "from the map", the troop a finished smithing order gives). Only after the campaign has
  started: starting armies and garrisons stay vanilla. Bandits, looters, deserters, caravans, villagers, militia,
  patrol parties and quest parties are unchanged, and lords still take troops from their own garrisons (see
  [Party size](#party-size-and-ai-judgement-partysize)).
- **How state reaches both players:** rosters change through the game's own code on the server; Coop replicates them.
- **Save safety:** nothing saved. Smaller armies and emptier garrisons stay as they are if the mod is removed.
- **Co-op risk: Low.**

### Rare tavern mercenaries (`recruit.mercenaries.*`)

- **Where it runs:** authority (a postfix inside the game's mercenary update, which Coop runs only on the server).
- **How state reaches both players:** Coop compares each town's mercenary stock around the daily update on the
  server and sends the changes, plus a snapshot when a player joins.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### Recruiting rights, the rights fee and the clan-tier gate (`recruit.rights.*`)

- **Where it runs:**
  - the rights rules and recruit prices: every machine, from synchronised state and that machine's copy of the
    answers between players (the server's copy decides the price Coop charges);
  - the disabled *Recruit troops* option and locked notable slots: local UI on the player's machine;
  - AI recruiting only where a lord holds rights, and AI travel scoring: authority;
  - the fee paid to the settlement's lord: authority. Single-player pays it from the recruit screen, AI purchases
    through the game's troop-recruited event, and co-op purchases through a prefix and postfix on Coop's
    server-side purchase (`TroopRosterInterface.HandleOnRecruitmentDone`, found by reflection).
- **How state reaches both players:** prices, menus and tooltips are computed on each machine from the same state.
  The lord's gold changes on the server through `GiveGoldAction`, which Coop replicates.
- **Save safety:** nothing saved apart from the answers between players (next section).
- **Co-op risk: Medium.** The co-op fee pass-through depends on a Coop internal; if it isn't found (logged once),
  the fee is still charged but nobody receives it. A refusal is enforced in the player's own UI. Coop's server checks
  slots and gold but not rights, so a modified client could bypass a refusal, as with vanilla's relation limits.
  The fee is recognised only while the player stands in the settlement whose notable offers that troop.

### Recruiting rights between the two players (`recruit.rights.partner_requests`, `recruit.rights.partner_policy`)

- **Where it runs:**
  - the asking player's game: the menu option *Ask {lord} for recruiting rights* sends a direct chat message: a
    readable line plus a short machine tag such as `[sns:ask:…]`;
  - the Coop server: a prefix on Coop's `ServerChatHandler.RouteMessage` checks every tagged message (the sender
    plays the hero who may send it, the recipient plays the other hero, the fief exists and still belongs to the
    owner), records answers and stamps them before Coop delivers them. Anything else is dropped, and the sender is
    told why;
  - both players' games: a prefix on Coop's `ChatService.Receive` hides the tag in the chat box, records stamped
    answers and queues requests for the owner's pop-up;
  - the owner's game: the pop-up (*Grant rights at {fief}* / *Grant rights at all my fiefs* / *Refuse rights at
    {fief}*), the fief menu option *Recruiting rights for other players*, and `!grant`, `!refuse` or `!withdraw`
    typed in a direct chat (optionally with a fief name or `all`).
- **How state reaches both players:** Coop's own direct chat; the mod sends no network messages of its own. Only
  answers stamped by the server count, and the server and both players record the same entry. A player who joins
  later gets the server's table with the save. Until an answer has arrived, `recruit.rights.partner_policy` (default
  `Relation based`) decides, so nobody waits.
- **Save safety:** key `sns_partner_rights_v1`, format `v1;owner|requester|settlement|G or R|day;…` (hero and
  settlement ids, `*` for all fiefs). Single-player saves hold an empty table. Without the mod the string is ignored.
  Unreadable entries are skipped with a log warning, and the policy decides there.
- **Co-op risk: High, but it fails safe.** It depends on several Coop chat internals found by reflection (written
  against v0.1.8; not yet run in a co-op game, but outside the game every hook binds to the methods of Coop v0.1.7 and v0.1.8). The
  hooks are patched when the mod loads, in every game with Coop enabled, and act only inside a session. A missing
  member is logged once and that part stays off; the policy then decides. If the host lacks the server hook, nothing is recorded anywhere, so the two machines can't disagree.
  Limits: answers count only while both players are connected; a request doesn't survive a restart of the owner's
  game (ask again); the pop-up waits until the owner is on the campaign map; muting a player in Coop's chat doesn't
  hide their requests; answers belong to the owner, so when a fief changes hands the new lord's answers (or the
  policy) apply.

## 2. Campaign AI

### Vassals stay together, lords hold a front line, small parties stay out of enemy land (`ai.cohesion.*`, `ai.frontline.*`, `ai.small_party.*`)

- **Where it runs:** authority. A campaign event receiver is registered on every machine but acts only on the
  authority: it takes a map snapshot every in-game hour, then reweights the options of the game's own AI think and
  adds up to two more (follow an army, regroup with a friendly lord). Only in wartime, only for lords of kingdoms.
  Army leaders and members, players' parties, and parties in battle, at sea, besieged or held by a quest are skipped.
- **How state reaches both players:** the mod never moves a party. The game applies the chosen option through its own
  AI actions (for example escorting a party), which Coop replicates, so both players see NPC lords move as the server
  decided.
- **Save safety:** nothing saved; the snapshot is rebuilt after loading. A lord following an army is ordinary
  vanilla AI state. Adding or removing the mod mid-campaign is safe.
- **Co-op risk: Low.** Players' parties are never judged, and NPC lords only follow or regroup with parties whose
  own AI they saw thinking in the last 24 in-game hours, so a player's party or army is never a follow target. The
  facts can be up to an hour old. Escorting lords add a little AI-behaviour sync traffic.

### Ransom ×5 (`captivity.ransom.*`)

- **Where it runs:** every machine (the ransom value model). Ransom deals and prisoner sales happen on the server.
  Human players' own characters keep the vanilla ransom; companions and soldiers are unchanged too.
- **How state reaches both players:** the same model everywhere; gold moves through vanilla actions that Coop
  replicates.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### Slower lord escapes (`captivity.escape.*`)

- **Where it runs:** authority (a prefix on the game's daily escape roll for captured lords). Captured players
  escape as in vanilla.
- **How state reaches both players:** captivity ends through the game's own action, which Coop replicates.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

## 3. Arrow logistics

### Ammunition Supplies on the campaign map (`ammo.*`)

- **Where it runs:** the item's value and weight on every machine; town restock, AI purchases, the one-time starting
  supplies, crates used and recovered after battles, and keeping crates out of AI lords' loot sales on the authority.
- **How state reaches both players:** crates live in party and town inventories. The server changes them through
  vanilla calls (`ItemRoster.AddToCounts`, vanilla sales), which Coop replicates.
- **Save safety:** key `sns_ammo_start_v1` (true once the starting supplies were given). If it can't be read, lords
  may get starting crates once more (logged). The crates are an ordinary module item, `sns_ammunition_supplies`,
  saved by id in inventories. If the mod is removed, the game is expected to drop the unknown item when it loads the
  save, as it does for other module items; this is not yet confirmed.
- **Co-op risk: Medium.** Shots can only be counted where the battle runs, and the server can't see that, so every
  co-op battle uses the estimate (`ammo.battle_use_percent`, 60% of the carried load). The other player's party
  gets starting crates like an AI lord's (generous, harmless).

### Ammunition carried in battle

- **Where it runs:** mission. The machine that simulates a soldier cuts his arrows and bolts to his party's supply
  share when he spawns: the mission host for NPC parties, each player's game for that player's troops. Puppets are
  skipped. The battle-start message shows on every machine with a player; the after-battle crate message only in
  single-player.
- **How state reaches both players:** each machine reads the party's crates from the synchronised inventory when
  the battle starts.
- **Save safety:** nothing saved.
- **Co-op risk: Medium.** A late inventory update could make one machine cut from a slightly older stock (it only
  affects that player's troops). Not yet watched in play.

## 4. Armour (`armour.*`)

- **Where it runs:** every machine. Armour values are rebuilt from the item data and the campaign's settings at
  every load and whenever the settings change.
- **How state reaches both players:** the same curve and the same settings give the same values everywhere. That
  matters because each hit is computed on whichever machine controls the attacker.
- **Save safety:** nothing saved. Item tiers stay vanilla, so prices and loot don't move.
- **Co-op risk: Low.** If the host changes armour settings during a session, clients keep the old values until
  they rejoin. Not yet watched in play.

## 5. Culture army templates and battle tactics

### Templates on the campaign map (`army.templates.*`)

- **Where it runs:** authority: around the game's AI recruiting from notables, and the troop-upgrade decorator, which
  the game calls only on the server in co-op. Player parties are never steered. How full a lord's party is gets
  measured against his vanilla party limit while `party.size.ai_vanilla_judgement` is on, as for his strength.
- **How state reaches both players:** rosters and volunteer slots change on the server, and Coop replicates them.
  Recruits that don't fit a template are hidden only during one recruiting call and are put back before Coop takes
  its snapshot, so clients never see a hidden slot.
- **Save safety:** nothing saved. Each clan's template is picked by a stable hash of its id.
- **Co-op risk: Medium.** It relies on running before Coop's volunteer-sync postfixes (high Harmony priority).

### Template recruit rarities (`army.rarity.*`)

- **Where it runs:** every machine (a volunteer-model decorator with a deterministic hash per notable and day); the
  game calls it when it generates volunteers, which in co-op happens on the server.
- **How state reaches both players:** Coop's volunteer sync.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### Battle tactics (`tactics.*`)

- **Where it runs:** mission, on the machine that runs the team's AI. AI-only teams run on the mission host. A team
  that includes soldiers simulated on another machine (a side shared with a player) keeps the game's own tactics, so
  two machines never give conflicting orders. Field battles only; sieges use the game's own siege AI.
- **How state reaches both players:** the plan's orders become ordinary formation movement, which the battle sync
  replicates. The plan uses only battle time and troop counts, no randomness.
- **Save safety:** nothing saved.
- **Co-op risk: Medium.** Not yet watched in play; a side shared with a player fights with vanilla tactics.

## 6. Cavalry

### Cavalry AI (`cav.gallop.*`, `cav.lance.*`, `cav.cycle.*`, `cav.spread.*`, `cav.push.*`, `cav.follow.*`, `cav.fear.*`)

- **Where it runs:** mission. Each machine steers only the riders it simulates: in single-player all AI riders; in
  co-op the mission host steers the NPC parties' riders and each player's game that player's riders. Field battles
  and sally-outs get everything; siege assaults get only gallop, lance switch and spread targets (and charge fear,
  if switched on). Nothing runs during deployment. Charge fear is rolled on the machine that simulates the man hit.
- **How state reaches both players:** nothing of the mod's is sent. The results are ordinary movement, speed and
  weapon changes, which the game and Coop replicate from the controlling machine.
- **Save safety:** nothing saved; all state lives in the battle and ends with it.
- **Co-op risk: Medium.** If a formation's riders were ever simulated on two machines, each half would cycle on its
  own. When the mission host changes mid-battle, a re-form under way is lost and the new host starts a fresh charge.
  Follow Me follows only your own character. Not yet watched in play.

### Charge combat and horse damage (`cav.impact.*`, `cav.knockdown.*`, `cav.weight.*`, `cav.horse_damage.*`)

- **Where it runs:** every machine. Each hit is computed on the machine that controls the attacker, from the hit's
  data, spawn equipment and settings only (deterministic).
- **How state reaches both players:** Coop transfers the whole blow, knockdown and push-back included, to the
  victim's machine.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Both patches are postfixes on methods Coop v0.1.8 doesn't patch, and the damage model passes
  everything it doesn't change to the previous model. Not yet watched in play.

## 7. Skills (`skills.*`)

- **Where it runs:**
  - XP ×4, the curve past level 1024, the level cap, no learning decay and "skills don't level by themselves":
    every machine (models); only the server's XP changes count, because Coop blocks clients' XP writes;
  - the hourly automatic spending of the pool: authority. Who is spent automatically follows
    `skills.pool.auto_invest` (default: companions and family, so each player's own character is left to that
    player). In co-op that holds while players can spend by hand; otherwise the host spends every pool;
  - the Skill pool screen (Ctrl+F9): in single-player it spends directly. On a co-op client each "+1 level" (Shift:
    +5) or "Spend automatically" click becomes a request to the host (`skills.pool.coop_requests`, on by default);
    the client spends nothing itself;
  - checking and carrying out those requests: the Coop server only. It checks that the sender plays the hero, or
    leads the hero's clan while no other player plays the hero, that the pool pays for the level and that the skill
    is below the cap, then spends with the same calls as the single-player screen;
  - the daily "unspent skill XP" reminder: single-player, and co-op players who spend by hand.
- **How state reaches both players:** the pool, XP and levels live in the game's own hero data and are written with
  the calls the game uses for a level-up, which Coop syncs. A request travels as a hidden tag in a Coop chat message
  that the server takes out and never routes, so the other player never sees it; the mod sends no network messages
  of its own. The server answers only the sender, with a "Skill pool: …" system line in the chat that the screen also
  shows. The screen refreshes when the new levels arrive through Coop's sync. When requests are off or can't be used,
  the host spends every pool automatically every hour, by `skills.pool.auto_mode` (default: by focus points); players
  steer it with focus points, which do reach the server.
- **Save safety:** nothing new is saved: the pool is the XP each skill already holds above its level. If the mod is
  removed, that XP stays, and the game turns it into levels of the skill holding it on that skill's next XP gain, up
  to vanilla's 1023. Skills above 1023 keep their level.
- **Co-op risk: Medium.** The chat round trip (request, answer, screen refresh) is covered by unit tests of its
  parts only and is untested in a real co-op session. It uses the same Coop chat internals as the recruiting rights
  (by reflection). If the host's hook is missing, the host spends every pool automatically, as before (logged). If
  only a player's game can't send requests (a Coop mismatch on that machine), that player's screen stays read-only,
  and under the default "Companions and family" nobody spends that player's own character: its XP stays in the
  pool. Then set `skills.pool.auto_invest` to Everyone, or switch `skills.pool.coop_requests` off, before hosting.
  The server finds player clans through Coop's player registry (by reflection). If a Coop update renames it, nobody
  gets ×4 or the pool on the server (a warning in the log). The server swallows every chat message that contains
  `[sns:skill:`.

## 8. Party, clan and economy

### Party size and AI judgement (`party.size.*`)

- **Where it runs:** every machine (the party-size model, and a postfix on `MobileParty.PartySizeRatio` that makes AI
  lord parties judge their strength against the vanilla limit; the AI that reads it runs on the authority, and
  Coop's own army code reads the same property). The troops an AI lord shares with its own garrison also follow the
  vanilla size: the game splits a lord's and a garrison's troops in proportion to their ideal sizes, and the
  AI lord's ideal is capped at its vanilla limit. That split, and how much a lord wants to visit its fief for troops,
  run on the authority only. So does the army-template fill (section 5), which uses the vanilla limit too.
- **How state reaches both players:** the same model everywhere; troops move through the game's own code, which Coop
  replicates.
- **Save safety:** nothing saved. Without the mod the vanilla limits apply again.
- **Co-op risk: Low.** Players' parties, the other co-op player's included, use the full limit; only AI lord
  parties are judged by the vanilla size (DECISIONS F5).

### Wages, upgrade costs and workshop revenue (`economy.*`)

- **Where it runs:** every machine (wage, upgrade and clan-finance models, deterministic). The game pays and charges
  on the server.
- **How state reaches both players:** gold changes through the game's own code, which Coop replicates; tooltips are
  computed on each machine.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### Control-group presets (`control_groups.*`, Ctrl+F11)

- **Where it runs:** local UI and mission on machines with a player. A preset moves only that player's own regular
  troops, which that machine simulates, and only when the player commands the battle.
- **How state reaches both players:** not shared. Presets are files on each player's PC
  (`Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\ControlGroups\<campaign>__<hero>.txt`).
- **Save safety:** nothing in the save.
- **Co-op risk: Low.** A player who isn't the battle's general keeps the vanilla groups. Placement of troops moved
  into an empty group is untested in game.

## 9. Settlement culture (`culture.*`)

- **Where it runs:**
  - the daily mixture step, notable conversion and the culture a settlement shows: every machine, replayed from the
    same state;
  - the fading loyalty penalty: every machine (model); the daily loyalty change is applied on the server;
  - recruits switching to their notable's new culture: authority;
  - nameplates and "the stones stay": display only.
- **How state reaches both players:** replay. Every machine starts from the same save and runs the same daily step
  (integer parts per million, fixed order, no randomness). Its inputs are synchronised game state: owners,
  governors, notables and their power. Militia, recruits and loyalty come from the server. `sns.culture` prints a
  fingerprint to compare between machines.
- **Save safety:** key `sns_culture_v1` (a text block: a day line and one line per settlement). A save without it
  starts every settlement at 100% of its current culture. If the mod is removed, settlements show their builders'
  cultures again, converted notables keep their new culture, and offered recruits stay valid troops.
- **Co-op risk: Medium.** Replay drift: a synchronised change that lands on the other side of a client's daily step
  (an owner or governor change around midnight, a notable's power on a near tie) can make that client's mixture
  differ slightly from then on. The effects stay on that client: nameplates, loyalty tooltips, a notable's shown
  culture and the townsfolk in its own scenes. Compare `sns.culture` fingerprints; rejoining resyncs. A settings
  change on the server reaches clients only when they rejoin.

## Settings screen and hotkeys (`ui.*`)

- **Where it runs:** local UI only (main menu, campaign map, party screen).
- **How state reaches both players:** not shared. The Interface settings are personal; the screen saves them on
  each PC, also for co-op clients.
- **Save safety:** stored in the local `settings.ini` only.
- **Co-op risk: Low.**

## Hosting

### Host Co-op Sandbox (Steam): the supported way

1. Both players: game v1.5.7, Coop v0.1.8, the same Scarcity & Steel version, the same module list in the same
   order, and War Sails, Birth and Aging Options and Fast Mode turned off. The [co-op setup](README.md#co-op-setup)
   checks all of this and starts the game with exactly that list.
2. The host sets Scarcity & Steel's settings **before creating the campaign** (main menu → *Scarcity & Steel*, or
   `settings.ini`), or during the next step's single-player session (Esc → *Scarcity & Steel*, or Ctrl+F10 on the
   campaign map) before saving. A new campaign copies the local defaults; after that the campaign keeps its own copy
   in the save. The hotkeys work on the campaign map only; on the main menu, use the *Scarcity & Steel* entry.
3. Main menu → Sandbox → create a character → load the campaign map → save → exit to the main menu. Coop can stay
   enabled: no Coop session runs yet, so the mod runs as single-player here.
4. *Host Co-op Sandbox* → pick the save → choose who can find it in Steam Lobbies (Public, Friends Only or None) →
   optional password → Host.
5. Coop starts a server process (`Bannerlord.exe /server`) on the host's PC with the host's module list. It loads the
   save and runs the campaign. Every player, the host included, plays in a client that connects to it. Players
   joining through a Steam lobby or invite usually need no port forwarding.

What that means for this mod:

- The server's settings (from the save) apply to everyone, as described under [Settings](#settings-all-features).
- The host's PC writes two logs, `ScarcityAndSteel_server.log` (the server) and `ScarcityAndSteel_client.log` (the
  host's own game); the other player's PC writes `ScarcityAndSteel_client.log`.
- Keep each save's `.sav` and `.json` files together. Coop keeps the players' characters in the `.json`, and Steam
  Cloud copies only the `.sav`.
- Coop applies its own campaign difficulty at every start, from `Documents\Mount and Blade II
  Bannerlord\CoopData\mod-config.json` on the host's PC (created the first time you host). Its default
  `recruitmentDifficulty` is `VeryEasy`, which lets players recruit from two more of each notable's slots than
  `Realistic`. Scarcity & Steel doesn't change this option; set it to `Realistic` there for vanilla access.

### Dedicated server: untested

Coop's standalone dedicated server is a separate program (BannerlordCoop.DedicatedServer). Its port to game v1.5.x
is still in progress, and the TaleWorlds dedicated server runs on .NET 8 from game v1.5.6. Scarcity & Steel's DLLs
target .NET Framework 4.7.2 and are untested there. Use Host Co-op Sandbox. If you try a dedicated server anyway
(all untested):

- copy the `ScarcityAndSteel` module folder into the server's `DedicatedServer\engine\Modules`;
- add `ScarcityAndSteel` after `Coop` in the module list in `server-config.json`;
- the module ships its DLLs in both `bin\Win64_Shipping_Client` and `bin\Win64_Shipping_Server`;
- the save's own settings should apply, and the mod's log should be `ScarcityAndSteel_server.log` on the server's
  machine.

## The launcher's "unverified code" prompt

The launcher may say you're loading unverified code and ask you to confirm. It does this for every module that
contains code, Coop included: the launcher checks DLLs with TaleWorlds' mod verifier (`bin\ModVerifier`), which the
Steam version of the game doesn't include, so no mod's code can be verified. Confirm to continue, and only use a copy
of Scarcity & Steel from its Workshop item or from the person who built it.

Coop then shows each player a one-time, informational "Additional Modules Detected" prompt that lists Scarcity &
Steel. That is expected: choose Continue (or Don't Show Again).

If you copied the module from a download rather than the Workshop, Windows may block its DLLs: right-click each
`.dll` → Properties → Unblock. The co-op setup does this for Coop and Scarcity & Steel. Started through the setup,
the game skips the launcher, so this prompt doesn't appear.

## Known gaps and untested items

**Testing**

- Single-player has only been run by the automated soaks (30 days and 3 battles, then 7 days and 1 battle on the
  final build, all without errors). Nobody has yet watched the battle features in play (armour in hits, horse
  damage, charge impact and knockdown, cavalry AI, ammunition in quivers, battle plans, control groups), and the
  settings screen, Skill pool and preset editor are untested in game.
- Saving and loading with the mod, and removing it from a save, are untested in game.
- Co-op has not been run at all (see [Testing status](#testing-status)).
- The dedicated server is untested (see above).

**Co-op limits**

- Skill-pool spending by hand in co-op: the chat round trip is untested in a real co-op session. If a player's game
  can't send requests while the host takes them, that player's own character isn't spent at all under the default
  `skills.pool.auto_invest` (see [Skills](#7-skills-skills)). Coop's chat is also needed: if it isn't usable, the
  host spends every pool automatically each hour, steered by focus points.
- Rights between the two players: depends on Coop chat internals (reflection, v0.1.8); answers count only while both
  players are connected; a request is lost if the owner restarts the game; the pop-up waits for the campaign map;
  muting doesn't hide requests; answers belong to the owner, not the fief.
- The rights fee for co-op purchases reaches the lord only if Coop's purchase method is found; otherwise it is a gold
  sink. A rights refusal is enforced in the player's own UI.
- Shots can't be counted in co-op battles; ammunition use is estimated.
- Culture replay drift is possible; compare `sns.culture` fingerprints and rejoin if they differ.
- A setting changed on the server mid-session reaches clients only when they rejoin.
- A side shared by players and AI fights with the game's own tactics; control-group presets apply only for the
  player who commands the battle.
- The Coop session check hasn't run in a live co-op session (it was verified outside the game against Coop v0.1.7's
  and v0.1.8's GameInterface.dll). If Coop renames its session state, a single-player campaign with
  Coop enabled falls back to running this mod as a client (see [Requirements](#requirements)).
- Changing a co-op campaign's settings through a single-player load and save is untested.

**Saves**

- Removing the mod relies on the game dropping the unknown Ammunition Supplies item when it loads the save (not yet
  confirmed).

**Battles (engine limits)**

- A horse contact that does no damage never reaches the knockdown decision, so it can't push or panic anyone.
- The game's weapon AI may switch a rider back to a sword in melee; the lance switch retries at most every 4 s.
- Scripted rider moves would conflict with another mod that scripts the same soldiers.
- Cycle charges target formations on foot only; charges on cavalry are vanilla.
- Charge fear (experimental, off by default) also runs in siege assaults.

**Gameplay**

- Rebel and minor-faction clans that appear after the start begin with only their lords, so rebellions and minor
  factions fade faster.
- Army templates exist for the six main cultures only; human players' parties are never steered.
- Coop's default `recruitmentDifficulty` (`VeryEasy`) gives players two extra recruit slots per notable (see
  [Hosting](#host-co-op-sandbox-steam-the-supported-way)).

## Troubleshooting

- **Join refused** with "To join the server the module … is required", "Wrong version of module …" or "Server does
  not support module …": the module lists differ. Both players need the same modules, versions and order.
- **A red message** "Scarcity & Steel: '<feature>' hit an error": the details are in the log. The mod never switches
  a feature off by itself, because that could make co-op machines disagree. Switch that feature off in the settings
  (before hosting, in co-op).
- **Logs:** `C:\ProgramData\Mount and Blade II Bannerlord\logs\ScarcityAndSteel_<role>.log`, where the role is
  `local` (a game without Coop), `server` (Coop's server) or `client` (a player's game with Coop enabled; the name is
  chosen when the game starts, before anyone hosts or joins). The previous run is kept as
  `.prev.log`. Errors also go to the game's rgl log in the same folder. Coop's own logs are `Coop_client.log` and
  `Coop_server.log` in the game's `bin\Win64_Shipping_Client` folder.
- **Compare machines:** `sns.status` in the developer console (Alt + ~) shows the role, the settings' source and
  fingerprint, the Harmony patches applied and each feature's state; `sns.culture` shows the culture fingerprint.
