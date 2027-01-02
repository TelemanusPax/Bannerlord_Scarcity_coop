<#
.SYNOPSIS
  Automated soak test: deploys the staged module, starts Bannerlord directly with /sns_autotest, waits until the mod's
  harness has run the requested number of in-game days at fast-forward and quit, then prints the verdict, any errors
  from the Scarcity & Steel log and any exceptions in the game's rgl log that mention the mod.

.DESCRIPTION
  The harness starts a fresh sandbox campaign, never saves (all save paths are blocked) and quits by itself.
  With -Battles N it first fights N real field battles (battle smoke test, /sns_autotest_battles:N): a large mixed army
  against a hostile party next to the player, started through the encounter menu's "attack", Charge ordered, run at
  fast-forward until one side is beaten (5 real minutes at most), then the post-battle screens are closed and the day
  soak follows. Battles never run in a Coop process.
  With -Legends the Chronicle is opened page by page, photographed and copied to a file, a new year is celebrated and the
  title card of every battle of -Battles N is photographed (/sns_autotest_legends).

  With -Ashen the Ashen Host lands at once, its card, fires and the War Table are photographed, the beacons are lit, and the
  opponents of -Battles N are its lords: a captain first, then the warlord, with relics in the player's hands (/sns_autotest_ashen).
  With -Squad (and -Battles N) each battle is the squad test instead (/sns_autotest_squad): four tavern sellswords
  against ten looters, held in shield wall and charged when the looters come close; it checks that they attack.
  Three variants take turns: Charge straight from the shield wall, line first (the comparison), and the men left
  unalerted after deployment (the state of soldiers the game's start-of-battle wake-up missed), which tactics.troop_wake
  must wake (the check fails if nothing does); the player attacks in battles 1-3, the looters attack in 4-6, and so
  on.
  With -Sieges N, N siege assaults follow the field battles (/sns_autotest_sieges:N): the player's party, with the same
  army, besieges the nearest town of another faction (war is declared for it and peace made again afterwards), the
  siege camp's preparations are finished at once and the defenders get an engine on every free wall slot, then the
  siege menu's "Lead an assault" opens the battle, command is delegated to the AI, and after 4 real minutes at
  fast-forward the test calls the assault off (retreat, not a failure) and lifts the siege. Each assault checks the
  siege ammunition (piles and engines raised) and the hand-thrown stones' splash hook; every battle but the squad
  test also checks the stray-spawn repair (a soldier built at the map's corner must be moved onto the map).
  With -UiShots it first opens the mod's windows on the campaign map and saves a screenshot of each next to the
  log (sns_ui_*.png; /sns_autotest_ui). They take 70 MB in the game's log folder: delete them once you have looked at
  them (the next run does it otherwise).
  With -WithCoop, Coop is loaded but no Coop session runs, as in each player's game before hosting or joining; the
  mod's log is then ScarcityAndSteel_client.log. Coop applies its game patches only when a session starts
  (hosting or joining) and keeps them until the game closes, so this run plays like single-player with Coop's
  assemblies and start-up patches loaded.
  With -LoadSave NAME the harness loads a copy of the save NAME from the game's save folder instead of starting a new
  campaign (/sns_autotest_load), to check that an ongoing campaign carries on under this build. The script copies
  NAME.sav to SnsAutotest_NAME.sav, loads that copy and deletes it when the game has exited; the original is only
  read. A save made in co-op lists Coop among its modules, so pass -WithCoop with it.
  With -CoopServer -LoadSave NAME the copy is loaded the way Coop's Host button loads a save: a Coop server process
  (/server /coopsave), which applies Coop's patches first and then loads the copy and its co-op session (NAME.json,
  copied too). No player connects, so the run checks that the server loads the campaign and runs it with this build;
  Coop keeps time paused without a player, and the harness sets it running through Coop's own time control. The
  server is not listed (every -CoopServer run passes /coopvisibility None). Add -NoStoryMode when the save was made
  without StoryMode (co-op saves are).
  With -CloseServer (and -CoopServer -LoadSave NAME) the run checks that the server closes after the host
  (/sns_autotest_close): a hidden stand-in plays the host's game, "a friend" plays on, leaves, comes back and leaves,
  then the server must save and quit by itself. Its save and session are copied to %TEMP%\sns_autotest_closed.
  With -Join (and -CoopServer -LoadSave NAME) a real player's game joins that server on this PC, the way Coop's Host button
  does it: the player's game starts first (/sns_autotest_join), and once it is at the main menu and tries to join, the
  server starts with that game as its owner (/sns_autotest_serve). The player gets the hero the save's co-op session has
  for this Steam account, compares settings, clock and party with the server, uses the mod's own messages, walks, fights
  -Battles N (-Perf, -BattleSizes) against a party the server puts beside it, lets -Days pass and quits; then the server
  has to see in Coop's own list that nobody is left, save and quit, as for -CloseServer. Each day and at the end the two
  games compare the whole world: who owns which fief, the wars, the clans, the captive lords, and how many parties, men and
  recruits there are. With -UiShots the player also opens the mod's windows. Two copies of the game run at once, as when hosting. While it runs, Coop shows "In a co-op campaign" on Discord if that is open.
  Before every run the script fingerprints each file in the game's save folder (and, for -LoadSave and -CoopServer
  runs, copies them aside); afterwards it compares them, puts back any file the run changed or deleted, deletes the
  copies it made and lists any other new file.
  When the list of loaded modules differs from the game's last start (with and without -WithCoop, say), the game
  shows an OK-only "Mod change detected" notice (it clears its runtime shader cache) and waits; the script presses
  OK on that exact notice and on nothing else.
  For the run the game uses its lowest graphics settings in a 1280x720 window at half resolution, so tests take as
  little of the machine as possible: the script copies the user's Configs\engine_config.txt and BannerlordConfig.txt
  to %TEMP%\sns_autotest_graphics, lowers the graphics options in engine_config.txt, and once the game has exited
  (it writes its settings back when it closes) puts both files back byte for byte and deletes the copy. A run that
  was stopped before it could put them back leaves the copy; the next run (or -RestoreGraphics on its own) puts it
  back first, but only while engine_config.txt still holds the test's settings, so settings changed since are kept.
  -KeepGraphics runs with the user's own settings.
  The game's windows stay behind the others, so that whoever uses the PC meanwhile keeps the keyboard, and their keys don't
  reach the campaign (the space bar would stop the time). Measured battles (-Perf) leave the window in front.
  Requires Steam to be running. Refuses to start if Bannerlord is already running.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 30
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 1 -Battles 2   # battle smoke test
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 1 -Battles 6 -Squad   # squad test, every variant from both sides
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 1 -Battles 1 -Sieges 1   # a field battle, then a siege assault
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 30 -CoopServer   # Coop server process
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 3 -Battles 1 -WithCoop   # Coop loaded, no session
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 2 -WithCoop -LoadSave CoopPrePatchSave   # a copy of a real campaign
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 3 -CoopServer -NoStoryMode -LoadSave CoopPrePatchSave   # as Coop hosts it
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 2 -CoopServer -NoStoryMode -LoadSave CoopPrePatchSave -Join   # host and play it
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 1 -Battles 3 -Perf -BattleSizes 300,600,1000   # measured battles (LAG.md)
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 1 -Battles 3 -Perf -BattleSizes 300,600,1000 -Vanilla   # the same, mod features off
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 1 -Battles 2 -Perf -BattleSizes 800,1000 -NoRts   # the mod without its RTS camera
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 3 -Battles 1 -Taom -Patience 10   # Middle-earth, the first start
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -RestoreGraphics   # put back settings a stopped run left lowered

  Measured battles (-Perf, DECISIONS PF1): each field battle sets the game's battle size to the next of -BattleSizes (the
  closest size the game offers), the armies grow to fill it, and the battle runs at normal speed until -PerfWindow
  seconds (default 60) into the fighting (from the first casualty) before the test retreats; no feature checks run. The battle performance log writes a "[perf]" line for
  each (frame times, soldiers, the game's mission tick, and with -Profile the mod's time by area and method). -Vanilla
  starts the mod with every feature and patch off except the harness and the performance log: the game on its own.
  -NoRts keeps the built-in RTS camera and command system off (DECISIONS RT1); -Vanilla already does.
  -Capture checks who gets a castle that a mercenary player takes (DECISIONS SG10): a siege won by a player's party alone,
  and one won with a lord of the kingdom in the camp. Every run lists the castles and towns that players own or took last.
  -Chase walks a player's party, made much stronger than the lord, at enemy lords on the map and measures whether and how
  soon they run and whether they keep running (DECISIONS CO35, CA19): on a Coop server as Coop does it, with the quicker
  turns alone and with all of the mod's help, in single-player without and with it. -ChaseQuick runs only the last kind.
  -Recruit checks whether other clans recruit in a player's fiefs only while the player lets them (DECISIONS RE45): at once
  through the game's own recruiting, then with half of -Days allowed and half denied while the campaign runs by itself.
  -Victory checks the skill XP for a battle that players fight themselves in co-op (DECISIONS SK42, only with -CoopServer):
  its losses are recorded the way Coop does it, then once more the way the game counts a battle it resolves itself.
  -Nobles checks who captures beaten lords (DECISIONS RE47): lords against lords, then (-CoopServer) players and lords against lords.
  -SiegeAt <settlement id> (with -Join) names the fief the test has besieged for the player to break into; without it the
  nearest one of the player's realm (1.11.0).
  -Story starts the game's story campaign instead of a sandbox one and skips its tutorial (1.11.0): with -Additions the Guild is
  then the story's own training field.
  -Additions uses the features of 1.11.0 as a player does (DECISIONS FD6, CH1, CH2, MG1, PR1): food for a fief, a new name and
  face, a purchase at the Merchant's Guild, and with -Battles a promoted soldier; in single-player and with -Join.
  -Newborns (with -Battles, single-player) builds 1,500 horsemen during the fight and has them or their horses die or leave
  at once, as Coop does with soldiers it held back (/sns_autotest_newborns, DECISIONS CO47).
  -Leaks (single-player, with or without -WithCoop) leaves the campaign for the main menu after the days and checks that
  nothing of it is left in the mod's memory (DECISIONS PF5).
  With -WithCoop it measures Coop loaded outside a session. The graphics are lowered as for every run, so the numbers
  are for comparing runs, not the frame rate on your settings.

  Middle-earth (-Taom, DECISIONS ME1): the same runs with Tales from the Age of Men, in the module order its setup uses.
  TAOM must be installed, and for -WithCoop, -CoopServer and -Join also Coop and TAOM.CoopCompat, which
  ScarcityAndSteel-MiddleEarth-Setup.exe --yes --no-launch puts in place. Terrain Quality stays at Medium, which TAOM's map
  needs. The first start after an installation builds TAOM's shaders, which can take an hour or more: give that run
  -Patience 10, which multiplies every time limit of the test.
  -BattleSides 'mirkwood=150:empire_s=300;vlandia=300:isengard=300' lets two realms' men fight each other to the end, led by
  the AI on both sides and made up as their lords' parties are (so load a save that has them); each pair fights twice, the
  second time with the sides swapped, so give -Battles two for each. -Set 'armour.strength=0.5;...' changes settings of the
  mod for one run, without touching your settings file.
  -World writes down the world the campaign started in (sns_world.txt beside the log): its peoples and troop trees, kingdoms,
  notables, which mod's class answers each of the game's rules and which methods this mod patches together with another.
  -Sample writes down whose code the campaign map's time goes to at fast-forward (sns_samples_ROLE.txt beside the log; with
  -Join one for the server and one for the player's game): the game's, Coop's, TAOM's or this mod's, and the way there.
  -Defend turns -Join's battles round: no test army, 11 bandits beside the player's party, and the server has them
  attack it, as bandits on the map do (/sns_autotest_battle_defend).
  -Tournament has -Join's player enter the nearest tournament in Coop's menus instead of the battles and days: they join
  their matches and win them at once, watch the others, and the View Character key ("`") is pressed again and again
  whenever their character is not fighting, as a player did when their game stopped after a won match
  (/sns_autotest_tournament). The run ends when the tournament does.
  -Speed N lets the days pass at N times the normal speed, where the game's fast-forward has 4: 8 is TAOM's Extra Fast
  Forward button, 16 its turbo. With -Join it counts for both games. Every day's line in the log says how long it took.
  -MakeSave NAME ends a single-player run by saving its campaign; the script moves the save out of the save folder to
  %TEMP%\sns_autotest_made\NAME.sav. -LoadSave also takes the path of such a file. That is how a world gets its first co-op
  campaign, as for players: Coop hosts a campaign begun in single-player, and -Join then makes a new character in it.
