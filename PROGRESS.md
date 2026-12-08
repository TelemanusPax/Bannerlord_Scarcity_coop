# Progress

Live status so a later session can pick up where this one stopped. Newest entries first.

## Where things stand (2026-12-08 01:30)

- **Phase A – skeleton: done.** Builds against the installed v1.5.7 assemblies with 0 warnings and 0 errors.
- **Phase B – features: done.** All six packages and the A2 follow-up are merged into main:
  B campaign-ai f4dcc99, A recruitment-economy a345b50, F skills-ui ad59123, C cavalry 9fa470e, E culture b4b997c,
  D armour-ammo-tactics 8dfbb3a, A2 partner rights over Coop chat plus co-op rights fee f304826.
  Build 0/0; **472 tests pass**; 202 settings in 14 areas (`docs/SETTINGS.md`, regenerated 66ef390).
- **Lead fixes after the merges:**
  - 4d8ab80: the ammunition loot-sale skip uses the Coop-aware player check.
  - 8aeab84: AI lords judge their strength against the vanilla party limit (DECISIONS F5,
    `party.size.ai_vanilla_judgement`). Without it, the 1,391 / 3,250 limits make every AI lord read 5–10% full,
    so no armies form, and full lords strip their garrisons.
- **Running now:**
  - Harness package H, a battle smoke test (`/sns_autotest_battles:N`, `autotest.ps1 -Battles N`): agent
    `aa31256f2a07e7161`, worktree `.claude\worktreesgent-aa31256f2a07e7161`, based on f3360ea. The day soak never
    runs a battle mission (AI battles are simulated), so mission code (armour, horse damage, cavalry, ammunition,
    tactics, control groups) needs this test. Merge when it reports, then build and test.
  - Docs agent `ae833399dcc6d0f8d`, working in the main checkout (no commits): COMPATIBILITY.md, PLAYTEST.md, README
    features block, `workshop/description.template.bbcode`, per-feature rows in DECISIONS.md. Review its output
    against `docs/features/*.md`, then commit.
- **Blocked on Steam:** Steam has been off since the user logged off at 23:57 (still off at 01:22). In-game runs
  (`tools/autotest.ps1 -Days 30`, later `-Battles N`) need Steam running and signed in. The first soak (A+B only)
  stalled at day 0 because the window lost focus; fixed in 938e6f8 (the harness closes the Esc menu and reports a
  stall after 10 minutes). Day-0 baseline from that run: 200 lord parties, ~23,348 troops, garrisons 21,014,
  volunteers ~1,823.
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
- **Phase C – integration: in progress.**
  - Merge, build and test: done (above).
  - Docs: README draft, UPLOAD.md, `tools/gen-docs.ps1` and `tools/stage-workshop.ps1` done; COMPATIBILITY,
    PLAYTEST, README features and the Workshop description in progress (docs agent).
  - Launch tests: waiting for Steam (single-player soak) and for Coop v0.1.8 (co-op).
  - Workshop: stage only (`tools/stage-workshop.ps1`). The brief says upload only after every Done-when item passes,
    and the co-op checks can't pass until Steam serves Coop v0.1.8, so leave the upload to the user (UPLOAD.md).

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
