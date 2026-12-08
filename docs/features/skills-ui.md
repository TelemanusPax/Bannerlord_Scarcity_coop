# Skills, control-group presets and the settings screen

Work package F. Spec: section 7 (skills), the control-group part of section 8, and the in-game settings screen.

## Features and settings

### Skills (spec 7) — area "Skills"

"Player, companions and family" = every hero of a player clan (single-player: `Clan.PlayerClan`; co-op: clans whose
leader Coop's PlayerManager lists as a player). Everyone else is vanilla.

| Setting | Default | What it does |
|---|---|---|
| `skills.pool.enabled` | true | Skill XP pool. Their skills stop levelling by themselves; skill XP banks in the pool and buys levels in **any** skill (riding/two-handed XP can buy Trade and the other way round). A level costs exactly the vanilla XP step. |
| `skills.pool.auto_invest` | Companions and family | Who has the pool spent automatically every hour: Companions and family / Everyone / Nobody. "Companions and family" leaves each player's own character to that player. In co-op this applies while players can spend by hand (next row); otherwise the host spends every pool automatically. |
| `skills.pool.coop_requests` | true | Co-op: players spend their own character's and their clan's pools in the Skill pool screen, as in single-player. Each click goes to the host as a request over Coop's chat; the host checks it and spends. Off, or if Coop's chat can't be used: the host spends every pool automatically every hour (players steer it with focus points). |
| `skills.pool.auto_mode` | By focus points | Automatic spending: by focus (the next level goes to the skill with the lowest level per focus point; heroes without focus fall back to the skill that earned the XP) or "skill that earned it" (vanilla-like). |
| `skills.pool.reminder` | true | Daily message when your own pool can buy a level, with the hotkey (single-player, and co-op players who spend by hand). |
| `skills.xp_boost.enabled` | true | Skill XP multiplier for their skill XP ... |
| `skills.xp_mult` | 4 (1–50) | ... of x4, on top of whatever the game already applies. |
| `skills.no_learning_decay` | true | The learning rate no longer falls past the learning limit (the over-limit penalty is ignored). |
| `skills.max_level.enabled` | true | Skills can rise past vanilla's 1023 ... |
| `skills.max_level` | 2332 (300–2334) | ... up to this level, for every hero. The XP curve continues the vanilla curve smoothly past level 1024. |

Skills, perks, attributes, focus and skill effects are vanilla; only how levels are earned changes. Screen: **Skill
pool** (hotkey Ctrl+F9 on the map, or the button in the settings screen): pick a hero of your clan, see the unspent XP,
what each skill holds above its level and what its next level costs; "+1 level" (Shift: +5) and "Spend automatically".
On a co-op client the same buttons send a request to the host; the host's answer shows on the screen's status line
(and as a "[Chat] Skill pool: ..." line in the chat), and the numbers update when the new levels arrive.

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
| `ui.hotkey_skill_pool` | F9 | Skill pool on the campaign map. |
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
| `SnsCharacterDevelopmentModel` (curve past 1024, level cap, pool "no self-levelling", no decay) | every machine, deterministic |
| HeroDeveloper patches (learning-rate context, "+N levels" grants) | every machine; grants write only where vanilla would (authority) |
| `SkillPoolBehavior` hourly auto-spend | authority only (single-player, Coop server); in co-op it also logs once per campaign who spends pools |
| Skill pool screen spending | single-player: spends directly (`SkillPoolService`). Co-op client: sends a request (`SkillRequestClient`) and spends nothing itself; read-only when requests are off or can't be sent |
| Request check and spending (`SkillRequestServer`, prefix on Coop's `ServerChatHandler.RouteMessage`, shared with the recruiting-rights messages) | Coop server only |
| Host answers to the screen and refresh on synced values (prefix on Coop's `ChatService.Receive`, application tick) | co-op clients |
| Daily reminder | single-player; co-op clients that spend by hand |
| `ControlGroupMissionLogic` | machines with a local player (single-player, co-op clients); only agents this machine simulates |
| Preset store, settings screen, hotkeys, menu entries | local UI on machines with a player |

## How state reaches both players (co-op)

* Pool, levels and XP live in vanilla data Coop synchronises: `HeroDeveloper._skillXps` (written via vanilla
  `SetSkillXp`) and the hero's skills (written via vanilla `ChangeSkillLevelFromXpChange` -> `Hero.SetSkillValue`,
  which also raises the level-up notification). The server spends pools; clients see the result like any level-up.
* Manual spending travels over Coop's own chat, like the recruiting-rights messages. The client's Skill pool screen
  sends `[sns:skill:<hero id>:<skill id>:<levels>]` ("+1 level", Shift: 5 levels) or `[sns:skill:<hero id>:*]`
  ("Spend automatically") as a direct message with no recipient. The server's prefix on `RouteMessage` takes every
  message containing `[sns:skill:` before the recruiting-rights check, handles it and drops it: Coop routes nothing,
  so no other player sees it.
* The server trusts only the hero id, skill id and level count. It checks, in order: manual spending on
  (`skills.pool.coop_requests`), pool on, it is the authority and has the game's skill XP methods, 1–100 levels, the
  hero exists and is alive, the sender plays the hero or (Coop's player registry) controls the leader of the hero's
  clan while no other player plays the hero, the hero pools XP, the skill exists and is below the cap, and the pool
  pays for its next level (`SkillPool.CanRaise`; for "Spend automatically": `SkillPool.AutoInvest` on a copy would buy
  at least one level). It then spends with `SkillPoolService.TryRaise` / `AutoInvest`, the calls the single-player
  screen makes, and logs one line per request (`[skills.pool.requests] <controller id> spent <hero>'s pool: ...` or
  `refused ...`).
* The sender alone gets Coop's system chat line ("[Chat] Skill pool: Rolf: Riding +2 (now 57)." or the reason nothing
  was spent; sent without a recipient so Coop opens no direct-message tab). The client's screen shows it on its
  status line. The new levels and XP reach the client through Coop's normal sync; the open screen compares the shown
  hero's levels, XP and focus every half second and refreshes when they change. One request at a time: the buttons
  wait for the answer, at most 10 seconds.
* Who is spent automatically in co-op: while players can spend by hand, `skills.pool.auto_invest` applies as in
  single-player ("Companions and family" leaves the heroes in Coop's player registry to their players); otherwise
  every pooled hero, as before. The server logs the mode once per campaign ("Skills (co-op server): ..."). Focus
  points still reach the server (character developer ApplyChanges) and steer automatic spending.
* A client decides whether its screen sends requests from its own process: the setting (the campaign's), the chat
  router hook and the skill XP methods (Coop requires the same Coop and mod versions on host and clients, so they
  resolve as on the host), plus its own chat service and controller id. The host's answers correct it: "spending by
  hand is off", "the pool is switched off" or "the host's game can't spend", or Coop's own "Choose a player before
  sending a direct message." bounce (the host has no hook; the client replaces that line with an explanation), turn
  the screen read-only for the rest of the session.
* Settings (multiplier, cap, toggles) are the campaign's, i.e. the host's, delivered with the save on join.
* Control-group presets are personal files; each client applies them to its own troops, which that client simulates.
  Nothing has to be synchronised.

## Save safety

* No new save data: the pool is the XP vanilla already stores above each skill's level; presets are local files
  (`Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\ControlGroups\<campaign>__<hero>.txt`); settings use
  the infrastructure's single settings string.
* Removing the mod or switching the pool off: banked XP stays in vanilla's data; vanilla converts it into levels of the
  skill holding it on that skill's next XP gain (capped at vanilla's 1023). Skills already above 1023 keep their level.
* Switching the level cap off or lowering it never lowers levels; it only stops further gains above the new cap.

## Co-op risks and limits

* Player clans on the server come from Coop's `GameInterface.Services.Players.PlayerManager.TryGetControlledObjectInfo`
  (reflection). If a Coop update renames it, the server treats nobody as a player clan: no x4, no pool (warning in
  the log); clients then still show only their own clan in the UI.
* Co-op manual spending depends on Coop's chat internals (written against v0.1.8, found by reflection, shared with the
  recruiting rights): `ServerChatHandler.RouteMessage` (+ `playerManager`, `SendSystemMessage`),
  `ChatService.Receive` / `Initialize` (+ `network`, `controllerIdProvider`), the chat message structs and
  `PlayerManager.TryGetControlledObjectInfo`. Missing on the server: the host spends every pool automatically, as
  before (logged once). Missing `SendSystemMessage` only: requests still work, answers are only in the host's log; the
  client's screen says "No answer from the host yet" after 10 seconds and still refreshes when the levels arrive.
* If a client can't send while the host takes requests (a client-only Coop mismatch), its screen stays read-only with
  a "can't send" note, and under the default "Companions and family" the host does not spend that player's own
  character automatically: the XP stays in the pool. Workaround: `skills.pool.auto_invest` = Everyone, or
  `skills.pool.coop_requests` off.
* The server consumes every chat message containing `[sns:skill:`; a player who types that in chat gets "the request
  couldn't be read".
* A host who changes campaign settings mid-session changes them for itself only; players get them on their next join.
  For `skills.pool.coop_requests` the host's answer turns a client's screen read-only at once; a client that still
  has it off while the host turned it on stays read-only (its character is then not spent automatically) until it
  rejoins.
* Control groups need the local player to be the battle's general on that machine (`Team.IsPlayerGeneral`); in co-op
  battles a player who is not the general keeps vanilla groups. Formation membership of puppets on other machines is
  not changed (it does not drive their movement).
* Untested in a live game (no game launch allowed): Gauntlet layout, sprite availability on every screen, and
  formation positioning when troops move into a previously empty group are the parts to watch in playtests. Co-op
  manual spending is covered by unit tests of the tag, the check and the pool facts only; the chat round trip, the
  answer line, the screen refresh on synced values and the daily reminder on clients need a co-op playtest.

## Playtest checklist

1. Main menu: click "Scarcity & Steel". Expect the settings window (areas left, rows right, tooltip on hover). Change
   "XP multiplier" with +/- (Shift, Ctrl), press Save: status shows the settings.ini path; reopen: value kept. Esc closes.
2. New sandbox campaign, open Esc menu: entry "Scarcity & Steel" second in the list. Settings show "This campaign's
   settings". Change a value, Close: first press warns, second closes without saving. Save as defaults: main menu shows it.
3. On the map press Ctrl+F10 / Ctrl+F9 / Ctrl+F11: settings / Skill pool / presets open; the same key closes them;
   the campaign clock stops while a window is open (single-player).
4. Fight or ride: skill XP gains are x4 compared with `skills.xp_boost.enabled` off (character screen XP bars,
   console `sns.status` shows "your pool ... XP"). The main hero's skills do not level up by themselves.
5. Next day: yellow reminder "you have N unspent skill XP" with the hotkey. Skill pool: Riding shows XP held; Trade "+1
   level" works while Riding's held XP drops by the cost; Shift-click raises up to 5. "Spend automatically" spends by focus.
6. Companions: after an hour of travel their pools are spent (levels rise in their focus skills).
7. Character screen of a hero above its learning limit: learning rate no longer shrinks (compare toggle off).
8. Cheat console `campaign.add_skill_xp_to_hero <YourName> | Riding | 100000000` (repeat; or `skills.xp_mult` 50): the
   XP lands in the pool (Riding's held XP grows, no level-up). Spend with Shift+"+1 level" on any skill: levels pass
   1023 and stop at 2332 ("max" in the cost column). `campaign.set_skill_player` stays capped at 300 by the game.
9. Party screen with tier-4 and tier-5 archers: Ctrl+F11, put tier 5 in group 2 and tier 4 in group 3 (or tiers 1-5 in
   groups 1-5). Start a field battle as commander: in deployment and after it, the order bar shows the troops in those
   groups; groups that were empty start next to the group the troops came from. Reinforcements join their preset group.
10. Join the battle as a non-leader in an AI army: groups stay vanilla (by design).
11. Co-op (host + client): client's settings screen is read-only with the host note, Interface area still editable;
    host's log shows "Skills (co-op server): players spend their own pools by hand ..." once, and companions' pools
    spent hourly; both players see the same skill levels. Client's presets apply to the client's own troops in a
    battle the client commands.
12. Co-op manual spending (host + client, `skills.pool.coop_requests` on): client opens the Skill pool on its own
    character; the note adds "The host checks and spends each request ...". "+1 level" on Trade: status "Request sent to
    the host: Trade +1. Waiting for its answer...", then "Name: Trade +1 (now N)." and the chat line "[Chat] Skill
    pool: ...". Trade's level and the unspent XP update within a second; Shift-click buys up to 5; "Spend
    automatically" answers "spent automatically, N levels". A companion works the same. Host log: one
    `[skills.pool.requests]` line per click. The other player's character is not listed. Your own character is not
    spent hourly (Companions and family). With `skills.pool.coop_requests` off before the session: the screen is
    read-only with the focus note and the host spends everyone hourly.

## Decisions

* Pool = XP above each skill's current level in vanilla's own storage, so Coop syncs it and saves need nothing new.
* Pooled heroes never level by themselves (`GetSkillLevelChange` = 0); levels come only from spending, so XP is really shared.
* Spending writes through `SetSkillXp` + `ChangeSkillLevelFromXpChange`, the exact calls vanilla uses for a level-up, for sync and notifications.
* x4 applies to skill XP (GenericXpModel multiplier, like vanilla's own multiplier); character-level XP stays vanilla so focus/attribute pacing is unchanged.
* "+N levels" grants (character creation, education, cheats) are neither boosted nor paid from the pool; they add the level's cost on top.
* Level cap 2332 by continuing the vanilla XP formula past 1024 (scaled to meet vanilla at 1024); 2334 is the most an Int32 XP value can hold.
* No decay = ignore the over-limit learning penalty for player clans only; the learning limit itself is shown unchanged.
* Co-op manual spending rides Coop's existing chat (as the recruiting rights do): a hidden tag sent as a direct
  message without a recipient, handled and dropped by the server's one router prefix. No new network messages, no
  compile-time Coop reference; the other player never sees a request.
* The tag is the whole message (exactly one tag, ASCII ids of up to 64 characters, 1–100 levels in plain digits), so
  it can't hide in normal chat and never parses as a recruiting-rights tag (`[sns:skill:` vs `[sns:<kind>:`) or the
  other way round.
* The server decides everything from its own game state (ownership, pool, cap, cost) and spends through the
  single-player screen's own calls, so sync, notifications and maths are identical; the client sends ids and a count.
* Answers are Coop's own system lines to the sender. The screen refreshes from the synced values, not from the answer,
  so it never shows numbers the server hasn't sent; one request in flight per client keeps it honest and spam-free.
* Automatic spending falls back to everyone whenever the server can't take requests, so no pool piles up unspendable;
  focus points steer it, as before.
* Main hero spends by hand in single-player by default (the spec's "can be spent on any skill"); companions and family
  automatically. Co-op players get the same split while they can spend by hand.
* Presets keyed by troop id (= type and tier), stored per campaign and hero on the local machine, so co-op needs no sync.
* Presets apply after spawn (next tick, once the spawn batch ended) and again at deployment end, using the game's own "transfer troops" steps (copy orders/position into an empty group).
* Only the player's own party's regular troops, only when the player commands the battle; heroes, banner bearers and detached agents are left alone.
* Settings window is a Gauntlet layer on top of the current screen (main menu, map, party screen) instead of a new screen, so it works everywhere with one code path.
* Interface settings are personal (local defaults) and editable even by co-op clients; hotkeys must never depend on the host.
* Main-menu entry always stays, so the screen can be switched back on.
