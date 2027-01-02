# Scarcity & Steel – developer guide

Everything a contributor (human or agent) needs to add or change a feature without re-researching the game or
Coop. Read it fully before writing code.

## 0. A new development PC

The source is at <https://github.com/TelemanusPax/Bannerlord_Scarcity_coop>, branch `main`. The repository is public
(DECISIONS P12).

1. **Install** Git, the .NET SDK 10 (10.0.402 built 1.8.0; it also runs the tests and fetches .NET Framework's reference
   files by itself) and Bannerlord v1.5.7 from Steam, started once. The mod compiles against the installed game. Without
   it only the core library, the tests and the crash-report exe build: about 80 errors like "The type or namespace name
   'Vec3' could not be found" mean that the build doesn't find the game.
2. **Clone:** `git clone https://github.com/TelemanusPax/Bannerlord_Scarcity_coop.git`. Pushing needs a sign-in to that
   GitHub account, which the user does.
3. **Set the identity** in the cloned folder before the first commit, so that no private name or address gets into the
   public history: `git config user.name "TelemanusPax"` and
   `git config user.email "135677575+TelemanusPax@users.noreply.github.com"`.
4. **If the game isn't in Steam's default folder**, give its path to the build
   (`-p:GameFolder="D:\SteamLibrary\steamapps\common\Mount & Blade II Bannerlord"`) and to the scripts: `-GameFolder` for
   `autotest.ps1` and `deploy.ps1`, `-Game` for `check-coop.ps1`, `check-patches.ps1` and `test-setup.ps1`. `dump-api.ps1`
   has it in line 11.
5. **Build and test** (section 3), then run `check-patches.ps1` and, with Coop installed, `check-coop.ps1`, before changing
   anything.

* **The first setup handed out from a new PC needs a new version number** (DECISIONS ST13). Its *mod build* isn't the old
  one even when nothing was changed: a clone gives every text file Windows line endings, the old PC's folder had a mix,
  and ten of those files are part of the mod. Until then both players use the exe from the old PC.
