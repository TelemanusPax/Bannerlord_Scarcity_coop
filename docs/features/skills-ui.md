# Skills, control-group presets and the settings screen

Work package F. Spec: section 7 (skills), the control-group part of section 8, and the in-game settings screen.
Imp #5 replaced the Skill pool window with the skill tree and dropped attribute and focus points from learning.

## Features and settings

### Skills (spec 7, Imp #5) — area "Skills"

"Player, companions and family" = every hero of a player clan (single-player: `Clan.PlayerClan`; co-op: clans whose
leader Coop's PlayerManager lists as a player). Since 1.13.0 AI lords learn at the same flat rate, at 75% of a player's XP,
and have the same cap (DECISIONS SK47-SK49); the game picks their perks, one of each pair. Everyone else is vanilla.

How they develop: everything they do earns skill XP as in the game (x4, and since 1.5.0 x20 for companions and
family, x17 since 1.12.0, when they began to take their perks by themselves; at one flat learning rate, no learning limit), and winning battles, tournaments and quests adds more. All of
it banks in one skill XP pool per hero, which buys levels in **any** skill at the vanilla cost of each level. Levels
unlock the perk tiers. Since 1.13.0 the whole clan earns 90% of these amounts. Companions and family take both perks of every tier by themselves (1.12.0); a player's own
character takes them in the skill tree. Attribute and focus points do nothing for them (in
v1.5.7 the game reads them only for the learning rate and limit), and nothing asks for them any more.

| Setting | Default | What it does |
|---|---|---|
| `skills.pool.enabled` | true | Skill XP pool. Their skills stop levelling by themselves; skill XP banks in the pool and buys levels in any skill on the skill tree (riding XP can buy Trade and the other way round). A level costs exactly the vanilla XP step. |
| `skills.pool.auto_spend` | Nobody | (1.12.0, DECISIONS SK46; replaces `skills.pool.auto_invest`, default Companions and family) Who has the pool spent automatically every hour: Companions and family / Everyone / Nobody. The others' XP waits until it is spent by hand on the skill tree. In co-op this applies while players can spend by hand (next row); otherwise the host spends every pool automatically. |
| `skills.pool.coop_requests` | true | Co-op: players buy levels and take perks for their own character and their clan in the skill tree, as in single-player. Each click goes to the host as a request over Coop's chat; the host checks it and applies it. Off, or if Coop's chat can't be used: the host spends every pool automatically every hour, and perks are taken in the Classic view (the game's character screen), whose changes Coop sends to the host. |
| `skills.pool.auto_pick` | Skill that earned it | How automatic spending picks skills. "Skill that earned it": each skill levels from its own XP, as in vanilla (victory awards are spread over the hero's skills by level, so they follow what the hero uses). "Best three skills": the whole pool goes to the hero's three highest skills, the lowest of the three first. Replaces `skills.pool.auto_mode` and its "By focus points" choice. |
| `skills.pool.reminder` | true | Daily message when your own pool can buy a level, saying how to open the skill tree (single-player, and co-op players who spend by hand). |
| `skills.tree.replace_character_screen` | true | The character screen (C key and the character button on the campaign map, also from another screen's navigation bar) opens the skill tree instead. The tree's "Classic view" button still opens the game's own screen. Inside scenes (towns, battles) the game's screen stays. |
| `skills.tree.hide_level_up_alert` | true | Character level-ups no longer light up the character button (their attribute and focus points do nothing while flat learning is on). New perks to take still do. |
| `skills.tree.milestone_step` | 250 (50–1000) | Above the last perk tier the tree shows a mastery stretch up to the level cap, with a marker every this many levels. |
| `skills.tree.both_perks` | true | Once one perk of a tier is taken, the other one can be taken as well on the skill tree ("Also take (N XP)"), paid with skill XP from the hero's pool; both perks then work (the game keeps both of a pair active). Player, companions and family; needs the pool. The game's own character screen (Classic view) still allows one perk per tier. |
| `skills.tree.second_perk_percent` | 10 (0–100) | Price of that second perk: this percentage of the XP a skill needs from level 0 to the tier's level, at least 1 XP. At 10%: 635 XP for a tier at 25, 3,458 at 50, 385,110 at 275. Taken from the hero's pool, the perk's own skill's unspent XP first, then the skills holding the most; no skill loses a level. |
| `skills.auto_perks.enabled` | true | (1.12.0, DECISIONS SK44) Companions and family of a player clan (children included, the human players' own characters not) take every perk their skills reach, both of each pair, at once and free. Switched off, perks they have stay. |
| `skills.auto_perks.xp_percent` | 85 (10–100) | (DECISIONS SK45) While that is on, they earn this share of the skill XP they would earn otherwise, from what they do and from awards. |
| `skills.awards.enabled` | true | Skill XP into the pool for won battles (field battles, sieges, raids, hideouts: any map event with a winner), won tournaments and finished quests. With the pool off it goes straight into the skills (1.9.0; DECISIONS SK43). |
| `skills.awards.xp_per_enemy_strength` | 400 (0–5000) | Battle award for **every** hero of a player clan in the winning parties: the strength of the enemies defeated (troop power of every enemy killed or wounded, a tenth of it for those who fled; a recruit about 0.7, a tier-3 soldier 1.3, a tier-6 elite 2.6) times this. It is the game's casualty strength or, when larger, what the battle recorded as each defeated party's losses (1.7.6, DECISIONS SK42). About 50 ordinary troops beaten give 15,000 to 25,000 XP. Not multiplied by the XP multiplier. |
| `skills.awards.tournament_xp` | 6000 (0–1,000,000) | For a hero of a player clan who wins a tournament. |
| `skills.awards.quest_xp` | 4000 (0–1,000,000) | For the player's character when a quest ends successfully. |
| `skills.xp_boost.enabled` | true | Skill XP multiplier for their skill XP ... |
| `skills.xp_mult` | 4 (1–50) | ... of x4, on top of whatever the game already applies. |
| `skills.companion_xp.enabled` | true | (1.5.0; DECISIONS SK41) Extra skill XP for companions and family: the heroes of a player clan who are not human players (in co-op, neither player's own character). Their skill XP is multiplied by the value below on top of the x4, so at 4 and 5 they learn 20 times as fast as in vanilla, you 4 times. Also works with `skills.xp_boost.enabled` off (then x5 alone). "+N levels" grants are never multiplied, and character level is not affected (the game adds raw XP to it). |
| `skills.companion_xp.mult` | 5 (1–50) | ... that extra multiplier. |
| `skills.flat_learning.enabled` | true | Learning rate ignores attributes and focus: every skill learns at the rate below, and the learning limit is the level cap (no limit). Off: vanilla learning rates and limits. |
| `skills.learning_rate` | 5 (0.5–20) | That rate (vanilla gives 5.25 for a skill with attribute 3 and two focus points). |
| `skills.no_learning_decay` | true | With flat learning off: the learning rate no longer falls past the learning limit (the over-limit penalty is ignored). |
| `skills.max_level.enabled` | true | Skills can rise past vanilla's 1023 ... |
| `skills.level_cap` | 350 | (1.13.0, DECISIONS SK47; replaces `skills.max_level`, 2332) ... up to this level, for every hero. A hero who is above it keeps the level and learns no more in that skill. Past level 1024 the XP curve continues the vanilla curve. |
| `skills.clan_xp_percent` | 90 | (1.13.0, SK48) The players' whole clans earn this share of the configured skill XP, awards included. |
| `skills.lords.enabled` | true | (1.13.0, SK49) AI lords learn at the flat rate and up to the level cap. |
| `skills.lords.xp_percent` | 75 | (1.13.0, SK49) Their share of a player's configured skill XP. |

Skills, perks and skill effects are vanilla; what changes is how levels are earned and where perks are taken.

#### Cleave (1.3.0; DECISIONS SK37–SK40) — the player's own character only

| Setting | Default | What it does |
|---|---|---|
| `skills.cleave.enabled` | true | Your own character's swings cut through the first man into the next. |
| `skills.cleave.polearm_skill` | 250 (0–2334) | Polearm must be above this to cleave with a swung two-handed polearm (weapon class TwoHandedPolearm). |
| `skills.cleave.two_handed_skill` | 250 (0–2334) | Two Handed must be above this to cleave with a weapon of the Two Handed skill (two-handed swords, axes, maces). |
| `skills.cleave.force_kept` | 0.6 (0.5–0.95) | Share of the swing's force carried into the next man: 60% into the second, 36% into the third. |
| `skills.cleave.max_men` | 3 (2–10) | Most men one swing goes through. |

How: a damage-model decorator (no Harmony patch). The game carries a swing on into the next man while it has
momentum left (1 at the start; a swing with less than 0.25 left stops) and the blade slices through rather than
sticking or bouncing. Vanilla gives momentum after a hit only to two-handed axes and maces (half, less what armour
absorbed). For a qualifying swing of the agent this game's player controls, the decorator keeps `force_kept` of the
momentum after each man (never less than vanilla), up to `max_men` men, and turns a *stuck* or *bounced* reaction into
*sliced through* while momentum is left. Later men are hit with that share of the swing's force (the game scales a
swing's magnitude by its remaining momentum). Never: thrusts, shield blocks, hits on a shield on the back, hits that
do no damage, hits with the weapon's handle (another bone), kicks and bashes, couched lances, horse charges.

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
* Right: the selected skill as a tree, growing upwards from level 0 to the level cap. The tree scrolls inside its area
  (mouse wheel or the scrollbar on the right) and opens at the bottom, level 0, whenever another skill or hero is
  shown; taking a perk or buying levels keeps the scroll position. The trunk fills up to the current level; a "Level
  N" marker sits on the trunk at the level (just past a node it would cover, with a notch at the exact level). Every
  perk tier is a node at the level it needs; its two alternative perks sit left and right of the node as cards
  (560 wide): the game's perk icon, the name, the state or a button, and below them the game's own effect texts, the
  primary and the secondary effect each on its own line, worded as the character screen's tooltip words them
  ("(Captain) +5% charge damage ... (Land only)"). All cards of a skill are as tall as its longest text needs
  (`PerkCardText`); a text that still doesn't fit is shrunk by the game. Hovering a card shows the game's full
  tooltip as well. Card states: "Taken"; a Take button (ready); "Needs N" (level not reached); "Take the tier below
  first"; "Other perk chosen" (greyed, with `skills.tree.both_perks` off); and, with it on, an "Also take (N XP)"
  button on the other perk of a taken pair: active when the window may take perks and spend the pool and the pool
  holds N, and the card gets a gold rim then. Above the last tier: the mastery stretch up to the cap, with a mark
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
| `control_groups.enabled` | true | Per-troop control groups: each troop type **and tier** (troop id) can get its own group 1–8; troops without a preset go to their usual group. Works with any number of troops. |
| `control_groups.reapply_after_deployment` | true | When deployment ends, troops the order-of-battle screen sorted elsewhere go back into their preset group. |
| `control_groups.party_button` | true | A "Control groups" button at the bottom centre of the party screen, above Cancel/Done (campaign map, your own party), that opens the editor. A campaign setting (in co-op the host's). |

Editor: the "Control groups" button in the party screen (bottom centre, just above the game's Cancel/Done buttons;
hidden while the upgrade or recruit popup is open; its tooltip names the hotkey), the hotkey Ctrl+F11 (party screen or map), or the settings screen's
"Control groups" button. Lists the party's troops (plus troops that already have a preset; "Show upgrade lines" adds
every troop they can upgrade into). Click a group to cycle 1..8/usual, `<`/`>` cycle, `x` clears. Saved immediately.
Group names follow the game's slots: 1 Infantry, 2 Ranged, 3 Cavalry, 4 Horse archers, 5 Skirmishers, 6 Heavy
infantry, 7 Light cavalry, 8 Heavy cavalry. The editor's first line says that presets apply from the next battle you
command, with any number of troops.

Small battles: with fewer than 20 troops the player can control, the game skips the order-of-battle screen
(`SandboxBattleInitializationModel.CanPlayerSideDeployWithOrderOfBattle`) and `DeploymentMissionController` finishes
deployment at once. Presets don't wait for that screen: `ControlGroupMissionLogic` moves each troop into its group as
it spawns and again when deployment ends, so they apply with any number of troops. Nothing unlocks later.

The party-screen button (`PartyScreenButton`, movie `SnsPartyButton.xml`) is its own small Gauntlet layer (order 50,
mouse input only, the movie's root takes no events) added to the party screen while it is in front in the normal
mode (`PartyState.PartyScreenMode.Normal`; not in loot, prisoner, donation or quest screens) and removed as soon as it
isn't. The party screen keeps its keyboard, focus and every click outside the button. No Harmony patch, no change to
the game's prefab. The click opens the editor on the next frame, as the hotkey does.

### Settings screen — area "Interface" (all personal: saved on this machine only)

| Setting | Default | What it does |
|---|---|---|
| `ui.settings_screen.enabled` | true | Esc-menu entry in the campaign and all hotkeys. The main-menu entry always stays. |
| `ui.hotkey_modifier` | Ctrl | Modifier for the hotkeys (None/Ctrl/Alt/Shift). |
| `ui.hotkey_settings` | F10 | Settings screen in the main menu, on the campaign map (also with its Esc menu open) and on other campaign screens; not in battles (1.7.2). |
| `ui.hotkey_skill_pool` | F9 | Skill tree on the campaign map (label "Hotkey: skill tree"; the key keeps its old id so saved choices carry over). |
| `ui.hotkey_control_groups` | F11 | Control-group presets in the party screen or on the map. |

Ways in (all native Gauntlet, no MCM/UIExtenderEx/ButterLib): main menu entry "Scarcity & Steel" and campaign Esc
menu entry "Scarcity & Steel"; Ctrl+F10 in the main menu, on the campaign map and on other campaign screens but
battles (1.7.2). Both edit this machine's settings (`SettingsService.SaveLocalDefaults`), which are global since 1.7.2
(DECISIONS S14): every campaign this machine runs uses them, and a running one takes them at once. The other hotkeys
work on the campaign map only (Ctrl+F11 also in the party screen). A press that does nothing logs why
("[settings-ui] the settings hotkey did nothing: ..."), and each window opened and the Esc entry are logged. One area per tab on
the left, every setting of the catalogue on the right: switch for toggles, -/+ for numbers and choices (Shift x10,
Ctrl /10), "Default" per row, tooltip with help, range and default (hover the setting's name). Save / Undo changes /
Area to defaults / Close (warns once about unsaved changes; Esc closes without saving). Read-only with SettingsService's reason on co-op clients, except the personal Interface area. The name and
its tooltip are one hover area (as on the perk cards, SK27); before, the name took the hover itself and the tooltip
did not show.

## Where it runs

| Part | Runs on |
|---|---|
| `SnsGenericXpModel` (x4; since 1.5.0 x5 more for companions and family) | every machine; only the authority's XP gains matter (Coop blocks client XP writes). The players' own characters are told apart from their companions and family with Coop's `HeroExtensions.IsPlayerHero` (reflection, the recruiting rights' lookup); single-player: the main hero |
| `SnsCharacterDevelopmentModel` (flat learning rate and no learning limit, curve past 1024, level cap, pool "no self-levelling", no decay) | every machine, deterministic (hero data + settings) |
| HeroDeveloper patches (learning-rate context, "+N levels" grants) | every machine; grants write only where vanilla would (authority) |
| `SkillAwardBehavior` (victory, tournament and quest XP) | authority only (single-player, Coop server); the green chat line only where a local player gets the award (single-player) |
| `SkillPoolBehavior` hourly auto-spend | authority only (single-player, Coop server); in co-op it also logs once per campaign who spends pools |
| Skill tree window (`SkillTreeScreen`, `SkillTreeVM`) | machines with a local player. Single-player: buys levels (`SkillPoolService`) and takes perks (`SkillPerks`, vanilla `HeroDeveloper.AddPerk`) itself. Co-op client: sends a request (`SkillRequestClient`) and changes nothing itself; read-only when requests are off or can't be sent |
| Character screen redirect (prefixes on `MapScreen.OpenCharacterDevelopmentScreen` and both `CharacterDeveloperNavigationElement.OpenCharacterDeveloperScreenAction` overloads) | machines with a local player (`NetworkRole.HasLocalPlayer`); everywhere else the original runs |
| Level-up alert (prefix and postfix on `ViewDataTrackerCampaignBehavior.OnHeroLevelledUp`: the flag is put back) | every machine; acts only for that machine's main hero |
| Second perk of a tier ("Also take": `SkillPerks.TryPickSecond` = `SkillPoolService.TrySpend` + `HeroDeveloper.AddPerk`) | where the window can act: single-player itself; co-op client: a request to the host, which checks and applies it |
| Perk card texts and sizes (`SkillPerks.CardText`, `PerkCardText`) | local UI; reads the game's perk texts only |
| Request check, spending and perk picks (`SkillRequestServer`, prefix on Coop's `ServerChatHandler.RouteMessage`, shared with the recruiting-rights messages) | Coop server only |
| Host answers to the window and refresh on synced values (prefix on Coop's `ChatService.Receive`, application tick) | co-op clients |
| Daily reminder | single-player; co-op clients that spend by hand |
| `ControlGroupMissionLogic` | machines with a local player (single-player, co-op clients); only agents this machine simulates |
| Preset store, settings screen, hotkeys, menu entries | local UI on machines with a player |
| Party-screen "Control groups" button (`PartyScreenButton`, ticked by `ControlGroupsFeature`) | local UI on machines with a player (`NetworkRole.HasLocalPlayer`); never on the Coop server |

## How state reaches both players (co-op)

* Pool, levels, XP and perks live in vanilla data Coop synchronises: `HeroDeveloper._skillXps` (written via vanilla
  `SetSkillXp`), the hero's skills (written via vanilla `ChangeSkillLevelFromXpChange` -> `Hero.SetSkillValue`, which
  also raises the level-up notification) and the hero's perks (`HeroDeveloper.AddPerk` -> `Hero.SetPerkValueInternal`,
  which Coop's own `SetPerkValuePatch` publishes from the server to every client, raising `OnPerkOpened` there). The
  server spends pools, hands out awards and takes perks; clients see the result like any vanilla change.
* Victory awards: the server's listeners on `MapEventEnded`, `TournamentFinished` and `OnQuestCompletedEvent` put the
  XP in with `SetSkillXp` (`SkillPoolService.Deposit`). Clients see a bigger pool in the skill tree; the server logs
  one line per award ("Skills: battle won (FieldBattle, enemy strength 31.5): 12600 skill XP each for ..."). The green
  chat line is single-player only. Until 1.7.5 a co-op battle that the players fought themselves gave nothing: Coop
  records its losses per party, and the game's total, which the award read, stayed 0. Since 1.7.6 the award adds up the
  parties' recorded losses when the total is lower (DECISIONS SK42).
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
* Second perks ("Also take (N XP)") use the same tag family with the price the client's tree showed:
  `[sns:skill:<hero id>:+<perk id>:<price>]` (1 to 999,999,999,999 XP in plain digits, no leading zero; the longest
  tag still fits Coop's 240-character client limit). A tag with a price is always a second perk; without one, a free
  pick as before. The server checks, in order: requests on; second perks on (`skills.tree.both_perks`) and the pool
  on; it is the authority and can spend; the hero; ownership as above; the hero pools XP; the perk exists; the tree
  allows it as a second perk (`SkillTree.CheckSecondPick`: the other perk of its pair taken, this one not, the level
  reached); its own price from its own settings (`SkillTree.SecondPerkCost`) is not above the client's price (else
  "the host's price for <perk> is higher than your skill tree showed (its settings differ); nothing was spent."); and
  the pool pays it (`SkillRequests.CanPay`). It then charges its own price through `SkillPerks.TryPickSecond` (the XP
  with `SetSkillXp`, the perk with `AddPerk`, both synced by Coop) and answers "Skill tree: Rolf also took Nomadic
  Traditions (635 XP from the pool).".
* The sender alone gets Coop's system chat line ("[Chat] Skill tree: Rolf: Riding +2 (now 57).", "Skill tree: Rolf
  took Nomadic Traditions." or the reason nothing changed; sent without a recipient so Coop opens no direct-message
  tab). The client's window shows it on its status line. The new levels, XP and perks reach the client through Coop's
  normal sync; the open window compares the shown hero's levels, XP and perks every half second and refreshes when they
  change. One request at a time: the buttons wait for the answer, at most 10 seconds.
* Who is spent automatically in co-op: while players can spend by hand, `skills.pool.auto_spend` applies as in
  single-player (default: nobody); otherwise
  every pooled hero. The server logs the mode once per campaign ("Skills (co-op server): ..."). Automatic spending
  reads only the hero's skill levels and XP and `skills.pool.auto_pick`, so it is the same on every machine.
* Perks of companions and family (1.12.0, `AutoPerks`, `AutoPerkBehavior`): the server takes them with `AddPerk` when a
  skill rises or somebody joins the clan (`HeroGainedSkill`, `NewCompanionAdded`, `OnHeroChangedClanEvent`), on the first tick after a load (before a player has joined) and every hour; they reach
  the players through Coop's perk sync, or with the save they join with. The log has a line per hero ("Skills: <hero>
  took 6 perk(s) at Polearm 75.").
* Classic view in co-op: the game's character screen opens on the client (Coop blocks it only on the server); its
  "apply" goes to the host through Coop's own character-developer sync, so perks taken there arrive like any other.
* A client decides whether its window sends requests from its own process: the setting (the campaign's), the chat
  router hook and the skill XP methods (Coop requires the same Coop and mod versions on host and clients, so they
  resolve as on the host), plus its own chat service and controller id. The host's answers correct it: "spending by
  hand is off", "the pool is switched off" or "the host's game can't spend", or Coop's own "Choose a player before
  sending a direct message." bounce (the host has no hook; the client replaces that line with an explanation), turn
  the window read-only for the rest of the session.
* Companion and family XP (1.5.0): the same XP model on every machine, and only the server's XP gains count, so
  each player's own character gets x4 and the rest of the players' clans x20 through Coop's normal XP sync. Nothing
  new travels.
* Settings (multiplier, cap, rates, awards, toggles) are the campaign's, i.e. the host's, delivered with the save on
  join. The Interface hotkey is personal.
* Control-group presets are personal files; each client applies them to its own troops, which that client simulates.
  Nothing has to be synchronised. The party-screen button is local UI; its setting is the campaign's (the host's).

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
* Second perks are ordinary perks in the game's own data, and their price is XP taken out of vanilla's own skill XP;
  nothing new is saved. Without the mod, or with `skills.tree.both_perks` switched off later, perks already taken
  stay taken and keep working (the game keeps both perks of a pair active; its character screen then shows both).
* The party-screen button and the perk card texts save nothing.
* The companion and family multiplier (1.5.0) saves nothing: it is a model. A campaign saved with 1.4.0 loads as
  before, and the extra XP starts with the next gain.
* Perks taken by companions and family are ordinary perks too: they stay without the mod or with the rule switched off.
* `skills.pool.auto_mode` was renamed to `skills.pool.auto_pick` with new choices; a campaign saved with the old key
  just gets the new default ("Skill that earned it") instead of a choice that now means something else.

## Co-op risks and limits

* Player clans on the server come from Coop's `GameInterface.Services.Players.PlayerManager.TryGetControlledObjectInfo`
  (reflection). If a Coop update renames it, the server treats nobody as a player clan: no x4, no x5 for companions
  and family, no flat learning, no pool, no awards (warning in the log); clients then still show only their own clan
  in the UI.
* Companion and family XP (1.5.0) also needs Coop's `HeroExtensions.IsPlayerHero` (reflection, shared with the
  recruiting rights) to leave out the players' own characters. If a Coop update renames it, the server counts no hero
  as a player (a warning in the log), so the players' own characters get the extra x5 as well.
* Co-op requests (levels and perks) depend on Coop's chat internals (v0.1.8 and v0.1.9, found by reflection,
  shared with the recruiting rights): `ServerChatHandler.RouteMessage` (+ `playerManager`, `SendSystemMessage`),
  `ChatService.Receive` / `Initialize` (+ `network`, `controllerIdProvider`), the chat message structs and
  `PlayerManager.TryGetControlledObjectInfo`. Missing on the server: the host spends every pool automatically (logged
  once) and perks go through the Classic view. Missing `SendSystemMessage` only: requests still work, answers are only
  in the host's log; the client's window says "No answer from the host yet" after 10 seconds and still refreshes when
  the change arrives.
* If a client can't send while the host takes requests (a client-only Coop mismatch), its window stays read-only with
  a "can't send" note, and the host spends none of that player's heroes automatically: the XP stays in the pool.
  Workaround: `skills.pool.auto_spend` = Everyone, or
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
* Second perks in co-op: the price the client shows comes from the campaign settings it got on join; if the host
  changed `skills.tree.second_perk_percent` since, the host refuses a higher price ("nothing was spent") and charges
  its own when it is lower. Both perks of a pair reach the clients through Coop's perk sync like any perk; how Coop's
  character screen on a client shows a pair with both perks taken is untested.
* The party-screen button looks for the game's `GauntletPartyScreen` as the top screen and the party state's
  `PartyScreenMode`; a Coop or game update that replaces the party screen hides the button (the hotkey stays). Its
  layer is added and removed by the mod itself every frame the conditions change; if creating it ever throws, it is
  logged once and not retried until the next campaign.
* Control groups need the local player to be the battle's general on that machine (`Team.IsPlayerGeneral`); in co-op
  battles a player who is not the general keeps vanilla groups. Formation membership of puppets on other machines is
  not changed (it does not drive their movement).
* Untested in a live game (no game launch allowed): the tree's Gauntlet layout (positions are computed for the
  1820 x 1040 panel), the scrollable tree (opening at the bottom, the mouse wheel over the cards), how well the card
  height estimate fits the game's text layout in other languages, perk icon sprites outside the character screen, perk
  tooltips, the party-screen button's place and click-through, the redirect from the navigation bar, and formation
  positioning when troops move into a previously empty group are the parts to watch in playtests.
  Co-op requests are covered by unit tests of the tags, the checks and the pool and perk facts only; the chat round
  trip, the answer line, the refresh on synced values, perk sync and the daily reminder on clients need a co-op
  playtest.

## Playtest checklist

1. Main menu: click "Scarcity & Steel". Expect the settings window (areas left, rows right; hovering a setting's name
   shows its help, range and default). Change "XP multiplier" with +/- (Shift, Ctrl), press Save: status shows the
   settings.ini path; reopen: value kept. Esc closes.
2. New sandbox campaign, open Esc menu: entry "Scarcity & Steel" second in the list. Settings show "Your settings, for
   this campaign and every campaign you play or host". Change a value, Close: first press warns, second closes without
   saving. Change it again and Save: the main menu's settings show it too.
3. On the map press Ctrl+F10 / Ctrl+F9 / Ctrl+F11: settings / skill tree / presets open; the same key closes them;
   the campaign clock stops while a window is open (single-player).
4. Skill tree look: on the map press C (or the character button on the map bar). Expect the skill tree, not the
   game's character screen: "You" in the hero selector, the "Skill XP to spend" box, the 18 skills on the left under
   Vigor / Control / Endurance / Cunning / Social / Intelligence (icon, level, bar, "next 25"). Right: the selected
   skill's trunk from 0 up to 350 with a node at each perk tier's level (25, 50, ...), two perk cards per node with
   the game's perk icons and, on each card, the perk's effect texts (primary and secondary on their own lines, e.g.
   "(Captain) ..."), readable without hovering and not cut off; hovering a card still shows the game's tooltip with
   the same texts. The tree opens at the bottom (level 0) and scrolls with the mouse wheel over the cards or the
   scrollbar; "Level N" on the trunk, never on top of a node; above the last node the mastery caption and marks every
   250 levels. Click another skill: the right side switches and starts at the bottom again. C, Esc or Close closes.
   Repeat at a smaller interface scale (Options > Video > UI scale) and at 1920 x 1080: nothing overlaps.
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
9. Perks: at Trade 25 the node lights up and both cards show a Take button. Take one: "Taken"; the other card shows
   "Also take (635 XP)" (active with at least 635 XP in the pool, gold rim; greyed otherwise); the badge on the left
   drops; the Classic view shows the same perk taken. With Trade at 50 and no tier-1 perk, tier-2 cards say "Take the
   tier below first". The scroll position stays where it was after each click.
   Second perk: press "Also take (635 XP)": status "You also took <perk> (635 XP from the pool).", both cards "Taken",
   the pool 635 lower, Trade's unspent XP used first (its "XP earned in this skill" line drops), no level lower
   anywhere. The Classic view shows both perks of the pair taken. `skills.tree.second_perk_percent` 20: the button
   reads 1,270 XP. `skills.tree.both_perks` off: the other card says "Other perk chosen" and has no button.
10. Character level-up (Classic view shows the new level): no alert on the character button. A perk becoming
    available still lights it; opening the tree clears it.
11. Companions: `>` to a companion: "Companion - the pool is spent automatically every hour"; after an hour of travel
    their pools are spent; with "Best three skills" everything goes to their three best skills. Take a perk for them
    in the tree.
12. `skills.flat_learning.enabled` off: vanilla learning rates and limits return; with `skills.no_learning_decay` on,
    a hero above its learning limit keeps its rate (compare toggle off).
13. Cheat console `campaign.add_skill_xp_to_hero <YourName> | Riding | 100000000` (repeat; or `skills.xp_mult` 50): the
    XP lands in the pool (no level-up). "Up to N" on any skill: levels stop at 350 (the marker reads
    "350 (level cap)", the buttons disappear). `campaign.set_skill_player` stays capped at 300 by the game.
14. Party screen with tier-4 and tier-5 archers: Ctrl+F11, put tier 5 in group 2 and tier 4 in group 3 (or tiers 1-5 in
    groups 1-5). Start a field battle as commander: in deployment and after it, the order bar shows the troops in those
    groups; groups that were empty start next to the group the troops came from. Reinforcements join their preset group.
    With fewer than 20 troops (no order-of-battle screen): the same, right from the start of the battle.
14a. Party screen (P on the map): a "Control groups" button at the bottom centre, just above Cancel/Done and below
    the character, not covering anything of the game's (the map bar's gold and speed stay visible); hidden while the
    upgrade or recruit popup is open. Hover: tooltip naming Ctrl+F11 and "Works with any
    number of troops". Click: the editor opens, its first line says presets apply from the next battle with any number
    of troops; Close returns to the party screen, which still takes clicks and keys everywhere (drag troops, Done,
    Esc). The button is gone after Done/Cancel, and absent in the loot screen after a battle and in a castle's
    garrison screen. `control_groups.party_button` off (or `control_groups.enabled` off): no button. Check at 1920 x
    1080 and a smaller UI scale.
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
18. Co-op awards: the client's party wins a battle, once one you fight yourselves and once one the game resolves: the
    client's pool grows in the tree both times (no chat line on the client); host log "Skills: battle won ...". With `skills.pool.coop_requests` off before the session: the tree is read-only
    on the client with the note, the host spends everyone hourly, and a perk taken in the Classic view arrives on the
    host and shows as taken in the tree.
19. Co-op second perk (host + client): the client takes one perk of a tier, then "Also take (N XP)" on the other:
    status "Request sent to the host: <perk> as well (N XP) ...", then "Skill tree: Name also took <perk> (N XP from
    the pool)."; both cards "Taken" on the client within a second, the pool N lower; the host's log has one
    `[skills.pool.requests] ... took perk ... as a second perk ...` line; the host sees both perks in the hero's
    encyclopedia page or Classic view. The party-screen button shows on the client's own party screen too.
