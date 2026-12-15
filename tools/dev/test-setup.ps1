# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/test-setup.ps1 -CoopZip '<BannerlordCoop-v0.1.9.zip>'
#
# Tests artifacts\setup\ScarcityAndSteel-Setup.exe against a fake Steam folder and game that it builds under -Root
# (default %TEMP%\sns-setup-test): installing and replacing modules, a Workshop duplicate, a file in use, links in and in
# place of module folders, leftovers in the work folder, blocked files, the game version, a non-Steam copy, a second setup
# at once, a game folder Windows protects, a PC without the C++ runtime, moving a campaign to another PC (with made-up
# saves in made-up Documents folders), and cleaning up what earlier setups, Coop and older copies of the setup left. The
# fake game gets Version.xml and the official modules' SubModule.xml from -Game; nothing is written there. -CoopZip is the
# release zip, which setup checks against its pinned SHA-256, so the run downloads nothing. Bannerlord must be closed and
# Steam running and signed in, as setup looks at the real ones. With -OldCoop <folder> the Coop to replace is a copy of
# that folder (a Modules\Coop of an earlier version, as on players' PCs) instead of a stub. The script takes out of the
# Recycle Bin what setup moved there, and at the end it deletes -Root, unless a check failed or -Keep is given.
# Prints PASS or FAIL per check; exit code 1 if any failed.
# No [Parameter(Mandatory)] here: Windows PowerShell 5.1 leaves $PSScriptRoot empty in the defaults of such a script.
param(
    [string]$CoopZip = '',
    [string]$OldCoop = '',
    [string]$Root = (Join-Path $env:TEMP 'sns-setup-test'),
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord',
    [switch]$Keep,
    [string]$Exe = (Join-Path $PSScriptRoot '..\..\artifacts\setup\ScarcityAndSteel-Setup.exe')
)
$ErrorActionPreference = 'Stop'
if (-not $CoopZip -or -not (Test-Path -LiteralPath $CoopZip)) { throw 'Give -CoopZip <BannerlordCoop-v0.1.9.zip>.' }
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
$documents = Join-Path $Root 'documents'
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
if ($OldCoop) {
    Remove-Item -LiteralPath (Join-Path $fake 'Modules\Coop') -Recurse -Force
    Copy-Item -LiteralPath $OldCoop -Destination (Join-Path $fake 'Modules\Coop') -Recurse
}
$ws = Join-Path $steam 'steamapps\workshop\content\261550\3770450698'
New-Item -ItemType Directory -Force $ws | Out-Null
$coopXml | Set-Content -LiteralPath (Join-Path $ws 'SubModule.xml')

# --- Helpers ----------------------------------------------------------------------------------------------------
function Invoke-Setup([string[]]$extra) {
    if ($extra -notcontains '--documents') { $extra += @('--documents', $documents) }
    $out = & $exePath @extra --steam-root $steam --data-dir $data 2>&1 | Out-String
    # Long lines are wrapped to the window; Flat has every text in one piece.
    return @{ Code = $LASTEXITCODE; Out = $out; Flat = $out -replace '\s+', ' ' }
}
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { "PASS  $name" } else { $script:failures++; "FAIL  $name`n$detail" }
}
function Get-FileCount([string]$folder) { @(Get-ChildItem -LiteralPath $folder -Recurse -File -Force).Count }
function Edit-CoopFile { Add-Content -LiteralPath (Join-Path $fake 'Modules\Coop\GUI\Prefabs\CoopChatUIMovie.xml') -Value ' ' }
function Get-Hashes([string]$folder) { (Get-ChildItem -LiteralPath $folder -Recurse -File | Sort-Object FullName | Get-FileHash).Hash -join ',' }
function Get-Backups { @(Get-ChildItem (Join-Path $data 'backup') -Directory -ErrorAction SilentlyContinue | Where-Object Name -match '^\d{8}-\d{6}$') }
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
Check 'Coop has its 91 files' ((Get-FileCount (Join-Path $fake 'Modules\Coop')) -eq 91)
Check 'no work folder left' (-not (Test-Path $work))
Check 'the copy of the old Coop is gone once the new one is checked' (($r.Flat -match 'Copied the old one to') -and ($r.Flat -match 'Deleted: 1 copy of a replaced version\.') -and -not (Test-Path (Join-Path $data 'backup'))) $r.Out

