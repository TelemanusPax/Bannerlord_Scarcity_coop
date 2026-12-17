<#
.SYNOPSIS
  Regenerates the settings reference from the catalogue in ScarcityAndSteel.Core.dll, so the docs always list exactly
  the settings, defaults and ranges the mod uses.

.DESCRIPTION
  Writes:
  - docs\SETTINGS.md: full reference (label, console key, default, range, description) per area;
  - README.md: the block between <!-- SETTINGS:BEGIN --> and <!-- SETTINGS:END --> (same tables);
  - workshop\description.bbcode: workshop\description.template.bbcode with {{SETTINGS}} replaced by a compact list
    of every setting (label and default) and {{VERSION}} by the module version.
  Build first: dotnet build ScarcityAndSteel.sln -c Release

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\gen-docs.ps1
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$coreDll = Join-Path $root 'src\ScarcityAndSteel.Core\bin\Release\netstandard2.0\ScarcityAndSteel.Core.dll'
if (-not (Test-Path $coreDll)) { throw "Build first (dotnet build ScarcityAndSteel.sln -c Release): $coreDll not found." }

# Load from bytes so the build can overwrite the file while this shell is open.
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($coreDll))
$catalog = $asm.GetType('ScarcityAndSteel.Core.Settings.SettingsCatalog', $true)
$all = $catalog.GetProperty('All').GetValue($null)
$areas = $catalog.GetProperty('Areas').GetValue($null)
$moduleVersion = ([xml](Get-Content -Raw (Join-Path $root 'module\ScarcityAndSteel\SubModule.xml'))).Module.Version.value

function Get-DefaultText($def) {
    $text = $def.Format($def.Default)
    if ($def.Kind.ToString() -eq 'Bool') { if ($text -eq 'true') { return 'on' } else { return 'off' } }
    return $text
}

function Get-RangeText($def) {
    if ($def.Kind.ToString() -eq 'Bool') { return 'on / off' }
    return $def.DescribeRange()
}

function ConvertTo-Cell([string]$text) { $text.Replace('|', '\|').Replace("`r", '').Replace("`n", ' ') }

$byArea = [ordered]@{}
foreach ($area in $areas) { $byArea[$area] = New-Object System.Collections.Generic.List[object] }
foreach ($def in $all) {
    if (-not $byArea.Contains($def.Area)) { $byArea[$def.Area] = New-Object System.Collections.Generic.List[object] }
    $byArea[$def.Area].Add($def)
}

# Markdown tables (SETTINGS.md and README).
$md = New-Object System.Text.StringBuilder
foreach ($area in $byArea.Keys) {
    $defs = $byArea[$area]
    if ($defs.Count -eq 0) { continue }
    [void]$md.AppendLine("### $area").AppendLine()
    [void]$md.AppendLine('| Setting | Console key | Default | Range | What it does |')
    [void]$md.AppendLine('|---|---|---|---|---|')
    foreach ($def in $defs) {
        [void]$md.AppendLine("| $(ConvertTo-Cell $def.Label) | ``$($def.Key)`` | $(ConvertTo-Cell (Get-DefaultText $def)) | $(ConvertTo-Cell (Get-RangeText $def)) | $(ConvertTo-Cell $def.Help) |")
    }
    [void]$md.AppendLine()
}
$tables = $md.ToString().TrimEnd()
$count = @($all).Count

# What is different in Middle-earth (Editions.cs).
$edition = $asm.GetType('ScarcityAndSteel.Core.Settings.Edition', $true).GetField('MiddleEarth').GetValue($null)
$me = New-Object System.Text.StringBuilder
[void]$me.AppendLine('| Off in Middle-earth | Because of |').AppendLine('|---|---|')
foreach ($entry in $edition.Replaced) {
    $keys = @($all | Where-Object { $_.Key -eq $entry.Key -or $_.Key.StartsWith($entry.Key + '.') })
    if ($keys.Count -eq 0) { throw "Editions.cs names $($entry.Key), which no setting has." }
    $name = if ($keys.Count -eq 1) { "$($keys[0].Label) (``$($keys[0].Key)``)" } else { "``$($entry.Key).*`` ($($keys.Count) settings)" }
    [void]$me.AppendLine("| $(ConvertTo-Cell $name) | $(ConvertTo-Cell $entry.Value) |")
}
if ($edition.Defaults.Count -gt 0) {
    [void]$me.AppendLine().AppendLine('| Other default in Middle-earth | Console key | Calradia | Middle-earth |').AppendLine('|---|---|---|---|')
    foreach ($def in $all) {
        if (-not $edition.Defaults.ContainsKey($def.Key)) { continue }
        [void]$me.AppendLine("| $(ConvertTo-Cell $def.Label) | ``$($def.Key)`` | $(Get-DefaultText $def) | $($def.Format($edition.DefaultOf($def))) |")
    }
}
# The settings Calradia leaves out (they exist only in Middle-earth).
$calradia = $asm.GetType('ScarcityAndSteel.Core.Settings.Edition', $true).GetField('Calradia').GetValue($null)
if (@($calradia.Replaced).Count -gt 0) {
    [void]$me.AppendLine().AppendLine('| Only in Middle-earth | In Calradia instead |').AppendLine('|---|---|')
    foreach ($entry in $calradia.Replaced) {
        $keys = @($all | Where-Object { $_.Key -eq $entry.Key -or $_.Key.StartsWith($entry.Key + '.') })
        if ($keys.Count -eq 0) { throw "Editions.cs names $($entry.Key), which no setting has." }
        $name = if ($keys.Count -eq 1) { "$($keys[0].Label) (``$($keys[0].Key)``)" } else { ($keys | ForEach-Object { "$($_.Label) (``$($_.Key)``)" }) -join ', ' }
        [void]$me.AppendLine("| $(ConvertTo-Cell $name) | $(ConvertTo-Cell $entry.Value) |")
    }
}
$middleEarth = $me.ToString().TrimEnd()