#>
param(
    [int]$Days = 30,
    [int]$Battles = 0,
    [int]$Sieges = 0,
    [switch]$UiShots,
    [switch]$Squad,
    [switch]$Legends,
    [switch]$Ashen,
    [switch]$CoopServer,
    [switch]$WithCoop,
    [string]$LoadSave,
    [switch]$NoStoryMode,
    [switch]$Perf,
    [string[]]$BattleSizes = @(),
    [int]$PerfWindow = 60,
    [string]$BattleSides,
    [string]$Set,
    [switch]$Vanilla,
    [switch]$Profile,
    [switch]$NoRts,
    [switch]$Capture,
    [switch]$Chase,
    [switch]$ChaseQuick,
    [switch]$Recruit,
    [switch]$Victory,
    [switch]$Nobles,
    [switch]$Leaks,
    [switch]$Newborns,
    [switch]$Additions,
    [switch]$Story,
    [switch]$CloseServer,
    [switch]$Join,
    [switch]$Defend,
    [switch]$Tournament,
    [switch]$Taom,
    [switch]$WarSails,
    [switch]$Sea,
    [switch]$World,
    [switch]$Sample,
    [int]$Speed = 0,
    [string]$SiegeAt,
    [string]$MakeSave,
    [int]$Patience = 1,
    [int]$TimeoutMinutes = 75,
    [switch]$KeepGraphics,
    [switch]$RestoreGraphics,
    [string]$GameFolder = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord'
)
$ErrorActionPreference = 'Stop'
$bin = Join-Path $GameFolder 'bin\Win64_Shipping_Client'
$exe = Join-Path $bin 'Bannerlord.exe'
$logDir = Join-Path $env:ProgramData 'Mount and Blade II Bannerlord\logs'

