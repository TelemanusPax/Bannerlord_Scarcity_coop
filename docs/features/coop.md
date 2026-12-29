# Co-op: family, marching together, tournament duels and sieges (package coop-march)

Playtest request: two co-op players merge their families, combine their parties ("exactly like an army but without
being a lord"), each keeps commanding their own troops in battle, and one of them steers on the campaign map.
Code: `src/ScarcityAndSteel/Features/Coop/` (game side), `src/ScarcityAndSteel.Core/Coop/MarchRules.cs` (pure rules,
tests in `tests/ScarcityAndSteel.Tests/Coop/MarchRulesTests.cs`), settings in
`src/ScarcityAndSteel.Core/Settings/Areas/Coop.cs`. Bannerlord Coop's code (v0.1.8, again for v0.1.9) was read as a reference only;
nothing of it is copied, and the mod reads its state by reflection.

1.5.0 adds player duels in co-op tournaments (DECISIONS CO30), at the request that player characters can fight each
other one against one with their health back to normal afterwards. The code lives with the tournaments:
`src/ScarcityAndSteel/Features/Towns/TournamentDuelsFeature.cs` and `src/ScarcityAndSteel.Core/Towns/TournamentDuels.cs`
(tests in `tests/ScarcityAndSteel.Tests/Towns/TournamentDuelsTests.cs`); its setting is in the Towns area.

1.6.0 lets two players defend a siege together (DECISIONS CO31, CO32), at the request: "In the context of both players
having the same enemy sieging a city, allow both players to enter a city under siege, let them both break in. Allow
both players to wait inside the city under siege and engage in the siege defense together." Code:
`src/ScarcityAndSteel/Features/Coop/CoopSiegeFeature.cs`; settings in the Coop area.

1.7.0 answers the user's report from a co-op siege defence: one player's game crashed a few minutes in, and on the
host "the offensive army have completely frozen in place. They are not breaking through the gate, and are just
standing halfway up ladders" (DECISIONS CO33). When a player's game leaves a battle, Coop hands it to another player,
and the reserves it fields from then on were sent to the map's corner, outside the battle; the engine then drops such a
soldier on whatever walkable ground it finds, which can be out of the fight. They now get their side's reinforcement
point before they are built. The ladder freeze itself happened inside Coop's hand-over and could not be reproduced on
one PC; a once-a-minute siege watch in the log will show the next one. Code:
`src/ScarcityAndSteel/Features/Coop/StraySpawnFeature.cs`; setting in the Coop area.

1.7.1 answers the crash report from that siege (DECISIONS CO34). The player's game had crashed inside the engine's
search for items near a soldier (`Scene.SelectEntitiesInBoxWithScriptComponent`, used only by the AI's search for
something to pick up): it read an item already taken off the ground, while Coop was removing, re-creating and taking
back items to keep both battles the same. Coop had made that game the battle's host, so it ran the 766 attackers; their
copies on the other game stood still once it was gone, which was the freeze of the report. In co-op battles the AI
soldiers now leave items on the ground. Code: `src/ScarcityAndSteel/Features/Coop/CoopPickupGuardFeature.cs`; setting
in the Coop area.

1.12.1 answers a crash at the end of a battle with many horsemen (DECISIONS CO47): the game followed a soldier who had just
appeared to a horse that was already gone. It happened in a battle that had reached Coop's limit of 2,000 soldiers and
horses. Code: `src/ScarcityAndSteel/Features/Coop/NewbornGuardFeature.cs`; setting in the Coop area. Its patch waits for the
game to start (DECISIONS CO48): applied at module load, as in 1.12.1, it left the game without its animations by name.
A smaller `battleSize` in Coop's `mod-config.json` (the hosting player's; 200-1000) keeps battles below that limit: horses count, so 1,000 horsemen are 2,000.

1.7.6 brings two changes on the server. Parties near a player decide as often as in single-player again (DECISIONS CO35),
one of the causes of the user's report that lords stood still while a large army walked up to them; where they then run
to is the Campaign AI area's part ([campaign-ai](campaign-ai.md), section 6). And the server closes itself after the
host has quit and everybody has left, after saving the campaign (DECISIONS CO36), at the request "no lingering background
processes when Bannerlord is closed". Code: `src/ScarcityAndSteel/Features/Coop/MapReactionsFeature.cs`,
`ServerCloseFeature.cs` and `src/ScarcityAndSteel.Core/Coop/ServerCloseRule.cs` (tests in
`tests/ScarcityAndSteel.Tests/Coop/ServerCloseRuleTests.cs`); settings in the Coop area.

1.8.0 moves to Coop v0.1.9 (DECISIONS CO37) and repairs two features that never took effect: besiegers staying free
while a player waits inside (CO32) and Coop's tournament menu naming all three prizes (TW14). Both compared Coop's id
of a thing with the game's id, and Coop puts the type's name in front of its ids. The pickup guard (CO34) now also works
in hideouts and in the lord's hall, which co-op sieges can reach since v0.1.9.

1.9.0 names the battles of a single-player save, so that players also hear when those end (DECISIONS CO39). Code:
`src/ScarcityAndSteel/Features/Coop/LoadedBattlesFeature.cs`. It also fits a player's fast-forward to the server's pace, so
that the map doesn't run and stop by turns (CO40): `PaceFeature.cs` with the rule in `Core/Coop/PaceKeeper.cs`. And the
server's own map, which nobody looks at, no longer shows the names of all parties (CO41, `ServerMapFeature.cs`): that took more
than half of the server's time in a world as large as Middle-earth. With that time to spare, TAOM's *Extra Fast Forward* button works in
co-op as well (CO42, `ExtraFastForwardFeature.cs`). And a campaign that was hosted before can no longer stand still behind a menu
that nobody sees (CO43, `ServerMenuFeature.cs`). The server's window, which runs behind the others, also takes no input there any
more (CO44, `ServerInputFeature.cs`): a game controller reached it, so a button press in the host's own game could click on the
server's map too and change the time for both players.