20. Companions and family (1.5.0): a companion's pool in the skill tree grows 5 times as fast as with
    `skills.companion_xp.enabled` off (20 times vanilla); your own character's gains stay x4. `sns.status` shows "XP
    x4 (companions and family x5 more)". Co-op: both players' own characters stay x4, their companions and family get
    x20, and the host's log has no "Coop's IsPlayerHero not found" warning.

## Decisions

* Pool = XP above each skill's current level in vanilla's own storage, so Coop syncs it and saves need nothing new.
* Pooled heroes never level by themselves (`GetSkillLevelChange` = 0); levels come only from spending, so XP is really shared.
* Spending writes through `SetSkillXp` + `ChangeSkillLevelFromXpChange`, the exact calls vanilla uses for a level-up, for sync and notifications.
* x4 applies to skill XP (GenericXpModel multiplier, like vanilla's own multiplier); character-level XP stays vanilla (the level still shows; its points no longer matter).
* (SK41) Since 1.5.0 companions and family (the player clan's heroes other than the human players) get a second
  multiplier, x5 on top of the clan's x4 (20 times vanilla), in the same model; it also works with the clan boost
  off, and level grants and character level stay as they are. The user asked for five times the XP companions and
  family generate; they already shared the player's x4, so "5x" is read as five times what they get now (1.25 would
  give five times vanilla in all).
* "+N levels" grants (character creation, education, cheats) are neither boosted nor paid from the pool; they add the level's cost on top.
* Level cap 350 since 1.13.0 (SK47). Before it was 2332, by continuing the vanilla XP formula past 1024 (scaled to meet vanilla at 1024); 2334 is the most an Int32 XP value can hold.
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
* Battle awards scale with the defeated side's losses, read at `MapEventEnded` (before the parties are released): the
  game's casualty strength or the sum over the losses recorded for each party, whichever is larger. In co-op the former
  is 0 for a battle the players fought themselves, because Coop records the losses without the step that adds them up;
  until 1.7.5 such battles gave nothing (SK42); and every player-clan hero in a winning party gets the full amount, so bringing companions pays. Awards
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
* (SK25) Perk cards carry the game's own effect texts (primary and secondary description with the game's role and
  land/sea notes, as its tooltip words them), not texts of ours: they follow the game's language, balance patches and
  other modules' perks.
