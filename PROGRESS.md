# Progress

Live status so a later session can pick up where this one stopped. Newest entries first.

## Version 1.17.0: War Sails (2027-01-02, mod build 56e6d2ee)

The user: updates need not fit the running campaign any more; the mod is for plain co-op Bannerlord, not the LOTR mod; and it has to be fully compatible
with War Sails, on the newest game and Coop that go together (v1.5.7 and v0.1.9).

- **Done:** WS1 to WS6 and AH20. War Sails is optional and loads before the mod; the RTS camera, its orders and the pickup guard work at sea and in landings in
  co-op too; the setup starts the game with War Sails (W switches it off) and the main menu says when the game has dropped it; Nord army templates
  with battle plans; our AI lords' extra orders need a road by land; sea battles have their own name in the Chronicle.
- **Found by the tests:** the game drops the DLC without a word when the Steam account doesn't own it, so the first "War Sails" run was one without it. The
  Ashen Host landed on the Nords' island, where its army, without a ship, would have been
  stuck (AH20). The free camera was off at sea in co-op only, which no single-player run shows; the sea test now asks the co-op rule as well.
- **Not ours:** about 90 of the winner's men count as routed after a sea battle, and with command given to the AI from the start all men stand on one
  ship. Both are the same with the mod's features off.
- **Tests:** numbers in COMPATIBILITY, "Testing status". New: `-WarSails`, `-Sea`, also with `-Join`.

## Version 1.16.0: captured nobles, idle archers, the Guild on the road (2026-12-30, mod build cd837d5c)

The user: after large battles the host got 3 or more captured nobles and the second player none, and the rest couldn't be found; two of three enemy
archers stood idle with enemies beside them; and the Merchant's Guild should travel from city to city, with banners in its store.

- **Done:** RE47 (the winners capture the whole beaten army, players take the nobles in turn), AT41 (archers never stand idle), MG7 and MG8 (the
  Guild's round of sixteen cities, 45 banners).
- **Causes:** the game captures an unwounded lord with a chance of only 25%; the others lose their party, are nowhere for days and then sit in a town.
  A skirmishing line of archers turns only when it starts or stops moving, and an archer's AI sometimes loses every target.
- **Found by the tests, not by reading:** in a co-op load frames pass before the map exists, which would have stopped the Guild's round for good; the
  campaign's own tick rests while menus are open, so a player's game never said that it had left a battle; tents hidden while the Guild moved
  didn't come back; the name hung over the city, not the camp.
- **Tests:** numbers in COMPATIBILITY, "Testing status". New: `-Nobles`, also with `-Join`; `-BattleSides` counts idle archers; `-Additions` photographs the caravan
  and rides after it.
- **Played (2026-12-31):** the user hosted a session with a second player on it, about 100 minutes, no error in the host's logs. In a siege they
  defended together 7 nobles were captured, 4 by one player and 3 by the other. The archers' line is missing: in the one field battle the other
  player's PC controlled the enemy.
- **Not tested on purpose:** the rest of PLAYTEST "New in 1.16.0".
- **Handover to another PC (2026-12-31):** CLAUDE.md and HANDOFF.md are new, and `tools/dev/peek`, which reads the game's code.

## Version 1.15.1: horse archers as before 1.13.0 (2026-12-30, mod build 2234f49b)

The user, after playing 1.15.0: horse archers "do weird clustered cavalry charges even with arrows, they stay still near the border, not
responding to commands"; "revert all changes made with the above update regarding Horse Archers".

- **Done:** AT38 is out: the feature, its three settings, its tests, the plan's exception for it and the full speed. The battle code is that
  of 1.12.2 again. Why it went wrong: AT40. Old settings files and saves may still name the settings; they are ignored.
- **Tests:** 2,170 unit tests; check-patches 116 classes, 0 failed; check-coop PASS. Two battles of 250 Khuzaits against 250 Vlandians: the
  horse archers do what they did with the feature off (an enemy rider within 10 m 35-38% of the time). Hosted on a copy of the user's newest
  save with one automated player, a battle of 856 soldiers: PASS on both games, 0 errors.
- **Not tested:** two people together (PLAYTEST "New in 1.15.1").

## Version 1.15.0: the Ashen Host (2026-12-30, mod build 39985ca4)

The user, after the Chronicle: "I need to to work on something grander and even more impressive, and a lot more tangible ... as long as it
doesn't break the save anything goes. No LOTR update."

- **Built:** AH1-AH19: an invasion from the sea after three signs, a warlord with a health bar and rings of fire, burning weapons, arrows and
  men, burning towns on the map, seven relics, beacons, the War Table (Ctrl+F6), fireworks when it is broken. Feature page:
  [ashen](docs/features/ashen.md).
- **Found by the tests, not by reading:** Coop's server numbers a new realm itself, so the Host wasn't recognised and made peace (AH18); a
  light tied to a skeleton crashed the game as the battle closed (AH16); the game dresses every new ruler anew and puts him on a horse; Coop
  doesn't tell players that a realm has ended, so their games went on listing it (the mod marks its own as gone there).
- **Tests:** numbers in COMPATIBILITY, "Testing status". New: `-Ashen`, also with `-Sieges`; a long run keeps a diary of the Host.
- **Known limits:** the War Table's map isn't there for the first moments of a session. In a battle of two players the second one's
  health bar may be two seconds behind. The user's newest save still has the party that ignores its first clicks after joining (1.14.0).
- **Not tested:** two people together (PLAYTEST "New in 1.15.0").

## Version 1.14.0: the Chronicle of Calradia (2026-12-30, mod build 68c4f0ca)

The user, for New Year: "Make a cool and impressive addition to our scarcity and steel mod, think of it as a new years gift. Surprise Us."
Calradia only, and on the current save.

- **Built:** LG1-LG9: the campaign's history as a book (Ctrl+F8), names earned by deeds, rivals, a title card before large battles, the
  new year with fireworks. Feature page: [legends](docs/features/legends.md).
- **Found by the tests:** a running campaign's own log keeps battles, wars and fiefs for a week only, so a book begun late starts with
  weddings, births and alliances (LG2); a daily index would have been a hundred lines of Coop's chat a day for each player (LG8).
- **Tests:** numbers in COMPATIBILITY, "Testing status". New: `-Legends`.
- **Known limits:** the new year waits for the map: with another window open it is celebrated when that closes.
- **Seen on the way:** on a copy of the user's newest save the joined player's party doesn't go where its first clicks after joining send
  it; every later move works. The same with 1.12.2 and with every feature of the mod off, so it is Coop's with this save, not the
  mod's. On another save of the same campaign it walks at once. TAOM published v2.0.42.4 on 29 December; the mod is made for v2.0.42.3.
- **Not tested:** two people together (PLAYTEST "New in 1.14.0").

## Version 1.13.0: AI lords and defenders, horse archers, skill cap 350 (2026-12-29, mod build 206af2a3)

The user's list of seven: the gate and ladder exploit in sieges, relief parties picked off one by one, daily troop XP for AI lords,
horse archers, besiegers who ignore a relief army, skill balance (cap 350, slower XP), and garrisons that stay at home.

- **Built:** SK47-SK49 (skills), CA20 (troop XP), CA21-CA24 (self-preservation, helping allies), CA25 and CA26 (garrisons to the
  front, few large armies), SG11-SG13 (gate, ladders), AT38 (horse archers), AT39 (when patches on formations' behaviours are applied).
- **Found by the tests, not by reading:** patching a formation behaviour at module load broke the game's movement orders (AT39); men
  who took a gate's handle or a fork while still in the ranks crashed the third siege (SG13); on the user's save, lords who had fetched
  men rode back to fill the emptied garrisons and never raised an army (CA25); horse archers were held to a trot (AT38).
- **Tests:** numbers in COMPATIBILITY, "Testing status". New tools: `-BattleSides` also measures and traces horse archers, `-Sieges` counts
  ladders; the `campaign_ai` line at the end of a session lists every realm's armies.
- **Known limits:** horse archers are caught less but die as often: a formation that fights until its arrows are gone still charges. A
  garrison's men only move as far as lords have room, food and pay for them, so a rich realm keeps many at home for weeks. The gate
  can flap while attackers and defenders fight over the handle.
- **Not tested:** two people together (PLAYTEST "New in 1.13.0"). **Seen on the way:** a co-op run that stood still for 13 minutes was the
  PC asleep, not the game.

## Version 1.12.2: characters stand again in the inventory and party screens (2026-12-29, mod build b9e05ab3)

The user, with a screenshot of the inventory: "All Players and NPCs have this visual bug, please fix. Minimal Testing and compatitable
with the same save file".

- **The cause was 1.12.1 (CO48):** its new patch on `Agent.FadeOut` was the mod's first on the `Agent` class. Applying it at module load
  made .NET look up the game's animations by name before the engine had any, and the empty answers stayed until the game was closed.
- **Fixed:** `FeatureHost` holds back every patch class that names `Agent` until a game starts. The crash fix of 1.12.1 is otherwise as
  it was. Nothing in the save is touched. If it ever happens again, the log says so at game start.
- **Tests:** seen in the party and trade screens before and after, with the mod's features off for comparison; `-Newborns` again; one
  co-op run on a copy of the user's newest save. Numbers in COMPATIBILITY, "Testing status".
- **Both setups' `--check`:** all 78 files match. They exit 1 on this PC because a `Coop.CrashReporter` of the user's own last game was
  still running (and, for Middle-earth, the shader setting of the test's Documents folder).
- **Not tested:** the inventory in co-op, Middle-earth, two people together (PLAYTEST "New in 1.12.2"). **To keep in mind:** 1.12.1's tests
  passed with this fault in them, because they count errors and nobody looked at the screenshots.

## Version 1.12.1: no crash when a horse leaves before its rider is seen (2026-12-29, mod build 3222a71a)

The user: "There was a crash on my computer just now, please diagnose, address, and fix it. It may have been due to the high number
of troops. Please bring down the troop cap to 800 from 1000."

- **The crash** (Windows' dump and Coop's log): `TaleWorlds.Native.dll` 0x32978b, reading address 0xf8, on a worker thread of the
  engine, in the last part of a co-op battle of 1,489 and 865 men, many mounted. The battle had stood at Coop's limit of 2,000 soldiers
  and horses, so Coop held new soldiers back; the last thing its log shows is a horseman built 91 seconds after his death had come in,
  and killed at once. The user was right about the numbers: horses count too.
- **The cause (CO47):** the engine hides a new soldier until he and his horse are loaded, and reads the horse's body even when the horse
  has already been taken away. Building and killing 1,500 horsemen in one step did not crash; taking the horse away in the same step
  did, every time (3 of 3); the two runs with a dump show the same address, called from the same place.
- **Built:** `NewbornGuardFeature`: before a horse or rider is taken off the field, the one who stays stops waiting for the other
  (`Agent.SetRenderCheckEnabled`, the game's own switch). `coop.newborn_guard.enabled`, on. Coop's code and the timing of deaths are
  untouched.
- **The troop cap** is not the mod's: it is `battleSize` in Coop's `mod-config.json` on the hosting player's PC, now 800 there, in both
  Documents folders (DEV_GUIDE, "The PC of 1.11.0"). The first co-op run had read the other folder's file and still fought with 1,000.
  With 800 the same battle had 856 soldiers instead of 1,006, and 1,195 soldiers and horses at the start instead of 1,480.
- **Tests:** `-Newborns` (new); numbers in COMPATIBILITY, "Testing status". 2,074 unit tests, `check-patches` 108 classes, 0 failed,
  `check-coop` PASS.
- **Not tested:** two people in a battle at the limit (PLAYTEST "New in 1.12.1"). **Not proven:** that the horse in the user's crash had run
  off the field; the log names those who left only by an id. **Seen on the way:** one half of a living pair taken away and the other then hit
  by an arrow crashes the engine elsewhere; Coop always takes both, so nothing was done.

## Version 1.12.0: companions and family take their perks by themselves (2026-12-29, mod build 79c55166)

The user: "implement a auto skill taker for all companions and family members in the players clans. It should also take both perks
for free", with 85% of the normal experience in return, and the XP to be spent by hand; on their current save.

- **Where it stood** (the host's log of their last session): 150 perk clicks for the two clans, 86 of them second perks paid with
  pool XP, while companions' XP was spent for them every hour on the skill that earned it.
- **Built (SK44-SK46):** `AutoPerks` and `AutoPerkBehavior`: both perks of every tier a skill reaches, on the authority, when a skill
  rises, when somebody joins the clan, right after a load and every hour. 85% of skill XP and awards for them
  (`skills.auto_perks.xp_percent`: x20 becomes x17). Nobody's pool is spent automatically any more: `skills.pool.auto_spend` = Nobody
  replaces `skills.pool.auto_invest` under a new name, because the old default stands written out in every settings file (the log
  says once that the old name is ignored). The skill tree says so under a companion's name.
- **In game, automated** (`-Additions` has three new steps):
  - Co-op on a copy of the user's save: 51 companions and family members (24 and 27) had about 8,300 perks missing; all taken on the
    first tick, 0 missing in both games. A level-up by hand from 53 to 150 cost the levels only and brought 12 of 12 perks. A
    companion earned 850 XP where the player earned 200. Final build: 21 of 21 checks, every join check, PASS on both games.
  - The save the server wrote, hosted again: all 13,550 perks there, nothing left to take, PASS on both games.
  - Middle-earth, single-player: PASS, 11 checks. The first run showed that somebody hired while the game is paused had to wait for
    the next hour: they now take their perks as they join.
- **Outside the game:** 2,074 unit tests; `check-patches` 107 classes, 0 failed; `check-coop` PASS; no new Harmony patch. Both setups'
  `--check`: all 78 files match, exit 0.
- **Not tested:** two people together (PLAYTEST "New in 1.12.0").

## Version 1.11.0: food for the fiefs, names and faces, the Merchant's Guild, promoted soldiers (2026-12-29, mod build fd69fa09)

The user's prompt: "four features for the co-op overhaul mod": city food balance, companion customization, a Merchant's Guild on
the training field, and exceptional soldiers who become companions; everything in co-op for both, on the current save (Pen
Cannoc, `town_B5`, is starving in it), first work on a new laptop (what differs there: DEV_GUIDE).

- **What Pen Cannoc's trouble was** (a copy of the save, day ~561): stores 0 of 300, 33 a day too little, all 538 men of the
  garrison wounded by hunger, approval 11, and 23 days already counted towards a rebellion, while its market held 205 grain and
  fish and the player's party 2,576 food. Nothing in the game or the mod connected the three.
- **Food (FD6-FD8):** *Donate food* in the menus of the players' fiefs (`FoodDonationWindow`, request `food.donate`); a player's
  fief takes grain and fish from its market in the daily step (`FoodMarkets.Feed`), castles from the clan's nearest town; food
  that ends a famine sets the days towards a rebellion back to 0, and the fiefs are fed once right after a load. That last
  rule came from the tests: in one of the first two co-op runs the town rebelled the day after it had been fed.
- **Characters (CH1-CH3):** rename and *Edit appearance* on the Clan screen's Members page (`ClanMemberPanel`,
  `AppearanceScreen` with the game's own face editor); gender and age as switches, off.
- **Merchant's Guild (MG1-MG6):** 1,117 goods in the game's own trade screen. In a story campaign it is the training field; in
  sandbox and co-op, which have none, a place of the mod's own at the same spot.
- **Promotion (PR1-PR6):** kills counted per soldier of the player's own party (`VeteranCountLogic`), a window after the loot and
  prisoner screens, the companion made on the authority.
- **Found by the tests and fixed before release:** Coop dropped the Guild's purchases, because it knows no id for a settlement
  that is no town, village or hideout (MG6); the Guild's entry was added before StoryMode's training field menu existed, so a
  story campaign would have had none; the promotion window now also waits while one of the game's random events is open.
- **In game, automated** (`-Additions`, new):
  - Single-player sandbox and story (`-Story`, new): PASS, 0 errors; a loaded save keeps names, faces, companion and Guild.
  - Co-op on a copy of the user's save, one automated player: all 18 feature checks passed (300 food given, new name and faces,
    a purchase and its price the same in both games, a soldier promoted after a battle of 1,278 against 256), and the save the
    server wrote was hosted again with all of it there: PASS on both games.
  - Pen Cannoc without any donation, 10 co-op days: stores 0 to 300, wounded 538 to 333, approval 11 to 33, no rebellion.
  - 1.10.2 loads and plays a save that holds the Guild: PASS.
  - The test said "the party is in the same place" is wrong by 2 to 16 units on this save right after walking from where its
    party stands. The released 1.10.2 does the same there, so it is older than this version. The places agree again later.
- **The test itself:** it answers the game's "Safe Mode" box and its random map events (one kept the engine paused and froze a
  battle's clock); `-Story`, `-SiegeAt`.
- **Unit tests:** 2,057 pass. `check-patches` 107 classes (88 applied, 19 skipped, 0 failed) and the RTS camera's 59 applied;
  `check-coop` PASS (21 shared methods, none skippable).
- **Release:** both exes in `artifacts\setup`, version 1.11.0, mod build fd69fa09; `--check` with that build in place: all 78 files
  match, exit 0 on both. The last co-op pass on the final build: 18 of 18 feature checks, server PASS. The user installs it
  themself; the game folder holds their 1.10.2 again. TAOM published v2.0.42.4 on 2026-12-29: the Middle-earth setup is made
  for v2.0.42.3 and says so.
- **Not tested:** two people together (PLAYTEST "New in 1.11.0"): the other player's screen for names and faces, both promoting
  after one battle, both in the Guild at once. The new features in Middle-earth's co-op. A promotion at the default 10 kills in a real
  battle: the test's battles are short, so it ran with 4 (the best soldier had 9).

## Version 1.10.2: no crash between tournament matches (2026-12-18, mod build 3deccb9e)

The user passed on a report from the other player of their co-op games, hosted in Calradia on the user's other laptop: "was in
a tournament, at the end of a round i won, i spammed the tilde " ` " key for the freecam, which i then abruptly crashed", and
after rejoining, tournaments in other towns said they were "currently enrolled in another tournament". Their crash report came
with it.

- **What the report showed:** the same crash twice, on 2026-12-15 and 2026-12-17, each about five seconds after a match ended,
  as Coop opened its menu for the next match (Windows: an unhandled .NET exception). No log said where.
- **The enrolment is Coop's rule:** Coop 0.1.9 keeps a disconnected player's place in a tournament (the bracket waits, with no
  time limit, in memory only), and its check for "another tournament" counts that place. Way out: in that town's arena, Coop's
  menu offers *Continue tournament* and *Leave tournament* (an AI takes the place, which lifts the block); or the host saves,
  quits and loads, which empties Coop's tournament state. Changing that would mean patching Coop's own code: not done.
- **A test for it:** `-Join -Tournament` (`AutotestTournament`): the joined player enters the nearest tournament through Coop's
  menus, joins its matches and watches the others, wins its own, and presses the View Character key ("`") again and again
  whenever its character is not fighting (`AutotestViewKey`). `AutotestExceptions` now also takes the exceptions .NET hands to
  no handler unless asked (AccessViolationException), so a crash inside the engine leaves its C# path in the log.
- **The cause, found by two runs that crashed as the player's did:** the first crashed without the key ever being pressed, so
  the key had nothing to do with it; the second logged the path. Between matches Coop clears the fighters still standing with
  `Agent.FadeOut(hideInstantly: true, hideMount: true)` (`TournamentMatchLifecycle.ClearNativeAgents`); in the removal callback
  the RTS camera built into the mod asked the engine to take an outline off each one (`RTSCameraSelectCharacterView` and
  `RTSCameraComponent.ClearContourColor`), outline or not, after its visuals were gone: an AccessViolationException, which no
  catch stops. The game's own single-player tournaments clear their fighters the same way (`OnMatchEnded`, hidden at once).
- **Fixed (DECISIONS RT8):** at a removal the RTS code asks the engine to take an outline off only when it had put one on,
  once, and only when a body stays on the field (killed or knocked out); the Command System's ground marker likewise, and a
  rider leaving without a body leaves its mount's outline alone. A first version went by the state Deleted; run 3 showed the
  game doesn't report a faded-out fighter that way (64 removals, none Deleted; it held only because no outline was on), so the
  rule now goes by the body. Counters in `RtsHost` (removals by state, engine calls made and left out) let the test see it.
- **The test with the fix** (`-CoopServer -NoStoryMode -LoadSave CoopPrePatchSave -Join -Tournament -Days 1 -Speed 8`): run 3,
  with the first version, played the tournament to its end without a crash (6 matches, 4 of them the player's, the key pressed
  3,653 times); it then sat in Coop's closing screen until the test's limit, so the test now leaves with Coop's Leave button
  once the final is over. Run 4, with the rule as released (the release adds only the mount's guard when its rider leaves
  without a body, and counters for the battle test): PASS on both games, 0 errors; 5 matches, 4 of them the player's (all won),
  the key pressed 646 times, and the RTS camera saw 39 fighters leave the arena without a body (the game reports them as
  Routed), 18 knocked out and 1 killed, and asked the engine about none of the 39. The script now also stops a crashed test
  game through its watchdog, which otherwise holds it until the run's time limit (DEV_GUIDE). A single-player field battle with
  the RTS check on the release build (`-Battles 1 -Days 1 -Speed 8`): PASS, 0 errors; the RTS check passed (free camera, an
  order from it, the character falls, command carries on) with 59 removals counted (34 killed, 20 knocked out, 5 routed). No
  outline was on any of them, so the engine call for a body's outline (upstream's, unchanged) wasn't exercised.
- **Unit tests:** 2,005 pass (none new: the fault is the engine's, which unit tests can't load). `check-patches` 106 classes
  (87 applied, 19 skipped, 0 failed) and the RTS camera's 59 applied; `check-coop` PASS (21 shared methods, none skippable).
- **Release:** both exes in `artifacts\setup`, version 1.10.2, mod build 3deccb9e. The Middle-earth setup's `--check` on this
  PC: Steam, Bannerlord v1.5.7, Coop v0.1.9, TAOM v2.0.42.3 (all 4,544 files) and TAOM.CoopCompat v2.0.42.3 OK. The tests' copy
  of the mod was removed (`tools\deploy.ps1 -Remove`) and the Calradia setup ran for real without starting the game (`--yes
  --no-launch`): it installed 1.10.2 (all 74 files as in the setup), so the game holds the release as players get it.
- **Cleaned up after the tests:** the closing save in TEMP; the graphics settings came back after each run (the user's values
  checked afterwards). The frozen games of runs 1 and 2 were ended through their watchdogs; no crash dump was written. Saves:
  no new save key; nothing about saves changed, so 1.10.1 saves load as before.
- **Not done / open:** from 1.10.1, the host's single-player hero in a joined player's party after TAOM's takeover (the user
  wants it looked at after their playtest). The enrolment block stays Coop's.

## Version 1.10.1: why a player's battle list is empty (2026-12-17, mod build 025aa6ab)

The user's report from their hosted Middle-earth game, joined as a lore character they took over at character creation (TAOM's
takeover), with the host's single-player hero in their party: in a battle against 11 looters "It kicked me out of the instance
and back to the world map and in the logs it says "Unable to start the battle because your party's troop reserve was not
received"". Asked whether to build a check first or playtest, the user answered "Build it first".

- **What the logs of that session showed:** Coop's server made the party's list for the battle with nobody on it, twice ("Built
  reserve ... -> 0 troops (roster was present)"); the player's game then found its own hero missing and left the battle. TAOM's
  line on the player's game said both heroes were healthy as the battle opened. Coop writes why it leaves a man out only at debug
  level, and its log level is fixed at information in its code, so nothing said why. Coop builds the list from the game's
  battle roster of the party, which the game fills when Coop readies the battle (`MapEventSide.MakeReadyForMission`, which first
  unlocks the side and builds every roster again) and which an auto-resolve set-up cuts to the men picked for it
  (`MakeReadyForSimulation`, which also locks the side).
- **Four test runs could not repeat it:** the player attacking an army; 11 looters attacking a joined player three times, once
  from that session's own autosave just before the battle (both heroes on the list) and once a fresh join from the same
  single-player save without a takeover (one hero). So the cause lived only in the running session; what it had that the tests
  didn't: the takeover on joining and a tournament won just before. Workaround: restart the hosted game from its latest save
  and join again.
- **Built (DECISIONS CO46):** `coop.battle_lists`, Coop's server only, log lines only (`BattleListsFeature.cs`, the rule in
  `Core/Coop/BattleLists.cs`). The next time, the host's `ScarcityAndSteel_server.log` has a WARN line saying why the list is
  empty, with the party's members, their health, whether Coop counts each as a player's hero, the game's lock for an
  auto-resolve and what changed the roster.
- **Unit tests:** 2,005 pass (four new, BattleListsTests). `check-patches` 106 classes (87 applied, 19 skipped, 0 failed) and
  the RTS camera's; `check-coop` PASS, with the new lookup of Coop's option for wounded players.
- **A hosted Middle-earth battle with the check** (`-Taom -CoopServer -Join -Defend -LoadSave saveauto3 -Days 1 -Battles 1
  -Speed 8`, on a copy of the user's autosave from just before their battle): the server's log has `[coop.battle_lists] Player
  in Created_56 (Defender) now: 2 of 2 would take the field` with both heroes' health, the same line when Coop readied the
  battle, and after the fight `1 of 2 ... main_hero wounded, not a player's (1/100, ...)`. Server PASS, 0 errors. The player's
  game failed the same two test steps as before the change on this save (two heroes against 11 leave no man to take the
  player's place in the RTS check, and no lord is free to start the siege step), so neither is the check's.
- **Release:** both exes in `artifacts\setup`, version 1.10.1, mod build 025aa6ab. The Middle-earth setup's `--check` on this
  PC: Steam, Bannerlord v1.5.7, Coop v0.1.9, TAOM and TAOM.CoopCompat v2.0.42.3 OK. The tests' copy of the mod was removed
  (`tools\deploy.ps1 -Remove`) and the Calradia setup ran for real without starting the game (`--yes --no-launch`): it
  installed 1.10.1 (all 74 files as in the setup), so the game holds the release as players get it.
- **Cleaned up after the tests:** the recruit lists and the story-page picture in the game's log folder, the closing save in
  TEMP; the graphics settings came back after each run, and the user's two settings files were not touched. Saves: no new
  save key; nothing about saves changed.
- **Not done / open:** the cause itself. Also seen in that session and not fixed: the host's single-player hero was in the
  joined player's party after the takeover (a fresh join without a takeover doesn't do that), so he was captured when the
  player lost, which woke the host's own party on the map until `coop.server_menu` put it back to rest. Next: repeat a join
  with TAOM's takeover in the test (TAOM's `FactionPickService`, by name at run time).

## Version 1.10.0: simpler recruiting in Middle-earth, forced recruits over a year (2026-12-17, mod build a0314748)

The user: "Changes to TAOM x S&S ONLY, keep S&S for Bannerlord the same as it used to be": tavern troops a little more often,
still below the game's own; a much simpler rule for who recruits where (the same realm, or a relation above 20; players too
as vassals, rulers or lords, not as mercenaries); players keep allowing and denying recruiters in their fiefs, nobody but
themselves by default; no government; a conquered fief's culture at once, without parties of good and evil mixed. For both
worlds: forced recruits should take a whole year to come back in full. Then: "concise case specific unit tests are
preferable, you can still do a simulated run of lets say the first 15 days". Asked about co-op: "Yes, patch Coop" (CO45).