Edit-CoopFile
$r = Invoke-Setup @('--check')
Check 'a changed Coop file is a FIX' (($r.Code -eq 1) -and ($r.Out -match '1 changed')) $r.Out
$r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
Check 'a changed Coop file is fixed' ($r.Code -eq 0) $r.Out
Check 'a changed Coop file: no copy is left' (-not (Test-Path (Join-Path $data 'backup')))

Edit-CoopFile
$coopFolder = Join-Path $fake 'Modules\Coop'
$hashesBefore = Get-Hashes $coopFolder
$held = [IO.File]::Open((Join-Path $coopFolder 'bin\Win64_Shipping_Client\Coop.dll'), 'Open', 'Read', 'Read')
try {
    $r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
    $copies = Get-Backups
    $copyIsWhole = ($copies.Count -eq 1) -and ((Get-Hashes (Join-Path $copies[0].FullName 'Coop')) -eq $hashesBefore)
    $again = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
} finally { $held.Dispose() }
Check 'a file in use: setup fails and says so' (($r.Code -eq 1) -and ($r.Out -match 'in use')) $r.Out
Check 'a file in use: the Coop folder is unchanged' ($hashesBefore -eq (Get-Hashes $coopFolder))
Check 'a file in use: no work folder left' (-not (Test-Path $work))
Check 'a file in use: the copy of the old Coop was whole' $copyIsWhole
$copies = Get-Backups
Check 'failing twice leaves one set of copies' (($again.Code -eq 1) -and ($copies.Count -eq 1) -and (@(Get-ChildItem -LiteralPath $copies[0].FullName).Count -eq 1)) $again.Out
$r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
Check 'a file in use: fixed once it is closed, and no copy is left' (($r.Code -eq 0) -and -not (Test-Path (Join-Path $data 'backup'))) $r.Out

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
Check 'an older game is a STOP: let Steam update it' (($r.Code -eq 1) -and ($r.Out -match 'STOP') -and ($r.Out -match 'Let Steam update')) $r.Out
$r = Invoke-Setup @('--check', '--ignore-game-version')
Check '--ignore-game-version goes on' ($r.Code -eq 0) $r.Out
$versionText.Replace('v1.5.7', 'v1.5.10') | Set-Content -LiteralPath $version -NoNewline
$r = Invoke-Setup @('--check')
Check 'a newer game is a STOP: choose the version or get a newer setup' (($r.Code -eq 1) -and ($r.Out -match 'Your game is newer')) $r.Out
$versionText | Set-Content -LiteralPath $version -NoNewline

$api = Join-Path $bin 'steam_api64.dll'
Remove-Item -LiteralPath $api
$r = Invoke-Setup @('--check')
Check 'a non-Steam copy is a STOP' (($r.Code -eq 1) -and ($r.Out -match "isn't the Steam version")) $r.Out
New-Item -ItemType File $api | Out-Null

$noRuntime = Join-Path $Root 'system without runtime'
New-Item -ItemType Directory -Force $noRuntime | Out-Null
$r = Invoke-Setup @('--check', '--system-dir', $noRuntime)
Check 'no C++ runtime is a TODO: start the game from Steam once' (($r.Code -eq 1) -and ($r.Out -match 'TODO') -and ($r.Out -match 'vcruntime140_1.dll') -and ($r.Out -match 'first time you press Play')) $r.Out

$me = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
foreach ($folder in $bin, (Join-Path $fake 'Modules')) {
    & icacls $folder /deny "*${me}:(WD,AD)" | Out-Null
    try { $r = Invoke-Setup @('--yes', '--no-launch') } finally { & icacls $folder /remove:d "*$me" | Out-Null }
    Check "$(Split-Path $folder -Leaf) can't be written to: a STOP that says how to repair it" (($r.Code -eq 1) -and ($r.Out -match 'Repair Folder')) $r.Out
}

