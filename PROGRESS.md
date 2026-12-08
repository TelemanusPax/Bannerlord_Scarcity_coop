# Progress

Live status so a later session can pick up where this one stopped. Newest entries first.

## Where things stand (2026-12-07)

- **Phase A – skeleton: done.**
  - Solution builds against the installed v1.5.7 assemblies with 0 warnings and 0 errors.
  - Core settings catalogue is in place with every spec default; 25 unit tests pass.
  - Infrastructure is written: features, Harmony host, roles, logging, settings persistence and console commands.
  - The module is staged to `artifacts\module\ScarcityAndSteel`.
- **Phase B – features:** next. Six parallel work packages, each in its own git worktree and branch (see below).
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