1.10.1 adds a check to the server's log (CO46, `BattleListsFeature.cs`, with Coop's rule in `Core/Coop/BattleLists.cs`). A player
was sent back to the map from a battle with "your party's troop reserve was not received": Coop's server had made that party's list
of men for the battle with nobody on it, and Coop says why only at a log level it never writes. Now the server's S&S log says, for
each player's party in a battle, how many of its men would be on that list and why the others not: when the party comes into the
battle, when Coop readies it, and whenever that changes, with what changed it. A list that would be empty is a warning with
everything the game holds about the party.

## What two players can do

| Goal | How | Who builds it |
|---|---|---|
| Merge families | In Coop's player conversation the clan leader is asked *join clan* (or the two players marry). Coop moves the joining player, their family, companions, parties and caravans into the other clan. Coop allows it only when the joining clan has no other player, the other player leads their clan, the joining clan holds no fief, is in no kingdom (not a vassal, mercenary or ruler), its wars match the other clan's, and the companions, workshops and parties fit the other clan's limits. Coop's conversation also offers leaving or removing a player from a clan. | Coop (no mod code, CO11) |
| Become siblings | Not built (CO11). Merging into one clan already makes the two players one family in the game's sense (clan members, shared fiefs and finances). | — |
| March together | The player who wants to follow starts the conversation with the other player's party (click on it) and picks **"Let's march together: I will follow your party. (Scarcity & Steel)"**. When the conversation ends their party follows the leader's party on the map; the leader steers. | This mod (below) |
| A real army | Both clans in the same kingdom (or one clan after *join clan*, in a kingdom). The leader creates an army as usual (the game requires calling at least one other party, which costs influence); the other player then meets the army leader's party and picks Coop's *join army*. Army members move with the army leader in the game's own way. | Game and Coop |
| Command own troops in a shared battle | When both players' parties are in the same battle, Coop gives each player their own troops. A marching follower reaches the leader's battles through the game's join menu (below). | Coop |
| Defend a siege together (1.6.0) | Both players at war with the besiegers and not with the town. Each can break in ("Break in to help the defenders") before the assault, as before, and now also while the assault is being fought, when Coop used to grey the option out with "Not available while a player is involved in this siege." (CO31). A player who breaks in during the assault joins the running siege battle from inside the walls, through the game's join menu. Players inside wait together (time runs on the shared clock); when the besiegers assault, Coop puts every connected player inside on the defending side and both get the defence prompt. Coop used to freeze the besieging lord while a player who had broken in before the assault waited inside, so that assault never came; it no longer does (CO32). | Coop, with this mod's two fixes |
| Duel each other (1.5.0) | Both players enter the same town's tournament (each chooses to join in Coop's tournament screen). Round one is then fought one against one and the two players are drawn against each other in its first match, so the tournament opens with a live duel, each player controlling their own fighter. Tournament fights never change a hero's health, so both are as before afterwards. This is a tournament duel, not a duel you can challenge anywhere: Coop has no player-versus-player fight outside tournaments (its practice fights are switched off), and a duel of our own would need about ten private hooks into Coop's tournament session plus a challenge protocol, which can't be tested without two players and where a mistake could jam a town's tournament (CO30). | This mod (the draw) on Coop's shared tournament |

## Features and settings