$modules = Join-Path $fake 'Modules'
Rename-Item -LiteralPath $modules 'Modules-real'
New-Item -ItemType Junction -Path $modules -Target (Join-Path $fake 'Modules-real') | Out-Null
try { $r = Invoke-Setup @('--check') } finally { (Get-Item -LiteralPath $modules -Force).Delete(); Rename-Item -LiteralPath (Join-Path $fake 'Modules-real') 'Modules' }
Check 'a linked Modules folder is a STOP' (($r.Code -eq 1) -and ($r.Out -match 'Modules folder is a link')) $r.Out

New-Item -ItemType Directory -Force (Join-Path $work 'Coop-old') | Out-Null
$coopXml | Set-Content (Join-Path $work 'Coop-old\SubModule.xml')
Edit-CoopFile
$r = Invoke-Setup @('--yes', '--no-launch', '--coop-zip', $zip)
Check 'leftovers in the work folder: the fix works' ($r.Code -eq 0) $r.Out
Check 'leftovers in the work folder: removed' (-not (Test-Path $work))

$modFiles = (Get-FileCount $modFolder) - 1  # without setup's own marker, .sns-setup
$outside = Join-Path $Root 'outside'
New-Item -ItemType Directory -Force $outside | Out-Null
'outside' | Set-Content (Join-Path $outside 'other.dll')
Set-Content -LiteralPath (Join-Path $outside 'other.dll') -Stream Zone.Identifier -Value $zone
New-Item -ItemType Junction -Path (Join-Path $modFolder 'linked') -Target $outside | Out-Null
Set-Content -LiteralPath (Join-Path $modFolder 'SubModule.xml') -Stream Zone.Identifier -Value $zone
$r = Invoke-Setup @('--check')
Check 'a link inside the mod: only the mod''s own file counts as blocked' (($r.Code -eq 1) -and ($r.Out -match '1 mod file') -and ($r.Out -match "all $modFiles files match")) $r.Out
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

# It answers on the error stream, which stops a script that stops at errors.
$out = & { $ErrorActionPreference = 'Continue'; & $exePath --elevated-child --yes 2>&1 } | Out-String
Check 'the administrator step is gone' (($LASTEXITCODE -eq 2) -and ($out -match 'Unknown option')) $out

function New-File([string]$path, [string]$text, [datetime]$written = (Get-Date)) {
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    [IO.File]::WriteAllText($path, $text)
    [IO.File]::SetLastWriteTime($path, $written)
}
function Get-Tree([string]$folder) {
    if (-not (Test-Path -LiteralPath $folder)) { return '' }
    (Get-ChildItem -LiteralPath $folder -Recurse -File | Sort-Object FullName | ForEach-Object { $_.FullName.Substring($folder.Length) + '=' + (Get-FileHash -LiteralPath $_.FullName).Hash }) -join "`n"
}

# --- Cleaning up: everything earlier setups and Coop left, beside things that must stay ------------------------------
$shell = New-Object -ComObject Shell.Application
# What this run put into the Recycle Bin, by the folder it was deleted from; the bin's own names are $R... and $I...
function Get-Recycled { @($shell.NameSpace(0xA).Items() | Where-Object { "$($_.ExtendedProperty('System.Recycle.DeletedFrom'))".StartsWith($Root, [StringComparison]::OrdinalIgnoreCase) }) }
function Clear-Recycled {
    foreach ($item in Get-Recycled) {
        $inBin = $item.Path
        $index = Join-Path (Split-Path $inBin) ('$I' + (Split-Path $inBin -Leaf).Substring(2))
        foreach ($part in $inBin, $index) { if ($part -match '\\\$Recycle\.Bin\\' -and (Test-Path -LiteralPath $part)) { Remove-Item -LiteralPath $part -Recurse -Force } }
    }
}
Clear-Recycled

