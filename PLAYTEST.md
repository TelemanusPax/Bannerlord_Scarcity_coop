# Co-op playtest checklist

For the first two-player sessions of Scarcity & Steel with Bannerlord Coop. **A** is the host and **B** the friend
who joins. Nothing in co-op has been tested yet (see [COMPATIBILITY.md](COMPATIBILITY.md#testing-status)), so every
item here is a first check.

Plan for two or three sessions, after an optional rehearsal:

- **S0**, optional, A alone on one PC before S1 (about 30 minutes): [a rehearsal](#rehearsal-on-one-pc-optional) of
  hosting and joining.
- **S1**, the first session (about two hours): setting up, joining, settings, logs and every item marked **S1**.
  These are the essentials.
- **S2**, once a player's clan has reached tier 2 and has troops: recruiting, battles with archers and cavalry,
  battle tactics, control groups, companions.
- **S3**, later: rights between the two players (one of you must own a fief), and the checks that need weeks of game
  time.

Tick a box when the result matches. When it doesn't, write down the in-game date and what you saw, then carry on.
See [What to send back](#what-to-send-back).

Good to know:

- The developer console opens with Alt + ~. The `sns.*` commands work without cheats. Coop switches the game's own
  cheat commands off for players, so the checks below use ordinary play.
- Both A and B play in a Coop client. The campaign itself runs in Coop's server: a second Bannerlord window on A's
  PC, with the same name as A's own game, which nobody plays in. Its map stays paused until a player has joined. The
  server also saves the campaign, so players' Esc menus have no Save. So A sees
  what B sees: campaign settings are read-only for both of you. To change them between sessions, A loads the save in
  single-player, changes them and saves (see [Save, host again, rejoin](#save-host-again-rejoin)).
- Logs are in `C:\ProgramData\Mount and Blade II Bannerlord\logs`: `ScarcityAndSteel_client.log` on both PCs, and
  `ScarcityAndSteel_server.log` on A's PC. Each game start keeps only the previous run (as `.prev.log`), so copy the
  logs before you start the game a second time.

## Before the session

Both players:

- [ ] **S1** A sends B `ScarcityAndSteel-Setup.exe`, and both of you run that same file
  ([README](README.md#co-op-setup)). It checks the game (v1.5.7), Coop (v0.1.8) and Scarcity & Steel (v1.0.0), fixes
  what it can after asking, and lists as TODO what only you can do, such as unsubscribing from Coop's Workshop item.
  **Expect:** the same "mod build" in its first line on both PCs, then "Everything is ready". The first time, Windows
  may say it protected your PC, because the exe isn't signed: More info → Run anyway. If the game is under Program
  Files, Windows asks for administrator rights while setup installs.
- [ ] **S1** When setup asks whether you are hosting or joining, A answers H and B answers J. Setup starts the game
  with `Native, SandBoxCore, Sandbox, StoryMode, CustomBattle, Coop, ScarcityAndSteel` and nothing else, whatever
  the launcher has ticked, and prints the steps for hosting or joining (the same as below). Start co-op this way
  each time.
  Without setup: unsubscribe from Coop on its Workshop page; download `BannerlordCoop-v0.1.8.zip` from the Coop
  team's release page (<https://github.com/Bannerlord-Coop-Team/BannerlordCoop/releases/tag/v0.1.8>, sha256
  `e04fa86aeb1f485fbaaf29f2d3263d9df22c2a857c49eceda38ddd92ced7bae8`) and copy its `Coop` folder into the game's
  `Modules` folder (if Windows blocks its DLLs, step 1 of Coop's `Server Instructions.md` in that folder says how to
  unblock them); copy the `ScarcityAndSteel` module folder there too. Then tick in the launcher, in this order and
  nothing else: `Native, SandBox Core, Sandbox, StoryMode, CustomBattle, Bannerlord Co-op, Scarcity & Steel` (the
  names the launcher shows), with War Sails, Birth and Aging Options, Fast Mode and every other mod off. Both PCs
  need the same copies.
- [ ] **S1** The game starts. **Expect:** on the main menu Coop asks "Automatic Crash Reports" and "Share Co-op
  Diagnostic Logs?" until you answer them; the answers are each player's own choice. Then, at every start, it shows
  "Additional Modules Detected", which lists Scarcity & Steel: choose Continue, or Don't Show Again to stop it.
  Started from the launcher instead, the launcher first asks you to confirm "unverified code" (normal for every mod
  with code; confirm).
- [ ] **S1** B: don't change any Scarcity & Steel setting before session 1. This tests the warning about different
  settings.

A only, before creating the campaign:

- [ ] **S1** Main menu → *Scarcity & Steel*. **Expect:** the settings window: areas on the left, settings on the
  right, a tooltip on hover. Set General → Verbose logging (`general.debug_log`) on, then Save. **Expect:** the status
  line shows the path of `settings.ini`. Close and reopen: the value is kept. Leave everything else at its default.
- [ ] **S1** Main menu → Sandbox → create a character → wait for the campaign map. Coop stays enabled. On the map,
  Alt + ~ and `sns.status`. **Expect:** "Role: local (Coop enabled, no co-op session); authority: True" (no Coop
  session runs yet, so the mod runs as single-player), and Esc → *Scarcity & Steel* lets you change the campaign's
  settings. If it says `client` and `authority: False`, the mod didn't find Coop's session state: note it and carry
  on. Then save and exit to the main menu.
- [ ] **S1** *Host Co-op Sandbox* → select that save → Load → Server visibility: Friends Only → Continue → optional
  password → Host. **Expect:** "Starting the co-op server; you will join it automatically once it is up". Your game
  then shows "Waiting for the server to load the campaign save...", and a second Bannerlord window opens: Coop's
  server. Both windows have the same name (Coop labels them only in its debug builds). The server's window loads the
  save, then shows the campaign map, paused until a player joins. Nobody plays in it: don't exit its campaign or host
  from it, which drops everyone. Switch back to your own game (Alt+Tab), the window that is waiting, and don't press
  Stop Waiting: it joins on its own within 5 minutes. The first time you join a campaign, Coop has you create a
  character for it. If your game stops waiting or loses the server, join from its main menu: *Join Co-op Sandbox* →
  Direct → Server Address `127.0.0.1` → Join. If Windows asks whether Bannerlord may use the network, Coop's
  `Server Instructions.md` (step 4) says to allow it.
- [ ] Optional, from S2: Coop applies its own difficulty from `Documents\Mount and Blade II
  Bannerlord\CoopData\mod-config.json`, which appears the first time you host. Its `recruitmentDifficulty` defaults to
  `VeryEasy`, which lets players recruit from two more of each notable's slots than `Realistic`. Set `Realistic` (game
  closed) for vanilla access.

## Rehearsal on one PC (optional)

A can rehearse hosting alone, any time before S1. A's PC then runs two copies of the game: Coop's server, and A's
own game, which joins it the way B will. Nobody else can find the server. Use a campaign just for this; S1 starts a
new one.

- [ ] A: run setup and answer H, then the steps above for A, up to saving the campaign. Save it under a name of its
  own (Esc → Save As), such as `sns-rehearsal`.
- [ ] *Host Co-op Sandbox* → select `sns-rehearsal` → Load → Server visibility: None → Continue → leave the password
  blank → Host. **Expect:** as in the hosting step above: the server's window loads the save, and A's own game (Alt+Tab
  back to it) joins it and asks for a character. If Windows asks about network access, the rehearsal works whatever you answer, because
  A's game reaches the server on the same PC.
- [ ] On the map, A's checks from [Joining and settings](#joining-and-settings) and [Logs](#logs): the green message,
  `sns.status`, the read-only settings window and the server log.
- [ ] Play a few in-game days: travel, enter a town and its tavern, hover *Recruit troops*, and fight looters if you
  meet some.
- [ ] Optional: in the server's window, Esc → Save. Exit the game, close the server's window and host
  `sns-rehearsal` again. **Expect:** no character creation this time, and the same settings fingerprint as before.
- [ ] At the end, exit the game, then close the server's window: closing the game doesn't stop the server.

## Joining and settings

- [ ] **S1** B joins through the Steam lobby or A's invite, and creates a character. **Expect:** no module error. If
  Coop refuses with "To join the server the module … is required", "Wrong version of module …" or "Server does not
  support module …", the module lists differ: fix them and join again.
- [ ] **S1** Both, on reaching the map. **Expect:** a message "Scarcity & Steel 1.0.0: settings from the host's
  campaign (fingerprint …)". A's is green. B's is yellow and adds "; 1 value(s) differ from your local defaults and
  the host's apply" (verbose logging). Both show the same fingerprint.
- [ ] **S1** Both: Alt + ~, `sns.status`. **Expect:** "Role: client (Coop session); authority: False", "Settings: the
  host's campaign, fingerprint …" with the same fingerprint as the other player, "Harmony patch classes: … applied, 0
  failed", and every feature `[on]`. The `recruit.rights.partner` line starts "chat hooks: server on, client on
  (ready)" and ends "fee pass-through for Coop purchases on". If it says "off" anywhere, send `sns.status` and the
  mod's log: the requests between players and skill spending by hand need those hooks.
- [ ] **S1** Both: Esc → *Scarcity & Steel* (second entry), then Ctrl+F10 on the map. **Expect:** the campaign's
  settings, read-only, with a note that the host's settings apply and how the host changes them. The Interface tab
  can still be changed. The same key closes the window.
- [ ] **S2** B changes a hotkey in the Interface tab, then leaves and rejoins. **Expect:** the yellow note's count
  stays the same: personal Interface settings don't count as differences.
- [ ] **S1** Both on the map: Ctrl+F9 opens the Skill pool and Ctrl+F11 the control-group presets; the same key
  closes them.

## Logs

- [ ] **S1** A: open `ScarcityAndSteel_server.log`. **Expect:** "… settings from this campaign's save (fingerprint …).
  Role server." with the players' fingerprint, and "Harmony … : N patch classes applied, 0 failed." (the path in that
  line shows which `0Harmony.dll` is in use).
- [ ] **S1** Both logs (and the server log): no line with "not found" or "was not found". Those mean a Coop part the
  mod looks for is missing: partner rights, the rights fee or skill-pool requests would then fall back.
- [ ] **S1** No red "Scarcity & Steel: '<feature>' hit an error" message during the whole session. If one appears,
  note the feature and the time.

## Recruitment and recruiting rights

- [ ] **S1** Both, clan tier 0 or 1: in a town and a village, hover *Recruit troops*. **Expect:** disabled with "Your
  clan must reach tier 2 before you can recruit from towns and villages." Until tier 2 your troops come from taverns
  and prisoners.
- [ ] **S1** Both: visit the same town's tavern at the same time. **Expect:** both see the same mercenaries (or none).
  Over a few days of travel, many towns have none, and groups are about half the usual size.
- [ ] **S2** Tier 2 or more, a town whose lord has a relation from −10 to 9 with you. **Expect:** recruit prices
  doubled; the price tooltip has a "Recruiting rights fee" line. Buy one: your gold drops by the price shown, once.
- [ ] **S2** Relation 10 or more, or your own fief. **Expect:** normal prices.
- [ ] **S2** Relation below −10, or a kingdom at war with yours. **Expect:** disabled with "Lord X has not granted you
  the rights to recruit from this fief." ("Lady" for a woman, "village" in villages).
- [ ] **S3** Empty one notable's recruits, then look again every week for a month. **Expect:** the slots refill one
  at a time over weeks to months (on average about 3 weeks for the fastest slot, about 4 months for the slowest).
  Both players see the same slots.
- [ ] **S3** Beat an AI lord, then follow him after his release or escape. **Expect:** his new party starts with only
  him and grows slowly.
- [ ] **S3** Watch the size of AI lords' parties after 60 or more in-game days (encyclopedia, or the parties you
  meet). AI lords get no free troops, so their armies shrink steeply by design: in the automated 30-day soak, the
  troops in lord parties fell by half (23,265 → 11,893). Note whether kingdoms still field armies and besiege
  towns, or whether the map runs out of soldiers.

## Recruiting rights between the two players (S3)

Needs: A owns a fief X, and B's clan is at tier 2 or more. B asks, A answers. Answers count only while both of you
are connected.

- [ ] **S3** B in X before A has answered. **Expect:** the rules of `recruit.rights.partner_policy` apply (default
  `Relation based`: your relation decides, as with an AI lord). The price shown is the price charged. B's town menu
  offers *Ask A for recruiting rights*, with a tooltip that says what applies now.
- [ ] **S3** B: *Ask A for recruiting rights*. **Expect:** B gets a green "Request sent to A. …" and the option is
  disabled for a minute. Both chat boxes show the direct line "May I have recruiting rights at X?" without any tag.
  A gets a yellow note, then (on the map) a pop-up: *Grant rights at X* / *Grant rights at all my fiefs* / *Refuse
  rights at X*.
- [ ] **S3** A closes the pop-up with *Later*. **Expect:** nothing changes; A can still answer from the fief menu or
  by typing.
- [ ] **S3** A: *Grant rights at X*. **Expect:** green notes for both. B's *Recruit troops* in X works at once, at the
  normal price, and the *Ask* option is gone.
- [ ] **S3** A: *Refuse rights at X*. **Expect:** a red note for B. B's *Recruit troops* in X is disabled with "Lord A
  has not granted you the rights to recruit from this fief." ("Lady", "village" as above). B can ask again.
- [ ] **S3** A: *Grant rights at all my fiefs*, then in one village's menu, *Recruiting rights for other players* →
  refuse there. **Expect:** free at every fief of A's except that village.
- [ ] **S3** A, in a direct chat with B (pick B's name in the chat), types in turn:
  - `!grant all`. **Expect:** granted at all A's fiefs. The chat shows a readable line such as "I grant you
    recruiting rights at all my fiefs.", never the typed command.
  - `!refuse X`. **Expect:** refused at X only.
  - `!withdraw X`. **Expect:** X is granted again: withdrawing removes only X's own answer, so the all-fiefs answer
    applies there. B's note ends "the answer for all fiefs applies there again: rights granted".
  - `!withdraw all`. **Expect:** `recruit.rights.partner_policy` decides at every fief again.
  - `!grant` while standing in one of A's fiefs. **Expect:** granted at that fief.
  - `!grant` followed by the first letters of two of A's fiefs. **Expect:** "Several of your fiefs match…".
  - `!grant` in the global chat. **Expect:** "Type !grant in a direct chat with the player you answer (choose their
    name in the chat)."
- [ ] **S3** Relation between B and A from −10 to 9, policy `Relation based`, no answer: B buys recruits in X.
  **Expect:** B pays the doubled price once, and A's gold rises by the fee.
- [ ] **S3** Save, host again, B rejoins. **Expect:** the answers are kept and B's menus show them.
- [ ] **S3** A: the server log has a line for each confirmed answer.

## Campaign AI

- [ ] **S1** A, after a few in-game days: `ScarcityAndSteel_server.log` has a daily campaign-AI status line with its
  counters. In peacetime "thinks judged" stays 0; in a war it grows. B's `sns.status` shows 0 for these counters
  (expected: the server does the work).
- [ ] **S3** A war between two neighbouring kingdoms, watched for 10–20 days. **Expect:** lords gather near threatened
  border villages in twos and threes, raided villages get defenders sooner than usual, few lone lords deep in enemy
  land. NPC lords move the same way on both screens.
- [ ] **S3** A lord with fewer than 50 troops in a war. **Expect:** he stays in friendly land, or trails a friendly
  army within about 1.5 days without joining it. The server log says "may follow army of".
- [ ] **S3** A player leads a small party, or an army, during a war. **Expect:** no NPC lord starts following it.

## Army templates

- [ ] **S3** Follow a few AI lords at war for some weeks. **Expect:** while a lord's party is under half its vanilla
  size, he takes any recruits; above that, his party drifts toward his clan's template (for example, Khuzait lords
  toward horse archers). In peace this starts at a quarter of the vanilla size.

## Captivity

- [ ] **S3** Capture a lord. **Expect:** his ransom is about five times the usual; companions and soldiers are
  unchanged. Captured lords stay prisoners much longer (about ×3 in a party, ×10 in a dungeon). A captured player
  keeps the usual ransom value and escapes as usual.

## Arrow logistics

- [ ] **S1** A: the server log, within the first in-game hour after hosting, has "Ammunition: starting supplies given
  to N lord parties (M crates) …". After a re-host it does not appear again.
- [ ] **S1** Both: in a town market, buy a few *Ammunition Supplies* (about 20 denars each). A new character without
  ranged troops starts with none. **Expect:** the crates appear in your inventory. The town's stock drops by the same
  number on the other player's trade screen. The next day the town has restocked by 5, up to 25.
- [ ] **S1** Both: `sns.status`. **Expect:** the ammunition line shows your party's crates.
- [ ] **S2** With ranged troops, start a battle. **Expect:** on your own screen, "Ammunition: your ranged troops carry
  N% of a full load (X crate(s) of Ammunition Supplies)", where N = crates × 5 ÷ healthy ranged troops, at most 100%.
  Quivers hold that share. With 0 crates, archers have no arrows and draw melee weapons.
- [ ] **S2** After a co-op battle with casualties. **Expect:** the crates drop by an estimate (60% of the carried load
  is counted as shot; after a win, half of that comes back). There is no after-battle message in co-op.
- [ ] **S2** An AI lord's party (encyclopedia, or after fighting him) carries crates, and still has them after
  entering a town.

## Armour

- [ ] **S1** Both: in the inventory or a shop, compare the same items. **Expect:** a Mail Shirt shows body armour 35
  (usual 25), a Heavy Scale Armor over Mail Hauberk 87 (usual 57), a Commoner Shirt still 3. Tiers and prices are
  unchanged. A and B see the same numbers.
- [ ] **S1** Both: `sns.status`. **Expect:** the armour line says "N of M armour items buffed (strength 1)".

## A battle together

- [ ] **S1** Fight one field battle together, for example looters that one of you attacks and the other joins.
  **Expect:** the battle starts and ends normally for both, troops move the same way on both screens, and no new
  errors appear in any log.
- [ ] **S2** A field battle against an AI lord of one of the six main cultures. **Expect:** the player whose game runs
  the enemy's AI sees "The enemy fights as <plan>: …" once, in red. For example: Vlandian knights stay in one group,
  flank and charge again and again while their infantry advances; Battanians hold high ground with their archers;
  Khuzait horse archers circle and shoot while their melee cavalry waits. When the enemy is clearly losing, it falls
  back to the usual behaviour, retreat included. A side shared by a player and AI troops keeps the game's own tactics.

## Cavalry

- [ ] **S2** Your own lancers (couchable lances) charge enemy infantry. **Expect:** they hold formation, then speed up
  sharply about 70 m out with lances couched; each rides at a different man; after the clash they ride through, form
  a line about 80 m beyond the enemy and charge again. Any Move order stops this at once.
- [ ] **S2** Mounted, give your cavalry the Follow Me order and ride off. **Expect:** they set off at once and keep
  up; when you stop, they halt in a column right behind you, facing your way.
- [ ] **S2** Spears and arrows against horses. **Expect:** horses go down much faster (×6 from spears and lances, ×3.5
  from arrows and bolts); swords do normal damage.
- [ ] **S2** Charges at full gallop. **Expect:** more men knocked down and pushed aside than usual, heavy knights
  included; charge damage up to about 17% higher at a gallop.
- [ ] **S3** A battle with both players' cavalry and NPC cavalry. **Expect:** the same moves on both screens without
  rubber-banding; `sns.status` on each PC shows steered riders.

## Skills

- [ ] **S1** Both: ride and fight for a while. **Expect:** skills don't level up by themselves. Ctrl+F9: "Unspent XP"
  grows.
- [ ] **S1** Both: Ctrl+F9, your own character. **Expect:** the hero line ends with " - you spend it here", and the
  note ends with "The host checks and spends each request; its answer shows here and in the chat." The other player's
  character is not listed.
- [ ] **S1** B, with enough unspent XP: "+1 level" on Trade. **Expect:** the status line says "Request sent to the
  host: Trade +1. Waiting for its answer...", then "<your name>: Trade +1 (now N)." A chat line "[Chat] Skill pool: …"
  appears on B's screen only. Within about a second, Trade's level and the unspent XP update. A sees B's new Trade
  level in the encyclopedia. The server log has one `[skills.pool.requests]` line for the click. This is the first
  real test of this chat round trip.
- [ ] **S1** B: Shift + "+1 level" buys up to 5 levels; "Spend automatically" answers "… spent automatically, N
  levels." A repeats the "+1 level" check on A's own character.
- [ ] **S1** A: the server log has, once, "Skills (co-op server): players spend their own pools by hand …".
- [ ] **S1** Next in-game day, both. **Expect:** a reminder "Scarcity & Steel: you have N unspent skill XP. …" if your
  pool can buy a level.
- [ ] **S2** With a companion: the companion's pool is spent automatically each hour (levels rise in their focus
  skills). The Skill pool spends a companion's levels by request too. Your own character is not spent automatically
  (default `skills.pool.auto_invest` = Companions and family).
- [ ] **S3** A switches `skills.pool.coop_requests` off between sessions (load the save in single-player, Esc →
  *Scarcity & Steel* → Skills, save, host again). **Expect:** the Skill pool is read-only with the note "In co-op the
  host spends the pool automatically; put focus points into the skills you want to train.", and the server spends
  every pool each hour by focus points.

## Party size and economy

- [ ] **S1** Both: party screen, hover the party size. **Expect:** the clan tier line is about 27 / 89 / 235 / 576 /
  1371 / 3230 for a clan leader at tiers 1 to 6 (0 at tier 0).
- [ ] **S1** Both: hover the daily wages. **Expect:** a "Scarcity & Steel wage rate" line (×0.2).
- [ ] **S2** Upgrade a troop. **Expect:** the cost is seven times the usual.
- [ ] **S3** With a workshop: clan finance. **Expect:** the daily income has a "Workshop revenue bonus" line of 14
  times the workshop's own payout.

## Control groups

- [ ] **S2** The party screen shows the hint "Scarcity & Steel: press Ctrl+F11 to give each troop type and tier its
  own battle control group." Press it, put tier-5 archers in group 2 and tier-4 archers in group 3. Start a field
  battle that you command. **Expect:** during and after deployment the order bar shows those troops in those groups,
  and reinforcements join their preset group.
- [ ] **S2** The other player joins that battle. **Expect:** that player's groups stay as usual (only the commanding
  player's presets apply).

## Settlement culture

- [ ] **S1** Both: `sns.culture` right after joining, and again a few days later. **Expect:** both PCs show the same
  fingerprint each time.
- [ ] **S3** After two to four weeks: border settlements have nameplates such as "Pravend (Vla 96% Bat 4%, moved 0.1%
  today)"; inland ones show their plain name. Nothing changes culture without a conquest. Both see the same
  nameplates.
- [ ] **S3** A freshly conquered town's loyalty tooltip. **Expect:** "Owner Culture" about −3, shrinking day by day.
- [ ] **S3** If the fingerprints ever differ: B leaves and rejoins. **Expect:** equal again.

## Save, host again, rejoin

- [ ] **S1** At the end of the session: A saves in the server's window (Esc → Save), both exit the game, A closes
  the server's window and hosts the same save again, and B rejoins. **Expect:** the same settings fingerprint as
  before, equal `sns.culture` fingerprints, no second "starting supplies" line in the server log, and skill levels
  and pools as they were. Keep the save's `.sav` and `.json` files together.
- [ ] **S3** Change a setting between sessions. A backs up the save's `.sav` and `.json`, loads the co-op save in
  single-player (Coop can stay enabled), changes a setting (Esc → *Scarcity & Steel*, or Ctrl+F10 on the map), saves
  under the same name and hosts that save again; B rejoins. **Expect:** the new value applies for both (`sns.settings <key>`), both see the same new
  fingerprint, and both players' characters are still there.

## What to send back

When something fails, send:

1. Who (A or B), the in-game date, roughly when (real time), what you did, what you expected and what happened. A
   screenshot if it shows on screen.
2. From both PCs, `C:\ProgramData\Mount and Blade II Bannerlord\logs\ScarcityAndSteel_client.log`, and from A also
   `ScarcityAndSteel_server.log`. Add the `.prev.log` copies if the game was restarted since.
3. The newest `rgl_log_*.txt` files from the same folder, and Coop's `Coop_client.log` and `Coop_server.log` from the
   game's `bin\Win64_Shipping_Client` folder.
4. A screenshot of `sns.status` from both players.
5. After a crash: the newest folder in `C:\ProgramData\Mount and Blade II Bannerlord\crashes`.
6. For a campaign problem: the save (its `.sav` and `.json`). If you changed settings: A's `settings.ini` from
   `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel`.
7. When setup itself fails: `%LOCALAPPDATA%\ScarcityAndSteelSetup\setup.log`, and `setup-admin.log` from the same
   folder if Windows asked for administrator rights.