| Feature (id) | What it does | Settings (default) |
|---|---|---|
| March together (`coop.march`) | Co-op only. One line in Coop's player conversation, shown to the player who started it (Coop gives its options only to that player) when the other party is the other human player's, the meeting is not hostile, the two are not at war and the picker's party is in no army; hidden if the other party already follows the picker. Picking it only records the leader on the picker's machine, sends the leader a plain direct chat line ("<name> marches with your party (Scarcity & Steel)") and answers with a short line ("You will follow <leader>'s party when you leave this conversation…") that leads back to Coop's options; the player leaves with Coop's *I must leave now.* While marching, the line reads **"I will go my own way now. (Scarcity & Steel)"** and ends the march. | `coop.march.enabled` (true) |
| Following | After the conversation, whenever the follower's party has nothing to do (holding, or its last order done) and has been idle `resume_seconds` with the campaign running, the follower's game gives it the game's own follow order (the call of a follow click: escort the leader's party). Any order the player gives pauses the march (message); it resumes when that order is done (message). A click on the own party (stop) is an order that is done at once, so the march resumes after `resume_seconds`. When the leader goes into a town, castle or village the follower stops outside (message) and follows again when the leader comes out; to go in too, click the settlement. Never an order while the follower's party is in a battle, an encounter, a settlement, a conversation, a menu, a siege or a mission, or is in an army; the march never sets `Army` or `AttachedTo`. | `coop.march.check_seconds` (0.5, 0.1–5), `coop.march.resume_seconds` (1, 0–30) |
| Joining the leader's battles | When the leader's party fights a field battle on land within `join_distance` of the follower's party and the follower is not in it, the march gives once per battle the order a click on that battle gives (go to the leader's party). The game's encounter then opens the join menu and the player chooses (help a side, or leave; leaving makes the march follow again, and the same battle is not tried again). If the battle ends before arrival, the order is switched back to following at the next check. | `coop.march.join_battles` (true), `coop.march.join_distance` (3, 0.5–15; 3 is the game's own radius for parties joining an encounter) |
| Stops | The march ends with a message to the follower and a direct chat line to the leader ("<name> goes their own way (Scarcity & Steel)") when: the follower picks *I will go my own way now* or types `!march stop` (also `!march off` or `!unfollow`) in Coop's chat box from anywhere (the line is not sent), the leader is dead, captured, no longer a player or has no party, the two are at war, the leader's party is in an army or a siege, the follower's party is in an army, or the setting is off. It also ends, silently for the leader, when the session or game ends (loading a save, leaving the session). | — |
| Break in during an assault (`coop.siege.break_in`, 1.6.0) | DECISIONS CO31. Coop greys out "Break in to help the defenders" while a player defends a settlement whose walls assault is running. While that assault is being fought, no player is among the besiegers and the player's own party is in no battle, the option gets back the state the game gave it (so the game's own reasons to grey it out, such as too few men, still apply). The break-in then runs Coop's own way: the server pays the usual losses and lets the party in, and the game's join menu for the running battle opens; *help the defenders* joins the running siege battle. "Assault the siege camp" stays blocked: it joins from outside and turns the assault into a battle Coop doesn't drive. Log: "[coop.siege] <town>: breaking in stays available while its assault is fought (CO31)." | `coop.siege.break_in` (true) |
| Besiegers still assault (`coop.siege.free_besiegers`, 1.6.0) | DECISIONS CO32. Decided on the host. A player who breaks in before the assault restarts their encounter with the besieging lord, and Coop held that lord as if in a conversation until the player left: the besiegers could not decide to assault while the player waited inside, and a second player breaking in was told "You cannot interact with the party while another player is interacting with it". The hold is now skipped for a player inside the settlement the lord besieges, as in single-player. Server log: "[coop.siege] <town>: the besieging party <lord's party> is not held for a player inside the walls; the besiegers keep deciding when to assault (CO32)." | `coop.siege.free_besiegers` (true) |
| Troops that appear off the map (`coop.stray_spawns`, 1.7.0) | DECISIONS CO33. Every battle, every machine. When the place the game is about to give a soldier is within a metre of the scene's corner (0, 0) and outside the battle area, the soldier gets instead his side's reinforcement point for his troop's formation (the game's own spawn frame), or failing that the place a soldier of his side was last built on the map, or where one stands. The base game never builds troops there. Coop's reserves were sent there on the machine that takes a battle over: its fielding sets neither a place nor a formation, so the game asks the side's deployment plan, which that machine never made, and its centre is (0, 0). The engine then puts such a soldier on the nearest walkable ground it finds (in the autotest's scenes some 700 and 1,300 m from the corner), which in the user's siege was apparently out of the fight. Log: "[coop.stray_spawns] N soldier(s) the game would have put at the map's corner given their side's reinforcement point instead." In sieges, once a minute after deployment, when at least four in five of 20 or more attackers moved less than 2 m in that minute, the log says so, separately for the soldiers this machine runs (with how many of them wait at ladders or use engines, piles or ladders) and those another machine runs (at most 30 lines a battle): "[coop.stray_spawns] siege watch: ...". | `coop.stray_spawns.enabled` (true) |
| AI soldiers leave items on the ground (`coop.pickup_guard`, 1.7.1) | DECISIONS CO34. Co-op battles only (field battles, sieges, sally-outs), decided by the host, on every machine. Each human soldier's AI gets the game's own switch, `HumanAIComponent.ForceDisablePickUpForAgent()`, when the soldier is built and, every 2 s, if his AI was made anew since (the game makes a new one when a soldier's controller changes, as in Coop's hand-over). The switch only stops the AI's search for weapons, arrows and shields on the ground and the walk to one: players pick things up as before, and the stone piles and siege engines are used through their own machines. No patch. Log at the start: "[coop.pickup_guard] co-op siege: AI soldiers leave items on the ground (N so far)."; at the end: "[coop.pickup_guard] co-op siege: ground pickups switched off for N AI soldier(s) (M after the start); pickups after: 0 by them, X by other AI soldiers, Y by players; Z stone(s) or fire pot(s) taken from the piles." The cost: AI soldiers don't re-arm from the ground in co-op battles (siege defenders have had 4x-8x their ammunition since 1.7.0). |
| A horse that leaves before its rider is seen (`coop.newborn_guard`, 1.12.1) | DECISIONS CO47. Every battle, every machine. The game hides a new soldier until he and his horse are loaded, and crashes if the horse is taken away in that moment. In a co-op battle with 2,000 soldiers and horses, Coop holds new ones back and later applies their arrival, death and departure in one step, which did just that. Before a horse or rider is taken off the field, the mod now ends the other's wait with the game's own switch (`Agent.SetRenderCheckEnabled`) and shows him. Log at the end of each battle: "[coop.newborn_guard] last battle: N horse(s) or rider(s) taken away before the other was on screen; most soldiers and horses at once M." | `coop.newborn_guard.enabled` (true) |
| Player duels in tournaments (`towns.tournament_duels`, 1.5.0) | DECISIONS CO30. When two or more players enter the same tournament, round one becomes matches of two (eight for the game's field of 16, a format the game's own draw also produces by chance) and the players are drawn first, so the first two players meet in match one, the next two in match two, and an odd player out faces the first fighter drawn after them. The rest of the tournament is the game's own. Only with at least two players and an even field of four or more, and only while round one is still the empty round the game just built for that field; otherwise the game's draw stands. The log line: "[towns.tournament_duels] 2 players entered the tournament in <town>: round one is one against one and the players are drawn against each other." Single-player is unchanged (one player). `sns.status`: "co-op tournaments entered by two or more players open with one-against-one matches between the players". | `towns.tournament_duels.enabled` (true) |
| Parties near players react in time (`coop.map_reactions`, 1.7.6) | DECISIONS CO35. In single-player the game offers every party a turn each frame, and the party's own timer makes that a new decision every 5 to 10 in-game minutes. Coop's server visits 100 parties at most every tenth of a second, in turn, so each party of a campaign decides once every one to two seconds: two hours and more of campaign time on fast-forward (measured: 2.1 to 3.3 hours between two decisions of a lord being chased). After Coop's round, every party within the distance of a player's party on the map now gets the game's own turn (`MobilePartyAi.Tick`) again; its timer still decides whether that is a decision. That goes for lords, caravans, villagers and bandits, so those who hunt players react as quickly too. | `coop.map_reactions.enabled` (true), `coop.map_reactions.distance` (30 map units, 10-100) |
| The server closes after the host (`coop.server_close`, 1.7.6) | DECISIONS CO36. Only in a server that a host's game started (Coop passes it that game's process id). While the host's game runs, or anybody is connected, nothing happens, so a friend can play on after the host has left. Host quit and nobody connected: half a minute later it saves the campaign as `coop_closed_1`, `_2` or `_3` through Coop's own save-and-stop, then quits. Host's game crashed, or the friend was the last to leave: it waits the minutes of the setting first, so people can come back. Somebody connects: it stays. Nobody ever played: it quits without saving. The save fails three times: it stays open and says so in its window and log. | `coop.server_close.enabled` (true), `coop.server_close.wait_minutes` (10, 1-120) |
| Battles of a single-player save end for everybody (`coop.loaded_battles`, 1.9.0) | DECISIONS CO39. Every co-op campaign begins as a single-player save, and somewhere on its map parties are fighting at that moment. Coop tells the players about a battle by its id; the game gives battles none, so Coop left these out and the players' games kept them for good: two parties standing in a fight that was long over. Coop's server now gives each of them an id as soon as the campaign is loaded, before Coop lists what is in it. Battles that begin later get theirs from Coop, as before. Log: "[coop.loaded_battles] N battle(s) that were going on in the single-player save got an id ...". | none |
| Fast-forward runs at the server's pace (`coop.pace`, 1.9.0) | DECISIONS CO40. A player's calendar runs on its own and Coop corrects it by the server's four times a second: a little ahead it is slowed by up to a quarter, about a second ahead it stands still until the server has caught up. A server that can't keep up with fast-forward, such as one with Middle-earth's 3,500 parties, made the player's map run for two seconds and stand for two, over and over. Now the player's game finds the pace the server really has from those corrections and runs its own fast-forward at it; when the server gets faster, so does the player. The date and time stay the server's. `sns.status` says how fast it runs. | none |
| No names over parties in the server's window (`coop.server_map`, 1.9.0) | DECISIONS CO41. Coop's server has a map of its own, in its window, on which every party of the campaign counts as seen. The game drew, placed and sorted the names of all of them in every frame, and searched the whole list whenever a party entered a town. In Middle-earth that took more than half of the server's time, so a day at fast-forward lasted 50 to 58 seconds instead of 24 to 27. Once the server's map is open, the mod takes that one view off it. The players' games show names over parties as always. Log: "[coop.server_map] the server's own map shows no names over parties ...". | `coop.server_map.no_party_names` (true) |
| Extra Fast Forward in co-op (`coop.extra_fast_forward`, 1.9.0, Middle-earth only) | DECISIONS CO42. TAOM's map bar has a fourth time button, twice as fast as fast-forward, and hides it from co-op players. With this mod both have it. A press sends the server a request (`SnsNet` topic `time.speed`); the server presses the same button of its own, so the host's TAOM settings say how fast it is, and time runs faster for everybody. The fast-forward button goes back to the ordinary speed. While time runs fast, each player's game asks for the server's speed every five seconds; with the answer it lights the right button and knows what `coop.pace` may go up to. Coop's `allowClientTimeControls`, when the host has switched it off, holds here too. TAOM's keys for it (E, Ctrl+Space) have no effect in co-op, as in TAOM alone: E also turns the camera. Log: "[coop.extra_fast_forward] a player chose Extra Fast Forward ..." on the server, "the server's fast-forward runs at 8 times ..." in the players' games. | none |
| No menu in the server (`coop.server_menu`, 1.9.0) | DECISIONS CO43. Behind an open game menu the game lets the calendar run but gives the campaign no time: no party moves, thinks or fights. In the server nobody would ever close one. One opened when a campaign was hosted for the second time and its single-player character had been saved in or at a town: the remnant of that character's party, which Coop had taken off the map, came back from the save as an active party and entered the town. The server now puts this remnant to rest after loading, and closes any other menu that opens in it. Log: "[coop.server_menu] the party of the single-player character ... put to rest", or a warning that names the menu. | none |
| Why a player's battle list is empty (`coop.battle_lists`, 1.10.1) | DECISIONS CO46. Coop's server only; it only writes to the log. For each player's party in a battle: how many of its men Coop would put on the list it sends that player's game (Coop's rule: not killed, not routed, and wounded only as a player's own hero while Coop lets wounded players fight), and why the others not, with each hero's health. A line when the party comes into the battle, when Coop readies the battle for a player, and whenever the list's size, a hero's place or the game's lock for an auto-resolve changes, with what changed it. A list that would be empty before any fighting is a warning, with the party's members and Coop's option. | none |
| The server's window takes input only in front (`coop.server_input`, 1.9.0) | DECISIONS CO44. Coop keeps its server running behind other windows. The game there still read the game controller, which every program gets, so a press of a gamepad button, in the host's own game or anywhere else, reached the server's map: a click there sets the time to play, other buttons stop or speed it, and Coop applies that for every player. The server now asks Windows five times a second whether its window is in front; behind others it gets the game's empty input, the one the game uses while an on-screen keyboard is open. Brought to the front, it takes input as before. On by default (`coop.server_input.enabled`). | This mod |

