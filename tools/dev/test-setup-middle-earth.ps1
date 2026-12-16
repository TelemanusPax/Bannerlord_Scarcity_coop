# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/test-setup-middle-earth.ps1 -CoopZip '<BannerlordCoop-v0.1.9.zip>' -CompatZip '<TAOM-Tools-Source-v1.2.35.zip>'
#
# Tests what artifacts\setup\ScarcityAndSteel-MiddleEarth-Setup.exe does beyond the Calradia setup (test-setup.ps1 covers
# what they share): TAOM missing, incomplete, older, newer and as pinned, its download from a stand-in for its makers'
# server on this PC (taom-test-server.cs: lost connections, expired addresses, broken files, a new build in the middle),
# the module that carries it through Coop, the terrain quality, the modules and order the game is started with, its own
# campaign packages, and the clean-up. TAOM is made up here (a few small files with its modules' names), in a fake Steam
# folder and game under -Root (default %TEMP%\sns-setup-me-test). The two zips are the releases setup checks against its
# pinned SHA-256, so the run takes nothing from the internet. Bannerlord must be closed and Steam running and signed in, as
# setup looks at the real ones.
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
$programData = Join-Path $Root 'programdata'
$taomServer = 'none'  # what setup asks for TAOM: nobody, or the stand-in below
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

# --- TAOM, when its makers' server is away --------------------------------------------------------------------------
$r = Invoke-Setup @('--check')
Check 'no TAOM and no server is a TODO that leads to its launcher' (($r.Code -eq 1) -and ($r.Out -match 'TODO') -and ($r.Flat -match "Tales from the Age of Men \(TAOM\) isn't installed") -and ($r.Flat -match "makers' own launcher")) $r.Out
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
$graphics = "display_mode = 2`r`nterrain_quality = 0`r`nshader_quality = 1`r`nkeep_shader_cache_on_module_change = 0`r`n"
New-File $config $graphics
$before = Get-TaomTree
$r = Invoke-Setup @('--check')
Check 'everything else is a FIX' (($r.Code -eq 1) -and ($r.Out -notmatch 'TODO') -and ($r.Flat -match "Bannerlord Co-op isn't installed") -and ($r.Flat -match "TAOM\.CoopCompat isn't installed") -and ($r.Flat -match 'Terrain Quality is below Medium') -and ($r.Flat -match 'throws away the shaders it has built')) $r.Out
Check '--check changes no settings' ([IO.File]::ReadAllText($config) -eq $graphics)
$r = Invoke-Setup $fixAll
Check 'Coop, the co-op module and the mod are installed' (($r.Code -eq 0) -and ($r.Out -match 'Everything is ready')) $r.Out
Check 'Coop has its 91 files' ((Get-FileCount (Join-Path $modules 'Coop')) -eq 91)
Check 'TAOM.CoopCompat has its 6 files, the licence among them' (((Get-FileCount (Join-Path $modules 'TAOM.CoopCompat')) -eq 6) -and (Test-Path (Join-Path $modules 'TAOM.CoopCompat\LICENSE.txt')))
Check 'the mod is there' (Test-Path (Join-Path $modules 'ScarcityAndSteel\SubModule.xml'))
Check 'the terrain quality and the kept shaders changed in the graphics settings, nothing else' ([IO.File]::ReadAllText($config) -eq $graphics.Replace('terrain_quality = 0', 'terrain_quality = 2').Replace('_module_change = 0', '_module_change = 1')) ([IO.File]::ReadAllText($config))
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

