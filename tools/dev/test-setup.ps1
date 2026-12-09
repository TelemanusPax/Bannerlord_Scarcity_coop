# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/test-setup.ps1 -CoopZip '<BannerlordCoop-v0.1.8.zip>'
#
# Tests artifacts\setup\ScarcityAndSteel-Setup.exe against a fake Steam folder and game that it builds under -Root
# (default %TEMP%\sns-setup-test, rebuilt on every run): installing, replacing and backing up modules, a Workshop
# duplicate, a file in use, links in and in place of module folders, leftovers in the work folder, blocked files,
# the game version, a non-Steam copy, a second setup at once, and the administrator step (run here without
# elevation). The fake game gets Version.xml and the official modules' SubModule.xml from -Game; nothing is written
# there. -CoopZip is the release zip, which setup checks against its pinned SHA-256, so the run downloads nothing.
# Prints PASS or FAIL per check; exit code 1 if any failed.
# No [Parameter(Mandatory)] here: Windows PowerShell 5.1 leaves $PSScriptRoot empty in the defaults of such a script.
param(
    [string]$CoopZip = '',
    [string]$Root = (Join-Path $env:TEMP 'sns-setup-test'),
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$Exe = (Join-Path $PSScriptRoot '..\..\artifacts\setup\ScarcityAndSteel-Setup.exe')
)
$ErrorActionPreference = 'Stop'
if (-not $CoopZip -or -not (Test-Path -LiteralPath $CoopZip)) { throw 'Give -CoopZip <BannerlordCoop-v0.1.8.zip>.' }
if (-not (Test-Path -LiteralPath $Exe)) { throw "No setup at $Exe. Build first: dotnet build ScarcityAndSteel.sln -c Release" }
$exePath = (Resolve-Path -LiteralPath $Exe).Path
$zip = (Resolve-Path -LiteralPath $CoopZip).Path
$failures = 0

# --- The fake Steam folder and game -----------------------------------------------------------------------------
$rootMarker = Join-Path $Root '.sns-setup-test'
if (Test-Path -LiteralPath $Root) {
    if (-not (Test-Path -LiteralPath $rootMarker)) { throw "$Root exists and wasn't made by this script; pick another -Root." }
    # rmdir removes links inside without following them.
    cmd /c rmdir /s /q "`"$Root`""
    if (Test-Path -LiteralPath $Root) { throw "Couldn't remove $Root." }
}
$steam = Join-Path $Root 'steam'
$lib2 = Join-Path $Root 'lib2'
$fake = Join-Path $lib2 'steamapps\common\Mount & Blade II Bannerlord'
$data = Join-Path $Root 'data'
New-Item -ItemType Directory -Force (Join-Path $steam 'steamapps'), (Join-Path $fake 'bin\Win64_Shipping_Client') | Out-Null
'Made by tools/dev/test-setup.ps1; deleted on its next run.' | Set-Content -LiteralPath $rootMarker

@"
"libraryfolders"
{
	"0"
	{
		"path"		"$($steam.Replace('\', '\\'))"
	}
	"1"
	{
		"path"		"$($lib2.Replace('\', '\\'))"
		"apps"
		{
			"261550"		"1"
		}
	}
}
"@ | Set-Content -LiteralPath (Join-Path $steam 'steamapps\libraryfolders.vdf') -Encoding UTF8
@"
"AppState"
{
	"appid"		"261550"
	"installdir"		"Mount & Blade II Bannerlord"
	"buildid"		"1"
	"UserConfig"
	{
		"BetaKey"		"public"
	}
}
"@ | Set-Content -LiteralPath (Join-Path $lib2 'steamapps\appmanifest_261550.acf') -Encoding UTF8

$bin = Join-Path $fake 'bin\Win64_Shipping_Client'
New-Item -ItemType File (Join-Path $bin 'Bannerlord.exe'), (Join-Path $bin 'steam_api64.dll') | Out-Null
Copy-Item -LiteralPath (Join-Path $Game 'bin\Win64_Shipping_Client\Version.xml') -Destination (Join-Path $bin 'Version.xml')
foreach ($m in 'Native', 'SandBoxCore', 'SandBox', 'StoryMode', 'CustomBattle') {
    New-Item -ItemType Directory -Force (Join-Path $fake "Modules\$m") | Out-Null
    Copy-Item -LiteralPath (Join-Path $Game "Modules\$m\SubModule.xml") -Destination (Join-Path $fake "Modules\$m\SubModule.xml")
}
# An old Coop (a different SubModule.xml and a stray DLL) and a Workshop copy of Coop in Steam's own library.
$coopXml = '<Module><Name value="Bannerlord Co-op"/><Id value="Coop"/><Version value="v0.1.7"/></Module>'
New-Item -ItemType Directory -Force (Join-Path $fake 'Modules\Coop\bin\Win64_Shipping_Client') | Out-Null
$coopXml | Set-Content -LiteralPath (Join-Path $fake 'Modules\Coop\SubModule.xml')
'old' | Set-Content -LiteralPath (Join-Path $fake 'Modules\Coop\bin\Win64_Shipping_Client\Coop.dll')
$ws = Join-Path $steam 'steamapps\workshop\content\261550\3770450698'
New-Item -ItemType Directory -Force $ws | Out-Null
$coopXml | Set-Content -LiteralPath (Join-Path $ws 'SubModule.xml')

# --- Helpers ----------------------------------------------------------------------------------------------------
function Invoke-Setup([string[]]$extra) {
    $out = & $exePath @extra --steam-root $steam --data-dir $data 2>&1 | Out-String
    return @{ Code = $LASTEXITCODE; Out = $out }
}
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { "PASS  $name" } else { $script:failures++; "FAIL  $name`n$detail" }
}
function Get-FileCount([string]$folder) { @(Get-ChildItem -LiteralPath $folder -Recurse -File -Force).Count }
function Edit-CoopFile { Add-Content -LiteralPath (Join-Path $fake 'Modules\Coop\GUI\Prefabs\CoopChatUIMovie.xml') -Value ' ' }
function Get-CoopBackupCount { @(Get-ChildItem (Join-Path $data 'backup') -Directory -Recurse | Where-Object Name -like 'Coop*').Count }
$work = Join-Path $fake 'Modules\.sns-setup-temp'
$zone = "[ZoneTransfer]`r`nZoneId=3"

