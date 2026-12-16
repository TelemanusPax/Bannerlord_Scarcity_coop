# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/test-setup-middle-earth.ps1 -CoopZip '<BannerlordCoop-v0.1.9.zip>' -CompatZip '<TAOM-Tools-Source-v1.2.35.zip>'
#
# Tests what artifacts\setup\ScarcityAndSteel-MiddleEarth-Setup.exe does beyond the Calradia setup (test-setup.ps1 covers
# what they share): TAOM missing, incomplete, older, newer and as pinned, the module that carries it through Coop, the
# terrain quality, the modules and order the game is started with, its own campaign packages, and the clean-up. TAOM is
# made up here (a few small files with its modules' names), in a fake Steam folder and game under -Root (default
# %TEMP%\sns-setup-me-test). The two zips are the releases setup checks against its pinned SHA-256, so the run downloads
# nothing. Bannerlord must be closed and Steam running and signed in, as setup looks at the real ones.
# Prints PASS or FAIL per check; exit code 1 if any failed.
param(
    [string]$CoopZip = '',
    [string]$CompatZip = '',
    [string]$Root = (Join-Path $env:TEMP 'sns-setup-me-test'),
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord',
    [switch]$Keep,
    [string]$Exe = (Join-Path $PSScriptRoot '..\..\artifacts\setup\ScarcityAndSteel-MiddleEarth-Setup.exe')
)
$ErrorActionPreference = 'Stop'
foreach ($zip in $CoopZip, $CompatZip) { if (-not $zip -or -not (Test-Path -LiteralPath $zip)) { throw 'Give -CoopZip <BannerlordCoop-v0.1.9.zip> and -CompatZip <TAOM-Tools-Source-v1.2.35.zip>.' } }
if (-not (Test-Path -LiteralPath $Exe)) { throw "No setup at $Exe. Build first: dotnet build ScarcityAndSteel.sln -c Release" }
$exePath = (Resolve-Path -LiteralPath $Exe).Path
$coop = (Resolve-Path -LiteralPath $CoopZip).Path
$compat = (Resolve-Path -LiteralPath $CompatZip).Path
$fixAll = @('--yes', '--no-launch', '--coop-zip', $coop, '--compat-zip', $compat)
$failures = 0

$Root = [IO.Path]::GetFullPath($Root)  # as the Recycle Bin and setup spell it
. (Join-Path $PSScriptRoot 'setup-test-common.ps1')
$made = New-FakeSteam $Root $Game 'tools/dev/test-setup-middle-earth.ps1'
$steam = $made.Steam; $fake = $made.Game; $bin = $made.Bin; $data = $made.Data; $documents = $made.Documents
$modules = Join-Path $fake 'Modules'
$pinned = 'v2.0.42.3'
$taomIds = 'TAOM.Dependencies', 'TAOM_Map', 'LOTRLOME_Armory', 'TAOM'
$config = Join-Path $documents 'Configs\engine_config.txt'
$zone = "[ZoneTransfer]`r`nZoneId=3"

function Set-Taom([string]$version) {
    foreach ($id in $taomIds) {
        New-SubModule (Join-Path $modules $id) $id $version
        New-File (Join-Path $modules "$id\bin\Win64_Shipping_Client\$id.dll") "$id code"
        New-File (Join-Path $modules "$id\AssetPackages\$id.tpac") "$id pictures"
    }
}
function Get-TaomTree { ($taomIds | ForEach-Object { Get-Tree (Join-Path $modules $_) }) -join "`n" }

# --- TAOM ---------------------------------------------------------------------------------------------------------
$r = Invoke-Setup @('--check')
Check 'no TAOM is a TODO that says where it comes from' (($r.Code -eq 1) -and ($r.Out -match 'TODO') -and ($r.Flat -match "Tales from the Age of Men \(TAOM\) isn't installed") -and ($r.Flat -match 'only from its makers')) $r.Out
Check 'its first line says which setup this is' ($r.Flat -match '^\s*Scarcity & Steel in Middle-earth co-op setup') $r.Out
$r = Invoke-Setup $fixAll
Check 'without TAOM nothing is installed' (($r.Code -eq 1) -and -not (Test-Path (Join-Path $modules 'Coop')) -and -not (Test-Path (Join-Path $modules 'TAOM.CoopCompat'))) $r.Out

Set-Taom $pinned
Remove-Item -LiteralPath (Join-Path $modules 'TAOM_Map') -Recurse
New-SubModule (Join-Path $modules 'LOTRLOME_Armory') 'LOTRLOME_Armory' 'v2.0.41'
$r = Invoke-Setup @('--check')
Check 'half a TAOM is a TODO that names what is wrong' (($r.Code -eq 1) -and ($r.Flat -match "TAOM isn't complete: TAOM_Map is missing, LOTRLOME_Armory is v2\.0\.41, but TAOM is v2\.0\.42\.3\.")) $r.Out
Set-Taom 'v2.0.42'
$r = Invoke-Setup @('--check')
Check 'an older TAOM is a TODO' (($r.Code -eq 1) -and ($r.Flat -match 'TAOM is v2\.0\.42, and this setup needs v2\.0\.42\.3 or newer')) $r.Out