$reports = Join-Path $documents 'Coop Crash Reports'
$fresh = (Get-Date).AddDays(-13).ToString('yyyy-MM-dd_HH-mm-ss') + '_client_200_0badcafe'
$stale = (Get-Date).AddDays(-15).ToString('yyyy-MM-dd_HH-mm-ss') + '_server_100_deadbeef'
$bootLog = Join-Path $bin 'BootPatches.log'
$goes = @(
    (Join-Path $data 'backup\20250101-000000\Coop\bin\old.dll'),
    (Join-Path $data 'backup\20250101-000000\ScarcityAndSteel\SubModule.xml'),
    (Join-Path $data 'downloads\BannerlordCoop-v0.1.8.zip'),
    (Join-Path $data 'downloads\BannerlordCoop-v0.1.9.zip'),
    (Join-Path $data 'downloads\BannerlordCoop-v0.1.9.zip.part'),
    (Join-Path $data 'staging\Coop-1a2b3c4d\Coop.dll'),
    (Join-Path $data 'setup-admin.log'),
    (Join-Path $fake 'Modules\.sns-setup-old\Coop\SubModule.xml'),
    (Join-Path $work 'Coop-old\SubModule.xml'),
    (Join-Path $reports "$stale\shareable.zip"))
$stays = @(
    (Join-Path $data 'backup\my own folder\notes.txt'),
    (Join-Path $data 'downloads\notes.txt'),
    (Join-Path $data 'campaign-backup\20250101-000000\Game Saves\mine.sav'),
    (Join-Path $data 'campaign-packages.txt'),
    (Join-Path $fake 'Modules\RTSCamera\SubModule.xml'),
    (Join-Path $reports "$fresh\shareable.zip"),
    (Join-Path $reports 'the one to send\shareable.zip'),
    (Join-Path $documents 'Game Saves\2025-01-01_00-00-00_server_100_deadbeef\mine.sav'),
    (Join-Path $documents 'Game Saves\mine.sav'),
    (Join-Path $documents 'Configs\ScarcityAndSteel\settings.ini'))
foreach ($file in $goes + $stays) { New-File $file ('x' * 200000) }
(Get-Item -LiteralPath $goes[0]).IsReadOnly = $true
New-File $bootLog ('y' * 1500000)
# Links named like leftovers: only the link may go.
$linkedBackup = Join-Path $data 'backup\20250102-000000'
$linkedReport = Join-Path $reports '2025-01-01_00-00-00_server_300_feedf00d'
foreach ($link in $linkedBackup, $linkedReport) { New-Item -ItemType Junction -Path $link -Target $elsewhere | Out-Null }

function Get-State { (Get-Tree $data) + (Get-Tree $documents) + (Get-Tree (Join-Path $fake 'Modules')) + (Get-Tree $bin) }
function Get-Gone { @(($goes + $bootLog + $linkedBackup + $linkedReport) | Where-Object { -not (Test-Path -LiteralPath $_) }).Count }
$log = Join-Path $data 'setup.log'
Remove-Item -LiteralPath $log
$stateBefore = Get-State
$r = Invoke-Setup @('--check')
Remove-Item -LiteralPath $log
Check '--check cleans nothing up' (($r.Code -eq 0) -and ((Get-State) -eq $stateBefore) -and ($r.Out -notmatch 'Cleaned up')) $r.Out
$r = Invoke-Setup @('--yes', '--no-launch')
Check 'a run with nothing to fix cleans up' (($r.Code -eq 0) -and ($r.Out -match 'Cleaned up old files \(3 MB\)') -and ($r.Out -match 'Everything is ready')) $r.Out
Check 'it says what it deleted' ($r.Flat -match [regex]::Escape("Deleted: 2 copies of replaced versions, 3 Coop downloads, 4 leftovers of earlier setups, Coop's log BootPatches.log.")) $r.Out
Check 'it says what is in the Recycle Bin' ($r.Flat -match [regex]::Escape('Moved to the Recycle Bin: 2 Coop crash reports older than 14 days.')) $r.Out
Check 'every leftover is gone' ((Get-Gone) -eq $goes.Count + 3) (($goes + $bootLog + $linkedBackup + $linkedReport | Where-Object { Test-Path -LiteralPath $_ }) -join "`n")
Check 'everything else stays' (@($stays | Where-Object { -not (Test-Path -LiteralPath $_) }).Count -eq 0) (($stays | Where-Object { -not (Test-Path -LiteralPath $_) }) -join "`n")
Check 'what links led to is untouched' ((Test-Path (Join-Path $elsewhere 'sentinel.txt')) -and ((Get-FileCount $elsewhere) -eq 1))
$recycled = Get-Recycled
Check 'the old crash report can be restored' (@($recycled | Where-Object Name -eq $stale).Count -eq 1) (($recycled | ForEach-Object Name) -join "`n")
$r = Invoke-Setup @('--yes', '--no-launch')
Check 'the next run has nothing to clean up' (($r.Code -eq 0) -and ($r.Out -notmatch 'Cleaned up')) $r.Out

