# Progress

Live status so a later session can pick up where this one stopped. Newest entries first.

## Where things stand (2026-12-07)

- **Phase A – skeleton: done.**
  - Solution builds against the installed v1.5.7 assemblies with 0 warnings and 0 errors.
  - Core settings catalogue is in place with every spec default; 25 unit tests pass.
  - Infrastructure is written: features, Harmony host, roles, logging, settings persistence and console commands.
  - The module is staged to `artifacts\module\ScarcityAndSteel`.
- **Phase B – features: in progress.** Six parallel work packages, each in its own git worktree and branch (see below).
  - B campaign-ai: merged (f4dcc99). Build 0/0, 53 tests.
  - A recruitment-economy: merged (a345b50). Build 0/0, 99 tests.
  - C cavalry, D armour-ammo-tactics, E culture, F skills-ui: still running.
  - Follow-up package A2 (partner rights in-game over Coop chat, and paying the rights fee to the lord for co-op
    purchases): running in its own worktree, based on a345b50.
  - A 30-day single-player soak test with A+B merged is running (`tools/autotest.ps1 -Days 30`).
- **Coop version blocker (outside this PC's control).** Findings on 2026-12-07:
  - The game updated from 1.4.8 to 1.5.7 today; game files are dated 19:45 and `Version.xml` says v1.5.7. The brief's
    "v1.4.8, last updated November 11" matches what was installed until then.
  - At 20:06 Steam rewrote the Coop Workshop copy with v0.1.7 (content manifest 6678324671166718460; its
    SubModule.xml depends on v1.4.8 modules). A full Workshop check at 23:30 reported nothing to update.
  - Coop's Workshop item does have newer content: manifest 8272793145859239180, updated 2026-11-21. GitHub release
    v0.1.8 of the same date is the 1.5.7 port, and its README says it supports v1.5.7.
  - Most likely explanation: Steam serves Workshop versions per game branch, and v0.1.8 isn't yet marked for this
    install's branch ("public"), so Steam keeps serving v0.1.7. It can't be fixed from here. Co-op launch tests wait
    until Steam serves v0.1.8; the user may need to check Steam or wait for the Coop team.
- **Phase C – integration:** pending.
  - Merge, build and test.
  - Deploy a test copy to the game's Modules folder.
  - Launch tests.
  - Docs: README, COMPATIBILITY, PLAYTEST, UPLOAD.
  - Workshop staging and upload (Friends Only).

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

1. Run `git log --oneline --all` and `git worktree list` to see which package branches exist and what has been merged.
2. Build with `dotnet build ScarcityAndSteel.sln -c Release`, then test with `dotnet test tests/ScarcityAndSteel.Tests -c Release`.
3. Read `docs/DEV_GUIDE.md` for the architecture and the Coop facts.
4. Commits are local only and have never been pushed. The user hasn't asked for a remote.
