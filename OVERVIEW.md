# Scarcity & Steel: overview

A one-page map of the mod for reviewing features and for new sessions. Where the work stands right now is in [HANDOFF.md](HANDOFF.md). The details are in the files linked below.

**What it is:** an overhaul for Mount & Blade II: Bannerlord **v1.5.7**, built for a two-player campaign with
**Bannerlord Coop v0.1.9** (it also works in single-player). Soldiers are scarce, armour matters, and the AI
campaigns like a real commander. Every feature has an on/off switch and every number is a setting (612 settings in
25 areas); the defaults are the design values. The only dependencies are the official modules (Harmony and RTS Camera are
bundled).

**Two worlds, two setups (since 1.9.0):** the same mod plays in Calradia and, beside *Tales from the Age of Men* (TAOM, the
overhaul by Haterade and Team TAOM), in Middle-earth. Each world has its own setup exe; see "Middle-earth" below.

**Status (2027-01-02):** version **1.17.0**, mod build 56e6d2ee, with Coop v0.1.9 and, if both players own it, the War Sails DLC, in Calradia and in Middle-earth beside
Tales from the Age of Men v2.0.42.3. Players get it only through `artifacts\setup\ScarcityAndSteel-Setup.exe` (Calradia) and
`artifacts\setup\ScarcityAndSteel-MiddleEarth-Setup.exe` (Middle-earth). The game runs are automated, since 1.8.0 with a
co-op player too; most features that need two people have never been tried on purpose: see COMPATIBILITY.md, "Testing
status".

## Features