## Where each part runs

| Part | Runs |
|---|---|
| Conversation lines `sns_coop_march_offer`, `sns_coop_march_leave` (player, input token `coop_player_party_interaction_initial`, priority 10000 like Coop's, so they come after Coop's options) and the reply `sns_coop_march_reply` (back to that token) | Registered on every game with a player and Coop loaded (session launch); their conditions are true only on a co-op client, during a Coop player conversation in its first-options phase (Coop's `PlayerPartyInteractionDialogState`, read by reflection; if it or its line `coop_player_party_interaction_initial_line` is missing, the lines never show and the log says so once per campaign). |
| March checks (`CoopMarchFeature.OnApplicationTick` → `MarchRules.Decide`) | Co-op client of the follower only, every `check_seconds` while a march exists. Never on Coop's server process or in single-player (no line can start a march there, and every check stops a march outside a co-op client). |
| Orders: `SetMoveEscortParty(leader, nav, false)`, `SetMoveEngageParty(leader, nav)`, `SetMoveModeHold()` on the follower's `MobileParty.MainParty`, navigation type from the game's `NavigationHelper.CanPlayerNavigateToPosition` | Follower's client, exactly as the map clicks call them. Coop sends these orders to the server like every other order of that player; the server's copy moves the party. |
| Notice to the leader | Follower's client sends a plain (untagged) direct chat line through Coop's chat (`CoopChat.TrySendDirect`, the recruitment area's helper); the server routes it like any typed message. If the chat is not ready, the log says so once and the leader is not told. |
| War claims panel (Diplomacy, audit fix) | Players' games: the claim colours now use the local hero's current clan instead of `Clan.PlayerClan`. |
| Break in during an assault: two postfixes on the game's `EncounterGameMenuBehavior.break_in_to_help_defender_side_on_condition`, one ordered before Coop's postfix (priority first, before Coop's Harmony id `Bannerlord.Coop`) and one after it (priority last), 1.6.0 | Players' games, where the menu is shown (installed whenever Coop is loaded; acts only on a co-op client). Once per game start the mod logs the order Harmony runs the postfixes in, and an error if Coop's is not between ours. |
| Besiegers still assault: prefix on Coop's `ConversationPartyHold.TryEngage` (found by name, 1.6.0; working since 1.8.0) | Coop's server, where it holds parties. Coop passes its own ids (`PartyBase_...`), so the prefix asks Coop's object list for the parties behind them. If the method or the list can't be found the log says so once and the besiegers stay held, as Coop has it. |
| Troops off the map: a prefix on the game's `Mission.SpawnAgent` and the siege watch (`StraySpawnLogic`), 1.7.0 | Every machine, in field battles, sieges and sally-outs, for every soldier it builds (Coop builds a copy of another machine's soldier where that machine says, so the prefix leaves it alone). Coop's two postfixes on `SpawnAgent` announce the soldier after it is built, at the place the prefix gave. |
| Player duels: prefix on the game's `TournamentBehavior.FillParticipants` (1.5.0) | Acts only on the authority: Coop's server for a shared tournament (Coop builds the bracket there with the game's own `CreateTournamentTree` and `FillParticipants`), or single-player, where there is one player and nothing changes. Players are told apart with Coop's `HeroExtensions.IsPlayerHero` (by reflection, the recruiting rights' lookup). The game then fills the new round one in the order the prefix leaves. |
| Parties near players react in time: a postfix on the game's `Campaign.PartiesThink`, 1.7.6 | Coop's server only, on the worker thread the game runs that step on. Coop's own prefix on the same method runs its round first. An error in one party's turn leaves that party to Coop's round and is logged once. |
| Fast-forward at the server's pace, 1.9.0 | Players' games in a session, every frame of fast-forward on the map, after the campaign's own tick. No patch: it reads how far the calendar came (`CampaignTime.Now`, which also runs behind an open menu) and sets the game's own `Campaign.SpeedUpMultiplier`, which only the clock uses. |
| No names over parties on the server's map, 1.9.0 | Coop's server only, once, between two frames after its map has opened (`MapScreen.RemoveMapView`). No patch. Coop's handler for a player's new banner asks for this view and does nothing without it. |
| Extra Fast Forward: three postfixes on TAOM's `TimeAccelerationService`, found by name, 1.9.0 | Players' games in a session: whether the button is there, whether it is lit, and what a click on either fast-forward button does. The request and the query run on Coop's server, which calls TAOM's own method for the button. Without Coop, or should another TAOM have other names, nothing is patched and the log says so. |
| No menu in the server, 1.9.0 | Coop's server, between two frames: two cheap questions while all is well. No patch. The players' games are left alone. |
| The server's window takes input only in front, 1.9.0 | Coop's server only, five times a second between two frames: one question to Windows. No patch: the game's own switch for an on-screen keyboard (`Input.IsOnScreenKeyboardActive`) gives it the empty input while its window is behind others. The players' games are left alone; the test games do the same as the server. |
| Why a player's battle list is empty, 1.10.1 | Coop's server only: postfixes on the game's `MapEventSide.MakeReadyForMission`, `MapEventSide.MakeReadyForSimulation` and `MapEventParty.Update` (one number to read while no player is in a battle), and a check once a second. Coop's option for wounded players is found by name; `check-coop.ps1` checks it. |
| The server closes after the host, 1.7.6 | Coop's server only, checked once a second on its main thread. No patch. Coop's list of connected players and its save-and-stop are found by name (reflection); without them the server stays open, as before, and the log says so. |

## How state reaches both players

Nothing new travels. The march exists only in the follower's game; its orders reach the server as ordinary party
orders through Coop, and the leader sees the follower's party move in their game as with any player order. The leader
learns about the march from the visible direct chat lines. The leader's game runs nothing of this feature. No
`SnsNet` message, hidden chat tag or Harmony patch is involved in the march; `PartnerRightsChatPatches.cs` is
unchanged.

Player duels (1.5.0) send nothing of ours either. The server draws the bracket, with round one changed by the
prefix, and Coop sends it to the players and plays every match a player is in live, each player controlling their
own fighter, as for every shared tournament.

Co-op sieges (1.6.0) send nothing of ours. The break-in option is a menu condition on the player's own game; what
follows is Coop's own break-in, join and mission start. Not holding the besieging lord is a decision on the server,
which owns the AI; the lord's assault then reaches the players through Coop's assault start, as any assault does.

The two server features of 1.7.6 send nothing of ours. Where parties go reaches the players through Coop's own movement
sync, and the closing save is an ordinary Coop save of the whole campaign.

Extra Fast Forward (1.9.0) travels as the mod's own messages (`SnsNet`, hidden lines in Coop's chat): a request when a player
presses one of the two buttons, and a question with a one-word answer every five seconds while time runs fast. Whether time runs
at all, and the clock itself, stay Coop's.

## When a march ends (1.3.0, DECISIONS CO24–CO29)

- Whatever ends a march (`!march stop`, *I will go my own way now*, war, the leader in an army or a siege, the leader
  gone or offline, the setting off, or following a third player), the march's own order on the leader's party
  (following it, or going to its battle) is taken back as soon as the follower's party may be given orders: the party
  stops where it is, with `SetMoveModeHold()`, the call a click on the own party makes. An order the player gave since
  is left alone. Not when the session itself ended, nor when the follower's party is in an army (the army moves it).
- Once per session, when the follower's party is first free on the map with no march running, a follow order on
  another player's party that came back with a saved game or a new connection is taken back the same way, with "Your
  party no longer follows <name>'s party: a march together ends with the session…". Coop knows a hero as a player's
  only once that player has joined, so if the leader joins later the order is watched until they do, and left alone
  if the player gives the party another order first.
- A take-back that has to wait (the party in a town, a menu or a battle) is tried every frame, so it comes in the
  first frame the party is free, before the player can click anything.
- The leader is told about the end with "<name> goes their own way" except when the leader is gone (an offline player
  gets Coop's "not connected" error instead) or follows us.

## Save safety

Nothing is saved: `CoopMarchBehavior` has no save keys, and the march is cleared when a campaign starts, loads or ends.
Loading a save or rejoining the session ends the march (the follower picks the line again). Removing the mod leaves
nothing behind. The game saves a party's follow order with the party; since 1.3.0 a follow order on another player's
party left in a save is taken back once per session (above).

Player duels (1.5.0) save nothing: the prefix only changes a bracket the game is drawing. A campaign saved with 1.4.0
loads as before, and its next tournament that two players enter opens with their duel.

Co-op sieges (1.6.0) save nothing: a menu condition and a hold that is skipped. A campaign saved with 1.5.0 (PreDef)
loads as before and gets both settings at their default, on.

The server's closing (1.7.6) writes an ordinary co-op save (`.sav` and Coop's `.json`) under its own three names, so no
save of the player's is replaced; an ironman campaign is saved under its own name, the only one it has. Quicker decisions
save nothing.

## Co-op risks and limits

- Only the player who starts the conversation sees the lines (Coop shows its options only to them); the other player
  sees Coop's waiting text. To follow, start the conversation yourself.
- Settings are the host's. A follower who wants to stop types `!march stop` in Coop's chat box, from anywhere, or picks
  *I will go my own way now* in a new conversation with the leader (or joins an army); the host can switch
  `coop.march.enabled` off for everyone. The start, pause and reply messages name the command.
- Battle joining is the riskiest part. Going to the leader's party while the leader is in a battle is what a click on
  that battle does, and Coop's server lets an encounter with a party in a battle through as "joining a battle". If the
  battle ends in the instant the follower arrives, the encounter can become Coop's ordinary player conversation once:
  never a fight (war is checked first and Coop's conversation still asks), and never a loop (one order per battle,
  switched back to following within `check_seconds`; following never starts an encounter). Battles at sea and siege
  assaults are left to the player. Switch `coop.march.join_battles` off to leave every battle to the player's click.
- Following is the game's own follow order: a slower follower falls behind (the leader can wait), and the follower's
  party moves at sea only if both parties are at sea (or both on land).
- A follower inside a menu, town or encounter is never given orders, so the march only resumes after the player has
  left it (the game itself holds the party after a menu or conversation).
- The pause message comes once per player order. A hold (the player's stop click, or the hold the game and Coop give
  after a menu or conversation) is not a pause: the march simply follows again after `resume_seconds`.
- Two parties never follow each other: the line is hidden while the other party already follows yours (Coop sends
  every party's order to every game), and a march ends with a message when the leader's party follows ours. Coop holds
  both parties while they meet, so the follow is not always visible when the line is offered; if both marches still
  start, the player whose hero id sorts later lets go, decided the same way in both games, within one check.
- The leader's nearby battle is joined only while the march itself runs (following, or idle for `resume_seconds`): an
  order of the follower's own is never replaced. An order to follow or go to another party counts as running even
  while that party stands still.
- When the leader goes into a settlement, the check runs at once (not only every `check_seconds`), so a follower right
  behind stops outside instead of following the leader in.
- The line is not offered while the other party is in an army or a siege (the march would end at once).
- The stop command is named in messages only when Coop's chat box could be hooked; otherwise they say to talk to the
  leader. Only the follower can end a march: the leader's `!march stop` says so.
- Player duels (1.5.0) come only with a tournament: there is no duel on the map or in a town, and no way to challenge
  the other player (CO30). Only round one is changed; the rest of the tournament is the game's own. Health is never
  changed by tournament fights, so a duel needs no healing afterwards.
- The duel draw needs Coop's `HeroExtensions.IsPlayerHero` on the server. If a Coop update renames it, no one counts
  as a player there (logged once) and the tournament uses the game's own draw.
- The draw follows what Coop (v0.1.8 and v0.1.9) does with a shared tournament (its server draws the bracket with the game's own
  methods), read from Coop's source; not yet seen in a two-player session.
- Quicker decisions (1.7.6) cost the server a little time per party near a player; the tests had at most 47 of them at
  once. They work for everybody: a stronger lord near you also sees his chance sooner.
- The server closes itself only when it can count the players and Coop's save is done. It can't tell a short break from
  the end of the session: if the host quits and comes back, hosting again offers the newest save,
  `coop_closed_N`. To keep the server running without the host's game, switch `coop.server_close.enabled` off.

### After *join clan*: places that assume each player leads their own clan (CO19)

Coop's *join clan* makes the joining player (B) a member of the other player's (A) clan. What the mod does then:

| Area | What happens for B | Status |
|---|---|---|
| `Clan.PlayerClan` on B's game | Coop sets it only when a player joins the session, so until B rejoins it still names B's old clan. | War claims panel and skills windows use the current clan |
| Skills (`SkillTreeVM`, `SkillRequestClient`, `SkillAwardBehavior`, `PlayerHeroes`) | The skills windows use the local hero's current clan, not `Clan.PlayerClan` (which stays B's old clan until B rejoins), and never list the other player's character. Coop moves B's companions and family into A's clan; the server now lets a player develop every companion and family member of the clan their own character belongs to, so both A and B develop the merged clan's people (CO23). Each player's own character stays theirs alone. | Fixed by the lead |
| Party size (`party.size`) | B is no longer the clan leader, but every human player's hero counts as a leader for the clan-tier bonus (CO20), so B keeps a leader's party size at A's clan tier. | Fixed by the lead |
| Governance and food | Only A (the clan's leader) sets tax rates and food decrees at the clan's fiefs; B sees the usual "only <lord>…" explanation, unless B governs the town (food). | As designed |
| Recruiting rights | B recruits at the clan's fiefs as the owner clan (no *Ask* option there); answers recorded earlier stay in the table and apply again only if B leaves the clan. | As designed |
| Army templates (`TemplateRecruiting`) | Unrelated to joining: on Coop's server `Clan.PlayerClan` is not a player's clan, so companion-led parties of players' clans could follow AI templates. Now any party led by a human player's hero or belonging to a clan a human player leads follows none (CO21). | Fixed by the lead |

- A battle can send a player back to the map with "your party's troop reserve was not received": seen once, on 2026-12-17 in
  Middle-earth, after the player took over a lore character on joining and won a tournament. Four test runs of the same battle,
  one from that session's own autosave, fought normally, so the cause is not known yet. The server's S&S log now says what the list
  held (CO46). Restarting the hosted game from its latest save and joining again brings the battle back.

## Playtest checklist

Two players on the map, not at war, neither in an army. "B" follows, "A" leads.

| Do | Expect |
|---|---|
| B clicks A's party. | Coop's conversation with A; after Coop's options, *Let's march together: I will follow your party. (Scarcity & Steel)*. A sees Coop's waiting text and no line of ours. |
| B picks it. | Reply "You will follow A's party when you leave this conversation…", then Coop's options again, now with *I will go my own way now.* The conversation stays open. A's chat shows "B marches with your party (Scarcity & Steel)". |
| B picks *I must leave now.* and lets time run. | About a second later B's party follows A's; B sees "You march with A's party…". |
| A moves around the map. | B's party follows; A's movement is never changed. |
| B clicks a point on the map. | "March with A paused…"; B goes there; about a second after arriving, "You follow A's party again." |
| A enters a town. | B stops outside: "A went into <town>: your party waits outside." When A leaves, B follows again. |
| A attacks bandits with B within about 3 map units. | B sees "A is in battle: your party moves there…", then the game's join menu. *Help* puts B in the battle with their own troops; *Leave* makes B follow A again and B is not sent to that battle again. |
| Host switches `coop.march.join_battles` off; A fights again. | B keeps following and gets no join order. |
| A joins an army, or besieges a settlement. | B: "March with A ended: their party …"; A's chat: "B goes their own way (Scarcity & Steel)". B's party stops where it is (it does not trail the army or walk to the siege camp). |
| B marches with A and, without clicking anywhere, types `!march stop`. | B: "You go your own way…"; B's party stops where it is and no longer follows A, into towns or anywhere. |
| B marches right behind A; A rides into a town. | B stops outside, never goes in after A. |
| B (marching) clicks a village a little way off; on the way A attacks bandits within 3 map units. | B carries on to the village; once there and idle for a second, B moves to A's battle if it still runs. |
| B starts a conversation with A again and picks *I will go my own way now.* | Reply and message "You go your own way…"; A's chat line; B's party stays where it is. |
| B marches with A again, rides off somewhere with a click, and types `!march stop` in the chat box (any channel). | The line is not sent; B: "You go your own way…"; A's chat: "B goes their own way (Scarcity & Steel)"; B is not taken back to A. `!march stop` when not marching: "You are not marching with anyone." |
| B (marching) is attacked by bandits. | No order while B is in the battle or its menus; after it B follows again. |
| A starts the conversation with B while B already follows A. | A does not see *Let's march together* (B already follows A). |
| Save on the host, reload, rejoin. | No march. If the save still had B's party following A, B sees "Your party no longer follows A's party: a march together ends with the session…" and stays where it is. |
| Single-player with Coop disabled; talk to a lord. | No line of ours anywhere; nothing in the log about marching. |
| (1.5.0) A and B both join the same town's tournament in Coop's tournament screen. | Round one has eight matches of two, and match one is A against B, fought live, each controlling their own fighter; the other matches go as usual. After the tournament both heroes' health is what it was before. The server log has "[towns.tournament_duels] 2 players entered the tournament in <town>: round one is one against one and the players are drawn against each other." |
| (1.5.0) Host switches `towns.tournament_duels.enabled` off; both join another tournament. | The game's own draw: the players may or may not meet in round one, in whatever format the game picks. No duel log line. |
| (1.6.0) An enemy of both players besieges a town; A is inside and the assault starts, A fights it. B arrives at the town. | B's "Break in to help the defenders" is available (no "Not available while a player is involved in this siege."). B breaks in, loses the usual few men, gets the join menu of the running battle and helps the defenders: B enters the running siege battle on A's side, with B's own troops. B's log: "[coop.siege] <town>: breaking in stays available while its assault is fought (CO31)." |
| (1.6.0) Another siege by the same enemy, before its assault: A and B both break in, one after the other, and wait inside. | Neither gets "You cannot interact with the party while another player is interacting with it". Time runs as usual; the besiegers build their engines and, when ready, assault; both A and B get the defence prompt and defend together. Server log: "[coop.siege] <town>: the besieging party ... is not held for a player inside the walls ... (CO32)". |
| (1.6.0) A player besieges a town; B arrives at it. | B's "Break in" and "Assault the siege camp" stay greyed out as before (a player among the besiegers). |
| (1.7.0) A and B defend a siege assault together; when the attackers' reserves are coming in, B quits the game (or loses the connection). | On A's machine the attackers' later reserves come onto the field at their reinforcement point and join the assault; none stand still away from the fight. A's log: "[coop.stray_spawns] N soldier(s) the game would have put at the map's corner given their side's reinforcement point instead." If the attackers on the ladders stop, A's log has "[coop.stray_spawns] siege watch: ..." lines a minute apart. Both run `ScarcityAndSteel-CrashReport.exe` (B before starting the game again) and send its zips. |
| (1.7.1) A and B defend a siege assault together, then fight a field battle together. | Neither game crashes. At each battle's start both logs have "[coop.pickup_guard] co-op siege: AI soldiers leave items on the ground (N so far)." ("co-op battle" for the field battle), and at its end "... ground pickups switched off for N AI soldier(s) ...; pickups after: 0 by them ...". Arrows, javelins and dropped weapons stay on the ground unless a player takes them; the defenders still throw stones and fire pots from the piles. If a game crashes anyway, both run `ScarcityAndSteel-CrashReport.exe` 1.0.1 (the player whose game crashed before starting the game again) and send the zips. |
| (1.7.6) The host walks a large army at an enemy lord with a few dozen men, at normal speed and on fast-forward. | The lord turns away at about 9 map units and keeps running; both players see the same. See also rows 21-24 of the [campaign AI checklist](campaign-ai.md#playtest-checklist). |
| (1.7.6) Play a while together. The host quits the game first, the friend a few minutes later. | While the friend plays nothing changes. About ten minutes after the friend left, the server's window saves ("Saving as coop_closed_1, then closing.") and closes. |
| (1.7.6) The friend leaves first, then the host quits. | The server's window saves and closes about half a minute later. Hosting again: `coop_closed_1` is the newest save, and it holds everything up to the end. |
| (1.12.1) Fight the biggest battle you can find, with many horsemen on both sides, to its end. | Neither game crashes. Both logs have "[coop.newborn_guard] last battle: N horse(s) or rider(s) taken away before the other was on screen; most soldiers and horses at once M"; N may be 0. |

## Decisions

| Decision | Reason |
|---|---|
| Merging families is Coop's own *join clan* (and marriage); no sibling relation is built (CO11). | Parents can only be written on the server and can't be undone; Coop then refuses leaving the clan for a player related to its leader; a player's hero may have no parents; Coop never syncs removals from a hero's children. |
| March together is built only from the calls the follower's own clicks make for their own party, on their own game (CO12). | Coop already sends a player's own orders to the server; nothing new to sync, no server code, no patch, no way to steer the other player's party. |
| One line in Coop's conversation, local state only, back to Coop's options (CO13). | The conversation stays Coop's: it closes only through Coop's own *I must leave now.* |
| Follow only when the party has nothing to do; every player order pauses (CO14). | The player keeps full control of their party; the march fills idle time only. Idle time counts only while the campaign runs, so a paused game never overrides a fresh click. |
| Wait outside settlements (CO15). | The game's follow order walks into the leader's settlement; after leaving, the party would hold and follow straight back in. |
| Battles: one order per battle, the join menu decides, back to following if the battle is gone (CO16). | Same path as a click on the battle; the player chooses the side; at most one accidental conversation, never a fight or a loop. |
| Stops are told on screen and to the leader in plain chat (CO17). | Both players see what happens without a new channel; the leader's game needs nothing. |
| Nothing saved or synced (CO18). | A march is a session-long intent of one player; reloading ends it cleanly. |
| After *join clan*, only small display fixes here; the rest is listed for the owning areas (CO19). | Other packages own skills, recruitment and party size; their rules are design questions. |
| Player duels happen in co-op tournaments: with two or more players in the same tournament, round one is one against one and the players are drawn against each other; a third player faces a fighter. A challenge-anywhere duel is not built (CO30, 1.5.0). | The user asked that player characters can fight each other one against one, with health back to normal after the fight. Coop has no player-versus-player fight outside tournaments (its practice fights are switched off, in v0.1.9 too), and a duel of our own would need about ten private hooks into Coop's tournament session plus a challenge protocol, untestable without two players, where a mistake can jam a town's tournament. The tournament draw gives a live, health-safe one-against-one fight through code Coop already runs for every shared tournament. |
| Co-op sieges, break-in during an assault: the option keeps the game's own state while the walls assault runs, no player besieges and the player's party is free; Coop's own break-in, join and mission start do the rest; "Assault the siege camp" stays blocked (CO31). | The user's report and request. Coop's server pays break-in losses without a battle check, its join accepts either side while the battle is undecided, and its mission layer keeps a siege snapshot for late entrants. The camp assault would turn the battle into one Coop doesn't drive. Not tested with two players. |
| Soldiers the game would build at the map's corner get their side's reinforcement point; a siege watch logs stalled attackers (CO33, 1.7.0). | The user's report of attackers frozen after a player's game crashed in a co-op siege. The game's log showed reserves sent to (0, 0), outside the walkable area, after the hand-over, while Coop's log showed the battle still running. The place is fixed before the soldier is built because the engine moves a soldier built there at once, to ground of its own choosing (the first version moved soldiers found at the corner and never acted: the autotest showed none stays there). It uses the game's own reinforcement point and touches only soldiers the base game never builds there. The ladder freeze could not be reproduced on one PC (it needs a player's game to leave a running siege battle), so the watch is there to show what the next one looks like, counting apart the soldiers another machine runs, whose movement only copies that machine's. |
| In co-op battles the AI soldiers don't pick up items from the ground, through the game's own switch for it (CO34, 1.7.1). | The friend's crash report from the co-op siege: an access violation in the engine's box search for items near a soldier, which only the AI's pickup search calls, reading an item that was already gone. Coop removes and re-creates items on the ground and takes back pickups it cannot match (43 in the two minutes before the crash); the mod touches none. Which removal left the item listed is unknown, so the search that read it is switched off in co-op, where Coop was taking most of those pickups back anyway. |
| Co-op sieges, besiegers still assault: Coop's party hold is skipped for a player inside the settlement the party besieges (CO32). | The hold froze the besieging lord's AI, where the game decides assaults, for as long as a player who broke in waited inside, and it let only one player hold the lord. Found in Coop's source and the game's code. Until 1.8.0 the rule took Coop's id for the party's StringId and so never applied; since then the automated co-op player breaks into a besieged town and the server's copy of the lord is checked (`autotest.ps1 -Join`). |
| Parties near players get the game's own turn to decide every frame again; the rest of the map keeps Coop's round (CO35, 1.7.6). | The user's report: lords "just staying still and letting me catch them". Measured on a Coop server with a copy of the user's campaign, see COMPATIBILITY.md. Only the parties players can see need it; giving all of them a turn would undo the saving Coop's round was made for. |
| The server saves through Coop and closes itself once the host has quit and everybody has left (CO36, 1.7.6). | The user's request for no lingering processes. Coop's own save-and-stop writes the players' file too and refuses new joins while it saves; ending the process from outside would lose whatever was played since the last save. |
| The server's log says what list a player's party would take into a battle, and warns when it would be empty (CO46, 1.10.1). | The user's report of being sent back to the map from a battle against 11 looters. Coop's server had made the party's list with nobody on it and says why only at its debug level, which it never writes. Only the game's own methods are patched: no new patch of Coop's code. |