- **Middle-earth only (DECISIONS ME18 to ME21):**
  - Tavern mercenaries: `recruit.mercenaries.rarity` 4 there (Calradia keeps 5; the game's own is 1).
  - Recruiting rights, one rule: the owner's clan always; never at war; whoever the owner allows by name; nobody else in a
    closed fief; otherwise a lord of the place's realm (a player's clan not while it serves as mercenaries) or anyone whose
    relation with the place's lord or the realm's ruler is above 20 (`recruit.rights.realm_relation`). No fee, premium,
    clan tier or partner policy there.
  - A player's fiefs are closed to other clans from the start (a 1.9.0 save loads so too, except fiefs opened one by one);
    Clan > Fiefs lets them open fiefs and allow realms, clans and lords by name (`recruit.allow`).
  - Government off (`gov.*` gives way); the government data of a 1.9.0 save has no effect any more.
  - Conquests: TAOM's culture conversion runs within the hour after the fighting ends (`recruit.conquest.at_once`), through
    all of TAOM's own checks; the recruits stay, as since 1.9.0 (ME6). Good and evil: TAOM keeps them apart itself
    (alignment, realm block, troop guard, desertion); its gaps are written down in docs/features/middle-earth.md, nothing
    added.
- **Both worlds (DECISIONS RE46, CO45):** a village forced to give recruits gives the game's number only after
  `recruit.forced.refill_days` (84, a year in the game) and sooner only that share, rounded down; the option is greyed out
  with the days to wait while it has none. Single-player in the game's consequence; co-op in Coop's server outcome
  (`ApplyForceVolunteersOutcome`, read, not copied).
- **Unit tests:** 2,001 pass; the new ones are short, one rule each (MiddleEarthRightsTests, RecruitAllowTableTests,
  ForcedRecruitsTests). `check-patches` 103 classes (71 applied, 32 skipped: Coop, TAOM or tests only; 0 failed) and the RTS
  camera's 59; `check-coop` PASS (84 classes applied with Coop, 19 shared methods, none skippable).