# --- TAOM from its makers' server ------------------------------------------------------------------------------------
Add-Type -TypeDefinition ([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'taom-test-server.cs')))
$server = New-Object TaomTestServer
try {
    $taomServer = $server.Address
    $parts = Join-Path $modules '.sns-setup-taom'
    $big = 3MB
    $bow = 'the bow of v2.0.60'  # one of TAOM's own shaders, which not every build changes
    $built = Join-Path $programData 'Mount and Blade II Bannerlord\Shaders\CoreShaders\D3D11\1029v.sacx'
    function Set-Build([string]$version) {
        $server.Clear("2026-12-16-$version")
        foreach ($id in $taomIds) {
            $server.Add("Modules/$id/SubModule.xml", [Text.Encoding]::UTF8.GetBytes("<Module><Name value=`"$id`"/><Id value=`"$id`"/><Version value=`"$version`"/></Module>"))
            $server.Add("Modules/$id/bin/Win64_Shipping_Client/$id.dll", [Text.Encoding]::UTF8.GetBytes("$id code of $version"))
            $server.Add("Modules/$id/ModuleData/empty.xml", [byte[]]@())
            $server.AddMade("Modules/$id/AssetPackages/$id.tpac", $big, "$id $version")
        }
        $server.Add('Modules/TAOM_Map/SceneObj/Main_map/ShaderCache/D3D11/terrain.bin', [Text.Encoding]::UTF8.GetBytes("a cache of $version"))
        $server.Add('Modules/TAOM/Shaders/Sources/taom_deformer_bow.rs', [Text.Encoding]::UTF8.GetBytes($bow))
        $server.Add('Modules/Bannerlord.Harmony/SubModule.xml', [Text.Encoding]::UTF8.GetBytes('<Module><Id value="Bannerlord.Harmony"/></Module>'))
        foreach ($i in 1..150) { $server.Add("Modules/TAOM/ModuleData/small $i.xml", [Text.Encoding]::UTF8.GetBytes("<x>$i $version</x>")) }
    }
    function Test-Build { $server.Differences($fake) -join ', ' }
    function Remove-Taom { foreach ($id in $taomIds + 'Bannerlord.Harmony', '.sns-setup-taom') { $f = Join-Path $modules $id; if (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f -Recurse -Force } } }

    Remove-Taom
    Set-Build 'v2.0.60'
    New-File $built 'built by the game'
    $r = Invoke-Setup @('--check')
    Check 'no TAOM is a FIX when its makers'' server answers' (($r.Code -eq 1) -and ($r.Flat -match "TAOM\) isn't installed\. Setup will download v2\.0\.60 from its makers \(13 MB\)")) $r.Out
    Check '--check downloads nothing' (-not (Test-Path (Join-Path $modules 'TAOM')))
    $r = Invoke-Setup $fixAll
    Check 'setup downloads all of TAOM' (($r.Code -eq 0) -and ($r.Flat -match 'All 169 files arrived') -and ((Test-Build) -eq '')) "$(Test-Build)`n$($r.Out)"
    Check 'nothing of the download is left behind' (-not (Test-Path $parts)) $r.Out
    Check 'a first TAOM leaves the shaders the game has built' (Test-Path $built) $r.Out
    $asked = $server.Requests
    $r = Invoke-Setup @('--check')
    Check 'a complete one is left alone, and only the list is asked for' (($r.Out -cnotmatch 'FIX|TODO') -and ($r.Flat -match 'TAOM is v2\.0\.60') -and ($server.Requests -le $asked + 3)) $r.Out

    # Files setup didn't bring itself, as TAOM's launcher leaves them.
    Remove-Item -LiteralPath (Join-Path $data 'taom-files.txt')
    $r = Invoke-Setup @('--check')
    Check 'files setup doesn''t know are read once and recognised' (($r.Out -cnotmatch 'FIX|TODO') -and (@(Get-Content -LiteralPath (Join-Path $data 'taom-files.txt')).Count -eq 169)) $r.Out

    # What the game writes itself.
    $cache = Join-Path $modules 'TAOM_Map\SceneObj\Main_map\ShaderCache\D3D11\terrain.bin'
    [IO.File]::WriteAllText($cache, 'the cache for this graphics card')
    $r = Invoke-Setup @('--check')
    Check 'a shader cache the game has written on is fine' ($r.Out -cnotmatch 'FIX|TODO') $r.Out

    # Files changed by hand.
    Add-Content -LiteralPath (Join-Path $modules 'TAOM\ModuleData\small 7.xml') -Value ' '
    [IO.File]::WriteAllText((Join-Path $modules 'TAOM\ModuleData\small 8.xml'), '<x>9 v2.0.60</x>')
    Remove-Item -LiteralPath (Join-Path $modules 'TAOM_Map\AssetPackages\TAOM_Map.tpac')
    $large = Join-Path $modules 'LOTRLOME_Armory\AssetPackages\LOTRLOME_Armory.tpac'
    $bytes = [IO.File]::ReadAllBytes($large); $bytes[2000000] = $bytes[2000000] -bxor 1; [IO.File]::WriteAllBytes($large, $bytes)
    New-File (Join-Path $modules 'TAOM\ModuleData\mine.txt') 'a note'
    $r = Invoke-Setup @('--check')
    Check 'a missing file, a longer one and two of the same length are found' (($r.Code -eq 1) -and ($r.Flat -match '5 file\(s\) of TAOM are missing or not as its makers have them')) $r.Out
    $r = Invoke-Setup $fixAll
    Check 'only those four and the cache are fetched' (($r.Code -eq 0) -and ($r.Flat -match 'All 5 files arrived') -and ((Test-Build) -eq '')) "$(Test-Build)`n$($r.Out)"

    # A bad line.
    $server.BusyAtFirst = 3
    $r = Invoke-Setup @('--check')
    Check 'a server that is busy for a moment is asked again' (($r.Out -cnotmatch 'FIX|TODO') -and ($server.BusyAtFirst -eq 0)) $r.Out
    Remove-Taom
    $server.DropAfter = 700KB; $server.Drops = 9; $server.Busy = 5; $server.Expire = 4
    $r = Invoke-Setup $fixAll
    Check 'lost connections, a busy server and expired addresses only take longer' (($r.Code -eq 0) -and ((Test-Build) -eq '') -and ($server.Drops -eq 0) -and ($server.Resumed -ge 5)) "$(Test-Build) resumed $($server.Resumed)`n$($r.Out)"
    Remove-Taom
    $server.Corrupt('Modules/TAOM/AssetPackages/TAOM.tpac', 1)
    $r = Invoke-Setup $fixAll
    Check 'a file that arrives broken is fetched again' (($r.Code -eq 0) -and ((Test-Build) -eq '')) "$(Test-Build)`n$($r.Out)"
    Remove-Taom
    $server.Corrupt('Modules/TAOM/AssetPackages/TAOM.tpac', 99)
    $r = Invoke-Setup $fixAll
    Check 'one that always arrives broken is refused' (($r.Code -ne 0) -and ($r.Flat -match 'The download of TAOM stopped') -and -not (Test-Path (Join-Path $modules 'TAOM\AssetPackages\TAOM.tpac'))) $r.Out
    Check 'without its SubModule.xml the game doesn''t see TAOM' (-not (Test-Path (Join-Path $modules 'TAOM\SubModule.xml')) -and (Test-Path $parts))
    $server.Corrupt('Modules/TAOM/AssetPackages/TAOM.tpac', 0)
    $before = $server.Sent
    $r = Invoke-Setup $fixAll
    Check 'the next run goes on where that one stopped' (($r.Code -eq 0) -and ((Test-Build) -eq '') -and ($server.Sent - $before -lt 9MB)) "sent $($server.Sent - $before)`n$($r.Out)"

    # A new build.
    New-File (Join-Path $modules 'TAOM\diag.log') 'a log of TAOM'
    $server.Add('Modules/TAOM/ModuleData/gone later.xml', [Text.Encoding]::UTF8.GetBytes('old'))
    $r = Invoke-Setup $fixAll
    Set-Build 'v2.0.61'
    $r = Invoke-Setup @('--yes', '--no-launch')
    Check 'a new build is a NOTE, and nothing changes without a yes' (($r.Code -eq 0) -and ($r.Flat -match "NOTE\s+TAOM's makers have published v2\.0\.61 \(16 December 2026\)\. You have v2\.0\.60\.") -and ((Test-Build) -ne '')) $r.Out
    New-Item -ItemType Directory -Force $parts | Out-Null
    $r = Invoke-Setup $fixAll
    Check 'an update that was interrupted is finished' (($r.Code -eq 0) -and ($r.Flat -match 'its download was interrupted') -and ((Test-Build) -eq '')) "$(Test-Build)`n$($r.Out)"
    Check 'a build with the same shaders leaves what the game has built' (Test-Path $built) $r.Out
    Check 'what the new build doesn''t have goes, TAOM''s log stays' (-not (Test-Path (Join-Path $modules 'TAOM\ModuleData\gone later.xml')) -and (Test-Path (Join-Path $modules 'TAOM\diag.log'))) $r.Out
    $bow = 'the bow of v2.0.62'
    Set-Build 'v2.0.62'
    New-Item -ItemType Directory -Force $parts | Out-Null
    $r = Invoke-Setup $fixAll
    Check 'after a build with other shaders the game builds its own anew' (($r.Code -eq 0) -and ((Test-Build) -eq '') -and -not (Test-Path $built) -and ($r.Flat -match 'will build its shaders anew')) "$(Test-Build)`n$($r.Out)"
    Remove-Taom
    $server.SwitchAfter(60, '2026-12-17-x')
    $r = Invoke-Setup $fixAll
    Check 'a build published in the middle of the download is taken instead' (($r.Code -eq 0) -and ($r.Flat -match 'have just published another build') -and ((Test-Build) -eq '')) "$(Test-Build)`n$($r.Out)"

    # What isn't TAOM's.
    Remove-Taom
    New-SubModule (Join-Path $modules 'Bannerlord.Harmony') 'Bannerlord.Harmony' 'v2.4.2'
    New-File (Join-Path $modules 'Bannerlord.Harmony\bin\Win64_Shipping_Client\0Harmony.dll') 'the real one'
    $library = Get-Tree (Join-Path $modules 'Bannerlord.Harmony')
    $r = Invoke-Setup $fixAll
    Check 'a library that TAOM only has a stand-in for stays as it is' (($r.Code -eq 0) -and ((Get-Tree (Join-Path $modules 'Bannerlord.Harmony')) -eq $library)) $r.Out
    Remove-Taom
    $server.Add('Modules/Native/SubModule.xml', [Text.Encoding]::UTF8.GetBytes('x'))
    $native = Get-Tree (Join-Path $modules 'Native')
    $r = Invoke-Setup $fixAll
    Check 'a list that reaches into the game''s modules is refused' (($r.Code -eq 1) -and ((Get-Tree (Join-Path $modules 'Native')) -eq $native) -and -not (Test-Path (Join-Path $modules 'TAOM'))) $r.Out
    $r = Invoke-Setup @('--check', '--taom-server', 'https://example.com')
    Check 'only a server on this PC can stand in' (($r.Code -ne 0) -and ($r.Flat -match 'for tests on this PC only')) $r.Out
}
finally { $server.Dispose(); $taomServer = 'none' }
Remove-Taom
Set-Taom $pinned
Remove-Item -LiteralPath $own -Recurse
$r = Invoke-Setup $fixAll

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
