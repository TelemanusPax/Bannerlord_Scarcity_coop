# Skills, control-group presets and the settings screen

Work package F. Spec: section 7 (skills), the control-group part of section 8, and the in-game settings screen.
Imp #5 replaced the Skill pool window with the skill tree and dropped attribute and focus points from learning.

## Features and settings

### Skills (spec 7, Imp #5) — area "Skills"

"Player, companions and family" = every hero of a player clan (single-player: `Clan.PlayerClan`; co-op: clans whose
leader Coop's PlayerManager lists as a player). Everyone else is vanilla.

How they develop: everything they do earns skill XP as in the game (x4, at one flat learning rate, no learning limit),
and winning battles, tournaments and quests adds more. All of it banks in one skill XP pool per hero, which buys levels
in **any** skill at the vanilla cost of each level. Levels unlock the perk tiers, and the perks are taken in the skill
tree. Attribute and focus points do nothing for them (in v1.5.7 the game reads them only for the learning rate and
limit), and nothing asks for them any more.

| Setting | Default | What it does |
|---|---|---|
| `skills.pool.enabled` | true | Skill XP pool. Their skills stop levelling by themselves; skill XP banks in the pool and buys levels in any skill on the skill tree (riding XP can buy Trade and the other way round). A level costs exactly the vanilla XP step. |
| `skills.pool.auto_invest` | Companions and family | Who has the pool spent automatically every hour: Companions and family / Everyone / Nobody. "Companions and family" leaves each player's own character to that player. In co-op this applies while players can spend by hand (next row); otherwise the host spends every pool automatically. |
| `skills.pool.coop_requests` | true | Co-op: players buy levels and take perks for their own character and their clan in the skill tree, as in single-player. Each click goes to the host as a request over Coop's chat; the host checks it and applies it. Off, or if Coop's chat can't be used: the host spends every pool automatically every hour, and perks are taken in the Classic view (the game's character screen), whose changes Coop sends to the host. |
| `skills.pool.auto_pick` | Skill that earned it | How automatic spending picks skills. "Skill that earned it": each skill levels from its own XP, as in vanilla (victory awards are spread over the hero's skills by level, so they follow what the hero uses). "Best three skills": the whole pool goes to the hero's three highest skills, the lowest of the three first. Replaces `skills.pool.auto_mode` and its "By focus points" choice. |
| `skills.pool.reminder` | true | Daily message when your own pool can buy a level, saying how to open the skill tree (single-player, and co-op players who spend by hand). |
| `skills.tree.replace_character_screen` | true | The character screen (C key and the character button on the campaign map, also from another screen's navigation bar) opens the skill tree instead. The tree's "Classic view" button still opens the game's own screen. Inside scenes (towns, battles) the game's screen stays. |
| `skills.tree.hide_level_up_alert` | true | Character level-ups no longer light up the character button (their attribute and focus points do nothing while flat learning is on). New perks to take still do. |
| `skills.tree.milestone_step` | 250 (50–1000) | Above the last perk tier the tree shows a mastery stretch up to the level cap, with a marker every this many levels. |
| `skills.awards.enabled` | true | Skill XP into the pool for won battles (field battles, sieges, raids, hideouts: any map event with a winner), won tournaments and finished quests. Needs the pool. |
| `skills.awards.xp_per_enemy_strength` | 400 (0–5000) | Battle award for **every** hero of a player clan in the winning parties: the strength of the enemies defeated (the game's casualty strength: troop power of every enemy killed or wounded, a tenth of it for those who fled; a recruit about 0.7, a tier-3 soldier 1.3, a tier-6 elite 2.6) times this. About 50 ordinary troops beaten give 15,000 to 25,000 XP. Not multiplied by the XP multiplier. |
| `skills.awards.tournament_xp` | 6000 (0–1,000,000) | For a hero of a player clan who wins a tournament. |
| `skills.awards.quest_xp` | 4000 (0–1,000,000) | For the player's character when a quest ends successfully. |
| `skills.xp_boost.enabled` | true | Skill XP multiplier for their skill XP ... |
| `skills.xp_mult` | 4 (1–50) | ... of x4, on top of whatever the game already applies. |
| `skills.flat_learning.enabled` | true | Learning rate ignores attributes and focus: every skill learns at the rate below, and the learning limit is the level cap (no limit). Off: vanilla learning rates and limits. |
| `skills.learning_rate` | 5 (0.5–20) | That rate (vanilla gives 5.25 for a skill with attribute 3 and two focus points). |
| `skills.no_learning_decay` | true | With flat learning off: the learning rate no longer falls past the learning limit (the over-limit penalty is ignored). |
| `skills.max_level.enabled` | true | Skills can rise past vanilla's 1023 ... |
| `skills.max_level` | 2332 (300–2334) | ... up to this level, for every hero. The XP curve continues the vanilla curve smoothly past level 1024. |

Skills, perks and skill effects are vanilla; what changes is how levels are earned and where perks are taken.

#### The skill tree window (`SnsSkillTree.xml`, `SkillTreeVM`)

Ways in: the character button on the campaign map's bar and the game's character key (C by default), while
`skills.tree.replace_character_screen` is on; the hotkey Ctrl+F9 on the map (`ui.hotkey_skill_pool`, label "Hotkey: skill
tree"); the settings screen's "Skill pool" button. From another screen's navigation bar (party, inventory, clan, ...)
the game first closes that screen as usual, then the tree opens on the map. Close: the Close button, Esc, the hotkey or
the character key again. The campaign clock stops while it is open (single-player).

* Top: hero selector (`<` `>`: you, then your clan's companions and family), the hero's role ("You", "Companion",
  "Family", plus "the pool is spent automatically every hour" when it is), and the "Skill XP to spend" box (the pool).
  Below it a note line: how the pool works, or why this window is read-only.
* Left: every skill, grouped in the six attribute families of the game (Vigor, Control, Endurance, Cunning, Social,
  Intelligence; skills of other modules under "Other"). Each row: the game's skill icon, name, level, a bar to the next
  node ("next 75", "max") and a badge with the number of perks ready to take. Click a row to show that skill.
* Right: the selected skill as a tree, growing upwards from level 0 to the level cap. The trunk fills up to the
  current level ("Level N" marker). Every perk tier is a node at the level it needs; its two alternative perks sit left
  and right of the node as cards (the game's perk icon, name and state; hover for the game's own effect text). Card
  states: "Taken", "Ready to take" (with a Take button), "Needs N" (level not reached), "Take a perk of the tier below
  first", "The other perk was chosen" (greyed). Above the last tier: the mastery stretch up to the cap, with a mark
  every `skills.tree.milestone_step` levels ("Mastery: past the last perk, every level still adds to the skill's
  effects.").
* Buttons above the tree: "+1 level", "+5 levels" and "Up to N" (the next node: perk tier, milestone or cap), each with
  its XP cost. A button is active only when the pool pays for all of it. Bottom: "Spend automatically" (the pool by
  `skills.pool.auto_pick`), "Classic view" (the game's character screen for the hero shown), "Close".
* Perk trees are read from the game's perks (`PerkObject.All`, by skill and required level; pairs from
  `AlternativePerk`), so modded or DLC skills and perks appear without a list. A tier with one perk shows one card;
  one with more than two shows the first two.

### Control-group presets (spec 8, part) — area "Control groups"

| Setting | Default | What it does |
|---|---|---|
| `control_groups.enabled` | true | Per-troop control groups: each troop type **and tier** (troop id) can get its own group 1–8; troops without a preset go to their usual group. |
| `control_groups.reapply_after_deployment` | true | When deployment ends, troops the order-of-battle screen sorted elsewhere go back into their preset group. |

Editor: party screen (or map) hotkey Ctrl+F11, or the settings screen's "Control groups" button. Lists the party's
troops (plus troops that already have a preset; "Show upgrade lines" adds every troop they can upgrade into). Click a
group to cycle 1..8/usual, `<`/`>` cycle, `x` clears. Saved immediately. Group names follow the game's slots:
1 Infantry, 2 Ranged, 3 Cavalry, 4 Horse archers, 5 Skirmishers, 6 Heavy infantry, 7 Light cavalry, 8 Heavy cavalry.

### Settings screen — area "Interface" (all personal: saved on this machine only)

| Setting | Default | What it does |
|---|---|---|
| `ui.settings_screen.enabled` | true | Esc-menu entry in the campaign and all hotkeys. The main-menu entry always stays. |
| `ui.hotkey_modifier` | Ctrl | Modifier for the hotkeys (None/Ctrl/Alt/Shift). |
| `ui.hotkey_settings` | F10 | Settings screen on the campaign map. |
| `ui.hotkey_skill_pool` | F9 | Skill tree on the campaign map (label "Hotkey: skill tree"; the key keeps its old id so saved choices carry over). |
| `ui.hotkey_control_groups` | F11 | Control-group presets in the party screen or on the map. |

Ways in (all native Gauntlet, no MCM/UIExtenderEx/ButterLib): main menu entry "Scarcity & Steel" (edits this
machine's defaults, `SettingsService.SaveLocalDefaults`); campaign Esc menu entry "Scarcity & Steel" and Ctrl+F10 on
the campaign map (edit the campaign's settings, `SettingsService.TrySetCampaign`). The hotkeys work on the campaign
map only (Ctrl+F11 also in the party screen); on the main menu, use the "Scarcity & Steel" entry. One area per tab on
the left, every setting of the catalogue on the right: switch for toggles, -/+ for numbers and choices (Shift x10,
Ctrl /10), "Default" per row, tooltip with help, range and default. Save / Save as defaults (campaign) / Undo
changes / Area to defaults / Close (warns once about unsaved changes; Esc closes without saving). Read-only with
SettingsService's reason on co-op clients, except the personal Interface area.

## Where it runs

| Part | Runs on |
|---|---|
| `SnsGenericXpModel` (x4) | every machine; only the authority's XP gains matter (Coop blocks client XP writes) |
| `SnsCharacterDevelopmentModel` (flat learning rate and no learning limit, curve past 1024, level cap, pool "no self-levelling", no decay) | every machine, deterministic (hero data + settings) |
| HeroDeveloper patches (learning-rate context, "+N levels" grants) | every machine; grants write only where vanilla would (authority) |
| `SkillAwardBehavior` (victory, tournament and quest XP) | authority only (single-player, Coop server); the green chat line only where a local player gets the award (single-player) |
| `SkillPoolBehavior` hourly auto-spend | authority only (single-player, Coop server); in co-op it also logs once per campaign who spends pools |
| Skill tree window (`SkillTreeScreen`, `SkillTreeVM`) | machines with a local player. Single-player: buys levels (`SkillPoolService`) and takes perks (`SkillPerks`, vanilla `HeroDeveloper.AddPerk`) itself. Co-op client: sends a request (`SkillRequestClient`) and changes nothing itself; read-only when requests are off or can't be sent |
| Character screen redirect (prefixes on `MapScreen.OpenCharacterDevelopmentScreen` and both `CharacterDeveloperNavigationElement.OpenCharacterDeveloperScreenAction` overloads) | machines with a local player (`NetworkRole.HasLocalPlayer`); everywhere else the original runs |
| Level-up alert (prefix and postfix on `ViewDataTrackerCampaignBehavior.OnHeroLevelledUp`: the flag is put back) | every machine; acts only for that machine's main hero |
| Request check, spending and perk picks (`SkillRequestServer`, prefix on Coop's `ServerChatHandler.RouteMessage`, shared with the recruiting-rights messages) | Coop server only |
| Host answers to the window and refresh on synced values (prefix on Coop's `ChatService.Receive`, application tick) | co-op clients |
| Daily reminder | single-player; co-op clients that spend by hand |
| `ControlGroupMissionLogic` | machines with a local player (single-player, co-op clients); only agents this machine simulates |
| Preset store, settings screen, hotkeys, menu entries | local UI on machines with a player |

## How state reaches both players (co-op)

* Pool, levels, XP and perks live in vanilla data Coop synchronises: `HeroDeveloper._skillXps` (written via vanilla
  `SetSkillXp`), the hero's skills (written via vanilla `ChangeSkillLevelFromXpChange` -> `Hero.SetSkillValue`, which
  also raises the level-up notification) and the hero's perks (`HeroDeveloper.AddPerk` -> `Hero.SetPerkValueInternal`,
  which Coop's own `SetPerkValuePatch` publishes from the server to every client, raising `OnPerkOpened` there). The
  server spends pools, hands out awards and takes perks; clients see the result like any vanilla change.
* Victory awards: the server's listeners on `MapEventEnded`, `TournamentFinished` and `OnQuestCompletedEvent` put the
  XP in with `SetSkillXp` (`SkillPoolService.Deposit`). Clients see a bigger pool in the skill tree; the server logs
  one line per award ("Skills: battle won (FieldBattle, enemy strength 31.5): 12600 skill XP each for ..."). The green
  chat line is single-player only.
* Requests travel over Coop's own chat, like the recruiting-rights messages. The client's skill tree sends
  `[sns:skill:<hero id>:<skill id>:<levels>]` ("+1 level", "+5 levels", "Up to N"; 1–2334 levels),
  `[sns:skill:<hero id>:*]` ("Spend automatically") or `[sns:skill:<hero id>:+<perk id>]` (a card's "Take"; '+' never
  occurs in an id) as a direct message with no recipient. The server's prefix on `RouteMessage` takes every message
  containing `[sns:skill:` before the recruiting-rights check, handles it and drops it: Coop routes nothing, so no
  other player sees it.
* The server trusts only the ids and the level count. It checks, in order: requests on (`skills.pool.coop_requests`);
  for a perk: it is the authority, the hero exists and is alive, the sender plays the hero or (Coop's player registry)
  controls the leader of the hero's clan while no other player plays the hero, the perk exists, and the tree allows it
  now (`SkillTree.CheckPick`: skill level reached, a perk of the tier below taken, neither this perk nor its
  alternative taken); for spending: pool on, it is the authority and has the game's skill XP methods, 1–2334 levels,
  the hero, ownership as above, the hero pools XP, the skill exists and is below the cap, and the pool pays for its
  next level (`SkillPool.CanRaise`; for "Spend automatically": `SkillPool.AutoInvest` on a copy would buy at least one
  level). It then applies with `SkillPerks.TryPick` / `SkillPoolService.TryRaise` / `AutoInvest`, the calls the
  single-player window makes, and logs one line per request (`[skills.pool.requests] <controller id> spent <hero>'s
  pool: ...`, `... picked perk ...` or the refusal).
* The sender alone gets Coop's system chat line ("[Chat] Skill tree: Rolf: Riding +2 (now 57).", "Skill tree: Rolf
  took Nomadic Traditions." or the reason nothing changed; sent without a recipient so Coop opens no direct-message
  tab). The client's window shows it on its status line. The new levels, XP and perks reach the client through Coop's
  normal sync; the open window compares the shown hero's levels, XP and perks every half second and refreshes when they
  change. One request at a time: the buttons wait for the answer, at most 10 seconds.
* Who is spent automatically in co-op: while players can spend by hand, `skills.pool.auto_invest` applies as in
  single-player ("Companions and family" leaves the heroes in Coop's player registry to their players); otherwise
  every pooled hero. The server logs the mode once per campaign ("Skills (co-op server): ..."). Automatic spending
  reads only the hero's skill levels and XP and `skills.pool.auto_pick`, so it is the same on every machine.
* Classic view in co-op: the game's character screen opens on the client (Coop blocks it only on the server); its
  "apply" goes to the host through Coop's own character-developer sync, so perks taken there arrive like any other.
* A client decides whether its window sends requests from its own process: the setting (the campaign's), the chat
  router hook and the skill XP methods (Coop requires the same Coop and mod versions on host and clients, so they
  resolve as on the host), plus its own chat service and controller id. The host's answers correct it: "spending by
  hand is off", "the pool is switched off" or "the host's game can't spend", or Coop's own "Choose a player before
  sending a direct message." bounce (the host has no hook; the client replaces that line with an explanation), turn
  the window read-only for the rest of the session.
* Settings (multiplier, cap, rates, awards, toggles) are the campaign's, i.e. the host's, delivered with the save on
  join. The Interface hotkey is personal.
* Control-group presets are personal files; each client applies them to its own troops, which that client simulates.
  Nothing has to be synchronised.

## Save safety

* No new save data: the pool is the XP vanilla already stores above each skill's level; perks are vanilla's own
  (`Hero._heroPerks`); `SkillAwardBehavior` stores nothing (empty `SyncData`); presets are local files
  (`Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\ControlGroups\<campaign>__<hero>.txt`); settings use
  the infrastructure's single settings string.
* Removing the mod or switching the pool off: banked XP stays in vanilla's data; vanilla converts it into levels of the
  skill holding it on that skill's next XP gain (capped at vanilla's 1023). Skills already above 1023 keep their level.
  Perks taken stay taken. Attribute and focus points the heroes earned and never spent are still there to spend in
  the game's character screen (also after switching flat learning off).
* Switching the level cap off or lowering it never lowers levels; it only stops further gains above the new cap.
* `skills.pool.auto_mode` was renamed to `skills.pool.auto_pick` with new choices; a campaign saved with the old key
  just gets the new default ("Skill that earned it") instead of a choice that now means something else.

## Co-op risks and limits

* Player clans on the server come from Coop's `GameInterface.Services.Players.PlayerManager.TryGetControlledObjectInfo`
  (reflection). If a Coop update renames it, the server treats nobody as a player clan: no x4, no flat learning, no
  pool, no awards (warning in the log); clients then still show only their own clan in the UI.
* Co-op requests (levels and perks) depend on Coop's chat internals (written against v0.1.8, found by reflection,
  shared with the recruiting rights): `ServerChatHandler.RouteMessage` (+ `playerManager`, `SendSystemMessage`),
  `ChatService.Receive` / `Initialize` (+ `network`, `controllerIdProvider`), the chat message structs and
  `PlayerManager.TryGetControlledObjectInfo`. Missing on the server: the host spends every pool automatically (logged
  once) and perks go through the Classic view. Missing `SendSystemMessage` only: requests still work, answers are only
  in the host's log; the client's window says "No answer from the host yet" after 10 seconds and still refreshes when
  the change arrives.
* If a client can't send while the host takes requests (a client-only Coop mismatch), its window stays read-only with
  a "can't send" note, and under the default "Companions and family" the host does not spend that player's own
  character automatically: the XP stays in the pool. Workaround: `skills.pool.auto_invest` = Everyone, or
  `skills.pool.coop_requests` off. Perks still work through the Classic view.
* The server consumes every chat message containing `[sns:skill:`; a player who types that in chat gets "the request
  couldn't be read".
* A host who changes campaign settings mid-session changes them for itself only; players get them on their next join.
  For `skills.pool.coop_requests` the host's answer turns a client's window read-only at once; a client that still
  has it off while the host turned it on stays read-only (its character is then not spent automatically) until it
  rejoins.
* The Coop server has no local player: no redirect and no window there (Coop blocks the game's character screen on
  the server anyway). Coop also has a postfix on `ViewDataTrackerCampaignBehavior.OnHeroLevelledUp`, so our patch
  never skips the original (check-coop.ps1 fails on a skippable prefix there): it remembers the alert flag before the
  game's method and puts it back after. On clients, Coop replays the server's level-up into the same tracker method,
  so the alert stays off there too.
* Quest awards go to `Hero.MainHero` when the quest completes. Single-player that is the player; on the Coop server it
  is the player Coop swaps in as main hero while it completes that player's quest (read from Coop's source, not seen in
  a live session). Tournament awards need Coop to raise `TournamentFinished` on the server (not verified live).
* Control groups need the local player to be the battle's general on that machine (`Team.IsPlayerGeneral`); in co-op
  battles a player who is not the general keeps vanilla groups. Formation membership of puppets on other machines is
  not changed (it does not drive their movement).
* Untested in a live game (no game launch allowed): the tree's Gauntlet layout (positions are computed for the
  1820 x 1040 panel), perk icon sprites outside the character screen, perk tooltips, the redirect from the navigation
  bar, and formation positioning when troops move into a previously empty group are the parts to watch in playtests.
  Co-op requests are covered by unit tests of the tags, the checks and the pool and perk facts only; the chat round
  trip, the answer line, the refresh on synced values, perk sync and the daily reminder on clients need a co-op
  playtest.

## Playtest checklist

1. Main menu: click "Scarcity & Steel". Expect the settings window (areas left, rows right, tooltip on hover). Change
   "XP multiplier" with +/- (Shift, Ctrl), press Save: status shows the settings.ini path; reopen: value kept. Esc closes.
2. New sandbox campaign, open Esc menu: entry "Scarcity & Steel" second in the list. Settings show "This campaign's
   settings". Change a value, Close: first press warns, second closes without saving. Save as defaults: main menu shows it.
3. On the map press Ctrl+F10 / Ctrl+F9 / Ctrl+F11: settings / skill tree / presets open; the same key closes them;
   the campaign clock stops while a window is open (single-player).
4. Skill tree look: on the map press C (or the character button on the map bar). Expect the skill tree, not the
   game's character screen: "You" in the hero selector, the "Skill XP to spend" box, the 18 skills on the left under
   Vigor / Control / Endurance / Cunning / Social / Intelligence (icon, level, bar, "next 25"). Right: the selected
   skill's trunk from 0 up to 2,332 with a node at each perk tier's level (25, 50, ...), two perk cards per node with
   the game's perk icons, hover a card for the game's perk effect text; "Level N" on the trunk; above the last node the
   mastery caption and marks every 250 levels. Click another skill: the right side switches. C, Esc or Close closes.
5. Open the party screen, click the character button in its top bar: the party screen closes and the tree opens. In
   a town scene, C opens the game's own screen. "Classic view" opens the game's character screen for the hero shown.
   `skills.tree.replace_character_screen` off: C opens the game's screen again; Ctrl+F9 still opens the tree.
6. Fight or ride: skill XP gains are x4 compared with `skills.xp_boost.enabled` off; the Classic view's learning rate
   tooltip shows "Scarcity & Steel: flat learning rate" (5) whatever the attributes and focus. Your character's skills
   do not level by themselves; the tree's pool grows. Console `sns.status` shows "your pool ... XP".
7. Win a field battle against a looter party: green line "Scarcity & Steel: Victory: +N skill XP each for you and ..."
   (N about the looters' casualty strength x 400), and the pool of every hero of yours in the party grows by N. Win a
   tournament: +6,000; finish a quest: +4,000. Lose or flee: nothing. `skills.awards.enabled` off: nothing.
8. Buying: select Trade at 0 with a pool of a few thousand. "+1 level" shows its cost and raises Trade by 1, the pool
   drops by that cost, and Riding's "XP earned in this skill and not spent yet" drops when Riding paid for it. "+5
   levels" raises 5, "Up to 25" up to the first node. Buttons grey out when the pool can't pay for all of it.
9. Perks: at Trade 25 the node lights up and both cards say "Ready to take" with a Take button. Take one: "Taken"; the
   other turns grey ("The other perk was chosen"); the badge on the left drops; the Classic view shows the same perk
   taken. With Trade at 50 and no tier-1 perk, tier-2 cards say "Take a perk of the tier below first".
10. Character level-up (Classic view shows the new level): no alert on the character button. A perk becoming
    available still lights it; opening the tree clears it.
11. Companions: `>` to a companion: "Companion - the pool is spent automatically every hour"; after an hour of travel
    their pools are spent; with "Best three skills" everything goes to their three best skills. Take a perk for them
    in the tree.
12. `skills.flat_learning.enabled` off: vanilla learning rates and limits return; with `skills.no_learning_decay` on,
    a hero above its learning limit keeps its rate (compare toggle off).
13. Cheat console `campaign.add_skill_xp_to_hero <YourName> | Riding | 100000000` (repeat; or `skills.xp_mult` 50): the
    XP lands in the pool (no level-up). "Up to N" on any skill: levels pass 1023 and stop at 2332 (the marker reads
    "2,332 (level cap)", the buttons disappear). `campaign.set_skill_player` stays capped at 300 by the game.
14. Party screen with tier-4 and tier-5 archers: Ctrl+F11, put tier 5 in group 2 and tier 4 in group 3 (or tiers 1-5 in
    groups 1-5). Start a field battle as commander: in deployment and after it, the order bar shows the troops in those
    groups; groups that were empty start next to the group the troops came from. Reinforcements join their preset group.
15. Join the battle as a non-leader in an AI army: groups stay vanilla (by design).
16. Co-op (host + client): client's settings screen is read-only with the host note, Interface area still editable;
    host's log shows "Skills (co-op server): players spend their own pools by hand ..." once, and companions' pools
    spent hourly; both players see the same skill levels and perks. Client's presets apply to the client's own troops
    in a battle the client commands.
17. Co-op skill tree (host + client, `skills.pool.coop_requests` on): the client presses C: the tree opens on its own
    character; the note adds that the host checks and applies each request. "+1 level" on Trade: status "Request sent
    to the host: Trade +1. Waiting for its answer...", then "Skill tree: Name: Trade +1 (now N)." on the status line
    and in the chat; Trade's level and the pool update within a second. "Up to 25" buys the whole stretch in one
    request. Take a perk: "Skill tree: Name took <perk>.", and the card turns "Taken" when the perk arrives. "Spend
    automatically" answers "spent automatically, N levels". A companion works the same. Host log: one
    `[skills.pool.requests]` line per click. The other player's character is not listed. Your own character is not
    spent hourly (Companions and family).
18. Co-op awards: the client's party wins a battle: the client's pool grows in the tree (no chat line on the client);
    host log "Skills: battle won ...". With `skills.pool.coop_requests` off before the session: the tree is read-only
    on the client with the note, the host spends everyone hourly, and a perk taken in the Classic view arrives on the
    host and shows as taken in the tree.

## Decisions

* Pool = XP above each skill's current level in vanilla's own storage, so Coop syncs it and saves need nothing new.
* Pooled heroes never level by themselves (`GetSkillLevelChange` = 0); levels come only from spending, so XP is really shared.
* Spending writes through `SetSkillXp` + `ChangeSkillLevelFromXpChange`, the exact calls vanilla uses for a level-up, for sync and notifications.
* x4 applies to skill XP (GenericXpModel multiplier, like vanilla's own multiplier); character-level XP stays vanilla (the level still shows; its points no longer matter).
* "+N levels" grants (character creation, education, cheats) are neither boosted nor paid from the pool; they add the level's cost on top.
* Level cap 2332 by continuing the vanilla XP formula past 1024 (scaled to meet vanilla at 1024); 2334 is the most an Int32 XP value can hold.
* Flat learning rate (default 5, about vanilla's rate at attribute 3 and two focus points) and the learning limit set
  to the level cap, in the development-model decorator for player clans only: XP from doing things is what counts, as
  asked ("no attribute points"); the model stays a deterministic function on every machine.
* No decay (ignore the over-limit penalty) stays for when flat learning is switched off.
* The skill tree is a Gauntlet layer on the map (the settings window's `OverlayHost`), not a new game state: one code
  path, the clock stops in single-player, nothing for Coop to replicate. The game's screen stays one click away
  (Classic view) for anything the tree doesn't show.
* The redirect prefixes the three map-side openers and opens the tree on the next frame, so the game's own screen
  switch (permission check, unsaved-changes prompt, closing the party screen) still runs first; in missions the game's
  screen stays (no overlay over a scene). If the window can't open, the game's screen opens instead.
* Perks are taken with `HeroDeveloper.AddPerk`, the call the game's own screen applies, so Coop's `SetPerkValuePatch`
  publishes them and the perk's side effects (`OnPerkOpened`) run; the tree's rules (`SkillTree.CheckPick`) are the
  game's: level reached, a perk of the tier below taken, alternative not taken.
* Perk trees come from `PerkObject.All` (by skill and required level, pairs from `AlternativePerk`), so other modules'
  skills and perks show without a list; the families are the game's attributes, names only.
* Only the level-up alert goes (the tracker's own `OnHeroLevelledUp` keeps the flag it had, main hero only): the points it asks
  for do nothing. The perk alert stays, since perks are what the tree is for; the "gained a level" line stays.
* Battle awards scale with the defeated side's casualty strength, read at `MapEventEnded` (before the parties are
  released), and every player-clan hero in a winning party gets the full amount, so bringing companions pays. Awards
  land in the pool spread over the skills by level, so "skill that earned it" spending follows what the hero uses.
* Automatic spending no longer uses focus ("By focus points" removed): "Skill that earned it" (vanilla-like, default)
  or "Best three skills". The key was renamed so an old saved choice can't map onto the wrong mode.
* Co-op requests ride Coop's existing chat (as the recruiting rights do): a hidden tag sent as a direct message
  without a recipient, handled and dropped by the server's one router prefix. No new network messages, no
  compile-time Coop reference; the other player never sees a request. Perk picks use the same tag family ('+' before
  the perk id) and the same toggle, and don't need the pool.
* The tag is the whole message (exactly one tag, ASCII ids of up to 64 characters, 1–2334 levels in plain digits), so
  it can't hide in normal chat and never parses as a recruiting-rights tag (`[sns:skill:` vs `[sns:<kind>:`) or the
  other way round. Up to 2334 levels so "Up to N" across a long mastery stretch is one request.
* The server decides everything from its own game state (ownership, pool, cap, cost, perk tree) and applies through
  the single-player window's own calls, so sync, notifications and maths are identical; the client sends ids and a count.
* Answers are Coop's own system lines to the sender. The window refreshes from the synced values, not from the answer,
  so it never shows numbers the server hasn't sent; one request in flight per client keeps it honest and spam-free.
* Automatic spending falls back to everyone whenever the server can't take requests, so no pool piles up unspendable.
* Main hero spends by hand in single-player by default (the spec's "can be spent on any skill"); companions and family
  automatically. Co-op players get the same split while they can spend by hand.
* Perk icons come from the game's `ui_characterdeveloper` sprite category: loaded when the tree opens (if not loaded
  already) and unloaded when it closes (unless the game's character screen, which manages them itself, is open).
* Presets keyed by troop id (= type and tier), stored per campaign and hero on the local machine, so co-op needs no sync.
* Presets apply after spawn (next tick, once the spawn batch ended) and again at deployment end, using the game's own "transfer troops" steps (copy orders/position into an empty group).
* Only the player's own party's regular troops, only when the player commands the battle; heroes, banner bearers and detached agents are left alone.
* Settings window is a Gauntlet layer on top of the current screen (main menu, map, party screen) instead of a new screen, so it works everywhere with one code path.
* Interface settings are personal (local defaults) and editable even by co-op clients; hotkeys must never depend on the host.
* Main-menu entry always stays, so the screen can be switched back on.