New-File $bootLog ('y' * 500000)
New-File $goes[2] 'zip'
$held = [IO.File]::Open($goes[2], 'Open', 'Read', 'None')
try { $r = Invoke-Setup @('--yes', '--no-launch') } finally { $held.Dispose() }
Check 'a leftover in use doesn''t stop setup' (($r.Code -eq 0) -and ($r.Out -match 'Everything is ready') -and (Test-Path -LiteralPath $goes[2])) $r.Out
$r = Invoke-Setup @('--yes', '--no-launch')
Check 'it goes once it is closed' (($r.Code -eq 0) -and -not (Test-Path -LiteralPath $goes[2])) $r.Out
Check 'a short log of Coop''s stays' (Test-Path -LiteralPath $bootLog)

# As after a download, or when the player put the zip there by hand.
$putThere = Join-Path $data "downloads\$(Split-Path $zip -Leaf)"
Copy-Item -LiteralPath $zip -Destination $putThere
Edit-CoopFile
$r = Invoke-Setup @('--yes', '--no-launch')
Check 'a zip in the download folder is used, then deleted' (($r.Code -eq 0) -and ($r.Flat -match 'Using the copy downloaded earlier') -and ($r.Flat -match '1 Coop download\b') -and -not (Test-Path -LiteralPath $putThere)) $r.Out