| Area | What it does | Settings | Spec |
|---|---|---|---|
| Recruitment | 5x recruit slots that refill over a year or more; no free troops for AI lords; tavern mercenaries 5x rarer; recruiting in others' fiefs needs the lord's goodwill or a fee; cheap recruits in your own fiefs; Allow/Deny for lords recruiting in your fiefs on the Clan screen's Fiefs page (1.7.6); a village forced to give recruits gives them all again only after a year (1.10.0) | `recruit.*` | recruitment-economy.md |
| Campaign AI, captivity | Vassals keep together in war, defend a front line, small parties stay out of enemy land, looters avoid settlements; lords keep running from a player's larger army (1.7.6); lords keep out of a stronger enemy's reach, gather out of it, leave raids and sieges in time and help friends who are caught; garrisons go to the front, few large armies, daily troop XP (1.13.0); the winners capture the whole beaten army and players share its nobles (1.16.0); captive lords escape slower; ransoms x5 | `ai.*`, `captivity.*` | campaign-ai.md |
| Armour | Armour values grow with quality (25 becomes 35, 57 becomes 87); thrown javelins wreck shields; auto-resolve counts armour | `armour.*` | armour-tactics.md |
| Culture armies, tactics | Each AI clan follows one of its culture's two army templates; AI armies fight by a culture battle plan; spears first; veteran infantry keep together; archers never stand idle (1.16.0) | `army.*`, `tactics.*` | armour-tactics.md |
| Cavalry | Better cavalry AI, Follow Me column, harder charges, horses vulnerable to spears and arrows, horse crashes; charge fear (off) | `cav.*` | cavalry.md |
| Skills | No attributes or focus; skill XP x3.6 (companions x15.3) up to 350, AI lords x3 (1.13.0); an XP pool you spend in the mod's own skill tree (Ctrl+F9); both perks of a tier; companions and family take both by themselves, free (1.12.0); cleave; XP for victories | `skills.*` | skills-ui.md |
| Party, clan, economy | Party size by clan tier; 5x companions; wages x0.2, upgrades x7, workshops x10; all sandbox starts; control-group presets (Ctrl+F11) | `party.*`, `economy.*`, `control_groups.*` | recruitment-economy.md, skills-ui.md |
| Settlement culture | Each settlement holds a culture mixture that drifts; conquest effects | `culture.*` | culture.md |
| Government | Approval with a daily target; unrest and rebellion; tax sliders 0-200%; noble tax; Governance window (Ctrl+F7) | `gov.*` | governance.md |
| Food | Villages feed towns; raid recovery; refugees; hoarding and requisition; livestock; food given from a party to a player's fief, and players' fiefs that take grain and fish from their market before they starve (1.11.0) | `food.*` | food.md |
| War, diplomacy | War exhaustion, claims, reunifying the Empire, AI peace from 60 exhaustion, AI war goals | `war.*`, `ai.goals.*` | diplomacy.md |
| Sieges | Assault defenders x1.25 health and x1.1 damage; auto-resolve at 1:2; patient AI besiegers; defenders' ammunition x4-x8 by wall level; gentler hand stones; gate guards and quick ladder pushing (1.13.0); mercenary players keep the castles and towns they take on their own (1.7.5) | `siege.*` | siege.md |
| Towns | A tournament in every town, the arena's tournament list, three prizes, bigger bets, trade tips, building levels on nameplates | `towns.*` | towns.md |
| Characters (1.11.0) | Rename anyone in your clan and edit their looks from the Clan screen, free (gender and age as separate switches, off); a tier 5+ soldier with 10+ kills in a battle can become a companion | `characters.*` | characters.md |
| Merchant's Guild (1.11.0) | A store with every weapon, armour, shield, banner and mount of every culture, without end, at standard prices; since 1.16.0 a caravan that goes round the mainland from city to city; not in Middle-earth | `guild.*` | guild.md |
| The Chronicle (1.14.0) | The campaign writes its own history, year by year (Ctrl+F8): named battles, realms, deaths, weddings; lords earn names by deeds; rivals who remember you, speak before a battle and drill harder; a title card for battles; fireworks at the new year; not in Middle-earth | `legends.*` | legends.md |
| The Ashen Host (1.15.0) | An invasion from the sea after three signs, as strong as a realm and at war with all of them: burning towns on the map, burning weapons in battle, a warlord to beat in person, seven relics, beacons, and the War Table (Ctrl+F6) with a painted map of the campaign; not in Middle-earth | `ashen.*` | ashen.md |
| Co-op | March together, merged families, tournament duels, sieges together, besiegers who still assault while a player waits inside (working since 1.8.0); fixes for stray spawns and AI item pickups in co-op battles; parties near players decide as often as in single-player and the server saves and closes by itself after the host (1.7.6); recruiting rights and skill requests between players; since 1.9.0 battles of a single-player save end for players, fast-forward keeps the server's pace, TAOM's Extra Fast Forward works for both, and the server draws no party names, lets no menu stop the campaign and ignores input behind other windows; since 1.10.1 the server's log says why a player's battle list would be empty (CO46) | `coop.*` | coop.md |
| RTS camera (1.7.4) | RTS Camera and its Command System built in (MIT, Li Zhenhuan): free camera, orders from it, taking over a troop, time controls (single-player), hide the interface; when your character falls you keep commanding your formations from the camera, in co-op too | `rts.*` (personal) | DECISIONS RT1-RT8 |
| Battle performance (1.7.4) | A `[perf]` line per battle in the log (fps, slow frames, soldiers, the game's own tick); an optional profile of the mod's own cost. LAG.md has the measurements | `general.perf_*` | DECISIONS PF1-PF4, LAG.md |
| Settings, interface | Settings window (main menu, Esc menu, Ctrl+F10). Your settings apply to every campaign you play or host; in someone else's co-op game the host's apply (DECISIONS S14) | `ui.*` (personal) | skills-ui.md |
| Saves | Long saved state is split so saves load; saves broken by 1.2.0-1.4.0 are repaired (S12-S13) | – | DECISIONS S12-S13 |

Retired: arrow logistics (removed in 1.4.0). Spec files are in `docs/features/`.

## Middle-earth (1.9.0)

The mod sees at start-up whether TAOM is loaded (`GameWorld.MiddleEarth`). Nearly everything in the table above then works in
TAOM's world too; docs/features/middle-earth.md goes through it feature by feature, and the README has it for players.

- **TAOM goes first** where both change the same thing (`Settings/Editions.cs`): cleave, settlement culture, reunifying the
  Empire, the culture armies' recruit rarities, armour in simulated battles, knockdowns, body weight in charges and
  tournament bets give way. The Merchant's Guild, the Chronicle and the Ashen Host are Calradia's only.
- **Fitted to it:** recruits in castles too, with the same slow refill; TAOM's alliances of the War of the Ring, which can't
  make peace; 40 army templates and battle plans for its 30 peoples; the skill tree beside TAOM's careers; upgrades cost 4
  times as much instead of 7, because TAOM's better recruits already cost twice as much.
- **Simpler there (1.10.0, ME18-ME21):** recruiting rights by one rule (the same realm, or a relation above 20 with the place's
  lord or the realm's ruler; never at war; no fee or premium), players' fiefs closed to others until they allow realms,
  clans or lords by name, no government, tavern mercenaries 4x rarer instead of 5x, and a conquered fief takes its new
  people within the hour through TAOM's own conversion.
- **TAOM itself is never changed, copied or passed on** (DECISIONS ME3). The setup downloads it from its makers' own server
  to the player's PC (ME12).

## Changing things

- **A value:** in the game (main menu → *Scarcity & Steel*, or Ctrl+F10), or in
  `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini` with the game closed. Every
  setting with its default and range: docs/SETTINGS.md.
- **Middle-earth has a settings file of its own**, `settings-middle-earth.ini` in the same folder.
- **A default or a behaviour:** ask Claude. Defaults are in `src/ScarcityAndSteel.Core/Settings/Areas/*.cs`, Middle-earth's
  own in `Settings/Editions.cs`. Every change to the mod ends with a version bump and two new setup exes, which both players
  need.

## Where things are

| Path | What |
|---|---|
| `src/ScarcityAndSteel.Core` | Game-independent logic and the settings catalogue, unit-tested in `tests/` (2,202 tests) |
| `src/ScarcityAndSteel` | The game module: `Features/<Area>/` (Harmony patches, campaign behaviours, mission logic, Gauntlet windows), `Infrastructure/` (FeatureHost, SettingsService, NetworkRole, Log, console commands) |
| `src/ScarcityAndSteel.Rts` | RTS Camera, its Command System and MissionLibrary (MIT, from upstream commit e383f3c; changes marked "Scarcity & Steel"), built as four `ScarcityAndSteel.Rts*.dll`; `ScarcityAndSteel/RtsHost.cs` is the seam the mod configures (`Features/Rts/RtsBridge.cs`) |
| `module/ScarcityAndSteel` | SubModule.xml, GUI prefabs, ModuleData |
| `src/ScarcityAndSteel.Setup`, `src/ScarcityAndSteel.CrashReport` | The two exes players get (below) |
| `tools/` | The automated game test, the offline checks and the doc generator (below) |
| CLAUDE.md, HANDOFF.md | What a new Claude session reads first; where the work stands, what is open, how to go on from another PC |
| README.md | Player-facing description of every feature and setting |
| DECISIONS.md | Every design decision, with ids (S14, SG9, ...) and the reason |
| COMPATIBILITY.md | How each feature behaves in co-op, plus the testing status per version |
| LAG.md | Battle lag: the cause, measurements per setup and battle size, what changed and what is left |
| PLAYTEST.md, PROGRESS.md | Checklists per version; the work log, newest first, ending in "Next" |
| docs/features/middle-earth.md | The mod beside TAOM: what is kept, fitted or gives way, and what is known of TAOM's own systems |
| docs/DEV_GUIDE.md | Setting up a new development PC (section 0), a new version of Coop or TAOM (section 3), architecture, conventions and Coop facts |

## Behind the scenes

- **Setup exe** (`artifacts\setup\ScarcityAndSteel-Setup.exe`), the only way players get the mod (DECISIONS ST13).
  It carries the mod inside, and its first line shows the *mod build* (an 8-character fingerprint), which must match
  on both PCs. Each run checks Steam (signed in), the game (Steam v1.5.7, official modules, C++ runtime files, a
  writable folder), Coop v0.1.9 and the mod file by file. After asking, it fixes what it can: it starts Steam, downloads
  Coop's pinned GitHub release and checks its SHA-256, installs Coop and the mod, and clears Windows' "downloaded" block.
  Then it lists what only you can do (close the game, drop Workshop copies, update the game). Once everything is fine it
  cleans up: its own old copies and downloads, Coop's overgrown start-up log, and, into the Recycle Bin, Coop's crash
  reports older than 14 days and older setups beside it; never saves or settings (ST19). Last it starts Bannerlord with
  exactly the co-op module list; its window closes after the game. It never asks for administrator rights. Answer M packs
  a co-op campaign for another PC, and setup there offers to put it in place (ST15-ST18). `--check` only checks. Log:
  `%LOCALAPPDATA%\ScarcityAndSteelSetup\setup.log`. The setup has a fourth version number for changes of its own: 1.8.0.1
  carries the same mod as 1.8.0, so PCs with either play together (ST20).
- **Middle-earth setup exe** (`artifacts\setup\ScarcityAndSteel-MiddleEarth-Setup.exe`, ME2, ME12): the same program for the
  other world. It also downloads TAOM v2.0.42.3 (26 GB) from its makers, compares each file with their list, goes on where an
  interrupted download stopped, gets the module that carries TAOM's systems through Coop (`TAOM.CoopCompat`), raises Terrain
  Quality to the Medium that TAOM's map needs, lets the game keep the shaders it builds (ME14), and starts the game with
  TAOM's modules in their order.
- **Crash-report exe** (`artifacts\crash-report\ScarcityAndSteel-CrashReport.exe`, 1.0.1, ST14). Run it after a
  crash: it puts the game's, the mod's and Coop's logs, the crash folders, what Windows recorded, the setup log and
  the module list in one zip on the Desktop. Steam ids, addresses, account and PC names and the machine id become
  placeholders. It uploads nothing.
- **Build:** `dotnet build ScarcityAndSteel.sln -c Release` compiles against the installed game's assemblies, stages
  the module in `artifacts\module`, packs it into the setup exe and builds both exes. The version is set in
  Directory.Build.props and SubModule.xml; a test keeps the two equal.
- **Automated game tests** (`tools/autotest.ps1` with `Features/DevAutotest`). It starts the real game and plays a
  fresh campaign, or a copy of a save, at fast-forward for N days: single-player, with Coop loaded, or as an
  unlisted Coop server. It can fight scripted field battles and siege assaults and screenshot the mod's windows. It
  ends with a RESULT PASS or FAIL line: errors, Harmony patches applied, and an in-memory save read back. It never
  saves: it checks the save folder and puts back anything changed. It also lowers the graphics for the run and puts
  them back afterwards. A field battle also checks the RTS camera (an order from the free camera, then the
  character falls and command must carry on). `-Perf -BattleSizes 800,1000` fights measured battles at normal speed
  (`-Vanilla` with the mod's features off, `-Profile` with the mod's cost, `-NoRts` without the RTS camera). `-Chase`
  walks an army at lords and measures whether they run, `-Recruit` checks closed fiefs, `-Victory` the XP for battles
  fought in co-op, `-CloseServer` the server's save and exit, `-Leaks` what stays in memory after a campaign
  (docs/DEV_GUIDE.md). `-Join` (1.8.0) hosts a copy of a save and plays in it as a co-op player, with two copies of the game
  on one PC: it compares the player's game with the server, walks, fights a co-op battle, breaks into a besieged town,
  quits, and waits for the server to save and close. Since 1.9.0 it also compares every recruit in the world with the
  server's and buys some. `-Taom` runs any of this in Middle-earth. `-Join -Tournament` (1.10.2) has the player enter a
  tournament and play it to the end, pressing keys between matches. `-Additions` (1.11.0) uses the new
  features of 1.11.0 and 1.12.0 as a player does: a companion's levels and the perks that come with them, food for a fief,
  a new name and face, the Guild, a promoted soldier. `-Newborns` (1.12.1) has 1,500 horsemen and
  their horses die or leave the moment they appear.
- **Offline checks:** `tools/dev/check-patches.ps1` applies all 121 Harmony patch classes and the RTS camera's 59
  to the game's DLLs outside the game. `tools/dev/check-coop.ps1` lists the 24 methods both Coop and the mod patch,
  confirms that no prefix of ours (RTS camera included) can skip Coop's patch, and runs the mod's code on Coop's own lists
  of players and objects.
- **Settings system:** one catalogue (key, default, range, label, help) drives the settings window, `settings.ini`
  (rewritten at start-up with every description), the `sns.*` console commands, the docs (`tools/gen-docs.ps1`
  writes docs/SETTINGS.md and README's tables) and the fingerprint shown when a player joins.
- **Feature host:** each feature is a class with its own switch. Hooks and Harmony patches are dispatched safely, so
  a failing feature doesn't stop the others; failures are logged, and optionally shown in the game.
- **Co-op plumbing:** Coop runs the campaign in a separate server process, which is the authority (`NetworkRole`).
  Each player's game is a client, and the user's own game is one too when they host. Mod state reaches clients
  three ways: in the campaign Coop sends on joining, through game state Coop already syncs, and through the mod's
  requests and answers (`SnsNet`). Coop has no channel for mod data, so SnsNet travels as hidden, tagged lines in
  Coop's chat (CO10). Co-op repairs: AI item pickups, troops spawned off the map, battle reserves.
- **Saves:** the mod's state is stored in the save under `sns_*` keys. Long text is split into parts, and saves
  that 1.2.0-1.4.0 broke are repaired on load (S12-S13).
- **Logs:** `C:\ProgramData\Mount and Blade II Bannerlord\logs\ScarcityAndSteel_<local|client|server>.log`, plus
  `.prev` for the run before.
- Unused: Steam Workshop staging (`tools/stage-workshop.ps1`, UPLOAD.md); distribution is the exe only.

## Working rules (for Claude sessions)

- Depend only on official modules; TAOM is there only in Middle-earth, and nothing may need it. Never edit the game's, Coop's
  or TAOM's files, never put TAOM's files into this repository or an exe, and copy none of its code or data: its makers
  forbid passing it on, and want to be asked before anybody changes it with AI (ME3). Coop's source may be read, never copied. Patches
  to the game's methods follow the rules that `check-coop.ps1` checks; patch nothing more in Coop's own code without the
  user's go-ahead (the latest one given: the forced recruits' count in Coop's `ApplyForceVolunteersOutcome`, CO45).
- Never change the user's saves: test on copies (`autotest.ps1 -LoadSave NAME` copies and deletes them). Don't touch
  config files while Bannerlord runs; autotest lowers graphics and puts the user's settings back.
- Clean up what builds, tests and sessions leave on the user's PCs (DECISIONS P11, ST19), but never saves or settings.
- The user plays by hosting co-op, so read their reports as those of a Coop client first; by "singleplayer" they mean the
  launcher's mode. They want battles of 800-1000 soldiers: don't suggest smaller ones.
- After a mod change: bump `ModuleVersion` in Directory.Build.props and the version in SubModule.xml, run
  `dotnet build ScarcityAndSteel.sln -c Release` (this builds both setup exes), check them with `--check`, and give the user
  the version and mod build. No Workshop, no GitHub release.
- After a change to the setup alone: raise `SetupRevision` in its csproj instead (back to 0 with the next `ModuleVersion`),
  build, and check that the mod build is still the same.
- Record decisions in DECISIONS.md and keep PROGRESS.md and HANDOFF.md current. Run `gen-docs.ps1` after the build (it reads the
  built DLL).
- Commit to `main` and push it to GitHub (`origin`; the user's go-ahead of 2026-12-15, DECISIONS P12). The repository is
  **public**: commits carry the GitHub account's no-reply address (docs/DEV_GUIDE.md, section 0), and no exe, save or log
  goes in.
- Ask the user only for what needs them (a Steam or GitHub sign-in, a download, a missing path, a real choice).
- Never write Steam IDs, IP addresses, e-mail addresses, player names or Windows account names, from logs or elsewhere.
  Never approve UAC or Coop prompts; stop only processes you started.