* (SK26) The tree scrolls instead of squeezing: cards are as tall as the skill's longest text needs, estimated in Core
  from the font's glyph widths (`PerkCardText`, unit-tested), and the tiers are that far apart. The drawing is one
  item of a list that is replaced for another skill or hero, so the game builds a fresh scroll panel that starts at
  level 0; clicks update it in place and keep the scroll position. The "Level N" marker moved onto the trunk, since
  the cards now fill both sides.
* (SK27) Each card's face is one hover area (`DoNotPassEventsToChildren`) holding the `HintWidget`, with the buttons on
  top: the game's `HintWidget` only relays its parent's hover, and the old card's own frame and text widgets took the
  hover, so its tooltip could not show. The settings window's rows had the same fault (the name's text took the
  hover); their name and help tooltip are now one hover area too.
* (SK28) The second perk of a tier is bought, not free: a percentage (default 10%) of the XP from level 0 to the
  tier's level, at least 1 XP, so it scales like the levels themselves (635 XP at 25, 385,110 at 275).
* (SK29) The price comes out of the pool without lowering any level: the perk's own skill's unspent XP first, then the
  skills holding the most (`SkillPool.Spend`), written with vanilla `SetSkillXp`; if the game doesn't take the perk
  the XP is put back.
* (SK30) Second perks only for heroes whose XP is pooled (player, companions, family) and only with the pool on; the
  game's character screen keeps its one-per-tier rule.
* (SK31) Co-op second perks ride the existing request tag with the price the client showed; the host recomputes from
  its own settings and never charges more than the player saw (refuses, nothing spent).
* (SK32) "Also take" is active only where the window may both take perks and spend the pool, and the pool holds the
  price; the host checks everything again.
* (SK33) The party-screen button is a separate small Gauntlet layer that only takes the mouse over itself, added while
  the party screen is in front (normal mode) and removed otherwise: no patch of the game's party screen and no prefab
  extension library; it opens the existing editor the way the hotkey does.
* (SK34) `control_groups.party_button` lives with the other control-group settings, so it is the campaign's (in co-op
  the host's); it only shows or hides a button.
* (SK35) No change to small battles: below 20 controllable troops the game skips the order-of-battle screen, but the
  presets are applied as troops spawn, so they already work with any number of troops; the editor, the tooltip and the
  settings now say so.
* Interface settings are personal (local defaults) and editable even by co-op clients; hotkeys must never depend on the host.
* Main-menu entry always stays, so the screen can be switched back on.