* **Not in the repository:** `artifacts\` (all the build makes, the exes included; the 1.7.6 setup can be built again from
  commit e86563e), Coop's files and source, and saves, settings and logs. Keep it that way: saves and logs hold Steam ids
  and names.

**The PC of 1.11.0** (a new laptop, set up 2026-12-25): Windows 11, 32 GB of memory, Core Ultra 7 255HX, RTX 5070 Ti; the game
v1.5.7, Coop v0.1.9 and TAOM v2.0.42.3 with its CoopCompat in Steam's default folder. What differs from the notes above:

* .NET SDK 10.0.405, without the .NET 8 runtime: run the tests with `DOTNET_ROLL_FORWARD=Major` set.
* A fresh clone fails once with MSB3644 in the RTS projects, because the four share one `obj` folder: run
  `dotnet restore <project> --force --no-dependencies` for each of them, one after another, then build.
* No `ildasm` (no Windows SDK; `tools/dev/peek` does its work, section 3) and no `gh`.
* The user's Documents folder is in OneDrive: their game uses `OneDrive\Documents\Mount and Blade II Bannerlord`, a game the
  test script starts uses `Documents\Mount and Blade II Bannerlord`. The user's campaign saves are in the first.

## 1. Targets

| Thing | Value |
|---|---|
| Game | Mount & Blade II: Bannerlord **v1.5.7** (changeset 125802), Steam, `C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord` |
| Coop | Bannerlord Coop **v0.1.9** (module Id `Coop`, Workshop item 3770450698; v0.1.8 until 1.7.6). Targets game v1.5.7. |
| TAOM | Tales from the Age of Men **v2.0.42.3**, for the Middle-earth edition only (modules `TAOM.Dependencies`, `TAOM_Map`, `LOTRLOME_Armory`, `TAOM`; with Coop also `TAOM.CoopCompat` v2.0.42.3). Read its installed files when a feature meets them; never copy from them, change them or put them in this repository (DECISIONS ME3). |
| DLC | War Sails (module `NavalDLC`, **v1.3.7**) on or off, the same for everybody in a session (DECISIONS WS1 to WS6). Test both. Its types are only reached by name: the projects have no reference to it. At sea `Mission.IsFieldBattle`, `IsSiegeBattle` and `IsSallyOutBattle` are all false, and there is no `BattleEndLogic`; ask `IsNavalBattle` (ships) and `IsNavalRaidBattle` (a landing). The game drops the module without a word when the signed-in Steam account doesn't own it: `autotest.ps1 -WarSails` stops then. Coop refuses FastMode and accepts BirthAndDeath on or off; the setup starts without them. |
| Runtime | Client: .NET Framework 4.7.2+ (`bin\Win64_Shipping_Client`). TaleWorlds assemblies are netstandard2.0. |
| Harmony | 0Harmony 2.4.2.0 (net472), same build Coop ships. Tested: with Coop loaded first our reference binds to Coop's copy, so only one copy is ever loaded. |

## 2. Layout and ownership

```
src/ScarcityAndSteel.Core/        netstandard2.0, NO game references. Pure maths, data, settings catalogue.
  Settings/                       SettingDef, SettingsCatalog, SettingsValues (owner: lead)
  Settings/Areas/*.cs             one settings file per feature area (owner: that area)
  Settings/Edition.cs, Editions.cs   the two worlds, Calradia and Middle-earth: other defaults, features that give way
                                  to TAOM's (DECISIONS ME1, ME4; docs/features/middle-earth.md)
  Army/ArmyTemplates.cs           Calradia's culture templates from the spec, and War Sails' Nords (shared; add members, never change existing
                                  ones); ArmyTemplates.MiddleEarth.cs has those of TAOM's peoples
  <Area>/                         pure logic per area
src/ScarcityAndSteel/             net472 game assembly
  SubModule.cs, Infrastructure/   lead only: Feature, FeatureHost, Settings, SettingsService, NetworkRole, Log,
                                  MissionAgents, SnsCampaignBehavior, ConsoleCommands; GameWorld says which world runs
  Features/<Area>/                game-facing code per area
src/ScarcityAndSteel.Rts/         RTS Camera, its Command System and MissionLibrary (MIT, Li Zhenhuan; DECISIONS RT1),
                                  built from source as ScarcityAndSteel.RtsLibrary/RtsAgent/RtsCamera/RtsCommand.dll
                                  (Rts.props, four csprojs). Upstream code: keep changes small and mark each with a
                                  "Scarcity & Steel" comment; git diff against commit 7c5ba1f shows them all
  ScarcityAndSteel/RtsHost.cs     the seam: switches, config filler and co-op rules the mod sets at start-up
                                  (Features/Rts/RtsBridge.cs, pure rules in Core/Rts/RtsRules.cs)
src/ScarcityAndSteel.Setup/       net472 console exe: ScarcityAndSteel-Setup, the players' co-op setup (lead only)
  Core/                           its game-independent parts, also compiled into the tests (Setup/SetupCoreTests)
  Setup.props                     everything both setups share, their revision (SetupRevision) included
src/ScarcityAndSteel.Setup.MiddleEarth/   the second exe, ScarcityAndSteel-MiddleEarth-Setup: a project file only, which
                                  compiles the same sources for the other edition (Core/SetupEdition.cs, DECISIONS ME2)
src/ScarcityAndSteel.CrashReport/ net472 console exe: ScarcityAndSteel-CrashReport, a player's crash files in one zip
  Core/                           what it takes and replaces, also compiled into the tests (CrashReport/CrashReportCoreTests)
tests/ScarcityAndSteel.Tests/<Area>/   xunit tests (net8.0) for Core
module/ScarcityAndSteel/          static module content (SubModule.xml, ModuleData, GUI)
docs/features/<area>.md           per-area notes that feed README, COMPATIBILITY, PLAYTEST, DECISIONS
tools/dev/dump-api.ps1            reflection dump of the installed game's API
tools/dev/check-patches.ps1       applies every Harmony patch class to the installed game, without launching it
tools/dev/rts-patches.ps1         applies the RTS camera's patches the way its submodules do (used by both checks)
tools/dev/check-coop.ps1          checks the module against a Coop build's DLLs (lookups, session check, shared methods)
tools/dev/release-manifest.ps1    writes a release zip's per-file SHA-256 list for the setups (Coop, TAOM.CoopCompat)
tools/dev/test-setup.ps1          runs the Calradia setup against a made-up PC; test-setup-middle-earth.ps1 the other one
                                  (both use setup-test-common.ps1)
tools/dev/stacks.ps1              .NET call stacks of a running or hung Bannerlord, with what Windows has on board
```

Rules: only edit files in your own area. Do not edit Infrastructure, SubModule.cs, csproj files,
Directory.Build.props or another area's files. Projects use SDK globbing, so new .cs files are picked up
automatically and need no csproj change. No new package references (the mod may depend only on official modules).
If you need an infrastructure change, implement a local helper in your area and mention it in your report.

## 3. Build, test, look up APIs

```
dotnet build ScarcityAndSteel.sln -c Release        # must end with 0 errors; keep warnings at 0
dotnet test tests/ScarcityAndSteel.Tests -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/dump-api.ps1 -TypePatterns "*.DefaultPartyWageModel;*.PartyWageModel" -NonPublic
```

* dump-api patterns are PowerShell `-like` wildcards on full type names, `;`-separated in ONE string. `-ListOnly`
  lists matching types. Output: `F` fields, `P` properties, `C` constructors, `M` methods.
* Method bodies (to learn vanilla formulas): ildasm, which comes with the Windows SDK's .NET Framework 4.8 tools:
  `& "C:\Program Files (x86)\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\x64\ildasm.exe" /text /nobar /item="TaleWorlds.CampaignSystem.GameComponents.DefaultPartyWageModel::GetTroopRecruitmentCost" "<game>\bin\Win64_Shipping_Client\TaleWorlds.CampaignSystem.dll"`
  (SandBox types live in `Modules\SandBox\bin\Win64_Shipping_Client\SandBox.dll`.)
* Without ildasm: `tools/dev/peek`, a small reader of our own. Build it once, after the
  solution: `dotnet build tools/dev/peek/peek.csproj -c Release`. Then `tools\dev\peek\bin\Release\net10.0\peek.exe` with
  `m SettlementNameplateVM::CalculatePosition` (a method as pseudo code; `m Type` for all of a type), `s Type` (its members),
  `t text` (types by name), `u Type::Member` (who uses it), `str text` (who has that text). `--coop` reads Coop's DLLs instead. A game
  elsewhere: set the environment variable `BANNERLORD` to its folder. Its output is for reading, never for copying.
* Coop source (v0.1.9, read-only reference, licence forbids copying code into this mod): the tag's source archive on the
  Coop team's GitHub page (`Bannerlord-Coop-Team/BannerlordCoop`). Ask the user before downloading it, unpack it into an
  empty folder outside the repository, and never run anything from it. Read it only to check whether something is
  synchronised; never copy code from it or from any other mod.
* Never copy into the game folder, never launch the game, never touch saves. The lead deploys and runs launch tests.
* The build stages the full module in `artifacts\module\ScarcityAndSteel`.
* After changing or adding a Harmony patch, run
  `powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/check-patches.ps1`. It loads the staged module and
  the installed game assemblies into a throwaway PowerShell process and applies each patch class the way
  FeatureHost does. It expects 0 failed; classes whose Prepare() needs Coop's assemblies show as skipped. It never
  writes to the game folder or the mod's log. Add `-CoopBin '<Coop>\bin\Win64_Shipping_Client'` (for example the
  Workshop copy, `steamapps\workshop\content\261550\3770450698`) to load Coop's assemblies as well, with no session
  running, which is how a player's game stands when the mod loads. The Coop-only classes are then applied to Coop's
  real methods, and it expects all of them applied (52 in 1.1.0) and no "Coop part not found" lines.
* When a new Coop version comes out, unpack its release into a scratch folder (never into the game's Modules folder
  or over the Workshop copy), build, and run
  `powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/check-coop.ps1 -CoopBin '<Coop>\bin\Win64_Shipping_Client'`.
  It prints Coop's version and dependencies, whether its 0Harmony is our build, every Coop member the mod looks up by
  reflection, the session check (false / true / false), how many of our patch classes applied, and the game methods
  both mods patch, flagging any where a prefix of ours could skip the original (and with it Coop's changes). It ends
  with RESULT PASS, or RESULT FAIL and exit code 1. Finding a member isn't enough: v0.1.9 turned the list of connected
  players into another type with the same name, so the script also runs the mod's code on Coop's real list and on its real
  list of objects. A new use of a Coop type should get such a check too. v0.1.9 (GitHub release `BannerlordCoop-v0.1.9.zip`, sha256
  `73bf6cd30ab31bd175f1cd0e3204dceb29e74e58102d008a7d8865a8163e8cde`) passes with 1.8.0 (17 shared methods); 1.7.6 fails on
  it because of that list. Coop v0.1.7 (Steam) and v0.1.8 (GitHub release
  `BannerlordCoop-v0.1.8.zip`, sha256 `e04fa86aeb1f485fbaaf29f2d3263d9df22c2a857c49eceda38ddd92ced7bae8`) both passed with 1.0.0 (9 shared methods); v0.1.8 as installed in the game's Modules folder passes with 1.1.0 (12
  shared methods).

### Battle smoke test

`tools\autotest.ps1 -Days 1 -Battles 2` (lead only: it deploys and starts the game) passes `/sns_autotest_battles:N`
(default 0 = off) to the autotest harness (`Features/DevAutotest`), which then fights N real field battles before the
day soak; the days are counted after them.

* Each battle: the player's party gets a 340-man army from the regular troop trees of every main culture (infantry,
  archers, crossbowmen, lancers with couchable lances, horse archers; tier 3+ where possible), and a looters-clan party
  with 75% of it is placed next to the player. The encounter menu's "attack" opens the mission. The test ends
  deployment the way "Begin battle" does, orders Charge (repeated every 5 s for formations that stopped charging), makes
  the player agent invulnerable and AI-controlled, and runs at fast-forward until one side is beaten (5 real minutes at
  most; then it retreats and the battle counts as failed). Back on the map it closes the post-battle screens and menus,
  removes surviving opponents and restores the player's party. Crossbowmen and lancers get control-group presets 5 and 8
  (in memory only).
* Log: `[autotest] battle i/N:` lines (men per side, the mod's mission logics present, formations, lancers, outcome,
  real and mission time, agents spawned / killed / wounded / routed per side, horses, errors logged in the mission) and
  `battles X run / Y failed (totals)` in the RESULT line. A failed battle makes the verdict FAIL; a state the test cannot
  recover from ends the run with a FAIL reason.
* Never runs in a Coop process (reported as skipped) and never saves, like the rest of the autotest.
* `tools\autotest.ps1 -Days 1 -Battles 6 -Squad` (`/sns_autotest_squad`) makes every battle the squad test instead
  (`AutotestSquad`), the early-game fight of the 1.3.1 bug report: the player (mounted, invulnerable, no input) with
  four tavern Sellswords against ten looters. The Sellswords are put in a shield wall and get Charge when a looter is
  within 15 m. The test logs their AI state while they hold and every second after the Charge, counts their melee
  hits, throws and attack frames, and judges 25 s after first contact: PASS if they attacked, FAILED if a looter was
  within reach and they never did. Three variants take turns: Charge straight from the shield wall, line first (the
  comparison), and the men left unalerted after deployment (the reported state). With `tactics.troop_wake` on (the
  default) the unalerted men must be woken and fight, else FAILED; with it off they stand and die, as reported. The
  player attacks in battles 1-3 and the looters attack in 4-6. A FAILED check fails the run.
* `tools\autotest.ps1 -Days 3 -Battles 1 -WithCoop` loads Coop with no session, as each player's game stands before
  hosting or joining (log `ScarcityAndSteel_client.log`). Coop applies its game patches only when a session
  starts, so the days and battles run as in single-player, with Coop's assemblies and start-up patches loaded.
  Coop's own `Coop_client.log` then shows "Unable to resolve ISyncPolicy" errors (45 in a 1-day run, while the
  campaign is created and as the days pass). They are harmless: Coop's start-up patch on minor-faction hero spawning
  (`ConfiguredMinorFactionHeroSpawner`) asks for a session that doesn't exist, logs this, and then treats the game as
  the authority, so the game's own spawning runs for every clan except Coop's own `coop_team`.
* A field battle also runs the RTS check (`AutotestRts`, DECISIONS RT3) when the RTS camera is on: 3 s after
  deployment the free camera must come on (and the command system be in the mission), 1.5 s later an order from it
  (Advance, then Charge again) must reach every formation the player commands, at 7 s the player's character is made
  mortal and killed, and then a troop of the player's team must stand in under AI control with the free camera on,
  every formation must still be the player's and take an order, and 8 s later still. The note is "RTS check passed"
  or "RTS check FAILED: ..." on the battle's line; a failure fails the run. Once per run, field battles only.
* Measured battles (`-Perf -BattleSizes 800,1000`, DECISIONS PF1, LAG.md): no feature checks; each battle sets the
  game's battle size, fills it, fights at normal speed for `-PerfWindow` seconds and retreats. `-Vanilla`
  (`/sns_autotest_vanilla`) starts the mod with no feature at all (the game on its own plus the harness and the
  measurement), `-NoRts` (`/sns_rts_off`) without the RTS camera, `-Profile` with the profiler (the mod's own time by
  area and method in the `[perf]` line). Don't build or run anything heavy on the PC during a measured run: a compile
  alongside moved the fps by more than any change of ours.
* `-Capture` (`/sns_autotest_capture`, DECISIONS SG10) stages two won sieges on the campaign map: a mercenary player's
  party alone, then with a lord of the kingdom in the camp, and checks the owners at once and at the end of the run. No
  battle is fought. On a Coop server it needs a copy of a save with a mercenary player
  (`-CoopServer -NoStoryMode -LoadSave NAME`). Every run, with or without it, logs the castles and towns that players own or
  took last (`[autotest] captures (start|end): ...`).
* `-Chase` (`/sns_autotest_chase`, DECISIONS CO35, CA19) walks a player's party, strengthened to about 1,100 men and
  slowed to three quarters of the lord's speed (or exactly as fast), at enemy lords on the map, 12 chases a round, and
  logs for each how soon he ran, how long he stood still or came back, and how it ended. On a Coop server
  (`-CoopServer -NoStoryMode -LoadSave NAME`) each round runs as Coop does it and with the mod's help; single-player
  runs need a fresh campaign. `-ChaseQuick` runs the rounds with the mod's help only. A round with the mod's help fails
  the run when a lord never ran or lords stood still for more than 5% of the time. For a lord who was caught the log has
  every decision he made and a map of the ground around him.
* `-Recruit` (`/sns_autotest_recruit`, DECISIONS RE45): the player denies and allows lords in a town and a village of
  theirs, and the check has lords of the same realm and of another one, and a caravan, recruit there through the game's own
  methods; then the campaign runs half of `-Days` allowed and half denied and counts visits and recruits.
* `-Victory` (`/sns_autotest_victory`, DECISIONS SK42, Coop server only): two staged battles, one whose losses are
  recorded the way Coop does it for battles that players fight, one the way the game counts a battle it resolves itself;
  both must give the same victory XP for the same losses.
* `-CloseServer` (`/sns_autotest_close`, DECISIONS CO36, with `-Days 30 -CoopServer -LoadSave NAME`; the check takes
  about 90 seconds, and a run with fewer days ends before it): a hidden PowerShell stands in for the host's game. The
  server must stay while somebody is connected and close by itself afterwards. The save it makes is copied to
  `%TEMP%\sns_autotest_closed`; load that with `-LoadSave` (under a name that starts with `SnsAutotest_`) to check that
  it is whole.
* `-Join` (`/sns_autotest_join` for the player's game, `/sns_autotest_serve` for the server, DECISIONS CO38, with
  `-CoopServer -NoStoryMode -LoadSave NAME`): a real co-op session on one PC. A Coop server hosts the copy of the save,
  unlisted, and a second copy of the game joins it on this PC, as the player who hosts does. The player's game then
  compares itself with the server (settings, clock, men, place, number of parties), uses the mod's own messages (war
  ledger, closing and opening the clan's fiefs to other recruiters), walks on the map, with `-UiShots` opens the mod's
  windows, fights `-Battles` field battles as a co-op player with the same checks as in single-player, lets `-Days` pass
  (the server has the AI leave the player's party alone in them, as single-player runs do with theirs; in Middle-earth the
  host's story pages must open in the player's game meanwhile, with the campaign running on behind them), presses Extra Fast Forward on the map bar for one more day (with `-Taom`, without `-Speed`; CO42), breaks into a besieged town, reads Coop's tournament menu, compares the recruits of every place in the world with the
  server's, buys three (in Middle-earth in a castle), and quits. `sns_recruits_player.txt` and `sns_recruits_server.txt`
  beside the log show who waits where. Every day, and once more with time standing still, the two games compare the whole
  world (`AutotestSync`): fiefs, wars, clans, captive lords and battles must be the same, and a line lists the numbers
  (parties, men, recruits, food, ...) and both games' memory. The server must then save and close by itself (CO36). Both
  logs are in the report. On a Coop server every run also fails when a game menu stays open in the server for three seconds
  (`AutotestServerMenu`, CO43), and names each menu that opens there and what opened it, and what in the server changes the
  speed of time. Coop can end a join before the campaign arrives (it says why only in a pop-up): the player's game then
  joins again, up to three times. Every test game writes each pop-up into its log (`AutotestPopups`), and, like Coop's
  server (CO44), takes no keys, clicks or controller buttons while its window is behind others, so somebody using the PC
  meanwhile can't play it by accident. Whenever a test game's window comes to the front by itself, the script puts it back
  behind the others. With `-Vanilla` as well, both games run without the mod's features and only the days pass, which
  shows the pace of a hosted campaign without them.
  It needs about 12 GB of memory and 8 minutes (with TAOM about 18 GB; add `-Taom -Patience 5`). What it can't do is play
  two people: there is one player, so nothing that needs a second person's game (battle lag, both in one battle, duels,
  hand-overs) is covered.
* `-Defend` (with `-Join`, `/sns_autotest_battle_defend`, 1.10.1): the battles come the other way round. No test army: 11
  bandits stand about 2.5 map units from the player's party, and the server has them attack it, as bandits on the map do; the
  player's game answers the bandits' conversation and fights. The server's log then has CO46's `[coop.battle_lists]` lines
  for the player's party, and with `/sns_autotest_serve` also the test's own battle watch (`AutotestBattleWatch`): each time the
  party's battle roster is built again, cut or changed, its heroes' health falling, and heroes coming into or leaving it, with
  what did it.
* `-Tournament` (with `-Join`, `/sns_autotest_tournament`, 1.10.2): the joined player enters a tournament. The player's party
  is put beside the nearest town at peace that holds one and signs up through Coop's own arena menus; in the arena it joins
  each of its matches and watches the others (Coop's tournament screen, found by name). The test fells the other sides 4 s
  into a match of the player's and all sides but one 8 s into a watched match. Whenever the player's character is not
  fighting, the game's View Character key is pressed again and again, as a co-op player did just before their game closed
  a few seconds after a won match. It passes when the tournament runs to its end with at least one match of the player's, and the
  RTS camera saw fighters leave the arena without a body (Coop clears the ones still standing when a match ends) and asked
  the engine about none of them; the line lists the removals by the state the game gave them (DECISIONS RT8). `AutotestExceptions` also logs an AccessViolationException with its stack, which .NET hands to no
  handler without being asked, so a crash inside the engine leaves the C# path that led to it in the log.
* `-Additions` (`/sns_autotest_additions`, 1.11.0; in single-player and with `-Join`): the run first uses the new features as a
  player does, through the menus and screens (`AutotestAdditions`). It empties the stores of a player's fief and gives it food,
  renames a clan member, edits that member's face and the player's own, buys at the Merchant's Guild, opens its other counters
  and leaves; after a battle it promotes a soldier. Each step is compared with the authority, a screenshot goes beside the
  log (`sns_ui_add_*.png`), and the players' fiefs and clans are logged at the start, every day and at the end, so a run that
  loads the save another one made (`-MakeSave`, or what a closing server wrote) shows whether everything lasted. The test
  battle rarely gives one soldier 10 kills: add `-Set 'characters.promotion_kills=4'`.
* `-Nobles` (`/sns_autotest_nobles`, 1.16.0): who captures beaten lords, without a scene: lords against lords, then on a Coop server the players of the save
  and lords on their side; one player's part in the battle is set to nothing. Counts only, no names; a second look after 150 s.
* `-BattleSides` also counts, for both sides, the archers on foot who stand idle with arrows and an enemy near ("archers in all"; 1.16.0).
* `-Additions` in single-player also photographs the travelling Guild (camp and road) and rides after it (1.16.0).
* `-WarSails` (1.17.0) starts any run with the War Sails DLC and stops when the game drops it (the signed-in Steam account doesn't own it). `-Sea`
  (`/sns_autotest_sea`, with `-Battles`, also with `-Join`) fights the battles between ships: three on each side off the nearest port, the odd battles
  commanded by the test from the RTS camera, the even ones by the AI. It logs every ship's men, hull and order and photographs the battle every 20 s
  (`sns_ui_sea_*.png`). For ships the order *Advance* is "engage"; *Charge* is for the men on deck. A party that loses its last ship while at sea drifts on
  a raft and can't fight.
* `-Newborns` (`/sns_autotest_newborns`, 1.12.1; with `-Battles`, single-player): 1,500 horsemen are built during the fight, and they,
  their horses or both die or leave at once or a few steps later, eight ways in turn. With `-Set 'coop.newborn_guard.enabled=false'`
  the engine crashes at the first of them (offset 0x32978b, DECISIONS CO47).
* `-Story` (1.11.0) starts the story campaign instead of a sandbox one and skips its tutorial: with `-Additions`, the Guild is then
  the training field itself. `-SiegeAt <settlement id>` (with `-Join`) names the fief that is besieged for the break-in test.
* Every run answers "No" to the game's "Safe Mode" box (it also comes after a session that was cut off), and answers the game's
  random map events with the first choice (`AutotestPopups.AnswerMapEvent`): an open one keeps the engine paused, even in a
  battle entered meanwhile, whose clock then stands still (1.11.0).
* A test game that crashes is held by the game's own crash watchdog (`Watchdog.exe -p <pid>`, attached to each game as a
  debugger): it waits for a dump that doesn't come, and the game can't be stopped until the watchdog is. Since 1.10.2 the
  script reads `watchdog_log_<pid>.txt` every 10 s; on "Crash occurred" it says CRASH and stops that game, its watchdog first.
* `-Leaks` (`/sns_autotest_leaks`, DECISIONS PF5, single-player with or without `-WithCoop`): after the days the campaign is
  left for the main menu, and every static field of the mod's assemblies is followed; anything that still leads to the
  campaign, a party, a hero, a settlement or a battle is an error. New features with static lists or caches must empty
  them in `Feature.OnGameEnd`.
* Switching between runs with and without Coop changes the game's module list, so the game's next start shows an
  OK-only "Mod change detected" box (it clears its runtime shader cache) and waits. The script presses OK on that
  exact box and prints a "Game start-up:" line (DECISIONS P9).
* To test another Coop version, put its unmodified release in `Modules\Coop` (keep the old folder elsewhere) and compare every
  file with the list in `src/ScarcityAndSteel.Setup/Payload`. Coop's crash reporter holds that folder for up to two minutes
  after a game has ended. A game stopped by force leaves a crash report, which is then no real crash: the test puts those of
  its own runs into `%TEMP%\sns_autotest_crash_reports` instead of the player's Documents, and the next run deletes them
  (DECISIONS P11).
* `-Taom` (DECISIONS ME1) runs any of these with Tales from the Age of Men, in the module order its setup uses. TAOM,
  and for co-op Coop and `TAOM.CoopCompat`, must be installed: `ScarcityAndSteel-MiddleEarth-Setup.exe --yes --no-launch`
  sees to the last two. The first start after an installation of TAOM builds its shaders, which can take an hour or more:
  `-Patience 10` multiplies every time limit of the test.
* `-World` (`/sns_autotest_world`) describes the world the campaign started in, in `sns_world.txt` beside the log: peoples
  with their troop trees by role, kingdoms, clans without one, notables and their recruits, party sizes, every game rule
  with the classes that answer it and their order, the methods this mod patches together with another mod, and the patches
  of other mods that can skip a method of the game. Run it with every new version of TAOM and compare. It also logs each
  fief that changes hands. Every run logs a table of the kingdoms at the start, every ten days and at the end: fiefs, men,
  recruits and captive lords of each, with what it lost (in the open, storming, holding walls), killed and recruited since the
  table before, and one line on how long captive lords are held and how they get out.
* `-BattleSides 'mirkwood=150:empire_s=300;...'` (`/sns_autotest_sides`) with `-Battles N` lets two realms' men fight each
  other to the end, led by the AI on both sides. Each side is made up as that realm's lord parties are, so load a save that has
  them. A pair is fought twice in a row, the second time with the sides swapped. No feature check runs; a table at the end has
  each battle's losses.
* `-Sample` (`/sns_autotest_sample`) shows whose code the campaign map's time goes to at fast-forward: a thread of its own looks
  some 60 times a second at what the game's main thread is doing, and at the worker on which the parties think.
  `sns_samples_<role>.txt` beside the log lists the length of a frame and of a day and, for both threads, the shares of the
  game, Coop, TAOM and this mod, the methods, and the way there. With `-Join` there is one for the server and one for the
  player's game.
* `-Speed N` (`/sns_autotest_speed:N`) lets the days pass at N times the normal speed, where the game's fast-forward has 4: 8 is
  TAOM's Extra Fast Forward button, 16 its turbo. With `-Join` it counts for both games. The line of each day says how long the
  day and its frames took: the engine counts at most 0.067 s for a frame, so a PC whose frames take longer falls behind. A day
  takes 20 s at 4 and 10 s at 8 when the PC keeps up.
* `-Set 'armour.strength=0.5;...'` (`/sns_autotest_set`) changes settings of the mod for one run, in memory only; the user's
  settings file stays as it is. With the same save, this shows what a setting does.
* A run stops by itself after an hour without its battles, or 15 minutes before a longer `-TimeoutMinutes`.
* `-MakeSave NAME` (`/sns_autotest_makesave`, single-player, with `-WithCoop` for a co-op campaign) ends a run by saving its
  campaign, which the script takes out of the save folder to `%TEMP%\sns_autotest_made\NAME.sav`; `-LoadSave` also takes
  the path of such a file. Coop hosts a campaign that was begun in single-player, so this is how a test gets a world's first
  co-op campaign. With `-Join` the player then has no hero in it yet and makes a new one, as every new player does; the
  save that the closing server leaves in `%TEMP%\sns_autotest_closed` has the hero, for the runs after that.
* When a run stops logging while the game's process keeps a core busy, `tools/dev/stacks.ps1` shows the method it is in.

### Co-op setup (ScarcityAndSteel-Setup.exe)

What players see is in the README's "Co-op setup"; the choices are DECISIONS ST1–ST13 and ST15–ST20, and ME2, ME3, ME12 and
ME13 for `ScarcityAndSteel-MiddleEarth-Setup.exe`, which is the same program for the other edition. Everything below holds for both.

* `dotnet build ScarcityAndSteel.sln -c Release` builds the mod, then the setup: it zips the staged module
  (`artifacts\module\ScarcityAndSteel`) into the exe and copies the exe to `artifacts\setup`. The banner's
  "mod build" is the first 8 hex digits of the SHA-256 of that module's file list. The same source gives the same
  build, so it changes only when a module file does. Both exes carry the same module, so they show the same build.
* `-p:SetupOutput=<folder>` puts the finished exes somewhere else than `artifacts\setup`, where the release lies that the
  user hands out. Use it for every build that isn't one.
* Options for testing, not in `--help`: `--steam-root <folder>` (a fake Steam folder), `--data-dir <folder>`
  (instead of `%LOCALAPPDATA%\ScarcityAndSteelSetup`), `--game-args "<arguments>"` (added to the game's command
  line, such as `/sns_autotest /sns_autotest_days:1`), `--system-dir <folder>` (where the C++ runtime files are looked
  for), `--documents <folder>` (instead of the user's Documents, for moving a campaign) and `--memory-gb <number>`
  (instead of the PC's memory).
* Never test the fixes against the real game folder casually: they replace `Modules\Coop` and
  `Modules\ScarcityAndSteel`, and no copy of the old ones stays. Instead, after a build run
  `powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/test-setup.ps1 -CoopZip <BannerlordCoop-v0.1.9.zip>`.
  It builds a fake Steam folder and game under `%TEMP%\sns-setup-test` and runs 67 checks against
  `artifacts\setup\ScarcityAndSteel-Setup.exe`: installing and replacing, a Workshop duplicate, a file in use,
  links in and in place of module folders, leftovers in the work folder, blocked files, the game version, a non-Steam
  copy, a second setup, a PC without the C++ runtime files or with a folder that can't be written to, packing a
  campaign on one PC and putting it on another (a newer save there, a changed, foreign or half package), and what the
  clean-up takes and what it must leave. With `-OldCoop <folder>` it replaces a real older Coop. To try something by hand,
  run it with `-Keep`, which leaves the fake there, and
  point setup at it: `ScarcityAndSteel-Setup.exe --yes --no-launch --steam-root %TEMP%\sns-setup-test\steam
  --data-dir %TEMP%\sns-setup-test\data --documents %TEMP%\sns-setup-test\documents` (`--coop-zip <zip>` saves the
  download). The fake game is a library holding
  `steamapps\appmanifest_261550.acf` and `steamapps\common\Mount & Blade II Bannerlord` with
  `bin\Win64_Shipping_Client\Version.xml`, empty `Bannerlord.exe` and `steam_api64.dll` files and the official
  modules' `SubModule.xml` files. A Workshop duplicate is `steamapps\workshop\content\261550\<item>\SubModule.xml`
  in any library.
* `tools/dev/test-setup-middle-earth.ps1 -CoopZip <zip> -CompatZip <TAOM-Tools-Source zip>` does the same for the other exe
  (66 checks): TAOM missing, half installed, changed, too old and too new, its download with lost connections, expired
  addresses, a busy server and a new build in the middle, updates with and without a yes, builds for another Bannerlord, a full
  drive, graphics settings that can't be changed, the co-op module, the module order the game gets, the clean-up and a campaign
  moved to another PC. No file of TAOM is needed: the modules are made up, and `taom-test-server.cs` stands in for its makers'
  server (hidden options `--taom-server <address on this PC|none>` and `--free-gb <number>`). Both scripts need a
  setup that is newer than the released ones they make up; with an unchanged version build it with
  `-p:ModuleVersion=<a higher one>` into a folder of its own.
* Setup unpacks into `Modules\.sns-setup-temp` and swaps module folders by renaming (DECISIONS ST5). A finished run
  leaves no work folder, and the next fix deletes one an interrupted run left. The game ignores it.
* `Core/CleanupRules.cs` says what setup removes at the end of a run, by exact names and dates, and `Cleanup.cs` does it
  (DECISIONS ST19). A file that setup stops using, or a new one that Coop leaves behind, gets its name there, with a unit
  test and a check in `test-setup.ps1`. Never add anything a player made: saves, settings, presets.
* Claude's desktop app shows its own shells a private copy of parts of `%LOCALAPPDATA%` (kept in
  `%LOCALAPPDATA%\Packages\Claude_*\LocalCache\Local`). A setup started from there writes its log and copies into that copy,
  and cleans only that. A run that counts for the player's PC goes through the app's Terminal panel.
* Known limit: when Steam's library list doesn't show the game, setup asks for its folder, and the console reads the
  answer in its own code page. A pasted path with characters outside that code page (some non-English user or folder
  names) may then not be found. `--game "<folder>"` on the command line works with any path.
* A new Coop release: check its zip as above (check-coop.ps1), then update `Core/Pins.cs` (version, URL, zip size
  and SHA-256) and write its file list with
  `powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/release-manifest.ps1 -Zip <zip> -Version <vX> -OutFile src/ScarcityAndSteel.Setup/Payload/coop-<vX>.sha256`,
  and point the `EmbeddedResource` in `Setup.props` and `SetupCoreTests` at it. `TAOM.CoopCompat` works the same way
  (`-Name TAOM.CoopCompat -Folder TAOM.CoopCompat`, `Core/TaomPins.cs`); its version must be TAOM's. A new version of TAOM: the section after this one. A new game version: `Pins.GameVersion` and
  the module's `SubModule.xml` (a unit test keeps them in step).
* Releasing a change (DECISIONS ST13). Players get the mod only through the setup exe. After any change to the mod,
  raise the version in both `Directory.Build.props` (`ModuleVersion`) and `module/ScarcityAndSteel/SubModule.xml`
  (`<Version>`; a unit test keeps them equal), then run `dotnet build ScarcityAndSteel.sln -c Release` and the tests:
  `artifacts\setup\ScarcityAndSteel-Setup.exe` is the release. Tell the user the new version and mod build; the host
  sends that exe to the friend, and Coop refuses a join between different versions. A change to setup alone raises
  `SetupRevision` in `src/ScarcityAndSteel.Setup/Setup.props` instead (DECISIONS ST20; back to 0 with the
  next `ModuleVersion`) and needs the rebuild: the mod build stays the same, so older and newer setups install identical
  mod files.
* `tools/deploy.ps1` replaces a module folder that setup installed (`.sns-setup`), and setup replaces a dev deploy
  whose files differ from its own copy.

### A new version of TAOM

TAOM's makers publish only their newest build, and it changes every few weeks, so this comes up often. Nothing of TAOM may
get into this repository or the exe (DECISIONS ME3).

1. **Get it** through the Middle-earth setup's `--check` and a run in the app's Terminal panel: it compares the installed files
   with the list on TAOM's server and fetches what differs. Its log (`%LOCALAPPDATA%\ScarcityAndSteelSetup\setup.log`) has
   the build's name, size and *fingerprint*, the checksum over the list of its files.
2. **Get the matching `TAOM.CoopCompat`**: it fits only TAOM's version of the same number. TAOM's makers publish it inside
   `TAOM-Tools-Source-<version>.zip` of <https://github.com/haterade22/TAOM-CoopTools-Releases/releases>, folder
   `TAOM-Tools-Source/compat`. Without one for the new version, stay with the old TAOM.
3. **Look at which Bannerlord it is for:** the `Native` line among the `DependedModuleMetadatas` of `Modules\TAOM\SubModule.xml`. For
   another version than `Pins.GameVersion` setup refuses it, and a new Bannerlord needs a new Coop and this mod's own work first.
4. **Look at what changed for this mod:** `check-patches.ps1` (a method of TAOM that this mod changes and that has gone is
   logged by name, see `TaomMethods`), then `autotest.ps1 -Days 2 -Taom -World` and compare `sns_world.txt` with the last
   one: new peoples and troops, rules that TAOM now answers itself, methods that both mods patch. A system that TAOM has
   gained and this mod has too goes to TAOM: `Settings/Editions.cs`, and a line in docs/features/middle-earth.md.
   New troop trees may need new armies: `ArmyTemplates.MiddleEarth.cs`.
5. **Test it in co-op:** a campaign with `-MakeSave`, then `-Join` with it (above).
6. **Update the pins** in `src/ScarcityAndSteel.Setup/Core/TaomPins.cs`: `Version`, `BuildFingerprint`, `Compat` (address, size,
   SHA-256, folder), `Gigabytes`, and the launcher; write the module's file list with `release-manifest.ps1` (as for Coop);
   then `$pinned` in `test-setup-middle-earth.ps1`, section 1 of this guide, and the versions in the README.

A setup with the old pins goes on working after TAOM's server has moved on, as long as the new build is for the same Bannerlord.
Somebody without TAOM gets the new build, and somebody with the old one is asked. With the new one setup says that it was made
for the other version, and starts the game without `TAOM.CoopCompat`, which wouldn't fit.

### Crash report (ScarcityAndSteel-CrashReport.exe)

What players see is in the README's "Logs and troubleshooting"; the choices are DECISIONS ST14.

* The solution build copies it to `artifacts\crash-report`. It has its own version (`<Version>` in its csproj) and
  shares the setup's Steam and SubModule.xml readers (linked from `src/ScarcityAndSteel.Setup/Core`). A change to it
  needs no mod version: the mod build stays the same.
* Try it without touching the Desktop: `ScarcityAndSteel-CrashReport.exe --out <folder> --no-open --no-wait`
  (`--days <n>` sets how far back crash folders and numbered logs are taken, default 14). It only reads; the zip is
  the one file it writes.
* What it takes and what it replaces are in `Core/FileRules.cs` and `Core/Redactor.cs`, with unit tests. After a
  change, run it on a PC with real logs and check the zip: no number in the SteamID64 range (2^56 to 2^57 - 1), no
  address followed by a port, no `Users\<name>`, no PC name, `Computer: <pc-name> User: <user>` on the game logs'
  header lines (the game writes the account's display name there, which can differ from the user name; 1.0.0 missed
  it), `[Machine ID][<machine-id>]` in crash_tags.txt, and the `Version=a.b.c.d` strings still there.
* When reading a report, Steam ids are already placeholders; still mask any you find (`7656...`) before quoting, and
  don't repeat player names.

## 4. Infrastructure API (src/ScarcityAndSteel/Infrastructure)

### Settings
* Keys are `const string` in `ScarcityAndSteel.Core.Settings.K`; definitions in `Settings/Areas/<yours>.cs` inside
  `static partial void RegisterXxx()` using `Bool/Int/Float/Choice(area, key, default, [min, max,] label, help)`.
  Add every number you use as a setting whose default is the spec value. Labels/help are shown to players.
* Read with `Settings.On(K.X)`, `Settings.Float(K.X)`, `Settings.Int(K.X)`, `Settings.Double(K.X)`. Cheap and
  thread-safe; read at use time (never cache values across calls) so changes apply immediately.
* Settings in force = this machine's settings (`LocalDefaults`, from
  `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini`) on the machine that runs the
  campaign (single-player or the Coop server, `NetworkRole.IsAuthority`), for every campaign: `SettingsService.ApplyFromSave`
  replaces a loaded save's copy (`sns_settings_v1`) and logs what changed (DECISIONS S14, `GlobalSettings`). On a co-op
  client = the save's copy, which is the host's: Coop sends the server's live campaign to a joining player. The
  settings window and `sns.set` write `settings.ini` (`SaveLocalDefaults`), and the authority takes it at once.
  Personal (`ui.*`) settings always come from the local file. `Settings.Changed` fires on change.
* Console: `sns.status`, `sns.settings [filter]`, `sns.set key value`, `sns.reset key|all`, `sns.save_defaults`,
  `sns.reload_defaults`.

### Features
```csharp
public sealed class WageFeature : Feature
{
    public override string Id => "economy.wages";
    public override string ToggleKey => K.EconomyWages;
    public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        => starter.AddModel(new SnsPartyWageModel());          // register unconditionally; check toggle inside
}
```
Concrete `Feature` subclasses are discovered by reflection (public parameterless constructor). Hooks:
`OnLoad(Harmony)`, `OnBeforeInitialModuleScreenSetAsRoot()`, `OnGameStart(game, starter)`,
`OnCampaignGameStart(game, CampaignGameStarter)` (sandbox and story mode, new and loaded, every machine),
`OnNewGameCreated`, `OnGameLoaded`, `OnGameInitializationFinished`, `OnMissionBehaviorInitialize(Mission)`,
`OnGameEnd`, `OnApplicationTick(dt)`, `Describe()` (status line). Each hook runs in try/catch.
`Order` decides decorator order when two features wrap the same model (lower = added first = inner).

### Harmony
* Any class with `[HarmonyPatch]` in the assembly is applied at module load (one class at a time, failures logged,
  others continue). Use `[HarmonyPatch]` + `static MethodBase TargetMethod()` when overloads are ambiguous.
  For conditional/manual patches use a class WITHOUT `[HarmonyPatch]` and patch in `Feature.OnLoad(harmony)`.
* Patch bodies: check the toggle first, wrap the body in `try { } catch (Exception ex) { Log.Error("<feature id>", ex); }`,
  never let an exception escape into the game. Prefer Postfix (adjust `__result`) over Prefix-with-skip.
  A Prefix that returns false skips Coop's own transpiled sync code in that method; only do it where the method's
  effect must not happen at all (and say so in your area doc).
* Cache reflection (`AccessTools.FieldRefAccess`, `AccessTools.Method`) in static fields.

### Roles (NetworkRole) and the authority rule
* `NetworkRole.IsAuthority`: single-player, or the Coop server process. Only the authority changes campaign state
  (gold, rosters, relations, ownership, item stocks, hero XP, parties).
* `NetworkRole.IsCoopClient`: a player's game while a Coop session runs. Treat campaign state as read-only; UI may
  run here. With Coop enabled but no session (a plain single-player campaign), the game is single-player and the
  authority; only if Coop's session state can't be found does the old rule apply (Coop enabled = client).
* `NetworkRole.IsCoopServer`: Coop's server (host's `/server` process or dedicated server). No player hero, no UI.
* `NetworkRole.HasLocalPlayer`: a human is at this machine (UI allowed).
* Harmony applies every patch class once, when the module loads (patches on `Agent` when the first game
  starts, DECISIONS CO48), before anyone can host or join, so a player's game
  is still `local` then. A `Prepare()` gate may ask `NetworkRole.CoopEnabled` (Coop loaded) but never the role
  (`CoopActive`, `IsCoopServer`, `IsCoopClient`, `IsAuthority`, `HasLocalPlayer`); check the role inside the patch,
  when it runs. `PatchGateTests` fails otherwise (DECISIONS CO6). Anything else fixed at load follows the same rule,
  such as the log file's name (`NetworkRole.LogName`, CO7).
* Models (`GameModel` subclasses) and mission logic run on every machine: they must be deterministic functions of
  synchronised state + settings. No `MBRandom`, `new Random()`, wall clock or machine-local files in them. If you need
  randomness that all machines agree on, hash stable ids with `ArmyTemplates.StableHash(id + day)`.

### Missions (MissionAgents)
* `MissionAgents.IsLocalAi(agent)`: this machine runs the agent's AI; only steer those agents.
* Coop puppets (agents simulated elsewhere) have `Controller == None`; never order or move them.

### Logging
`Log.Info/Warn/Debug/Error(featureId, ex)`. File: `C:\ProgramData\Mount and Blade II Bannerlord\logs\ScarcityAndSteel_<local|client|server>.log`
(falls back to Documents\...\Logs). Errors are also printed to the rgl log and shown once per feature on screen.

### Player choices and the authority's state in co-op (SnsNet)
`Infrastructure/SnsNet.cs` carries the mod's own data between a player's game and the authority (DECISIONS CO10).
* **Requests** (a player's choice: a slider, a decree): register `SnsNet.OnRequest("area.topic", handler)` on every
  machine (in `OnGameStart`/`OnCampaignGameStart`); call `SnsNet.Send(topic, key, body)` from the UI. The handler
  runs only on the authority: check `request.Sender` may do it (for example the fief's owner clan leader), apply the
  change with synchronised vanilla APIs or your own saved state, return null or a refusal text (the player sees it).
  Single-player runs it inside `Send`.
* **Queries** (state only the authority keeps, for a window): `SnsNet.OnQuery(topic, handler)` answers with a string;
  the player's game calls `SnsNet.Query(topic, key)` (when its window opens) and reads `SnsNet.Cached(topic, key)`;
  `SnsNet.StateReceived` fires when an answer arrives. Single-player answers inside the call.
* No push: a player's game knows the authority's custom state from the save it loaded on joining, plus its queries'
  answers. Models that must agree on every machine still need synchronised inputs (section 5).
* In co-op the messages travel over Coop's chat (tagged, hidden, at most 256 characters a line, long answers split;
  `Core/Coop/SnsWire.cs`). Keep requests short. `SnsNet.Available` is false in a co-op player's game when Coop's
  chat can't be hooked: show the control read-only then.
* Body formats are the area's own; keep them simple (`key=value;key=value`, invariant culture numbers).

### The Governance window (GovernancePanels)
`Infrastructure/GovernancePanels.cs`: the Governance window (Features/Governance) shows a settlement's page and a
realm's page, built from sections that areas register: `GovernancePanels.Register(new MySection())` once (for
example in `Feature.OnLoad`). A `GovernanceSection` has `Id`, `Title`, `Order` (approval 0, taxes 10, food 20,
development 30, culture 40, war 50), `Scope` (Settlement or Realm), `AppliesTo`, `OnOpen` (send `SnsNet.Query`
calls) and `Build(settlement or kingdom, PanelContent)`. `PanelContent` rows: `Text`, `Line`, `Meter`, `Slider`
(its `commit` runs once when the player lets go: call `SnsNet.Send` there) and `Button` (optional confirmation).
Build runs on players' games only and must never change campaign state. `GovernancePanels.NotifyChanged()` makes an
open window rebuild; `GovernancePanels.Open(settlement, kingdom)` opens it.

### Save data
Each area that needs persistent state adds its own `CampaignBehaviorBase` (registered in `OnCampaignGameStart`) and
stores only strings/primitives with versioned keys. Save text through `SavedTextStore.Sync(dataStore, "sns_culture_v1", ref text)`,
never `dataStore.SyncData` directly (a unit test checks): the game's save format records each saved string's size in
16 bits, so one string over 32,767 bytes makes the whole save unreadable. The store saves text that would break it
in pieces and reads old one-string saves (DECISIONS S12); `SaveRepairPatch` loads saves broken before 1.5.0 (S13).
No `SaveableTypeDefiner`, no custom saveable classes, no new saveable fields on game objects: saves must still load
if the mod is removed. Treat missing/garbled data as "start fresh" and log a warning. When a save has no data at all from
a behaviour (it is new, or the mod was added later), the game doesn't call that behaviour's `SyncData` on loading: use
`Feature.OnGameLoaded` for a step that such saves need (as `EarlierCaptures` does).

## 5. How Bannerlord Coop works (facts from its v0.1.8 source, compared with v0.1.9)

### Processes
* "Host Co-op Sandbox" starts `Bannerlord.exe /server` with the host's full module list. That server process creates or
  loads the campaign and runs the simulation; it has no player hero. Every human, the host included, plays in a client
  process that connects to it. A standalone dedicated server (`BannerlordCoopServer.exe`) also exists; it uses its own
  engine copy with modules in `DedicatedServer\engine\Modules` and a module list in `server-config.json`.
* Clients receive the server's save when they join and load it normally (so our SyncData data, including settings,
  reaches every client on join).
* Module lists must match exactly (ids and versions) between client and server. Coop's role flag is
  `Common.ModInformation.IsServer` (static); with Coop loaded and no `/server` the process is a client, even before
  connecting.
* Coop logs: `Coop_client.log` / `Coop_server.log` in the game's `bin\Win64_Shipping_Client`.

### What runs where
* On clients Coop removes most simulation behaviours, including RecruitmentCampaignBehavior,
  GarrisonTroopsCampaignBehavior, militia behaviours, PrisonerRelease/PrisonerRecruit/Capture behaviours,
  desertion, PartyUpgrader, PartiesBuyFood/Horse, trade AI and tournaments. They run only on the server.
* Coop adds a few campaign behaviours of its own and **no game models**, so model decorators work everywhere.

### How server changes reach clients (AutoSync)
* Coop transpiles vanilla methods and patches vanilla property setters and replicates what they change. A change
  made by calling a vanilla API on the server (an Action class, a property setter, `ItemRoster.AddToCounts`,
  `TroopRoster.AddToCounts`, `GiveGoldAction`, `ChangeRelationAction`, ...) generally replicates.
* Coop applies these game patches (`GameInterface.PatchAll`) only when a session starts: in the server when hosting,
  in a player's game after connecting. Before that only its start-up patches are in place, so with Coop enabled and
  no session the game plays as single-player (the `-WithCoop` autotest confirms it). Coop never unpatches
  (`UnpatchAll` is switched off), so the patches stay until the game closes.
* A direct field write made from OUR assembly is not intercepted and will NOT replicate. Known synchronised members
  include `Settlement.Culture` (field), `Hero.Culture` (field), `Clan.Culture`, `Kingdom.Culture`,
  `BasicCharacterObject.Culture`, `Town.Loyalty` (property), HeroDeveloper `_skillXps`, `_newFocuses`, `_totalXp`,
  `UnspentFocusPoints`, `UnspentAttributePoints`.
* `GiveGoldAction.ApplyInternal` and `ChangeRelationAction.ApplyInternal` run only on the server; client calls are
  dropped. Clients are blocked from `HeroDeveloper.ChangeSkillLevelFromXpChange`, `GainRawXp`, `SetSkillXp`.
* `ItemRoster.AddToCounts` publishes from the server; on a client it is a local-only change.
* If you need custom state on every machine, either (a) derive it deterministically from synchronised state, or
  (b) have the server apply the change through a synchronised vanilla API, or (c) apply the identical deterministic
  change on every machine from the same inputs ("replay") and document it.

### Client -> server
There is **no generic channel**. Only specific player flows reach the server: recruitment screen, tavern mercenary
hiring, party screen (transfers, upgrades), inventory/trade, character developer ApplyChanges (perks, attribute
increases and absolute focus levels only), governor change, workshops, some conversations, barters, kingdom
decisions and chat. A client-side menu or button of ours cannot change server state unless it goes through one of
those flows. Design player-facing choices around this and document the gap where it bites.

### Battles
* Battles are real shared missions. The campaign server elects a "mission host" (a player client) which is
  authoritative for the mission and runs all NPC parties' agents; each player's client runs that player's own troops.
  On other machines those agents are puppets (`Controller == None`). Host authority can migrate mid-battle.
* Only the campaign server finalises results (casualties, loot, prisoners, XP). There is no hook for our own mission
  data to reach the server, so per-battle measurements (e.g. arrows shot) can't be reported in co-op; estimate on
  the server from the result instead.
* Item stats and damage models must be identical on every machine (they are inputs to hits computed on whichever
  machine owns the agent). Coop's battle size option is 200–1000 (default 1000); the engine limit is 2000 agents.

## 6. Game API notes (v1.5.7, verified with dump-api unless marked)

* `CampaignGameStarter.AddModel<T>(MBGameModel<T> model)` calls `model.Initialize(GetModel<T>())`: the previous model
  becomes your protected `BaseModel`. So write decorators: subclass the ABSTRACT model (e.g. `PartyWageModel`),
  override every abstract member, delegate to `BaseModel`, adjust. Multiple decorators of one model chain.
  ```csharp
  public sealed class SnsPartyWageModel : PartyWageModel
  {
      public override ExplainedNumber GetTotalWage(MobileParty party, TroopRoster troopRoster, bool includeDescriptions = false)
      {
          var result = BaseModel.GetTotalWage(party, troopRoster, includeDescriptions);
          if (!Settings.On(K.EconomyWages)) return result;
          result.AddFactor(Settings.Float(K.EconomyWageMult) - 1f, new TextObject("{=sns_wages}Scarcity & Steel"));
          return result;
      }
      // ... every other abstract member delegates to BaseModel
  }
  ```
  (Check exact signatures with dump-api; the snippet is illustrative.)
* Models already known to exist (abstract bases in `TaleWorlds.CampaignSystem.ComponentInterfaces`): VolunteerModel,
  PartySizeLimitModel (`GetPartyMemberSizeLimit(PartyBase, bool isCurrentlyAtSea, bool includeDescriptions)`),
  PartyWageModel (incl. `GetTroopRecruitmentCost`), PartyTroopUpgradeModel (`GetGoldCostForUpgrade` returns
  ExplainedNumber), CharacterDevelopmentModel (`CalculateLearningRate`, `CalculateLearningLimit`,
  `GetXpRequiredForSkillLevel`, `GetMaxSkillPoint`), GenericXpModel, CombatXpModel, RansomValueCalculationModel,
  WorkshopModel, TavernMercenaryTroopsModel (`RegularMercenariesSpawnChance`), SettlementGarrisonModel
  (`CalculateBaseGarrisonChange`, `GetMaximumDailyAutoRecruitmentCount`), ClanTierModel, SettlementLoyaltyModel.
  Mission models live in `TaleWorlds.MountAndBlade` / `TaleWorlds.Core` (AgentApplyDamageModel, StrikeMagnitudeModel, ...).
* `RecruitmentCampaignBehavior` (TaleWorlds.CampaignSystem.CampaignBehaviors): DailyTickTown,
  UpdateVolunteersOfNotablesInSettlement, CheckRecruiting, RecruitVolunteersFromNotable,
  `ApplyInternal(MobileParty, Settlement, Hero, CharacterObject, int number, int bitCode, RecruitingDetail)`,
  UpdateCurrentMercenaryTroopAndCount.
* `Helpers.MobilePartyHelper`: SpawnLordParty overloads, SpawnLordPartyAux, CreateNewClanMobileParty,
  `FillPartyManuallyAfterCreation(MobileParty, PartyTemplateObject, int)`.
* `PrisonerReleaseCampaignBehavior`: DailyHeroTick, HourlyPartyTick, ApplyEscapeChanceToExceededPrisoners.
* `DefaultPartyWageModel.GetTroopRecruitmentCost` base cost by troop level: <=1 → 10, <=6 → 20, <=11 → 50,
  <=16 → 100, then higher.
* A Bannerlord year is 84 days (4 seasons × 21 days). `CampaignTime.Now`, `CampaignTime.Days(n)`.
* `MBSubModuleBase` hooks are handled by SubModule.cs; features get them through `Feature`.
* Culture StringIds: empire, khuzait, vlandia, sturgia, battania, aserai (Nord culture belongs to the disabled DLC).

## 7. Definition of done for an area

1. Every spec item of the area implemented (or built as close as the engine/Coop allow, with the gap documented).
2. Every feature has a toggle; every number is a setting with the spec default.
3. Pure calculations in Core with xunit tests; `dotnet build` 0 errors and `dotnet test` green.
4. `docs/features/<area>.md` with: features and settings; where each runs (authority/server only or every machine);
   how its state reaches both players; save safety; co-op risks and limits; playtest checklist (what to do, what to
   expect); decisions taken (one line each with the reason).
5. Committed on your branch: `git add -A && git commit -m "<area>: <summary>"` with the trailer
   `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Don't push it: the lead merges into `main` and pushes that
   (DECISIONS P12).