Set-Taom $pinned
$r = Invoke-Setup @('--check')
Check 'a game that never ran is a TODO: start it once' (($r.Code -eq 1) -and ($r.Flat -match 'never been started on this PC')) $r.Out
$graphics = "display_mode = 2`r`nterrain_quality = 0`r`nshader_quality = 1`r`n"
New-File $config $graphics
$before = Get-TaomTree
$r = Invoke-Setup @('--check')
Check 'everything else is a FIX' (($r.Code -eq 1) -and ($r.Out -notmatch 'TODO') -and ($r.Flat -match "Bannerlord Co-op isn't installed") -and ($r.Flat -match "TAOM\.CoopCompat isn't installed") -and ($r.Flat -match 'Terrain Quality is below Medium')) $r.Out
Check '--check changes no settings' ([IO.File]::ReadAllText($config) -eq $graphics)
$r = Invoke-Setup $fixAll
Check 'Coop, the co-op module and the mod are installed' (($r.Code -eq 0) -and ($r.Out -match 'Everything is ready')) $r.Out
Check 'Coop has its 91 files' ((Get-FileCount (Join-Path $modules 'Coop')) -eq 91)
Check 'TAOM.CoopCompat has its 6 files, the licence among them' (((Get-FileCount (Join-Path $modules 'TAOM.CoopCompat')) -eq 6) -and (Test-Path (Join-Path $modules 'TAOM.CoopCompat\LICENSE.txt')))
Check 'the mod is there' (Test-Path (Join-Path $modules 'ScarcityAndSteel\SubModule.xml'))
Check 'only the terrain quality changed in the graphics settings' ([IO.File]::ReadAllText($config) -eq $graphics.Replace('terrain_quality = 0', 'terrain_quality = 2')) ([IO.File]::ReadAllText($config))
Check 'TAOM''s own files are untouched' ((Get-TaomTree) -eq $before)
$r = Invoke-Setup @('--check')
Check 'then everything is OK' (($r.Code -eq 0) -and ($r.Out -cnotmatch 'TODO|FIX|STOP')) $r.Out

$dll = Join-Path $modules 'TAOM\bin\Win64_Shipping_Client\TAOM.dll'
Set-Content -LiteralPath $dll -Stream Zone.Identifier -Value $zone
Set-Content -LiteralPath (Join-Path $modules 'TAOM\AssetPackages\TAOM.tpac') -Stream Zone.Identifier -Value $zone
$r = Invoke-Setup @('--check')
Check 'a blocked program of TAOM is a FIX' (($r.Code -eq 1) -and ($r.Flat -match '1 mod file\(s\) are marked')) $r.Out
$r = Invoke-Setup $fixAll
Check 'it is unblocked, and its content stays' (($r.Code -eq 0) -and ($r.Out -match 'Unblocked 1 file') -and ((Get-TaomTree) -eq $before)) $r.Out

Add-Content -LiteralPath (Join-Path $modules 'TAOM.CoopCompat\SubModule.xml') -Value ' '
$r = Invoke-Setup $fixAll
Check 'a changed co-op module is replaced' (($r.Code -eq 0) -and ($r.Flat -match "TAOM\.CoopCompat v2\.0\.42\.3 doesn't match the v2\.0\.42\.3 release")) $r.Out

# --- Starting: a stand-in for the game that writes down how it was started ----------------------------------------
$stub = Join-Path $Root 'stub'
New-Item -ItemType Directory -Force $stub | Out-Null
$code = 'static class P { static void Main() { System.IO.File.WriteAllText(System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "started.txt"), System.Environment.CommandLine); } }'
Add-Type -TypeDefinition $code -OutputAssembly (Join-Path $stub 'Bannerlord.exe') -OutputType ConsoleApplication
Copy-Item -LiteralPath (Join-Path $stub 'Bannerlord.exe') -Destination (Join-Path $bin 'Bannerlord.exe') -Force
$started = Join-Path $bin 'started.txt'
function Get-Started {
    for ($i = 0; $i -lt 100 -and -not (Test-Path -LiteralPath $started); $i++) { Start-Sleep -Milliseconds 100 }
    Start-Sleep -Milliseconds 300
    $text = if (Test-Path -LiteralPath $started) { [IO.File]::ReadAllText($started); Remove-Item -LiteralPath $started } else { '' }
    return $text
}
$official = 'Native*SandBoxCore*Sandbox*StoryMode*CustomBattle'
$r = Invoke-Setup @('--yes', '--role', 'host')
$text = Get-Started
Check 'the game starts with TAOM, then Coop, then the mod' (($r.Code -eq 0) -and $text.EndsWith("/singleplayer _MODULES_*TAOM.Dependencies*$official*TAOM_Map*LOTRLOME_Armory*TAOM*Coop*TAOM.CoopCompat*ScarcityAndSteel*_MODULES_")) "$text`n$($r.Out)"
Check 'the host''s steps and Middle-earth''s notes are shown' (($r.Flat -match 'You host') -and ($r.Flat -match 'The first start with TAOM takes long')) $r.Out