if ($CoopServer -and $WithCoop) { throw 'Use -CoopServer or -WithCoop, not both.' }
if ($MakeSave -and $CoopServer) { throw '-MakeSave saves a single-player campaign; a Coop server saves its own when it closes (-Join).' }
if (Get-Process -Name 'Bannerlord*' -ErrorAction SilentlyContinue) { throw 'Bannerlord is already running; close it first.' }

# Graphics for the run (see the description): the lowest value of every graphics option, a small window, half resolution.
$configDir = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Mount and Blade II Bannerlord\Configs'
$engineConfig = Join-Path $configDir 'engine_config.txt'
$graphicsBackup = Join-Path $env:TEMP 'sns_autotest_graphics'
$testGraphics = [ordered]@{
    'display_mode' = '0'; 'display_width' = '1280'; 'display_height' = '720'; 'resolution_scale' = '50.0000'
    'enable_dynamic_resolution_scale' = '0'; 'texture_budget' = '0'; 'texture_quality' = '0'; 'texture_filtering' = '0'
    'shader_quality' = '0'; 'foliage_quality' = '0'; 'decal_quality' = '0'; 'water_quality' = '0'; 'terrain_quality' = '0'
    'lighting_quality' = '0'; 'particle_quality' = '0'; 'particle_detail' = '0'; 'character_detail' = '0'
    'environment_detail' = '0'; 'shadowmap_type' = '0'; 'shadowmap_filtering' = '0'; 'shadowmap_resolution' = '0'
    'animation_sampling_quality' = '0'; 'antialiasing_technique' = '0'; 'occlusion_technique' = '0'; 'tesselation' = '0'
    'enable_cloth_simulation' = '0'; 'enable_flora_sway' = '0'; 'number_of_ragdolls' = '0'; 'postfx_dof' = '0'
    'postfx_sssss' = '0'; 'postfx_ssr' = '0'; 'postfx_bloom' = '0'; 'postfx_sunshafts' = '0'; 'postfx_streaks' = '0'
    'postfx_grain' = '0'; 'postfx_lens_flares' = '0'; 'postfx_motion_blur' = '0'; 'postfx_vignette' = '0'
    'postfx_hexagon_vignette' = '0'; 'postfx_chromatic_aberration' = '0'
}
# The game throws away the shaders it has built whenever the list of modules changes. Runs with and without Coop or TAOM
# take turns, and Middle-earth's first battle builds over 5,000 (17 minutes), so the runs keep them.
$testGraphics['keep_shader_cache_on_module_change'] = '1'
# TAOM's map needs Terrain Quality Medium (docs/features/middle-earth.md).
if ($Taom) { $testGraphics['terrain_quality'] = '2' }
# True while engine_config.txt still holds the test's values (the game rewrites the file when it exits, so values are
# compared, not bytes). The terrain quality depends on -Taom, so it says nothing about a run that was stopped.
function Test-TestGraphics {
    if (-not (Test-Path -LiteralPath $engineConfig)) { return $false }
    $values = @{}
    foreach ($line in [IO.File]::ReadAllLines($engineConfig)) {
        $i = $line.IndexOf('=')
        if ($i -gt 0) { $values[$line.Substring(0, $i).Trim()] = $line.Substring($i + 1).Trim() }
    }
    foreach ($key in $testGraphics.Keys) { if ($key -notin 'terrain_quality', 'keep_shader_cache_on_module_change' -and $values.ContainsKey($key) -and $values[$key] -ne $testGraphics[$key]) { return $false } }
    return $true
}
# Puts the user's own files back byte for byte and deletes the copy.
function Restore-UserGraphics([string]$why) {
    foreach ($saved in Get-ChildItem -LiteralPath $graphicsBackup -File) {
        [IO.File]::WriteAllBytes((Join-Path $configDir $saved.Name), [IO.File]::ReadAllBytes($saved.FullName))
    }
    Remove-Item -LiteralPath $graphicsBackup -Recurse -Force
    "Graphics: your own settings are back ($why)."
}
if (Test-Path -LiteralPath $graphicsBackup) {
    if (Test-TestGraphics) { Restore-UserGraphics 'left lowered by a run that was stopped' }
    else {
        $stale = $graphicsBackup + '_' + (Get-Date -Format 'yyyyMMdd_HHmmss')
        Rename-Item -LiteralPath $graphicsBackup -NewName (Split-Path $stale -Leaf)
        "Graphics: a copy from a stopped run was left, but engine_config.txt was changed since; kept your current settings (the old copy is in $stale)."
    }
}
if ($RestoreGraphics) {
    if (-not (Test-Path -LiteralPath $graphicsBackup)) { 'Graphics: nothing left to put back.' }
    return
}
if (-not (Get-Process -Name 'steam' -ErrorAction SilentlyContinue)) { throw 'Steam is not running; start Steam and sign in first.' }

