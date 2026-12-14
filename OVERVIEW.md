# Scarcity & Steel: overview

A one-page map of the mod for reviewing features and for new sessions. The details are in the files linked below.

**What it is:** an overhaul for Mount & Blade II: Bannerlord **v1.5.7**, built for a two-player campaign with
**Bannerlord Coop v0.1.8** (it also works in single-player). Soldiers are scarce, armour matters, and the AI
campaigns like a real commander. Every feature has an on/off switch and every number is a setting (408 settings in
19 areas); the defaults are the design values. The only dependencies are the official modules (Harmony is bundled).

**Status (2026-12-13):** version **1.7.3**, mod build 680b019e. Players get it only through
`artifacts\setup\ScarcityAndSteel-Setup.exe`. The game runs are automated; most two-player co-op features have
never been played: see COMPATIBILITY.md, "Testing status".

## Features

| Area | What it does | Settings | Spec |
|---|---|---|---|
| Recruitment | 5x recruit slots that refill over a year or more; no free troops for AI lords; tavern mercenaries 5x rarer; recruiting in others' fiefs needs the lord's goodwill or a fee; cheap recruits in your own fiefs | `recruit.*` | recruitment-economy.md |
| Campaign AI, captivity | Vassals keep together in war, defend a front line, small parties stay out of enemy land, looters avoid settlements; captive lords escape slower; ransoms x5 | `ai.*`, `captivity.*` | campaign-ai.md |
| Armour | Armour values grow with quality (25 becomes 35, 57 becomes 87); thrown javelins wreck shields; auto-resolve counts armour | `armour.*` | armour-tactics.md |
| Culture armies, tactics | Each AI clan follows one of its culture's two army templates; AI armies fight by a culture battle plan; spears first; veteran infantry keep together | `army.*`, `tactics.*` | armour-tactics.md |
| Cavalry | Better cavalry AI, Follow Me column, harder charges, horses vulnerable to spears and arrows, horse crashes; charge fear (off) | `cav.*` | cavalry.md |
| Skills | No attributes or focus; skill XP x4 (companions x20) up to 2332; an XP pool you spend in the mod's own skill tree (Ctrl+F9); both perks of a tier; cleave; XP for victories | `skills.*` | skills-ui.md |
| Party, clan, economy | Party size by clan tier; 5x companions; wages x0.2, upgrades x7, workshops x10; all sandbox starts; control-group presets (Ctrl+F11) | `party.*`, `economy.*`, `control_groups.*` | recruitment-economy.md, skills-ui.md |
| Settlement culture | Each settlement holds a culture mixture that drifts; conquest effects | `culture.*` | culture.md |
| Government | Approval with a daily target; unrest and rebellion; tax sliders 0-200%; noble tax; Governance window (Ctrl+F7) | `gov.*` | governance.md |
| Food | Villages feed towns; raid recovery; refugees; hoarding and requisition; livestock | `food.*` | food.md |
| War, diplomacy | War exhaustion, claims, reunifying the Empire, AI peace from 60 exhaustion, AI war goals | `war.*`, `ai.goals.*` | diplomacy.md |
| Sieges | Assault defenders x1.25 health and x1.1 damage; auto-resolve at 1:2; patient AI besiegers; defenders' ammunition x4-x8 by wall level; gentler hand stones | `siege.*` | siege.md |
| Towns | A tournament in every town, the arena's tournament list, three prizes, bigger bets, trade tips, building levels on nameplates | `towns.*` | towns.md |
| Co-op | March together, merged families, tournament duels, sieges together, fixes for stray spawns and AI item pickups in co-op battles; recruiting rights and skill requests between players | `coop.*` | coop.md |
| Settings, interface | Settings window (main menu, Esc menu, Ctrl+F10). Your settings apply to every campaign you play or host; in someone else's co-op game the host's apply (DECISIONS S14) | `ui.*` (personal) | skills-ui.md |
| Saves | Long saved state is split so saves load; saves broken by 1.2.0-1.4.0 are repaired (S12-S13) | – | DECISIONS S12-S13 |

Retired: arrow logistics (removed in 1.4.0). Spec files are in `docs/features/`.

## Changing things

- **A value:** in the game (main menu → *Scarcity & Steel*, or Ctrl+F10), or in
  `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini` with the game closed. Every
  setting with its default and range: docs/SETTINGS.md.
- **A default or a behaviour:** ask Claude. Defaults are in `src/ScarcityAndSteel.Core/Settings/Areas/*.cs`. Every
  change to the mod ends with a version bump and a new setup exe, which both players need.

## Where things are

| Path | What |
|---|---|
| `src/ScarcityAndSteel.Core` | Game-independent logic and the settings catalogue, unit-tested in `tests/` (1,592 tests) |
| `src/ScarcityAndSteel` | The game module: `Features/<Area>/` (Harmony patches, campaign behaviours, mission logic, Gauntlet windows), `Infrastructure/` (FeatureHost, SettingsService, NetworkRole, Log, console commands) |
| `module/ScarcityAndSteel` | SubModule.xml, GUI prefabs, ModuleData |
| `src/ScarcityAndSteel.Setup`, `src/ScarcityAndSteel.CrashReport` | The setup exe (checks the game, installs the pinned Coop release and the mod, starts the game) and the crash-report exe |
| `tools/` | `autotest.ps1` (runs the real game: fresh campaign or a copy of a save, single-player or Coop server, battles, sieges, UI screenshots), `gen-docs.ps1`, `dev/check-patches.ps1`, `dev/check-coop.ps1` |
| README.md | Player-facing description of every feature and setting |
| DECISIONS.md | Every design decision, with ids (S14, SG9, ...) and the reason |
| COMPATIBILITY.md | How each feature behaves in co-op, plus the testing status per version |
| PLAYTEST.md, PROGRESS.md | Checklists per version; the work log, newest first, ending in "Next" |
| docs/DEV_GUIDE.md | Architecture, conventions and Coop facts |

**Co-op model:** Coop runs the campaign in a separate server process, which is the authority; each player's game is
a client. Mod state reaches clients through the campaign Coop sends on joining, game state Coop already syncs, and
the mod's messages over Coop's chat. The user plays by hosting, so their own game is a client too.

## Working rules (for Claude sessions)

- Depend only on official modules. Never edit the game's or Coop's files. Coop's source may be read, never copied.
- Never change the user's saves: test on copies (`autotest.ps1 -LoadSave NAME` copies and deletes them). Don't touch
  config files while Bannerlord runs; autotest lowers graphics and puts the user's settings back.
- After a mod change: bump `ModuleVersion` in Directory.Build.props and the version in SubModule.xml, run
  `dotnet build ScarcityAndSteel.sln -c Release` (this builds the setup exe), check it with
  `ScarcityAndSteel-Setup.exe --check`, and give the user the version and mod build. No Workshop, no GitHub.
- Record decisions in DECISIONS.md and keep PROGRESS.md current. Run `gen-docs.ps1` after the build (it reads the
  built DLL).
- Commit locally; never push. Ask the user only for what needs them (a Steam sign-in, a missing path, a real choice).
- Never write Steam IDs, IP addresses, player names or Windows account names from logs. Never approve UAC or Coop
  prompts; stop only processes you started.
