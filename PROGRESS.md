# Progress

Live status so a later session can pick up where this one stopped. Newest entries first.

## Where things stand (2026-12-08 09:50)

- **Phase A – skeleton: done.** Builds against the installed v1.5.7 assemblies with 0 warnings and 0 errors.
- **Phase B – features: done.** All six packages and the A2 follow-up are merged into main:
  B campaign-ai f4dcc99, A recruitment-economy a345b50, F skills-ui ad59123, C cavalry 9fa470e, E culture b4b997c,
  D armour-ammo-tactics 8dfbb3a, A2 partner rights over Coop chat plus co-op rights fee f304826.
  Harness H (battle smoke test, campaign-AI counts in the soak snapshot) merged b4c629b.
  Build 0/0; **476 tests pass**; 35 Harmony patch classes bind to the installed game
  (`tools/dev/check-patches.ps1`: 30 applied, 5 Coop-only skipped, 0 failed).
- **Lead fixes after the merges:**
  - 4d8ab80: the ammunition loot-sale skip uses the Coop-aware player check.
  - 8aeab84 + a7e5a00: AI lords judge their strength against the vanilla party limit (DECISIONS F5,
    `party.size.ai_vanilla_judgement`). Without it, the 1,391 / 3,250 limits make every AI lord read 5–10% full, so
    no armies form. a7e5a00 also caps the lord's ideal size in v1.5.7's garrison split
    (GarrisonTroopsCampaignBehavior.CalculateMobilePartySizeLimitWithFoodAndWage). Soak 1 showed why: garrisons lost
    23% on day 1.
  - aae68ed: the soak snapshot also counts troop flows (map events and killed, prisoners taken and sold, deserted,
    recruited).
- **In-game soak 1 (2026-12-08 09:38, build 8aeab84, single-player, 30 days):** mod loaded (29 features, 34 patch
  classes, 0 failed), 0 errors through day 22, ~20 real seconds per in-game day. Lord troops 23,247 → 27,623 (day 1,
  taken from garrisons; fixed since) → ~13,550 (days 18–22, levelling off); garrisons 21,014 → ~14,200; volunteers
  1,818 → ~1,200; lord parties 200 → ~155, of which ~20 have under 10 troops (beaten lords back without troops).
- **Agents (resumed 09:40 after the previous session's process exited):**
  - Docs `ae833399dcc6d0f8d` (main checkout, no commits): COMPATIBILITY.md, PLAYTEST.md, README features block,
    `workshop/description.template.bbcode`, per-feature rows in DECISIONS.md.
  - Co-op manual skill-pool spending `a6f7a6f4d43d80917` (own worktree): server-validated spend requests over
    the Coop chat channel, setting `skills.pool.coop_requests`.
- **Next:** soak 2 with `-Days 30 -Battles 3` on the current build (checks the garrison cap, the battle missions and
  the new counters). Then merge skills, review and commit docs, run `tools/gen-docs.ps1` and
  `tools/stage-workshop.ps1`.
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
