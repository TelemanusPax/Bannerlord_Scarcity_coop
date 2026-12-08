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
  - Unmerged packages: the usage limit stopped them around 00:10 on 2026-12-08, and they were resumed at 00:41.
    Agent ids:
    - C cavalry: `a44a32d4fda152d1b`.
    - D armour-ammo-tactics: `ae0a0d5d9e2e12047`. It terminated while about to write the Core unit tests; its
      work is uncommitted in its worktree.
    - E culture: `a4a68b905378ef18d`.
    - A2 partner rights over Coop chat plus the co-op fee payout: `a33d83baa4e5c2091`.
    Worktrees are in `.claude\worktrees\agent-<id>`, on branches `worktree-agent-<id>`.
  - **To resume:**
    1. Message each stopped agent (SendMessage to its id) to continue and commit.
    2. If an agent can't be resumed, finish its worktree by hand or start a fresh agent on that branch.
    3. Merge each one: only owned paths changed; `git merge --no-ff` with the trailer; then build and test.
  - Follow-up package A2 (partner rights in-game over Coop chat, and paying the rights fee to the lord for co-op
    purchases): running in its own worktree, based on a345b50.
  - Harness package H, a battle smoke test (`/sns_autotest_battles:N`, `autotest.ps1 -Battles N`): agent
    `aa31256f2a07e7161`, based on f3360ea. The day soak never runs a battle mission, because AI battles are
    simulated, so mission code (armour, horse damage, cavalry, ammunition, tactics, control groups) needs this test.
    It can't run until Steam is back.
  - F skills-ui: merged (ad59123). Build 0/0, 155 tests.
  - C cavalry: merged (9fa470e). Build 0/0, 268 tests.
  - E culture: merged (b4b997c). Build 0/0, 320 tests.
  - Soak test with A+B (2026-12-07 23:38) didn't complete, for two reasons:
    - Campaign time stood still at day 0. The game window lost focus, and 1.5.7's map screen then opens the Esc menu,
      which pauses the campaign (`BannerlordConfig.StopGameOnFocusLost`). Fixed in 938e6f8: the harness closes that
      menu and fails with a diagnostic if time stands still for 10 minutes.
    - At 23:57 Steam was shut down (user-initiated log-off in Steam's connection log), which closed the game.
      No crash and no mod errors were logged (0 errors; 11 Harmony patch classes applied).
  - The rerun waits for Steam: `tools/autotest.ps1` needs Steam running and signed in, and it isn't (checked 00:00).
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
