# Co-op playtest checklist

For the first two-player sessions of Scarcity & Steel with Bannerlord Coop. **A** is the host and **B** the friend
who joins. Version 1.0 was hosted once and worked; 1.1.0 has not been played in co-op yet (see
[COMPATIBILITY.md](COMPATIBILITY.md#testing-status)), so every item here is a first check.

Plan for two or three sessions, after an optional rehearsal:

- **S0**, optional, A alone on one PC before S1 (about 30 minutes): [a rehearsal](#rehearsal-on-one-pc-optional) of
  hosting and joining.
- **S1**, the first session (about two hours): setting up, joining, settings, logs and every item marked **S1**.
  These are the essentials.
- **S2**, once a player's clan has reached tier 2 and has troops: recruiting (30 slots per notable), battles with
  archers and cavalry, battle tactics, control groups, companions.
- **S3**, later: rights between the two players, taxes and food decrees (one of you must own a fief), sieges, and the
  checks that need weeks of game time.

The new features of versions 1.17.0, 1.16.0, 1.15.1, 1.15.0, 1.14.0, 1.13.0, 1.12.2, 1.12.1, 1.12.0, 1.11.0, 1.10.2, 1.10.1, 1.10.0, 1.9.0, 1.8.0, 1.7.6, 1.7.5, 1.7.4, 1.7.3, 1.7.2, 1.7.1, 1.7.0, 1.6.0, 1.5.0, 1.4.0, 1.3.1, 1.3.0, 1.2.0 and 1.1.0 have their own sections,
[New in 1.17.0](#new-in-1170), [New in 1.16.0](#new-in-1160), [New in 1.15.1](#new-in-1151), [New in 1.15.0](#new-in-1150), [New in 1.14.0](#new-in-1140), [New in 1.13.0](#new-in-1130), [New in 1.12.2](#new-in-1122), [New in 1.12.1](#new-in-1121), [New in 1.12.0](#new-in-1120), [New in 1.11.0](#new-in-1110), [New in 1.10.2](#new-in-1102), [New in 1.10.1](#new-in-1101), [New in 1.10.0](#new-in-1100), [New in 1.9.0](#new-in-190), [New in 1.8.0](#new-in-180), [New in 1.7.6](#new-in-176), [New in 1.7.5](#new-in-175), [New in 1.7.4](#new-in-174), [New in 1.7.3](#new-in-173), [New in 1.7.2](#new-in-172), [New in 1.7.1](#new-in-171), [New in 1.7.0](#new-in-170), [New in 1.6.0](#new-in-160), [New in 1.5.0](#new-in-150), [New in 1.4.0](#new-in-140), [New in 1.3.1](#new-in-131), [New in 1.3.0](#new-in-130),
[New in 1.2.0](#new-in-120) and [New in 1.1.0](#new-in-110), each with its co-op checks first.

Tick a box when the result matches. When it doesn't, write down the in-game date and what you saw, then carry on.
See [What to send back](#what-to-send-back).

Good to know:

- The developer console opens with Alt + ~. The `sns.*` commands work without cheats. Coop switches the game's own
  cheat commands off for players, so the checks below use ordinary play.
- Both A and B play in a Coop client. The campaign itself runs in Coop's server: a second Bannerlord window on A's
  PC, with the same name as A's own game, which nobody plays in. Its map stays paused until a player has joined. The
  server also saves the campaign, so players' Esc menus have no Save. So A sees
  what B sees: campaign settings are read-only for both of you. To change them between sessions, A changes the main
  menu's settings (*Scarcity & Steel*) and hosts again; since 1.7.2 they apply to every campaign A hosts.
- Logs are in `C:\ProgramData\Mount and Blade II Bannerlord\logs`: `ScarcityAndSteel_client.log` on both PCs, and
  `ScarcityAndSteel_server.log` on A's PC. Each game start keeps only the previous run (as `.prev.log`), so copy the
  logs before you start the game a second time.

## Before the session

Both players:

- [ ] **S1** A sends B `ScarcityAndSteel-Setup.exe`, and both of you run that same file
  ([README](README.md#co-op-setup)). It checks the game (v1.5.7), Coop (v0.1.9) and Scarcity & Steel, fixes
  what it can after asking, and lists as TODO what only you can do, such as unsubscribing from Coop's Workshop item.
  **Expect:** the same "mod build" in its first line on both PCs, then "Everything is ready". The first time, Windows
  may say it protected your PC, because the exe isn't signed: More info → Run anyway. Setup doesn't ask for
  administrator rights. Right after you close the game, setup may still
  list Coop's crash reporter (`Coop.CrashReporter`) as running: it closes by itself within a couple of minutes, so
  wait and run setup again.
- [ ] **S1** When setup asks whether you are hosting or joining, A answers H and B answers J. Setup starts the game
  with `Native, SandBoxCore, Sandbox, StoryMode, CustomBattle, Coop, ScarcityAndSteel` and nothing else, whatever
  the launcher has ticked, and prints the steps for hosting or joining (the same as below). Start co-op this way
  each time.
  Without setup: unsubscribe from Coop on its Workshop page; download `BannerlordCoop-v0.1.9.zip` from the Coop
  team's release page (<https://github.com/Bannerlord-Coop-Team/BannerlordCoop/releases/tag/v0.1.9>, sha256
  `73bf6cd30ab31bd175f1cd0e3204dceb29e74e58102d008a7d8865a8163e8cde`) and copy its `Coop` folder into the game's
  `Modules` folder (if Windows blocks its DLLs, step 1 of Coop's `Server Instructions.md` in that folder says how to
  unblock them); copy the `ScarcityAndSteel` module folder there too. Then tick in the launcher, in this order and
  nothing else: `Native, SandBox Core, Sandbox, StoryMode, CustomBattle, Bannerlord Co-op, Scarcity & Steel` (the
  names the launcher shows), with Birth and Aging Options, Fast Mode and every other mod off. War Sails: on for both, after CustomBattle, or off for both. Both PCs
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
  `VeryEasy`, which opens two more of each notable's groups of five slots for players than `Realistic` (10 of the 30).
  Set `Realistic` (game closed) for the game's normal access.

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
- [ ] **S1** Both, on reaching the map. **Expect:** a message "Scarcity & Steel 1.2.0: settings from the host's
  campaign (fingerprint …)". A's is green. B's is yellow and adds "; 1 value(s) differ from your local defaults and
  the host's apply" (verbose logging). Both show the same fingerprint.
- [ ] **S1** Both: Alt + ~, `sns.status`. **Expect:** "Role: client (Coop session); authority: False", "Settings: the
  host's campaign, fingerprint …" with the same fingerprint as the other player, "Harmony patch classes: … applied, 0
  failed", and every feature `[on]` except `culture.nameplate` (off by default since 1.1.0). The
  `recruit.rights.partner` line starts "chat hooks: server on, client on (ready)" and ends "fee pass-through for Coop
  purchases on"; the `net` line reads "co-op over Coop's chat: chat hooks: server on, client on (ready)". If it says
  "off" anywhere, send `sns.status` and the mod's log: the requests between players, the skill tree's requests and
  the Governance window's sliders and numbers need those hooks.
- [ ] **S1** Both: Esc → *Scarcity & Steel* (second entry), then Ctrl+F10 on the map. **Expect:** the campaign's
  settings, read-only, with a note that the host's settings apply and how the host changes them. The Interface tab
  can still be changed. The same key closes the window.
- [ ] **S2** B changes a hotkey in the Interface tab, then leaves and rejoins. **Expect:** the yellow note's count
  stays the same: personal Interface settings don't count as differences.
- [ ] **S1** Both on the map: Ctrl+F7 opens the Governance window, Ctrl+F9 the skill tree and Ctrl+F11 the
  control-group presets; the same key closes them.

## Logs

- [ ] **S1** A: open `ScarcityAndSteel_server.log`. **Expect:** "… settings from this campaign's save (fingerprint …).
  Role server." with the players' fingerprint, and "Harmony … : N patch classes applied, 0 failed." (the path in that
  line shows which `0Harmony.dll` is in use).
- [ ] **S1** Both logs (and the server log): no line with "not found" or "was not found". Those mean a Coop part the
  mod looks for is missing: partner rights, the rights premium and fee, the skill tree's requests, the Governance
  window's requests and numbers or the 30 slots of notables created during the session would
  then fall back. A missing Coop part also stops the "march together" line being offered in the player conversation
  (its log line says "was not found").
- [ ] **S1** No red "Scarcity & Steel: '<feature>' hit an error" message during the whole session. If one appears,
  note the feature and the time.

## New in 1.17.0

War Sails. Both PCs need 1.17.0, War Sails bought on both Steam accounts, and a **new campaign**: one begun without War Sails can't get it. To play an old
campaign, both of you switch it off in the setup (W).

- [ ] **S1** Start the setup on both PCs. **Expect:** "War Sails v1.3.7 is on" on both, and the main menu without a message that it isn't running.
- [ ] **S1** Host and join with War Sails on. **Expect:** you both get in; the map has the sea and the Nords' lands.
- [ ] **S1** Fight a battle at sea together. **Expect:** the title card says "Sea Battle off ..."; M gives the free camera, also in co-op; from it
  your other ships take orders (*Engage*); the battle ends and both of you are back on the map.
- [ ] **S1** In that battle, switch the free camera on while you steer. **Expect:** the ship does what the setting *Your ship in the free camera* says.
- [ ] **S2** Land troops from the sea at a village or a coast. **Expect:** camera and orders work as in a battle on land.
- [ ] **S2** Watch the lords near a strait and on the islands for some days. **Expect:** nobody stands on the shore for days looking across the water.
- [ ] **S2** In the free camera, look at the key hints on the right. **Expect:** the keys' names (M ...). In the tests, whose window had no focus, each was "-".
- [ ] **S2** Meet the Ashen Host in a campaign with War Sails. **Expect:** it lands on the mainland, and its armies march on.
- [ ] **S2** Recruit from Nords and fight a Nord lord. **Expect:** infantry with some archers, and a wall that walks at you or charges early.

## New in 1.16.0

Captured nobles for both players, archers who don't stand idle, and the Merchant's Guild on the road. Both PCs need 1.16.0.

- [ ] **S1** Beat an army with several lords together. **Expect:** each of you gets about half of the captured nobles, one after the other to talk to, and
  no beaten lord is free afterwards. Both of you check the prisoners in the party screen.
- [ ] **S1** One of you leaves the loot screens early (Esc, Done) without talking to every lord. **Expect:** the lords left over are among that player's
  prisoners a few seconds later.
- [ ] **S1** Let a captured lord go. **Expect:** they are free and stay free.
- [ ] **S1** Fight an army with many archers, attack their line and get behind it. **Expect:** archers near you turn and shoot, or draw a weapon; nobody
  stands and watches.
- [ ] **S1** In any town: *Ask where the Merchant's Guild is*. **Expect:** the same answer on both PCs, and the Guild where it says.
- [ ] **S1** Ride to the Guild while it is on the road and buy a banner. **Expect:** your party follows it, the menu opens, the banner is in your baggage.
- [ ] **S2** Stay in the Guild's menu for a day while it travels, then leave. **Expect:** you are where the Guild is, both PCs agree.

## New in 1.15.1

Horse archers are the game's own again. Both PCs need 1.15.1.

- [ ] **S1** Command horse archers of your own in a field battle: move, follow me, charge. **Expect:** they do as the game's do, also near the
  edge of the battlefield.
- [ ] **S1** Fight an army with horse archers (Khuzaits). **Expect:** they skirmish and charge as before 1.13.0.

## New in 1.15.0

The Ashen Host ([ashen](docs/features/ashen.md)). Both PCs need 1.15.0.

- [ ] **S1** Both: Ctrl+F6 on the map. **Expect:** the War Table with your campaign's map on it and the same status on both PCs.
- [ ] **S1** One of you: *Let them come now*, Yes, and let a day pass. **Expect:** for both a card "The Ashen Host has landed", the camera at a
  burning town, and the same town on both War Tables.
- [ ] **S1** Light the beacons near friendly lords. **Expect:** fires on the castles around you for a day and lords who ride with you.
- [ ] **S1** Beat a captain together, then the warlord. **Expect:** both see the health bar, the burning men and the rings of fire; the
  leader of the winning side has the relic; after the warlord fireworks for both, the towns back with their owners, and no Ashen Host left among the realms at war with you.
- [ ] **S2** Give a relic to the other player on the War Table. **Expect:** it works for them in the next battle.
- [ ] **S2** With the Horn of Ash: I in battle. **Expect:** the horn, and no key of the game's does something at the same time.

## New in 1.14.0

The Chronicle of Calradia ([legends](docs/features/legends.md)). Both PCs need 1.14.0.

- [ ] **S1** Both, some seconds after joining, on the map: the book opens by itself at its cover, with fireworks. **Expect:** your own
  character's first name in the dedication. Close it; it doesn't come by itself again, also after hosting the campaign anew.
- [ ] **S1** Both: Ctrl+F8. **Expect:** the same years and entries on both screens; *Your rivals* differs.
- [ ] **S1** Fight a battle together with 100 soldiers or more. **Expect:** a card with the battle's name, both commanders and both
  numbers for some seconds once the armies are placed; you can give orders and ride meanwhile. Afterwards the battle is
  under *Great battles* for both of you.
- [ ] **S2** Meet the same lord in battle three times. **Expect:** the lord is on your page of rivals, and speaks to you on the next card.
- [ ] **S2** Look for a lord with an earned name (*Names of renown*) on the map and in the encyclopedia. **Expect:** the same name there
  on both PCs.
- [ ] **S3** Play over the first day of a year (Spring 1). **Expect:** fireworks over both maps and the old year's name.
- [ ] Any time: *Keep a copy*, then open the file in `Documents\Mount and Blade II Bannerlord\Chronicles` in a browser.

## New in 1.13.0

AI lords look after themselves, fight with larger armies and train their men; defenders guard gates and ladders;
no skill rises above 350.

- [ ] **S1** Both run the setup of 1.13.0 before you play again. **Expect:** the same "mod build" on both PCs, and your campaign
  goes on as it was.
- [ ] **S1** Open the skill tree. **Expect:** it ends at 350. A skill that was higher keeps its level and can't be raised.
- [ ] **S1** Besiege an enemy castle or town. **Expect:** the lords who come to help gather some hours away and arrive together,
  or stay away. They don't wait one by one within your reach.
- [ ] **S1** Walk at a lord who raids a village, and at a weaker army that besieges. **Expect:** both leave before you are there.
- [ ] **S1** In an assault, one of you gets in and opens the main gate from inside. **Expect:** men stand at the gate and come at you,
  and shut it again within seconds while some of them live. The one who joined (B) tries it too: Coop may take about two
  seconds longer to let the defenders have the gate.
- [ ] **S1** In an assault, watch the ladders. **Expect:** a defender has the fork in hand before the ladder stands, and pushes it off
  even with a man well up on it.
- [ ] **S1** Look at the realms at war after a week or two. **Expect:** each has one large army, seldom two or three. Towns far behind
  the front hold about 125 men, castles about 75, more at the front.

## New in 1.12.2

Characters no longer lie flat in the inventory and party screens (1.12.1).

- [ ] **S1** Both run the setup of 1.12.2 before you play again. **Expect:** the same "mod build" on both PCs.
- [ ] **S1** Open the inventory and the party screen and look at yourself, a companion and a troop. **Expect:** they stand.
- [ ] **S1** Fight a battle. **Expect:** soldiers cheer, pick up and use things with the usual movements.

## New in 1.12.1

Fixes a crash in battles that reach Coop's limit of 2,000 soldiers and horses.

- [ ] **S1** Both run the setup of 1.12.1 before you play again. **Expect:** the same "mod build" on both PCs.
- [ ] **S1** Fight big battles with many horsemen to the end, both in the battle. **Expect:** no crash, and at each battle's end the
  log has "[coop.newborn_guard] last battle: N horse(s) or rider(s) taken away ...". After a crash, both run
  `ScarcityAndSteel-CrashReport.exe` before starting the game again.

## New in 1.12.0

Companions and family of both players' clans take both perks of every tier their skills reach, free. They earn 85% of the
skill XP they earned before, and their XP waits for you to spend it (before, the host spent it every hour).

- [ ] **S1** Both run the setup of 1.12.0 before you play again. **Expect:** the same "mod build" on both PCs.
- [ ] **S1** Each of you: open the skill tree (C) and go through your companions and family. **Expect:** both perk cards of
  every tier they have reached are taken, nothing says "Take" or "Also take", and the line under the name says "takes both
  perks of every tier by itself, free".
- [ ] **S1** Each of you: raise a skill of a companion past a perk tier with "Up to N". **Expect:** both perks of the tier
  show as taken within a second or so, and the pool went down by the price of the levels only.
- [ ] **S1** Your own character. **Expect:** perks are still yours to pick, the second one of a pair for XP.
- [ ] **S2** Play a few days without opening the skill tree. **Expect:** companions' XP to spend grows and their levels stay.
- [ ] **S2** Hire a companion, or marry. **Expect:** they have both perks of what their skills reach at once.
- [ ] **S2** After a won battle (single-player shows it). **Expect:** the green line names two amounts, yours and 85% of it for
  the others.

## New in 1.11.0

Food for your fiefs from your baggage and their own market, names and faces for everyone in your clans, the Merchant's Guild,
and soldiers who become companions. The checks that need both of you come first.

**Before you play**

- [ ] **S1** Both run the setup of 1.11.0 (`ScarcityAndSteel-Setup.exe` for Calradia, `ScarcityAndSteel-MiddleEarth-Setup.exe`
  for Middle-earth). **Expect:** the same "mod build" on both PCs. Keep a copy of your save from before, as always with a
  new version.

**With both of you**

- [ ] **S1** *Names:* each renames a companion (Clan screen, *Members*, click the name). **Expect:** the other sees the new name
  over the party or in the encyclopedia without loading again.
- [ ] **S1** *Faces:* each changes their own face (*Edit appearance*) while the other stands beside them on the map, then you
  meet in a battle. **Expect:** the other sees the new face on the map figure, in the portrait and in the battle.
- [ ] **S1** *Donation:* one gives food to the **other's** fief (town menu, *Donate food to the stores*). **Expect:** both see the
  stores go up by what was given, and the giver's food go down by it.
- [ ] **S1** *Guild:* both go to the Merchant's Guild, just north of Poros, and buy something. **Expect:** it is in the buyer's
  baggage, the price is gone from their purse, and both can leave.
- [ ] **S1** *Promotion:* fight a battle together with tier 5+ soldiers in both parties. **Expect:** each is offered only their own
  soldiers, after the loot and prisoner screens; the other sees the new companion in that clan.
- [ ] **S1** The host saves, closes the game and hosts the save again. **Expect:** names, faces, new companions and bought goods
  are still there for both.

**Alone or together**

- [ ] **S1** Look at Pen Cannoc for a few days. **Expect:** its stores no longer stand at 0 while its market has grain or fish,
  the wounded in the garrison get well, approval rises, and it doesn't rebel. It eats more than it grows, so it still needs food from you when
  its market is empty.
- [ ] **S2** Give a castle of yours food, and look at one that runs short while your clan's nearest town has plenty. **Expect:** it
  takes grain and fish from there.
- [ ] **S2** Leave eligible soldiers in the ranks (*Leave them in the ranks*). **Expect:** the party is as before, and you aren't
  asked again for that battle.
- [ ] **S2** Promote someone when your clan has no free companion place. **Expect:** the window says so and the buttons are off.
- [ ] **S2** Try on armour in the Guild's store and drag a weapon straight onto a companion, then *Done*. **Expect:** they wear it,
  and you paid for it.
- [ ] **S2** Break into a besieged town of yours, then leave it when the siege is over. **Expect:** the siege menu inside, and
  other towns still open to you afterwards. The test once ended inside without any menu and couldn't enter a town after that; if
  it happens to you, note the time, save, and send both logs.

## New in 1.10.2

A fix: a game could close a few seconds after a tournament match ended (twice for a co-op player). Nothing else changed.

- [ ] **S1** Both run the setup of 1.10.2 before you play again (`ScarcityAndSteel-Setup.exe` for Calradia,
  `ScarcityAndSteel-MiddleEarth-Setup.exe` for Middle-earth): a PC with 1.10.1 can't join one with 1.10.2. **Expect:** the same
  "mod build" on both PCs.
- [ ] **S1** In co-op, enter a tournament and play it to the end, joining your matches and watching the others; press keys
  (the View Character key "`" too) while the arena is cleared between matches. **Expect:** the game keeps running through every
  change of match.
- [ ] **S2** The same in a single-player tournament. **Expect:** the same.

If a game closes during a co-op tournament anyway, that player stays entered in it: tournaments in other towns then say you are
"currently enrolled in another tournament". That is Coop's rule, not the mod's. Go back to that town's arena and pick *Continue
tournament*, or *Leave tournament* (an AI takes your place), or the host saves, quits and loads the save again.

## New in 1.10.1

Co-op only: the host's log says what list of men each player's party would take into a battle, so a battle that sends you back
to the map can be explained.

- [ ] **S1** Both run the setup of 1.10.1 before you play again (`ScarcityAndSteel-Setup.exe` for Calradia,
  `ScarcityAndSteel-MiddleEarth-Setup.exe` for Middle-earth): a PC with 1.10.0 can't join one with 1.10.1. **Expect:** the same
  "mod build" on both PCs.
- [ ] **S1** Fight a battle in co-op. **Expect:** in the host's `ScarcityAndSteel_server.log`, a line
  `[coop.battle_lists] ... when Coop readied the battle: N of N would take the field` for your party, and no WARN line from it.
- [ ] **S1** If a battle sends you back to the map with "your party's troop reserve was not received": note the time, then
  keep the host's `ScarcityAndSteel_server.log` before you start the game again (it is replaced at the next start).
  **Expect:** a WARN line `[coop.battle_lists]` that says why the list is empty. Restart the hosted game from its latest save
  and join again to fight on.

## New in 1.10.0

Middle-earth recruits by one simple rule, players choose who else recruits in their fiefs, there is no government, and a
conquered fief takes its new people at once. In both worlds a village forced to give recruits needs a year to give them all
again. Calradia is otherwise unchanged.

### Both worlds

- [ ] **S1** Both run the setup of 1.10.0 before you play again (`ScarcityAndSteel-Setup.exe` for Calradia,
  `ScarcityAndSteel-MiddleEarth-Setup.exe` for Middle-earth): a PC with 1.9.0 can't join one with 1.10.0. **Expect:** the same
  "mod build" on both PCs.
- [ ] **S2** Force a village's notables to give you recruits (the village menu's hostile actions). **Expect:** the usual number the
  first time. Ten days later at the same village only about a ninth of it (2 of 25, say); a small village may have none yet,
  and then the option is greyed out and its tooltip says in how many days it will have some and all. A year after the first
  time the usual number again. In co-op both of you see the same, whoever forced the village.

### Middle-earth

- [ ] **S1** A opens Clan > Fiefs. **Expect:** your fiefs are closed to other clans from the start, and a row lets you allow realms,
  clans or lords by name in all of them.
- [ ] **S1** B tries to recruit in A's village. **Expect:** refused. A allows B (by name, clan or realm): B can recruit there now; A
  stops allowing B: refused again.
- [ ] **S2** As a lord of a realm, recruit in a village of another lord of the same realm. **Expect:** allowed at any relation. In a
  village of a realm at peace with yours, only when your relation with its lord or with its ruler is above 20; the refusal
  names both. A clan serving as mercenaries counts as outsiders.
- [ ] **S2** **Expect:** no government window and no government messages in Middle-earth.
- [ ] **S2** Take a town (or see one change hands). **Expect:** within the hour after the fighting there ends, its notables and
  recruits are of the new owner's people, as many recruits as before.
- [ ] **S3** **Expect:** taverns offer mercenaries a little more often than in 1.9.0, still far less often than without this mod.

## New in 1.9.0

Version 1.9.0 brings a second setup: the same mod in Middle-earth, together with *Tales from the Age of Men* (TAOM). The README's
chapter [Middle-earth](README.md#middle-earth-with-tales-from-the-age-of-men) says what it does and what is different there.

### Calradia

- [ ] **S1** Both run `ScarcityAndSteel-Setup.exe` 1.9.0 before you play your campaign again: a PC with 1.8.0 can't join one with
  1.9.0. **Expect:** the same "mod build" on both PCs, and the campaign goes on from its newest save as before. Nothing of
  your settings changes.
- [ ] **S3** Open the Clan screen's Fiefs page with a town that has many villages. **Expect:** the list of places where lords may
  recruit can be scrolled.
- [ ] **S1** Host your campaign again on the next evening. **Expect:** armies, lords and caravans move from the first minute. Before
  1.9.0 a campaign whose single-player character had been saved in a town could stand still for the whole session (DECISIONS
  CO43).
- [ ] **S2** Only if the host has a game controller plugged in: play a while with fast-forward running, then press a few
  controller buttons in your own game and in another program. **Expect:** time keeps the speed one of you chose. Before 1.9.0
  each press also reached the server's window and could pause the campaign for both (DECISIONS CO44).

### Middle-earth: the first evening

Let setup do its part some hours before you play: it downloads 26 GB.

- [ ] **S1** Both run `ScarcityAndSteel-MiddleEarth-Setup.exe`. **Expect:** it names what it will do (download TAOM, install Coop,
  TAOM.CoopCompat and this mod, change two graphics settings), asks once, and shows the download's progress. Close its
  window in the middle and start it again: it goes on where it stopped. At the end: "Everything is ready" and the same "mod
  build" on both PCs.
- [ ] **S1** Let setup start the game. **Expect:** the first start takes long. If a window says that TAOM.Dependencies "already
  provides Harmony", press *Ok*. The main menu has TAOM's frame, with *Enter The Age Of Men*, *Host Co-op Sandbox*,
  *Join Co-op Sandbox* and *Scarcity & Steel*.
- [ ] **S1** A picks *Enter The Age Of Men*, makes a character, saves on the map and goes back to the main menu; then *Host Co-op
  Sandbox* and that save. **Expect:** the server takes two or three minutes to load, because the world is twice as big as
  Calradia.
- [ ] **S1** B joins and makes a character. **Expect:** no message about different modules or settings. Both see the same map,
  the same date and the same parties.
- [ ] **S1** Fight a first battle together. **Expect:** it can take a minute or more to load while the game builds the shaders of those
  troops; TAOM shows a notice. The next battle against the same people loads normally.
- [ ] **S1** One of you presses ▶▶▶ on the map bar, TAOM's *Extra Fast Forward*. **Expect:** it lights up in both games and the days
  pass about a third faster than with ▶▶, which goes back to the ordinary speed.
- [ ] **S1** Look at the recruits in a town, a village and a castle together. **Expect:** both of you see the same men. After one
  has bought some, their places are empty for the other too, and they stay empty for a year or more. Another realm's castle
  lets you in through its guard, who may ask a small clan for money.

### Middle-earth: later

- [ ] **S2** Ctrl+F9 opens the skill tree; its *Career* button opens TAOM's career screen. **Expect:** each of you has a career
  of their own, and it is still there after hosting the save again.
- [ ] **S2** The RTS camera in a battle (M). **Expect:** the same as in Calradia. TAOM's own camera doesn't open.
- [ ] **S2** Join a tournament. **Expect:** Coop's sign-up menu names three prizes.
- [ ] **S2** An enemy besieges a town or castle of your realm and one of you waits inside. **Expect:** the besieger assaults when
  he is ready.
- [ ] **S2** Day 20 of the campaign, an hour after midnight: a page opens over the map, "The Fellowship Sets Out", with a
  picture and what it changes. **Expect:** it opens in both games. Time runs on behind it, so read it somewhere safe;
  *Continue* closes it. In a town or a battle it waits until you are back on the map. More pages follow, the next on day 26.
- [ ] **S3** Day 30 and day 44 of the campaign: the War of the Ring opens, first in Rohan, then everywhere. **Expect:** one
  message that names your own realm's wars and how many others begin, not seventy. The kingdom screen offers no peace
  for those wars.
- [ ] **S3** Watch a few weeks of that war. **Expect:** towns and castles change hands on both sides, lords go home for men
  when theirs run out, and no realm falls apart within days.
- [ ] After each evening keep the logs (see [Logs](#logs)) and TAOM's own: the newest `taom_debug_*.log` files in the game's
  `bin\Win64_Shipping_Client\Logs`.

## New in 1.8.0

Version 1.8.0 comes with Coop v0.1.9, and the two go together: run the new setup on **both** PCs before you play again. A
PC with Coop v0.1.8 can't join one with v0.1.9. Your campaign goes on from its newest save. The setup is 1.8.0.1 by now, and
the mod in it is still 1.8.0: a PC that already ran the 1.8.0 setup can play with one that ran the new one. To go back,
both run the 1.7.6 setup, kept in a folder of its own.

- [ ] **S1** Both run setup. **Expect:** the same "mod build" on both PCs, "Bannerlord Co-op v0.1.8 doesn't match the
  v0.1.9 release" as a thing setup can fix, and after your yes "Everything is ready". The main menu then has a small
  card with news from the Coop team; the mod's *Scarcity & Steel* entry is there as before.
- [ ] **S1** Run setup 1.8.0.1 on each PC. **Expect:** before "Everything is ready" it says "Cleaned up old files" with what
  went, if there was anything: copies of replaced versions, a Coop download, Coop's `BootPatches.log`; and in the Recycle
  Bin Coop's crash reports older than 14 days and older setups from the same folder. Your saves and settings are as before.
- [ ] **S1** A hosts the newest save and B joins. **Expect:** both play on where you stopped, with the same men, fiefs and
  money. The very first click on the map after joining can do nothing; click again.
- [ ] **S1** A battle of 800-1000 soldiers that you both fight. **Expect:** no crash, and no worse than before. Coop v0.1.9
  packs the soldiers' movement tighter, which should shorten the delays; nobody has measured it with two PCs. Send both
  PCs' `ScarcityAndSteel_client.log`: each battle has a `[perf]` line (LAG.md).
- [ ] **S2** An enemy besieges a town or castle of yours and his assault hasn't begun. A breaks in and waits inside, then B
  does the same. **Expect:** neither of you reads "You cannot interact with the party while another player is interacting
  with it", and the lord assaults when he is ready. A's `ScarcityAndSteel_server.log` has "... is not held for a player
  inside the walls ... (CO32)". Before 1.8.0 he waited for ever.
- [ ] **S2** Sign up for a tournament. **Expect:** Coop's sign-up menu names three prizes. If one of you loses the
  connection during a tournament, that player picks *Continue tournament* or *Leave tournament* in the town afterwards: Coop
  v0.1.9 keeps the place until then, and the other one waits.
- [ ] **S3** Take a town or castle together. **Expect:** when the walls are won the fight can go on in the lord's hall, new in
  Coop v0.1.9: you have 90 seconds to choose who comes along. The defenders in the hall have the assault bonus of the walls
  (25% more health, 10% more damage), and no AI soldier picks things up there.
- [ ] **S3** New in Coop v0.1.9, to keep an eye on: a place on the map where a battle was fought can be searched and
  gives a few men; four more of the game's quests work; the kingdom window opens by itself for a vote on a fief; a click
  on the map starts the time when it stands still.

## New in 1.7.6

Version 1.7.6 continues your campaign (a 1.7.5 save loads); both of you need it.

- [ ] **S1** If A hosts from another PC now: move the campaign with setup ([README](README.md#moving-the-host-to-another-pc)).
  **Expect:** on the new PC setup finds the package beside itself, offers it once, and ends with "Everything is ready".
  Hosting that save, both of you play your own characters again.
- [ ] **S1** A walks a large army at an enemy lord who has a few dozen men, at normal speed and on fast-forward. **Expect:**
  he turns away when you are about 9 map units from him and keeps running while you follow, without stopping or turning
  back. Near one of his castles he runs inside if he can get there before you. B sees the same.
- [ ] **S1** A: Clan screen → Fiefs. **Expect:** on the right, below the governor, *Recruiting by lords* with Allow and
  Deny for all your fiefs and for each settlement of the selected one. Deny all. **Expect:** every row says denied, and
  `ScarcityAndSteel_server.log` has "all fiefs kept to the clan's own recruiters." Over the next days no other lord takes
  men in your villages and towns; yours are still there for you.
- [ ] **S1** Win a battle that you both fight yourselves. **Expect:** your characters' skill pools grow by about 400 XP per
  point of the enemy's strength lost, and the server log has "Skills: battle won ...".
- [ ] **S1** When you stop, A quits the game first while B plays on for a few minutes, then B quits. **Expect:** the second
  Bannerlord window on A's PC stays until B has left, waits ten minutes, saves ("Saving as coop_closed_1, then closing.")
  and closes. The next time B quits first: then it takes half a minute. Hosting `coop_closed_1` brings back everything up
  to the end.

## New in 1.7.5

Version 1.7.5 continues your campaign (a 1.7.4 save loads); both of you need it. A castle or town that only the two of
you take while serving a kingdom as mercenaries now belongs to the clan that led the siege, not to the kingdom.

- [ ] **S1** A hosts the campaign from its newest save. **Expect:** the castle you took together on 2026-12-14 belongs to
  the player who led that siege: their clan is named as its owner on both screens and it is in their clan's list of
  fiefs. `ScarcityAndSteel_server.log` on A's PC has a line "... went from ... to ..., who took it."
- [ ] **S3** Under a mercenary contract, take a castle or town with your own two parties and no lord of the kingdom in the
  siege. **Expect:** "... is yours." for the one who led it, "... is taken. It belongs to ..." for the other, and no
  election. The one who led it also gets the choice to sack, pillage or show mercy.
- [ ] **S3** The same with a lord of the kingdom in the siege. **Expect:** "... is taken. Election is started.", as in the
  game.
- [ ] **S3** Let the contract end. **Expect:** the castle stays yours. (While you own one, the game doesn't let you sign a
  new mercenary contract.)

## New in 1.7.4

Version 1.7.4 continues your campaign (1.7.3 saves load); both of you need it. It makes battles cheaper for the mod
(LAG.md) and builds in the RTS camera: *RTS camera* and *RTS commands* in the settings, personal to each PC. Default
keys: M free camera, ' take over a troop, ; pick one with the mouse, Home hide the interface, / pause, comma slow
motion, period fast forward (the last three in single-player only). If either of you has the standalone RTS Camera
modules enabled in the launcher, untick them: the mod's copy stays off while they are on.

### Co-op: large-battle frame rate

The aim: a 800-1000 soldier battle that stays smooth on both PCs, and numbers that say where it isn't. Coop's battle
size is its own setting (`Documents\Mount and Blade II Bannerlord\CoopData\mod-config.json`, `battleSize`; you play
with 1000).

- [ ] **S1** Keep the logs of this battle: Coop's `Coop_client.log` (and on A's PC `Coop_server.log`) in the game's
  `bin\Win64_Shipping_Client` folder start over when the game starts, and the mod's log keeps only one previous run,
  so after the battle copy them before starting the game again (or run the crash-report exe, which zips them all).
- [ ] **S1** Fight one field battle of 800-1000 soldiers together, both on the field, for at least 2 minutes of
  fighting. Note who was the battle host (the first of you to be ready on the battle screen) and, roughly, how smooth
  it felt for each of you: smooth, a few hitches, troops jumping, or a slideshow. **Expect:** each of you sees your
  own troops move smoothly. If the other player's troops jump or slide while your own move smoothly, that is Coop's
  movement updates, not the frame rate.
- [ ] **S1** After the battle, each of you: open `ScarcityAndSteel_client.log` and find the line starting "[perf]
  field battle". **Expect:** fps in the 30s or better at 1000 soldiers on a PC like A's, with "0.0% slower than 10
  fps". Send both lines (and the Coop logs; the crash-report exe zips them all and hides Steam ids and names).
- [ ] **S2** The same battle size in single-player on A's PC. Its "[perf]" line is the comparison: if co-op is far
  below it on the same PC, the difference is Coop's cost. Watch it from the same kind of view as the co-op battle (your
  character's view or the RTS camera), because what the camera sees can change the frame rate: the line's "view:" part
  shows how close the camera was to the crowd.

### Co-op: RTS camera

- [ ] **S1** In a battle together, each of you presses M. **Expect:** your view leaves your character and flies over
  the battle (Space and Z, the game's jump and crouch keys, raise and lower it); your character fights on under the
  AI. M again goes back. The other player's game is not affected.
- [ ] **S1** From the free camera, give your formations orders (the order menu opens with it; with the command
  system a middle click on an enemy formation orders an attack on it). **Expect:** your troops obey; on the other
  player's screen they move to the same places, a moment later.
- [ ] **S1** Going down mid-battle: let your character be knocked out while you command (stand in front of the enemy
  line, or in single-player use the free camera and let your character charge alone). **Expect:** the view goes to the
  free camera, the red message "Player agent is injured." appears, and you keep commanding every formation you
  commanded: give an order and it is obeyed, to the end of the battle. Your formations are not handed to the AI. Do
  the same for the other player in the same battle: each of you keeps commanding your own troops.
- [ ] **S1** Pause (/), slow motion (comma) and fast forward (period) in a co-op battle. **Expect:** nothing happens
  (single-player only, DECISIONS RT4).
- [ ] **S2** ' in the free camera takes over a troop: the one the camera follows, else the one nearest the camera (;
  then a click picks one); "Controlling: <name>." appears. In co-op you can only take your own troops. M then returns
  to the camera.
- [ ] **S2** In a town or the arena during a co-op session, M does nothing (battles only, RT3).
- [ ] **S2** Change an RTS key in the settings (*RTS camera* area), Save, then try it in the next battle. **Expect:**
  the new key works and the old one does nothing. Keys never react while you type in the chat.

### Either player (real game)

- [ ] **S2** Single-player battle: pause, slow motion and fast forward work, and the RTS camera works as in co-op.
- [ ] **S2** Switch *RTS camera* off in the settings and restart the game. **Expect:** M does nothing and the log says
  "RTS: camera off".

## New in 1.7.3

Version 1.7.3 continues your campaign; both of you need it. New defaults: siege assault defenders x1.25 health and
x1.1 damage (were x2 and x2), workshops x10 income (was x15). On the host's PC these three are also set in
`settings.ini`, so they apply the next time the campaign is hosted.

- [ ] **S1** Defend or attack a siege assault. **Expect:** the start message says the defenders have 1.25x health and
  deal 1.1x damage; they fall noticeably faster than in 1.7.2.
- [ ] **S2** The clan's daily income shows a "Workshop revenue bonus" line about 9 times a workshop's vanilla payout
  (x10 in all), down from 14 times.

## New in 1.7.2

Version 1.7.2 continues your campaign. Both of you need it (Coop refuses different versions), but only the host's
settings matter for a co-op campaign.

- Your settings (main menu → *Scarcity & Steel*, or Ctrl+F10 there) now apply to every campaign you play or host,
  saved ones included. The first time a saved campaign loads with 1.7.2, its own copy of the settings is replaced by
  yours, and the log lists every value that changed. In co-op the host's settings apply to everyone, as before.
- Ctrl+F10 also opens the settings in the main menu and on the party, inventory, clan and kingdom screens; not in
  battles. In a co-op campaign you joined they are read-only: the host's.
- When Esc or Ctrl+F10 does nothing, the log says why (a line starting "[settings-ui]").

### Co-op: two players

- [ ] **S1** Before hosting, A opens the settings in the main menu (Ctrl+F10 or *Scarcity & Steel*), changes a value
  you can see in play (for example the skill XP multiplier), presses Save, then hosts the campaign and B joins.
  **Expect:** A's server log (`ScarcityAndSteel_server.log`) has "Settings: N value(s) in this save's copy differed
  from the main-menu settings, which apply to every campaign (S14): ..." the first time; both join messages show the
  same fingerprint, and the change is in force for both of you.
- [ ] **S1** On the campaign map both of you press Ctrl+F10, then Esc → *Scarcity & Steel*. **Expect:** the settings
  window opens read-only: "This co-op campaign's settings: the host's." If it doesn't open, the log has a
  "[settings-ui]" line saying why; send the zip from `ScarcityAndSteel-CrashReport.exe`.

### Either player (real game)

- [ ] **S2** Single-player: change a setting in the main menu and load a saved campaign. **Expect:** the change is in
  force (Ctrl+F10 shows it) and the log has the "Settings: ... differed" line. Change it again in the campaign's
  window and Save: in force at once, and the main menu's settings show it too.

## New in 1.7.1

Version 1.7.1 continues *PreDef* as well. Both of you need it: the host's setting decides, and each game applies it to
the soldiers it fights with.

- Co-op battles: the AI soldiers no longer pick up weapons, arrows or shields from the ground. The game's own search for
  something to pick up crashed B's game in the siege defence of 13 December: it read an item already taken off the
  ground while Coop was keeping both battles' items the same. B's game was running the attackers, which is why they
  froze on A's screen. Players still pick things up, and soldiers still take stones and fire pots from the piles.
  Single-player battles are unchanged.
- `ScarcityAndSteel-CrashReport.exe` 1.0.1 also hides the Windows account name on the first lines of the game's logs,
  and the game's machine id.

### Co-op: two players

- [ ] **S1** A hosts *PreDef* with 1.7.1 and B joins. **Expect:** both join as before; no ERROR lines in either log or
  the server log.
- [ ] **S3** Defend a siege assault together. **Expect:** neither game crashes. When the battle starts each game's log
  has "[coop.pickup_guard] co-op siege: AI soldiers leave items on the ground (N so far).", and at its end "...: ground
  pickups switched off for N AI soldier(s) (...); pickups after: 0 by them, ...". Arrows, javelins and dropped weapons
  stay on the ground unless one of you takes them; the defenders still throw stones and fire pots from the piles. If a
  game crashes anyway, both of you run `ScarcityAndSteel-CrashReport.exe` 1.0.1 (the player whose game crashed before
  starting the game again) and send the zips.
- [ ] **S2** A field battle together. **Expect:** the same lines with "co-op battle"; a soldier who loses his weapon
  fights on with what he carries.

### Either player (real game)

- [ ] **S2** A battle outside a co-op session. **Expect:** no "[coop.pickup_guard]" line; AI soldiers pick weapons up
  from the ground as before.
- [ ] **S3** Settings (Ctrl+F10), Coop area: "Battles: AI soldiers leave items on the ground"
  (`coop.pickup_guard.enabled`, on); off lets them pick up again in co-op.

## New in 1.7.0

Version 1.7.0 continues *PreDef* as well: load it and every change below is in force. No default changed; the new
switches are new settings, so nothing in the save is ignored.

- Sieges are left to the game's AI: veteran infantry keep together (the tighter formations by troop tier) runs in
  field battles only and no longer slows soldiers on walls and ladders (the setting "Veterans: also in sieges" brings
  it back). Spears first no longer makes anyone change weapons in a siege, and leaves soldiers at engines, stone piles
  and ladders alone.
- Defenders' ammunition in a siege assault, by the walls: x4 at level 1, x6 at level 2, x8 at level 3. Stone piles,
  fire pots, the defenders' mangonels and ballistas, and every defender's arrows, bolts and throwing weapons (a quiver
  fills up again when it is down to a third, until the extra is used up). The attackers' ammunition is unchanged.
- Stones thrown by hand from the walls hurt at most 2 men: the one hit and the closest other. Catapult stones and fire
  pots, thrown or launched, are unchanged.
- Co-op: when one player's game leaves a battle, Coop hands it to the other player, and the reserves it sent in after
  that were sent to the corner of the map, outside it; the game then dropped them on whatever ground it found, which
  could be out of the fight. They now come in at their side's reinforcement point. In sieges the log says once a minute
  when nearly all attackers have stopped moving.

### Co-op: two players

- [ ] **S1** A hosts *PreDef* with 1.7.0 and B joins. **Expect:** both join as before; no ERROR lines in either log or
  the server log.
- [ ] **S3** Defend a siege assault together (as in 1.6.0). **Expect:** each game's log has "[siege.ammo] siege
  assault, walls level N: defenders' ammunition xM; ..." when it starts and "Siege ammunition (...)" when it ends; the
  stone piles and the mangonel last several times as long; your quiver fills up when it is down to a third. A stone
  thrown by hand into a crowd on a ladder brings down at most 2 men; at the end the log has "Hand-thrown stones: ...".
  No "Veteran cohesion" line for the siege, and the "Spears first" line says no one was made to take the polearm up.
- [ ] **S3** If one of you leaves (or crashes) while the siege battle runs: on the other game the attackers' new
  reserves come in at their side's reinforcement point and join the assault; none stand idle away from the fight. The
  log has "[coop.stray_spawns] N soldier(s) the game would have put at the map's corner given their side's
  reinforcement point instead". If the attackers on the ladders stop moving anyway, the log
  has "[coop.stray_spawns] siege watch: ..." lines a minute apart. Then both of you run
  `ScarcityAndSteel-CrashReport.exe` (the player whose game crashed before starting the game again, since Coop's
  logs start over) and send the zips it saves on the Desktop.

### Either player (real game)

- [ ] **S2** Custom battle, siege, as the defender, with walls level 1 and then level 3. **Expect:** the log's
  "[siege.ammo]" line says x4, then x8; stone piles and engines last that many times as long.
- [ ] **S3** Settings (Ctrl+F10): each 1.7.0 part has its own switch and numbers (`siege.ammo.*`,
  `siege.hand_stones.*`, `tactics.cohesion.sieges`, `coop.stray_spawns.enabled`).

## New in 1.6.0

Version 1.6.0 is made to continue your running campaign, *PreDef*: load it and every change below is in force. The
settings whose default changed got new names, so *PreDef* gets the new values (mercenary rarity 5, auto-resolve
armour weight 1); the old names in the save are ignored with a warning in the log.

- Co-op sieges: both players can break into a town or castle besieged by an enemy of both, also while its assault is
  being fought (Coop used to refuse with "Not available while a player is involved in this siege."), wait inside
  together and defend it together. The besieging lords now assault while a player waits inside, as in single-player;
  Coop used to freeze them until the player left.
- Spears first: soldiers carrying a spear (or pike, glaive, lance) and a sword, axe or mace fight with the spear, and
  take the sidearm only when more enemies on foot are within 2 m than mounted enemies within 50 m.
- Veteran infantry keep together: tier 4 and higher foot soldiers who find themselves alone and ahead of the others
  of their unit slow down until the others catch up; with their unit they charge at full speed.
- Auto-resolve counts the whole armour effect (it counted half), so well-armoured troops win more auto-resolved fights
  and lose fewer men, more so at higher tiers. The strengths shown before a battle stay the game's.
- Horse crashes also happen in tournaments: galloping into an arena wall can hurt the horse and throw the rider,
  unless horse, saddle and rider are top tier.
- Tavern mercenaries are five times rarer: about one tavern in five has a group on a given day.
- A crash fix (the bug is in 1.5.0 too): the looter rule's search for a new patrol point could start from a point in
  the sea near a coast, and the game's map pathfinding crashed on it (the game closed with no message). It could
  happen at any hour, most likely right after starting a new campaign or loading a save, when many looters look for
  new patrol points.

### Co-op: two players

- [ ] **S1** A hosts *PreDef* with 1.6.0 and B joins. **Expect:** both join as before; parties, clans, fiefs and
  inventories are as you left them. The server log has no ERROR lines; it has the warnings "unknown setting
  'recruit.mercenaries.appear_chance' ignored" and "... 'armour.autoresolve.strength' ignored" once, on loading.
- [ ] **S3** An enemy of both of you besieges a town or castle. A breaks in ("Break in to help the defenders"), then B
  breaks in too. **Expect:** neither of you gets "You cannot interact with the party while another player is
  interacting with it". Wait inside together (the campaign's time runs). When the besiegers are ready they assault;
  both of you get the defence prompt and fight on the walls together, each with your own troops. The server log has
  "[coop.siege] <town>: the besieging party ... is not held for a player inside the walls ...".
- [ ] **S3** A defends a siege assault while B is outside. B goes to the town. **Expect:** B's "Break in to help the
  defenders" can be picked (no "Not available while a player is involved in this siege."). B loses a few men
  breaking in, picks to help the defenders in the next menu and enters the running battle on A's side. B's log has
  "[coop.siege] <town>: breaking in stays available while its assault is fought (CO31)." If B's game shows the battle
  but B is not put into it, or something else goes wrong, note what you saw and send both logs and the server log.
- [ ] **S2** A battle with spearmen who also carry swords or axes (Vlandian, Sturgian or Imperial infantry). **Expect:**
  they fight with their spears, also in the melee, and draw the sidearm only when pressed close by footmen. Each
  game's log has one "Spears first (steering): ..." line per battle.
- [ ] **S2** A few tier 5-6 infantry in one formation with many recruits; order a charge (F1 F3). **Expect:** the
  veterans keep with the recruits instead of running far ahead, and charge at full speed once among them. The log
  has "Veteran cohesion (steering): ... slowed K time(s)" per battle.

### Either player (real game)

- [ ] **S2** Single-player, a mounted tournament: gallop into the arena wall. **Expect:** the horse stops dead and
  is hurt, and you are thrown most times with modest Riding. The log has "cavalry: horse crashes this tournament: ...".
- [ ] **S2** Visit a few taverns over a few days. **Expect:** most have no mercenaries; about one in five has a group.
- [ ] **S2** Auto-resolve a fight of your well-armoured tier 5-6 troops against a larger party of recruits.
  **Expect:** you lose fewer men than in 1.5.0. `sns.status`: "weight 1, damage taken by tier T1 x1.00, ...", the
  factor falling as the tier rises.
- [ ] **S3** Settings (Ctrl+F10): each 1.6.0 part has its own switch and numbers (`coop.siege.break_in`,
  `coop.siege.free_besiegers`, `tactics.spears.*`, `tactics.cohesion.*`, `armour.autoresolve.weight`,
  `recruit.mercenaries.rarity`).

## New in 1.5.0

Version 1.5.0 adds what you asked for, and it is made to continue your running campaign, *CoopPrePatch*. Every
feature below works in that campaign from the moment it is loaded; only the unlocked starts need a new campaign to be
seen.

That save, and the three autosaves the Coop server made before it, can't be loaded with 1.4.0 at all: the game stops
with "Array dimensions exceeded supported range" and "Could not load the game!". One of the mod's saved texts, the
volunteer refill timers, is bigger than the game's save format can hold; this broke every save made with 1.2.0 to
1.4.0 after a campaign's first day. 1.5.0 reads those saves and saves long texts in pieces, so its own saves load
normally (DECISIONS S12, S13).

- Javelins do 6 times the damage to horses, like spears and lances; javelins, throwing spears and throwing axes do
  2.5 times the damage to shields.
- Companion limit 5 times the game's (15 at clan tier 0, 5 more per tier); companions and family learn skills 5 times
  faster than before.
- Tournament bets 15 times the game's; a tournament awards an armour piece, a weapon and a standard instead of one
  prize.
- Looters keep away from towns, and from villages unless they are 50 or more.
- In co-op, two players who enter the same tournament fight each other one against one in round one; your health is
  as before afterwards (tournaments never change it). A duel anywhere else is not possible with Coop (v0.1.9 neither); see
  DECISIONS CO30.
- *Trade tips* in town markets: the goods on sale that sell for more in another town, by the prices you have heard,
  with more detail at higher Trade skill.
- Auto-resolve now counts the armour buffs, so well-armoured high-tier troops lose fewer men in it.
- Every start on the new-campaign screen (king, vassal, mercenary) can be picked.

### Co-op: two players

- [ ] **S1** A hosts *CoopPrePatch* with 1.5.0 and B joins. **Expect:** both join as before; your parties, clans,
  fiefs and inventories are as you left them. The server log (`ScarcityAndSteel_server.log`) has no ERROR lines, and
  once (on loading) the warning "[save] The save holds 1 text(s) longer than the game's save format allows (the
  longest 196,460 bytes; ...)". After the server's next autosave, hosting that autosave shows no such warning.
  Within an hour of game time looters standing at a town's gate walk away from it.
- [ ] **S1** Both, in a town: open the market (*Trade*). **Expect:** a *Trade tips* panel at the top centre:
  "Trade N. Best buys here, by the prices you heard in K other towns." and rows such as "Velvet: sell in Danustica"
  with "+45 each: buy for 120, sell for 165." below (from Trade 25). Each player sees their own tips (the prices you
  heard on your own travels), so A and B may differ. Hover an item: the panel goes while the item's tooltip is up and
  comes back after. *Hide* folds it to its title bar; *Show* opens it again.
- [ ] **S2** Both: enter the same town's tournament (both choose to join in Coop's tournament screen). **Expect:**
  round one has eight matches of two, and match one is A against B. It is fought live, each of you controlling your
  own fighter; the other matches go as usual. After the tournament, both heroes' health is what it was before. The
  server log has "[towns.tournament_duels] 2 players entered the tournament in <town>: round one is one against one
  and the players are drawn against each other."
- [ ] **S2** A player wins a tournament. **Expect:** the town menu, the arena's panel and the tournament screen name
  three prizes, an armour piece, a weapon and a standard; the winner's inventory has all three once someone has left
  the finished tournament.
- [ ] **S2** Both: bet on yourself in a tournament. **Expect:** the most you can bet in a round is 2,250 denars (4,500
  with Deep Pockets) on both players' screens.
- [ ] **S2** Clan screen (L). **Expect:** the companion limit is 15 plus 5 for each clan tier (30 at tier 3), and
  hiring companions past the old limit works.
- [ ] **S2** A battle with javelin throwers against cavalry. **Expect:** horses fall to one or two javelins; shields
  hit by javelins or throwing axes break much sooner than before.
- [ ] **S3** Over a few weeks: a companion's skill bars fill about 5 times faster than in 1.4.0; no looter party
  camps at a town; looter parties under 50 stay away from villages.
- [ ] **S3** Auto-resolve a battle of well-armoured tier 5-6 troops against a larger force of tier 1-2. **Expect:**
  fewer of your armoured troops fall than in 1.4.0.

### Either player (real game)

- [ ] **S1** In a town market at different Trade skill (the panel's title tooltip lists the steps). **Expect:** any
  skill: 3 goods with "Sells for more there than it costs here."; Trade 25 adds the profit per item and 2 more goods;
  50 adds "You can afford 12 of 20: about +540 in all."; 75 adds "Also <town>: +30 each." (or "No second town pays
  more."); 100 adds "Heard 3 days ago, about 1.5 days away." In a town you have heard nothing about: "You have heard
  no prices from other towns yet." The panel never covers an item's tooltip, and it is not shown in villages, in
  loot or stash screens or in your own inventory.
- [ ] **S2** Single-player: start a new campaign. **Expect:** the start screen's king, vassal and mercenary starts can
  be picked without having reached them before. `economy.starts.unlock_all` off: the game's locks are back.
- [ ] **S3** Settings (Ctrl+F10): each 1.5.0 feature has its own switch and numbers (`cav.horse_damage.javelin_mult`,
  `armour.shield_damage.*`, `armour.autoresolve.*`, `party.companions.*`, `skills.companion_xp.*`,
  `towns.tournament_bets.*`, `towns.tournament_prizes.enabled`, `towns.tournament_duels.enabled`,
  `towns.trade_panel.*`, `ai.looters.*`, `economy.starts.unlock_all`).

## New in 1.4.0

Version 1.4.0 removes arrow logistics, as you decided: ammunition works as in the base game again. Every battle
starts with full quivers and javelin stacks, and there are no Ammunition Supplies to buy, carry or restock. Saves
from earlier versions still load; their Ammunition Supplies are taken out of the world when they are loaded.

It also turns the arena's tournament list into a panel beside the arena's menu, as you asked: the menu stays usable
while it is shown, and every town has its own *Track* button, so you can track several towns at once.

### Co-op: two players

- [ ] **S1** A hosts a save from 1.3.x whose parties carry Ammunition Supplies. **Expect:** the server log has "Arrow
  logistics was removed in 1.4.0: took N Ammunition Supplies out of M parties and K settlements …"; neither player's
  inventory nor any town market has Ammunition Supplies, and no town menu offers *Restock ammunition*.
- [ ] **S2** Both: two battles in a row with archers or javelin throwers. **Expect:** full quivers and javelin stacks
  at the start of both.
- [ ] **S1** Both, in a town: choose *Go to the arena*. **Expect:** a *Tournaments* panel beside the arena's menu, not
  a popup: the town you are in first, "(you are here)", if it holds a tournament, then the other towns nearest first,
  each "<town>, N hours away" or "about N days away" with "Prize: <item>" below and a *Track* button. Both panels show
  the same towns and prizes; the times are each player's own. The menu's options still work while the panel is up.
- [ ] **S1** Both: press *Track* on two towns. **Expect:** a green "Tracking <town> on the map: …" for each, both
  towns marked on your map at the same time, and their buttons now say *Untrack*; the other player's map marks
  neither. Press *Untrack* on one: "Stopped tracking <town> on the map." and only that mark is gone.

### Either player (real game)

- [ ] **S1** Single player: load a save from 1.3.x whose party carried supplies. **Expect:** a yellow "Arrow logistics
  has been removed: your party's N Ammunition Supplies are gone, and your troops start every battle with full
  quivers, as in the base game."; none left in the party screen or a town market. The settings screen (Ctrl+F10) has
  no Arrow logistics area; the log warns "unknown setting … ignored" for each old `ammo.*` line. Save and reload: no
  message.
- [ ] **S1** Hover a row of the arena's panel. **Expect:** the prize, the exact travel time ("1 day 5 hours away at
  your party's current speed."), when the tournament ends, the town's realm and whether you are at war with it; for a
  far town whose tournament ends sooner than you can get there, "It may be over before you get there." Each row's two
  lines fit; nothing is cut off, and the panel doesn't cover the menu.
- [ ] **S1** With the panel up: *Tournament leaderboard* (the panel steps aside and comes back when the leaderboard
  closes), join the tournament or a practice fight and come back (the panel is there again), then *Back to town
  center* (the panel goes). Esc in the arena's menu opens the game's menu as usual.
- [ ] **S1** Press *Hide* on the panel. **Expect:** it goes; *Tournaments elsewhere (N)*, above *Back to town center*,
  shows it again, and N counts the other towns. Hidden, it stays hidden at later arenas until you show it again, load
  a save or rejoin.
- [ ] **S3** In single-player, `towns.arena_info.popup_on_enter` ("Show the list in the arena's menu") off.
  **Expect:** the panel starts hidden in the arena's menu; *Tournaments elsewhere (N)* shows it.
  `towns.arena_info.enabled` off: no panel and no option.

## New in 1.3.1

Version 1.3.1 fixes a reported bug: hired Sellswords held in a shield wall threw no javelins and didn't attack after
F1 F3 (Charge). They stood with their shields up until the looters killed them. Soldiers that the game's
start-of-battle wake-up missed behave exactly like that, and the mod now wakes any such soldier the way the game does
(*Keep troops battle-ready*, on). Troops that already fight are left alone, so nothing else about their behaviour
changes.

### Co-op: two players

- [ ] **S1** Early game, A hires a few Sellswords in a tavern and fights looters. Put the infantry in a shield wall
  and wait for the looters. **Expect:** the Sellswords throw javelins once the looters are in range. Press F1 F3
  (Charge). **Expect:** they break formation and fight. Afterwards, send A's `ScarcityAndSteel_client.log`: its
  "Troop readiness:" lines show the men's state at each Charge order and whether any soldier had to be woken.
- [ ] **S2** A battle A and B fight on the same side. **Expect:** both players' troops engage. B's
  `ScarcityAndSteel_client.log` has a "Troop readiness:" line for the battle; send it if it says "woke".

### Either player (real game)

- [ ] **S1** Any field battle you command: order everyone to charge (F1 F3). **Expect:** everyone charges. The log
  has "Troop readiness: Charge ordered for ... (N AI soldier(s): N alerted, 0 paused)" and, when the battle ends,
  "Troop readiness: ... check(s) after deployment; every soldier was battle-ready each time." If it says "woke N
  soldier(s)" instead, the fault happened and was fixed; please send that log.

## New in 1.3.0

Version 1.3.0 adds horse crashes and the player's cleave, and fixes marching together.

- **Horse crashes.** A galloping horse with a rider that runs into a tree, rock, wall or fence, or onto a braced pike
  or a couched lance, and stops dead is hurt and may throw its rider. The damage is what the horse's own charge would
  do to a man at that speed. Protection comes in three equal parts: the horse's tier, the saddle's tier and the
  rider's Riding. A tier 0 or 1 horse and saddle with Riding under 25 take all the damage and throw the rider almost
  always at full gallop; a tier 6 horse and saddle with Riding over 200 take none and never throw. Reining in never
  counts, and a stop against soldiers only counts with *Crash: count men and horses* on (it is off).
- **Cleave (your own character only).** With Polearm above 250 swinging a two-handed polearm, or Two Handed above 250
  with a two-handed sword, axe or mace, a swing cuts through the first man into the next, up to three men, each hit
  weaker (60% of the force, then 36%).
- **Marching together, after a review:**
  - Ending a march now stops the follower's party. Before, it kept following the leader.
  - A follow order left over from a saved game is taken back.
  - The leader's nearby battle no longer overrides an order of the follower's own.
  - The follower stops outside towns more reliably.
  - Two players can't end up following each other.
- **Two older battle features now work.** Testing the crash found that three of the mod's battle logics never ran
  their setup, so these did nothing in battle until now:
  - Control-group presets saved in the party screen now put your troops into their groups when a battle starts.
  - Charging cavalry and *Follow Me* riders now really ride at full speed.
  - The lord's hall fight after a siege counts as part of the assault, so its defenders get the stronger-defender bonus.

To raise a skill for the cleave checks in a single-player test game: turn the cheats on, then type
`campaign.set_skill_player TwoHanded | 300` in the console (Alt + ~). Coop turns cheats off, so in co-op you need the
real skill.

### Co-op: two players

- [ ] **S1** B marches with A and, without clicking anywhere, types `!march stop` in the chat box. **Expect:** "You go
  your own way…"; B's party stops where it is and no longer follows A, into towns or anywhere else; A's chat shows "B
  goes their own way (Scarcity & Steel)".
- [ ] **S1** B marches right behind A and A rides into a town. **Expect:** B stops outside ("A went into <town>: your
  party waits outside.") and does not go in.
- [ ] **S1** B marches with A, clicks a village a little way off, and on the way A attacks bandits within about 3 map
  units. **Expect:** B carries on to the village ("March with A paused…"); once B's order is done and A is still
  fighting, B moves to the battle about a second later.
- [ ] **S1** While B marches with A: save, host again and rejoin, as in
  [Save, host again, rejoin](#save-host-again-rejoin). **Expect:** no march. If the save still had B's party following
  A, B sees "Your party no longer follows A's party: a march together ends with the session…" and stays where it is.
- [ ] **S2** While B marches with A, A joins an army (or besieges a town). **Expect:** "March with A ended: their party
  joined an army" (or "is in a siege"). B's party stops where it is: it does not trail the army or walk to the siege
  camp.
- [ ] **S2** B marches with A; A talks to B. **Expect:** A is not offered *Let's march together* while B's party
  follows A. If both of you still end up following each other, within a couple of seconds one of you gets "March with
  … ended: their party already follows yours…". Neither party is left standing still.
- [ ] **S2** A battle together where each player's cheap cavalry (tier 1 or 2 horses, recruits) charges braced
  spearmen or rides through woods. **Expect:** now and then a horse stops dead and its rider is thrown. A thrown
  rider is on foot on both screens. A horse is never hurt twice for one crash.
- [ ] **S3** A player with Two Handed (or Polearm with a two-handed polearm) above 250 swings into a tight group of
  enemies. **Expect:** the swing goes through two or three men, on both screens. The other player's troops and
  companions don't cleave.

### Either player (real game)

- [ ] **S2** On a cheap horse (tier 1, no saddle) with low Riding, gallop straight into a tree, a big rock or a wall.
  **Expect:** the horse stops dead and takes damage: what its own charge would do to a man at that speed (in the
  automated test, 27 of a fast horse's 235 hit points at full gallop). You are almost always thrown. The log
  (`ScarcityAndSteel_client.log`, or `_local.log` in single-player) has a "cavalry: horse crashes this battle:" line
  after the battle.
- [ ] **S2** The same with a tier 6 horse, a tier 6 saddle and Riding above 200 (single-player:
  `campaign.set_skill_player Riding | 250`). **Expect:** no damage and you stay on.
- [ ] **S2** Gallop, then rein in hard to a stop in the open. **Expect:** no crash.
- [ ] **S2** Gallop straight at a steep hillside or the battlefield's edge until the horse stops. **Expect:** no crash
  (only objects count: trees, rocks, walls, fences).
- [ ] **S2** Gallop into a shield wall. **Expect:** no crash (soldiers don't count unless *Crash: count men and horses*
  is on); the charge itself works as before.
- [ ] **S3** With Two Handed at 300, swing a two-handed sword at a tight group of enemies (two or three standing side
  by side). **Expect:** the swing cuts through the first man into the second and sometimes a third, each hit weaker.
  A thrust, a shield block or a swing that does no damage stops at the first man. At 250 or below, a sword stops at
  the first man as before. The same with Polearm at 300 and a two-handed polearm (swung, not thrust).
- [ ] **S3** Companions and troops with high skills swing at groups. **Expect:** they never cut through (only the
  player's character cleaves).
- [ ] **S1** In the party screen, open *Control groups*, put one troop type (say your crossbowmen) in group 5 and save.
  Start a field battle where you command. **Expect:** those troops start in group 5 (key 5 selects them), the rest
  as before. Before 1.3.0 the presets were saved but did nothing in battle.
- [ ] **S2** Order your cavalry to charge from far off. **Expect:** the riders close at a full gallop instead of
  holding back to keep formation.

## New in 1.2.0

Version 1.2.0 adds a refill window for recruits (each empty slot refills on a random day 84 to 126 days after it was
emptied, never sooner), cheap or free recruits in your own fiefs, a 50% recruiting premium paid to the lord wherever
another lord grants you rights, the tournament list at the arena, perk texts on the skill tree's cards, both perks
of a tier for some extra XP, a *Control groups* button in the party screen, the settings window's help tooltips,
marching together in co-op (`!march stop` in the chat ends it), a clan leader's party size and the merged clan's
companions and family in the skill tree for a player who joins the other player's clan, and new Sturgian army template
shares. Other sections of this page were updated for it too: recruitment (the prices, your own fiefs, the refill
window), the recruiting rights between the two players (the prices), control groups (the button) and the 1.1.0 row
on the perk cards. (Its rows on Ammunition Supplies are gone, since arrow logistics was removed in 1.4.0, and its
rows on the tournament list moved to [New in 1.4.0](#new-in-140), which turned the popup into a panel.)

Marching together runs only in the follower's game: it gives the follower's party the orders a click on the map would
give, and Coop sends them to the server like any other order. In its rows B follows and A leads.

### Co-op: two players

- [ ] **S1** B clicks A's party on the map (not at war, neither of you in an army). **Expect:** Coop's conversation;
  after Coop's options, *Let's march together: I will follow your party. (Scarcity & Steel)*. A sees Coop's waiting
  text and no line of ours.
- [ ] **S1** B picks it. **Expect:** the reply "You will follow A's party when you leave this conversation…", then
  Coop's options again with *I will go my own way now. (Scarcity & Steel)*; the conversation stays open. A's chat
  shows "B marches with your party (Scarcity & Steel)".
- [ ] **S1** B picks *I must leave now.* and lets time run. **Expect:** about a second later B follows A ("You march
  with A's party…"); A moves freely and B keeps following.
- [ ] **S1** B clicks a point on the map. **Expect:** "March with A paused…"; about a second after arriving, "You
  follow A's party again."
- [ ] **S1** A enters a town. **Expect:** B stops outside ("A went into <town>: your party waits outside.") and follows
  again when A leaves.
- [ ] **S1** A attacks bandits with B within about 3 map units. **Expect:** "A is in battle: your party moves there…",
  then the join menu. *Help*: B fights with their own troops. *Leave*: B follows A again and is not sent to that
  battle again.
- [ ] **S1** B talks to A again and picks *I will go my own way now.* **Expect:** "You go your own way…"; A's chat
  shows "B goes their own way (Scarcity & Steel)"; B's party stays where it is.
- [ ] **S1** B marches with A again, rides off with a click and types `!march stop` in the chat box (any channel).
  **Expect:** the line is not sent; B gets "You go your own way…" and is not taken back to A; A's chat shows "B goes
  their own way (Scarcity & Steel)". `!march stop` when not marching: "You are not following anyone's party. A march
  is ended by the player who follows…"
- [ ] **S1** While B marches with A: save, host again and rejoin, as in
  [Save, host again, rejoin](#save-host-again-rejoin). **Expect:** no march (see also the 1.3.0 row on a follow order
  left in the save).
- [ ] **S1** Both: open the skill tree (C on the map) and pick a skill with perks. **Expect:** every perk card shows
  its effect texts, one line per effect (such as "(Captain) …"), with nothing cut off; hovering a card shows the
  game's tooltip. The tree opens at level 0 and scrolls with the mouse wheel over the cards; another skill starts at
  level 0 again.
- [ ] **S1** B, with a perk taken at a tier and at least the shown price in the pool: "Also take (N XP)" on the other
  card. **Expect:** "Request sent to the host: <perk> as well (N XP). Waiting for its answer...", then "Skill tree:
  <your name> also took <perk> (N XP from the pool)." in the status line and the chat; both cards say "Taken"; "Skill
  XP to spend" is N lower and no skill level drops. The server log has one `[skills.pool.requests] … took perk … as a
  second perk …` line. A repeats it on A's own character.
- [ ] **S1** Both: open the settings (Ctrl+F10) and hover a setting's name. **Expect:** a tooltip with its help, range
  and default.
- [ ] **S2** B recruits in B's own fief (a village counts if B owns its town or castle). **Expect:** a quarter of the
  usual price, and B's gold drops by exactly the price shown; with Serfdom or Noble Retinues in B's kingdom, 0, and
  the recruits still join.
- [ ] **S2** With a companion: "Also take" works for the companion too. With too little XP in the pool the button is
  greyed out.
- [ ] **S2** Both: open the party screen (P). **Expect:** a *Control groups* button at the bottom centre, just
  above *Cancel*/*Done*, covering nothing of the game's (gold, speed and morale stay visible). The upgrade popup
  hides it until closed; its tooltip names Ctrl+F11 and says presets work with any number of troops. Click
  it: the preset editor opens, and its first line says presets apply from the next battle, with any number of troops.
  Close it: the party screen works as before (drag troops, *Done*, Esc). *Done*: the button is gone. The loot screen
  after a battle has no button.
- [ ] **S3** B empties a notable's open slots and both of you play on. **Expect:** no refill before day 84; the slots
  refill between days 84 and 126, on both screens at once. On both players' games the refill line of `sns.status`
  ends "timed by the host", and the hint on an empty slot is the game's own.
- [ ] **S3** A switches `coop.march.join_battles` off between sessions, as in
  [Save, host again, rejoin](#save-host-again-rejoin); B marches with A again and A fights. **Expect:** B only follows.
- [ ] **S3** While B marches with A, A joins an army (or besieges a settlement). **Expect:** B gets "March with A
  ended: …"; A's chat shows "B goes their own way (Scarcity & Steel)".
- [ ] **S3** B joins A's clan with Coop's *join clan* (Coop offers it only while B's clan holds no fief and is in no
  kingdom; do this after the other checks between your two clans). Then B opens a claimed town's Governance window →
  *War goals*. **Expect:** the claims are coloured from A's (now B's) realm, not from B's old clan's.
- [ ] **S3** After joining A's clan, B leaves and rejoins, then hovers the party size in the party screen.
  **Expect:** B's limit is still a clan leader's at A's clan tier (the clan tier line as in
  [Party size and economy](#party-size-and-economy)), not about 60% of that bonus.
- [ ] **S3** After joining A's clan, B opens the skill tree. **Expect:** it lists B and the clan's companions and
  family, but not A. B can raise a skill of a companion who came from B's clan, and so can A; neither can spend on the
  other's own character.
- [ ] **S3** A switches `skills.tree.both_perks` off between sessions, as in
  [Save, host again, rejoin](#save-host-again-rejoin). **Expect:** the other card of a pair says "Other perk chosen"
  and has no button; perks already bought as second perks stay taken.

### Either player (real game)

These need the real game but not both players.

- [ ] **S1** Load a 1.1.1 save that still has `recruit.slow_refill.days_per_slot` in settings.ini. **Expect:** one
  "unknown setting … ignored" warning in the log; empty slots refill 84 to 126 days after loading, none sooner.
- [ ] **S2** Check a troop's upgrade cost and a captured lord's ransom value in your own fief, then in a town where you
  pay the fee. **Expect:** the same values in both places. Tavern mercenaries in your own town cost their tavern
  price.
- [ ] **S2** With fewer than 20 troops: set presets and start a battle you command. **Expect:** no order-of-battle
  screen, and the troops are in their preset groups from the start.

## New in 1.1.0

Version 1.1.0 adds the Governance window (approval, taxes, food, wars, development, culture), the skill tree with
perks, 30 recruit slots per notable, heroes' ammunition (removed with arrow logistics in 1.4.0), stronger siege
defenders, a patient siege AI, AI war and peace with claims, and a tournament in every town. Other sections of this
page were updated for it too: recruitment (the clan tier message, mercenaries at three times the price, the refill of
30 slots), skills (the skill tree) and settlement culture.

In co-op, each choice in these windows (a tax slider, the noble tax, a food decree) is a request
to Coop's server, and the numbers only the server keeps (tax rates, rebellion days, refugees, hoards, herds, war
claims) come back as answers, all as hidden lines in Coop's chat. A's own game asks the server just as B's does. A
refused request shows in red: "Scarcity & Steel: <reason>". The server log has one line per request:
`[net] <player> <topic> <key> '<value>': applied` or `refused (<reason>)`.

### Co-op: two players

- [ ] **S1** Both enter the same town and choose *Governance* in its menu (it shows the approval, such as
  "Governance (approval 63, content)"). **Expect:** the town's page (Approval, Taxes, Food & stockpiles, Development,
  Culture) and a tab for its realm, with the same numbers on both screens. Esc, *Close* or Ctrl+F7 closes it.
- [ ] **S1** Both, in that town: hover the *Tax rate* slider. **Expect:** greyed out, "Only <lord>, the leader of the
  clan that holds <town>, sets its taxes." On the realm tab, the *Noble tax* slider says "Only the ruler, <name>, sets
  the noble tax."
- [ ] **S1** Both open *Food & stockpiles* there. **Expect:** after a short note that the host's game is being asked,
  the same food stocks, refugees, hoard and livestock on both screens. *Requisition hoarded food* and the *Slaughter*
  buttons are greyed out: "Only the leader of the clan that owns <town> can issue this decree." (slaughter: "… or its
  governor can order this.").
- [ ] **S1** Both: the realm tab's *Wars* section, if that realm is at war. **Expect:** the same wars and claims on both
  screens ("Our claim: …", "Their claim: …", each held, taken or lost). A war that began during the session may show
  "Claims: asking the host..." for a moment. Then `sns.status` on both: the `war` line says "host's state received"
  and ends with the same fingerprint.
- [ ] **S1** An AI realm declares war or makes peace during the session. **Expect:** both see the same message, such
  as "Vlandia declares war on Sturgia. Claims: Sargot, Tyal. Sturgia claims Ocs Hall in return." or "Vlandia and
  Sturgia make peace. Claims taken: … Exhaustion: …", a second or two after the game's own notice. The server log has
  a "[war] … declares war on …" or "[war] … make peace" line.
- [ ] **S1** Both on the map. **Expect:** town and castle names end with the same development number on both screens,
  such as "Pravend [3]"; the town's Governance window → *Development* shows the same number and the buildings behind
  it.
- [ ] **S1** B, in the skill tree: a perk card's *Take* button. **Expect:** "Request sent to the host: <perk>. Waiting
  for its answer...", then "<your name> took <perk>."; the card turns *Taken*, and the other perk of its pair offers
  "Also take (N XP)" (see [New in 1.2.0](#new-in-120)). *Classic view* shows the perk taken too. The server log has a
  `[skills.pool.requests]` line "… picked perk …". A repeats it.
- [ ] **S1** After a battle won together. **Expect:** both players' "Skill XP to spend" grows (a few thousand XP for a
  band of looters, 400 per point of the enemies' strength), with no chat message in co-op. The server log has
  "Skills: battle won …" lines.
- [ ] **S1** Either player's character levels up (the game's level-up message). **Expect:** the character button on
  the map doesn't light up for it (`skills.tree.hide_level_up_alert`), and no new errors in that player's log or the
  server log. It still lights up when a perk is ready to take.
- [ ] **S2** A and B (clans at tier 2 or more) open *Recruit troops* in the same village. **Expect:** each notable shows
  30 slots in three rows of 10, the same troops on both screens.
- [ ] **S2** B buys a recruit from the second row (slots 11 to 20) of a notable who has that row open for B, then
  *Done*. **Expect:** as in single-player: B's gold drops once by the price shown, the recruit joins B's party, and the
  slot is empty on both screens. No red message, and no new warning in B's log or the server log.
- [ ] **S2** If B wins a tournament. **Expect:** B's "Skill XP to spend" grows by 6,000, and the town holds a new
  tournament from the next day.
- [ ] **S3** B, owning a fief X: Governance → *Taxes*, drag *Tax rate* to 150% and let go. **Expect:** the slider stays
  at 150%; A opens X's Governance window (or presses *Refresh*) and sees 150%; the *Taxes* line under *Approval* says
  "(rate 150%)". The server log has "[governance] <B's name> set the tax rate of X to 150%." and a
  `[net] … gov.tax … '150': applied` line.
- [ ] **S3** A, in B's fief X. **Expect:** the *Tax rate* slider is greyed out: "Only <B's name>, the leader of the clan
  that holds X, sets its taxes."
- [ ] **S3** If one of you rules a realm: realm tab → *Noble tax*, set 6%. **Expect:** the other player sees 6% after
  *Refresh*, and the server log has "[governance] <name> set the noble tax of <realm> to 6%." Vassal clans' daily
  income gets a "Crown tax" line and the ruler's a "Taxes from nobles" line; a player ruler's share arrives on a day
  the ruler is out on the map (Coop pauses a player clan's daily gold in settlements and battles).
- [ ] **S3** B's town X is besieged or has food for fewer than 10 days: Governance → *Food & stockpiles* → *Slaughter
  25% of the livestock*, confirm. **Expect:** no message on B's screen (expected in co-op); the section refreshes with
  more food ("Fresh meat") and a smaller herd, and A sees the same. The server log has "[food] … slaughtered N animals
  for M food in …" and a `[net] … food.slaughter …: applied` line.
- [ ] **S3** B's town X with food *Hoarded by townsfolk* (they hoard while approval is below 40): *Requisition hoarded
  food*, confirm. **Expect:** 80% of the hoard goes into the stores (as much as fits) and approval falls by 10; the
  button then says "The townsfolk won't stand another requisition for 30 days." The server log has "[food] …
  requisitioned N food in …".
- [ ] **S3** A and B assault a town or castle together. **Expect:** both see "Siege assault: the defenders fight with
  2x health and deal 2x damage to the attackers." at the start. Defenders take about twice the usual hits to fall and
  hit twice as hard, the same on both screens; no new errors in any log.
- [ ] **S3** A town of B's falls to approval 30 or below (for example at a 200% tax while poor or hungry). **Expect:**
  only B gets "Unrest in X: approval N (at or below 30). …"; A gets nothing. At 15 or below B gets "X may rebel: …",
  and both see the same *Days at or below 15* "N of 14" in its *Approval* section (the hover ends "Counted by the
  host; refreshed when this window opens.").

### Either player (real game)

These need the real game but not both players.

- [ ] **S1** The Governance window: hover each line of *Approval* and *Taxes*. **Expect:** every line explains itself;
  "Heading toward" shows the target and its main reason, such as "58 (fed, modest living)". Nothing overlaps or runs
  out of the window.
- [ ] **S1** A village's *Governance*. **Expect:** "The villagers share the approval of <town>, …" and the village's
  own *Tax rate* slider.
- [ ] **S1** The skill tree: click through the skills. **Expect:** each shows its perk tiers on a trunk with your
  level marked, cards that say "Needs N", "Take the tier below first", "Taken" or "Other perk chosen" or offer *Take*
  or "Also take (N XP)", and the cost in XP on each buy button. *Classic view* opens the game's character screen for
  the same hero. In a town or battle scene, C opens the game's screen.
- [ ] **S2** *Recruit troops* with a notable at a low relation, then again after raising it. **Expect:** slots open in
  groups of five; hovering a locked slot names the relation that opens it.
- [ ] **S3** In your own town: *Manage town*. **Expect:** a *Culture: <culture>* row whose tooltip shows the mixture.
- [ ] **S3** With verbose logging on (see [Before the session](#before-the-session)), watch an AI siege. **Expect:** AI
  besiegers assault only with about twice the defenders' strength and a ram, a siege tower or a breach. The game's
  own test usually asks about as much already, so "[siege.ai] assault on X held back: attackers …" lines in the
  server log are occasional (none in one 90-day automated run, 16 in a 45-day run); `sns.status` counts them on the
  `siege.ai` line.
- [ ] **S3** A siege assault left to *Send troops*, with about twice the defenders' numbers. **Expect:** a close
  result; with fewer, the assault usually fails.
- [ ] **S3** A long war between AI realms (realm tab → *Wars*, exhaustion). **Expect:** peace soon after one side's
  exhaustion reaches about 60, or once the winner holds every town it claimed; a side at 80 gets its peace even with
  the winner's claims untaken. Between two empire realms, only once one of them reaches 70.
- [ ] **S3** After a village is raided: its town's *Food & stockpiles*. **Expect:** *Refugees* with "From <village>: N"
  on hover, and the village as "<village> (raided)": "Looted" until it is rebuilt, then "N% of normal" while its
  fields recover.

## Recruitment and recruiting rights

- [ ] **S1** Both, clan tier 0 or 1: in a town and a village, hover *Recruit troops*. **Expect:** disabled with
  "Scarcity & Steel: your clan needs tier 2 to recruit in towns and villages; it is tier 0 now (renown raises the clan
  tier)." (your own tier). Until tier 2 your troops come from taverns and prisoners.
- [ ] **S1** Both: visit the same town's tavern at the same time. **Expect:** both see the same mercenaries at the same
  price, about three times the usual. Over a few days of travel, taverns have groups of the usual size, as in the
  game. B hires one: B's gold drops by the price shown, once.
- [ ] **S2** Tier 2 or more, a town whose lord has a relation from −10 to 9 with you. **Expect:** recruit prices 2.5
  times the usual (the fee plus the 50% premium). Buy one: your gold drops by the price shown, once, and the lord's
  rises by 1.5 times the usual price.
- [ ] **S2** Relation 10 or more with a town's lord. **Expect:** prices 1.5 times the usual; the lord gets the extra.
- [ ] **S2** Your own town or a village of your own town or castle. **Expect:** a quarter of the usual price; nothing
  at all while your kingdom has Serfdom or Noble Retinues. The gold taken matches the price shown.
- [ ] **S2** Relation below −10, or a kingdom at war with yours. **Expect:** disabled with "Lord X has not granted you
  the rights to recruit from this fief." ("Lady" for a woman, "village" in villages), followed by the reason, such as
  "Scarcity & Steel: your relation with him is -15; he sells recruiting rights from -10 and grants them without a fee
  from 10." or "Scarcity & Steel: you are at war with his realm."
- [ ] **S3** Empty one notable's open slots and note the day. Look again after 83 days, then until day 126.
  **Expect:** nothing refills before day 84; between days 84 and 126 the slots refill on scattered days, and by day
  126 they are all full again. Both players see the same slots. (Single-player: hovering an empty slot says "a new
  recruit should appear here in about N days", counting down.)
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
  offers *Ask A for recruiting rights*, with a tooltip that says what applies now and what recruits cost, for example
  "(now: granted; recruits cost 150% of the price (the 50% premium goes to the lord))".
- [ ] **S3** B: *Ask A for recruiting rights*. **Expect:** B gets a green "Request sent to A. …" and the option is
  disabled for a minute. Both chat boxes show the direct line "May I have recruiting rights at X?" without any tag.
  A gets a yellow note, then (on the map) a pop-up: *Grant rights at X* / *Grant rights at all my fiefs* / *Refuse
  rights at X*.
- [ ] **S3** A closes the pop-up with *Later*. **Expect:** nothing changes; A can still answer from the fief menu or
  by typing.
- [ ] **S3** A: *Grant rights at X*. **Expect:** green notes for both. B's *Recruit troops* in X works at once, at 1.5
  times the usual price (A receives the extra), and the *Ask* option is gone.
- [ ] **S3** A: *Refuse rights at X*. **Expect:** a red note for B. B's *Recruit troops* in X is disabled with "Lord A
  has not granted you the rights to recruit from this fief. Scarcity & Steel: he refused your request for recruiting
  rights." ("Lady", "she", "village" as above). B can ask again.
- [ ] **S3** A: *Grant rights at all my fiefs*, then in one village's menu, *Recruiting rights for other players* →
  refuse there. **Expect:** granted at every fief of A's except that village.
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
  **Expect:** B pays 2.5 times the usual price once (as shown); A's gold rises by the fee and premium, 1.5 times the
  usual price.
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

- [ ] **S1** Both: ride and fight for a while. **Expect:** skills don't level up by themselves. The skill tree (C on the
  map, or Ctrl+F9) shows "Skill XP to spend" growing.
- [ ] **S1** Both: C on the map. **Expect:** the skill tree opens instead of the game's character screen, on your own
  character. The line under your name reads "You", and the note ends "The host checks and applies every click; its
  answer shows below and in the chat." Only your clan's heroes are listed, never the other player's character.
- [ ] **S1** B, with enough XP to spend: select Trade, "+1 level". **Expect:** the status line says "Request sent to
  the host: Trade +1. Waiting for its answer...", then "<your name>: Trade +1 (now N)." The chat line "[Chat] Skill
  tree: <your name>: Trade +1 (now N)." appears on B's screen only. Within about a second, Trade's level and "Skill XP
  to spend" update. A sees B's new Trade level in the encyclopedia. The server log has one `[skills.pool.requests]`
  line for the click. This is the first real test of this chat round trip.
- [ ] **S1** B: "+5 levels" buys five levels and "Up to N" up to the skill's next node; each button shows its cost in
  XP and is greyed out when the pool can't pay all of it. "Spend automatically" answers "<your name>: spent
  automatically, N levels." A repeats the "+1 level" check on A's own character.
- [ ] **S1** A: the server log has, once, "Skills (co-op server): players spend their own pools and pick perks in the
  skill tree (requests over Coop's chat, checked by the host); automatic spending follows skills.pool.auto_spend =
  Nobody."
- [ ] **S1** Next in-game day, both. **Expect:** a reminder "Scarcity & Steel: you have N unspent skill XP. …" if your
  pool can buy a level.
- [ ] **S2** With a companion: the line under the companion's name reads "Companion - takes both perks of every tier by
  itself, free", and the companion's XP waits until you spend it (since 1.12.0).
- [ ] **S3** A switches `skills.pool.coop_requests` off between sessions (load the save in single-player, Esc →
  *Scarcity & Steel* → Skills, save, host again). **Expect:** the skill tree is read-only, with the note "In this co-op
  campaign the host spends every pool automatically. Perks: take them in the Classic view (the game's character
  screen), which Coop sends to the host." The server spends every pool each hour. A perk taken in *Classic view*
  shows as *Taken* in the skill tree soon after.

## Party size and economy

- [ ] **S1** Both: party screen, hover the party size. **Expect:** the clan tier line is about 27 / 89 / 235 / 576 /
  1371 / 3230 for a clan leader at tiers 1 to 6 (0 at tier 0).
- [ ] **S1** Both: hover the daily wages. **Expect:** a "Scarcity & Steel wage rate" line (×0.2).
- [ ] **S2** Upgrade a troop. **Expect:** the cost is seven times the usual.
- [ ] **S3** With a workshop: clan finance. **Expect:** the daily income has a "Workshop revenue bonus" line of 14
  times the workshop's own payout.

## Control groups

- [ ] **S2** In the party screen, open the presets with its *Control groups* button (or Ctrl+F11), put tier-5 archers
  in group 2 and tier-4 archers in group 3. Start a field battle that you command. **Expect:** during and after
  deployment the order bar shows those troops in those groups, and reinforcements join their preset group.
- [ ] **S2** The other player joins that battle. **Expect:** that player's groups stay as usual (only the commanding
  player's presets apply).

## Settlement culture

- [ ] **S1** Both: `sns.culture` right after joining, and again a few days later. **Expect:** both PCs show the same
  fingerprint each time.
- [ ] **S3** After two to four weeks: a border settlement's Governance window → *Culture* shows a mixture of cultures
  (for example Vlandia 96.0% and Battania 4.0%) and "Moved on the last day"; an inland one shows a single culture.
  Nothing changes culture without a conquest. Both see the same shares. (The mixture shows on the map's names only
  with `culture.nameplate.on_map`, off by default since 1.1.0.)
- [ ] **S3** A freshly conquered town of another culture: Governance → *Approval*. **Expect:** "Foreign rule" about
  −10, shrinking as the realm's culture spreads.
- [ ] **S3** If the fingerprints ever differ: B leaves and rejoins. **Expect:** equal again.

## Save, host again, rejoin

- [ ] **S1** At the end of the session: A saves in the server's window (Esc → Save), both exit the game, A closes
  the server's window and hosts the same save again, and B rejoins. **Expect:** the same settings fingerprint as
  before, equal `sns.culture` fingerprints, skill levels, pools
  and perks as they were, and in the Governance window the same tax rates, food numbers and war claims as before the
  save. Keep the save's `.sav` and `.json` files together.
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
7. When setup itself fails: `%LOCALAPPDATA%\ScarcityAndSteelSetup\setup.log`.
