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
  With -UiShots it first opens the mod's windows on the campaign map and saves a screenshot of each next to the
  log (sns_ui_*.png; /sns_autotest_ui).
  With -WithCoop, Coop is loaded but no Coop session runs, as in each player's game before hosting or joining; the
  mod's log is then ScarcityAndSteel_client.log. Coop v0.1.8 applies its game patches only when a session starts
  (hosting or joining) and keeps them until the game closes, so this run plays like single-player with Coop's
  assemblies and start-up patches loaded.
  Requires Steam to be running. Refuses to start if Bannerlord is already running.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 30
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 1 -Battles 2   # battle smoke test
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 30 -CoopServer   # Coop server process
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 3 -Battles 1 -WithCoop   # Coop loaded, no session
#>
param(
    [int]$Days = 30,
    [int]$Battles = 0,
    [switch]$UiShots,
    [switch]$CoopServer,
    [switch]$WithCoop,
    [int]$TimeoutMinutes = 75,
    [string]$GameFolder = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord'
)
$ErrorActionPreference = 'Stop'
$bin = Join-Path $GameFolder 'bin\Win64_Shipping_Client'
$exe = Join-Path $bin 'Bannerlord.exe'
$logDir = Join-Path $env:ProgramData 'Mount and Blade II Bannerlord\logs'

if ($CoopServer -and $WithCoop) { throw 'Use -CoopServer or -WithCoop, not both.' }
if (Get-Process -Name 'Bannerlord*' -ErrorAction SilentlyContinue) { throw 'Bannerlord is already running; close it first.' }
if (-not (Get-Process -Name 'steam' -ErrorAction SilentlyContinue)) { throw 'Steam is not running; start Steam and sign in first.' }

& (Join-Path $PSScriptRoot 'deploy.ps1') -GameFolder $GameFolder

$modules = @('Native', 'SandBoxCore', 'Sandbox', 'StoryMode', 'CustomBattle')
if ($CoopServer -or $WithCoop) { $modules += 'Coop' }
$modules += 'ScarcityAndSteel'
$gameArgs = @('/singleplayer')
if ($CoopServer) { $gameArgs += '/server' }
$gameArgs += @('/sns_autotest', "/sns_autotest_days:$Days")
if ($Battles -gt 0) { $gameArgs += "/sns_autotest_battles:$Battles" }
if ($UiShots) { $gameArgs += '/sns_autotest_ui' }
$gameArgs += ('_MODULES_*' + ($modules -join '*') + '*_MODULES_')

# The harness allows itself 12 more real minutes per battle; wait a little longer than that.
$waitMinutes = $TimeoutMinutes + 13 * [Math]::Max(0, $Battles)

$started = Get-Date
"Launching: Bannerlord.exe $($gameArgs -join ' ')"
$p = Start-Process -FilePath $exe -ArgumentList $gameArgs -WorkingDirectory $bin -PassThru
if (-not $p.WaitForExit($waitMinutes * 60 * 1000)) {
    "TIMEOUT after $waitMinutes minutes; stopping the game."
    Stop-Process -Id $p.Id -Force
}
"Game exited after $([int]((Get-Date) - $started).TotalMinutes) minutes with code $($p.ExitCode)."

$role = if ($CoopServer) { 'server' } elseif ($WithCoop) { 'client' } else { 'local' }
$ourLog = Join-Path $logDir "ScarcityAndSteel_$role.log"
if (Test-Path $ourLog) {
    "--- $ourLog (autotest lines, warnings, errors)"
    Select-String -Path $ourLog -Pattern '\[autotest\]|\[ERROR\]|\[WARN \]|Harmony |Features:' | ForEach-Object { $_.Line }
} else {
    "No Scarcity & Steel log at $ourLog (the module may not have loaded)."
}

$rgl = Get-ChildItem $logDir -Filter 'rgl_log_*.txt' -ErrorAction SilentlyContinue |
    Where-Object { $_.LastWriteTime -ge $started -and $_.Name -notmatch 'errors' } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($rgl) {
    "--- $($rgl.FullName) (lines mentioning the mod or exceptions)"
    Select-String -Path $rgl.FullName -Pattern 'ScarcityAndSteel|Exception' | Select-Object -First 60 | ForEach-Object { $_.Line }
}

if ($Battles -gt 0 -and (Test-Path $ourLog)) {
    "--- battle smoke test ($Battles requested): battle lines and the verdict"
    Select-String -Path $ourLog -Pattern '\[autotest\] (battle|battles |RESULT)' | ForEach-Object { $_.Line }
}