- **Middle-earth for 15 days at Extra Fast Forward** with Coop loaded (`-Taom -WithCoop -Recruit -Days 15 -Speed 8`): 5.2
  minutes; 8,563 men recruited by lords outside the owner's clan, none against the rule; nobody else recruited in the
  player's closed fiefs for 7.5 days; the allow, deny and relation checks right; forced recruits 25, then 2 ten days later,
  then 25 a year later. Two errors, both fixed: the conquest hook asked TAOM's service for the wait, which TAOM keeps on its
  settings object (so conquests waited for TAOM's own time); and the test took a lord whose army template passes over every
  troop there for a refused one.
- **Again for 3 days after the fixes:** PASS, 0 errors; a conquered town took its new culture 1.0 hour after the conquest
  with all 721 recruits.
- **Calradia for 3 days** with Coop loaded, the release build: PASS, 0 errors; every recruiting check as before (fiefs open
  by default, denied, one village only, caravans, refused requests); forced recruits 28, then 3 ten days later, then 28 a
  year later. The user's `settings.ini`, which the run rewrote with the two new keys, was put back as it was.
- **Release:** both exes in `artifacts\setup`, version 1.10.0, mod build a0314748. The Middle-earth setup's `--check` on
  this PC: Steam, Bannerlord v1.5.7, Coop v0.1.9, TAOM and TAOM.CoopCompat v2.0.42.3 OK. The tests' copy of the mod was
  removed (`tools\deploy.ps1 -Remove`) and the Calradia setup ran for real without starting the game (`--yes --no-launch`):
  it installed 1.10.0 (all 74 files as in the setup, its own marker), so the game holds the release as players get it.
- **Cleaned up after the tests:** the scratch files; no test files were left in the game's log folder or TEMP, and the
  graphics settings came back byte for byte after each run.
- **Saves:** two new save keys, `sns_forced_recruits_v1` (both worlds) and `sns_recruit_allowed_v1` (Middle-earth); saves of
  1.9.0 and older load (by the code; not tried in the game).
- **Settings files:** Calradia's `settings.ini` takes the two `recruit.forced.*` defaults until the mod next writes it. There
  was no Middle-earth settings file of the user's; the one the tests wrote went to the Recycle Bin.
- **Not done:** a hand test in the game; in a hosted game with two people: the forced recruits, the allow row and a
  conquest's conversion at the new time (PLAYTEST "New in 1.10.0").
- **Afterwards:** asked whether this mod should also keep parties without a kingdom, and a player's own kingdom, to one
  side, the user chose "Leave it to TAOM"; nothing changed in the mod (ME21).

## Version 1.9.0: Middle-earth, the second setup (2026-12-17, mod build e8ee691b)

The user: "create a second executable, this time it combines The Latest Version of Bannerlord, The Latest Version of the Coop
mod, Scarcity and Steel, and Tales of the Age of Men", with nearly every feature carried over, "most importantly the
recruits shortage", TAOM's version wherever the two contradict each other, and a README that lists what came along.

Bannerlord is installed on this PC again since 2026-12-16, with TAOM v2.0.42.3. The page for all of it is
docs/features/middle-earth.md; the decisions are ME1 to ME16, and CO39 to CO44 for what hosted games showed.

- **Done:** one mod for both worlds, two setups from the same sources; every setting decided (keep, fit or give way); recruits
  in castles, wars without end, AI strength, food, loyalty, escapes, skill tree beside careers, battles, 40 armies for 30
  peoples; the setup downloads TAOM from its makers' server. 1,965 unit tests pass.
- **Tested at Extra Fast Forward (the user: "test on extra fast forward"):** Middle-earth alone for 160 days (31 minutes, 0
  errors, the war stays balanced, as with TAOM alone); hosted games with the server and a player's game on this PC, from
  the start and from day 160, at fast-forward and at Extra Fast Forward, worlds compared every day.
- **Found and fixed in hosted games, Calradia too:** battles of a single-player save never ended for players (CO39); a
  player's fast-forward ran and stopped by turns (CO40); the server's map drew every party's name, half its time (CO41);
  TAOM's Extra Fast Forward button in co-op (CO42); a campaign hosted again could stand still behind a town's menu in the
  server (CO43); a game controller reached the server's window behind the others and changed the time for both (CO44).
- **Tests themselves:** their games ignore input while behind other windows and step back when they come to the front
  (the user may use the PC meanwhile); a player's game joins again when Coop drops the join; pop-ups are logged.
- **Battles between peoples (ME17):** the same winners with and without this mod; its armour keeps full strength.
- **Hosted, after CO44:** from a closed save, the server and the player's game passed every check (0 errors).
  `check-patches` 100 classes (0 failed), `check-coop` PASS.
- **Hosted from the start, 48 days at Extra Fast Forward:** 30 minutes, 20 to 30 s a day, 0 errors on the server; the world
  the same in both games at all 49 comparisons, clocks level, siege, break-in and recruits as on the server. TAOM's six story
  pages of those days reached the player, but only after the days: the test's party of one had been stopped by bandits early
  on and stood in that meeting. The test now has the AI leave the player's party alone in its days, as single-player runs
  always did (bandits attacking it every few seconds, each a battle for which Coop stops the time, stood the campaign still
  in a first try). The story-page feature now says in the log what holds a page that waits longer than a minute.
- **Hosted Calradia, 10 days from a fresh campaign:** both games passed every check (0 errors, the world the same at all
  11 comparisons, 3,907 recruits the same, three bought).
- **Release:** both exes in `artifacts\setup`, version 1.9.0, mod build e8ee691b in both. Scripted setup tests: Calradia 67
  of 67, Middle-earth 66 of 66. The real setups' `--check` on this PC: Steam, Bannerlord v1.5.7 (build 26566465), Coop
  v0.1.9, TAOM v2.0.42.3 (its makers' build 2026-12-15-232246, still the newest) and TAOM.CoopCompat v2.0.42.3 all OK.
  The Calradia setup then ran for real without starting the game (`--yes --no-launch`) and put the release in place of
  the tests' copy of the mod (all 74 files as in the setup); the Middle-earth setup's first run will still let the game
  keep its shader cache. Source Link is off now (ST21): the build id had followed every commit since the repository got
  its GitHub remote.
- **Cleaned up after the tests:** their saves in TEMP, the recruit lists in the game's log folder, TAOM's launcher with
  its folder in AppData, the scratch downloads and copies. A Middle-earth settings file the tests had written before
  ME16 (three values from Calradia) went to the Recycle Bin, so Middle-earth starts with its own defaults.
- **Saves:** 1.9.0 adds no save data and writes Calradia's war ledger as before, so saves of 1.8.0 and 1.7.x load (by the
  code; not tried in the game).
- **Not done:** a hand test of the setups and of a hosted game by mouse (the PC was in use the whole time); two people
  together in Middle-earth.

## The source is on GitHub; work moves to a new PC (2026-12-15, mod and setup unchanged: 1.8.0.1, build ea2fe0aa)

The user: "Can you upload this whole project to: https://github.com/TelemanusPax/Bannerlord_Scarcity_coop ... So that I can
continue working on this on another Opus Instance on my new computer", and then "you have full permission to manage that
repo, git add, commit, and push".

- **Uploaded:** branch `main` with its whole history (DECISIONS P12). The repository is public, so the commits carry the
  GitHub account's no-reply identity instead of the user's own name and address. That changed every commit's id; the ids in
  these documents are the new ones. The old PC keeps the former history as `refs/original/refs/heads/main`: never push it.
- **Bannerlord was uninstalled from the old PC** on 2026-12-15. Nothing that needs the game works there any more: the
  build of the mod and of the setup, `check-patches`, `check-coop` and the game tests.
- **Checked on a fresh copy there, without the game:** all nine projects find the same files as in the old folder, none is
  missing, and 1,780 unit tests pass. **Not seen:** a full build from a fresh copy. That is the new PC's first step.
- **The setup packs a campaign without the game** too, but only with `--pack <save>`: answer M comes after the checks, which
  now stop at the missing game. Tried with an invented save; README, "Moving the host to another PC", says so now.

Next, on the new PC: docs/DEV_GUIDE.md, section 0, then build, test, `check-patches` and `check-coop`. The campaign is still
on the old PC and has to be packed there. Then the list under 1.8.0 below.

## Setup 1.8.0.1: the setup clears up after itself (2026-12-15, mod still 1.8.0, build ea2fe0aa)

The user, after 1.8.0, asked to delete eight crash reports of test games, and for the setup to delete leftover files and
outdated things from previous runs and versions, so that it doesn't clutter their PCs. Asked what else it may clean, they
chose Coop's leftovers and old setups.

- **The setup cleans up** at the end of every run in which all checks pass (DECISIONS ST19). It deletes its copies of
  replaced versions, its Coop downloads, what interrupted and older setups left, and Coop's start-up log
  `BootPatches.log` over 1 MB, which Coop never empties. Into the Recycle Bin go Coop's crash reports older than 14 days
  and older setups beside the running one. Saves, settings and the saves a moved campaign replaced are never touched.
- **No copy of the replaced version is kept any more.** It is made before a replace and deleted once the new files are
  checked. The way back is the older setup: `artifacts\older\ScarcityAndSteel-Setup-1.7.6.exe`.
- **Only the setup changed** (ST20): it is 1.8.0.1, and all 74 mod files in it are byte for byte those of 1.8.0. PCs that
  have 1.8.0 can go on playing together; a PC is cleaned when it runs the new setup.
- **Found on the way:** every failed try to install left a copy of about 30 MB. Now there is one at most, until a run
  succeeds.
- **On this PC:** the eight reports are in the Recycle Bin, the one of 2026-12-11 stays. The first real run of the new setup
  removed 13 MB: the copy of 1.7.2 and `BootPatches.log`. The tests' own files are gone too: 24 screenshots (71 MB), and
  what earlier test runs of the setup had left.
- **Test tools** (P11): `autotest.ps1` deletes the last run's screenshots and crash reports and keeps crash reports out of
  the player's Documents; `test-setup.ps1` deletes its fake game.
- **Checks:** 1,780 unit tests pass. `test-setup.ps1`: 66 checks pass, with a real v0.1.8 folder to replace. The real 1.7.6
  and 1.8.0 setups were let loose in the fake game, then the new one ran beside them: three copies (134 MB) deleted, both
  older setups in the Recycle Bin. Defender finds nothing in the exe. `--check` and a real run pass on this PC.
- **Not seen:** a download from GitHub followed by the clean-up (a zip put into the download folder was used and deleted), and
  `autotest.ps1` with its new crash-report folder in a game run (only checked that a program it starts gets the variable).

Next: the list under 1.8.0 below still stands; the exe to hand out is now 1.8.0.1.

## Version 1.8.0: Coop v0.1.9, and two co-op rules that never worked (2026-12-15, mod build ea2fe0aa)

The user: "Check the mod on Coop 0.1.9, then switch the setup" (the card proposed with 1.7.6). Coop v0.1.9 came out on
2026-12-09 with changes to battle traffic, the main cause of the battle lag (LAG.md). Setup now installs it; both PCs
have to switch with the same exe, because Coop refuses a join between versions.

- **Is the release safe** (DECISIONS CO37): the zip has the size and SHA-256 that GitHub publishes, all 56 signed files
  are valid and have v0.1.8's signer, Defender finds nothing, and the 48 libraries that aren't Coop's own have the same
  content as before. Its source was read, never run.
- **What v0.1.9 broke in the mod:** Coop's list of connected players has another type. 1.7.6 reads it as empty and would
  close the server while the friend still plays. Fixed for both versions (`ServerCloseFeature`), and `check-coop.ps1`
  now runs the mod's code on Coop's real lists instead of only finding their names.
- **What had never worked, found on the way:** besiegers were still held while a player waited inside a besieged town
  (CO32, since 1.6.0), and Coop's tournament menu named one prize instead of three (TW14, since 1.5.0). Both compared
  Coop's ids with the game's. Both are repaired and seen working in a session.
- **The pickup guard** (CO34) now also covers hideouts and the lord's hall, which co-op sieges reach since v0.1.9. Not
  seen there yet.
- **A co-op player that plays by itself** (CO38): `autotest.ps1 -Join` hosts a copy of a save and joins it with a second
  copy of the game. It compares both games, uses the mod's messages, walks, fights a co-op battle, breaks into a
  besieged town, signs up for a tournament, quits, and the server must save and close.
- **Runs on v0.1.9, on copies of the user's campaign** (made with 1.7.5 and v0.1.8), all RESULT PASS with 0 errors:
  - 4 days on a server with the recruiting, capture and victory checks: the same results as on v0.1.8.
  - `-Join`, 2 days and a battle of 788 against 256 (1,006 soldiers built), at last with the released build: every check
    passed; the same settings, clock, men, place and number of parties in both games at five points; the war ledger
    after 0.8 s; the server saved and closed 33 s after the player left.
  - `-Chase`: 36 of 56 lords caught as Coop does it, none with the mod (v0.1.8: 35 and none).
  - `-CloseServer` on a save that a v0.1.9 server had written: the same parties, men and garrisons after loading; it
    closed 32 s after the last one left.
  - `-UiShots -Leaks` with Coop loaded: every window of the mod opens and draws, the settings window lies above Coop's
    news card in the main menu, and nothing of the mod holds on to a campaign that was left.
- **Going back:** a campaign saved by 1.8.0 on v0.1.9 loads in 1.7.6 on v0.1.8 with the same parties, men and garrisons
  and ran two days there without an error; the `-Join` run passes on v0.1.8 too, with a save that a v0.1.9 server had
  written. Not tried: going back while one of the four quests that only v0.1.9 runs is open. Both PCs then need the
  1.7.6 setup: `artifacts\older\ScarcityAndSteel-Setup-1.7.6.exe`, built again from e86563e (mod build 3c5ee306: the
  source of 74f50ea4, but setup tells the two apart, so both players take this file). In test folders it replaced 1.8.0
  and v0.1.9 cleanly, and the 1.8.0 setup replaced it again.
- **Learned about Coop:** after joining, a player's first click on the map can do nothing. The server's copy of the
  party has its steering switched off (from a siege or an escape long ago), and the first order only switches it on
  again. The second click works. Not the mod's doing, and the same on v0.1.8.
- **Setup:** the pinned release and its 91 files; a hint for hosts about the safe-mode window. `test-setup.ps1` (48
  checks) also replaces a real v0.1.8 folder now (`-OldCoop`).
- **Checks on the final build:** 1,750 unit tests pass; check-patches and check-coop PASS (81 patch classes, 17 methods
  shared with Coop); Defender finds nothing in the exe; setup `--check` passes on this PC.
- Saves: nothing new from the mod in them. Saves of 1.7.5 and later load.

Next:

- Both players run the new setup, then PLAYTEST.md, "New in 1.8.0". Above all one battle of 800-1000 soldiers with both
  PCs' `[perf]` lines: whether v0.1.9 lags less is **not known**, one player can't test it.
- Not seen with two people: waiting inside a besieged town together, the fight in the lord's hall, a player who drops
  out of a tournament, hideouts, and what 1.7.6 left open (the recruiting buttons of both players, a campaign moved to
  another PC).
- From 1.7.4, still open: the second PC's processor model, and how the lag looked to each player.

## Version 1.7.6: lords run, fiefs closed to other recruiters, a host PC from scratch (2026-12-15, mod build 74f50ea4)

The user, after 1.7.5: "Yes fix it" (the missing victory XP), "can you fix the NPC Ai in the main map. I am running to them
with a large army and they arejust staying still and letting me catch them", "Add a menu in Clan>Fiefs section where I can
allow/deny lords to recruit from my villages and towns", and then: "I will be transferring hosting to another computer, It
has the Latest version of Bannerlord installed on it but nothing else ... Just make sure the executable is safe, the stuff
that its downloads is safe and no memory leaks, no lingering background processes when Bannerlord is closed."

- **Lords keep running** (DECISIONS CO35, CA19; `coop.map_reactions.*`, `ai.fleeing.enabled`). Causes, found by logging every
  decision of lords chased in a copy of the user's campaign: Coop's server lets each party decide only every two hours and
  more of campaign time on fast-forward; the game itself puts the road to the party's own errand in place of the road it is
  fleeing on, so lords turned round on the way to a castle and walked into the army; and it forgets an army at the very
  distance at which it notices it. The last two are there in single-player too.
  Measured with `autotest.ps1 -Chase` on Coop servers with a copy of the user's save: 1,124 men sent at 56 lords caught
  35 as the game and Coop do it and none with the mod (more frequent decisions alone: 6 of 24 caught, where Coop had
  16). Lords stood still 0 to 1.7% of the time with the army near, before 4 to 33%. Single-player, fresh campaign: 12 of
  36 caught by the game's own rules, none of 36 with the mod.
- **Allow or deny lords in your fiefs** (RE45, `recruit.lord_access.enabled`): Clan screen, Fiefs page. Allow and Deny
  for all fiefs at once and for each town and village, in a panel below the governor. Denied, lords of other clans (the
  player's own realm too) and other clans' caravans recruit nobody there; the other player needs the owner's grant.
  Tested on a Coop server through the game's own methods (`-Recruit`): a lord of the same realm got 71 and 118 men while
  allowed and none while denied, one of another realm 65 and 62 and none, and single places work on their own. Left
  alone, lords recruited 11 men there in 2 days allowed and none in 2 days denied.
- **Victory XP in co-op battles you fight yourselves** (SK42). Coop's server records such losses for each party and
  leaves the side's total, which the award read, at 0; the award now adds up the parties' losses. `-Victory`: 12,305 XP
  for each hero for 30.76 strength, the same rate as in battles the game resolves itself.
- **The Coop server closes itself** after the host has quit and everybody has left, after saving through Coop (CO36,
  `coop.server_close.*`). `-CloseServer`: it stayed while a player (simulated) was connected, called the countdown off
  when one came back, then saved and quit 32 s after the last one left; that save loaded with the same parties and
  garrisons and both players.
- **Memory** (PF5): every static list and cache of the mod is emptied when a campaign ends. `-Leaks`: after leaving a
  campaign for the menu nothing of the mod leads to it any more (1,540 static fields followed), and .NET memory is back
  at 76 MB (67 MB before the campaign, 212 MB in it). A test server stayed level for 29 in-game days: 5.9 to 6.1 GB,
  handles and threads constant.
- **Setup** (ST15-ST18): no administrator step any more; checks for a PC that only has Bannerlord (Steam sign-in,
  official modules, a writable game folder, the C++ runtime files, Smart App Control); moving a campaign to another PC
  (answer M); its window closes after the game; only the newest three backups are kept. It notes when a PC has less than
  16 GB of memory, since whoever hosts runs two Bannerlords. `test-setup.ps1`: 47 checks pass. Also walked through with
  key presses in test folders: packing on the old PC, and the complete first run on a PC with nothing but Bannerlord and
  the package beside setup. The download code was tried against a small server on this PC (redirect, a changed byte, a
  missing file, a cut connection) and without a connection; from GitHub only the headers were read (the pinned size).
- **Safety of the exe and its download:** the pinned size and SHA-256 of Coop v0.1.8 are the ones GitHub publishes for
  that release. Microsoft Defender finds nothing in the final exe, the mod, the installed Coop and its zip (2026-12-15).
  The exe is still unsigned (Windows warns; Smart App Control would block it).
- **Checks on the final build:** 1,750 unit tests pass; check-patches and check-coop PASS (81 patch classes, 16 methods
  shared with Coop, the new one is `Campaign.PartiesThink`); setup `--check` passes on this PC. New for tests:
  `autotest.ps1 -Chase`, `-Recruit`, `-Victory`, `-CloseServer`, `-Leaks`, the Fiefs page in `-UiShots`, and
  `tools/dev/stacks.ps1` for a hung game (docs/DEV_GUIDE.md).
- Saves: one new text key, `sns_fief_recruiting_v1`. 1.7.5 saves load: the runs above began from one. A campaign saved by
  1.7.6 and then loaded without the mod is untested, as before.

Next:

- The user plays on with 1.7.6 (both players need it) and moves the host to the new PC: PLAYTEST.md, "New in 1.7.6". Not
  seen yet with two real players: the recruiting buttons from a co-op client, the server closing after a real session, and
  the campaign moved to another PC and Steam account.
- (Done with 1.8.0.) Coop v0.1.9 is out (2026-12-09). Setup stays on v0.1.8, which the mod is checked against; moving is
  a task of its own (check-coop, every hook found by name, a test session). Its change list has battle traffic in it,
  the main cause of the battle lag (LAG.md): movement snapshots packed (#4827), no more scans of remote action states
  every frame (#4825), relayed battle traffic on a channel of its own (#5117). Whether it helps at 800-1000 soldiers is
  not known.
- From 1.7.4, still open: the second PC's `[perf]` lines and processor model, and how the lag looked to each player.

## Version 1.7.5: mercenary players keep the castles they take (2026-12-14, mod build b4e0f890)

The user: "Make so that when mercenaries (The player) take castles by themselves, they take it for themselves and not the
empire they are with", and: hand over the castle they had just taken (`castle_V3`), which the game had given to the
kingdom they serve. "No need to test, just make sure its transfered."

- **The rule** (DECISIONS SG10, `siege.mercenary_capture.enabled`, on): when only players' parties took part in a siege, the
  clan that led it owns the castle or town at once, with no vote. If a lord of the kingdom helped, the game's rule stands.
  Code: `Core/Siege/MercenaryCapture.cs`, `Features/Siege/MercenaryCaptureFeature.cs` (four new patches).
- **The user's castle: handed over in their own campaign** on 2026-12-14 at 23:10, when they hosted it with 1.7.5 (their
  server's log has the "went from ... to ..., who took it" line). Their newest save (the autosave of 22:36, made with
  1.7.4) still had the vote open, so the one-time step for earlier captures did it on loading. Their saves were not
  edited. If the vote has been decided in a save that is loaded, the step changes nothing.
- **Checked** on a copy of that save, hosted on a Coop server for 2 in-game days (`autotest.ps1 -Days 2 -CoopServer
  -NoStoryMode -LoadSave saveauto1 -Capture`): the castle went to the captor seconds after loading and was still theirs at
  the end, with no vote open. A castle that a mercenary player's party took alone was theirs; one taken with a lord's
  party in the camp went to the kingdom and its vote, as in the game. RESULT PASS, 0 errors. The first run had failed to
  hand over the castle: the game doesn't ask a behaviour for data the save has none of, so the step was never due; it
  is now set off by the load itself.
- 1,624 unit tests pass; check-patches and check-coop pass (15 methods shared with Coop, unchanged). Setup `--check` passes.
- New for tests: `autotest.ps1 -Capture` (`/sns_autotest_capture`), and every run logs the castles players own or took last.
- **LAG.md and the Coop report corrected.** Some statements in the 1.7.4 versions went further than the measurements:
  the share of slow frames, what Coop costs without a session, the effect of the view, troops moving in steps (the
  users only reported lag), and the receive queue's peak (1.4 s with soldiers on the field; the 1.8 s was during loading).
  LAG.md now has the session played on 1.7.4 (2026-12-14): 35-37 fps on the host's PC with the other PC as battle host.

Next:

- The user plays on with 1.7.5 (both players need it): PLAYTEST.md, "New in 1.7.5". Not seen yet: the castle on both
  players' screens, and a siege won by two real players under the rule.
- From 1.7.4, still open: the second PC's `[perf]` lines and processor model, and how the lag looked to each player.
- **Found, fixed in 1.7.6 (SK42):** no victory XP (`skills.awards.*`) for battles the players fight in person in
  co-op. The award is the enemy's `MapEventSide.CasualtyStrength`, which only `MapEventSide.OnTroopKilled/Wounded/Routed`
  raise; Coop's server counts the casualties of a fought battle with `MapEventParty.OnTroopKilled/Wounded`, so it stays 0
  and nothing is given or logged. The server log of 2026-12-14 has the award for 18 other fights and none for the field
  battle and the siege that both players fought in person. Read from the code and that log, not tested. Possible fix: when the number is 0, add up the troop power of the defeated parties' dead and
  wounded (`MapEventParty.DiedInBattle`, `WoundedInBattle`).

## Version 1.7.4: battle lag measured and the mod's part fixed; RTS Camera built in (2026-12-14, mod build 92f6d05c)

The user's brief "Scarcity and Steel - Lag and RTS Camera Prompt.pdf": find the cause of co-op battle lag and make
800-1000 soldier battles smooth ("I would prefer 800-1000 size battles"); build RTS Camera and its Command System into
the mod, above all commanding on after the player's character goes down, in co-op too.

Done:

- **Measured first** (DECISIONS PF1): the `[perf]` line per battle, the optional profile, `autotest.ps1 -Perf
  -BattleSizes ... [-Vanilla] [-WithCoop] [-Profile] [-NoRts]`. The user's 1.7.3 co-op logs (kept privately, not in the
  repo) point to Coop's movement replication at 1,000+ agents as the main cause (LAG.md). The bug report for the Coop team
  is ready: docs/coop-battle-lag-report.md (not sent; the user decides).
- **The mod's cost cut** (PF2-PF4): 2.19 ms a frame at 1000 soldiers before; 0.82 ms after in the clean profile (0.67
  at 800), not counting the RTS code (veteran cohesion, cavalry threat checks, horse crash, spears first, per-frame
  allocations, repeated errors).
- **RTS Camera v5.5.5 and Command System** (MIT, Li Zhenhuan; DECISIONS RT1-RT7): imported unmodified (commit 7c5ba1f),
  then built as four `ScarcityAndSteel.Rts*.dll` loaded by two submodules of our module; options in two personal
  settings areas (`rts.camera.*`, `rts.command.*`); keep commanding after the fall; co-op limits (time controls off,
  campaign changes single-player only, puppets never taken, camera in battles only, the two prefixes that overlap Coop
  left out with Coop loaded). Licence notice in THIRD-PARTY-NOTICES.txt and the README credits. Part of the RTS source
  is adapted from TaleWorlds' code, kept as upstream ships it (not covered by MIT).
- Checks: 1,617 unit tests pass; check-patches 71/71 mod classes and 59 RTS (2 TOR skipped); check-coop PASS (15
  methods shared with Coop, none skippable by a prefix of ours). The RTS autotest passes in single-player and with
  Coop loaded (an order from the free camera, then the character falls and every formation stays the player's).
- Saves: 1.7.4 adds no save data (the RTS campaign behaviours store nothing), so 1.7.3 saves load.

- **Measurements** (2026-12-14, nothing else running; outputs in the session scratchpad, numbers copied into LAG.md):
  the clean matrix at 800 and 1000 (game alone, mod, mod without RTS, profile, Coop loaded with and without the mod)
  and one run at the user's own graphics (approved by the user). The user answered that both players saw the lag.
- **The `[perf]` line records the view** (soldiers within 30 m of the camera, the share of time in the RTS free camera),
  and the profile now times the built-in RTS code too (areas RtsCamera, RtsCommand, RtsLibrary, RtsAgent).
- **A harness flaw found and fixed:** with the RTS on, the player's character joined its cavalry after deployment (the
  RTS's "formation at deployment" rule; cavalry 97 instead of 96), and the RTS runs measured 25-60% faster, most likely
  because the test camera follows the character (not tested on its own). Measured runs now keep the character with the
  general (RtsBridge, `/sns_autotest_perf` only).
- Version set to 1.7.4 in Directory.Build.props and SubModule.xml (not yet released).

- **Released as 1.7.4, mod build 92f6d05c** (setup `--check` passes): LAG.md has the table (single-player with the
  mod level with the game alone, RTS on or off; the mod's own work 0.82 ms a frame at 1000 soldiers, 0.67 at 800) and
  the corrected cause (the old "35 fps at 1000" came from disturbed runs); the Coop report is corrected the same way.
  check-patches and check-coop pass, 1,617 tests pass, gen-docs: 497 settings in 21 areas.
- **Saves:** loading a 1.7.3 save was not tried in the game: the user asked to playtest right away. 1.7.4 adds no save
  data (the RTS campaign behaviours store nothing), so 1.7.3 saves should load; the user's playtest is the check.

Next:

- The user's playtest (PLAYTEST.md, "New in 1.7.4"), with both players' `[perf]` lines from a co-op battle at
  800-1000, the second PC's specs (CPU above all) and how the lag looked (whole-screen stutter or troops jumping).
- Not yet measured: the RTS code's own time (one `-Profile` run; the run was stopped for the playtest), a run at the
  user's graphics with the character placed as in the other runs, and whether the RTS free camera raises the host's
  frame rate in co-op. To load a copy of a 1.7.3 save: `tools\autotest.ps1 -Days 1 -WithCoop -LoadSave saveauto1`
  and `-CoopServer -NoStoryMode -LoadSave saveauto1`.
- Option for the user (LAG.md, option 3): lower the Coop server process's priority during battles, by hand or built
  into the mod.

## Version 1.7.3: new defaults for siege defenders and workshops (2026-12-13)

The user: "Change the Global Default of Siege Defender HP to 1.25 from 2 and Siege Deffender Damage from 1.10 from 2,
and workshop revenue from 15x to 10x, and the new setup executable. please do this quickly tests are not necessary. I
will be testing in game".

- Defaults: `siege.defender.health_mult` 2 -> 1.25 and `siege.defender.damage_mult` 2 -> 1.1 (DECISIONS SG9),
  `economy.workshop.mult` 15 -> 10 (RE44). The unit tests that pin defaults are updated (1592 pass). Docs: README,
  siege.md, recruitment-economy.md, the workshop text, PLAYTEST "New in 1.7.3", a COMPATIBILITY row, SETTINGS.md and
  the README settings block (gen-docs).
- The user's own `settings.ini` lists every value, so new defaults alone would not change their game: its three
  lines are set to 1.25, 1.1 and 10 (were 1.26, 1.06 and 15; nothing else changed). The friend's file is untouched;
  it matters only when the friend hosts.
- Not run in the game, as the user asked; they test it in play.
- The setup exe is rebuilt: version 1.7.3, mod build 680b019e. It replaces the 1.7.2 exe (d9b66715); both players
  need the new one. On this PC the game folder still holds the 1.7.2 test deploy until the setup runs.

Next:

- The user hosts and checks a siege assault (the start message should say 1.25x health and 1.1x damage) and the
  workshop bonus line (about 9x a workshop's vanilla payout). The first load of a save made with older settings logs
  the changed values in the server log ("Settings: N value(s) in this save's copy differed ...").

## Version 1.7.2: the main-menu settings apply to every campaign; Ctrl+F10 in more places (2026-12-13)

The user: "pressing escape or ctrl f10 doesnt open the settings when launched in singlepolayer. Make it where you can
change the settings globally in the main menu".

Found:

- Both of the user's sessions that day (18:24-18:51 and 18:57-19:01) were co-op: they hosted (Coop's server loaded
  `saveauto2`, the latest co-op autosave) and their own game joined as a client, started with `/singleplayer` from
  the launcher. No single-player campaign ran. A client's settings window is read-only, and the campaign used its own
  copy of the settings (fingerprint 3e1a713867), while the user had changed the main-menu settings between the two
  sessions (48a2618bc8, then 0096749e20): 9 values differed, so their changes never reached the campaign.
- Why Esc and Ctrl+F10 opened nothing in their client is not in the logs: no error, and the mod logged neither
  windows nor its Esc entry. Coop's `EscapeMenuCoopOptionsPatch` inserts "Coop Options", "Report Coop Bug" and an
  unstuck item without removing any, `EscapeMenuPanelHeightPatch` grows the panel to fit, and Coop's chat overlay (a
  global layer) takes the keyboard only while typing. Their `settings.ini` had the screen and Ctrl+F10 on.
- Coop sends a joining player the server's live campaign (`CoopInMemSaveDriver`, `LoadTransferredSave`), so the
  settings the server runs with reach every player.

Done:

- Global settings (DECISIONS S14; S3 and CO4 annotated): `SettingsService.ApplyFromSave` on the machine that runs the
  campaign (single-player or the Coop server) replaces the save's copy with this machine's settings and logs every
  value that changed; a client keeps the host's copy. `Core/Settings/GlobalSettings.cs` (5 unit tests). The settings
  window, `sns.set` and `sns.reset` write `settings.ini` in a campaign too, and a running campaign takes the change
  at once; "Save as defaults" removed (`SnsSettings.xml`). New texts in the window, the client's read-only note, the
  console, the session message and the `settings.ini` header.
- Ctrl+F10 opens the settings in the main menu and on any campaign screen but battles (also closing the map's Esc
  menu first). Logged now: a press that does nothing and why ("[settings-ui] the settings hotkey did nothing: ..."),
  each settings window opened, and the campaign's first Esc menu (with or without the entry).
- Version 1.7.2. Docs: README (co-op, features intro, settings), COMPATIBILITY (settings section, hosting step 2,
  testing row), PLAYTEST "New in 1.7.2", skills-ui.md, SETTINGS.md and the README settings block (gen-docs).
- Checks: 1592 unit tests pass (5 new). check-patches 70 of 70 with Coop; check-coop PASS (15 shared). Autotests,
  1 in-game day each: a copy of `saveauto2` (day 297, made with 1.7.1) loaded in single-player (`-WithCoop
  -UiShots`) and hosted on a Coop server (`-CoopServer`): both replaced the save's copy with the main-menu settings
  (fingerprint 0096749e20) and logged the 9 values that differed (recruit.slow_refill.min_days 94 -> 84, max_days
  131 -> 126, recruit.rights.free_relation 30 -> 10, captivity.ransom.mult 6.5 -> 5, captivity.escape.dungeon_mult
  15 -> 10, economy.wages.mult 0.25 -> 0.2, armour.horse true -> false, siege.defender.health_mult 2 -> 1.26,
  siege.defender.damage_mult 2 -> 1.06); the settings window shows the new texts and no "Save as defaults". A fresh
  campaign on the final build. RESULT PASS, 0 errors, all three; graphics put back; save folder unchanged.
- The setup exe (`artifacts\setup\ScarcityAndSteel-Setup.exe`) is rebuilt: version 1.7.2, mod build d9b66715
  (`--check` clean: Coop's 88 files and the mod's 27 match). It replaces the 1.7.1 exe (mod build a8a39bbd); both
  players need the new one.

Next:

- The user changes settings in the main menu and hosts `saveauto2` again. Their own game joins as a client: its join
  message should show fingerprint 0096749e20 (or whatever they set) and no "differ" note; the server log lists what
  the load changed. In the co-op game itself the settings stay read-only (the host's): changing them means the main
  menu and hosting again.
- If Esc or Ctrl+F10 still opens nothing in the co-op client, read the "[settings-ui]" lines in
  `ScarcityAndSteel_client.log`: the first Esc menu says whether the entry was added, a key press that did nothing
  says why, and "settings window opened on ..." means it opened (so something closed or hid it). In the 2026-12-13
  report the player's second session joined into a town menu ("[GAME MENU] town" in the game's own log) and went
  back to the main menu 35 s later; nothing more is known.
- Ctrl+F10 has never been tested with a real key press (the automated runs open the windows in code).


## Version 1.7.1: the friend's crash report read, AI pickups off in co-op battles, crash report 1.0.1 (2026-12-13)

The friend's crash report from the co-op siege defence (mod 1.6.0) arrived, unzipped in the user's Downloads
(`ScarcityAndSteel-CrashReport-2026-12-13_17-43`).

Found:

- The crash: `TaleWorlds.Native.dll` (the same build as the user's), 0xc0000005 at offset 0x4c4730, reading address
  -1, at 14:49:42 after 635 s of play. Not CA18's 0x4fd478. The DLL's unwind table puts the offset 0xa0 into a
  function at RVA 0x4c4690-0x4c47d5 whose only reference is a vtable at .rdata 0xb19d78; the type information before
  it names the filter class of `IMono_Scene::select_entities_in_box_with_script_component`. The function walks the
  script components of each object in the box (list begin and end at +0x218 and +0x220); the begin pointer was -1, an
  object already freed but still listed in the scene. The managed side is
  `Scene.SelectEntitiesInBoxWithScriptComponent<SpawnedItemEntity>`, called in the game only by
  `HumanAIComponent.SelectPickableItem`: an AI soldier's search for an item on the ground to pick up.
- Coop (Missions.dll) removes items on the ground itself (`WeaponDropWorldItemSpawner.TryRemove`, the replay of
  missile outcomes) and takes back pickups it cannot match (`WeaponPickupHandler.RejectWeaponPickup`); the friend's
  Coop log has 43 "Rejected weapon pickup without canonical identity" lines from 14:47:29 until the crash. The mod
  creates and removes no item on the ground. Which removal left the item listed is not known.
- The frozen attackers: the friend's Coop log says their game was the battle's host (the user's game its successor)
  and spawned the attackers (a 766-record spawn transfer, about 850 of the 1,000 soldiers run there). After the crash
  their copies on the user's game stood still; the user's game took the battle over (CO33 found its reserves sent to
  the corner) but not those soldiers.
- Crash report 1.0.0 left the friend's Windows account name on the header line of each game log ("Computer: ...
  User: ...": the game writes the account's display name there, not the user name) and the machine id in
  crash_tags.txt. The only other user folder in the zip is the mod's own build path from the user's PC, in a stack
  trace.
- The friend's PC: nothing unusual (16 GB, a laptop RTX 3060, the same game build and modules). The 1.1 GB dump left
  on it is not needed.

Done:

- The pickup guard (CO34, `coop.pickup_guard.enabled`, on): in co-op field battles, sieges and sally-outs every
  machine gives each human soldier's AI the game's own `HumanAIComponent.ForceDisablePickUpForAgent()` when built and,
  every 2 s, when his AI was made anew. No patch. `CoopPickupGuardFeature.cs`; the log has a start and an end line
  with the counts. The autotest forces it on (odd field battles and sieges) and checks it; even field battles are the
  unguarded comparison.
- Crash report 1.0.1 (ST14): the header names and the machine id become `<pc-name>`, `<user>` and `<machine-id>`;
  4 new tests. Run over the friend's 61 text files: 28 header names replaced, the machine id replaced, no copy of the
  name left.
- Version 1.7.1 (`Directory.Build.props`, `SubModule.xml`). Docs: DECISIONS CO34 and ST14, coop.md, README,
  COMPATIBILITY, PLAYTEST "New in 1.7.1", DEV_GUIDE, SETTINGS.md (gen-docs).
- Checks: 1587 unit tests pass. check-patches 70 of 70 with Coop; check-coop PASS (15 shared). Autotest on a fresh
  campaign (4 field battles, 1 siege assault, 1 day): RESULT PASS, 0 errors; guarded battles 598, 598 and 937 soldiers
  switched off with 0 pickups after; unguarded comparisons 240 and 310 AI pickups; the siege's defenders still used
  the piles. Graphics put back; save folder unchanged.
- The setup exe (`artifacts\setup\ScarcityAndSteel-Setup.exe`) is rebuilt from main: version 1.7.1, mod build
  a8a39bbd (`--check` clean: Coop's 88 files and the mod's 27 match). It replaces the 1.7.0 exe (mod build 2a700a3c);
  both players need the new one. `artifacts\crash-report\ScarcityAndSteel-CrashReport.exe` is 1.0.1.

Next:

- Both players install the 1.7.1 setup and defend a siege again (PLAYTEST "New in 1.7.1"). If a co-op battle still
  crashes in `TaleWorlds.Native.dll`, both run crash report 1.0.1; an offset other than 0x4c4730 is a different crash.
- If one game leaves a co-op battle for another reason (a lost connection), the soldiers it ran may still stand still
  on the other game: that is Coop's hand-over (CO33), not changed here.

## Crash report exe for players (2026-12-13)

The user asked for an exe to send the friend that collects the crash report, for the friend to send back to them.

Done:

- `ScarcityAndSteel-CrashReport.exe` (`src/ScarcityAndSteel.CrashReport`, DECISIONS ST14), built to
  `artifacts\crash-report` by the solution build (68 KB, .NET Framework 4.7.2, version 1.0.0). Double-clicked, it
  collects Bannerlord's, the mod's and Coop's logs, Coop's and Bannerlord's crash folders, Windows' error reports and
  event log entries for the game, the setup's log and the launcher's module list into
  `ScarcityAndSteel-CrashReport-<date>_<time>.zip` on the Desktop, with Steam ids, addresses, the user name and the PC
  name replaced, then opens the folder. Options: `--out`, `--days`, `--no-open`, `--no-wait`. No mod version: the mod
  build is unchanged (2a700a3c).
- Coop's logs are in the game's `bin\Win64_Shipping_Client` folder (the README had it right; the 1.7.0 message to the
  user wrongly said ProgramData) and start over at each game start, so the friend should run the exe before playing
  again.
- Checks: 1583 unit tests pass (42 new, `CrashReport/CrashReportCoreTests`). A run on the user's PC: 3 s, a 720 KB zip
  of 37 files; a script found no number in the SteamID64 range, no address with a port, no user folder and no PC name
  in it, and the 16 `Version=a.b.c.d` strings kept.
- That run also listed, from Windows' records on the user's PC, three Bannerlord crashes: 2026-12-12 17:38 and 17:49
  and 2026-12-13 14:02, each an access violation (c0000005) in TaleWorlds.Native.dll at offset 0x4fd478. All three were
  this project's own autotest runs (the session's transcript has runs starting minutes before each), the engine's map
  path query crash that CA18 traced and guarded against in 1.6.0; none was the user's game.

Next:

- Done: the friend's zip was read in the 1.7.1 entry above.

## Version 1.7.0: sieges left to the game's AI, defenders' ammunition by wall level, gentler hand stones, the co-op reserve repair (2026-12-13)

The user reported from a co-op siege defence on 1.6.0: a few minutes in, the friend's game crashed ("we ran into an
error, would you like to fix this now?") seconds after leaving a mangonel they had fired about 8 times (after throwing
fire pots and dropping one); afterwards, on the host, the attackers froze, "standing halfway up ladders". They asked
that the tier-based formation change not alter the AI in sieges, for the defenders' ammunition at 4x-8x by the town's
upgrade (arrows, fire pots, stones), for hand-thrown stones that hurt 1-2 men (catapult stones and fire pots as in the
game), and for test runs on minimum graphics with their own settings put back afterwards.

Done:

- Test runs on minimum graphics: `tools/autotest.ps1` copies the user's graphics files aside, runs the game on the
  lowest settings in a 1280x720 window, and puts them back when the game has exited (`-KeepGraphics` skips it,
  `-RestoreGraphics` puts back a copy a stopped run left). Memory `test-runs-minimum-graphics`.
- Sieges left to the game's AI (AT37): veteran cohesion runs in field battles only (`tactics.cohesion.sieges`, off,
  brings it back); spears first only weights in sieges and leaves men at engines, piles, ladders and ladder queues to
  the game. The user's 1.6.0 siege log: cohesion 37.7 ms per check there (0.6-0.9 ms in field battles), spears first
  made men take the polearm up 475 times.
- Defenders' ammunition (SG7, `siege.ammo.*`): x4 at wall level 1, x6 at 2, x8 at 3, for stone and fire-pot piles, the
  defenders' engines and every defender's arrows, bolts and throwing weapons (refilled from a supply).
- Hand-thrown stones (SG8, `siege.hand_stones.*`): a transpiler in `Mission.MissileAreaDamageCallback` keeps at most 2
  men in the splash list of a pile stone (the campaign's `boulder`, `AffectsArea`, 1.2 m); catapult stones and fire
  pots unchanged.
- The co-op reserve repair (CO33, `coop.stray_spawns.enabled`): a prefix on `Mission.SpawnAgent` gives a soldier his
  side's reinforcement point when the game is about to build him at the map's corner, as it did with Coop's reserves
  after the hand-over. The first version moved soldiers found standing at the corner; the autotest showed the engine
  moves them away at once, to ground of its own choosing, so it never acted. Plus the siege watch (stalled attackers
  logged once a minute, the other machine's soldiers counted apart). The ladder freeze itself is not reproduced.
- Autotest: `-Sieges N` adds siege assaults led by the player against the nearest enemy town (war declared and peace
  made again, siege camp finished, 4 defender engines built, command handed to the AI, called off after 240 s), with
  checks for the ammunition, a dropped pile stone among six soldiers, a soldier sent to the corner, and the watch.
- Docs: feature docs (siege, armour-tactics, coop), README, COMPATIBILITY, DECISIONS AT37, SG7, SG8, CO33, PLAYTEST "New
  in 1.7.0", settings regenerated. Version 1.7.0.
- Checks on the final build: 0 warnings; 1541 unit tests pass; check-patches 70 of 70 with Coop's folder; check-coop
  RESULT PASS (15 methods shared, `Mission.SpawnAgent` the new one: Coop has two postfixes there; none skippable).
  Autotests: 1 day, 1 field battle and 1 siege PASS (0 errors; siege ammunition x6; stray spawn PASS in both, through
  the repair; the siege watch silent); the final build's siege PASS with the hand-stone check (5 in reach, 4 spared, 1
  hurt); a copy of *PreDef* on a Coop server for 2 days PASS (0 errors, the two old renamed-key warnings, the siege hooks
  in order, the save folder unchanged). Graphics lowered for every run and put back after each.
- The setup exe (`artifacts\setup\ScarcityAndSteel-Setup.exe`) is rebuilt from main: version 1.7.0, mod build 2a700a3c
  (`--check` clean). It replaces the 1.6.0 exe (mod build 85e39778); both players need the new one.
- The friend's crash is not explained: there is no crash report from today on this PC, and the host's logs end
  without errors. Needed from the friend's PC: the newest folder in `Documents\Mount and Blade II Bannerlord\Coop Crash
  Reports`, `ScarcityAndSteel_client.log` and `Coop_client.log` in `C:\ProgramData\Mount and Blade II Bannerlord\logs`.
  A possible link (not shown): on 1.6.0 spears first could force a weapon change on the friend's own soldiers working
  the engines and piles, which AT37 stops.
- Next: the user's co-op siege with 1.7.0 (PLAYTEST "New in 1.7.0"); the friend's crash files.

## Version 1.6.0: co-op sieges, spears first, veteran cohesion, auto-resolve armour, tournament crashes, rarer mercenaries, a crash fix (2026-12-13)

The user asked for five things and for 1.6.0 to continue their co-op campaign *PreDef*: two players defending a siege
together (both break in, wait inside, defend together; Coop refused the second player), soldiers preferring spears,
with a pasted rule taken as the condition for the sidearm ("Troops can switch to their sidearms if the number of
dismounted enemies who are closer than 2m is greater than the number of mounted enemies who are closer than 50m"),
auto-resolve counting the improved armour "in terms of scaling and favoring the fights", horses that hit tournament
walls hurting horse and rider, higher-tier infantry keeping close to their unit even when charging, and tavern
mercenaries five times rarer.

Done:

- Co-op sieges (CO31, CO32; `CoopSiegeFeature`): breaking in stays available while the assault is fought (Coop's
  "Not available while a player is involved in this siege." is lifted while no player besieges), and Coop's
  conversation hold no longer freezes the besieging party for a player inside its walls, so the second player can
  break in before the assault too and the besiegers assault while both wait inside.
- Spears first (AT35) and veteran infantry keep together (AT36): `SpearsFirstLogic` with a postfix on
  `SetAiRelatedProperties`; `VeteranCohesionLogic` with a transpiler on `ParallelUpdateFormationMovement`. The
  autotest measures both (odd battles steered, even ones only counted). The first cohesion rule measured veterans from
  the formation's middle and isolated them more (flank soldiers are always far from it); the final one compares each
  veteran with his formation's soldiers within 20 m: isolated 10.2% of moving looks against 13.3% (10 battles; modest
  and varying from battle to battle).
- Auto-resolve (AT34): `armour.autoresolve.weight` 1 replaces `armour.autoresolve.strength` 0.5. A test build also
  counted armour in troop strength; it was taken out while chasing the crash below and left out (it changes every AI
  decision built on strength).
- Crash fix (CA18; `LooterZonesFeature`): three of the first five 1.6.0 autotests crashed in TaleWorlds.Native
  (0xc0000005 at 0x4fd478). The dumps showed the engine's map path query (`IScene.GetPathDistanceBetweenAIFaces`,
  scripting interface id 947, the native function at 0x4fd3b0) reading a face through a garbage pointer, the first time during `AiPartyThinkBehavior.OnNewGameCreated`. The game's
  `FindPointAroundPosition` passes the centre's face to it unchecked; the looter rules' fallback (1.5.0) could start
  from a point in the sea (face -1). Every looter search now starts only from valid land. 5-day run: 152 refused, PASS;
  a copy of *PreDef* refused 45 in 3 days, the first a second after time started, so the user's 1.5.0 campaign was
  exposed.
- Tournament crashes (CV21), mercenary rarity (RE43, `recruit.mercenaries.rarity` 5).
- Docs: feature docs, README, COMPATIBILITY (testing status, 36 models, 68 patch classes), DECISIONS, PLAYTEST "New in
  1.6.0", settings regenerated (400). Version 1.6.0.
- Checks on the final build (mod build 85e39778): 0 warnings; 1474 unit tests pass; check-patches 68 of 68 with
  Coop's folder; check-coop RESULT PASS (13 methods shared). Autotests on the fix: 5 days and 4 battles PASS; a copy of *PreDef* on a Coop server
  for 3 days PASS (0 errors, the two expected renamed-key warnings, the siege hooks in order around Coop's, save folder
  unchanged); 1 day and 2 battles on the final build PASS. No game crash since the fix.
- The setup exe (`artifacts\setup\ScarcityAndSteel-Setup.exe`) is rebuilt from main: version 1.6.0, mod build
  85e39778. It replaces the 1.5.0 exe (mod build 5e2802c5); both players need the new one.
- Next: PLAYTEST "New in 1.6.0" with both players on *PreDef* (the siege rows need two players); any feedback on how
  spears first and cohesion look in battle.

## Version 1.5.0: the 1.5.0 feature list, and saves that load again (2026-12-11)

The user asked for eleven changes (javelins against horses, heavy throwables against shields, companion limit and
companion/family XP x5, tournament bets x15 and three prizes, looters kept from settlements, player 1v1s with health
restored, a trade tips menu, armour in auto-resolve, every sandbox start) and for 1.5.0 to continue their running
co-op campaign, *CoopPrePatch*, with every change available in it.

Done:

- Combat (d008723; CV20, AT32, AT33): thrown javelins and throwing spears hurt horses x6 like spears; javelins,
  throwing spears and throwing axes do x2.5 damage to shields; auto-resolve scales a simulated hit by (typical hit
  against the troop's armour now / against its vanilla armour) ^ 0.5, never below x0.25.
- Party (7fea8ea; RE41, SK41, RE42): a player clan's companion limit x5 (15 at tier 0, +5 a tier); companions and
  family learn x5 on top of the clan's x4; the king, vassal and mercenary starts can always be picked.
- Looters (24aedca; CA17): never within 20 of a town's gate, nor within 10 of a village unless 50 strong.
- Towns (46d950d; TW14-TW16, CO30): bets x15 (2,250, or 4,500 with Deep Pockets); a player's winning party gets an
  armour piece, a weapon and a standard from the game's prize pool; in a co-op tournament with two or more players,
  round one is one against one and the players are drawn against each other (a prefix on
  TournamentBehavior.FillParticipants, which Coop's server calls); a *Trade tips* panel in town markets ranks the goods
  on sale by profit at the prices the player has heard, with more detail every 25 Trade. A duel anywhere else isn't
  possible with Coop 0.1.8 (no fight between players outside tournaments; CO30). Tournaments never change health.
- Saves (4a960e6; S12, S13). The first attempt to load a copy of *CoopPrePatch* failed with "Array dimensions exceeded
  supported range". Cause: the game's save format records each saved string's size in 16 bits but writes all of it,
  and the mod's volunteer refill timers, saved as one string since 1.2.0 (RE34), pass 32,767 bytes at a campaign's
  first daily update (196,456 bytes in the user's campaign at day 177). So every save made with 1.2.0-1.4.0 after a
  campaign's first day was unreadable, the user's last save and the Coop server's three autosaves included; the
  automated test never saved, so nothing caught it. Fix: text too long for one saved string is saved in pieces
  (`SavedTextStore`; text that fits is saved exactly as before), and a prefix on the game's
  `ArchiveDeserializer.LoadFrom` reads each over-long string whole when the game can't read an archive, accepted only
  if the whole archive then reads to its end. Checked with the game's own save library on the user's saves (read only)
  and in game on a copy of the save.
- Autotest (636fa59, 9981d67; P10): `-LoadSave NAME` loads a copy of a save (with `-CoopServer` on a Coop server, as
  Coop's Host button does), `-NoStoryMode`, every test server unlisted, a save-folder guard (fingerprints before, puts
  back after, deletes its copies), every run saves the campaign to memory at its start and end and checks the result
  reads, a server run with no campaign after 10 minutes stops, UI shots of the trade tips and a check of the duel draw.
- Docs (fbb82da): feature docs, README, COMPATIBILITY ("Saves" section, testing status), DECISIONS, PLAYTEST "New in
  1.5.0", settings regenerated (388 settings). Version 1.5.0: d743f34.
- Checks on the final build (mod build 5e2802c5): 0 warnings; 1443 unit tests pass; check-patches 63 of 63 with
  Coop's folder; check-coop RESULT PASS (12 methods shared with Coop). Autotests on 2026-12-11, all PASS with 0 errors
  and the save folder unchanged: the copy of *CoopPrePatch* on a Coop server for 3 in-game days (the repair read the
  196,460-byte text; in-memory saves at start and end read in full, the refill timers in pieces); fresh campaigns with
  `-UiShots` and 2 battles (every trade tips check, every arena check, both battles won) and with Coop v0.1.8 loaded.
  The first `-UiShots` run failed only because the UI shots didn't step while the trade screen was open (fixed in
  9981d67). Setup `--check`: Coop's 88 files and the mod's 27 match.
- The setup exe (`artifacts\setup\ScarcityAndSteel-Setup.exe`) is rebuilt from main: version 1.5.0, mod build
  5e2802c5. It replaces the 1.4.0 exe (mod build ba2d1d45); both players need the new one.
- Next: PLAYTEST "New in 1.5.0" (host *CoopPrePatch*: one "[save]" warning on loading, none after the server's next
  autosave; the tournament duel needs both players), then any 1.5.0 feedback.

## Version 1.4.0: arrow logistics removed, the arena's tournament panel (2026-12-10)

The user decided that arrow logistics and resupplying were too complicated and asked for them to be removed
completely, back to the base game. They also asked for the arena's tournament list to become an active part of the
arena menu's UI: the 1.2.0 popup locked out everything else, and only one town could be tracked at a time.

Done:

- Arrow logistics removed (79955c3; DECISIONS AT31): ammunition works as in the base game, with full quivers in every
  battle, no Ammunition Supplies, no *Restock ammunition* and no `ammo.*` settings. Its three Harmony patches and its
  trade-price model are gone (53 patch classes now, 12 methods shared with Coop). Older saves still load: the item
  stays defined but is no longer merchandise, and a sweep on the authority takes every copy out of parties, markets and
  stashes when a session starts. The old save keys are read by nothing, and old `ammo.*` lines in settings.ini are
  ignored with a warning. The tactics docs are now `docs/features/armour-tactics.md`; the ammunition handoff is deleted.
- The autotest's quiver check counts a crossbow's loaded bolt. The base game loads crossbows at spawn
  (`MissionEquipment.CheckLoadedAmmos`), which the first removal run reported as 88 short quivers (crossbowmen 17/18).
- Arena panel (f001a04; TW11-TW13): the tournament list is a panel beside the arena's menu, on its own layer that
  takes only the mouse and only over the panel, so the menu keeps working. Its order, 95, is above the map's town names
  (90; the first screenshots showed them drawn over the title) and below the menu (100). It shows whenever the arena's
  menu is open until the player hides it. It steps aside for the Esc menu, the encyclopedia, the tournament leaderboard
  and the game's other windows over the menu. Every row has a Track / Untrack button, any number of towns at once.
  *Tournaments elsewhere (N)* shows or hides the panel and is never greyed out. The setting keeps its 1.2.0 key, now
  labelled "Show the list in the arena's menu".
- Commits: removal 79955c3, its docs d3a89a0; arena f001a04, its docs 02033a9; version 1.4.0 8454cc7.
- Checks on the final build (mod build ba2d1d45): 0 warnings; 1335 unit tests pass; check-patches 53 of 53 with
  Coop's folder; check-coop RESULT PASS (12 methods shared with Coop, none skippable by a prefix of ours). Autotests on
  2026-12-10, 1 in-game day each: `-UiShots` with 2 battles PASS, every arena check PASS; with Coop v0.1.8 loaded and
  3 battles PASS. Both had 0 errors, full quivers at spawn in every battle and the retired-ammunition check PASS (17
  put in, all 17 swept, none at the end). Setup `--check`: Coop's 88 files and the mod's 26 match.
- The setup exe (`artifacts\setup\ScarcityAndSteel-Setup.exe`) is rebuilt from main: version 1.4.0, mod build
  ba2d1d45. It replaces the 1.3.1 exe (mod build 736f04d3); both players need the new one.
- Next: PLAYTEST "New in 1.4.0": the arena panel by hand, alone and in co-op, and loading a 1.3.x save that held
  supplies (the mod's log says how many the sweep took).

## Version 1.3.1: troops that stood idle under Charge (2026-12-10)

The user reported: early game, a few Sellswords hired in a tavern were held in a shield wall until looters came
close, then got F1 F3 (Charge). They threw no javelins, never attacked and stood in the shield wall until the
looters killed them. The user asked for the cause to be found and fixed, not for different troop behaviour.

Done:

- The battle's logs on the user's PC (a co-op battle hosted by the user's game: Coop's client log, the game's rgl
  log, this mod's log) show the orders (shield wall, moves, four Charges) and no error or warning, but nothing in them
  records the soldiers' AI state. Ruled out from the code: the mod's battle logics (charge fear, control groups,
  template tactics), Coop's blow, missile, formation and deployment code, and the shield wall itself (the game gives
  charging men the Charge behaviour values whatever their arrangement).
- Reproduced with a new squad autotest (`tools\autotest.ps1 -Battles 6 -Squad`; four Sellswords and the player
  against ten looters, shield wall, Charge at 15 m). Sellswords charged from a shield wall or from a line always
  fought. Sellswords left unalerted after deployment (the state the game's start-of-battle wake-up leaves for anyone
  it misses) behaved exactly as reported: shields up, 0 javelins, 0 hits after the Charge, 50 hits taken, and
  nothing in the game alerted them again (2 of 2 FAILED). Coop's own code documents this failure ("NPCs don't move")
  on several of its spawn paths.
- Fix (DECISIONS AT29-AT30; `tactics.troop_wake`, `tactics.troop_wake_seconds`): `TroopReadinessLogic` repeats the
  game's own wake for any AI soldier in a formation who is unalerted or AI-paused, every second from a second after
  the local deployment ends and at once for formations ordered to charge. Field battles only (open field, caravans,
  sally-outs), this game's own AI soldiers only; soldiers already battle-ready and all orders are left alone. It logs
  the wakes, the ordered men's state on the first three Charges, and one line per battle.
- Checked in the game's and Coop's code that nothing lowers an alert or pauses the AI in a field battle after
  deployment (Coop pauses the host's own troops, and the game its banner bearers, only while deploying), and that
  hideouts, dialogue fights, sieges and naval battles are not field battles.

- The squad autotest (7596923) stays: `-Squad` makes every battle that fight, in three variants (Charge from the
  shield wall, line first, the men left unalerted), from both sides; a FAILED check fails the run. The forced
  horse-crash check now uses the crash logic's own look at the rider 1.5 s after the throw: an AI rider sometimes got
  back on the same horse before the slower campaign-side look, which read as STILL MOUNTED in 3 of 6 battles while
  the crash logic had seen every thrown rider on foot. The wake leaves the player's own character alone: the
  autotest hands it to the AI, and waking it (unalerted and paused there) changed the large battles.
- Commits: fix dc80854, squad autotest and crash check 7596923, docs 549e4ba (DECISIONS AT29-AT30, PLAYTEST "New in
  1.3.1", COMPATIBILITY with the results, README, generated settings docs), version 1.3.1 a4a750b.
- Checks on the final build (mod build 736f04d3): 0 warnings; 1442 unit tests pass; check-patches 56 of 56 with
  Coop's folder; check-coop RESULT PASS (13 methods shared with Coop, none skippable by a prefix of ours). Autotests
  on 2026-12-10: squad, 6 battles: PASS, 6 of 6 squad tests, both unalerted squads woken 1.0 s after deployment
  and fighting; 3 large battles with Coop v0.1.8 loaded: PASS, 0 errors, control groups and the forced crash PASS in
  every battle, every soldier battle-ready at every check. Setup `--check`: Coop's 88 files and the mod's 25 match.
- The setup exe (`artifacts\setup\ScarcityAndSteel-Setup.exe`) is rebuilt from main: version 1.3.1, mod build 736f04d3.
- Next: in the next co-op battle with tavern troops, the mod's log shows whether anyone needed waking ("Troop
  readiness: woke ..."); PLAYTEST "New in 1.3.1".

## Version 1.3.0: horse crashes, the player's cleave, march fixes (2026-12-10)

The user confirmed the 1.2.0 co-op features (march together, *join clan*, skills after joining), asked to make sure
they have no complications, and asked for two features: a galloping horse with a rider that stops dead against a
tree, a rock or a couched pike or lance takes damage and may throw its rider (less with Riding, a better saddle and
a better horse: a tier 0/1 horse and saddle under Riding 25 take the full damage of the horse's own charge with a
near-certain throw, tier 6 of both above Riding 200 nothing), and, for the player only, a cleave through at least
two enemies above 250 Polearm/Two Handed.

Done:

- Horse crashes (7e9283f; DECISIONS CV15–CV19, `cav.crash.*`): a dead stop from a gallop with a cause (a spear,
  pike or lance point on the horse, or an object within 2.5 m ahead) hurts the horse and may throw the rider through
  the game's own dismount. Only the game that simulates the rider decides, so Coop never applies a crash twice.
- Cleave (ee203af; SK37–SK40, `skills.cleave.*`): more than 250 Polearm with a two-handed polearm, or more than 250
  Two Handed with a two-handed sword, axe or mace. The swing keeps 0.6 of its force after each man and slices on
  into the next. Only the player's own agent; a damage-model decorator (shared base 068ee8c), no Harmony patch.
- Co-op review of the 1.2.0 features (9e4b296; CO24–CO29): *join clan* and skills after joining needed nothing; the
  march did. After `!march stop`, a war, the leader's army or siege or the leader going offline, the game kept the
  follow order. Now the march's own order is taken back in the first free frame, and a saved follow order on a
  player's party once that player joins; two parties never follow each other; the leader's battles are joined only
  while the march runs; the settlement check runs as the leader goes in; `!march stop` is named only when the chat
  hook is in place.
- Found by the autotest (f965977, S11): the game never calls `OnBehaviorInitialize` for logics a module adds, so
  three older features never set themselves up in battle: control-group presets, the full-gallop speed of charging
  and *Follow Me* cavalry, and the lord's hall defenders. They now use `EarlyStart`; a unit test guards it. Also:
  the throw needs a blow with 1 damage (the game ignores the flags of a blow without damage); the first obstacle
  probe counted steep ground and reached 3.5 m, and 92 of 116 obstacle crashes in the test battles were horses
  stopped by ground, so it now counts objects only, within 2.5 m.
- The autotest (7b2436b) checks control-group presets and forces a worst-case crash in every battle; a failed check
  fails the run. Docs a3b2041 (DECISIONS, PLAYTEST "New in 1.3.0", COMPATIBILITY with the results, README,
  generated settings docs); version 1.3.0 00c08fd.
- Checks on the final build (mod build 54fa683a): 0 warnings; 1425 unit tests pass; check-patches 56 of 56 with
  Coop's folder; check-coop RESULT PASS (13 methods shared with Coop, none skippable by a prefix of ours); autotest
  with Coop v0.1.8 loaded, 2 days and 3 battles: PASS, 0 errors, Harmony 56 ok, control groups and the forced crash
  PASS in every battle, every thrown rider on foot. The same 3-battle autotest without Coop, just before the probe
  change, also passed. Setup `--check`: Coop's 88 files and the mod's 25 match.
- The setup exe (`artifacts\setup\ScarcityAndSteel-Setup.exe`) is rebuilt from main: version 1.3.0, mod build
  54fa683a.
- Next: the two-player playtest (PLAYTEST.md, "New in 1.3.0"); the friend needs the 1.3.0 exe. Open: how often
  crashes happen in play (0 to 2 per test battle with the final probe), the cleave by hand, and the co-op paths
  (the march's take-back, *join clan*).

## Third feature document: version 1.2.0 done (2026-12-10)

The user sent the full feature document again (sections 1–12 plus "X – Bugs and Issues and Other Improvements")
and asked for every difference from what is built, notably recruitment, arrow logistics and the bugs/issues list.
Compared section by section; only these differ, and all are built:

- 1.1 and "Imp: … minimum 1 year up to 1/2 years": each emptied recruit slot refills 84–126 days later (was a daily
  roll with an 84-day mean). 1.6: own-fief recruiting heavily reduced, free under Serfdom or Noble Retinues.
  1.7: a premium in fiefs the buyer's clan doesn't own. Package "recruitment" (RE31–RE40).
- 3 (arrow logistics): one supply per soldier at exactly 1 denar; a half-used supply gives half a quiver next battle
  (single-player); 1.1 saves' crates become five supplies each on first load; leaving a running battle costs ammo;
  players' parties never auto-buy. Package "ammunition" plus lead fixes (AT17–AT28).
- 5: Sturgian templates 75/20/0/5/0 and 60/5/0/35/0 (the document's Shock Army adds up to 105). Commit e3e9965,
  DECISIONS CU19; the Sturgian noble share stays 10%.
- Issues: perk descriptions on the skill tree cards, both perks of a tier for extra XP, a visible "Control groups"
  button in the party screen. Package "skills-ui" (SK25–SK35) plus SK36 (the button's place, below).
- "Imp: EZ Arena Info": a list of active tournaments from the arena menu, with map tracking (TW5–TW10).
- "Imp: Coop improvement" (merge families, join parties, one player moves the map): families merge through Coop's
  own *join clan* (CO11; real sibling relations are not built: irreversible, and Coop then refuses leaving the
  clan). "March together" (CO12–CO19): the follower's party follows the leader's, waits outside towns and goes to
  the leader's nearby battles; `!march stop` in the chat ends it (CO22). After *join clan* the joined player keeps a
  leader's party size (CO20), army templates skip players' clans on the server too (CO21), and both players develop
  the merged clan's companions and family in the skill tree (CO23).
- Unchanged and already built: sections 2, 4, 6–12, Bug #1, Bug #2, Imp #1–#5.

Done:

- Merged into main: Sturgia (e3e9965), arena-info (d676a99, 413a39d), recruitment (389d8db), coop-march (21637f9)
  plus `!march stop` (6e35b6e), clan-merge fixes (eb6bfbd), ammunition (1355c9e) plus AT26–AT28 (f1ffee5),
  skills-ui (92aeb79), skills after *join clan* (b6a85e1), the party-screen button's place (e123524). Docs:
  956af8e, 0f7ae04 and e123524 (DECISIONS, PLAYTEST "New in 1.2.0", COMPATIBILITY, README, generated settings docs).
  Version 1.2.0 (257ca99).
- Found by the autotest's new screenshots: the party-screen button sat in the bottom-right corner under the
  campaign's map bar (a global layer drawn above every screen), so only its top edge showed. It now sits at the
  bottom centre above Cancel/Done and hides while the upgrade or recruit popup is open (SK36). The autotest logs the
  button's layout and photographs the party screen with and without the upgrade popup.
- Checks on the final build (mod build eeb0b9c5): 0 warnings; 1362 unit tests pass; check-patches 56 of 56 applied
  with Coop's folder; check-coop RESULT PASS (13 game methods shared with Coop, none skippable by a prefix of ours);
  autotest 2 days plus a battle with Coop loaded: PASS, 0 errors, 0 warnings, 597 agents, 0 mission errors, Harmony
  56 ok; screenshots of the settings window, skill tree (perk texts on the cards), party screen with the button, the
  upgrade popup (button hidden), the control-groups editor, recruitment and the arena list all as expected. Setup
  `--check`: Coop's 88 files and the mod's 25 match.
- The setup exe (`artifacts\setup\ScarcityAndSteel-Setup.exe`) is rebuilt from main: version 1.2.0, mod build
  eeb0b9c5.
- Next: the user's two-player playtest (PLAYTEST.md, "New in 1.2.0"); the friend needs the 1.2.0 exe. Only that
  playtest can confirm the co-op paths (march together, join clan with skills, second perks through the host).

## Version 1.1.1 for the first 1.1.0 playtest (2026-12-09 17:05)

Checking the host's settings before the playtest found that Imp #2 never reached existing installs:
`culture.nameplate.enabled` changed its default from on to off in 1.1.0 under the same name, and settings.ini and
saves keep every key's value, so 1.0's "on" stayed. Renamed `culture.nameplate.on_map` (DECISIONS TW4); a scan of
every key shared by 1.0 and 1.1 found no other default changed under an unchanged name. On the first start, the
old key gives one "unknown setting … ignored" warning in the mod's log and leaves settings.ini. Version 1.1.1, the
setup exe rebuilt (mod build 514986e6); 1115 unit tests pass.

- 1 day with Coop loaded: PASS, 0 errors, Harmony 52 ok, `culture.nameplate` off; the one expected warning; the
  user's settings.ini now holds `culture.nameplate.on_map = false`.
- Setup `--check` on this PC: ready (Coop v0.1.8's 88 files and the mod's 24 match). A Coop crash reporter that
  Coop starts with each game stays a minute or two after the game exits and makes setup report a running tool.
- Next: the user's two-player playtest (PLAYTEST.md, "New in 1.1.0"); the friend needs the 1.1.1 exe.

## Second feature list: version 1.1.0 done (2026-12-09 13:35)

After the first co-op session the user asked for a second list of features, improvements and bug fixes. It was
built as Phase C: six work packages in parallel, each by an agent in its own git worktree, plus lead-owned items, all
merged into main. Version 1.1.0 is in Directory.Build.props and SubModule.xml, and the setup exe
(`artifacts\setup\ScarcityAndSteel-Setup.exe`) is rebuilt from main. Every decision is in DECISIONS.md (GV1–7, FD1–5,
WD1–9, SG1–6, TW1–3, SK20–24, RE25–30, CO10).

- Checks on the final build: 0 warnings, 1113 unit tests pass; check-patches 52 of 52 applied with Coop's folder
  given; check-coop RESULT PASS (12 game methods shared with Coop, no prefix of ours can skip one); 45 in-game days
  plus a battle with Coop loaded: PASS, 0 errors, 0 warnings (below).
- Fixed after the soaks and the docs review: AI peace stalemates and no new wars (WD7–9); the level-up alert's
  prefix, which could skip a method Coop also patches (now a prefix and postfix that put the flag back); co-op
  players' new characters starting with empty quivers (SG6).
- Docs: README, DECISIONS, COMPATIBILITY, PLAYTEST ("New in 1.1.0" lists the co-op checks), docs/features/*.md and
  docs/DEV_GUIDE.md cover 1.1.0.
- Not done (needs the user or a real session): nothing played by hand; no 1.1.0 co-op session, so Coop's own patches
  together with ours (they apply only in a session) are untested; saving and loading untested in game; claims are
  picked automatically, not by hand; the game's own screens still say "Loyalty".

Package history (each built in a worktree on branch `worktree-agent-<id>`; all merged into main, then the worktrees
and branches were removed):

| Package | User's items | Branch id | State |
|---|---|---|---|
| Lead: infrastructure | co-op channel for player choices (SnsNet, DECISIONS CO10), Governance window sections (GovernancePanels), settings areas | main | merged |
| Lead: towns | Imp #1 a tournament in every town; city projects as a counter on the map ("Pravend [12]"); Imp #2 culture into the town windows | main | merged (docs/features/towns.md) |
| War and diplomacy | exhaustion from lost towns, claims (war goals), Reunify the Empire, AI peace and war, AI focus on claims | a645df131eb2823b1 | merged into main (248e99f) |
| Food and stockpiles | villages feed the towns, raid recovery, refugees, hoarding and requisition, livestock and slaughter | a7b55c8e50b513e7d | merged into main; peacetime food never below vanilla, villages at least 60%, 7 food per 100 hearths |
| Government and approval | approval meter (Town.Loyalty), unrest and rebellion, fief tax sliders, noble tax, the Governance window | a96f79f9ccc2e23f3 | merged into main; window layout not yet seen in game |
| Sieges and ammunition | defenders x2 health and damage, 1:2 auto-resolve, AI siege choices, Bug #2 player ammunition | a88db46c2d2f56f8a | merged into main |
| Recruitment | Bug #1 "You need 0", Imp #3 taverns, Imp #4 5x slots and a 1-year refill | ae23833b45d297c3a | merged into main; recruitment screen not yet seen in game |
| Skill tree | Imp #5 a real skill tree screen, no attribute or focus points, XP from battles | a5d154782077c68f8 | merged into main; window layout not yet seen in game |

- Main: all six packages merged. 0 warnings, 1108 tests pass. check-patches: 52 classes, all 52 applied with Coop's
  folder given.
- `tools/autotest.ps1 -UiShots` saves screenshots of the Governance window (settlement and realm pages), the skill
  tree and the recruitment screen in a town (sns_ui_*.png next to the log).
- 90-day soak (war and sieges merged, before food, government, skill tree and recruitment): PASS, 0 errors.
  - 15 towns and castles taken by siege by day 50, 1 rebellion; then nothing for 40 days: no armies, no sieges.
  - Lord parties fell from 23,400 troops to 8,500 by day 45 and won't recover with the old 63-day refill; the new
    recruitment (30 slots a notable, a year each) should change that. To check in the full soak.
  - No peace in 90 days: Khuzait at 94 exhaustion was held in its war by an Empire with one claim untaken. Fixed
    with `war.ai.surrender_at` (80): a beaten enemy gets peace even with claims untaken.
  - No new war in 90 days, not even between the three empire kingdoms (Reunify). The war report now lists every
    kingdom's war scores against the game's threshold and how many clans can afford to propose a war. They showed the
    game scoring a second war 2.5 to 5 thresholds below zero: fixed (DECISIONS WD8).
- 15-day run of the full build with `-UiShots`: PASS, 0 errors, Harmony 52 ok. The Governance window (both pages), the
  skill tree and the recruitment grid render as designed (screenshots checked by eye).
- 90-day soak of the full build (2026-12-09 11:40): PASS, 0 errors, Harmony 52 ok.
  - The Empire civil war started in the first week (all three pairs); 8 wars declared, 2 peaces (Khuzait took both
    its claims from the northern, then the southern Empire). 29 fiefs taken by siege, 3 rebellions, 79 villages
    looted; armies throughout (2 to 9).
  - Lord troops 24,300 at the start, 12,800 by day 30, then steady at 13,700 to 14,000; garrisons 21,700 to 26,600;
    volunteers 7,000 to 9,600 (lords leave many unrecruited).
  - Approval average 50 to 59, 4 to 12 towns in unrest; 4 to 12 fiefs out of food; 5,208 refugees at the end.
  - The southern Empire stayed at war at 100 exhaustion with an Aserai holding both its claims: fixed (WD9, a winner
    accepts peace once its goals are met). The patient siege AI never had to hold an assault back in that run: the
    game's own assault test, with the walls' advantage, usually asks about as much.
- Final build with Coop v0.1.8 loaded, no session (`-WithCoop`, 2026-12-09 13:26): 45 days plus 1 field battle: PASS,
  0 errors and 0 warnings, Harmony 52 ok through Coop's 0Harmony, the battle won with 0 mission errors, no exceptions
  in the game's log.
  - The first two tries sat at the game's own "Mod change detected" box (shown when the module list changes, here by
    adding Coop) until the timeout; the autotest now presses OK on that box itself (DECISIONS P9).
  - The Empire civil war started in the first 16 days (all three pairs); 7 wars, 0 peaces in 45 days: the imperial
    kingdoms make no peace with each other below 70 (WD3), and in the four other wars both sides still had claims
    untaken and nobody had reached 60 exhaustion (WD7). 36 fief owner changes, 18 by siege; 43 villages looted; the
    siege AI held 16 assaults back.
  - Lord troops 23,600 → 12,100; garrisons 21,000 → 22,600; approval average 55 (8 towns in unrest, lowest 2, no
    rebellion yet); 7 fiefs out of food; 3,965 refugees.
- Soaks so far: a 4-day run on main before the war merge: 0 errors; 53 of 53 towns held a tournament at the start.
  The autotest's daily line now also reports tournaments, town loyalty and unrest, wars, peace treaties, looted
  villages and rebellions.
- Each package's notes are in `docs/features/<area>.md`.
- Optional lead follow-ups: one shared Coop player lookup in Infrastructure (FoodPlayers, GovPlayers and two
  PlayerHeroes copies each look Coop's players up the same way); move the packages' inline `{=sns_*}` texts into
  sns_strings.xml if wanted.

## Where things stand (2026-12-08 22:23)

- **Done, except the co-op checks.** Every Done-when item that can run on this PC passes. Coop v0.1.8 is
  installed on this PC, and the mod passed the in-game test with it loaded (soaks 8 and 9), but no co-op game has
  been played yet. There will be no Workshop upload: since 2026-12-08 players get the mod only through the setup
  exe, which every change rebuilds and every mod change gives a new version (the user's decision, DECISIONS ST13).
- **Build:** 0 warnings and 0 errors against the installed v1.5.7. **624 tests pass** (13 of them for the co-op
  setup).
  - `tools/dev/check-patches.ps1`: 35 patch classes, 30 applied, 5 Coop-only skipped, 0 failed.
  - With `-CoopBin` set to Coop v0.1.7's Workshop folder (Coop loaded, no session, as a player's game stands when
    the mod loads), all 35 apply. The 5 Coop-only classes bind to Coop's chat router, chat service, chat box and
    recruitment purchase.
  - `tools/dev/check-coop.ps1` (new) against Coop v0.1.8, the 1.5.7 build, and against v0.1.7: RESULT PASS on both.
    The same 0Harmony build as ours, every Coop lookup found, the session check right, 35 patch classes applied.
    9 game methods are patched by both mods; no prefix of ours on them can skip the original.
- **Co-op setup (2026-12-08, at the user's request):** `artifacts\setup\ScarcityAndSteel-Setup.exe`, which the
  solution builds from `src/ScarcityAndSteel.Setup` with the staged module inside it. Players' view: README "Co-op
  setup"; choices: DECISIONS ST1–ST13; maintenance: DEV_GUIDE "Co-op setup". It checks Steam, the game version, Coop
  v0.1.8 (its 88 files against the GitHub release) and the mod (against its built-in copy), fixes what it can, lists
  what only the player can do, then starts the game with the co-op module list and prints the host or join steps.
  Mod build b1c7a803.
  - Tested against a fake Steam folder and game with `tools/dev/test-setup.ps1` (31 checks pass, run twice): a
    Workshop duplicate holds the fixes back; an old Coop and a missing mod are installed, the old Coop backed up; a
    changed Coop file is replaced, each replace keeping its own backup; a file held open leaves the folder untouched
    ("in use"); a junction in place of the module is a STOP and its target untouched; links inside a module are
    neither hashed nor unblocked, and a link loop does no harm; leftovers in the work folder are removed; game v1.5.6
    stops it, and `--ignore-game-version` goes on; a copy without `steam_api64.dll` stops it; a second setup stops;
    the administrator step (run without elevation) installs without making backups, and exits 1 without changing
    anything when its own check stops. Earlier, by hand: a read-only `Modules` with `--no-elevate` fails cleanly; the
    real download from GitHub matched the pinned size and SHA-256.
  - An independent review of the first version (29442b1) found these problems, fixed in the commit after it:
    - a failed clean-up of the unpacked copy could turn a good install into a failure;
    - folder walks followed links;
    - the new module was unpacked in the player's data folder and copied in file by file. It is now unpacked next to
      the modules and swapped in by renaming (DECISIONS ST5), so an interrupted run can't leave a half-copied module
      and the administrator step no longer copies from a folder the player can change;
    - the administrator step made the backups, and the Coop zip was checked on disk, then reopened to unpack (ST6,
      ST10);
    - the administrator step went on after a STOP, and was told where Steam is only when the player had passed
      `--steam-root`;
    - setup run as administrator would start Steam that way;
    - a non-Steam copy wasn't caught (ST11), two setups could run at once (ST12), and Coop's crash reporter didn't
      count as a running game.
    - Left as is: a game folder pasted at setup's prompt with characters outside the console's code page
      (DEV_GUIDE; `--game` works).
  - On this PC it replaced the dev deploy of the mod with its own copy (the old one is in
    `%LOCALAPPDATA%\ScarcityAndSteelSetup\backup\20261208-200643`), then started the game with `--role host
    --game-args "/sns_autotest /sns_autotest_days:1"`, twice: RESULT PASS, 0 errors, exactly the seven modules
    loaded, Coop's "Steam integration active", no exceptions in the game's log. While the game ran, setup listed it as
    a TODO and held its fixes back.
  - After the review fixes, launched the same way with a dummy module inside `Modules\.sns-setup-temp`: RESULT PASS,
    0 errors, no exceptions in the game's log. The game's module scan read 15 installed modules' `SubModule.xml`, not
    the one in the work folder. StoryMode's assemblies loaded too; the game's crash tags list only the six modules the
    sandbox campaign uses. Mod build still b1c7a803.
  - Not tested: Windows' administrator prompt (it needs the user to answer it), a friend's PC, a live co-op session.
    The exe isn't signed, so SmartScreen may warn the first time.
- **Merged:**
  - all Phase B packages (table below) and the A2 follow-up;
  - harness H (battle smoke test) 085fa05;
  - co-op manual skill-pool spending 445808c (`skills.pool.coop_requests`).
- **Lead fixes after the merges:**
  - 081da6a: the ammunition loot-sale skip uses the Coop-aware player check.
  - d4381b2 + 402923f: AI lords judge strength against the vanilla limit, and garrison sharing too (DECISIONS F5).
  - 2814518 + 2d3e4c6: troop-flow and prisoner counters in the soak snapshot.
  - ab66b1f (from the docs review):
    - co-op role by Coop session (DECISIONS CO3);
    - template fill against the vanilla limit;
    - players' own ransom stays vanilla (RE19);
    - settings difference count and client message;
    - the partner-rights withdraw message.
  - 6f4368e: readable partner-policy labels ("Relation based"); older labels still parse.
  - b92e4b0: CO3 had tied two things that are set once, at module load, to a running Coop session, which can't exist
    yet then:
    - the five Coop hooks: requests between the players, skill spending by hand, the recruit fee pass-through.
      Both players' games would have run without them;
    - the log file's name: `_local.log` instead of the documented `_client.log`.

    Now the hooks are patched whenever Coop is loaded (CO6), and the log name follows Coop being enabled (CO7).
    Found with the new `check-patches.ps1 -CoopBin`; `PatchGateTests` guards the rule.
- **Docs** (docs agent 29b9819, dd61cf9, c6976fa; lead 6f4368e, b92e4b0):
  - COMPATIBILITY, PLAYTEST, README (features and settings), DECISIONS per-feature rows, area docs;
  - docs/SETTINGS.md (203 settings in 14 areas);
  - Workshop description (7,591 of 8,000 characters).
- **Workshop staged (43ce177), not used since 2026-12-08 (DECISIONS ST13):**
  - `workshop/WorkshopCreate.xml` (first upload, Friends Only);
  - `workshop/WorkshopUpdate.xml` (needs the item id after the first upload);
  - `preview.png`, `description.bbcode` (unchanged by b92e4b0);
  - module at `artifacts\module\ScarcityAndSteel`, which a build rebuilds from source: it holds b92e4b0 now. Run
    `dotnet build ScarcityAndSteel.sln -c Release` again before uploading if anything changed since;
  - steps in UPLOAD.md.
- **In-game soaks.** All single-player with every save blocked: 1 to 7 without Coop, 8 and 9 with Coop v0.1.8
  loaded and no session (`tools\autotest.ps1 -WithCoop`), as each player's game stands before hosting or joining.

  | Soak | Build | Run | Result |
  |---|---|---|---|
  | 1 | d4381b2 | 30 days | Passed, 0 errors. No armies formed and garrisons fell 35%, which led to the F5 fixes. |
  | 2 | 2814518 | 30 days + 3 battles | Passed, 0 errors. Up to 7 armies, 12 fief owner changes, garrisons 21,014 → 19,447. |
  | 3 | 2d3e4c6 | 7 days + 1 battle | Passed, 0 errors. |
  | 4 | ab66b1f | 30 days + 1 battle | Passed, 0 errors. Lord troops 23,237 → 9,820, garrisons 17,841, 10 fief owner changes, 3,914 volunteers recruited. |
  | 5 | 6f4368e | 3 days + 1 battle | Passed, 0 errors. A settings.ini with the old label was read without a warning. |
  | 6 | b92e4b0's hook fix alone | 3 days + 1 battle | Passed, 0 errors, 0 warnings. |
  | 7 | b92e4b0 | 3 days + 1 battle | Passed, 0 errors, 0 warnings. The same files as the staged Workshop module. |
  | 8 | b92e4b0 with Coop v0.1.8 | 1 day | Passed, 0 errors, 0 warnings. Role local with Coop enabled, log `ScarcityAndSteel_client.log`, 35 patch classes applied through Coop's copy of 0Harmony. |
  | 9 | b92e4b0 with Coop v0.1.8 | 3 days + 1 battle | Passed, 0 errors, 0 warnings. The battle won (341 men against 256) with 0 mission errors. |

  - Every battle was won with 0 mission errors, and the game logs had no exceptions.
  - Attrition: after 30 days lords hold 42–51% of their starting troops, because there is no AI spawning by design.
    Watch it in the playtest (PLAYTEST.md). The levers are the recruit refill days and the no-spawn toggle.
  - Soaks 8 and 9 cover loading and playing alongside Coop, not Coop's game patches: Coop v0.1.8 applies those
    only when a session starts (DECISIONS CO9). `check-coop.ps1` covers them outside the game. Coop's first start-up
    pop-up was closed without an answer (the harness closes pop-ups), so no Coop consent was saved.
- **Coop v0.1.8 checked outside the game (2026-12-08, downloaded with the user's OK).** The GitHub release
  `BannerlordCoop-v0.1.8.zip` (13,351,745 bytes, sha256 `e04fa86aeb1f485fbaaf29f2d3263d9df22c2a857c49eceda38ddd92ced7bae8`) is unpacked in
  the session scratchpad (`coop-v0.1.8\extracted\Coop`). The user then asked for it to be installed (next item).
  `check-coop.ps1` shows the Coop session check (ab66b1f) works against v0.1.7 and v0.1.8: the method is found; no
  session reads false, `SetContainer` true, `Clear` false. It has not run in a live session.
- **Coop v0.1.8 installed by hand (2026-12-08, at the user's request).** The user unsubscribed from Coop's Workshop
  item, and Steam removed the v0.1.7 copy. The release's `Coop` folder was copied into `<game>\Modules\Coop`: 88
  files, identical to the verified zip, none with a download block. `check-coop.ps1` against that installed copy
  passes. To undo: delete the folder and subscribe again.
  - The launcher's single-player list (LauncherData.xml, last written 2026-09-28) still ticks the 1.4.8-era
    selection: 35 mods, including NavalDLC, BirthAndDeath and FastMode, which Coop refuses. It doesn't list Coop or
    Scarcity & Steel yet. The user sets it as PLAYTEST S1 says; the launcher was not opened here.
- **Not done; needs the user:**
  - **Co-op tests:** no longer blocked on this PC, now that Coop v0.1.8 is installed (above), and the mod passed the
    in-game test with it loaded (soaks 8 and 9). Next: the one-PC rehearsal (PLAYTEST S0, added 2026-12-08 at the
    user's request), in which the user hosts alone and their own game joins, started through the co-op setup; then
    the two-player playtest, with the friend running the same setup exe. When the user reports the rehearsal, read
    the logs PLAYTEST's "What to send back" lists, straight from this PC.
    - PLAYTEST's hosting steps now follow Coop v0.1.8's source: the "Server visibility" dialog, the server's window,
      the automatic join, and character creation on a player's first join. Saving from the server's window
      (Esc → Save) is read from the source (Coop hides Save only in players' games) and not yet seen in game.
    - Rehearsal, first try (2026-12-08, about 22:02): the host's game joined its server on its own (the server
      accepted it at 22:04:04, two minutes after Host). But the user was then in the server's window, whose map was
      paused, and exited and hosted the campaign again from there. That dropped the game's connection, and it didn't
      reconnect. Two things in Coop v0.1.8's release made this easy: both windows have the same name (Coop titles them
      "Coop Server"/"Coop Client" only in debug builds), and the server's map stays paused until a player has joined
      (`PlayersConnectedPolicy`). Setup's host steps and PLAYTEST now say how to tell the windows apart and how to
      rejoin from the game: Join Co-op Sandbox → Direct → `127.0.0.1` (read from the source, not yet confirmed in
      game).
    - The friend's PC needs the same Coop and mod copies: the setup installs both (PLAYTEST S1).
    - `tools\autotest.ps1 -CoopServer` (Coop's server process) has never run: that server hosts only when given a
      save, and hosting opens a Steam lobby.
  - **Launcher:** not opened. It needs the screen, and it would rewrite the user's launcher selection, which still
    lists many 1.4.8-era mods. Static checks: our dependencies match the installed v1.5.7 modules exactly, and the
    DLLs carry no download block.
  - **Upload:** dropped. Players get the mod only through the setup exe (DECISIONS ST13). Each mod change raises
    the version and ends with a solution build; DEV_GUIDE "Co-op setup" has the steps.
  - **Dedicated server:** untested.
- **Agents:** all finished and merged. Their worktrees and branches were removed on 2026-12-08.
- **Coop version blocker (outside this PC's control).** Findings on 2026-12-07:
  - The game updated from 1.4.8 to 1.5.7 on 2026-12-07; `Version.xml` says v1.5.7.
  - Steam then rewrote the Coop Workshop copy with v0.1.7 (content manifest 6678324671166718460; its SubModule.xml
    depends on v1.4.8 modules), and a full Workshop check reported nothing to update.
  - Coop's Workshop item does have newer content: manifest 8272793145859239180, updated 2026-11-21. GitHub release
    v0.1.8 of the same date is the 1.5.7 port.
  - Most likely, Steam serves Workshop versions per game branch, and v0.1.8 isn't yet marked for this install's
    branch ("public").
  - 2026-12-08: worked around on this PC by installing v0.1.8 by hand (above), and since then by the co-op setup,
    which pins Coop v0.1.8 from GitHub and needs the Workshop item unsubscribed (DECISIONS ST3, ST4). Players who
    use setup stay unsubscribed. To go back to the Workshop later, both PCs delete `<game>\Modules\Coop`, subscribe
    again, and stop using setup until it pins the same version.

## Phase B work packages

| Package | Spec sections | Owns |
|---|---|---|
| A recruitment-economy | 1; 2 (ransom, escape); 8 (party size, wages, upgrades, workshops) | Features/Recruitment, Features/Economy, Core/Recruitment, Core/Economy, Areas/Recruitment.cs, Areas/CaptivityAndEconomy.cs |
| B campaign-ai | 2 (strategy) | Features/CampaignAi, Core/CampaignAi, Areas/CampaignAi.cs |
| C cavalry | 6 | Features/Cavalry, Core/Cavalry, Areas/Cavalry.cs |
| D armour-ammo-tactics | 3; 4; 5 (battle tactics) | Features/Armour, Features/Ammunition, Features/Tactics (+ Core), Areas/AmmunitionArmourTactics.cs, ModuleData, the `<Xmls>` part of SubModule.xml |
| E culture | 5 (templates, recruit rarity); 9 | Features/Culture, Features/ArmyTemplates, Core/Culture, Core/Army, Areas/CultureAndArmy.cs |
| F skills-ui | 7; 8 (control groups); settings screen | Features/Skills, Features/ControlGroups, Features/SettingsUi (+ Core), Areas/SkillsAndControlGroups.cs, module GUI |

Each package writes `docs/features/<package>.md`. Those notes feed COMPATIBILITY, PLAYTEST, README and DECISIONS.

## How to resume

Read HANDOFF.md first: it says where the work stands and what is open.

1. Run `git log --oneline` to see what has been done. Every package branch is merged and deleted, so `main` holds everything.
2. Build with `dotnet build ScarcityAndSteel.sln -c Release`, then test with `dotnet test tests/ScarcityAndSteel.Tests -c Release`.
3. Read `docs/DEV_GUIDE.md` for the architecture and the Coop facts; its section 0 sets up a new PC.
4. `main` is on GitHub (`origin`, DECISIONS P12): pull before you start, push when a piece of work is done.