# --- Checks -----------------------------------------------------------------------------------------------------
$r = Invoke-Setup @('--check')
Check 'a Workshop duplicate is a TODO' (($r.Code -eq 1) -and ($r.Out -match 'TODO') -and ($r.Out -match '3770450698')) $r.Out
$r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
Check 'fixes wait for the TODO (nothing installed)' (($r.Code -eq 1) -and -not (Test-Path (Join-Path $fake 'Modules\ScarcityAndSteel'))) $r.Out

Remove-Item -LiteralPath (Join-Path $steam 'steamapps\workshop') -Recurse -Force
$r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
Check 'an old Coop and a missing mod are installed' (($r.Code -eq 0) -and ($r.Out -match 'Everything is ready')) $r.Out
Check 'Coop has its 88 files' ((Get-FileCount (Join-Path $fake 'Modules\Coop')) -eq 88)
Check 'no work folder left' (-not (Test-Path $work))
Check 'the old Coop is backed up' (@(Get-ChildItem (Join-Path $data 'backup') -Recurse -Filter Coop.dll).Count -ge 1)

$before = Get-CoopBackupCount
Edit-CoopFile
$r = Invoke-Setup @('--check')
Check 'a changed Coop file is a FIX' (($r.Code -eq 1) -and ($r.Out -match '1 changed')) $r.Out
$r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
Check 'a changed Coop file is fixed' ($r.Code -eq 0) $r.Out
Check 'each replace keeps its own backup' ((Get-CoopBackupCount) -eq $before + 1)

Edit-CoopFile
$hashesBefore = (Get-ChildItem -LiteralPath (Join-Path $fake 'Modules\Coop') -Recurse -File | Get-FileHash).Hash -join ','
$held = [IO.File]::Open((Join-Path $fake 'Modules\Coop\bin\Win64_Shipping_Client\Coop.dll'), 'Open', 'Read', 'Read')
try { $r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip) } finally { $held.Dispose() }
$hashesAfter = (Get-ChildItem -LiteralPath (Join-Path $fake 'Modules\Coop') -Recurse -File | Get-FileHash).Hash -join ','
Check 'a file in use: setup fails and says so' (($r.Code -eq 1) -and ($r.Out -match 'in use')) $r.Out
Check 'a file in use: the Coop folder is unchanged' ($hashesBefore -eq $hashesAfter)
Check 'a file in use: no work folder left' (-not (Test-Path $work))
$r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
Check 'a file in use: fixed once it is closed' ($r.Code -eq 0) $r.Out