# Earlier runs' screenshots and crash reports go. Coop's crash reporter writes a report whenever a game is stopped by
# force; a test's reports get a folder of their own (COOP_CRASH_OUTPUT, below) instead of the player's Documents.
Get-ChildItem -LiteralPath $logDir -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -like 'sns_ui_*.png' -or $_.Name -like 'sns_recruits_*.txt' -or $_.Name -like 'sns_samples_*.txt' -or $_.Name -eq 'sns_world.txt' } | Remove-Item -Force
$crashReports = Join-Path $env:TEMP 'sns_autotest_crash_reports'
if (Test-Path -LiteralPath $crashReports) { Remove-Item -LiteralPath $crashReports -Recurse -Force }

& (Join-Path $PSScriptRoot 'deploy.ps1') -GameFolder $GameFolder

$modules = @('Native', 'SandBoxCore', 'Sandbox')
if (-not $NoStoryMode) { $modules += 'StoryMode' }
$modules += 'CustomBattle'
# War Sails needs the story module and comes before Coop, as the launcher orders them (DECISIONS WS1).
if ($WarSails) {
    if ($Taom) { throw 'War Sails does not fit TAOM: use -WarSails or -Taom.' }
    if ($NoStoryMode) { throw 'War Sails needs the story module: leave out -NoStoryMode.' }
    $modules += 'NavalDLC'
}
if ($Taom) { $modules = @('TAOM.Dependencies') + $modules + @('TAOM_Map', 'LOTRLOME_Armory', 'TAOM') }
if ($CoopServer -or $WithCoop) { $modules += 'Coop' }
if ($Taom -and ($CoopServer -or $WithCoop)) { $modules += 'TAOM.CoopCompat' }
$modules += 'ScarcityAndSteel'
$missing = @($modules | Where-Object { -not (Test-Path -LiteralPath (Join-Path $GameFolder "Modules\$_\SubModule.xml")) })
if ($missing.Count -gt 0) { throw "Not installed in the game: $($missing -join ', ')." }
$gameArgs = @('/singleplayer')
# A test server is never listed: Coop lists a server publicly unless told otherwise (/coopvisibility).
if ($CoopServer) { $gameArgs += @('/server', '/coopvisibility', 'None') }
$gameArgs += @('/sns_autotest', "/sns_autotest_days:$Days")
if ($Patience -gt 1) { $gameArgs += "/sns_autotest_patience:$Patience" }
if ($Battles -gt 0) { $gameArgs += "/sns_autotest_battles:$Battles" }
if ($Sieges -gt 0) { $gameArgs += "/sns_autotest_sieges:$Sieges" }
if ($Sea) {
    if (-not $WarSails -or $Battles -lt 1) { throw '-Sea needs -WarSails and -Battles.' }
    $gameArgs += '/sns_autotest_sea'
}
if ($UiShots) { $gameArgs += '/sns_autotest_ui' }
if ($Squad) { $gameArgs += '/sns_autotest_squad' }
if ($Legends) { $gameArgs += '/sns_autotest_legends' }
if ($Ashen) { $gameArgs += '/sns_autotest_ashen' }
if ($Perf) {
    $gameArgs += @('/sns_autotest_perf', "/sns_autotest_perfwindow:$PerfWindow")
    # "300,600,1000" arrives as one string with -File and as an array from a PowerShell prompt.
    $sizes = @(($BattleSizes -join ',') -split '[,;\s]+' | Where-Object { $_ })
    if ($sizes.Count -gt 0) { $gameArgs += ('/sns_autotest_battlesizes:' + ($sizes -join ',')) }
}
if ($BattleSides) { $gameArgs += "/sns_autotest_sides:$BattleSides" }
if ($Set) { $gameArgs += "/sns_autotest_set:$Set" }
# The test stops by itself a little before the script would stop the game.
if ($TimeoutMinutes -gt 75) { $gameArgs += "/sns_autotest_minutes:$($TimeoutMinutes - 15)" }
if ($Vanilla) { $gameArgs += '/sns_autotest_vanilla' }
if ($Profile) { $gameArgs += '/sns_autotest_profile' }
if ($NoRts) { $gameArgs += '/sns_rts_off' }
if ($Capture) { $gameArgs += '/sns_autotest_capture' }
if ($Chase) { $gameArgs += '/sns_autotest_chase' }
if ($ChaseQuick) { $gameArgs += '/sns_autotest_chase_quick' }
if ($Recruit) { $gameArgs += '/sns_autotest_recruit' }
if ($Victory) { $gameArgs += '/sns_autotest_victory' }
if ($Nobles) { $gameArgs += '/sns_autotest_nobles' }
if ($Leaks) { $gameArgs += '/sns_autotest_leaks' }
if ($Newborns) { $gameArgs += '/sns_autotest_newborns' }
if ($Additions) { $gameArgs += "/sns_autotest_additions" }
if ($Story) {
    if ($NoStoryMode -or $CoopServer -or $LoadSave) { throw "-Story starts a new story campaign: not with -NoStoryMode, -CoopServer or -LoadSave." }
    $gameArgs += "/sns_autotest_story"
}
if ($World) { $gameArgs += '/sns_autotest_world' }
if ($Sample) { $gameArgs += '/sns_autotest_sample' }
if ($Speed -gt 0) { $gameArgs += "/sns_autotest_speed:$Speed" }
if ($SiegeAt) { $gameArgs += "/sns_autotest_siege_at:$SiegeAt" }
if ($MakeSave) { $gameArgs += "/sns_autotest_makesave:SnsAutotest_$MakeSave" }
$hostSignal = $null
if ($CloseServer) {
    if (-not $CoopServer -or -not $LoadSave) { throw '-CloseServer needs -CoopServer and -LoadSave.' }
    $hostSignal = Join-Path $env:TEMP ('sns_autotest_host_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.txt')
    $gameArgs += @('/sns_autotest_close', "/sns_autotest_close_signal:$hostSignal")
}
$joinSignal = $null
$playerArgs = @()
if ($Join) {
    if (-not $CoopServer -or -not $LoadSave) { throw '-Join needs -CoopServer and -LoadSave.' }
    if ($CloseServer) { throw 'Use -Join or -CloseServer, not both: -Join checks the closing with a real player.' }
    $joinSignal = Join-Path $env:TEMP ('sns_autotest_join_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.txt')
    # The battles are the player's to fight, and the windows theirs to open; -Vanilla and the time limit count for both games.
    $fights = @($gameArgs | Where-Object { $_ -match '^/(sns_autotest_(battles:.*|ui|perf|perfwindow:.*|battlesizes:.*|profile)|sns_rts_off)$' })
    $gameArgs = @($gameArgs | Where-Object { $fights -notcontains $_ }) + '/sns_autotest_serve'
    $playerArgs = @('/singleplayer', '/sns_autotest', '/sns_autotest_join', "/sns_autotest_days:$Days", "/sns_autotest_join_signal:$joinSignal") + $fights
    if ($Sea) { $playerArgs += '/sns_autotest_sea' }
    if ($Patience -gt 1) { $playerArgs += "/sns_autotest_patience:$Patience" }
    if ($TimeoutMinutes -gt 75) { $playerArgs += "/sns_autotest_minutes:$($TimeoutMinutes - 15)" }
    if ($Vanilla) { $playerArgs += '/sns_autotest_vanilla' }
    if ($Sample) { $playerArgs += '/sns_autotest_sample' }
    if ($Speed -gt 0) { $playerArgs += "/sns_autotest_speed:$Speed" }
    if ($Defend) { $playerArgs += '/sns_autotest_battle_defend' }
    if ($Legends) { $playerArgs += '/sns_autotest_legends' }
    if ($Ashen) { $playerArgs += '/sns_autotest_ashen' }
    if ($Additions) { $playerArgs += "/sns_autotest_additions" }
    if ($Tournament) { $playerArgs += '/sns_autotest_tournament' }
}
if ($Defend -and -not $Join) { throw '-Defend is for -Join: the server has bandits attack the joined player.' }
if ($Tournament -and -not $Join) { throw '-Tournament is for -Join: the joined player enters a tournament.' }
$saveDir = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Mount and Blade II Bannerlord\Game Saves'