# Older setups: stand-ins that say the same about themselves as a setup does. The setup runs from this folder.
function New-Program([string]$path, [string]$product, [string]$version) {
    $build = Join-Path $Root ([Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory $build | Out-Null
    $code = "using System.Reflection; [assembly: AssemblyProduct(`"$product`")] [assembly: AssemblyFileVersion(`"$version`")] static class P { static void Main() { } }"
    Add-Type -TypeDefinition $code -OutputAssembly (Join-Path $build 'ScarcityAndSteel-Setup.exe') -OutputType ConsoleApplication
    Move-Item -LiteralPath (Join-Path $build 'ScarcityAndSteel-Setup.exe') -Destination $path
    Remove-Item -LiteralPath $build -Recurse
}
$product = (Get-Item -LiteralPath $exePath).VersionInfo.ProductName
$downloads = Join-Path $Root 'Downloads'
New-Item -ItemType Directory -Force (Join-Path $downloads 'older') | Out-Null
$builtExe = $exePath
$exePath = Join-Path $downloads 'ScarcityAndSteel-Setup (2).exe'
Copy-Item -LiteralPath $builtExe -Destination $exePath
Copy-Item -LiteralPath $builtExe -Destination (Join-Path $downloads 'ScarcityAndSteel-Setup - Copy.exe')
New-Program (Join-Path $downloads 'ScarcityAndSteel-Setup.exe') $product '1.7.6.0'
New-Program (Join-Path $downloads 'ScarcityAndSteel-Setup (1).exe') $product '1.8.0.0'
New-Program (Join-Path $downloads 'ScarcityAndSteel-Setup-9.exe') $product '9.0.0.0'
New-Program (Join-Path $downloads 'ScarcityAndSteel-Setup-other.exe') 'Another program' '1.0.0.0'
New-Program (Join-Path $downloads 'something else.exe') $product '1.0.0.0'
New-Program (Join-Path $downloads 'older\ScarcityAndSteel-Setup-1.7.6.exe') $product '1.7.6.0'
'mine' | Set-Content -LiteralPath (Join-Path $downloads 'ScarcityAndSteel-Setup.txt')
$r = Invoke-Setup @('--check')
Check '--check leaves older setups' (($r.Code -eq 0) -and (Test-Path -LiteralPath (Join-Path $downloads 'ScarcityAndSteel-Setup.exe'))) $r.Out
$r = Invoke-Setup @('--yes', '--no-launch')
Check 'older setups beside this one go to the Recycle Bin' (($r.Code -eq 0) -and ($r.Flat -match 'Moved to the Recycle Bin: 2 older setups \((1\.7\.6, 1\.8\.0|1\.8\.0, 1\.7\.6)\)\.')) $r.Out
$left = @(Get-ChildItem -LiteralPath $downloads -Recurse -File | ForEach-Object { $_.FullName.Substring($downloads.Length + 1) } | Sort-Object) -join ', '
$right = @('older\ScarcityAndSteel-Setup-1.7.6.exe', 'ScarcityAndSteel-Setup - Copy.exe', 'ScarcityAndSteel-Setup (2).exe', 'ScarcityAndSteel-Setup.txt',
    'ScarcityAndSteel-Setup-9.exe', 'ScarcityAndSteel-Setup-other.exe', 'something else.exe' | Sort-Object) -join ', '
Check 'every other file there stays' ($left -eq $right) $left
Check 'the older setups can be restored' (@(Get-Recycled | Where-Object { $_.ExtendedProperty('System.Recycle.DeletedFrom') -eq $downloads }).Count -eq 2)
$exePath = $builtExe
Clear-Recycled
Check 'the Recycle Bin holds nothing of this test any more' (@(Get-Recycled).Count -eq 0)

# --- Moving a campaign: "old" and "new" stand for the two PCs' Documents\Mount and Blade II Bannerlord --------------
Remove-Item -LiteralPath (Join-Path $data 'campaign-backup'), (Join-Path $data 'campaign-packages.txt') -Recurse
$old = Join-Path $Root 'old pc documents'
$new = Join-Path $Root 'new pc documents'
$name = "T$([char]0xE6)st campaign (1)"  # a letter outside ASCII, as players' names for saves have
New-File (Join-Path $old "Game Saves\$name.sav") ('save ' * 5000) ([datetime]'2026-12-14 23:58:34')
New-File (Join-Path $old "Game Saves\$name.json") '{"Players":[]}' ([datetime]'2026-12-14 23:58:36')
New-File (Join-Path $old 'Game Saves\single.sav') 'single-player' ([datetime]'2026-12-15 10:00:00')
New-File (Join-Path $old 'Configs\ScarcityAndSteel\settings.ini') 'old pc' ([datetime]'2026-12-01 10:00:00')
New-File (Join-Path $old 'Configs\ScarcityAndSteel\ControlGroups\abc__Player.txt') 'groups' ([datetime]'2026-12-01 10:00:00')
New-File (Join-Path $old 'Configs\engine_config.txt') 'graphics' ([datetime]'2026-12-01 10:00:00')
New-File (Join-Path $old 'CoopData\mod-config.json') '{}' ([datetime]'2026-12-01 10:00:00')

# The package lands beside the setup, so this part runs a copy of the setup in a folder of its own.
$carry = Join-Path $Root 'carry'
New-Item -ItemType Directory -Force $carry | Out-Null
$exePath = Join-Path $carry 'ScarcityAndSteel-Setup.exe'
Copy-Item -LiteralPath $builtExe -Destination $exePath
$package = Join-Path $carry 'ScarcityAndSteel-Campaign.zip'

