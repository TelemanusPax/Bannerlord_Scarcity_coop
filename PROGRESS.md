# Progress

Live status so a later session can pick up where this one stopped. Newest entries first.

## Where things stand (2026-12-08 10:10)

- **Phase A – skeleton: done.** Builds against the installed v1.5.7 assemblies with 0 warnings and 0 errors.
- **Phase B – features: done.** All six packages and the A2 follow-up are merged into main:
  B campaign-ai f4dcc99, A recruitment-economy a345b50, F skills-ui ad59123, C cavalry 9fa470e, E culture b4b997c,
  D armour-ammo-tactics 8dfbb3a, A2 partner rights over Coop chat plus co-op rights fee f304826.
  Harness H (battle smoke test, campaign-AI counts in the soak snapshot) merged b4c629b.
  Co-op manual skill-pool spending merged 042fb79 (`skills.pool.coop_requests`, on by default):
  - co-op players spend their own and their clan's pools in the Skill pool window;
  - each click goes to the host as a hidden Coop chat request, which the host checks (ownership via Coop's player
    registry, pool, cost) and spends, answering with a "Skill pool: ..." system note;
  - without Coop's chat hooks, or with the setting off, the host spends every pool automatically as before.
  Build 0/0; **585 tests pass**; 35 Harmony patch classes bind to the installed game
  (`tools/dev/check-patches.ps1`: 30 applied, 5 Coop-only skipped, 0 failed).
- **Lead fixes after the merges:**
  - 4d8ab80: the ammunition loot-sale skip uses the Coop-aware player check.
  - 8aeab84 + a7e5a00: AI lords judge their strength against the vanilla party limit (DECISIONS F5,
    `party.size.ai_vanilla_judgement`). Without it, the 1,391 / 3,250 limits make every AI lord read 5–10% full, so
    no armies form. a7e5a00 also caps the lord's ideal size in v1.5.7's garrison split
    (GarrisonTroopsCampaignBehavior.CalculateMobilePartySizeLimitWithFoodAndWage). Soak 1 showed why: garrisons lost
    23% on day 1.
  - aae68ed: the soak snapshot also counts troop flows (map events and killed, prisoners sold, deserted, recruited).
  - 0ea74b4: the snapshot counts prisoners held (parties, settlements) instead of OnPrisonerTakenEvent. The game raises
    that event only when the player takes prisoners on the party screen, so it always read 0.
- **In-game soak 2: RESULT PASS.**
  - When and what: 2026-12-08 09:50–10:04, code as of aae68ed, single-player, `tools/autotest.ps1 -Days 30 -Battles 3`.
  - Run: 30.0 in-game days in 13.7 real minutes; 0 errors; Harmony 35 ok / 0 failed.
  - Saves: 63,812 save attempts blocked, so no save was written.
  - Game log: no exceptions in rgl_log_5056 (its errors file holds only the header).
  - Battles: 3 field battles against looters, 341 vs 256 men, all victories; 1,791 agents; 0 mission errors.
    The mod's Ammunition, Cavalry, ControlGroup and Tactics mission logics were attached.

  | | Start | Day 1 | Day 10 | Day 20 | Day 30 |
  |---|---|---|---|---|---|
  | Lord troops | 23,265 | 22,765 | 15,859 | 12,464 | 11,893 |
  | Garrisons | 21,014 | 21,399 | 20,931 | 19,987 | 19,447 |
  | Armies | 0 | 7 | 7 | 5 | 4 |

  - The garrison cap works: soak 1 lost 23% on day 1.
  - Day 30 also had 43 lord parties in armies, 173 lord parties in all, and 1,296 volunteers.
  - Town and castle owner changes by day 30: 12, of which 6 by siege.
  - Average AI lord PartySizeRatio fell from 1.34 to 0.51.
  - Totals: 1,503 map events; 31,400 troops killed; 3,653 volunteers recruited; 5,802 prisoners sold.
  - Attrition is steep by design (no AI spawning) and slows over time: lords lost about 6,900 troops in days 1–10 and
    about 570 in days 20–30. Whether it is too steep over 60+ days is a playtest question.
- **In-game soak 1** (09:38, build 8aeab84, 30 days, before the F5 fixes): passed with 0 errors. No armies formed, and
  garrisons fell to 13,568 by day 30. Lord troops ended at 14,154.
- **Agents:**
  - Docs `ae833399dcc6d0f8d` (main checkout) is still running: COMPATIBILITY.md, PLAYTEST.md, README features
    block, `workshop/description.template.bbcode`, per-feature rows in DECISIONS.md. It was told about the skills merge
    and the soak 2 results.
  - Skills `a6f7a6f4d43d80917`: done, merged 042fb79.
- **Next:**
  1. Soak 3 (`-Days 7 -Battles 1`) on 0ea74b4: running.
  2. Review and commit the docs agent's work.
  3. Run `tools/gen-docs.ps1` for the new setting.
  4. Add the "untested" caveat to README's dedicated-server lines.
  5. Run `tools/stage-workshop.ps1` (stage only).
  6. Write the final report.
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
  - Launch tests: single-player soaks pass (soak 2 above). Co-op waits for Coop v0.1.8.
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
