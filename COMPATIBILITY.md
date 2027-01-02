# Compatibility and co-op notes

What Scarcity & Steel needs, where each feature runs, how its state reaches both players in co-op, what it stores in
the save, and how much co-op risk each part carries. The features themselves are described in
[README.md](README.md); every setting is listed in [docs/SETTINGS.md](docs/SETTINGS.md).

## Testing status

**Version 1.17.0** works with the War Sails DLC (DECISIONS WS1-WS6, AH20): on for both players or off for both. A campaign begun without War Sails can't get it
later, nor lose it: that is the game's rule, so War Sails needs a new campaign. Without the DLC everything is as in 1.16.0. Older campaigns should load
as before; that was not tried for this version.

**Version 1.16.0** has the winners capture the whole beaten army (DECISIONS RE47), keeps AI archers from standing idle (AT41), and sends the
Merchant's Guild round the mainland, with banners in its store (MG7, MG8). It loads saves of 1.15.x and older as they are and adds nothing to them.

**Version 1.15.1** takes the horse archers' new behaviour of 1.13.0 out again (DECISIONS AT40). It loads saves of 1.15.0 and older as they are;
its three settings in them are ignored.

**Version 1.15.0** adds the Ashen Host (section 19; `ashen`, DECISIONS AH1-AH17). It loads saves of 1.14.x and older as they are and adds
one text of its own to them. While the Host is ashore the save also has its realm, clans and lords in it, all of the game's own kinds.

**Version 1.14.0** adds the Chronicle of Calradia (section 18; `legends`, DECISIONS LG1-LG9). It loads saves of 1.13.x and older as they
are and adds one text of its own to them. Lords who earn a name carry it in the game's own data.

**Version 1.13.0** gives AI lords and defenders a better head (`ai.caution`, `ai.help`, `ai.muster`, `ai.armies`, `ai.troop_xp`,
`siege.gate_guards`, `siege.ladder_watch`, until 1.15.1 `tactics.horse_archers`) and caps every skill at 350 (`skills.level_cap`; DECISIONS SK47-SK49,
CA20-CA26, SG11-SG13, AT38, AT39). It loads saves of 1.12.x as they are and adds nothing to them. A hero whose skill is above 350
keeps it.

**Version 1.12.2** puts characters back on their feet in the inventory and party screens, where 1.12.1 had them lie flat (DECISIONS
CO48). It loads saves of 1.12.0 and 1.12.1 as they are.

**Version 1.12.1** fixes a crash in battles with 2,000 soldiers and horses (`coop.newborn_guard`, DECISIONS CO47). It loads saves of
1.12.0 as they are.

**Version 1.12.0** lets companions and family of the players' clans take their perks by themselves, for 85% of the skill XP, and
leaves all skill XP to be spent by hand (section 7, DECISIONS SK44-SK46). It loads saves of 1.11.0 as they are.

**Version 1.11.0** adds food donations and fiefs that eat from their market (section 11), names and looks of clan members and
soldiers who become companions (section 16), and the Merchant's Guild (section 17; DECISIONS FD6-FD8, CH1-CH3, MG1-MG6,
PR1-PR6). A save made with it holds one new settlement, the Guild's; older saves get it when they are loaded.

**Co-op is played, but not tested item by item.** The user and a friend have played several sessions since version 1.0,
with battles of 1000 soldiers and sieges, on Coop v0.1.8; their reports and logs led to most co-op fixes since 1.6.0.
Most co-op statements on this page still come from reading Coop's source (v0.1.8, compared with v0.1.9), not from play:
what to look at together is in [PLAYTEST.md](PLAYTEST.md). Since 1.8.0 an automated co-op player joins a Coop server on
the development PC and tries what one player can try (`tools/autotest.ps1 -Join`). The mod's hooks into Coop are also
checked outside the game against Coop's DLLs (table below).