$r = Invoke-Setup @('--pack', 'single', '--documents', $old)
Check 'a save without Coop''s file isn''t packed' (($r.Code -eq 1) -and -not (Test-Path -LiteralPath $package)) $r.Out
$oldBefore = Get-Tree $old
$r = Invoke-Setup @('--pack', $name, '--documents', $old)
Check 'a campaign is packed beside the setup' (($r.Code -eq 0) -and (Test-Path -LiteralPath $package)) $r.Out
Check 'packing changes nothing in Documents' ((Get-Tree $old) -eq $oldBefore)
$r = Invoke-Setup @('--yes', '--no-launch', '--campaign', $package, '--documents', $new)
Check 'the campaign arrives on a PC without one' (($r.Code -eq 0) -and ($r.Out -match 'is on this PC')) $r.Out
Check 'setup says the package can go, and leaves it' (($r.Flat -match "isn't needed any more") -and (Test-Path -LiteralPath $package)) $r.Out
$expected = ($oldBefore -split "`n" | Where-Object { $_ -notmatch '^\\(Game Saves\\single|Configs\\engine_config)' }) -join "`n"
Check 'it is the save, Coop''s file and the settings, unchanged' ((Get-Tree $new) -eq $expected) (Get-Tree $new)
$r = Invoke-Setup @('--yes', '--no-launch', '--campaign', $package, '--documents', $new)
Check 'a second time there is nothing to do' (($r.Code -eq 0) -and ($r.Out -match 'already on this PC') -and -not (Test-Path (Join-Path $data 'campaign-backup'))) $r.Out

New-File (Join-Path $new "Game Saves\$name.sav") 'played on' ([datetime]'2026-12-20 10:00:00')
$r = Invoke-Setup @('--yes', '--no-launch', '--campaign', $package, '--documents', $new)
$saved = @(Get-ChildItem (Join-Path $data 'campaign-backup') -Recurse -File)
Check 'a newer save here: setup says so and keeps a copy' (($r.Code -eq 0) -and ($r.Out -match 'NEWER') -and ($saved.Count -eq 1) -and ((Get-Content -LiteralPath $saved[0].FullName -Raw) -eq 'played on')) $r.Out

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$bad = Join-Path $Root 'bad.zip'
Copy-Item -LiteralPath $package -Destination $bad
$archive = [IO.Compression.ZipFile]::Open($bad, 'Update')
$writer = New-Object IO.StreamWriter($archive.CreateEntry('../../evil.dll').Open()); $writer.Write('x'); $writer.Dispose(); $archive.Dispose()
$newBefore = Get-Tree $new
$r = Invoke-Setup @('--yes', '--no-launch', '--campaign', $bad, '--documents', $new)
Check 'a package with another file is refused' (($r.Code -eq 1) -and ($r.Out -match "doesn't belong")) $r.Out
$bytes = [IO.File]::ReadAllBytes($package)
[IO.File]::WriteAllBytes($bad, $bytes[0..([int]($bytes.Length / 2))])
$r = Invoke-Setup @('--yes', '--no-launch', '--campaign', $bad, '--documents', $new)
Check 'half a package is refused' (($r.Code -eq 1) -and ($r.Out -match "won't use")) $r.Out
Check 'a refused package changes nothing' (((Get-Tree $new) -eq $newBefore) -and -not (Test-Path (Join-Path $Root 'evil.dll')))
$exePath = $builtExe

$r = Invoke-Setup @('--check')
Check 'the final check is all OK' ($r.Code -eq 0) $r.Out
$r = Invoke-Setup @('--check', '--memory-gb', '7.9')
Check 'little memory is a NOTE for hosting and stops nothing' (($r.Code -eq 0) -and ($r.Out -match 'NOTE') -and ($r.Out -match '8 GB of memory')) $r.Out
"failures: $failures"
if ($failures -gt 0) { "The fake game is still in $Root."; exit 1 }
if (-not $Keep) { cmd /c rmdir /s /q "`"$Root`"" }