$elsewhere = Join-Path $Root 'elsewhere'
New-Item -ItemType Directory -Force $elsewhere | Out-Null
'keep me' | Set-Content (Join-Path $elsewhere 'sentinel.txt')
$modFolder = Join-Path $fake 'Modules\ScarcityAndSteel'
Remove-Item -LiteralPath $modFolder -Recurse -Force
New-Item -ItemType Junction -Path $modFolder -Target $elsewhere | Out-Null
$r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
Check 'a link in place of the mod: setup stops' ($r.Code -eq 1) $r.Out
Check 'a link in place of the mod: its target is untouched' ((Test-Path (Join-Path $elsewhere 'sentinel.txt')) -and ((Get-FileCount $elsewhere) -eq 1))
Check 'a link in place of the mod: still a link' (((Get-Item -LiteralPath $modFolder -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0)
(Get-Item -LiteralPath $modFolder -Force).Delete()
$r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
Check 'the mod installs once the link is gone' ($r.Code -eq 0) $r.Out

$version = Join-Path $bin 'Version.xml'
$versionText = Get-Content -LiteralPath $version -Raw
$versionText.Replace('v1.5.7', 'v1.5.6') | Set-Content -LiteralPath $version -NoNewline
$r = Invoke-Setup @('--check')
Check 'another game version is a STOP' (($r.Code -eq 1) -and ($r.Out -match 'STOP')) $r.Out
$r = Invoke-Setup @('--check', '--ignore-game-version')
Check '--ignore-game-version goes on' ($r.Code -eq 0) $r.Out
$versionText | Set-Content -LiteralPath $version -NoNewline

$api = Join-Path $bin 'steam_api64.dll'
Remove-Item -LiteralPath $api
$r = Invoke-Setup @('--check')
Check 'a non-Steam copy is a STOP' (($r.Code -eq 1) -and ($r.Out -match "isn't the Steam version")) $r.Out
New-Item -ItemType File $api | Out-Null

New-Item -ItemType Directory -Force (Join-Path $work 'Coop-old') | Out-Null
$coopXml | Set-Content (Join-Path $work 'Coop-old\SubModule.xml')
Edit-CoopFile
$r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
Check 'leftovers in the work folder: the fix works' ($r.Code -eq 0) $r.Out
Check 'leftovers in the work folder: removed' (-not (Test-Path $work))

$outside = Join-Path $Root 'outside'
New-Item -ItemType Directory -Force $outside | Out-Null
'outside' | Set-Content (Join-Path $outside 'other.dll')
Set-Content -LiteralPath (Join-Path $outside 'other.dll') -Stream Zone.Identifier -Value $zone
New-Item -ItemType Junction -Path (Join-Path $modFolder 'linked') -Target $outside | Out-Null
Set-Content -LiteralPath (Join-Path $modFolder 'SubModule.xml') -Stream Zone.Identifier -Value $zone
$r = Invoke-Setup @('--check')
Check 'a link inside the mod: only the mod''s own file counts as blocked' (($r.Code -eq 1) -and ($r.Out -match '1 mod file') -and ($r.Out -match 'all 18 files match')) $r.Out
$r = Invoke-Setup @('--yes', '--no-launch')
Check 'a link inside the mod: unblocking works' (($r.Code -eq 0) -and ($r.Out -match 'Unblocked 1 file')) $r.Out
Check 'a link inside the mod: the file behind it is still blocked' (@(Get-Item -LiteralPath (Join-Path $outside 'other.dll') -Stream * | Where-Object Stream -eq 'Zone.Identifier').Count -eq 1)
(Get-Item -LiteralPath (Join-Path $modFolder 'linked') -Force).Delete()
New-Item -ItemType Junction -Path (Join-Path $modFolder 'loop') -Target $modFolder | Out-Null
$r = Invoke-Setup @('--check')
Check 'a link loop inside the mod: the check still works' ($r.Code -eq 0) $r.Out
(Get-Item -LiteralPath (Join-Path $modFolder 'loop') -Force).Delete()

$mutex = New-Object System.Threading.Mutex($false, 'Local\ScarcityAndSteelSetup')
[void]$mutex.WaitOne(0)
try { $r = Invoke-Setup @('--check') } finally { $mutex.ReleaseMutex(); $mutex.Dispose() }
Check 'a second setup stops' (($r.Code -eq 1) -and ($r.Out -match 'already running')) $r.Out

$out = & $exePath --elevated-child --yes --no-launch --game (Join-Path $Root 'no-game') --data-dir $data --steam-root $steam 2>&1 | Out-String
Check 'administrator step: no game means exit 1' (($LASTEXITCODE -eq 1) -and ($out -match 'changed nothing')) $out
$backupsBefore = @(Get-ChildItem (Join-Path $data 'backup') -Directory).Count
Edit-CoopFile
$out = & $exePath --elevated-child --yes --no-launch --game $fake --data-dir $data --steam-root $steam --coop-zip $zip 2>&1 | Out-String
Check 'administrator step: installs' ($LASTEXITCODE -eq 0) $out
Check 'administrator step: makes no backup (its setup does, as the player)' (@(Get-ChildItem (Join-Path $data 'backup') -Directory).Count -eq $backupsBefore)

$r = Invoke-Setup @('--check')
Check 'the final check is all OK' ($r.Code -eq 0) $r.Out
"failures: $failures"
if ($failures -gt 0) { exit 1 }