**Version 1.9.0** adds Middle-earth: the same mod beside Tales from the Age of Men (TAOM), with a second setup. It was
checked with TAOM v2.0.42.3, Coop v0.1.9 and TAOM.CoopCompat on the development PC, alone and in hosted games with the
automated co-op player, mostly at TAOM's *Extra Fast Forward*: 160 days alone in 31 minutes without an error, and hosted runs
from the start (48 days in 30 minutes, through the War of the Ring's first pages), from day 160 and from saves a server had
closed, whose two games had the same world after every day. Those
hosted runs found six faults that Calradia has as well, all repaired: battles of a single-player save that never ended for
players (CO39), a player's fast-forward that ran and stopped by turns (CO40), the server's map drawing every party's name
(CO41), TAOM's Extra Fast Forward missing in co-op (CO42), a campaign that stood still behind a menu in the server (CO43), and
a game controller that changed the time from the server's window (CO44). What two people would see together has not been
tested in Middle-earth.

**Version 1.8.0** moves to Coop v0.1.9 and repairs two co-op rules that had no effect before: besiegers who keep
deciding while a player waits inside (CO32), and Coop's tournament menu naming all three prizes (TW14). It was checked
on v0.1.9 servers with copies of the user's campaign, for the first time with a player in the session: the automated
co-op player. What two people would see, above all the battle lag, has not been tested on v0.1.9.

**Version 1.7.6** makes lords run from a player's larger army and keep running, lets players close their fiefs to other
clans' recruiters, gives victory XP for co-op battles the players fight themselves, and has Coop's server save and close
after the host. All of it was checked on Coop servers with copies of the user's campaign, where nobody was connected; the
recruiting buttons, the server's closing and the new flight have not been seen in a session of two real players yet.

**Version 1.7.5** lets players who serve a kingdom as mercenaries keep the castles and towns they take on their own
(section 13). It was checked on a Coop server with a copy of the campaign, and on 2026-12-14 it handed over the castle in
the user's own hosted campaign; a siege won by two real players under the rule has not been played yet.

**Version 1.7.4** halves the mod's own cost in big battles and builds in RTS Camera with its Command System
(sections 15 and *Battle performance log*; [LAG.md](LAG.md) has the measurements). The RTS camera has passed the
automated battle check in single-player and with Coop loaded; it has not been played with two players.

**Version 1.4.0** removes arrow logistics (section 3, DECISIONS AT31): ammunition works as in the base game again.
The arena's tournament list becomes a panel beside the arena's menu that tracks any number of towns (section 14,
DECISIONS TW11-TW13).

**Version 1.1.0** adds sections 10 to 14 (government and approval, food, war and diplomacy, sieges, towns), the skill
tree, 30 recruit slots per notable, tavern mercenaries at three times the price, heroes' ammunition with *Restock
ammunition*, and SnsNet, the channel that takes players' choices to the host's game. None of it has been played by
hand yet, alone or in co-op. 1.1.0 has run
in automated runs of up to 90 in-game days, one with Coop loaded (with `-UiShots` the automated test also opens the
Governance window, the skill tree and the recruitment screen to save screenshots), and in the checks outside the game
marked 1.1.0 below. The other rows record 1.0.0's builds, which had 35 patch classes.

| Check | Status |
|---|---|
| Builds against the installed v1.5.7 game; unit tests of the pure maths | Done |
| Single-player soak: 30 in-game days at fast speed plus 3 field battles, automated, without Coop (code as of commit 2814518, before co-op skill-pool spending by hand was added) | Passed: 0 mod errors, all 35 Harmony patch classes applied, no exceptions in the game's log |
| A shorter soak on build 2d3e4c6 (7 days, 1 battle, after the co-op skill-pool change) | Passed: 0 errors, all 35 Harmony patch classes applied, the battle won with 0 mission errors, no exceptions in the game's log, no warnings in the mod's log; all 30 features loaded |
| Soak on build ab66b1f, with the fixes made after that soak (Coop session detection, template fill against the vanilla limit, players' ransom, the settings notes, the partner-rights withdraw message): 30 in-game days plus 1 field battle, without Coop | Passed: 0 mod errors, all 35 Harmony patch classes applied, the battle won with 0 mission errors, no exceptions in the game's log, no warnings in the mod's log |
| The Coop session check on its own | Since 1.8.0 also in a live session: the automated co-op player counted as a client with the host's settings, the server as the authority. Before that only outside the game against the GameInterface.dll of Coop v0.1.7 and v0.1.8: the check is found; with no session it reads false, with a session container set it reads true, and after Coop clears the container false again. |
| The mod's hooks into Coop's own code, outside the game (`tools/dev/check-patches.ps1 -CoopBin`, Coop v0.1.7 loaded with no session, as a player's game stands when the mod loads) | Passed after a fix: all 35 Harmony patch classes applied. The 5 Coop-only ones bind to `ServerChatHandler.RouteMessage`, `ChatService.Initialize` and `Receive`, `ChatVM.ActionSend` and `TroopRosterInterface.HandleOnRecruitmentDone`. This check found that since ab66b1f these hooks waited for a running session when the mod loads, before anyone can host or join, so both players' games would have skipped them; fixed in the final build. |
| Coop v0.1.8, the build for game v1.5.7, outside the game (`tools/dev/check-coop.ps1`; the GitHub release, checksum-verified, checked unpacked in a scratch folder and again as installed in the game's Modules folder) | Passed, and the same against Steam's v0.1.7. Coop's 0Harmony is the same 2.4.2 build as ours. Every Coop member the mod looks up by reflection is found, the session check reads false / true / false, and all 35 Harmony patch classes apply. Coop patches 3,122 game methods. This mod patches 9 of them too (volunteers and the recruitment screen, garrison recruitment, rebellions, prisoner ransom value, party size ratio, the escape menu), and no prefix of ours on them can skip the original method, which would also skip Coop's changes inside it. |
| Build 6f4368e (readable partner-policy labels): 3 in-game days plus 1 field battle | Passed: 0 errors, all 35 Harmony patch classes applied, the battle won, no exceptions in the game's log; a settings.ini written with the old label (`RelationBased`) was read without a warning |
| Final build, staged for the Workshop (b92e4b0: Coop hooks patched whenever Coop is loaded, log name from Coop being enabled): 3 in-game days plus 1 field battle, without Coop | Passed: 0 errors and 0 warnings in the mod's log, all 35 Harmony patch classes applied, the battle won with 0 mission errors, no exceptions in the game's log |
| The same build with Coop v0.1.8 loaded and no session, as each player's game stands before hosting or joining (`tools\autotest.ps1 -WithCoop`): 1 in-game day, then 3 days plus 1 field battle | Passed both: 0 errors and 0 warnings in `ScarcityAndSteel_client.log`, role local with Coop enabled, all 35 Harmony patch classes applied through Coop's copy of 0Harmony, the battle won with 0 mission errors and all four mission logics attached, no exceptions in the game's log. Coop applies its game patches only when a session starts, so this covers running alongside Coop, not Coop's patches (checked outside the game, rows above). |
| Battles in a live mission | The soak's 3 battles against looters (341 men against 256, lancers included) were all won, with 0 errors in the missions; the ammunition, cavalry, control-group and tactics mission logics were attached. How armour, charges, cavalry AI and battle plans look in play is still to be checked by eye. |
| 1.1.0: the staged build's patches outside the game (`tools/dev/check-patches.ps1`, without and with `-CoopBin` pointing at Coop v0.1.8 as installed; 2026-12-09) | Passed: 52 Harmony patch classes, 0 failed. Without Coop's folder 45 apply and the 7 Coop-only ones are skipped; with it all 52 apply. The Coop-only ones bind to `ServerChatHandler.RouteMessage`, `ChatService.Initialize`, `ChatService.Receive` (two classes: the chat tags, and SnsNet's lines), `ChatVM.ActionSend`, `TroopRosterInterface.HandleOnRecruitmentDone` and, new, `HeroRegistry.OnClientCreated` (30 recruit slots for notables Coop creates on a player's game). |
| 1.1.0: Coop v0.1.8 outside the game (`tools/dev/check-coop.ps1`, the same day) | Every Coop member the mod looks up is found, the session check reads false / true / false, and all 52 patch classes apply. Coop patches 3,122 game methods. This mod patches 12 of them too: the 9 of 1.0.0 (volunteers and the recruitment screen, garrison recruitment, rebellions, prisoner ransom value, party size ratio, the escape menu) and, new, `MakePeaceAction.ApplyInternal` (the war ledger's read-only prefix; Coop has a prefix and a postfix there), `BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical` (our postfix runs on the result of Coop's prefix) and `ViewDataTrackerCampaignBehavior.OnHeroLevelledUp` (the level-up alert). RESULT PASS: no prefix of ours on a shared method can skip it. The first run failed on the level-up alert, whose prefix skipped the game's method for the player's own character; it now lets the method run and puts the alert flag back afterwards, so Coop's postfix and the game's code always run. |
| 1.1.0 in game: automated soaks of the merged build, also with Coop loaded (`-WithCoop`) | Passed. Without Coop (2026-12-09, before the last three fixes): 15 days with `-UiShots`, then 90 days; 0 errors, all 52 Harmony patch classes applied. The final build with Coop v0.1.8 loaded and no session: 45 days plus 1 field battle, 0 errors and 0 warnings in `ScarcityAndSteel_client.log`, all 52 patch classes applied through Coop's 0Harmony, the battle won with 0 mission errors and all five mission logics attached, no exceptions in the game's log. Coop applies its game patches only when a session starts, so Coop's patches working together with ours are still untested. |
| 1.1.1 (the culture setting renamed, DECISIONS TW4): 1 day with Coop loaded, then setup `--check` on the development PC | Passed: 0 errors, all 52 patch classes applied, culture off the map's names, and the one expected warning for the old key in settings.ini. Setup reports the PC ready: Coop v0.1.8's 88 files and the mod's 24 files (build 514986e6) match. |
| 1.2.0: perk texts on the skill tree's cards, second perks of a tier and the party screen's *Control groups* button | Unit tests of the price, the pool payment, the request tag and its checks, the card height estimate and the settings pass (1,177 tests). Not used in game yet: the card layout, scrolling, tooltips, the button's place and click-through, and the co-op round trip of a second perk. |
| 1.3.0: horse crashes, the player's cleave, the march fixes and the battle logics' setup (DECISIONS S11) | Unit tests (1,425). Automated battles on 2026-12-10, 3 without Coop and 3 with Coop v0.1.8 loaded and no session (341 men with 194 horses against 256 looters): all won, 0 errors, all 56 patch classes applied. In every battle the control-group presets put the crossbowmen in group 5 and the lancers in group 8, and a forced worst-case crash at 17.1 m/s took a horse from 235 to 208 hit points and put its rider on foot. The run with Coop used the final obstacle probe (objects only, 2.5 m): 2, 0 and 2 crashes of the battles' own, every thrown rider on foot. The test lets every agent cleave, since the player's agent is AI-controlled there: 67 to 123 second men per battle. check-patches 56 of 56 with Coop's folder; check-coop PASS (13 methods shared with Coop). Not used in game yet: the player's own cleave, a crash the player rides, the full-gallop speed, the lord's hall and every co-op path (march, take-back, join clan). |
| 1.3.1: battle-ready troops (`tactics.troop_wake`, DECISIONS AT29-AT30) | Unit tests (1,442). Automated battles on 2026-12-10. The new squad test (four Sellswords and the player against ten looters, shield wall, then Charge, from both sides, 6 battles): before the fix, Sellswords left unalerted after deployment behaved as reported (no javelins, no hits after the Charge; 2 of 2 FAILED); with it, each such squad was woken 1.0 s after deployment and fought, and all 6 squad tests passed. 3 large battles with Coop v0.1.8 loaded and no session: every soldier battle-ready at every check (nothing to wake), control groups and the forced crash PASS in every battle, 0 errors. check-patches 56 of 56 with Coop's folder; check-coop PASS (13 methods shared with Coop). Not used in game yet: the reported case itself (a co-op battle with tavern Sellswords) and a co-op client's own troops. |
| 1.4.0: arrow logistics removed (DECISIONS AT31) and the arena's tournament panel (TW11-TW13) | Unit tests (1,335). Automated runs on 2026-12-10, 1 in-game day each: with `-UiShots` and 2 battles, and with Coop v0.1.8 loaded, no session and 3 battles. Both passed with 0 errors and all 53 patch classes applied. Logistics: the test put 17 Ammunition Supplies into the main party, a town's market and stash and a lord's party, as an older save would hold them, and the sweep a load runs took all 17 out; none were anywhere at the end of the run. In all 5 battles every soldier with arrows, bolts or throwing weapons (419 each time) started with a full quiver; a crossbow's loaded bolt counts, since the base game loads crossbows at spawn. Arena: the panel showed beside the arena's menu with no popup and took only the mouse. It stepped aside for the tournament leaderboard and the encyclopedia and came back after each. Two towns were tracked at once, then untracked; *Hide*, the *Tournaments elsewhere* option and *Back to town center* with the list up all worked. The screenshots show the panel clear of the map's town names. check-patches 53 of 53 with Coop's folder; check-coop PASS (12 methods shared with Coop). Setup `--check`: Coop's 88 files and the mod's 26 match. Not used in game yet: the panel by hand, alone or in co-op, and loading a real 1.3.x save that holds supplies. |
| 1.5.0: javelins against horses and shields, auto-resolve armour, companions (limit and XP), every start unlocked, looters, tournaments (bets, prizes, co-op duels), trade tips, and saves (DECISIONS S12-S13) | Unit tests (1,443). Outside the game: check-patches 63 of 63 with Coop's folder; check-coop PASS (12 methods shared with Coop). The save repair, with the game's own save library on the user's saves (read only): the string table is the only unreadable archive of about 111,000, and afterwards the game's `LoadContext.LoadString` reads all 9,885 strings back exactly; on 6,000 readable archives the rebuilt folders and entries equal the game's. Automated runs on 2026-12-11 (final mod build 5e2802c5): a copy of the user's day-177 co-op save hosted on a Coop server (unlisted, `/coopvisibility None`) for 3 in-game days: PASS, 0 errors; the repair read the 196,460-byte text, and the in-memory saves at the start and end read in full with only the refill timers in pieces (the longest string 27,527 bytes). Fresh campaigns: `-UiShots` with 2 battles PASS and Coop v0.1.8 loaded, 1 day, PASS, both 0 errors; after one day the refill timers already needed pieces. In every run the tournament duel draw (eight matches of two with the two players in match one; with one player the game's own draw) and the retired-ammunition sweep passed, and the save folder was unchanged. Trade tips: shown on a market's trade screen, mouse only, out of the way of an item's tooltip and back, Hide and Show, every figure at Trade 150, gone with the screen; the screenshots show it above the market's centre. Not used in game yet: a real co-op tournament (the duel, the three prizes, the bets screen), hiring past the old companion limit, javelins and shields in a battle the player watches, the looters' paths over weeks, auto-resolve outcomes, the new-campaign screen's starts, companion XP, and every co-op path. |
| 1.6.0: co-op sieges, spears first, veteran cohesion, the whole armour curve in auto-resolve, crashes in tournaments, rarer mercenaries, and a crash fix in the looter rules (DECISIONS AT34-AT36, CV21, RE43, CO31-CO32, CA18) | Unit tests (1,474). Outside the game: check-patches 68 of 68 with Coop's folder; check-coop PASS (13 methods shared with Coop). Automated runs on 2026-12-12 and 2026-12-13 on fresh campaigns with 4 battles each (odd battles steered, even ones only counted, AT35-AT36): spears first held the sidearm in 0% of the looks where the rule allowed only the polearm, against 17-27% when counted (18 battles); veterans steered by the final cohesion rule were isolated in 10.2% of their moving looks against 13.3% (10 battles; modest and varying); the forced horse crash passed in every battle. Three of the first five runs crashed in the engine's map path query (`TaleWorlds.Native.dll` offset 0x4fd478); the dumps and the game's code traced it to the looter rules' point search from off the walkable map, a bug since 1.5.0 (CA18). With the fix: 5 days and 4 battles PASS (152 such searches refused), and a copy of the user's co-op save *PreDef* hosted on a Coop server (unlisted, `/coopvisibility None`) for 3 in-game days PASS: 0 errors, 68 patch classes, the two expected warnings for the renamed keys, the co-op siege hooks installed in the right order around Coop's, 45 off-map searches refused (the first a second after time started), and the save folder unchanged; a last run of 1 day and 2 battles on the final build PASS (80 refused). Not used in game yet: a siege defended by two players (the break-in during an assault relies on Coop taking the player into the running battle), a player's own tournament crash, and how spears first and cohesion look by eye. |
| 1.7.0: sieges left to the game's AI, defenders' ammunition by wall level, gentler hand stones, the co-op reserve repair (DECISIONS AT37, SG7, SG8, CO33) | Unit tests (1,541). Outside the game: check-patches 70 of 70 with Coop's folder; check-coop PASS (15 methods shared with Coop, none skippable by a prefix of ours). Automated runs on 2026-12-13 on fresh campaigns with the new siege battle (an assault on Danustica, walls level 2, led by the player with command handed to the AI; war declared for it and peace made again): defenders' ammunition x6 (a stone pile 12 -> 72, 8 engines 160 -> 960, defenders' quivers topped up), veteran cohesion off and spears first with no forced weapon change in the siege, the stray-spawn check PASS in field battle and siege, the game's splash for a pile stone landing on one of six men cut to 1 other hurt (5 in reach, 4 spared), the siege watch silent at its final threshold, 0 errors. The first stray-spawn repair (moving soldiers found standing at the corner) never acted: the engine moves a soldier built there at once, some 700 and 1,300 m away, so the place is now set before the build. Stones launched with the siege engines' call made no splash among men, so the hand-stone check calls the game's splash directly. A copy of the user's co-op save *PreDef* hosted on a Coop server (unlisted, `/coopvisibility None`) for 2 in-game days: PASS, 0 errors, 70 patch classes applied with Coop, the two expected warnings for the keys renamed in 1.6.0, the co-op siege hooks in order around Coop's, the save folder unchanged. Graphics lowered for each run and put back afterwards. Not tried with two players. |
| 1.7.1: AI soldiers leave items on the ground in co-op battles (DECISIONS CO34); crash report 1.0.1 | Unit tests (1,587). Outside the game: check-patches 70 of 70 with Coop's folder; check-coop PASS (15 methods shared with Coop, none skippable by a prefix of ours; the guard adds no patch). Automated run on 2026-12-13 on a fresh campaign, the guard forced on as in co-op for field battles 1 and 3 and the siege assault: 598, 598 and 937 AI soldiers switched off when built and 0 pickups afterwards, while the unguarded field battles 2 and 4 had 240 and 310 AI pickups; in the siege the defenders still took stones and fire pots from the piles, and it ended as 1.7.0's five test sieges did (the attackers beaten by 646 defenders, mission time 369 s against 231-427 s); siege ammunition, hand stones and stray spawns PASS; 1 in-game day; RESULT PASS, 0 errors. Setup `--check`: Coop's 88 files and the mod's 27 match (mod build a8a39bbd). The crash itself cannot be reproduced on one PC: not yet played in co-op. |
| 1.7.2: the main-menu settings apply to every campaign this PC plays or hosts; the settings hotkey in the main menu and on campaign screens (DECISIONS S14) | Unit tests (1,592). Outside the game: check-patches 70 of 70 with Coop's folder; check-coop PASS (15 methods shared with Coop; no new patch). Automated runs on 2026-12-13 on copies of the user's day-297 co-op save (`saveauto2`, made with 1.7.1), 1 in-game day each: loaded in single-player, and hosted on a Coop server (unlisted, `/coopvisibility none`). Both replaced the save's copy of the settings with the main-menu settings (fingerprint 0096749e20) and logged the 9 values that differed; the settings window showed the new texts and no "Save as defaults" (`-UiShots`); RESULT PASS, 0 errors, both; the save folder unchanged. Not tested: a player joining (the host's settings reaching a client), and Ctrl+F10 or the Esc entry used by hand. |
| 1.7.3: new defaults: siege assault defenders x1.25 health and x1.1 damage (DECISIONS SG9), workshops x10 (RE44) | Defaults only; no code path changed. Unit tests updated for the new defaults. Not run in the game: the user tests it in play. |
| 1.7.4: battle cost cut (DECISIONS PF1-PF4) and RTS Camera with its Command System built in (RT1-RT7) | Unit tests (1,617). Outside the game: check-patches 71 of 71 mod classes and 59 RTS patches (the 2 for The Old Realms skipped); check-coop PASS (15 methods shared with Coop, none skippable by a prefix of ours; with Coop loaded the 2 RTS prefixes that could skip one are left out, RT6). In game on 2026-12-14: the RTS check in a field battle passed in single-player and with Coop v0.1.8 loaded, no session (the free camera, an order from it reaching all 6 formations, then the character killed: a troop stood in under AI control and all 5 formations with men stayed the player's and took orders, 8 s later too), alongside the control-group, horse-crash and stray-spawn checks; RESULT PASS, 0 errors, both. Measured battles at 800 and 1000: LAG.md. Loading a 1.7.3 save was not tried in the game (the user playtests next); 1.7.4 adds no save data, so 1.7.3 saves should load. Not played with two players: the RTS camera in co-op, going down mid-battle in co-op, and a co-op battle's frame rate are in PLAYTEST.md (1.7.4). Follow Me with the RTS camera is not covered by the autotest. |
| 1.7.5: mercenary players keep what they take (DECISIONS SG10) | Unit tests (1,624). Outside the game: check-patches and check-coop PASS (all 75 mod patch classes apply; 15 methods shared with Coop, as before). In game on 2026-12-14, on a copy of the user's newest co-op save (made with 1.7.4), hosted on a Coop server (unlisted, nobody joined) for 2 in-game days: the castle their two parties had taken before the update went from the kingdom's ruler to the captor's clan 3 seconds after the campaign was ready and stayed theirs, with no vote open. A castle that a mercenary player's party then took alone was theirs at once; one taken with a lord's party in the camp went to the kingdom, whose vote gave it to a lord. These two sieges were set up and won by the test, not fought. RESULT PASS, 0 errors. Not tested: a siege won by two real players, and what each of them sees. |
| 1.7.6: lords keep running from players (DECISIONS CA19, CO35), fiefs closed to other recruiters (RE45), victory XP in co-op (SK42), the server closes itself (CO36), memory (PF5), setup for a PC from scratch (ST15-ST18) | Unit tests (1,750). Outside the game: check-patches and check-coop PASS (all 81 mod patch classes apply; 16 methods shared with Coop, the new one is `Campaign.PartiesThink`). In game on 2026-12-15, on Coop servers (unlisted, nobody joined) with copies of the user's newest save: an army of 1,124 men sent at 56 lords caught 35 as the game and Coop do it and none with the mod. In a fresh single-player campaign the game alone let 12 of 36 lords be caught, the mod none of 36. Recruiting, through the game's own methods: lords of the same realm and of another one, and a caravan, recruited in the player's town and village while allowed and got nobody while denied, at all fiefs and at single ones; left to itself the campaign had 11 men recruited there in 2 days allowed and none in 2 days denied; requests from strangers were refused. Victory XP: the same for losses recorded as Coop does it for fought battles and as the game counts its own. The server's closing: it stayed while a player (simulated) was connected, called the countdown off when one came back, then saved through Coop and quit 32 s after the last one left; that save loaded on a new server with the same parties, garrisons and both players. The panel was pressed in a campaign with Coop loaded but no session: only on the Fiefs page, all fiefs and single ones, a castle's villages, gone with the page. Memory: after a campaign was left for the menu nothing of the mod led to it any more (1,540 static fields followed). Not tested: two real players, the buttons pressed in a player's co-op game. |
| 1.8.0: Coop v0.1.9 (DECISIONS CO37), the automated co-op player (CO38), CO32 and TW14 repaired, the pickup guard in hideouts and halls (CO34) | Unit tests (1,750). Outside the game: check-patches and check-coop PASS on v0.1.8 and v0.1.9 (81 patch classes; 16 and 17 shared methods, none skippable by a prefix of ours). In game on 2026-12-15 on v0.1.9, on copies of the user's newest co-op save (made with 1.7.5 on v0.1.8): a server for 4 days with the recruiting, capture and victory checks; `-Join`: a player's game and the server agree on settings, clock, men, place and number of parties at five points over 2 days, a co-op battle of 1,006 soldiers is won with 0 errors, the besiegers stay free while the player waits inside a besieged castle, and Coop's menu names three prizes; `-Chase`: 36 of 56 lords caught as Coop does it, none with the mod; `-CloseServer` on a save of a v0.1.9 server, which loads with the same parties, men and garrisons; `-UiShots -Leaks` with Coop loaded: every window opens, the settings window lies above Coop's news card in the main menu, and nothing of the mod holds on to a campaign that was left. The `-Join` run was repeated with the released build. All passed with 0 errors. Going back: a campaign saved by 1.8.0 on v0.1.9 ran two days in 1.7.6 on v0.1.8, and 1.8.0's `-Join` run passes on v0.1.8 with a save of a v0.1.9 server. |
| 1.9.0: Middle-earth beside TAOM v2.0.42.3 (DECISIONS ME1-ME17), the co-op repairs CO39-CO44 | Unit tests (1,965). Outside the game: check-patches 100 patch classes (81 applied; 19 skipped, all for TAOM or for the tests; 0 failed) and the RTS camera's 59; check-coop PASS (17 shared methods, none skippable). In game, mostly at Extra Fast Forward (`-Speed 8`): Middle-earth alone for 160 days (0 errors, the war balanced as with TAOM alone), TAOM alone for 100 days; hosted runs with the server and a player's game on one PC from the start, from day 160 and from closed saves (every join check passed after CO44); six battles between peoples with and without the mod (ME17); a hosted Calradia campaign for 10 days (every join check passed). The release exes: the scripted setup tests passed (Calradia 67 of 67 checks, Middle-earth 66 of 66), and on the development PC both setups' `--check` found Steam, Bannerlord v1.5.7, Coop v0.1.9 (91 files), TAOM v2.0.42.3 (4,544 files as its makers published them) and TAOM.CoopCompat in order. Two people playing together in Middle-earth: untested. |
| 1.10.0: Middle-earth's simpler recruiting, allow lists, no government, conquests at once (DECISIONS ME18-ME21); forced recruits over a year in both worlds (RE46, CO45) | Unit tests (2,001). Outside the game: check-patches 103 patch classes (71 applied; 32 skipped, all for Coop, TAOM or the tests; 0 failed) and the RTS camera's 59; check-coop PASS (19 shared methods, none skippable). In game at Extra Fast Forward, Coop loaded: Middle-earth for 15 days (no recruit against the rule in 8,563; the two errors found were fixed) and again for 3 days (0 errors, a conquest converted within the hour with its recruits); Calradia for 3 days (0 errors, the recruiting checks as before, forced recruits 28, 3, 28). A hosted game and two people together: untested. |
| 1.10.1: the server's log says why a player's battle list is empty (DECISIONS CO46) | Unit tests (2,005). Outside the game: check-patches 106 patch classes (87 applied; 19 skipped, all for TAOM or the tests; 0 failed) and the RTS camera's; check-coop PASS (the new lookup of Coop's option for wounded players found; 21 shared methods, none skippable). In game at Extra Fast Forward, a hosted Middle-earth game on a copy of the user's autosave, 11 looters attacking the joined player: the check's lines on the server (2 of 2 when the party came into the battle and when Coop readied it, 1 of 2 after the fight), 0 errors there; the player's game failed only the two test steps this save always fails (no man left for the RTS takeover, no lord free for the siege step). Two people together: untested. |
| 1.10.2: no crash between tournament matches (DECISIONS RT8) | Unit tests (2,005; none new: the fault is inside the engine). Outside the game: check-patches 106 patch classes (87 applied; 19 skipped, all for TAOM or the tests; 0 failed) and the RTS camera's 59; check-coop PASS (21 shared methods, none skippable). In game at Extra Fast Forward, a hosted Calradia game on a copy of a co-op save, its joined player in a tournament (`-Join -Tournament`): before the fix the player's game crashed twice at the end of a match, as the reported game did; with it the tournament ran to its end (5 matches, 4 of them the player's, the View Character key pressed 646 times between matches), PASS on both games, 0 errors, and the RTS camera asked the engine about none of the 39 fighters cleared without a body. A single-player field battle with the RTS check: PASS, 0 errors. Two people together: untested. |
| 1.11.0: food for the fiefs, names and faces, the Merchant's Guild, promoted soldiers (DECISIONS FD6-FD8, CH1-CH3, MG1-MG6, PR1-PR6) | Unit tests (2,057). Outside the game: check-patches 107 patch classes (88 applied; 19 skipped, all for TAOM or the tests; 0 failed) and the RTS camera's 59; check-coop PASS (21 shared methods, none skippable). In game with `-Additions`: sandbox, story campaign (`-Story`) and a loaded save PASS, 0 errors. Hosted on a copy of the user's co-op save with one automated player: 18 of 18 feature checks (food given, name and faces, a Guild purchase, a promotion after a battle), the same in both games, and all of it still there after the server's save was hosted again (PASS). A starving town of that save fed itself from its market over 10 days: stores 0 to 300, wounded 538 to 333, approval 11 to 33. 1.10.2 loads and plays a save with the Guild in it. On this save the test finds the player's party 2 to 16 units apart in the two games after its first walk; the released 1.10.2 does the same there. One of seven break-ins into a besieged town ended inside without a menu, not seen again in two repeats at the same town. In Middle-earth, single-player: food, names, faces and a promotion PASS (no Guild there). Promotions ran with 4 kills instead of 10. Two people together: untested. |
| 1.12.0: companions and family take their perks by themselves (DECISIONS SK44-SK46) | Unit tests (2,074), check-patches (107 classes, 0 failed), check-coop PASS; no new patch. Hosted on a copy of the user's co-op save with one automated player: all 51 companions and family members of both clans have both perks of every tier they reach in both games (about 8,300 added at the load), levels bought by hand bring theirs free, a companion earns 85% of before; 21 of 21 feature checks, PASS on both games, and all of it still there after hosting the written save again. Middle-earth single-player PASS. Two people together: untested. |
| 1.12.1: no crash when a horse leaves before its rider is seen (DECISIONS CO47) | Unit tests (2,074), check-patches (108 classes, 0 failed, with and without Coop), check-coop PASS (`Agent.FadeOut` is not among the 21 shared methods). In game, `-Newborns`: with the guard off the engine crashes at the first horseman, at the address of the user's crash; with it on 1,500 horsemen in eight ways pass at the lowest and at the user's graphics (780 and 792 caught), and 1,500 of the crashing kind alone (254 caught). Hosted on a copy of the user's save with one automated player: a battle of 1,815 against 256 and every join check, PASS on both games; the guard caught nobody there, as the battle stayed far below 2,000. A real co-op battle at the limit, two people: untested. |
| 1.12.2: characters stand again in the inventory and party screens (DECISIONS CO48) | Unit tests (2,074), check-patches (108 classes, 0 failed), check-coop PASS. Single-player with screenshots of the party and trade screens: the hero lies flat with 1.12.1, stands with the mod's features off, and stands with 1.12.2; the same run repeated `-Newborns` (1,500 horsemen), PASS, no crash. Co-op on a copy of the user's save of 29 December 16:40: hosted, joined, one battle, PASS on both games, no warning about animations. Not looked at: the inventory in co-op, Middle-earth, two people together |
| 1.13.0: AI lords, garrisons, sieges, horse archers, skill cap (DECISIONS SK47-SK49, CA20-CA26, SG11-SG13, AT38, AT39) | Unit tests (2,120), check-patches (118 classes, 0 failed), check-coop PASS (22 shared methods, none skipped). **Map:** ten days on a Coop server on a copy of the user's save: lords' men 14,695 to 25,836, garrisons 47,777 to 37,221; with the new features off 15,262 and 48,324. The strongest realm's army has 15 lords with 4,464 men (none before), two others 2,289 and 2,514. 30 days in a new campaign: 7 sieges and several raids given up before a stronger enemy came, 0 errors; a day takes as long as before. **Sieges:** an early build crashed in a test assault (SG13); none of the 18 assaults since did. A gate the attackers open is shut after 3-4.5 s, before never. Ladders are thrown down 60-200 times in a big assault instead of 13-38; one stands 5-8 s before the first push (4-18 s before). **Horse archers:** 250 against 250, enemy riders within 10 m of them 34% of the time instead of 42% when attacking, 17% instead of 35% when defending (6 battles with, 6 without; single battles differ a lot); about as many enemies felled (51 and 47 a battle when attacking), and their own losses are no lower. **Co-op:** hosted on the same copy with one automated player: every join check, a battle of 856, two days, PASS on both games. Two people together: untested. |
| 1.14.0: the Chronicle of Calradia (DECISIONS LG1-LG9) | Unit tests (2,161), check-patches (118 classes, 0 failed), check-coop PASS (22 shared methods, none skipped); no new patch. In game with `-Legends`: every page of the book opened, photographed and filled; a copy kept; the new year celebrated; the title card in every test battle. Single-player and a Coop server on a copy of the user's save: PASS, 0 errors. Hosted with one automated player: three short runs with battles, and two of 75 days over a year's turn; both games agreed in all looks at the world (76 in the first), the server had 0 errors and closed the year, and the player's game knew the new year at once (it had the Kingdom screen open, so the celebration waited, as it should). The player's game failed test steps that have nothing to do with the book: its first walk after joining (the same with 1.12.2 and with the mod's features off), and town steps after 75 days without anybody answering its windows. Two people together: untested. |
| 1.15.0: the Ashen Host (DECISIONS AH1-AH19) | Unit tests (2,180), check-patches (118 classes, 0 failed), check-coop PASS; no new patch. In game with `-Ashen`: the landing, the fires, the War Table, the beacons, a captain and the warlord beaten in battle, the horn, the Heart, the relics, the Host broken and its places given back, in eleven single-player runs, most with two battles; its town stormed twice; 0 errors. A Coop server on a copy of the user's newest save for 60 days with the Host ashore: 0 errors, no peace with it, 9 places taken in 48 days with about 3,000 of 22,000 soldiers. Hosted with one automated player on copies of the campaign, from the landing to its end, and again from a save made while it was ashore: PASS on both sides, the same world in both games. On the newest save the hosted landing worked, but the party still ignored its first clicks (as in 1.14.0, without the mod's features too), so no battle was fought there. The same save opens in Coop without the mod. 800 soldiers against the Host: 174 and 184 fps, 198 and 199 in ordinary battles, 0.0% of frames slower than 30 fps (lowest graphics). Not tested: two people together. |
| 1.15.1: horse archers as before 1.13.0 (DECISIONS AT40) | Unit tests (2,170), check-patches (116 classes, 0 failed), check-coop PASS (97 classes, 22 shared methods, none skipped). Two battles of 250 Khuzaits against 250 Vlandians: an enemy rider within 10 m of the horse archers 35% and 38% of the time, as with the feature off in 1.13.0 (23-55%). Hosted on a copy of the user's save with one automated player: a battle of 856 soldiers, a day, PASS on both games, 0 errors. Two people together: untested. |
| 1.16.0: captured nobles, idle archers, the travelling Guild, banners (DECISIONS RE47, AT41, MG7, MG8) | Unit tests (2,202), check-patches (121 classes, 0 failed), check-coop PASS (102 classes, 24 shared methods, none skipped). Nobles (`-Nobles`): on a Coop server with a copy of the user's save two players beat four lords, one with nothing counted for them: two nobles each. Hosted with one automated player: six lords captured in a real battle, one told so and five never answered; all six were that player's prisoners once their game had left the battles' screens. Archers (`-BattleSides`, 1,000 Battanians and 2,200 Khuzaits, twice): idle with an enemy within 60 m and within 8 m, 25% and 19% before, 0.5% and 0.1% after (13,940 shots instead of 11,717); sides swapped, 10% and 1% before, 0.5% and 0.1% after (13,369 instead of 12,600); 0.13 ms a check. Guild (`-Additions`): camp and caravan photographed, a party that rode after it on the road got there and bought; the same place in both games when hosted. 40 days on a Coop server with a copy of the save, played by the AI alone: 0 errors, 57 battles with captured nobles, lord parties 142 to 158, prisoners held 2,255 to 2,246. Two people together: one session of the user's of about 100 minutes, no error in the host's logs; a siege they defended gave 7 nobles, 4 and 3; the archers and the Guild not yet reported on. |
| 1.17.0: War Sails (DECISIONS WS1-WS6, AH20) | Unit tests (2,205), check-patches (121 classes, 0 failed), check-coop PASS (102 classes, 24 shared methods, none skipped; Coop's naval code included). All with the DLC really loaded, 0 errors in every run. Single-player: five days on land, sea battles of three ships a side, and the Ashen Host twice: the first landed on the Nords' island with no ships (fixed, AH20); the second landed on the mainland and held four places after 15 days. The War Table paints the larger map. With Coop loaded: two sea battles and 15 days; the AI passed over 56 places it can't reach by land. A Coop server hosted that campaign for two days. Hosted with one automated player on the same PC: a battle on land with 597 soldiers and a battle at sea, free camera and ship orders included; both games PASS, the server saved and closed by itself. Without the DLC: five days and a battle, 0 errors. In the sea battle the test put both parties on the water itself, so sailing out of a port in co-op is untested. Also untested: two people together, landings from the sea, storms, the full `test-setup.ps1` (its War Sails checks pass on their own) |
| Saving and loading a campaign with the mod, and removing it from a save (1.1.0 adds `sns_gov_v1`, `sns_food_v1`, `sns_war_v1`, `sns_ammo_debt_v1`, `sns_ammo_start_players_v1` and 30 recruit slots in the game's own data) | Loading: a copy of a day-177 co-op save, on a Coop server (1.5.0). Saving: since 1.5.0 every automated run saves the campaign to memory at its start and end and checks that the game could read every archive of the result. 1.7.6: the save a closing Coop server wrote was loaded on a new server and held the same campaign. Removing the mod from a save is untested. Not testing saves let the 1.2.0-1.4.0 save bug through (DECISIONS S12) |
| Settings screen, skill tree, Governance window, the 30-slot recruitment screen and control-group editor | Not used in game yet. The automated test opens the Governance window, the skill tree, the settings window, the control-group editor and the recruitment screen for screenshots (`-UiShots`); their buttons, sliders and tooltips are untested, and so are the hotkeys pressed by hand. In the user's co-op game (as a client) on 2026-12-13 neither the Esc entry nor Ctrl+F10 opened the settings, and the logs did not say why; 1.7.2 logs it ("[settings-ui] ...") |
| Co-op (two players), including everything sent over Coop's chat: recruiting rights between players, skill tree requests and perk picks, and SnsNet (tax sliders, the noble tax, food decrees, the Governance window's numbers from the host) | SnsNet itself works in a session: the automated co-op player gets the war ledger from the server in 0.8 s and closes and opens its fiefs to other recruiters there (1.8.0). The rest is not tested ([PLAYTEST.md](PLAYTEST.md#new-in-110)) |

What 1.0.0's 30-day soak showed about the campaign (start → day 30): lord parties 200 → 173, troops in lord parties
23,265 → 11,893, garrisons 21,014 → 19,447 troops, volunteers waiting at notables 1,803 → 1,296. Kingdoms formed 4
armies (43 lord parties in armies), and 12 towns and castles changed owner, 6 of them by siege. Attrition is steep
by design, because AI lords get no free troops. Whether it is too steep for a long campaign is a playtest question.

## Requirements

- **Game:** Mount & Blade II: Bannerlord **v1.5.7** (Steam) on every machine.
- **Coop:** Bannerlord Coop **v0.1.9** (since 1.8.0; v0.1.8 before), needed only for co-op. Everybody in a session
  needs the same Coop version. The [co-op setup](README.md#co-op-setup) installs v0.1.9 from the Coop team's GitHub
  release, whatever Steam serves; [PLAYTEST.md](PLAYTEST.md#before-the-session) also says how to do it by hand.
- **Official modules only.** Required: Native, SandBoxCore and Sandbox. Optional: StoryMode and CustomBattle. The mod
  doesn't use ButterLib, UIExtenderEx or MCM. Coop itself recommends running no other mods, and so do we.
- **War Sails** (NavalDLC v1.3.7) may be on or off since 1.17.0, but the same for everybody: Coop compares the module
  lists, and a campaign can't gain or lose it later. Setup turns it on when it is installed; W switches it (DECISIONS WS3).
- **Turn off** Fast Mode (FastMode), which Coop refuses. Birth and Aging Options (BirthAndDeath), which v0.1.8 refused, may
  be on or off in v0.1.9. Setup starts the game without both.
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
  its skill pools unspent and its settings read-only. The check was verified outside the game against Coop's
  GameInterface.dll (v0.1.7 to v0.1.9: no session reads false, an active session true) and, since 1.8.0, in a live session. For pure
  single-player play, switching Coop off is still recommended. Coop applies its game patches only when you
  host or join, and keeps them until the game closes. A campaign started before that plays normally (the automated
  test with Coop loaded passed), but one started after a co-op session runs under Coop's patches, so restart the
  game first.

## Middle-earth (since 1.9.0)

With *Tales from the Age of Men* (TAOM) **v2.0.42.3** the same mod plays in Middle-earth. Which features stay, change or give
way to TAOM's is in [docs/features/middle-earth.md](docs/features/middle-earth.md). What the other pages here say about where
a feature runs and how it reaches both players holds there too. In addition:

- **Same files on both PCs.** Both need the same version of TAOM and of `TAOM.CoopCompat`, and the modules in this order:
  `TAOM.Dependencies, Native, SandBoxCore, Sandbox, StoryMode, CustomBattle, TAOM_Map, LOTRLOME_Armory, TAOM, Coop,
  TAOM.CoopCompat, ScarcityAndSteel`. The Middle-earth setup sees to all of it. `TAOM.CoopCompat` compares TAOM's version, its
  settings and the module order when a player joins, and says so in the game if they differ.
- **One Harmony.** TAOM brings a build of Harmony of its own and loads first, so this mod and Coop use that one.
- **TAOM's own systems.** On the server TAOM runs whole. On the players' games its rules for war, fiefs and money stand down,
  and `TAOM.CoopCompat` sends them the War of the Ring's momentum, careers, trade and elections for fiefs.
- **Castles have recruits** in TAOM. Coop itself only sends changes in towns and villages; this mod sends a castle's with the
  message Coop uses for those (`CoopRecruitSlots`).
- **Memory.** Each copy of the game takes about 7 GB, and the server up to 8 GB while it saves. The host's PC runs both, so it
  should have 32 GB.
- **Recruiting rights (1.10.0, DECISIONS ME18).** One rule for everybody, asked the same way on every machine as in Calradia;
  the realms, clans and lords a player allows travel as SnsNet requests (`recruit.allow`, key `K|`, `C|` or `H|` and the id,
  value `allow` or `deny`), taken only from the leader of the clan whose list it is, and are read back with the query of the
  same name. Saved as `sns_recruit_allowed_v1`, in Middle-earth only.
- **Conquests (1.10.0, DECISIONS ME21).** On the server, the hour after the fighting at a conquered town or castle is over,
  this mod has TAOM convert it at once: it calls TAOM's own daily check, found by name, with TAOM's wait already passed. The
  players' games get the new culture, notables and recruits as they get every conversion, from the server (Coop's sync of
  what TAOM changes, and this mod's recruit slots; TAOM.CoopCompat sends nothing of its own for it); not yet seen in a hosted
  game with this timing. Nothing is saved:
  a fief conquered just before a save converts at TAOM's own time after loading.
- **A game without TAOM is untouched:** the mod's Middle-earth parts only install themselves when TAOM is loaded.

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
  from the server when it joins; a deterministic replay; Coop's chat; or the mod's requests and queries over that
  chat (SnsNet, see [Requests and the host's numbers](#requests-and-the-hosts-numbers-snsnet)).
- **Save safety:** what is stored and under which key, and what happens if the mod is removed mid-campaign. The mod
  stores only plain strings and primitives under versioned keys, with no custom save types, so a save made with it
  still loads without it.
- **Co-op risk:** low, medium or high, and why.

## Summary

| Feature | Settings | Where it runs | Both players get the same state through | Saved | Co-op risk |
|---|---|---|---|---|---|
| Settings and fingerprint | all | every machine | the host's `settings.ini`, which the server runs the campaign with and sends in the campaign each player joins (S14) | `settings.ini`; a copy in `sns_settings_v1` | Low |
| Long saved text in pieces; saves it broke load again (1.5.0) | – | every machine that loads or saves | the save | `<key>#parts`, `<key>#1`... | Low |
| Requests and the host's numbers (SnsNet) | – | players' games; checked and answered on authority | Coop's chat (hidden lines) | – | Medium |
| 1 30 recruit slots per notable | `recruit.slots.*` | every machine (slot arrays); refill and AI recruiting on authority; screen local | Coop's volunteer sync (whole slot arrays, the same size everywhere) | – (the game's own slot data) | Medium |
| 1 Slow volunteer refill | `recruit.slow_refill.*` | authority (daily-update prefix and the volunteer model's answer); single-player hint local | Coop's volunteer sync (the refills are the game's own slot writes) | `sns_refill_due_v1` | Low |
| 1 No AI troop spawning | `recruit.no_spawn.enabled` | every machine and authority | Coop's roster sync | – | Low |
| 1 Tavern mercenaries: 3× the price, 5× rarer (1.6.0) | `recruit.mercenaries.*` | every machine (price); supply on authority | same price model; Coop's mercenary sync | – | Low |
| 1 Recruiting rights, premium, fee, clan tier | `recruit.rights.*` | every machine; UI local; AI and payments to lords on authority | same rule; gold via Coop | – | Medium |
| 1 Rights between the two players | `recruit.rights.partner_*` | both clients and the Coop server | Coop's direct chat, server-stamped | `sns_partner_rights_v1` | High (fails safe) |
| 1 Allow or deny lords in your fiefs (1.7.6) | `recruit.lord_access.enabled` | who may recruit: every machine asks the same rule; decided and stored on authority; buttons local | the owner's choice by SnsNet request, read back by query; the save | `sns_fief_recruiting_v1` | Medium |
| 1 Forced recruits come back over a year (1.10.0) | `recruit.forced.*` | authority (the game's consequence in single-player, Coop's outcome on the server); the menu option on every machine | the server's days by SnsNet query; Coop gives the men | `sns_forced_recruits_v1` | Medium |
| 1 Cheaper recruits in your own fiefs | `recruit.own_fief.*` | every machine (price) | same rule (ownership, clan, kingdom policies; Coop syncs policy changes) | – | Low |
| 2 Campaign AI | `ai.cohesion.*`, `ai.frontline.*`, `ai.small_party.*` | authority | Coop's sync of vanilla AI actions | – | Low |
| 2 Ransom ×5 | `captivity.ransom.*` | every machine | same model; gold via Coop | – | Low |
| 2 Slower lord escapes | `captivity.escape.*` | authority | Coop's captivity sync | – | Low |
| 2 The whole beaten army captured (1.16.0) | `captivity.capture.*` | authority | Coop's own loot and captivity sync; `captivity.done` from the player's game | – | Medium |
| 2 Looters keep away from settlements (1.5.0) | `ai.looters.*` | authority (option filter, new patrols, chase model, spawn postfix) | Coop's sync of party movement | – | Low |
| 2 Lords keep running from players (1.7.6) | `ai.fleeing.enabled` | authority (four postfixes on the game's own decision to flee) | Coop's sync of party movement | – | Low |
| 3 Arrow logistics (removed in 1.4.0) | – | authority: old supplies taken out of the world when a session starts | players get the cleared world | old `sns_ammo_*` keys left unread; item `sns_ammunition_supplies` still defined | Low |
| 4 Armour curve | `armour.*` | every machine | same settings everywhere | – | Low |
| 4 Heavy throwables break shields (1.5.0) | `armour.shield_damage.*` | every machine (attacker's machine per hit) | Coop's handling of the hit (deterministic multiplier) | – | Low |
| 4 Auto-resolve counts the armour curve (1.5.0; whole curve 1.6.0) | `armour.autoresolve.*` | authority (where battles are simulated) | Coop's sync of battle results | – | Low |
| 5 Army templates (recruiting, upgrades) | `army.templates.*` | authority | Coop's roster and volunteer sync | – | Medium |
| 5 Template recruit rarities | `army.rarity.*` | every machine (called on authority) | Coop's volunteer sync | – | Low |
| 5 Battle tactics | `tactics.*` | mission | battle sync | – | Medium |
| 5 Battle-ready troops | `tactics.troop_wake*` | mission (each game's own AI soldiers) | nothing to send (local AI state); the woken soldiers' actions through battle sync | – | Low |
| 5 Spears first (1.6.0; weights only in sieges since 1.7.0) | `tactics.spears.*` | mission (each game's own AI soldiers) | nothing to send (local AI state); the weapon in hand through battle sync | – | Low |
| 5 Veteran infantry keep together (1.6.0; field battles only since 1.7.0) | `tactics.cohesion.*` | mission (each game's own AI soldiers) | nothing to send (local speed limit); movement through battle sync | – | Low |
| 5 Archers never stand idle (1.16.0) | `tactics.archers.enabled` | mission (each game's own AI archers on foot) | nothing to send; movement and shots through the battle sync | – | Low |
| 6 Cavalry AI | `cav.gallop/lance/cycle/spread/push/follow/fear.*` | mission | battle sync | – | Medium |
| 6 Charge combat and horse damage | `cav.impact/knockdown/weight/horse_damage.*` | every machine (attacker's machine per hit) | Coop's blow transfer | – | Low |
| 6 Horse crashes (tournaments since 1.6.0) | `cav.crash.*` | mission (the rider's machine) | Coop's mount sync (dismount) and death replication | – | Medium |
| 7 Skills: learning, XP pool, level cap | `skills.*` | every machine; automatic spending on authority | Coop's hero XP and skill sync | – (vanilla data) | Low |
| 7 Skill tree and players' requests | `skills.tree.*`, `skills.pool.coop_requests` | local UI; spending and perk picks on authority (co-op: requests over Coop's chat) | Coop's hero XP, skill and perk sync | – (vanilla data) | Medium |
| 7 XP for winning | `skills.awards.*` | authority | Coop's hero XP sync | – | Low |
| 7 Cleave (the player's own character) | `skills.cleave.*` | every machine (the attacker's machine per hit) | Coop's blow transfer | – | Low |
| 7 Companion and family XP ×5 (1.5.0) | `skills.companion_xp.*` | every machine; XP gains count on authority | Coop's hero XP sync | – (vanilla data) | Low |
| 8 Party size and AI judgement | `party.size.*` | every machine and authority | same model; Coop's roster sync | – | Low |
| 8 Wages, upgrades, workshops | `economy.*` | every machine | same model; gold via Coop | – | Low |
| 8 Companion limit ×5 (1.5.0) | `party.companions.*` | every machine | same model | – | Low |
| 8 Every sandbox start unlocked (1.5.0) | `economy.starts.unlock_all` | the new-campaign screen (single-player) | nothing to share (only before a campaign exists) | – (the game's config is never written) | Low |
| 8 Control-group presets | `control_groups.*` | local UI and mission (own troops) | not shared (local files) | local files | Low |
| 9 Settlement culture | `culture.*` | every machine (replay); recruits on authority | deterministic replay | `sns_culture_v1` | Medium |
| 10 Approval, unrest and rebellion | `gov.approval.*`, `gov.rebellion.*` | every machine (loyalty model); rebellion days on authority | Coop's town sync; days by `gov.state` | `sns_gov_v1` | Low |
| 10 Fief taxes and noble tax | `gov.tax.*`, `gov.noble_tax.*` | every machine (models); rates set (SnsNet), AI rates and payments on authority | same models; gold via Coop; rates by `gov.state` | `sns_gov_v1` | Medium |
| 10 Governance window | `gov.window.*` | local UI | answers to `gov.state`, `food.state`, `war.state` | – | Low |
| 11 Villages, raids, refugees, hoarding, livestock | `food.*` | every machine (food model); daily step on authority | Coop's sync of stocks, loyalty, prosperity, hearths; `food.state` | `sns_food_v1` | Medium |
| 11 Requisition and slaughter decrees | `food.requisition*`, `food.slaughter`, `food.ai_decisions` | authority (players: SnsNet requests) | the same synced values | `sns_food_v1` | Medium |
| 11 Donating food; fiefs that eat from their market (1.11.0) | `food.donation`, `food.food_per_item`, `food.market_feed*` | authority (donations: SnsNet requests); the menu option local | Coop's sync of baggage, stores, markets and gold | – | Low |
| 12 War exhaustion, claims, Reunify | `war.exhaustion.*`, `war.claims.*`, `war.reunify.*` | every machine (exhaustion); claims on authority | synced war statistics; claims by `war.state` | `sns_war_v1` | Medium |
| 12 AI war and peace | `war.ai.*` | every machine (models); decided on authority | Coop's sync of the game's wars and peace | – | Low |
| 12 AI war goals | `ai.goals.*` | authority | Coop's sync of vanilla AI actions | – | Low |
| 12 War and peace messages | `war.messages.enabled` | local UI | `war.state` answers | – | Low |
| 13 Stronger siege defenders | `siege.defender.*` | every machine (agent build; hits on the attacker's machine) | same rule; Coop's health copy and blow transfer | – | Medium |
| 13 Siege auto-resolve at 1:2 | `siege.autoresolve.*` | authority | Coop's sync of battle results | – | Low |
| 13 Patient besieging AI | `siege.ai.*` | authority | Coop's siege sync | – | Low |
| 13 Defenders' ammunition by wall level (1.7.0) | `siege.ammo.*` | mission: piles and engines on every machine; refills on the soldier's machine | the same raise of untouched counts everywhere; Coop's pile, mangonel and equipment sync | – | Medium |
| 13 Hand-thrown stones hurt one or two men (1.7.0) | `siege.hand_stones.*` | mission: the thrower's machine (inside Coop's prefix on the same method) | Coop sends the hits the splash computed | – | Medium |
| 13 Mercenary players keep what they take (1.7.5) | `siege.mercenary_capture.enabled` | authority (who owns a capture; the one-time step for earlier captures); the capture message on machines with a player | Coop's server sends the change of owner | `sns_mercenary_capture_v1` | Medium |
| 14 A tournament in every town | `towns.tournaments.*` | authority | Coop's tournament list | – | Low |
| 14 Three tournament prizes (1.5.0) | `towns.tournament_prizes.enabled` | every machine (the set); extras added on authority | the same set computed everywhere; Coop's roster sync for the extras | – | Low |
| 14 Tournament bets ×15 (1.5.0) | `towns.tournament_bets.*` | every machine (the maximum bet, checked on Coop's server) | same rule, host's settings | – | Low |
| 14 Tournament list at the arena | `towns.arena_info.*` | local UI | Coop's tournament list (map marks per player) | – | Low |
| 14 Development on the map | `towns.development.nameplate` | local UI | synced building levels | – | Low |
| 14 Trade tips in town markets (1.5.0) | `towns.trade_panel.*` | local UI | not shared (each player's own rumours) | – | Low |
| 18 The Chronicle, names, rivals (1.14.0) | `legends.*` | authority writes, names and counts (campaign events, no patch) | queries over the mod's channel (news once a day, the book when it is opened); names through Coop's sync of renaming | `sns_legends_v1` (text); lords' names in the game's own data | Low |
| 18 Title card, new year, the book (1.14.0) | `ui.battle_card`, `ui.new_year`, `ui.hotkey_chronicle` | local UI | – | – | Low |
| 19 The Ashen Host (1.15.0) | `ashen.*` | authority runs the story and makes realm, clans, lords and parties with the game's own actions; damage rules on every machine | Coop's sync of all of these; the story over the mod's channel (once a day, at a battle, at the War Table); champions' health and the horn in a battle of two players | `sns_ashen_v1` (text); the Host itself in the game's own data | Medium |
| 19 The War Table, fire, cards (1.15.0) | `ui.hotkey_war_table`, `ui.ashen_fire`, `ui.horn_key` | local UI and drawing | – | – | Low |
| Co-op: march together | `coop.march.*` | the follower's game (co-op client) | Coop's sync of the follower's own orders; plain chat lines to the leader | – | Medium |
| Co-op: player duels in tournaments (1.5.0) | `towns.tournament_duels.enabled` | authority (Coop's server draws the bracket) | Coop's shared tournament (bracket and live matches) | – | Medium |
| Co-op: troops that appear off the map (1.7.0) | `coop.stray_spawns.*` | mission: a prefix on `Mission.SpawnAgent` on every machine | nothing to send: Coop's postfix announces the soldier at the place the prefix gave | – | Low |
| Co-op: AI soldiers leave items on the ground (1.7.1) | `coop.pickup_guard.*` | mission: every machine, co-op battles only (the game's own switch on each soldier's AI; no patch) | nothing to send: each game stops its own AI soldiers' pickup search; players' pickups go through Coop as before | – | Low |
| Co-op: a horse that leaves before its rider is seen (1.12.1) | `coop.newborn_guard.*` | mission: every machine, every battle (a prefix on `Agent.FadeOut` that never skips it) | nothing to send: each game looks after its own picture | – | Low |
| 1 AI lords look after themselves, garrisons, armies, troop XP (1.13.0) | `ai.caution.*`, `ai.help.*`, `ai.muster.*`, `ai.armies.*`, `ai.troop_xp.*` | authority (postfixes on the game's army model and on its weighing of visits; two prefixes take the place of `GarrisonTroopsCampaignBehavior`'s exchange for AI realms at war) | Coop's sync of parties, garrisons and armies | – | Medium |
| 13 Gate guards and ladders (1.13.0) | `siege.gate_guards.*`, `siege.ladder_watch.*` | mission: every machine, for the AI soldiers it runs (no patch) | Coop's sync of soldiers, gates and ladders; a gate the other game used last is free after about 2 s | – | Medium |
| 7 Skill cap and XP rates (1.13.0) | `skills.level_cap`, `skills.clan_xp_percent`, `skills.lords.*` | authority; the learning model on every machine | the host's settings | – | Low |
| Co-op: parties near players react in time (1.7.6) | `coop.map_reactions.*` | Coop's server (a postfix on `Campaign.PartiesThink`, after Coop's own round) | Coop's sync of party movement | – | Low |
| Co-op: the server closes after the host (1.7.6) | `coop.server_close.*` | Coop's server, only one that a host's game started | nothing to share; Coop's own save | saves `coop_closed_1` to `_3` | Medium |
| Co-op: battles of a single-player save (1.9.0) | none | Coop's server, once after loading | Coop's sync of battles | an id on each such battle, gone with it | Low |
| Co-op: fast-forward at the server's pace (1.9.0) | none | players' games in a session | nothing to send: it reads Coop's own clock corrections | – | Low |
| Co-op: no names over parties on the server's map (1.9.0) | `coop.server_map.no_party_names` | Coop's server, once after its map has opened | nothing to share | – | Low |
| Co-op: Extra Fast Forward (1.9.0, Middle-earth) | none | a press on a player's map bar; applied on Coop's server | SnsNet (`time.speed`): the press, and the server's speed every 5 s of fast-forward | – | Low |
| Co-op: no menu in the server (1.9.0) | none | Coop's server only: its own party at rest, menus closed | – | – | Low |
| Co-op: the server's window takes input only in front (1.9.0) | `coop.server_input.enabled` | Coop's server only: five times a second, whether its window is in front | – | – | Low |
| Co-op: why a player's battle list is empty (1.10.1) | none | Coop's server only: three postfixes on the game's battle methods and a check once a second; log lines only | – | – | Low |
| Co-op: sieges together (1.6.0) | `coop.siege.*` | the break-in menu on players' games; the besieger hold on Coop's server | Coop's own break-in, battle join, siege mission and assault start | – | High (relies on Coop's private code; not tried with two players) |
| 15 RTS camera and command system (1.7.4) | `rts.camera.*`, `rts.command.*` | local UI and mission, on a machine with a player; only agents this machine runs | nothing sent: each player commands their own troops, which Coop's battle sync carries | `settings.ini` (personal) | Medium |
| 16 Names and looks of clan members (1.11.0) | `characters.rename`, `characters.appearance*`, `characters.age` | buttons and face editor local; the change on authority (SnsNet requests) | Coop's hero sync (name, face, weight, build, birthday) | – (the hero itself) | Low |
| 16 Exceptional soldiers become companions (1.11.0) | `characters.promotion*` | kills counted on each player's own game; the companion made on authority (SnsNet request) | Coop's sync of heroes, companions and rosters | – (the hero itself) | Medium |
| 17 The Merchant's Guild (1.11.0) | `guild.*` | the place on every machine; menus and store local; the purchase applied by Coop's server | Coop's trade and roster sync | the place itself, in campaigns without StoryMode | Medium |
| Battle performance log (1.7.4) | `general.perf_log`, `general.perf_profile` | every machine, in battles | not shared (each machine's own log) | – | Low |
| Settings screen and hotkeys | `ui.*` | local UI | not shared (personal) | `settings.ini` | Low |

## Settings (all features)

- **Where it runs:** every machine reads the settings in force. Since 1.7.2 (DECISIONS S14) the machine that runs
  the campaign (single-player, or the co-op server, which runs on the host's PC) uses its own settings,
  `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini`, for every campaign, new or
  loaded: a loaded save's copy is replaced and the log lists what changed. A co-op client uses the campaign's copy,
  the host's. The Interface settings (`ui.*`) are personal and always come from the local file.
- **How state reaches both players:** the campaign's copy is one string in the save. In co-op the server creates or
  loads the campaign, and every client receives the server's save when it joins, so **the host's settings apply to
  everyone**. Keys missing from a save take the catalogue default, never a local value, so every machine reads the
  same text the same way. On joining, every player sees the settings' fingerprint; a co-op client whose own local
  defaults differ also sees a yellow note with how many values differ. The personal Interface settings don't count
  there.
- **Save safety:** key `sns_settings_v1` (`key = value` lines). Without the mod the string is ignored. A save made
  before the mod was added uses the local defaults and stores them on the next save. 1.1.0 renamed the keys whose
  default changed (`recruit.slow_refill.days_per_slot`, `recruit.mercenaries.appear_chance` and `.size_mult`,
  `skills.pool.auto_pick`), and 1.1.1 `culture.nameplate.on_map`, so a campaign saved with 1.0.0 gets the new
  defaults and skips the old keys, with a warning in the log for each. 1.2.0 removed
  `recruit.slow_refill.days_per_slot` in favour of `recruit.slow_refill.min_days` and `max_days`, and renamed the six
  ammunition keys whose unit or default changed (DECISIONS AT19): a saved or ini line with an old key is ignored with
  a warning, and the new keys start at their defaults. 1.4.0 removed the 20 `ammo.*` keys with arrow logistics
  (DECISIONS AT31); their lines are ignored the same way. 1.6.0 replaced `recruit.mercenaries.appear_chance` with
  `recruit.mercenaries.rarity` (RE43) and `armour.autoresolve.strength` with `armour.autoresolve.weight` (AT34), so a
  campaign saved with 1.5.0 (PreDef) gets the new defaults, with a warning for each old key.
- **Co-op risk: Low.** Clients can't edit the campaign's settings (the settings screen is read-only there, except
  the personal Interface tab); its note tells the host how to change them. To change a co-op campaign's settings,
  the host changes the main-menu settings (main menu → *Scarcity & Steel*, Ctrl+F10, or `settings.ini`) and hosts
  the campaign again: the server reads them when it starts, runs the campaign with them, and Coop sends its live
  campaign (`CoopInMemSaveDriver`) to each player who joins, so players get them on joining. A change made on the
  server during a session (`sns.set` in the server process) would reach clients only when they rejoin, and is
  untested; until then clients would compute tooltips and replays with the old values.

## Saves (all features)

- **The limit:** the game's save format records each saved string's size in 16 bits but writes the whole string, so
  one string over 32,767 bytes makes the save unreadable: loading fails with "Array dimensions exceeded supported
  range" and then "Could not load the game!". Up to 1.4.0 the mod saved each feature's state as one text, and the
  volunteer refill timers (added in 1.2.0) pass the limit at a campaign's first daily update: 30 slots at about 1,000
  notables. So every save made with 1.2.0 to 1.4.0 after a campaign's first in-game day was unreadable (196,456 bytes
  in the campaign that found it, at day 177: its last save and all three of the Coop server's autosaves).
- **Since 1.5.0:** a text too long for one saved string is saved in pieces of at most 8,000 characters, under its key,
  `<key>#parts` and `<key>#1`, `#2`, ... (DECISIONS S12). Text that fits is saved exactly as before. Saves the long
  text already broke load again: when the game can't read a save's string table, the mod reads each over-long text
  whole, and uses the result only if the whole table then reads to its end; otherwise the game's own reader runs and
  fails as before (DECISIONS S13). The log says so once per load: "[save] The save holds 1 text(s) longer than the
  game's save format allows (the longest 196,460 bytes; ...)". The first save made with 1.5.0 is clean.
- **Where it runs:** every machine that loads a save: single-player, the Coop server, and each client loading the
  server's save when it joins (that save is written by the server's 1.5.0, so it is already clean).
- **Save safety:** older saves load (no `#parts` key means one text). A 1.5.0 save loaded with 1.4.0 or earlier works
  too, except that a text saved in pieces is cut to its first piece there (that feature's state is partly lost; with
  1.4.0 such a save could not have been made at all).
- **Co-op risk: Low.** Checked outside the game with the game's own save library on the campaign's saves (read only)
  and by hosting a copy of that campaign on a Coop server for 3 in-game days (COMPATIBILITY testing status).

## Requests and the host's numbers (SnsNet)

New in 1.1.0: one channel for players' choices and for the numbers only the host's game keeps (DECISIONS CO10).

- **Where it runs:** a player's game sends *requests*, which are choices (`gov.tax`, `gov.noble_tax`,
  `food.requisition`, `food.slaughter`, `recruit.access` since 1.7.6, `food.donate`, `characters.*` since 1.11.0; `ammo.restock` until 1.4.0), and *queries*, which
  ask for a window's numbers (`gov.state`, `food.state`, `war.state`, `recruit.access`). The authority checks each request against the hero who sent it and
  applies it, or answers the query. In single-player both run at once, inside the call.
- **How state reaches both players:** in co-op each message is a tagged line `[snsnet:…]` of at most 256 characters
  in Coop's chat. A player's game sends it as a direct message with no recipient. On the Coop server the prefix on
  `ServerChatHandler.RouteMessage` handles it first and drops it, so Coop routes nothing and nobody sees it. The
  server answers with Coop system lines (a long answer is split, up to 200 lines), which a prefix on the player's
  `ChatService.Receive` takes out of the chat. An accepted request gets an empty answer; a refused one shows its
  reason in red, "Scarcity & Steel: …". The changes themselves reach both players through vanilla state Coop already
  syncs (loyalty, food stocks, gold, items). The server pushes nothing: a player's game has the host's own state from
  the save it joined with, plus the answers to its own queries. The server log has one line per request:
  `[net] <player id> <topic> <key> '<value>': applied` or `refused (…)`.
- **Save safety:** nothing of its own; each area saves its own state (sections 10 to 12).
- **Co-op risk: Medium.** It uses the same Coop chat internals as the recruiting rights (found by reflection, checked
  against v0.1.8 and v0.1.9, see [Testing status](#testing-status)). While a player's game has no
  hooked chat, the tax sliders are read-only ("Scarcity & Steel can't reach the host's game right now (Coop's chat
  isn't ready)."), and the windows show the joined save's numbers. Between queries
  a player's numbers can be out of date; the host decides with its own. Tried with the automated co-op player (a query
  and two requests), not by two people.

## 1. Recruitment scarcity

### 30 recruit slots per notable (`recruit.slots.*`)

- **Where it runs:**
  - each notable's slot array (`Hero.VolunteerTypes`) grows to `recruit.slots.mult` × 6 (30) on every machine, each on
    its own copy: on load, when a new game is ready, for every hero the game constructs (a postfix on the `Hero`
    constructor), and on a player's game for heroes Coop creates there (a postfix on Coop's
    `HeroRegistry.OnClientCreated`, found by reflection). Arrays never shrink;
  - which slots relation and perks open, in groups of five: every machine (a volunteer-model decorator);
  - the daily refill and ordering, and AI recruiting (up to five recruits per notable per visit): authority, through
    transpilers that change only the loop bounds (the constant 6) of the game's
    `UpdateVolunteersOfNotablesInSettlement` and `RecruitVolunteersFromNotable`, which Coop runs only on the server.
    The AI's scoring of where to recruit counts the same groups (a postfix, also on the authority);
  - the recruitment screen (the mod's copy of the game's screen, a grid of 10 columns, three rows for 30, listing
    every slot in its own place through a postfix on `HeroHelper.GetVolunteerTroopsOfHeroForRecruitment`): local UI.
- **How state reaches both players:** Coop sends a notable's whole slot array whenever a slot changes and
  applies it up to the receiving array's length; its server checks a purchase against the array's length and the
  troop in that slot. Every machine enlarges its arrays to the same size from the campaign's settings (the host's),
  so both players see the same 30 slots.
- **Save safety:** no new key: the game saves `Hero.VolunteerTypes` itself, now with 30 entries. Without the mod the
  save loads; the game only uses the first 6 slots and keeps the others, whose recruits come back if the mod
  returns. Lowering `recruit.slots.mult` hides the higher slots without emptying them.
- **Co-op risk: Medium.** Both machines need arrays of the same size. If Coop's `HeroRegistry.OnClientCreated` isn't
  found (logged once, "was not found"), a notable created during the session shows its extra slots on a player's
  game only after the next load. The patches find the game's loops by the constant 6; another mod's transpiler on
  the same constants turns the feature off (logged) and notables keep 6 slots. Coop patches both recruiting methods
  too (its `HeroCollectionPatches`, and a postfix on the daily update). Harmony combines our transpilers with Coop's
  patches only when Coop applies them at the start of a session, which none of the checks so far has done. Coop's `recruitmentDifficulty` bonus
  opens whole groups too (see [Hosting](#host-co-op-sandbox-steam-the-supported-way)).

### Slow volunteer refill (`recruit.slow_refill.*`)

- **Where it runs:** authority. A prefix (after the 30-slot prefix) and a finalizer on the game's daily recruit
  update keep each notable's due days and allow today's fills; the volunteer model (every machine, but only the
  authority's daily update asks it about empty slots) answers 1 for a due slot and 0 for any other empty slot. Filled
  slots keep the game's chance. The single-player hover hint is local UI.
- **How state reaches both players:** the refills are the game's own writes to the slots on the server, which Coop
  syncs. The due days are never sent (clients don't need them).
- **Save safety:** key `sns_refill_due_v1`, format `v1;notable|day,day;…` (StringIds, whole campaign days; dead
  notables left out). In a large campaign it outgrows one saved string; since 1.5.0 it is then saved in pieces
  ([Saves](#saves-all-features)). An unknown format or unreadable entries are skipped with a warning and get a full window. A save
  loads without the mod; the game's own daily refill then resumes.
- **Co-op risk: Low.** Another mod that replaces the daily update, or a VolunteerModel added after ours, can change
  the timing; the lists heal (unused due days are put back, extra fills trim the list). If the prefix can't be applied
  (another game version), the old daily-chance refill applies and the log and `sns.status` say so.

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

### Tavern mercenaries at three times the price (`recruit.mercenaries.*`)

Since 1.1.0 hiring costs three times as much. Taverns were as well stocked as in the game until 1.6.0, which makes
mercenaries five times rarer (RE43).

- **Where it runs:**
  - the price: every machine (a `PartyWageModel` decorator: `recruit.mercenaries.price_mult` 3 × the price, with a
    "Tavern mercenary price (Scarcity & Steel)" line), for players, AI lords and caravans alike;
  - the supply: authority (a postfix inside the game's mercenary update, which Coop runs only on the server).
    `rarity` 5 lets a roll find a fresh group with the chance 0.14, so a tavern has a group on one day in five; at
    `rarity` 1 and `size_mult` 1 it leaves the game's supply as it is and draws no random numbers.
- **How state reaches both players:** the price is the same function of synchronised state on every machine. Coop
  prices a player's hire on that player's game and again on the server with the same model call, so both agree.
  Coop compares each town's mercenary stock around the daily update on the server and sends the changes, plus a
  snapshot when a player joins.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### Recruiting rights, premium and fee, and the clan-tier gate (`recruit.rights.*`)

- **Where it runs:**
  - the rights rules and recruit prices, with the premium and the fee (one price decorator): every machine, from
    synchronised state and that machine's copy of the answers between players (the server's copy decides the price
    Coop charges);
  - the disabled *Recruit troops* option with its reason in plain words, and locked notable slots whose hint gives the
    same reason: local UI on the player's machine;
  - AI recruiting only where a lord holds rights, and AI travel scoring: authority;
  - the premium and the fee, paid to the settlement's lord: authority. Single-player pays them from the recruit
    screen, AI purchases through the game's troop-recruited event, and co-op purchases through a prefix and postfix
    on Coop's server-side purchase (`TroopRosterInterface.HandleOnRecruitmentDone`, found by reflection).
- **How state reaches both players:** prices, menus and tooltips are computed on each machine from the same state.
  The lord's gold changes on the server through `GiveGoldAction`, which Coop replicates.
- **Save safety:** nothing saved apart from the answers between players (next section).
- **Co-op risk: Medium.** The co-op pass-through of the premium and the fee depends on a Coop internal; if it isn't
  found (logged once), the premium and the fee are still charged but nobody receives them. A refusal is enforced in
  the player's own UI. Coop's server checks slots and gold but not rights, so a modified client could bypass a
  refusal, as with vanilla's relation limits. The premium and the fee are recognised only while the player stands in
  the settlement whose notable offers that troop. Coop prices a purchase before it empties any slot, with the same
  decorator, so the client's shown price is the price charged.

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
- **Co-op risk: High, but it fails safe.** It depends on several Coop chat internals found by reflection (outside the
  game every hook binds to the methods of Coop v0.1.8 and v0.1.9; the rights themselves are not yet tried in a co-op game). The
  hooks are patched when the mod loads, in every game with Coop enabled, and act only inside a session. A missing
  member is logged once and that part stays off; the policy then decides. If the host lacks the server hook, nothing is recorded anywhere, so the two machines can't disagree.
  Limits: answers count only while both players are connected; a request doesn't survive a restart of the owner's
  game (ask again); the pop-up waits until the owner is on the campaign map; muting a player in Coop's chat doesn't
  hide their requests; answers belong to the owner, so when a fief changes hands the new lord's answers (or the
  policy) apply.

### Allow or deny lords in your fiefs (`recruit.lord_access.enabled`)

New in 1.7.6 (DECISIONS RE45). The Clan screen's Fiefs page has Allow and Deny buttons, on the right below the
governor, for all the clan's fiefs and for the selected one's town and villages; nothing is closed until the player closes
it.

- **Where it runs:** the rule "this place is closed to other clans" is asked on every machine wherever the recruiting
  rights are asked (menus, the recruitment screen) and, on the authority, when a lord recruits, when the game counts the
  volunteers he could get somewhere, and in a prefix on `RecruitmentCampaignBehavior.ApplyRecruitMercenary` for lords
  and caravans in the tavern. The panel is a Gauntlet layer of its own over the Clan screen, local to the player.
- **How state reaches both players:** the owner's game sends the choice as an SnsNet request (`recruit.access`, key = the
  settlement or `*`, value `closed` or `open`); the authority takes it only from the leader of the clan that owns the
  place. The owner's game shows it at once and reads the clan's choices back with the query of the same name; a game that
  shows the other player's fief asks for that player's choices again, at most every 15 s. A joining player has them all
  with the save. Volunteers and lords' parties reach the players through Coop as before.
- **Save safety:** key `sns_fief_recruiting_v1`, format `v1;clan|settlement|C;…` (`*` for all fiefs). Without the mod the
  string is ignored and everybody recruits everywhere again. An unreadable entry is skipped with a warning; the place is
  then open.
- **Co-op risk: Medium.** It needs Coop's chat like every request; without it a press says so in red and nothing changes.
  Denied places see hardly any visits by lords, the realm's own included, so its armies refill elsewhere. The buttons have
  not been used in a live co-op session yet.
- **Middle-earth (1.10.0, DECISIONS ME18):** a human player's fiefs are closed until the player opens them, and the panel's
  row *Lords, clans, realms* allows others by name; see "Middle-earth" above.

### Forced recruits come back over a year (`recruit.forced.*`)

New in 1.10.0 (DECISIONS RE46, CO45), in both worlds.

- **Where it runs:** the count on the authority. In single-player a transpiler on the game's
  `VillageHostileActionCampaignBehavior.village_force_volunteers_ended_successfully_on_consequence` passes the game's number
  through it right after the game computes it, so the men given and the hearth lost follow the count. In co-op Coop does the
  hostile action on the server instead (`VillageHostileActionInterface.ApplyForceVolunteersOutcome`), and a transpiler on that
  method of Coop's own code does the same with Coop's number (the user's go-ahead: CO45). A postfix (last) on the menu
  option's condition greys it out while the village has none to give and adds the count to its tooltip, on every machine.
- **How state reaches both players:** the server keeps the day each village last gave; a player's game asks for a village's
  day (SnsNet query `recruit.forced`, at most every 10 s per village) when its menu shows the option and refreshes the menu
  when the answer changes it. The men themselves come through Coop as before; Coop's synced 10-day wait stays.
- **Save safety:** key `sns_forced_recruits_v1`, format `v1;village|day;…`; days more than a year back are dropped daily.
  Without the mod the string is ignored and villages give the game's full number again. If either transpiler doesn't find
  its spot (another game or Coop version), that game gives the full number and the log says so; `check-coop.ps1` checks
  Coop's method.
- **Co-op risk: Medium.** A patch of Coop's own code; a player's menu may show the old count for a moment until the server's
  answer arrives, but the server's count is the one given.

### Cheaper recruits in your own fiefs (`recruit.own_fief.*`)

- **Where it runs:** every machine (the same `PartyWageModel` decorator as the premium; deterministic).
- **How state reaches both players:** computed from the settlement's owner, the buyer's clan and the owner kingdom's
  policies, which Coop syncs; purchases go through Coop as before.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** A policy change reaches a client a moment later; the server's price is the one charged.
  Upgrade costs, ransom values, garrison auto-recruitment and tavern hires are unaffected.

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

### The whole beaten army captured (`captivity.capture.*`, 1.16.0)

- **Where it runs:** authority. The game and Coop's server ask the same model for the chances of capture and the same method for who takes each
  captive; the mod answers both (DECISIONS RE47). No Coop code is patched.
- **How state reaches both players:** as before: Coop sends each player their loot, and the player's answer for each lord goes back. When a player's
  game is back on the map it says so (`captivity.done`), and the server puts any lord left unanswered with that player's prisoners.
- **Save safety:** nothing saved. Prisoners are the game's own.
- **Co-op risk: Medium.** Patches: a postfix on `Hero.CanBecomePrisoner`, prefixes on `MapEvent.FindWinnerPartyToGetCurrentLootObjectBasedOnChances` and
  `MakeHeroFugitiveAction.Apply` (it only takes a note). Not tried with two people.

### Slower lord escapes (`captivity.escape.*`)

- **Where it runs:** authority (a prefix on the game's daily escape roll for captured lords). Captured players
  escape as in vanilla.
- **How state reaches both players:** captivity ends through the game's own action, which Coop replicates.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### Looters keep away from settlements (`ai.looters.*`)

New in 1.5.0: looters stay out of the zones around towns (20 map units from the gate) and, unless they number 50
healthy troops or more, villages (10), as the user asked (see [campaign-ai](docs/features/campaign-ai.md), DECISIONS
CA17).

- **Where it runs:** authority (single player or Coop's server). A campaign event receiver and a decorator of the
  party AI model are registered on every machine but act only on the authority. The receiver drops a looter's options
  that lead into a zone and gives a looter whose patrol or position is in one a new patrol centre outside, with the
  game's own `SetMovePatrolAroundPoint`; the model stops looters chasing anyone in or next to a zone and makes them
  wander a little around their patrol point. A postfix on the game's private
  `BanditSpawnCampaignBehavior.GetSpawnPositionAroundSettlement` moves new looters' spawn points outside the zones.
  Only looter parties: castles, hideouts, other bandits, boss parties and quest parties are not affected.
- **How state reaches both players:** the looters' new orders are the game's own AI actions on the server; Coop sends
  the parties' movements to the players.
- **Save safety:** nothing saved; the zones are rebuilt from the settlements. A new patrol centre is ordinary vanilla
  AI state. A campaign saved with 1.4.0 loads as before, and its looters leave the zones within an hour.
- **Co-op risk: Low.** Players' parties are never judged. The spawn postfix finds a private game method by name: a
  game version without it fails that patch class at load (check-patches reports it), and new looters then spawn at
  the game's points and are moved out by the hourly check. If the game's spawn sight radius can't be read, moved
  spawns ignore the main party's sight (a warning in the log). Not yet watched in play.
- **1.6.0 crash fix (CA18):** the game's `NavigationHelper.FindPointAroundPosition` hands the centre's navigation-mesh
  face to the engine's path query unchecked, and 1.5.0's last way of finding a patrol centre could start from a point
  off the walkable map (face -1); the engine then crashed (`TaleWorlds.Native.dll`, 0xc0000005 at offset 0x4fd478).
  Every search now starts only from valid land, and the refusals are counted in `sns.status`. The looter rules run on
  Coop's server, so there the crash would end the session for both players.

### Lords keep running from players (`ai.fleeing.enabled`)

New in 1.7.6 (see [campaign-ai](docs/features/campaign-ai.md), section 6, DECISIONS CA19).

- **Where it runs:** authority. Postfixes on `DefaultMobilePartyAIModel.GetBestInitiativeBehavior` and on
  `MobilePartyAi.CalculateFleePosition`, `GetFleeBehavior` and `GetDefendSettlementBehavior` (the last two private) change
  the answer the game is about to use when a party runs from a human player's party, or from an army a player marches in.
  Land only. Roads are asked of the map scene with the game's own arguments, into a path of our own, never from or to a
  place off the walkable map (CA18). After its decision the party's `PathLastFace` is cleared, so it looks up its road
  again before its next step, the way the game does when a target moves.
- **How state reaches both players:** parties' movements come from Coop's server as before.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Coop patches none of the four methods. On an error the game's own decision stands (one log line).

## 3. Arrow logistics (removed in 1.4.0)

Removed in 1.4.0 at the user's request (DECISIONS AT31): ammunition works as in the base game, with full quivers in
every battle, no Ammunition Supplies to buy or carry, no *Restock ammunition* and no `ammo.*` settings.

- **Where it runs:** what is left runs on the authority (single player or Coop's server) when a session starts: every
  Ammunition Supplies in parties, town markets and stashes is taken out of the world (`RetiredAmmunitionBehavior`),
  with one log line and, when the player's own party held some, a message. No Harmony patch: arrow logistics' three
  patches (one of them on `PartyBase.MapEventSide`'s setter, which Coop patches too) and its trade-price model are
  gone.
- **How state reaches both players:** Coop's server clears the old supplies when it loads the campaign, before any
  player joins, so players receive a world without them.
- **Save safety:** the item `sns_ammunition_supplies` stays defined (`sns_items.xml`), now not merchandise, so a save
  that holds it loads as before; the sweep then removes every copy (no refund: a supply cost 1 denar). The keys
  `sns_ammo_start_v1`, `sns_ammo_debt_v1`, `sns_ammo_per_soldier_v1` and `sns_ammo_start_players_v1` are read by
  nothing and dropped by the game on the next save; old `ammo.*` settings lines are ignored with a log warning. A save
  made with 1.4.0 and loaded in an older version would hand out starting supplies again: going back is not supported.
- **Co-op risk: Low.** Both players need 1.4.0. A game still on 1.3.x would cut its own troops' quivers, and a 1.4.0
  host refuses its *Restock ammunition* requests; Coop refuses a different module version.

## 4. Armour (`armour.*`)

### The armour curve (`armour.enabled`, `armour.strength`, `armour.anchor_*`, `armour.horse`)

- **Where it runs:** every machine. Armour values are rebuilt from the item data and the campaign's settings at
  every load and whenever the settings change.
- **How state reaches both players:** the same curve and the same settings give the same values everywhere. That
  matters because each hit is computed on whichever machine controls the attacker.
- **Save safety:** nothing saved. Item tiers stay vanilla, so prices and loot don't move.
- **Co-op risk: Low.** If the host changes armour settings during a session, clients keep the old values until
  they rejoin. Not yet watched in play.

### Heavy throwables break shields (`armour.shield_damage.*`)

New in 1.5.0: a thrown javelin, throwing spear or throwing axe does 2.5 times the damage to the shield it hits (one
multiplier for each); throwing knives and stones, arrows, bolts and melee hits are unchanged, and so is the damage
that reaches the man behind the shield (see [armour-tactics](docs/features/armour-tactics.md), DECISIONS AT32).

- **Where it runs:** every machine, as a damage-model decorator over `CalculateShieldDamage` (the fourth, after horse
  charges, siege defence and cleave, which don't change shield damage; all four share one pass-through base), in the
  campaign, Coop included, and in custom battles. A hit is computed in the game that controls the attacker.
- **How state reaches both players:** the multiplier depends only on the weapon's class and the settings, so it
  gives the same result in whichever game computes the hit; the shield's damage then reaches the other game the way
  Coop handles any shield hit.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** No Harmony patch; the decorator passes everything else to the previous model. If no damage
  model is registered before it, it logs a warning and heavy throwables do vanilla shield damage. Not yet watched in
  a co-op battle.

### Auto-resolve counts the armour curve (`armour.autoresolve.*`)

New in 1.5.0: in the game's battle simulation (auto-resolve, and AI parties' battles among themselves) a hit on a
troop does less damage the more the armour curve raised its armour, never below a quarter of the damage; troops in
clothing are unchanged (see [armour-tactics](docs/features/armour-tactics.md), DECISIONS AT33). 1.6.0 carries the
whole real-battle effect over (`armour.autoresolve.weight` 1; 1.5.0 used half on a log scale; AT34). Troop and party
strengths stay the game's (AT34).

- **Where it runs:** the authority, where battles are simulated (single player or Coop's server). A decorator of the
  combat simulation model's `SimulateHit`, registered on every machine; it acts only while `armour.enabled` is on. It
  chains with the siege auto-resolve model, which decorates the same method.
- **How state reaches both players:** the casualties and the outcome of a simulated battle reach the players through
  Coop's sync of battle results, as for the game's own simulation.
- **Save safety:** nothing saved; regular troops' factors are cached in memory and rebuilt when the armour values
  change.
- **Co-op risk: Low.** No randomness of its own and no Harmony patch; players' games don't simulate battles. Not yet
  watched in play.

## 5. Culture army templates and battle tactics

### Templates on the campaign map (`army.templates.*`)

- **Where it runs:** authority: around the game's AI recruiting from notables, and the troop-upgrade decorator, which
  the game calls only on the server in co-op. Player parties are never steered: that covers every party led by a human
  player's hero and every party of a clan a human player leads, also on Coop's server, where `Clan.PlayerClan` is no
  player's clan (DECISIONS CO21). How full a lord's party is gets measured against his vanilla party limit while
  `party.size.ai_vanilla_judgement` is on, as for his strength.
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

### Archers never stand idle (`tactics.archers.enabled`, 1.16.0)

- **Where it runs:** mission, field battles, in each game for the AI archers on foot it simulates, on a side an AI leads (DECISIONS AT41).
- **How state reaches both players:** as movement and shots, which the battle sync replicates.
- **Patches:** a postfix on `HumanAIComponent.ParallelUpdateFormationMovement`.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### Battle-ready troops (`tactics.troop_wake`, `tactics.troop_wake_seconds`)

New in 1.3.1, a bug fix: soldiers that the game left unalerted or AI-paused after a field battle's deployment are
woken the way the game wakes everyone when deployment ends (see
[armour-tactics](docs/features/armour-tactics.md), DECISIONS AT29-AT30).

- **Where it runs:** mission, in each game for the AI soldiers it simulates; Coop puppets and the player's own
  character are never touched. It starts a second after that game's own deployment ends, so Coop's pause of the
  host's troops while the host deploys stays as Coop intends. Field battles only.
- **How state reaches both players:** nothing to send. A soldier's alert and AI pause are local AI state; what the
  woken soldiers then do reaches the other game through Coop's battle sync, like any soldier's movement and blows.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** It only repeats the game's own wake (the steps Coop's own `AgentAiWaker` uses too) on soldiers
  left in the state that wake fixes, and after deployment no game or Coop code lowers an alert or pauses the AI in a
  field battle. Not yet run in a co-op battle.

### Spears first (`tactics.spears.*`)

New in 1.6.0: AI soldiers carrying a polearm and a sidearm fight with the polearm unless more enemies on foot are
within 2 m than mounted enemies within 50 m (the user's rule; see [armour-tactics](docs/features/armour-tactics.md),
DECISIONS AT35).

- **Where it runs:** mission, in each game for the AI soldiers it simulates (Coop puppets and the player's own
  character are skipped), in battles and sieges, every half second. It sets the soldiers' weapon-choice weights (a
  postfix on the game's `AgentStatCalculateModel.SetAiRelatedProperties` keeps them through the game's stat
  recomputes) and asks a soldier holding the sidearm to take the polearm up.
- **How state reaches both players:** nothing to send: the weights and the weapon change happen on the soldier's own
  game, and the wielded weapon reaches the other game through Coop's battle sync.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** It acts only on a game's own AI soldiers, through the game's own wield call. Not yet run in a
  co-op battle.

### Veteran infantry keep together (`tactics.cohesion.*`)

New in 1.6.0: a tier 4+ AI foot soldier who is alone and ahead of the others of his formation around him slows to
35% until they catch up (see [armour-tactics](docs/features/armour-tactics.md), DECISIONS AT36).

- **Where it runs:** mission, in each game for the AI soldiers it simulates, in battles and sieges, every half second.
  A transpiler on `HumanAIComponent.ParallelUpdateFormationMovement` (the game's parallel formation update) swaps its
  speed-limit call for ours, which keeps a slowed veteran's share and passes everything else through.
- **How state reaches both players:** nothing to send: the speed limit is local AI state; movement reaches the other
  game through Coop's battle sync.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Only a game's own AI soldiers are slowed; Coop patches nothing in the formation update. If the
  transpiler can't find the call, the log warns once and veterans move as in the game.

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

New in 1.5.0: thrown javelins and throwing spears hurt horses ×6, like spears, pikes and lances
(`cav.horse_damage.javelin_mult`; throwing axes, knives and stones unchanged; see
[cavalry](docs/features/cavalry.md), DECISIONS CV20). Same decorator and toggle as the other horse hits.

- **Where it runs:** every machine. Each hit is computed on the machine that controls the attacker, from the hit's
  data, spawn equipment and settings only (deterministic).
- **How state reaches both players:** Coop transfers the whole blow, knockdown and push-back included, to the
  victim's machine.
- **Save safety:** nothing saved. The javelin multiplier adds one setting only; a campaign saved with 1.4.0 uses its
  default.
- **Co-op risk: Low.** Both patches are postfixes on methods Coop doesn't patch (v0.1.8, v0.1.9), and the damage model passes
  everything it doesn't change to the previous model. Not yet watched in play.

### Horse crashes (`cav.crash.*`)

New in 1.3.0: a galloping horse that stops dead against a tree, rock, wall or fence, or on a braced pike or couched
lance, is hurt and may throw its rider (DECISIONS CV15 to CV19). Since 1.6.0 also in tournament matches (CV21).

- **Where it runs:** mission, in the game that simulates the rider: the player's own troops and character in that
  player's game, the NPC parties' riders on the mission host. Coop's puppets (agents run in the other game) are
  skipped, so each crash is decided once. Every frame it reads each watched horse's speed; at a dead stop it looks
  0.5 s back for a spear, pike or lance point hit on the horse and casts two short probes ahead (scene ray casts).
- **How state reaches both players:** the crash is two blows that the horse and the rider deal to themselves, run
  through the game's own blow handling: damage on the horse, and a dismount flag with 1 damage on the rider. Coop
  applies blows on a game's own agents (and a horse carrying its own rider) where they are dealt and never forwards a
  self-dealt blow, so nothing is applied twice. Coop's mount sync copies the dismount to the other game, and a horse
  killed by a crash dies there as any other agent does. The horse's health is kept in its owner's game, as for every
  hit in Coop's battles.
- **Save safety:** nothing saved.
- **Co-op risk: Medium.** No Harmony patch, and the blows go through the same path as the game's fall damage. Not
  yet watched in a co-op battle: the thrown rider on the other screen and the horse's death depend on Coop's mount
  and death sync.

## 7. Skills (`skills.*`)

### Learning, the skill XP pool and the level cap

- **Where it runs:**
  - XP ×4, one flat learning rate up to the cap (no attribute or focus effects), the curve past level 1024, the
    level cap and "skills don't level by themselves": every machine (models); only the server's XP changes count,
    because Coop blocks clients' XP writes;
  - the hourly automatic spending of the pool: authority. Who is spent follows `skills.pool.auto_spend` (default
    since 1.12.0: nobody), and on what follows
    `skills.pool.auto_pick` (default: the skill that earned the XP). In co-op that holds while players can spend in
    the skill tree; otherwise the host spends every pool;
  - the daily "unspent skill XP" reminder: single-player, and co-op players whose skill tree sends requests.
- **How state reaches both players:** the pool, XP and levels live in the game's own hero data and are written with
  the calls the game uses for a level-up, which Coop syncs.
- **Save safety:** nothing new is saved: the pool is the XP each skill already holds above its level. If the mod is
  removed, that XP stays, and the game turns it into levels of the skill holding it on that skill's next XP gain, up
  to vanilla's 1023. Skills above 1023 keep their level, and unspent attribute and focus points can still be spent in
  the game's character screen. `skills.pool.auto_mode` became `skills.pool.auto_pick` in 1.1.0; an older campaign gets
  the new default.
- **Co-op risk: Low.** The server finds player clans through Coop's player registry (by reflection). If a Coop update
  renames it, nobody gets ×4, flat learning or the pool on the server (a warning in the log).

### Perks of companions and family (`skills.auto_perks.*`, 1.12.0)

Companions and family of the players' clans take both perks of every tier their skills reach, free, and earn 85% of the
skill XP (DECISIONS SK44 to SK46).

- **Where it runs:** the perks on the authority, when a skill rises, when somebody joins the clan,
  right after a load and every hour. The XP share is in
  the XP model on every machine, and in the awards on the authority. The players' own characters are left alone.
- **How state reaches both players:** the game's `HeroDeveloper.AddPerk`, which Coop publishes from the server to every
  player; perks taken right after the load are in the save a player joins with.
- **Save safety:** nothing of its own is saved. The perks are the game's and stay without the mod.
- **Co-op risk: Low.** No Harmony patch. It needs Coop's player registry, like everything in this section, to know the
  players' clans, and `IsPlayerHero` to leave the players' own characters out.

### Cleave (`skills.cleave.*`)

New in 1.3.0: the player's own character, with Polearm above 250 swinging a two-handed polearm or Two Handed above 250,
cuts through up to three men per swing (DECISIONS SK37 to SK40).

- **Where it runs:** every machine, as a damage-model decorator (the third, after horse charges and siege defence;
  all three share one pass-through base). It only acts on a hit whose attacker is the agent this game's player
  controls. A melee hit is computed in the game that controls the attacker (Coop skips the hit callbacks for other
  attackers), so each player cleaves with their own character in their own game and never with the other player's.
- **How state reaches both players:** the extra hits are ordinary melee blows; Coop transfers each blow on an agent
  of the other game to that game, as for every hit.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** No Harmony patch; the swing continues through the game's own momentum rule (the one two-handed
  axes and maces already use).

### The skill tree and players' requests (`skills.tree.*`, `skills.pool.coop_requests`)

- **Where it runs:**
  - the skill tree window (Ctrl+F9, and C or the character button on the map while
    `skills.tree.replace_character_screen` is on): local UI on machines with a player. In single-player it buys levels
    and takes perks itself (the game's `HeroDeveloper.AddPerk`). On a co-op client each click ("+1 level", "+5
    levels", "Up to N", "Spend automatically", a perk card's *Take* or *Also take*) becomes a request to the host
    (`skills.pool.coop_requests`, on by default); the client changes nothing itself. The perk cards' effect texts are
    local UI;
  - *Also take*, the second perk of a tier (`skills.tree.both_perks`): in single-player the window takes it itself; a
    co-op client sends a request, which the Coop server checks and carries out (`SkillPerks.TryPickSecond`: the XP
    from the pool with the game's `SetSkillXp`, the perk with `HeroDeveloper.AddPerk`);
  - opening the tree instead of the game's character screen (prefixes on `MapScreen.OpenCharacterDevelopmentScreen`
    and the navigation bar's two `OpenCharacterDeveloperScreenAction` overloads): machines with a player. *Classic
    view* still opens the game's screen;
  - the level-up alert (`skills.tree.hide_level_up_alert`, a prefix and a postfix on
    `ViewDataTrackerCampaignBehavior.OnHeroLevelledUp` that put the alert flag back after the game's method): every
    machine, only for that machine's own character while flat learning is on;
  - checking and carrying out requests: the Coop server only. It checks that the sender plays the hero, or that the
    sender's own character belongs to the hero's clan while no other player plays the hero: after Coop's *join clan*
    both players develop the merged clan's companions and family, never the other player's character (DECISIONS CO23).
    For levels: the pool pays for the next level and the skill is below the cap. For a perk: its level is reached, a
    perk of the tier below is taken, and neither perk of the pair is. Then it spends or picks with the same calls as
    single-player.
- **How state reaches both players:** a request travels as a hidden tag in a Coop chat message
  (`[sns:skill:<hero>:<skill>:<levels>]`, `[sns:skill:<hero>:*]`, `[sns:skill:<hero>:+<perk>]` or, for a second perk,
  `[sns:skill:<hero>:+<perk>:<price>]` with the price the player saw) that the server takes out and never routes, so
  the other player never sees it. For a second perk the host charges its own price, never more than the one sent. The
  server answers only the sender, with a system line in the chat ("Skill tree: Rolf: Riding +2 (now 57).", "Skill
  tree: Rolf took Nomadic Traditions." or the reason nothing changed), which the window also shows. New levels, XP and
  perks arrive through Coop's sync (Coop publishes perks from the server to every player), and the open window
  refreshes when they change. One request at a time: the window waits up to 10 seconds for an answer. *Classic view*
  works in co-op too; Coop sends that screen's changes to the host.
- **Save safety:** nothing saved; perks are the game's own. Second perks are ordinary perks too and stay taken (and
  working) without the mod.
- **Co-op risk: Medium.** The chat round trip is covered by unit tests of its parts only. It uses the same Coop chat
  internals as the recruiting rights (by reflection). If the host's hook is missing, the host spends every pool
  automatically each hour (logged) and perks are taken in *Classic view*. If only a player's game can't send
  requests (a Coop mismatch on that machine), that player's window stays read-only and nobody spends that player's
  heroes: their XP stays in the pool. Then set
  `skills.pool.auto_spend` to Everyone, or switch `skills.pool.coop_requests` off, before hosting. The server
  swallows every chat message that contains `[sns:skill:`. Coop also patches the level-up alert's method (a
  postfix); ours never skips the game's method there, so both always run (`check-coop.ps1` passes). If the host
  changed `skills.tree.second_perk_percent` since the player joined, a higher host price is refused with nothing
  spent. How a client's *Classic view* shows a pair with both perks taken is untested.

### XP for winning (`skills.awards.*`)

- **Where it runs:** authority (listeners on the end of a battle, a tournament and a quest). A won battle gives each
  hero of a player clan in the winning parties 400 XP per point of the defeated side's strength
  (`skills.awards.xp_per_enemy_strength`), a tournament win 6,000 and a finished quest 4,000. The green chat line
  shows only in single-player.
- **How state reaches both players:** the XP goes into the pool with the game's `SetSkillXp`, which Coop syncs. The
  server logs one line per award ("Skills: battle won …").
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Quest awards go to the hero Coop makes the main hero while it completes that player's quest,
  and tournament awards need Coop to raise the tournament-finished event on the server; both are read from Coop's
  source, not seen in a live session.
- **Fixed in 1.7.6 (DECISIONS SK42):** in co-op, battles that the players fight in person gave no victory XP, while
  simulated ones did. Coop's server records the casualties of a fought battle party by party, which doesn't raise the
  side's casualty strength that the award was computed from. The award now uses the larger of that number and the
  strength of the recorded losses.

### Companion and family XP ×5 (`skills.companion_xp.*`)

New in 1.5.0: the heroes of a player clan other than the human players get their skill XP ×5 on top of the clan's ×4,
20 times vanilla; each player's own character keeps ×4 (see [skills-ui](docs/features/skills-ui.md), DECISIONS SK41).

- **Where it runs:** every machine, in the same XP model as the ×4; only the server's XP gains count, because Coop
  blocks clients' XP writes. The players' own characters are told apart with Coop's `HeroExtensions.IsPlayerHero`
  (by reflection, the recruiting rights' lookup). Level grants and character level are not multiplied.
- **How state reaches both players:** the XP lands in the game's own hero data, which Coop syncs.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** If a Coop update renames `IsPlayerHero`, the server counts no hero as a player (a warning in
  the log), so the players' own characters get the extra ×5 too. If Coop's player registry can't be read at all, no
  one gets ×4 or ×5 on the server (as for the ×4 above).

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
  parties are judged by the vanilla size (DECISIONS F5). Every human player's hero gets a clan leader's clan-tier
  bonus (players are found in Coop's player registry, the same on every machine), so a player who joined the other
  player's clan with Coop's *join clan* keeps a leader's party size (DECISIONS CO20).

### Wages, upgrade costs and workshop revenue (`economy.*`)

- **Where it runs:** every machine (wage, upgrade and clan-finance models, deterministic). The game pays and charges
  on the server.
- **How state reaches both players:** gold changes through the game's own code, which Coop replicates; tooltips are
  computed on each machine.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### More companions (`party.companions.*`)

New in 1.5.0: a human player's clan gets 5 times the game's companion limit, 15 at clan tier 0 and 5 more per tier,
the perks' bonus multiplied too; AI clans keep the game's limit (see
[recruitment-economy](docs/features/recruitment-economy.md), DECISIONS RE41).

- **Where it runs:** every machine, as a decorator of the clan tier model's companion limit (every other part of that
  model goes straight to the previous one). A clan counts when its leader is a human player, so a player who joined
  the other player's clan with Coop's *join clan* counts through that clan's leader.
- **How state reaches both players:** nothing to send: each machine computes the limit from the synchronised clan
  and the host's settings. Hiring itself is the game's own.
- **Save safety:** nothing saved. If the limit is lowered again (setting off, a smaller multiplier, the mod removed),
  the mod dismisses nobody.
- **Co-op risk: Low.** Players are found with Coop's `HeroExtensions.IsPlayerHero` (by reflection). If a Coop update
  renames it, the server gives every clan the vanilla limit while each client still shows the larger limit for its
  own clan (a warning in the log).

### Every sandbox start unlocked (`economy.starts.unlock_all`)

New in 1.5.0: on the new-campaign screen the king, vassal and mercenary starts (and the naval DLC's, when present) can
be picked without having reached them before (see [recruitment-economy](docs/features/recruitment-economy.md),
DECISIONS RE42).

- **Where it runs:** the game showing the new-campaign screen: a postfix on `ListAdvancedStartOption.GetItemCondition`
  that answers "enabled" for the start list only; the world-scenario and kingdom lists keep their conditions.
- **How state reaches both players:** nothing to send. Coop's joiners create their characters without this screen,
  so it is single-player only in practice.
- **Save safety:** nothing saved, and the game's unlock flags in the player's game config are never written, so
  switching the setting off brings the locks back. It only matters when a campaign is created, so it changes nothing
  in a running campaign.
- **Co-op risk: Low.** Nothing runs in a co-op session. A game version whose start list has another id keeps its
  locks.

### Control-group presets (`control_groups.*`, Ctrl+F11)

- **Where it runs:** local UI and mission on machines with a player. A preset moves only that player's own regular
  troops, which that machine simulates, and only when the player commands the battle. The party screen's *Control
  groups* button (`control_groups.party_button`) is local UI on machines with a player, never on the Coop server:
  its own Gauntlet layer, no patch.
- **How state reaches both players:** not shared. Presets are files on each player's PC
  (`Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\ControlGroups\<campaign>__<hero>.txt`). The
  button's setting is the campaign's (the host's).
- **Save safety:** nothing in the save.
- **Co-op risk: Low.** A player who isn't the battle's general keeps the vanilla groups. Presets work with any number
  of troops, also when the game skips the order-of-battle screen below 20 troops. Placement of troops moved into an
  empty group is untested in game.

## 9. Settlement culture (`culture.*`)

- **Where it runs:**
  - the daily mixture step, notable conversion and the culture a settlement shows: every machine, replayed from the
    same state;
  - the fading loyalty penalty: every machine (model); the daily loyalty change is applied on the server. While
    `gov.approval.enabled` is on (the default), approval's target holds this penalty as its *Foreign rule* part
    instead (section 10);
  - recruits switching to their notable's new culture: authority;
  - the Governance window's *Culture* section, the *Culture* row in the game's Manage town screen (a postfix on
    `TownManagementVM.RefreshTownManagementStats`), the mixture on the map's names (only with
    `culture.nameplate.on_map`, off by default since 1.1.0) and "the stones stay": display only.
- **How state reaches both players:** replay. Every machine starts from the same save and runs the same daily step
  (integer parts per million, fixed order, no randomness). Its inputs are synchronised game state: owners,
  governors, notables and their power. Militia, recruits and loyalty come from the server. `sns.culture` prints a
  fingerprint to compare between machines.
- **Save safety:** key `sns_culture_v1` (a text block: a day line and one line per settlement). A save without it
  starts every settlement at 100% of its current culture. If the mod is removed, settlements show their builders'
  cultures again, converted notables keep their new culture, and offered recruits stay valid troops.
- **Co-op risk: Medium.** Replay drift: a synchronised change that lands on the other side of a client's daily step
  (an owner or governor change around midnight, a notable's power on a near tie) can make that client's mixture
  differ slightly from then on. The effects stay on that client: the *Culture* section and row, nameplates, loyalty
  and approval tooltips, a notable's shown culture and the townsfolk in its own scenes. Compare `sns.culture`
  fingerprints; rejoining resyncs. A settings change on the server reaches clients only when they rejoin.

## 10. Government and approval (`gov.*`)

### Approval, unrest and rebellion (`gov.approval.*`, `gov.rebellion.*`)

- **Where it runs:**
  - approval is the game's loyalty (`Town.Loyalty`). Its daily move toward a target is a `SettlementLoyaltyModel`
    decorator on every machine, the innermost one: while it is on it doesn't call the loyalty models inside it, and
    the game's food, security and owner-culture terms become parts of the target. The game applies the daily change
    on the server;
  - the rebellion clock: authority (a postfix on `RebellionsCampaignBehavior.CheckRebellionEvent`, which Coop
    registers on the server only). It turns "the rebels rise" into "not yet" until a town has spent
    `gov.rebellion.days` (14) days in a row at or below the rebellion line (15), counted in the authority's daily
    tick. The game's own rebellion then runs as usual;
  - the warnings to a town's owner ("Unrest in X: approval 29 …", "X may rebel: …", "X is calm again …"): machines
    with a player, for that player's own clan's towns, checked every 2 seconds with 2 points of margin.
- **How state reaches both players:** approval, security, prosperity and the rebellious state are vanilla values in
  Coop's town sync, so the meter, zones and warnings agree. The day count lives on the authority; a player's game has
  it from the save and from `gov.state` answers when the Governance window opens or refreshes (its hover text says
  "Counted by the host; refreshed when this window opens.").
- **Save safety:** key `sns_gov_v1`, one string: a header `sns_gov 1`, then `t` (tax rate), `n` (noble tax), `d`
  (rebellion days) and `l` (noble tax owed) lines. A save without it starts with default rates and no days. If the
  mod is removed, loyalty stays where it was and the game's rules take over.
- **Co-op risk: Low.** Only the day count needs the host's answer. Not yet watched in play.

### Fief taxes and the noble tax (`gov.tax.*`, `gov.noble_tax.*`)

- **Where it runs:**
  - the town tax, village tax and clan finance decorators (rate × the game's town tax or village tax share, slower or
    faster hearth growth, "Crown tax" and "Taxes from nobles"): every machine. The noble tax is the outermost clan
    finance model, so it taxes every other area's lines;
  - setting a rate: a request (`gov.tax`, key the settlement; `gov.noble_tax`, key the realm) from the Governance
    window's slider, handled on the authority, which refuses unless the sender leads the clan that owns the fief or
    rules the realm;
  - AI lords' rates (one 10% step a day: toward 60% below approval 35 or when food runs short, toward 130% above
    approval 70 when the people are fed) and the noble tax payment, through a ledger that the ruling clan's daily tick
    empties: authority.
- **How state reaches both players:** gold changes in the game's clan tick on the server, which Coop syncs. The
  rates live on the authority; a player's game has them from the save and from `gov.state` answers (asked when the
  window opens or refreshes, for the settlement shown, a village's town and the realm shown). After a slider is let
  go, the player's window shows the new rate at once and asks again, so a refused rate goes back. The server logs
  "[governance] <name> set the tax rate of X to N%." besides the `[net]` line.
- **Save safety:** in `sns_gov_v1` (above). Removing the mod restores the game's taxes; noble tax a vassal has paid but
  the ruler's tick hasn't taken yet (about a day's worth) is lost.
- **Co-op risk: Medium.** A player's game learns AI lords' new rates only from its next `gov.state` answer, so its
  tooltips can use an old rate until the window opens on that fief; gold and approval are decided on the host with
  the right rate. Coop's own prefix on `DefaultClanFinanceModel.CalculateClanGoldChange` skips a player clan's daily
  gold change while its leader is in a settlement or a battle (depending on Coop's options): a player vassal pays no
  noble tax that day, and a player ruler's takings wait in the ledger (saved) and are paid in full on a later day out
  on the map. The sliders are read-only while Coop's chat can't be reached. Untested in play.

### The Governance window (`gov.window.*`, Ctrl+F7)

- **Where it runs:** local UI on machines with a player: *Governance* in town, castle and village menus (with a
  readout such as "Governance (approval 63, content)"), and Ctrl+F7 on the map (`ui.hotkey_governance`: the
  settlement you are in, else your realm). A settlement page (Approval, Taxes, Food & stockpiles, Development,
  Culture, War goals) and a realm page (Approval of the realm's fiefs, Noble tax, Wars). It changes nothing itself;
  its sliders and buttons send the requests of sections 10 and 11.
- **How state reaches both players:** vanilla values through Coop's sync; the host's own state (rates, rebellion days,
  food, claims) through `gov.state`, `food.state` and `war.state` answers. The window rebuilds when an answer
  arrives, every half hour of campaign time, and on Refresh.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Its layout hasn't been seen in game yet.

## 11. Food and stockpiles (`food.*`)

### Villages feed the towns, raids, refugees, hoarding and livestock

- **Where it runs:**
  - the food model decorator: every machine, deterministic. The daily food change is applied only by the game's
    `Town.DailyTick`, which Coop runs on the server; players' games use the model for tooltips and the window;
  - the daily step (refugees settling, herds, fodder, meat, hoarding) and the raid listeners (loot day, hearths at a
    raid's start, refugees): authority. Each day's flows are planned right after a town's daily tick and applied by
    its next one through the food model, so the stocks change only through the game's own tick. No Harmony patches.
- **How state reaches both players:** on the server the area changes only `Fief.FoodStocks`, `Town.Loyalty`,
  `Town.Prosperity` and `Village.Hearth`, all synced by Coop. Its own state (refugees, hoards, herds, meat, loot days)
  stays on the authority. A player's game has it from the save it joined with, plus `food.state` answers (one fief and
  its villages), asked when the *Food & stockpiles* section opens, after each decree, and for the player's own fiefs
  every `food.client_refresh_days` (1) day. The section says which numbers it shows ("Refreshing the host's
  numbers...", "Asking the host's game for the refugees, hoard and livestock; …", "The host's game can't be asked in
  this session: …").
- **Save safety:** key `sns_food_v1` (header `food1`, a day record, one `T,` record per town or castle and one `V,`
  record per village with a raid on record). A save without it starts every fief fresh, herds at half their cap. If
  the mod is removed, food stocks stay where they are and the game's food model takes over; hoards, herds, meat
  bookkeeping and refugees not yet settled vanish.
- **Co-op risk: Medium.** For fiefs a player hasn't asked about, that player's tooltips use the joined save's
  refugees, hoards and herds, which can be weeks old; the host applies its own numbers. Untested in play.

### Requisition and slaughter decrees (`food.requisition*`, `food.slaughter`, `food.ai_decisions`)

- **Where it runs:** the *Requisition hoarded food* and *Slaughter N% of the livestock* buttons send requests
  (`food.requisition`; `food.slaughter` with the percent) that the authority checks against the hero who sent them
  (requisition: the leader of the clan that owns the town; slaughter: that leader, the governor or the governor's
  clan leader, and only during a siege or a food shortage) and applies. AI owners' decrees: authority.
- **How state reaches both players:** stocks, approval and prosperity change on the server and reach both players
  through Coop's sync; the player's section asks again after a decree.
- **Save safety:** in `sns_food_v1` (the last requisition day, herd and meat).
- **Co-op risk: Medium.** A co-op player gets no message when a decree succeeds (the host's log has it); the section
  refreshes with the new numbers. A refusal shows in red. A button enabled on stale numbers can still be refused by
  the host. AI decrees need Coop's `HeroExtensions.IsPlayerHero` (by reflection) to tell players apart; without it AI
  owners make no decrees (logged once).

### Donating food, and fiefs that eat from their market (1.11.0: `food.donation`, `food.food_per_item`, `food.market_feed*`)

- **Where it runs:** *Donate food* is a request (`food.donate`: the fief, `grain=120;fish=4`) that the authority checks:
  a player's party in a player's fief, only what it carries, only what fits. Feeding from the market is the last part of the
  authority's daily food step, for fiefs of human players only. It also runs once on the first tick after a load. Food that
  ends a famine sets the town's days towards a rebellion (governance's own state) back to 0.
- **How state reaches both players:** the party's baggage, the town's stores, its market and any gold paid are the game's
  own and synchronised by Coop.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Seen with the automated co-op player on a copy of the user's campaign: 300 given, the same numbers in
  both games. Players are told apart by Coop's `HeroExtensions.IsPlayerHero`; without it no fief is fed.

## 12. War and diplomacy (`war.*`, `ai.goals.*`)

### War exhaustion, claims and Reunify the Empire (`war.exhaustion.*`, `war.claims.*`, `war.reunify.*`)

- **Where it runs:**
  - exhaustion: every machine, from the game's own per-war statistics (`StanceLink`: casualties, sieges and raids won,
    the war's start);
  - Reunify claims: every machine, from settlement owners and the builders' culture the culture area keeps;
  - war claims, closing wars and the hourly check for wars the mod didn't see start: authority. The final exhaustion
    of both sides is taken just before peace by a read-only prefix on `MakePeaceAction.ApplyInternal` (authority
    only; it never skips the game's code). Coop patches the same method with a prefix and a postfix.
- **How state reaches both players:** exhaustion needs nothing: the game saves the war statistics and Coop syncs them.
  The claims ledger lives on the authority. A player's game has the joined save's and asks the host (`war.state`,
  key `all`) when it opens the Governance window (at most once an in-game hour) and when Coop replays a war or a
  peace (at most one query per 2 seconds). Until the answer, the *Wars* section shows "Claims: asking the host..."
  for a war it doesn't know. Whether a claim is held or taken is computed live from synced owners. `sns.status` on a
  player's game says "host's state received" or "showing the joined save's state".
- **Save safety:** key `sns_war_v1` (header `sns_war 1`, one line per war and per claim). A save without it gives the
  wars going on claims within the hour (both sides as attackers). Without the mod the entry is ignored and the
  game's diplomacy resumes.
- **Co-op risk: Medium.** A player's list of claims can lag the host's by one query. With no Coop chat hook the
  player's game keeps the joined save's claims. An answer longer than about 12,000 characters leaves out the
  recently ended wars. Peace made by another mod without `MakePeaceAction` skips the final exhaustion; the ledger
  keeps the last hourly values.

### AI war and peace (`war.ai.*`)

- **Where it runs:** every machine: a `DiplomacyModel` decorator that biases the game's own peace and war scores
  (peace sought from `war.ai.peace_at` 60; an attacker whose claims are untaken refuses peace below that, unless the
  other side's exhaustion reaches `war.ai.surrender_at` 80; two empire kingdoms make no peace while both are below 70)
  and an `AllianceModel` decorator (no alliance between empire kingdoms). The AI decides only on the authority; the
  game still declares war and makes peace itself.
- **How state reaches both players:** the game's wars and peace treaties, which Coop replays.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** The kingdom screen's support numbers on a player's game use that game's view of the claims,
  so they can differ slightly from the host's until its next answer; the host's decide. The refusals apply to realms
  ruled by players too, because a model can't tell which hero is the player on each machine.

### AI war goals (`ai.goals.*`)

- **Where it runs:** authority, in the campaign AI's hourly think (section 2): sieges of claimed towns ×1.5, raids on
  their villages ×1.3, defending one's own claimed towns ×1.4, unclaimed targets more than a day from home ×0.6, for
  army leaders too. Claims come from the authority's own ledger, read in the hourly snapshot.
- **How state reaches both players:** the game applies the chosen option through its own AI actions, which Coop
  replicates.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### War and peace messages (`war.messages.enabled`)

- **Where it runs:** machines with a player: "Vlandia declares war on Sturgia. Claims: Sargot, Tyal. Sturgia claims
  Ocs Hall in return." and "Vlandia and Sturgia make peace. Claims taken: … Exhaustion: …". The Coop server shows
  none.
- **How state reaches both players:** a player's game sees the war or the peace through Coop's replay, asks the host,
  and shows our message when the answer has it (usually within a second or two; dropped after a day without one).
  The server log has "[war] … declares war on …" and "… make peace" lines.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Without Coop's chat hook, players see only the game's own notifications.

## 13. Sieges (`siege.*`)

### Stronger defenders in assaults (`siege.defender.*`)

- **Where it runs:** every machine. Regular defenders are built with ×2 health (`siege.defender.health_mult`) on every
  machine, puppets included; defending heroes keep their health bar and take half damage instead, because their
  health goes back to the campaign. Every hit a defender lands on an attacker does ×2 damage
  (`siege.defender.damage_mult`), in a damage-model decorator, wherever the hit is computed (in Coop, the attacker's
  machine). The message "Siege assault: the defenders fight with 2x health and deal 2x damage to the attackers."
  shows on machines with a player. Walls, gates, engines and shields are unchanged.
- **How state reaches both players:** Coop copies a puppet's health from its owner after the agent is built, and
  clamps a returning troop to its health from the previous round, both after our change and in the same doubled
  units. Coop computes a hit on the attacker's machine and sends the result to the victim's owner.
- **Save safety:** nothing saved.
- **Co-op risk: Medium.** It relies on Coop's siege battles being the game's siege missions on every machine, which
  Coop's source shows (v0.1.8 and v0.1.9). Since v0.1.9 a siege that players attack can go on in the lord's hall; the rule
  applies there too, for the hall's defenders, who are never players. Not yet watched in play.

### Siege auto-resolve at 1:2 (`siege.autoresolve.*`)

- **Where it runs:** authority, where battles are simulated (a decorator over the combat simulation model): an
  assault is simulated as a field battle against twice the defenders, so two attackers per defender is an even
  fight.
- **How state reaches both players:** Coop replicates the casualties and the siege's outcome, as for the game's own.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### Patient besieging AI (`siege.ai.*`)

- **Where it runs:** authority: a postfix on the game's `BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical`
  that can only turn a yes into a no (the attackers need twice the defenders' strength and, with
  `siege.ai.require_engine`, a ram, a siege tower or a breach). Coop replaces that check with a prefix of its own;
  our postfix runs on Coop's result.
- **How state reaches both players:** the siege goes on through the game's own code, which Coop syncs.
- **Save safety:** nothing saved.
- **Co-op risk: Low.**

### Defenders' ammunition by wall level (`siege.ammo.*`, 1.7.0)

- **Where it runs:** the mission, siege assaults only, defenders only. Every machine raises each untouched stone pile
  and defenders' engine of its own copy of the battle once (x4 at wall level 1 to x8 at level 3, from the scene's level
  tag); the machine that runs a soldier (its AI soldiers and its own player) refills his arrows, bolts and throwing
  weapons from an extra supply when a stack is down to a third. No Harmony patch.
- **How state reaches both players:** the raise is the same on every machine (the host's multiplier on the same
  untouched counts), so the counts Coop synchronises agree: its siege-machine replicator sends pile counts, and its
  mangonel supply sync only ever lowers a count. Refilled weapon amounts reach the other machines through Coop's
  equipment sync of each agent's actions.
- **Save safety:** nothing saved.
- **Co-op risk: Medium.** Relies on Coop's pile and mangonel sync treating the raised counts like any other count; a
  pile Coop has already set to a used count before our first look stays as Coop set it. Not yet watched in co-op.

### Hand-thrown stones hurt one or two men (`siege.hand_stones.*`, 1.7.0)

- **Where it runs:** wherever the game computes a missile's splash: a transpiler on `Mission.MissileAreaDamageCallback`
  that trims the list of men a hand-thrown stone hurts to `siege.hand_stones.max_hurt` (2), the man hit directly
  included. Coop has a prefix on the same method that lets it run only on the thrower's machine, so in co-op it
  runs there. Catapult stones and fire pots are unchanged.
- **How state reaches both players:** Coop sends the hits the thrower's machine computed.
- **Save safety:** nothing saved.
- **Co-op risk: Medium.** A shared method with Coop (`tools/dev/check-coop.ps1` lists 15 with 1.7.0; Coop's prefix
  can skip the body, our transpiler can't skip anything). If a game update moves the insertion point, the patch stays
  out, the log warns and stones are vanilla.

### Mercenary players keep what they take (`siege.mercenary_capture.enabled`, 1.7.5)

- **Where it runs:** authority. A prefix on `KingdomManager.SiegeCompleted` notes who took part while the siege camp is
  still full; a prefix on `ChangeOwnerOfSettlementAction.ApplyBySiege` names the captor's clan leader as the new owner when
  only players' parties did, and its postfix clears the mark that would open the kingdom's vote. The message about the
  capture is replaced on each machine with a player. A postfix keeps AI lords from proposing to annex such a fief
  (single-player; Coop's own proposals leave annexation out). Captures from before the rule whose vote is still open go to
  their captor once, after Coop's server has restored its list of players.
- **How state reaches both players:** Coop's server sends every change of owner, and the right owner is already in it. A
  player who joins later gets it with the campaign.
- **Save safety:** one short text, `sns_mercenary_capture_v1`. The owners themselves are the game's own data and stay when
  the mod is removed.
- **Co-op risk: Medium.** Coop patches none of these four methods, and its sack, pillage or mercy choice follows the new
  owner. A siege won by two real players under the rule has not been played yet.

## 14. Towns (`towns.*`)

### A tournament in every town (`towns.tournaments.*`)

- **Where it runs:** authority. The `TournamentModel` decorator is registered everywhere, but only the server uses it:
  Coop runs the game's tournament behaviour on the server only. Each tournament runs its full 15 days and the
  next starts the day after; besieged towns and towns in unrest have none.
- **How state reaches both players:** Coop sends the server's full tournament list each time one is added or removed.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** More tournaments mean more of Coop's tournament snapshots, about seven a day across the map,
  each small.

### Tournament list at the arena (`towns.arena_info.*`)

- **Where it runs:** local UI on machines with a player (not Coop's server window): a panel in its own layer on the
  map screen while the arena's menu is open (mouse only, so the menu keeps its options and the keyboard), and
  *Tournaments elsewhere (N)* in the arena's menu to show or hide it. No Harmony patch.
- **How state reaches both players:** each player's game reads its own copy of the tournament list, which Coop keeps
  current (the server's full list, prizes included, when a player's campaign is ready and on every change). The map
  tracker isn't shared: each player's marks are their own and last until they leave the session.
- **Save safety:** nothing of the mod's is saved. A town tracked from the list is the game's own tracking: in
  single-player it stays in later saves, also after removing the mod. Whether the panel is shown isn't saved.
- **Co-op risk: Low.** It only reads; the one change is the player's own map marks. Both players get the host's values
  of the two settings.

### Three tournament prizes (`towns.tournament_prizes.enabled`)

New in 1.5.0: a tournament awards an armour piece, a weapon and a standard from the game's own prize pool, at the
same relative value as the game's prize, which is one of the three (a drawn horse is swapped for armour or a weapon);
see [towns](docs/features/towns.md), DECISIONS TW14.

- **Where it runs:** the set is computed on every machine from the town and the game's prize (integer and string
  arithmetic, seeded by the town's id). A postfix on the game's private `FightTournamentGame.GetTournamentPrize`
  swaps a drawn horse wherever the game draws a prize. The two extras are added to the winner's party on the
  authority, by a listener on the game's tournament-finished event, only when a human player leads that party. The
  names are patched into the arena's menu text, the tournament screen and its rewards list on machines with a player,
  and, with Coop, into Coop's `TournamentUIController.GetPreparationPrizeName` (found by reflection; until 1.8.0 that
  patch never matched the town, so Coop's menu named one prize); the arena's
  tournament panel reads the same set ("Prizes: A, B and C").
- **How state reaches both players:** nothing of ours is sent: every machine computes the same set from the town and
  the prize Coop sends with the tournament list. The extras are added on the server, and Coop sends roster changes
  made there to the players: a co-op winner gets them when someone leaves the finished tournament.
- **Save safety:** nothing saved (the behaviour's save data is empty). A campaign saved with 1.4.0 loads as before; a
  horse already drawn as a prize there keeps its place among the three and the other two are added.
- **Co-op risk: Low.** The extras for a co-op winner need Coop to raise the tournament-finished event on its server
  (read from Coop's source, as for the tournament XP award; not seen in a live session); they would be lost only if
  the server stopped before someone left the finished tournament. If Coop's `GetPreparationPrizeName` isn't found,
  Coop's tournament menu names one prize and the log says so; the prizes don't change.

### Tournament bets ×15 (`towns.tournament_bets.*`)

New in 1.5.0: the most you can bet on yourself per round is 15 times the game's, 2,250 denars (4,500 with Deep
Pockets); the stake grows with it (see [towns](docs/features/towns.md), DECISIONS TW15).

- **Where it runs:** every machine: one postfix on `TournamentBehavior.GetMaximumBet`, which the bet screen, its
  description and Coop's server-side bet check all read.
- **How state reaches both players:** the same rule with the host's setting everywhere, so the screen and Coop's
  check agree; the bet's gold moves through the game's and Coop's own code.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** One postfix on a method every machine reads; both games must agree on the setting, which the
  host's settings in the save ensure.

### Trade tips in town markets (`towns.trade_panel.*`)

New in 1.5.0: while you trade in a town's market, a *Trade tips* panel lists the goods on sale that sell for more in
another town, by the trade rumours you have heard, with more detail at higher Trade (see
[towns](docs/features/towns.md), DECISIONS TW16).

- **Where it runs:** local UI on machines with a player (not Coop's server window): its own Gauntlet layer on the
  trade screen (mouse only, just above the trade screen's layer), shown only while trading in a town's market. It
  reads two private fields of the game's inventory screen by reflection to step aside for item tooltips and the item
  preview. No Harmony patch; it changes nothing.
- **How state reaches both players:** not shared. Coop keeps each player's trade rumours on that player's own
  game, so each player's tips come from the towns that player visited, with their own gold and Trade skill.
- **Save safety:** nothing saved. The *Hide* / *Show* choice lasts the session.
- **Co-op risk: Low.** It only reads. If a game update renames the two private fields, the panel no longer steps
  aside and may cover a tooltip. On an error the panel is dropped until the next campaign and the trade screen carries
  on.

### Development on the map (`towns.development.nameplate`)

- **Where it runs:** local UI on machines with a player: town and castle names show the building levels completed
  beyond the start, such as "Pravend [12]", through a postfix on `SettlementNameplateVM.RefreshDynamicProperties`
  (which also adds the culture mixture when `culture.nameplate.on_map` is on). The Governance window's
  *Development* section lists the buildings.
- **How state reaches both players:** built from `Building.CurrentLevel`, which Coop syncs; rebuilt daily, when a
  building's level changes and when a session starts.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Names are composed on the game's nameplate worker threads from snapshots; nothing there touches
  campaign objects.

## Co-op: march together (`coop.march.*`)

New in 1.2.0: one player's party follows the other player's party on the map (DECISIONS CO12 to CO18 and CO22; fixed
in 1.3.0, CO24 to CO29).

- **Where it runs:** only in the follower's game (a co-op client), never in single-player or in Coop's server. It
  reads Coop's player-conversation state (`PlayerPartyInteractionDialogState`) by reflection and adds three lines
  under Coop's token `coop_player_party_interaction_initial`. It gives only the follower's own party the orders a click
  would give: follow (`SetMoveEscortParty`), go to the leader's battle (`SetMoveEngageParty`) and stop
  (`SetMoveModeHold`); it never sets `Army` or `AttachedTo`. `!march stop` (also `!march off`, `!unfollow`) typed in
  Coop's chat box goes through the chat box hook the recruiting-rights commands already use. No Harmony patch of its
  own and no server code.
- **How state reaches both players:** Coop sends the follower's orders to the server like any order of that player,
  and the leader sees the follower's party move. The leader's game runs nothing of it: the follower's game tells the
  leader on start and stop through a plain Coop direct chat line, "<name> marches with your party (Scarcity & Steel)"
  and "<name> goes their own way (Scarcity & Steel)". No new sync.
- **Save safety:** nothing saved. A march lives on the follower's machine for the session and ends on load, game end
  or leaving the session.
- **When it ends:** the march's own order on the leader's party is taken back (the party stops where it is) as soon as
  the follower's party may be given orders, whatever ended it: `!march stop`, *I will go my own way now*, war, the
  leader's army or siege, the leader gone or offline, or the setting off. A follow order on another player's party
  that comes back with a saved game or a new connection is taken back once per session with a message; if that
  player hasn't joined yet, once they join, unless the follower gave the party another order first (DECISIONS CO24
  to CO29, 1.3.0). Only the follower can end a march.
- **Co-op risk: Medium.** Battle joining is untested: it may open one Coop player conversation if the leader's battle
  ends exactly as the follower arrives (never a fight or a loop); switch `coop.march.join_battles` off to leave
  battles to the player. Settlements are not entered automatically: the follower waits outside, checked as soon as
  the leader goes in. If Coop renames its conversation state or token, the lines don't show and the log says so once.
  If Coop's chat box can't be hooked, `!march stop` doesn't work and the messages say to talk to the leader instead.

Merging families is Coop's own *join clan* (or marriage between the two players); the mod adds no code for it
(DECISIONS CO11). After *join clan*, `Clan.PlayerClan` in the joined player's game names their old clan until they
rejoin the session (Coop sets it on joining).

## Co-op: player duels in tournaments (`towns.tournament_duels.enabled`)

New in 1.5.0: when two or more players enter the same tournament, round one is fought one against one and the players
are drawn against each other, so the tournament opens with a live duel; a third player faces a fighter. Tournament
fights never change a hero's health. A duel you can challenge anywhere is not built: Coop (v0.1.9 neither) has no fight between
players outside tournaments, and one of our own would need about ten private hooks into Coop's tournament session
(see [coop](docs/features/coop.md), DECISIONS CO30).

- **Where it runs:** authority: a prefix on the game's `TournamentBehavior.FillParticipants`, which Coop's server
  calls (with `CreateTournamentTree`) when it builds a shared tournament's bracket. It acts only with at least two
  players and an even field of four or more, while round one is still the empty round the game just built. Players
  are found with Coop's `HeroExtensions.IsPlayerHero` (by reflection). Single-player is unchanged.
- **How state reaches both players:** Coop sends the server's bracket to the players and plays every match a player
  is in live, each player controlling their own fighter, as for every shared tournament. Nothing of ours is sent.
- **Save safety:** nothing saved.
- **Co-op risk: Medium.** It changes the bracket Coop's tournament session is built on. The steps it relies on were
  read from Coop's source and not seen in a two-player session. If `IsPlayerHero` isn't found, no one counts as a
  player and the game's own draw runs.

## Co-op: sieges together (`coop.siege.*`)

New in 1.6.0: both players can break into a settlement besieged by an enemy of both, also while its assault is
fought, wait inside together and defend it together (see [coop](docs/features/coop.md), DECISIONS CO31, CO32).

- **Where it runs:** the break-in menu condition on players' games: two postfixes around Coop's on the game's
  `break_in_to_help_defender_side_on_condition`, one ordered before Coop's (priority first, before Coop's Harmony id)
  that records the game's answer and one after (priority last) that gives it back while the walls assault runs and
  no player besieges. The besieger hold on Coop's server: a prefix on Coop's `ConversationPartyHold.TryEngage`
  (found by name) that skips the hold for a player inside the besieged settlement. Until 1.8.0 it compared Coop's ids with
  the game's and so never skipped one.
- **How state reaches both players:** nothing of ours is sent. The break-in, the join of the running battle, the
  siege mission and the assault start are Coop's own.
- **Save safety:** nothing saved.
- **Co-op risk: High.** Both parts rely on Coop's private code (its menu postfix and its party hold), checked
  outside the game by `tools/dev/check-coop.ps1`; the late join into a running siege mission is Coop's mission layer,
  which its own tests don't cover for sieges. Since 1.8.0 the automated co-op player breaks into a besieged town before the
  assault, and the besiegers stay free; the break-in during an assault and two players together are not tried. If Coop's
  hold method isn't found, the log
  says so once and besiegers are held as before; if the postfix order isn't as expected, the log has an error.

## Co-op: troops that appear off the map (`coop.stray_spawns.*`)

New in 1.7.0 (see [coop](docs/features/coop.md), DECISIONS CO33): when a player's game leaves a co-op battle, Coop
hands the battle to another player, and the reserves it fields there were sent to the map's corner, outside the
battle; the engine then drops such a soldier on whatever walkable ground it finds. They now get their side's
reinforcement point before they are built. In sieges a once-a-minute log line reports stalled attackers.

- **Where it runs:** every machine, in field battles, sieges and sally-outs: a prefix on the game's `Mission.SpawnAgent`
  that, when the place the game is about to give a soldier is within a metre of (0, 0) and outside the battle area,
  writes his side's reinforcement point into the build data (the game's own spawn frame for his troop's formation, or
  where a soldier of his side was last built). A soldier still found at the corner after he is built is moved on the
  next tick.
- **How state reaches both players:** nothing of ours is sent. Coop's two postfixes on `SpawnAgent` (a shared method:
  `tools/dev/check-coop.ps1` lists 15 with 1.7.0) announce the soldier after he is built, at the place the prefix gave;
  our prefix never skips the method.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** It touches only soldiers the base game never builds there. The attackers who froze on the
  ladders after the hand-over in the user's siege are not explained by it: 1.7.1 found that the game which crashed was
  running them (see the next section).

## Co-op: AI soldiers leave items on the ground (`coop.pickup_guard.*`)

New in 1.7.1 (see [coop](docs/features/coop.md), DECISIONS CO34): in co-op battles the AI soldiers don't pick up
weapons, arrows or shields from the ground. The friend's crash in the co-op siege was an access violation in the
engine's box search for items near a soldier (`IMono_Scene::select_entities_in_box_with_script_component`), which only
the AI's pickup search (`HumanAIComponent.SelectPickableItem`) calls; it read an item already gone.

- **Where it runs:** every machine, in field battles, sieges and sally-outs of a co-op session, and since 1.8.0 in its
  hideouts and lord's hall fights (the host's setting).
  Each human soldier's AI gets the game's own `HumanAIComponent.ForceDisablePickUpForAgent()` when he is built and,
  every 2 s, when his AI was made anew (a new controller). The switch is read only by `HumanAIComponent.OnTick`, before
  the pickup search; stone piles and siege engines are used through their own machines and are not affected. No patch.
- **How state reaches both players:** nothing of ours is sent. Each game stops its own AI soldiers' search; a player's
  pickup goes through Coop as before.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** The cost is gameplay: AI soldiers don't re-arm from the ground in co-op battles. Which of Coop's
  item removals left the item listed is not known; if a co-op battle still crashes in `TaleWorlds.Native.dll`, the
  crash report shows whether it is the same place (offset 0x4c4730).

## Co-op: a horse that leaves before its rider is seen (`coop.newborn_guard.*`)

New in 1.12.1 (see [coop](docs/features/coop.md), DECISIONS CO47): the answer to a crash at the end of a co-op battle at
Coop's limit of 2,000 soldiers and horses (`TaleWorlds.Native.dll`, offset 0x32978b).

- **Where it runs:** every machine, every battle, also in single-player. A prefix on `Agent.FadeOut`, which is how both the
  game's scripts and Coop take a soldier off the field, switches off the engine's "is he loaded yet" check for the horse or
  rider who stays, and shows him. The game does the same when it hides troops during deployment. Coop doesn't patch this
  method, and ours never skips it. The patch is applied when a game starts, not at module load (DECISIONS CO48).
- **How state reaches both players:** nothing is sent; it concerns only what each game draws.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Health, deaths, orders and movement are not touched. A soldier may be seen a moment before his
  finest textures are loaded. If the engine itself takes a horse away in that moment, the guard doesn't see it.

## Co-op: parties near players react in time (`coop.map_reactions.*`)

New in 1.7.6 (see [coop](docs/features/coop.md), DECISIONS CO35).

- **Where it runs:** Coop's server only. Coop replaces the game's `Campaign.PartiesThink` with a round of its own, 100
  parties at most every tenth of a second. A postfix on the same method then gives each active party within 30 map units
  of a player's party on the map the game's own `MobilePartyAi.Tick`, on the same worker thread; the party's own timer
  decides whether it is time for a decision, as in single-player. Players' parties are never offered a turn.
- **How state reaches both players:** Coop's sync of party movement.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Coop's own rules on who may think sit on `MobilePartyAi.Tick` itself and apply here too. If a
  party's turn fails, it is left to Coop's round for the rest of the session and the log says so once.

## Co-op: the server closes after the host (`coop.server_close.*`)

New in 1.7.6 (see [coop](docs/features/coop.md), DECISIONS CO36).

- **Where it runs:** only in a server process that a host's game started (Coop's `/coopowner` argument). It watches that
  game's process and Coop's list of connected players once a second. Dedicated servers are left alone.
- **How state reaches both players:** not needed; it acts only when nobody is connected. The save is made by Coop's
  `IServerShutdownCoordinator`, the code behind its own save-and-stop, which also writes the players' `.json`.
- **Save safety:** up to three saves, `coop_closed_1` to `_3`, the oldest replaced; no other save is touched. An ironman
  campaign is saved under its own name.
- **Co-op risk: Medium.** Three types of Coop's are found by name (checked against v0.1.8 and v0.1.9, whose list of
  players is another type: 1.7.6 would read it as empty and close the server under a friend who plays on). If one is missing, or the save
  fails three times, the server stays open, as without the feature, and the log and the server's window say why.

## Co-op: battles of a single-player save

New in 1.9.0 (see [coop](docs/features/coop.md), DECISIONS CO39).

- **Where it runs:** Coop's server, once, when the campaign has been loaded and before Coop lists its objects (Coop does that
  when the map opens). Each battle without an id gets one (`loaded_1`, ...). Coop gives one to every battle that begins later.
- **How state reaches both players:** the copy of the campaign that a joining player gets has the same ids, so Coop's sync of
  battles covers these too.
- **Save safety:** the id is the game's own field of the battle and is gone with it.
- **Co-op risk: Low.** No patch. Should Coop name them itself one day, nothing is left to do here.

## Co-op: fast-forward at the server's pace

New in 1.9.0 (see [coop](docs/features/coop.md), DECISIONS CO40).

- **Where it runs:** the players' games in a session, while the map runs at fast-forward. It only sets the game's own speed of
  fast-forward (`Campaign.SpeedUpMultiplier`) on that machine, between the normal speed and the one asked for.
- **How state reaches both players:** nothing is sent. Coop's clock corrections, which each player's game gets anyway, say
  whether it is ahead of the server or behind; which date it is stays the server's word.
- **Save safety:** nothing saved; the game sets its own speed whenever a campaign loads.
- **Co-op risk: Low.** No patch. Should Coop pace the players' clocks itself one day, there are no corrections left and the speed
  stays as asked for.

## Co-op: no names over parties on the server's map (`coop.server_map.no_party_names`)

New in 1.9.0 (see [coop](docs/features/coop.md), DECISIONS CO41).

- **Where it runs:** Coop's server, once, when its own map has opened: the game's view with the names over parties is taken off
  that map (`MapScreen.RemoveMapView`). Not in single-player, and not in the players' games.
- **How state reaches both players:** not needed; nothing of the campaign changes.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** No patch. Coop's own code asks for this view in one place, after a player has changed the banner, and goes
  on without it. If another version of the game has no such view, the log says so and the names stay.

## Co-op: Extra Fast Forward in Middle-earth

New in 1.9.0 (see [coop](docs/features/coop.md), DECISIONS CO42).

- **Where it runs:** TAOM's button on a player's map bar, which TAOM hides in co-op, is there again; a press goes to Coop's
  server, which calls TAOM's own method for that button, with the speed from the host's TAOM settings. Only with TAOM and Coop.
- **How state reaches both players:** `SnsNet`. While time runs fast each player's game asks the server for its speed every five
  seconds. Whether time runs, and which date it is, stay Coop's business. Its option `allowClientTimeControls` holds here too.
- **Save safety:** nothing saved; a campaign starts with the ordinary fast-forward again.
- **Co-op risk: Low.** Three postfixes on TAOM's time service, found by name. Another version of TAOM without them has no button in
  co-op, as TAOM by itself.

## Co-op: no menu in the server

New in 1.9.0 (see [coop](docs/features/coop.md), DECISIONS CO43).

- **Where it runs:** in Coop's server alone, between two frames. It makes the party of the single-player character inactive when
  that party is off the server's map but came back from the save as active, takes it out of a town, and closes a menu that opens.
- **How state reaches both players:** it doesn't have to. The party isn't in the world any more, and Coop doesn't know it. Coop's log
  may say that it has no id for `player_party`.
- **Save safety:** it repairs campaigns that were saved in this state. Nothing new is saved.
- **Co-op risk: Low.** No patch. Coop itself drops a menu stored in a save and keeps the captivity menu shut in the server, for the
  same reason.

## Co-op: the server's window takes input only in front

New in 1.9.0 (see [coop](docs/features/coop.md), DECISIONS CO44).

- **Where it runs:** in Coop's server alone, five times a second between two frames. While its window is behind other windows it
  gets the game's empty input, by the game's own switch for an on-screen keyboard; in front it takes input as before. Before, a game
  controller reached it there, and a button press in the host's own game also clicked on the server's map and changed the time.
- **How state reaches both players:** it doesn't have to. Coop's chat and player list in the server's window can't be opened while
  it is behind others, which nobody does.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** No patch. Off (`coop.server_input.enabled`), the server takes input always, as Coop has it.

## Co-op: why a player's battle list is empty

New in 1.10.1 (see [coop](docs/features/coop.md), DECISIONS CO46).

- **Where it runs:** in Coop's server alone. Postfixes on the game's `MapEventSide.MakeReadyForMission` (Coop calls it when a
  player starts a battle), `MapEventSide.MakeReadyForSimulation` and `MapEventParty.Update`, which do nothing but read one
  number while no player is in a battle, and a check once a second. It writes log lines and changes nothing.
- **How state reaches both players:** it doesn't. The lines are in the server's own log.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** Only the game's methods are patched, with postfixes that only read; Coop's option for wounded players is
  found by name, and without it the check takes it as on and says so.

## 15. RTS camera and command system (`rts.camera.*`, `rts.command.*`)

New in 1.7.4 (DECISIONS RT1-RT7): RTS Camera and RTS Camera Command System v5.5.5 by Li Zhenhuan (MIT licence), built
into the mod from source. The README's section 15 describes what they do.

- **Where it runs:** local UI and mission, on a machine with a player. The free camera, the order screens, the
  hotkeys and the time controls are this player's alone. Taking control of a troop, and the stand-in after the player's
  character falls, only ever pick an agent this machine runs: in co-op, a troop of this player's own party (Coop
  gives each player's machine its own troops; the other player's are puppets here). In a co-op session the free camera
  and taking control work in battles only. Both parts are off in the Coop server process. The camera's 59 patch
  classes are applied at start-up when its part is on: 57 with Coop loaded, which leaves out the two whose prefix could
  skip a method Coop patches (the free camera's town-door fix and Command Mode's exit, RT6), and Command Mode is not
  offered then. The command system adds one more (`RTSCommandPatchMovementOrder`).
- **How state reaches both players:** nothing of ours is sent. An order from the camera is the game's own order to
  this player's own formations; Coop doesn't send orders, it sends the troops' movement, as for orders given the usual
  way. Coop makes the player's hero agent the main agent when it spawns; after a fall the stand-in is one of the
  player's own troops, which Coop already sends as an agent this machine owns. Pause, slow motion and fast forward are
  off in co-op (RT4): each machine runs its own copy of the battle and there is no shared clock. The skill experience
  for commanding from the camera and the "command the battle" menu options are single-player only (RT5).
- **Save safety:** nothing saved. The options live in this PC's `settings.ini`. The RTS campaign behaviours store
  nothing, so a save made with 1.7.4 loads without the mod, and 1.7.3 saves load with it.
- **Co-op risk: Medium.** Not yet played with two players. The automated field battle checks, with Coop loaded and no
  session, that an order from the free camera reaches every formation and that after the character falls a troop
  stands in under AI control and every formation stays the player's and takes orders; whether the other player sees
  those troops move as usual needs the playtest (PLAYTEST.md, 1.7.4). With the standalone RTS Camera modules enabled
  in the launcher, the mod's copy stays off.
- **Agents leaving the field (1.10.2, DECISIONS RT8):** at a removal the outline is taken off only when the RTS code had put
  one on, and only when a body stays on the field (killed or knocked out); the Command System's ground marker likewise. An
  agent that leaves without a body (faded out, as tournaments do with the fighters still standing when a match ends, Coop's
  and the game's own) is left alone: asking the engine about its visuals could fail inside the engine and close the game.
  Nothing about it is sent or saved.

## 16. Characters (`characters.*`, 1.11.0)

### Names and looks (`characters.rename`, `characters.appearance*`, `characters.age`)

- **Where it runs:** the buttons and the face editor on the player's own game; the change on the authority, by request
  (`characters.name`, `characters.look`, `characters.age`), for members of the sender's own clan only and never for another
  player's own character.
- **How state reaches both players:** Coop's own sync of a hero's name, face, weight, build and birthday. A party's figure on
  the map is drawn again when its leader's face changes.
- **Save safety:** the game saves all of it with the hero; it stays when the mod is removed.
- **Co-op risk: Low.** Tried with the automated co-op player: the new name and faces were the same in the player's game and on
  the server, and in the save the server wrote. The second player's screen hasn't been looked at yet.

### Exceptional soldiers (`characters.promotion*`)

- **Where it runs:** each player's own game counts the kills of that player's own party in a battle and asks; the authority
  makes the companion (`characters.promote`).
- **How state reaches both players:** the new hero, the clan's companions and the party's roster through Coop's sync.
- **Save safety:** the companion is an ordinary hero of the game and stays when the mod is removed.
- **Co-op risk: Medium.** The server can't recount a player's kills and takes that game's number. Kills are counted from the
  killer the battle names; in a battle with both players each game counts its own party. Tried with one automated player, not
  with two people in one battle.

## 17. The Merchant's Guild (`guild.*`, 1.11.0; travels since 1.16.0)

- **Where it runs:** the place is made on every machine at every start and load, whatever the settings say. Menus and store
  are local; the purchase goes through Coop's own trade, checked and applied by the server.
- **How state reaches both players:** Coop's sync of the party's baggage, gold and equipment. The place's visibility is set
  by the authority.
- **The round:** every machine works out the Guild's place from the date and the map's roads; nothing is sent. Coop's server checks how near a
  party is by its own copy of the place, which is the same.
- **Patches:** one postfix on `InventoryLogic.CurrentSettlementComponent`, which answers "none" for the Guild's own trade. Coop
  knows ids for towns, villages and hideouts only, and drops a trade with any other settlement (DECISIONS MG6).
- **Save safety:** in sandbox and co-op campaigns the save holds the Guild's place (`sns_merchants_guild`). 1.10.2, which doesn't know the place, loads such
  a save and plays it (two co-op days with the automated player, 0 errors); the place then has no store. Loading it without the
  mod at all is untried.
- **Co-op risk: Medium.** Tried with the automated co-op player: entering, buying and leaving.

## 18. The Chronicle of Calradia (`legends.*`, `ui.battle_card`, `ui.new_year`, 1.14.0)

- **Where it runs:** the authority listens to campaign events, writes the book, counts deeds, keeps rivalries and gives names. Book,
  card and fireworks are drawn on each player's own machine.
- **How state reaches both players:** names through the game's own renaming, which Coop syncs; renown through Coop's sync of clans. Players'
  games ask the host for the rest over the mod's channel (`legends.news` once a campaign day, `legends.index` and `legends.year` when the book is open or a
  battle starts). A player gets their own rivals only.
- **Patches:** none.
- **Save safety:** one text (`sns_legends_v1`), which a save without the mod ignores. A lord who carries an earned name keeps it without the
  mod, because it is the game's own data then; switch `legends.names.enabled` off and play a day first to give the names back.
- **Co-op risk: Low.** Nothing in a battle or on the map waits for it.

## 19. The Ashen Host (`ashen.*`, `ui.hotkey_war_table`, `ui.ashen_fire`, `ui.horn_key`, 1.15.0)

- **Where it runs:** the authority keeps the story's clock, lands the Host, feeds it and ends it. Damage rules are part of the damage model on
  every machine; who strikes computes a blow, who controls a fighter burns him. Fire, health bar, cards and the War Table are
  drawn on each player's own machine.
- **How state reaches both players:** the Host is a realm, four clans, eight lords and their parties, made with the game's own actions, which Coop
  carries. The story itself is asked for over the mod's channel (`ashen.state`); wishes go the other way (`ashen.now`, `ashen.beacon`,
  `ashen.give`). In a battle of two players the health of the warlord and his captains and a horn's call go over `ashen.fight`, because
  Coop doesn't carry health during a battle.
- **Patches:** none. Models: diplomacy (no peace), sight, party size, damage; each asks the model below it first.
- **Save safety:** one text (`sns_ashen_v1`), which a save without the mod ignores. A save made while the Host is ashore opens without
  the mod and has one more realm in it, at war with everybody; beat it or let it be beaten first to leave none behind.
- **Co-op risk: Medium.** It makes a realm in a running campaign, as rebellions do. The second player's health bar may be two seconds behind.

## Battle performance log (`general.perf_log`, `general.perf_profile`)

New in 1.7.4 (DECISIONS PF1, [LAG.md](LAG.md)).

- **Where it runs:** every machine, in battles. One `[perf]` line per battle in the mod's log: frame times, how many
  frames were slow, soldiers and horses on the field, the game's own mission tick and the view (soldiers within 30 m of
  the camera, and the share of the time in the RTS free camera). With `general.perf_profile` it also
  times the mod's own methods and lists the most expensive (Harmony wrappers, set up at the start of each battle and
  removed at its end).
- **How state reaches both players:** not shared; each machine writes its own log, so a co-op session's two logs (and
  the Coop server's) show what each machine saw.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** The log line costs nothing noticeable. The profile costs a little itself, so it is off by
  default.

## Settings screen and hotkeys (`ui.*`)

- **Where it runs:** local UI only (main menu, campaign map, party screen). The default hotkeys on the map: Ctrl+F7
  the Governance window, Ctrl+F9 the skill tree, Ctrl+F10 the settings, Ctrl+F11 the control-group presets.
- **How state reaches both players:** not shared. The Interface settings are personal; the screen saves them on
  each PC, also for co-op clients.
- **Save safety:** stored in the local `settings.ini` only.
- **Co-op risk: Low.**

## Hosting

### Host Co-op Sandbox (Steam): the supported way

1. Both players: game v1.5.7, Coop v0.1.9, the same Scarcity & Steel version, the same module list in the same
   order, War Sails on for both or off for both, and Birth and Aging Options and Fast Mode turned off. The [co-op setup](README.md#co-op-setup)
   checks all of this and starts the game with exactly that list.
2. The host sets Scarcity & Steel's settings in the main menu (*Scarcity & Steel*, or Ctrl+F10) or in
   `settings.ini`. Since 1.7.2 they apply to every campaign the host plays or hosts, saved ones included, so they can
   be changed again before any later hosting.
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
  Cloud copies only the `.sav`. To move a campaign to another PC use the setup's own step for it
  ([README](README.md#moving-the-host-to-another-pc)).
- Since 1.7.6 the server's window closes by itself once the host has quit and nobody is connected, after saving the
  campaign as `coop_closed_1`, `_2` or `_3`.
- Coop applies its own campaign difficulty at every start, from `Documents\Mount and Blade II
  Bannerlord\CoopData\mod-config.json` on the host's PC (created the first time you host). Its default
  `recruitmentDifficulty` is `VeryEasy`, which lets players recruit from two more of the game's six slots per notable
  than `Realistic`. With 30 slots that is two more groups of five, so 10 more recruits per notable. Scarcity & Steel
  doesn't change this option; set it to `Realistic` there for the game's normal access.
- Players' choices in the Governance window, and the numbers it shows, go to and
  from the server through Coop's chat (see [Requests and the host's numbers](#requests-and-the-hosts-numbers-snsnet)).
  The server log has a `[net]` line for each request.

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

If you copied the module folder by hand from a download, Windows may block its DLLs: right-click each
`.dll` → Properties → Unblock. The co-op setup does this for Coop and Scarcity & Steel. Started through the setup,
the game skips the launcher, so this prompt doesn't appear.

## Known gaps and untested items

**Testing**

- Single-player has only been run by the automated soaks (30 days and 3 battles, then 7 days and 1 battle on the
  final build, all without errors). Nobody has yet watched the battle features in play (armour in hits, horse
  damage, charge impact and knockdown, cavalry AI, battle plans, control groups), and the
  settings screen and preset editor are untested in game.
- Until 1.3.0 three battle logics never ran their setup (DECISIONS S11): control-group presets did nothing in battle,
  charging and *Follow Me* cavalry kept the game's formation speed, and the lord's hall defenders got no bonus. Since
  1.3.0 the automated battles check that the presets put troops into their groups; the full-gallop speed and the lord's
  hall are covered only by the absence of errors.
- Version 1.1.0's features have run only in short automated runs. The Governance window with its sliders and decree
  buttons, the skill tree and its perk cards, the 30-slot recruitment screen and the stronger
  siege defenders are untested in play.
- Saving and loading with the mod, and removing it from a save, are untested in game.
- 1.1.0 has not been run in co-op; 1.0 was hosted as a Coop server and the host reported that it worked well (see
  [Testing status](#testing-status)).
- The dedicated server is untested (see above).

**Co-op limits**

- Skill tree requests and perk picks in co-op: the chat round trip is untested in a real co-op session. If a player's
  game can't send requests while the host takes them, that player's heroes aren't spent at all under the
  default `skills.pool.auto_spend` (see [Skills](#7-skills-skills)). Coop's chat is also needed: if it isn't usable,
  the host spends every pool automatically each hour (by `skills.pool.auto_pick`), and perks are taken in *Classic
  view*.
- SnsNet: the server pushes nothing. A player's Governance window shows the joined save's tax rates, rebellion days,
  food records and war claims, plus the answers to that game's own queries, so AI lords' rates and other fiefs'
  refugees, hoards and herds can be out of date in tooltips. Without Coop's chat hook the sliders are read-only and no
  war or peace messages of ours appear.
- A food decree that succeeds shows no message on a co-op player's screen (the host's log has it).
- Coop pauses a player clan's daily gold change while its leader is in a settlement or a battle: a player vassal pays
  no noble tax that day, and a player ruler's noble tax waits and is paid later.
- 30 recruit slots need slot arrays of the same size on every machine. If Coop's hero registry hook isn't found,
  notables created during a session show their extra slots on a player's game only after the next load.
- Rights between the two players: depends on Coop chat internals (reflection); answers count only while both
  players are connected; a request is lost if the owner restarts the game; the pop-up waits for the campaign map;
  muting doesn't hide requests; answers belong to the owner, not the fief.
- The rights premium and fee for co-op purchases reach the lord only if Coop's purchase method is found; otherwise
  they are a gold sink. A rights refusal is enforced in the player's own UI.
- March together is untested in a real co-op session. If the leader's battle ends just as the follower arrives, one
  Coop player conversation may open (`coop.march.join_battles` off leaves battles to the player). The follower waits
  outside the leader's settlements. Only the follower can end a march (`!march stop` or *I will go my own way now*);
  when it ends, the follower's party stops where it is (1.3.0).
- Horse crashes (1.3.0) are untested in a co-op battle: a thrown rider reaches the other game through Coop's mount
  sync, and a horse killed by a crash through Coop's death replication. In its owner's game the horse's health is
  right; the other game's copy may show more health until the next hit, as for any damage in Coop's battles. A rider
  of ours on a horse that Coop counts as the other player's (a loose horse he mounted) can be thrown, but that horse
  takes no crash damage: Coop drops a blow a horse deals itself in a game that doesn't own it.
- Cleave (1.3.0) can't be checked by the automated test with a real player (its player agent is AI-controlled), so
  the test lets every agent cleave instead; the player-only check and a co-op session are untested in play.
- The battle-ready check (1.3.1) is untested in a co-op battle. The reported battle's logs could not show the
  soldiers' AI state, so its cause is inferred: the automated squad test reproduces the reported behaviour exactly
  with soldiers left unalerted, and the check wakes them. The "Troop readiness:" lines of the next co-op battle's log
  show whether any soldier had to be woken.
- Culture replay drift is possible; compare `sns.culture` fingerprints and rejoin if they differ.
- A setting changed on the server mid-session reaches clients only when they rejoin.
- A side shared by players and AI fights with the game's own tactics; control-group presets apply only for the
  player who commands the battle.
- If a later Coop renames its session state (`tools/dev/check-coop.ps1` would show it), a single-player campaign with
  Coop enabled falls back to running this mod as a client (see [Requirements](#requirements)).
- Changing a co-op campaign's settings through a single-player load and save is untested.

**Saves**

- Removing the mod from a campaign that still holds the old Ammunition Supplies (a save from before 1.4.0 that was
  never loaded with 1.4.0) relies on the game dropping the unknown item when it loads the save (not confirmed).
  Loading it with 1.4.0 and saving once removes them.
- Removing the mod keeps loyalty, food stocks and the recruits in the 30 slots (the game uses the first 6 and keeps
  the rest). Fief and noble tax rates, noble tax owed, rebellion days, hoards, herds, refugees not yet
  settled and war claims are dropped. Untested in game.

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
- Coop's default `recruitmentDifficulty` (`VeryEasy`) gives players two extra groups of five recruit slots per
  notable, 10 of the 30 (see [Hosting](#host-co-op-sandbox-steam-the-supported-way)).
- The AI's peace refusals apply to realms ruled by players too: an AI kingdom won't offer peace to a player ruler whose
  own claims are untaken while the player's realm is below 60 exhaustion. The player can still propose it.

**Other mods**

- The mod decorates 36 of the game's models (`AddModel`) and has 68 Harmony patch classes. A mod that replaces one of
  those models after ours without calling the previous one switches that part off: for example a diplomacy or
  alliance model (the war AI), the combat simulation (siege auto-resolve) or the damage model (stronger defenders;
  the log says when it couldn't be registered).
- Approval is the innermost loyalty model and doesn't call the loyalty models inside it while it is on. An outer
  model that adds a fixed amount every day moves the resting point by about ten times that amount (+0.5 a day ≈ +5
  approval).
- The food model adjusts, by name, the lines of the food model registered before it, from the game's formulas, so a
  mod that changes the village or lands amounts before ours is partly overridden.
- 30 recruit slots finds the game's recruiting loops by the constant 6: another mod's transpiler on the same constants
  turns the feature off (logged). A volunteer model outside ours sees the scaled slot indices, one inside ours the
  game's.
- The campaign AI and the war goals only reweight the game's AI options. A mod that replaces the AI's think or its
  party selection, or adds its own receiver, can change their order or effect.
- Peace made without `MakePeaceAction` skips the war's final exhaustion snapshot.
- In other languages, or with a mod that changes the game's fonts, a perk card's estimated height (from the glyph
  widths of the game's Fira Sans at size 16) may fall short; the game then shrinks that card's text to fit.

## Troubleshooting

- **Join refused** with "To join the server the module … is required", "Wrong version of module …" or "Server does
  not support module …": the module lists differ. Both players need the same modules, versions and order.
- **A red message** "Scarcity & Steel: '<feature>' hit an error": the details are in the log. The mod never switches
  a feature off by itself, because that could make co-op machines disagree. Switch that feature off in the settings
  (before hosting, in co-op).
- **A red "Scarcity & Steel: …" after a tax slider or a decree**: the host refused the request
  and says why, for example "only the leader of the clan that owns Pravend sets its taxes". The server log has the
  same in a `[net]` line.
- **Logs:** `C:\ProgramData\Mount and Blade II Bannerlord\logs\ScarcityAndSteel_<role>.log`, where the role is
  `local` (a game without Coop), `server` (Coop's server) or `client` (a player's game with Coop enabled; the name is
  chosen when the game starts, before anyone hosts or joins). The previous run is kept as
  `.prev.log`. Errors also go to the game's rgl log in the same folder. Coop's own logs are `Coop_client.log` and
  `Coop_server.log` in the game's `bin\Win64_Shipping_Client` folder.
- **Compare machines:** `sns.status` in the developer console (Alt + ~) shows the role, the settings' source and
  fingerprint, the Harmony patches applied and each feature's state; `sns.culture` shows the culture fingerprint.
  The `war` line of `sns.status` ends with the war ledger's fingerprint, and `sns.wars` and `sns.food` list the wars
  and the food records as that game sees them.