# The save folder before the run: every file's size and hash, and for -LoadSave / -CoopServer runs a copy of each, so a
# file the run changes or deletes can be put back.
function Get-SaveFolderState([string]$folder) {
    $state = @{}
    if (-not (Test-Path -LiteralPath $folder)) { return $state }
    foreach ($file in Get-ChildItem -LiteralPath $folder -File) {
        $state[$file.Name] = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
    }
    return $state
}
$savesBefore = Get-SaveFolderState $saveDir
$saveBackup = $null
if ($LoadSave -or $CoopServer) {
    $saveBackup = Join-Path $env:TEMP ('sns_autotest_saves_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
    New-Item -ItemType Directory -Path $saveBackup -Force | Out-Null
    foreach ($name in $savesBefore.Keys) { Copy-Item -LiteralPath (Join-Path $saveDir $name) -Destination (Join-Path $saveBackup $name) }
    "Save folder: $($savesBefore.Count) file(s) fingerprinted and copied to $saveBackup for the run."
} else {
    "Save folder: $($savesBefore.Count) file(s) fingerprinted for the run."
}

$saveCopies = @()
if ($LoadSave) {
    $saveFile = if ($LoadSave -like '*.sav') { $LoadSave } else { Join-Path $saveDir "$LoadSave.sav" }
    if (-not (Test-Path -LiteralPath $saveFile)) { throw "No save $saveFile." }
    $copyName = 'SnsAutotest_' + ((Split-Path $saveFile -Leaf) -replace '\.sav$' -replace '^SnsAutotest_')
    $saveCopy = Join-Path $saveDir "$copyName.sav"
    Copy-Item -LiteralPath $saveFile -Destination $saveCopy -Force
    $saveCopies += $saveCopy
    $sessionFile = $saveFile -replace '\.sav$', '.json'
    if ($CoopServer -and (Test-Path -LiteralPath $sessionFile)) {
        $sessionCopy = Join-Path $saveDir "$copyName.json"
        Copy-Item -LiteralPath $sessionFile -Destination $sessionCopy -Force
        $saveCopies += $sessionCopy
    }
    "Loading a copy of $LoadSave ($(($saveCopies | ForEach-Object { Split-Path $_ -Leaf }) -join ', ')); the original is only read."
    if ($CoopServer) { $gameArgs += @('/coopsave', $copyName) }
    else { $gameArgs += "/sns_autotest_load:$copyName" }
}
$gameArgs += ('_MODULES_*' + ($modules -join '*') + '*_MODULES_')
$playerArgs += ('_MODULES_*' + ($modules -join '*') + '*_MODULES_')

# The harness allows itself 12 more real minutes per battle or siege; wait a little longer than that.
$waitMinutes = $Patience * ($TimeoutMinutes + 13 * [Math]::Max(0, $Battles + $Sieges))

# The game's "Mod change detected" notice: a message box with one OK button that blocks start-up until pressed.
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices;
public static class SnsGameNotice {
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    static string Text(IntPtr h) { var s = new StringBuilder(2048); GetWindowText(h, s, 2048); return s.ToString(); }
    static string Class(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    // Presses the button on the process's box if it has the given title, text and number of buttons.
    static string Press(uint pid, string title, string text, string button, int expected, string done) {
        string result = null;
        EnumWindows((h, l) => {
            uint owner; GetWindowThreadProcessId(h, out owner);
            if (owner != pid || Class(h) != "#32770" || Text(h) != title) return true;
            IntPtr found = IntPtr.Zero; int buttons = 0; bool known = false;
            EnumChildWindows(h, (c, l2) => {
                string cls = Class(c), t = Text(c);
                if (cls == "Button") { buttons++; if (t == button) found = c; }
                if (cls == "Static" && t.StartsWith(text)) known = true;
                return true;
            }, IntPtr.Zero);
            if (found == IntPtr.Zero || buttons != expected || !known) { result = "a \"" + title + "\" box with unexpected text or buttons; left alone"; return false; }
            PostMessage(h, 0x0111 /* WM_COMMAND */, (IntPtr)GetDlgCtrlID(found), found);
            result = done;
            return false;
        }, IntPtr.Zero);
        return result;
    }
    // "Mod change detected": OK.
    public static string PressOk(uint pid) {
        return Press(pid, "Mod change detected", "A change in your active mods was detected.", "OK", 1,
            "pressed OK on \"Mod change detected\" (the game clears its runtime shader cache)");
    }
    // "Safe Mode": No. The game asks while another copy of it runs, which hasn't exited yet (-Join; also when hosting), and after a session that was cut off.
    public static string PressNo(uint pid) {
        return Press(pid, "Safe Mode", "Game shut down unexpectedly on previous session.", "&No", 2,
            "answered No to \"Safe Mode\" (another copy of the game is running, or the last session was cut off)");
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int how);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint flags);
    // Somebody may be using the PC meanwhile. When the process's window comes to the front, it goes behind all others and the
    // window that was in front before gets the keyboard back: minimising a window makes Windows activate the next one.
    public static bool StepBack(uint pid) {
        IntPtr front = GetForegroundWindow();
        uint owner; GetWindowThreadProcessId(front, out owner);
        if (front == IntPtr.Zero || owner != pid || Class(front) == "#32770") return false;
        ShowWindowAsync(front, 6 /* SW_MINIMIZE */);
        System.Threading.Thread.Sleep(150);
        ShowWindowAsync(front, 4 /* SW_SHOWNOACTIVATE */);
        SetWindowPos(front, (IntPtr)1 /* HWND_BOTTOM */, 0, 0, 0, 0, 0x4013 /* no size, no move, no activation, don't wait */);
        return true;
    }
}
'@

# While the game runs, its windows leave the keyboard to whoever uses the PC. Not for measured battles: a window in the
# background may run at another frame rate.
function Step-Back {
    param([System.Diagnostics.Process[]]$Games)
    if ($Perf) { return }
    foreach ($game in $Games) {
        if ($game -and -not $game.HasExited -and [SnsGameNotice]::StepBack([uint32]$game.Id)) { $script:stepsBack++ }
    }
}
$stepsBack = 0

# The game's own crash watchdog (Watchdog\Watchdog.exe -p <pid> beside the game) is attached to each game as a debugger.
# When the game crashes it writes "Crash occurred" in watchdog_log_<pid>.txt and holds the game, waiting for a dump that
# doesn't come: the game can't be stopped until its watchdog is.
function Test-GameCrashed([System.Diagnostics.Process]$game) {
    if (-not $game -or $game.HasExited) { return $false }
    $log = Join-Path $logDir "watchdog_log_$($game.Id).txt"
    return (Test-Path -LiteralPath $log) -and [bool](Select-String -LiteralPath $log -SimpleMatch 'Crash occurred' -Quiet)
}

# Stops a game this run started, its watchdog first.
function Stop-TestGame([System.Diagnostics.Process]$game) {
    if (-not $game -or $game.HasExited) { return }
    Get-CimInstance Win32_Process -Filter "Name = 'Watchdog.exe'" -ErrorAction SilentlyContinue |
        Where-Object { $_.CommandLine -match "\s-p\s+$($game.Id)(\s|$)" } |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Stop-Process -Id $game.Id -Force -ErrorAction SilentlyContinue
    $game.WaitForExit(30000) | Out-Null
}
# The game silently starts without War Sails when the Steam account doesn't own it or its version doesn't fit; the game's
# own log then says which modules it left out.
function Test-WarSailsDropped([System.Diagnostics.Process]$game) {
    if (-not $game) { return $false }
    $log = Join-Path $logDir "rgl_log_$($game.Id).txt"
    return (Test-Path -LiteralPath $log) -and [bool](Select-String -LiteralPath $log -Pattern 'filtered module list .*NavalDLC.* -> ' -Quiet)
}
$warSailsDropped = $false
$crashCheckAt = Get-Date

$graphicsLowered = $false
$p = $null
$hostStandIn = $null
$player = $null
try {
    $env:COOP_CRASH_OUTPUT = $crashReports
    if ($CloseServer) {
        # Plays the host's game: it ends with the exit code written into the signal file, or after the run's time limit.
        $wait = "`$end = (Get-Date).AddMinutes($waitMinutes); while ((Get-Date) -lt `$end -and -not (Test-Path -LiteralPath '$hostSignal')) { Start-Sleep -Milliseconds 200 }; exit [int](Get-Content -LiteralPath '$hostSignal' -ErrorAction SilentlyContinue)"
        $hostStandIn = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-EncodedCommand', [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($wait))) -WindowStyle Hidden -PassThru
        $gameArgs = @('/coopowner', $hostStandIn.Id) + $gameArgs
        "Host's game: a stand-in (process $($hostStandIn.Id)) that ends when the check says so."
    }
    if (-not $KeepGraphics -and (Test-Path -LiteralPath $engineConfig)) {
        New-Item -ItemType Directory -Path $graphicsBackup -Force | Out-Null
        foreach ($name in 'engine_config.txt', 'BannerlordConfig.txt') {
            $path = Join-Path $configDir $name
            if (Test-Path -LiteralPath $path) { Copy-Item -LiteralPath $path -Destination (Join-Path $graphicsBackup $name) -Force }
        }
        $graphicsLowered = $true
        $bytes = [IO.File]::ReadAllBytes($engineConfig)
        $bom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
        $text = (New-Object System.Text.UTF8Encoding $bom).GetString($bytes)
        if ($bom) { $text = $text.Substring(1) }
        foreach ($key in $testGraphics.Keys) {
            $text = [regex]::Replace($text, '(?m)^' + [regex]::Escape($key) + '[ \t]*=[^\r\n]*', ($key + ' = ' + $testGraphics[$key]))
        }
        [IO.File]::WriteAllText($engineConfig, $text, (New-Object System.Text.UTF8Encoding $bom))
        "Graphics: lowest settings in a 1280x720 window for the run; your own settings are copied to $graphicsBackup and go back when the game has exited."
    }
    elseif ($Perf) {
        # Measured battles set the game's battle size, which the game may save; with -KeepGraphics only that file is copied.
        $bannerlordConfig = Join-Path $configDir 'BannerlordConfig.txt'
        if (Test-Path -LiteralPath $bannerlordConfig) {
            New-Item -ItemType Directory -Path $graphicsBackup -Force | Out-Null
            Copy-Item -LiteralPath $bannerlordConfig -Destination (Join-Path $graphicsBackup 'BannerlordConfig.txt') -Force
            $graphicsLowered = $true
            "Settings: your own graphics for the run; BannerlordConfig.txt (the battle size) is copied to $graphicsBackup and goes back when the game has exited."
        }
    }

    $started = Get-Date
    if ($Join) {
        "Launching the player's game: Bannerlord.exe $($playerArgs -join ' ')"
        $player = Start-Process -FilePath $exe -ArgumentList $playerArgs -WorkingDirectory $bin -PassThru
        $playerNotice = $false
        $playerSafeMode = $false
        while (-not (Test-Path -LiteralPath $joinSignal)) {
            if ($player.WaitForExit(500)) { throw "The player's game ended before it tried to join (code $($player.ExitCode)); see its log." }
            Step-Back $player
            if (-not $playerNotice) {
                $notice = [SnsGameNotice]::PressOk([uint32]$player.Id)
                if ($notice) { "Player's game, start-up: $notice."; $playerNotice = $true }
            }
            if (-not $playerSafeMode) {
                $notice = [SnsGameNotice]::PressNo([uint32]$player.Id)
                if ($notice) { "Player's game, start-up: $notice."; $playerSafeMode = $true }
            }
            if (((Get-Date) - $started).TotalMinutes -gt 15 * $Patience) { throw "The player's game did not reach the main menu in $(15 * $Patience) minutes." }
        }
        "The player's game (process $($player.Id)) is at the main menu and tries to join after $([int]((Get-Date) - $started).TotalSeconds) s; now the server."
        $gameArgs = @('/coopowner', $player.Id) + $gameArgs
    }
    "Launching: Bannerlord.exe $($gameArgs -join ' ')"
    $p = Start-Process -FilePath $exe -ArgumentList $gameArgs -WorkingDirectory $bin -PassThru
    $deadline = $started.AddMinutes($waitMinutes)
    $noticeSeen = $false
    $safeModeSeen = $false
    while (-not $p.WaitForExit(500)) {
        Step-Back $player, $p
        if (((Get-Date) - $crashCheckAt).TotalSeconds -ge 10) {
            $crashCheckAt = Get-Date
            if (Test-GameCrashed $player) {
                "CRASH: the player's game crashed (its watchdog asked for a dump); stopping it. The stack, if the mod saw it, is in the player's log."
                Stop-TestGame $player
            }
            if (Test-GameCrashed $p) {
                "CRASH: the game crashed (its watchdog asked for a dump); stopping it. The stack, if the mod saw it, is in its log."
                Stop-TestGame $p
                break
            }
            if ($WarSails -and (Test-WarSailsDropped $p)) {
                "WAR SAILS NOT LOADED: the game left War Sails out (Steam account without it, or a War Sails for another game version); stopping it. This run says nothing about War Sails."
                $warSailsDropped = $true
                Stop-TestGame $p
                break
            }
        }
        if (-not $noticeSeen -and ((Get-Date) - $started).TotalMinutes -lt 15) {
            $notice = [SnsGameNotice]::PressOk([uint32]$p.Id)
            if ($notice) { "Game start-up: $notice."; $noticeSeen = $true }
        }
        if (-not $safeModeSeen) {
            $notice = [SnsGameNotice]::PressNo([uint32]$p.Id)
            if ($notice) { "Game start-up: $notice."; $safeModeSeen = $true }
        }
        if ((Get-Date) -ge $deadline) {
            "TIMEOUT after $waitMinutes minutes; stopping the game."
            Stop-TestGame $p
            break
        }
    }
    "Game exited after $([int]((Get-Date) - $started).TotalMinutes) minutes with code $($p.ExitCode)."
    if ($stepsBack -gt 0) { "The game's windows came to the front $stepsBack time(s) and were put behind the others." }
    if ($player) {
        if ($player.WaitForExit(60000)) { "The player's game ended with code $($player.ExitCode), $([Math]::Round(($p.ExitTime - $player.ExitTime).TotalSeconds)) s before the server." }
        else { "The player's game was still running a minute after the server; stopping it." }
    }
} finally {
    Remove-Item Env:\COOP_CRASH_OUTPUT -ErrorAction SilentlyContinue
    if ($player -and -not $player.HasExited) { Stop-TestGame $player }
    if ($joinSignal -and (Test-Path -LiteralPath $joinSignal)) { Remove-Item -LiteralPath $joinSignal -Force }
    if ($hostStandIn -and -not $hostStandIn.HasExited) { Stop-Process -Id $hostStandIn.Id -Force -ErrorAction SilentlyContinue }
    if ($hostSignal -and (Test-Path -LiteralPath $hostSignal)) { Remove-Item -LiteralPath $hostSignal -Force }
    if ($graphicsLowered) {
        if ($p -and -not $p.HasExited) { "Graphics: the game is still running, so your settings stay copied in $graphicsBackup; the next run or -RestoreGraphics puts them back." }
        else { Restore-UserGraphics 'the run is over' }
    }
}
if ($CloseServer -or $Join) {
    # What the closing server saved, kept aside for a run that loads it (-LoadSave): the campaign and Coop's session.
    $closed = @(Get-ChildItem -LiteralPath $saveDir -File -Filter 'SnsAutotest_closed_*')
    $keep = Join-Path $env:TEMP 'sns_autotest_closed'
    if (Test-Path -LiteralPath $keep) { Remove-Item -LiteralPath $keep -Recurse -Force }
    New-Item -ItemType Directory -Path $keep -Force | Out-Null
    foreach ($file in $closed) {
        Copy-Item -LiteralPath $file.FullName -Destination $keep
        "Saved by the closing server: $($file.Name), $([Math]::Round($file.Length / 1KB)) KB."
    }
    $names = @($closed | ForEach-Object { $_.Name })
    if ($names -contains 'SnsAutotest_closed_1.sav' -and $names -contains 'SnsAutotest_closed_1.json') { "CLOSE CHECK: the campaign and its co-op session were saved (copies in $keep)." }
    else { 'CLOSE CHECK FAILED: the closing server left no complete save.' }
}
if ($MakeSave) {
    $made = Join-Path $saveDir "SnsAutotest_$MakeSave.sav"
    if (Test-Path -LiteralPath $made) {
        $madeDir = Join-Path $env:TEMP 'sns_autotest_made'
        New-Item -ItemType Directory -Path $madeDir -Force | Out-Null
        $kept = Join-Path $madeDir "$MakeSave.sav"
        Move-Item -LiteralPath $made -Destination $kept -Force
        "Campaign saved by the run: $kept ($([Math]::Round((Get-Item -LiteralPath $kept).Length / 1KB)) KB)."
    }
    else { 'MAKE SAVE FAILED: the run saved no campaign.' }
}
foreach ($copy in $saveCopies) {
    if (Test-Path -LiteralPath $copy) {
        Remove-Item -LiteralPath $copy -Force
        "Deleted the save copy $copy."
    }
}

$reports = @(Get-ChildItem -LiteralPath $crashReports -Directory -ErrorAction SilentlyContinue)
if ($reports.Count -gt 0) { "Coop's crash reports of this run: $($reports.Count) in $crashReports (the next run deletes them)." }

# The save folder after the run: put back anything changed or deleted, delete the run's own new files, list others.
$savesAfter = Get-SaveFolderState $saveDir
$saveFolderChanged = $false
foreach ($name in $savesBefore.Keys) {
    if ($savesAfter.ContainsKey($name) -and $savesAfter[$name] -eq $savesBefore[$name]) { continue }
    $saveFolderChanged = $true
    $what = if ($savesAfter.ContainsKey($name)) { 'changed' } else { 'deleted' }
    if ($saveBackup -and (Test-Path -LiteralPath (Join-Path $saveBackup $name))) {
        Copy-Item -LiteralPath (Join-Path $saveBackup $name) -Destination (Join-Path $saveDir $name) -Force
        "SAVE FOLDER: $name was $what by the run; put back from the copy taken before it."
    } else {
        "SAVE FOLDER: $name was $what by the run (no copy to put back)."
    }
}
foreach ($name in $savesAfter.Keys) {
    if ($savesBefore.ContainsKey($name)) { continue }
    if ($name -like 'SnsAutotest_*') {
        Remove-Item -LiteralPath (Join-Path $saveDir $name) -Force
        "Save folder: deleted $name, written by the run."
    } else {
        $saveFolderChanged = $true
        "SAVE FOLDER: new file $name after the run (left in place)."
    }
}
if (-not $saveFolderChanged) { "Save folder: unchanged by the run ($($savesBefore.Count) file(s) checked)." }
if ($saveBackup) {
    # The copies go once every file of before is there again as it was.
    $savesNow = Get-SaveFolderState $saveDir
    $notBack = @($savesBefore.Keys | Where-Object { $savesNow[$_] -ne $savesBefore[$_] })
    if ($notBack.Count -gt 0) { "SAVE FOLDER: $($notBack -join ', ') could not be put back; kept the copies in $saveBackup." }
    else { Remove-Item -LiteralPath $saveBackup -Recurse -Force }
}

if ($Join) {
    $playerLog = Join-Path $logDir 'ScarcityAndSteel_client.log'
    if ((Test-Path $playerLog) -and (Get-Item $playerLog).LastWriteTime -ge $started) {
        "--- the player's game: $playerLog (autotest lines, warnings, errors)"
        Select-String -Path $playerLog -Pattern '\[autotest\]|\[perf\]|\[ERROR\]|\[WARN \]|Harmony |Features:' | ForEach-Object { $_.Line }
    }
    else { "The player's game wrote no Scarcity & Steel log in this run." }
}
$role = if ($CoopServer) { 'server' } elseif ($WithCoop) { 'client' } else { 'local' }
$ourLog = Join-Path $logDir "ScarcityAndSteel_$role.log"
$ourLogFresh = (Test-Path $ourLog) -and (Get-Item $ourLog).LastWriteTime -ge $started
if ($ourLogFresh) {
    "--- $ourLog (autotest lines, warnings, errors)"
    Select-String -Path $ourLog -Pattern '\[autotest\]|\[perf\]|\[ERROR\]|\[WARN \]|Harmony |Features:' | ForEach-Object { $_.Line }
} elseif (Test-Path $ourLog) {
    "$ourLog was not written by this run (last written $((Get-Item $ourLog).LastWriteTime)); the module may not have loaded."
} else {
    "No Scarcity & Steel log at $ourLog (the module may not have loaded)."
}

$rgl = Get-ChildItem $logDir -Filter 'rgl_log_*.txt' -ErrorAction SilentlyContinue |
    Where-Object { $_.LastWriteTime -ge $started -and $_.Name -notmatch 'errors' } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($rgl) {
    "--- $($rgl.FullName) (lines mentioning the mod or exceptions)"
    Select-String -Path $rgl.FullName -Pattern 'ScarcityAndSteel|Exception' | Select-Object -First 60 | ForEach-Object { $_.Line }
}

if (($Battles + $Sieges) -gt 0 -and $ourLogFresh) {
    "--- battle smoke test ($Battles field battle(s), $Sieges siege assault(s) requested): battle lines and the verdict"
    Select-String -Path $ourLog -Pattern '\[autotest\] (battle|battles |RESULT)' | ForEach-Object { $_.Line }
}
if ($warSailsDropped) { exit 1 }
