# Shared by test-setup.ps1 and test-setup-middle-earth.ps1, which dot-source it: a fake Steam folder with a fake Bannerlord
# under -Root, and the helpers of both. The fake game's Version.xml and the official modules' SubModule.xml are copies of the
# installed game's when -Game has one, else made up with the same version. Nothing is written to the real game or Steam.

# Makes the folders and returns their paths; an earlier run's folder is removed first.
function New-FakeSteam([string]$root, [string]$game, [string]$madeBy) {
    $marker = Join-Path $root '.sns-setup-test'
    if (Test-Path -LiteralPath $root) {
        if (-not (Test-Path -LiteralPath $marker)) { throw "$root exists and wasn't made by this script; pick another -Root." }
        # rmdir removes links inside without following them.
        cmd /c rmdir /s /q "`"$root`""
        if (Test-Path -LiteralPath $root) { throw "Couldn't remove $root." }
    }
    $steam = Join-Path $root 'steam'
    $lib2 = Join-Path $root 'lib2'
    $fake = Join-Path $lib2 'steamapps\common\Mount & Blade II Bannerlord'
    $bin = Join-Path $fake 'bin\Win64_Shipping_Client'
    New-Item -ItemType Directory -Force (Join-Path $steam 'steamapps'), $bin | Out-Null
    "Made by $madeBy; deleted on its next run." | Set-Content -LiteralPath $marker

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

    New-Item -ItemType File (Join-Path $bin 'Bannerlord.exe'), (Join-Path $bin 'steam_api64.dll') | Out-Null
    $real = Join-Path $game 'bin\Win64_Shipping_Client\Version.xml'
    if (Test-Path -LiteralPath $real) { Copy-Item -LiteralPath $real -Destination (Join-Path $bin 'Version.xml') }
    else { '<Version><Singleplayer Value="v1.5.7"/></Version>' | Set-Content -LiteralPath (Join-Path $bin 'Version.xml') }
    foreach ($id in 'Native', 'SandBoxCore', 'Sandbox', 'StoryMode', 'CustomBattle') {
        $folder = Join-Path $fake "Modules\$id"
        New-Item -ItemType Directory -Force $folder | Out-Null
        $real = Join-Path $game "Modules\$id\SubModule.xml"
        if (Test-Path -LiteralPath $real) { Copy-Item -LiteralPath $real -Destination (Join-Path $folder 'SubModule.xml') }
        else { New-SubModule $folder $id 'v1.5.7' }
    }
    return @{ Steam = $steam; Lib2 = $lib2; Game = $fake; Bin = $bin; Data = (Join-Path $root 'data'); Documents = (Join-Path $root 'documents') }
}

function New-SubModule([string]$folder, [string]$id, [string]$version, [string]$name = $id) {
    New-Item -ItemType Directory -Force $folder | Out-Null
    "<Module><Name value=`"$name`"/><Id value=`"$id`"/><Version value=`"$version`"/></Module>" | Set-Content -LiteralPath (Join-Path $folder 'SubModule.xml')
}

# Runs $exePath against the fake folders ($steam, $data, $documents of the calling script).
function Invoke-Setup([string[]]$extra) {
    if ($extra -notcontains '--documents') { $extra += @('--documents', $documents) }
    if ($taomServer -and $extra -notcontains '--taom-server') { $extra += @('--taom-server', $taomServer) }
    if ($programData) { $extra += @('--program-data', $programData) }
    $out = & $exePath @extra --steam-root $steam --data-dir $data 2>&1 | Out-String
    # Long lines are wrapped to the window; Flat has every text in one piece.
    return @{ Code = $LASTEXITCODE; Out = $out; Flat = $out -replace '\s+', ' ' }
}

function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { "PASS  $name" } else { $script:failures++; "FAIL  $name`n$detail" }
}

function Get-FileCount([string]$folder) { @(Get-ChildItem -LiteralPath $folder -Recurse -File -Force).Count }

function New-File([string]$path, [string]$text, [datetime]$written = (Get-Date)) {
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    [IO.File]::WriteAllText($path, $text)
    [IO.File]::SetLastWriteTime($path, $written)
}

function Get-Tree([string]$folder) {
    if (-not (Test-Path -LiteralPath $folder)) { return '' }
    (Get-ChildItem -LiteralPath $folder -Recurse -File | Sort-Object FullName | ForEach-Object { $_.FullName.Substring($folder.Length) + '=' + (Get-FileHash -LiteralPath $_.FullName).Hash }) -join "`n"
}

# What this run put into the Recycle Bin, by the folder it was deleted from; the bin's own names are $R... and $I...
function Get-Recycled {
    $shell = New-Object -ComObject Shell.Application
    @($shell.NameSpace(0xA).Items() | Where-Object { "$($_.ExtendedProperty('System.Recycle.DeletedFrom'))".StartsWith($Root, [StringComparison]::OrdinalIgnoreCase) })
}
function Clear-Recycled {
    foreach ($item in Get-Recycled) {
        $inBin = $item.Path
        $index = Join-Path (Split-Path $inBin) ('$I' + (Split-Path $inBin -Leaf).Substring(2))
        foreach ($part in $inBin, $index) { if ($part -match '\\\$Recycle\.Bin\\' -and (Test-Path -LiteralPath $part)) { Remove-Item -LiteralPath $part -Recurse -Force } }
    }
}

# At the end of a script: removes the test's folder unless something failed, and says how it went.
function Complete-SetupTest([string]$root, [bool]$keep) {
    if ($script:failures -eq 0 -and -not $keep) { cmd /c rmdir /s /q "`"$root`"" }
    if ($script:failures -eq 0) { 'All checks passed.' } else { "$script:failures check(s) failed. The test's files are in $root." }
}
