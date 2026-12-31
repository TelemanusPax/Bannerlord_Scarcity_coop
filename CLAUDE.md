# Scarcity & Steel: start here (for Claude)

A Bannerlord v1.5.7 overhaul for a two-player co-op campaign (Bannerlord Coop v0.1.9). The user describes bugs and features;
you diagnose, build, test, document and push. Nobody else works on the code.

**Before anything else, read:**

1. [HANDOFF.md](HANDOFF.md): where the work stands, what is open, how to set up this PC, traps already found.
2. [OVERVIEW.md](OVERVIEW.md): what the mod does, where things are, and the **working rules** at its end. They are the
   user's own rules and always apply.

**When you need them:** [docs/DEV_GUIDE.md](docs/DEV_GUIDE.md) before writing code (architecture, Coop facts, every test
switch), [DECISIONS.md](DECISIONS.md) for why something is as it is (search it before changing a behaviour),
[PROGRESS.md](PROGRESS.md) for what each version did, `docs/features/<area>.md` for one area.

## The rules that matter most

- Never change the user's saves; test on copies. The campaign they are playing must keep loading: if a change would break it,
  stop and tell them first.
- Never edit the game's, Coop's or TAOM's files, and copy none of their code. No new patch in Coop's own code without the
  user's go-ahead.
- This repository is **public**. No Steam IDs, addresses, e-mails, player or Windows account names, and no exe, save or log.
  Set the no-reply git identity before the first commit (DEV_GUIDE, section 0).
- Every change to the mod ends with: version bump (Directory.Build.props and module/ScarcityAndSteel/SubModule.xml), Release build, unit
  tests, `check-patches`, `check-coop`, a test in the real game, both setups run with `--check`, docs, commit, push.
- Don't run a setup without `--check`: the user installs it themself.
- Don't start, stop or test while the user is playing (`Bannerlord.exe` running that you didn't start).

## Commands

```
dotnet build ScarcityAndSteel.sln -c Release
dotnet test tests/ScarcityAndSteel.Tests -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/check-patches.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/check-coop.ps1 -CoopBin "<game>\Modules\Coop\bin\Win64_Shipping_Client"
powershell -NoProfile -ExecutionPolicy Bypass -File tools/gen-docs.ps1
artifacts\setup\ScarcityAndSteel-Setup.exe --check
```

At the end of a piece of work, bring HANDOFF.md up to date: it is what the next session, perhaps on another PC, starts from.