Set-Taom 'v2.0.50'
$r = Invoke-Setup @('--yes', '--role', 'join')
$text = Get-Started
Check 'a newer TAOM is a NOTE, and its co-op module is left out' (($r.Code -eq 0) -and ($r.Flat -match 'NOTE\s+TAOM is v2\.0\.50') -and ($r.Flat -match 'no TAOM\.CoopCompat for TAOM v2\.0\.50') -and $text.EndsWith('*TAOM*Coop*ScarcityAndSteel*_MODULES_')) "$text`n$($r.Out)"
$own = Join-Path $modules 'TAOM.CoopCompat'
Remove-Item -LiteralPath $own -Recurse
New-SubModule $own 'TAOM.CoopCompat' 'v2.0.50'
$r = Invoke-Setup @('--yes', '--role', 'join')
$text = Get-Started
Check 'one that came with the newer TAOM is used as it is' (($r.Code -eq 0) -and ($r.Flat -match 'TAOM\.CoopCompat v2\.0\.50 fits this TAOM') -and $text.EndsWith('*TAOM*Coop*TAOM.CoopCompat*ScarcityAndSteel*_MODULES_') -and ((Get-FileCount $own) -eq 1)) "$text`n$($r.Out)"
Set-Taom $pinned
$r = Invoke-Setup $fixAll
Check 'back on the pinned TAOM, setup puts its own co-op module in' (($r.Code -eq 0) -and ((Get-FileCount $own) -eq 6)) $r.Out

# --- Cleaning up ----------------------------------------------------------------------------------------------------
foreach ($name in 'LOTRAOM.Launcher.exe', 'TAOM-Tools-Source-v1.2.35.zip', 'TAOM-Tools-Source-v1.2.34.zip.part', 'notes.txt') { New-File (Join-Path $data "downloads\$name") 'x' }
$r = Invoke-Setup @('--yes', '--no-launch')
Check 'its downloads go once everything is in place' (($r.Code -eq 0) -and ($r.Flat -match 'Deleted: 3 downloads\.') -and (@(Get-ChildItem (Join-Path $data 'downloads')).Name -join ',') -eq 'notes.txt') $r.Out

# --- Campaigns ------------------------------------------------------------------------------------------------------
$old = Join-Path $Root 'old pc documents'
$new = Join-Path $Root 'new pc documents'
New-File (Join-Path $old 'Game Saves\fellowship.sav') 'save'
New-File (Join-Path $old 'Game Saves\fellowship.json') '{}'
New-File (Join-Path $old 'Configs\ScarcityAndSteel\settings.ini') 'calradia'
New-File (Join-Path $old 'Configs\ScarcityAndSteel\settings-middle-earth.ini') 'middle-earth'
New-File (Join-Path $new 'Configs\engine_config.txt') "terrain_quality = 3`r`n"
$carry = Join-Path $Root 'carry'
New-Item -ItemType Directory -Force $carry | Out-Null
$builtExe = $exePath
$exePath = Join-Path $carry 'ScarcityAndSteel-MiddleEarth-Setup.exe'
Copy-Item -LiteralPath $builtExe -Destination $exePath
$package = Join-Path $carry 'ScarcityAndSteel-MiddleEarth-Campaign.zip'
$r = Invoke-Setup @('--pack', 'fellowship', '--documents', $old)
Check 'a campaign is packed under Middle-earth''s own name' (($r.Code -eq 0) -and (Test-Path -LiteralPath $package)) $r.Out
$r = Invoke-Setup @('--yes', '--no-launch', '--campaign', $package, '--documents', $new)
Check 'it arrives with the settings of Middle-earth only' (($r.Code -eq 0) -and (Test-Path (Join-Path $new 'Configs\ScarcityAndSteel\settings-middle-earth.ini')) -and -not (Test-Path (Join-Path $new 'Configs\ScarcityAndSteel\settings.ini'))) $r.Out
Check 'a Terrain Quality above Medium stays' ([IO.File]::ReadAllText((Join-Path $new 'Configs\engine_config.txt')) -eq "terrain_quality = 3`r`n")

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$exePath = $builtExe
Complete-SetupTest $Root $Keep
if ($failures -gt 0) { exit 1 }
