# Handoff

Where the work stands, for the next session. Written 2027-01-02. Keep it short and true: rewrite it at the
end of each piece of work, and leave history to PROGRESS.md.

## Where things stand

- **Version 1.17.0**, mod build **56e6d2ee**: War Sails (DECISIONS WS1-WS6, AH20). Nothing is half done: no open branch, no uncommitted work.
- **The user's words of 2027-01-02:** updates need not fit the running campaign any more, and the mod is for plain co-op Bannerlord, not the
  LOTR mod. Their save files still must never be changed.
- **Versions that go together:** Bannerlord v1.5.7 with War Sails v1.3.7 and Coop v0.1.9. Steam already has 1.5.8 / 1.3.8; Coop has only an
  open pull request for it (BannerlordCoop 5570). Steam's auto-update may move the game on: check `Version.xml` first if something breaks.
- The user owns War Sails. The friend needs it too, or both switch it off in the setup (W).
- Not yet played by people. What the tests covered is in COMPATIBILITY.md, "Testing status".

## What to do next

1. Ask how the first session with War Sails went. PLAYTEST.md, "New in 1.17.0", has the checks for two people.
2. When Coop supports 1.5.8, move the mod there (DEV_GUIDE has the steps for a new game version; the pins are in `Setup/Core/Pins.cs`).
3. Then whatever the user asks for. There is no list of planned features.

**Open since 1.16.0:** nobody has said yet how the archers (AT41) behave in play, or how the travelling Guild (MG7, MG8) feels.

**Coop's own open faults at sea** (theirs, not ours; numbers of BannerlordCoop issues): 5218, 4910, 5110, 5217, 5364, 4882, 5114, 5109.

**Open since earlier versions, only worth taking up when the user meets them again:**

- Why a player's battle list was empty once in Middle-earth (1.10.1, CO46): the host's server log now has a WARN line saying why.
- A joined player's party ignores its very first clicks on the map after joining. It is Coop's, not the mod's (PROGRESS 1.14.0).
- With 1.15.0's War Table the map isn't there for the first moments of a session.
- The makers of TAOM have published v2.0.42.5; the Middle-earth setup is made for v2.0.42.3 (DEV_GUIDE, "A new version of TAOM").
  The user plays Calradia now and said "No LOTR update": don't start on it unasked.
- COMPATIBILITY.md, "Known gaps and untested items", has the rest.

## Setting up the other PC

Follow docs/DEV_GUIDE.md, section 0. In short:

1. A folder that is there already: `git pull`. Otherwise clone it. Then check `git config user.email` in it: it must be the
   no-reply address of section 0.
2. Needed: .NET SDK 10, Bannerlord v1.5.7 from Steam (started once), and Coop v0.1.9 in `Modules\Coop` for `check-coop.ps1` and the
   co-op tests. ScarcityAndSteel-Setup.exe installs Coop; the user runs it.
3. The first build of a fresh clone fails with MSB3644 (the four RTS projects share one `obj` folder). Restore them one by one, then build:

   ```
   Get-ChildItem src/ScarcityAndSteel.Rts/*.csproj | ForEach-Object { dotnet restore $_.FullName --force --no-dependencies }
   dotnet build ScarcityAndSteel.sln -c Release
   ```

   Then the unit tests (without the .NET 8 runtime set `DOTNET_ROLL_FORWARD=Major`), `check-patches.ps1` and `check-coop.ps1`. Tried on
   2026-12-31 with a clone from GitHub: 2,202 tests pass, 0 patches fail, PASS. An `obj` folder for each of them would end this for good; do
   it together with the next version, as it may change the mod build.
4. **The build of another PC has another mod build**, even from the same source. Both players need the setup from the same build: hand out one exe to both.

**Not in the repository, so it isn't on the other PC by itself:** the setup exes (`artifacts\`), and the user's campaign. For
tests on the campaign, or to host it there, the user brings it over: answer **M** in the setup packs a co-op campaign for
another PC. The save and the `.json` with the same name belong together.

## How the user works

- They host the co-op campaign and play Calradia with one friend, in battles of 800-1000 soldiers. They report from memory after a
  session: read the logs before asking (`C:\ProgramData\Mount and Blade II Bannerlord\logs`, only the last two game starts are kept).
- They want finished work: decide by yourself, write the reason into DECISIONS.md, and ask only for what needs them.
- They aren't programmers: answer in plain words, say what to expect in the game, and what wasn't tested.
- They like bold, visible additions (the Chronicle, the Ashen Host), and take things back when they feel wrong in play: horse
  archers were to be as before (1.15.1, AT40). Don't touch those again unasked.
- The last versions' order of things: read the code and the logs, find the cause in the game's own code, write the rule into Core
  with unit tests, then the feature with a setting, then measure before and after in the real game.

## Traps already found

- **A test replaces the installed mod.** `tools/autotest.ps1` copies the staged build into `Modules\ScarcityAndSteel`. Keep a copy of the
  user's installed folder first and put it back at the end; the user updates with the setup.
- **War Sails is dropped without a word** when the signed-in Steam account doesn't own it: a run "with" the DLC is then one without. `-WarSails`
  stops in that case.
- **The two-game run needs about 12 GB.** On a PC with 16 GB it works with little else open.
- **`-LoadSave` by name** looks in `Documents\...\Game Saves`. With OneDrive the user's campaign is in `OneDrive\Documents\...` and an
  old save of the same name may be in the other. Copy the save and its `.json` to a scratch folder and give the **full path**.
- **A stopped test run** leaves lowered graphics settings (put them back with `tools/autotest.ps1 -RestoreGraphics`), a copy
  `SnsAutotest_*` in the save folder, and `%TEMP%\sns_autotest_saves_*`. Compare before you delete.
- "A soldier qualified in the battle" fails in `-Additions` with battles: the test's fights are too short for 10 kills. Known, harmless.
- **`CampaignEvents.TickEvent` rests** while the campaign is paused or a menu is open. For work in every frame use
  `Feature.OnApplicationTick`. In a co-op load frames also pass before the map exists.
- **Look at the screenshots** of a run, don't only count errors: 1.12.1's characters lying flat and 1.16.0's misplaced name passed
  every check.
- The two-game run is the best test there is and found two faults of 1.16.0 that nothing else showed:
  `tools/autotest.ps1 -NoStoryMode -CoopServer -LoadSave "<path of the copy>" -Join -Nobles -Additions -Battles 1 -Days 1` (some 8 minutes).
- To read the game's own code without ildasm: `tools/dev/peek` (DEV_GUIDE, section 3).