$settingsDoc = @"
# Scarcity & Steel settings reference

Generated by ``tools\gen-docs.ps1`` from the settings catalogue (module $moduleVersion, $count settings). Every
feature has an on/off switch; every number can be changed, and its default is the spec value.

Where settings live:

- **Local defaults:** ``Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini``. The file is
  rewritten at start-up so it always lists every setting with its description; edit it with the game closed.
- **They apply to every campaign this PC plays or hosts** (since 1.7.2): new campaigns, saved ones from their next
  load (the save's copy is replaced; the log lists what changed) and the co-op campaigns you host. In someone else's
  co-op campaign the host's settings apply to everyone; see COMPATIBILITY.md.
- **Console** (Alt + ~ with the developer console enabled): ``sns.settings [filter]``, ``sns.set <key> <value>``,
  ``sns.reset <key>|all``, ``sns.save_defaults``, ``sns.reload_defaults``, ``sns.status``. On a co-op client the
  campaign settings are read-only.

With Tales from the Age of Men the mod keeps a file of its own, ``settings-middle-earth.ini`` in the same folder. The
tables below hold there too, except for this (the reasons are in docs/features/middle-earth.md); the last table lists
the settings that only Middle-earth has, which Calradia's file leaves out:

$middleEarth

$tables
"@

$utf8 = New-Object Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $root 'docs\SETTINGS.md'), $settingsDoc.Replace("`r`n", "`n") + "`n", $utf8)
"docs\SETTINGS.md: $count settings in $(@($byArea.Keys | Where-Object { $byArea[$_].Count -gt 0 }).Count) areas"

# README block.
$readme = Join-Path $root 'README.md'
if (Test-Path $readme) {
    $text = [IO.File]::ReadAllText($readme)
    $begin = '<!-- SETTINGS:BEGIN -->'
    $end = '<!-- SETTINGS:END -->'
    $i = $text.IndexOf($begin)
    $j = $text.IndexOf($end)
    if ($i -ge 0 -and $j -gt $i) {
        $text = $text.Substring(0, $i + $begin.Length) + "`n" + $tables.Replace("`r`n", "`n") + "`n" + $text.Substring($j)
        [IO.File]::WriteAllText($readme, $text.Replace("`r`n", "`n"), $utf8)
        'README.md: settings block updated'
    } else {
        'README.md: no SETTINGS markers, left unchanged'
    }
}

# Workshop description: compact list of every setting (label and default).
$template = Join-Path $root 'workshop\description.template.bbcode'
if (Test-Path $template) {
    $bb = New-Object System.Text.StringBuilder
    foreach ($area in $byArea.Keys) {
        $defs = $byArea[$area]
        if ($defs.Count -eq 0) { continue }
        $items = foreach ($def in $defs) { "$($def.Label) $(Get-DefaultText $def)" }
        [void]$bb.AppendLine("[b]$($area):[/b] $($items -join '; ').")
    }
    $description = [IO.File]::ReadAllText($template).Replace("`r`n", "`n")
    $description = $description.Replace('{{SETTINGS}}', $bb.ToString().TrimEnd().Replace("`r`n", "`n")).Replace('{{VERSION}}', $moduleVersion)
    [IO.File]::WriteAllText((Join-Path $root 'workshop\description.bbcode'), $description, $utf8)
    "workshop\description.bbcode: $($description.Trim().Length) characters (Steam allows 8000)"
}
