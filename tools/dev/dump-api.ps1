# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/dump-api.ps1 -TypePatterns "*.PartyWageModel;*DefaultPartyWageModel" [-NonPublic] [-ListOnly]
# Patterns are PowerShell -like wildcards on the full type name, separated by ; (one string).
param(
    [Parameter(Mandatory = $true)][string[]]$TypePatterns,
    [switch]$NonPublic,
    [switch]$ListOnly
)
# Reflection-only API dump of the installed Bannerlord assemblies (no third-party tools).
$ErrorActionPreference = 'Stop'
$TypePatterns = @($TypePatterns | ForEach-Object { $_ -split '[;,]' } | Where-Object { $_ })
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord'
$dirs = @("$game\bin\Win64_Shipping_Client") + (Get-ChildItem "$game\Modules\*\bin\Win64_Shipping_Client" -Directory | ForEach-Object { $_.FullName })
$script:index = @{}
foreach ($d in $dirs) { Get-ChildItem $d -Filter *.dll | ForEach-Object { if (-not $script:index.ContainsKey($_.BaseName)) { $script:index[$_.BaseName] = $_.FullName } } }

[System.AppDomain]::CurrentDomain.add_ReflectionOnlyAssemblyResolve({
    param($sender, $e)
    $n = (New-Object System.Reflection.AssemblyName($e.Name)).Name
    if ($script:index.ContainsKey($n)) { return [System.Reflection.Assembly]::ReflectionOnlyLoadFrom($script:index[$n]) }
    try { return [System.Reflection.Assembly]::ReflectionOnlyLoad($e.Name) } catch { return $null }
})

$targets = @('TaleWorlds.CampaignSystem','TaleWorlds.Core','TaleWorlds.MountAndBlade','TaleWorlds.Library','TaleWorlds.Localization','TaleWorlds.ObjectSystem','TaleWorlds.SaveSystem','TaleWorlds.Engine','SandBox','SandBox.View','SandBox.ViewModelCollection','SandBox.GauntletUI','TaleWorlds.CampaignSystem.ViewModelCollection','TaleWorlds.MountAndBlade.View','TaleWorlds.MountAndBlade.ViewModelCollection','TaleWorlds.MountAndBlade.GauntletUI','TaleWorlds.GauntletUI','TaleWorlds.GauntletUI.Data','TaleWorlds.ScreenSystem','TaleWorlds.InputSystem','TaleWorlds.ModuleManager','TaleWorlds.Diamond','StoryMode','TaleWorlds.Core.ViewModelCollection','TaleWorlds.MountAndBlade.GauntletUI.Widgets','TaleWorlds.Engine.GauntletUI','TaleWorlds.TwoDimension','TaleWorlds.GauntletUI.PrefabSystem','TaleWorlds.LinQuick','TaleWorlds.NavigationSystem','TaleWorlds.MountAndBlade.Helpers','TaleWorlds.DotNet')
$asms = @()
foreach ($t in $targets) { if ($script:index.ContainsKey($t)) { try { $asms += [System.Reflection.Assembly]::ReflectionOnlyLoadFrom($script:index[$t]) } catch { } } }

$flags = [System.Reflection.BindingFlags]'Public,Instance,Static,DeclaredOnly'
if ($NonPublic) { $flags = $flags -bor [System.Reflection.BindingFlags]::NonPublic }

function Get-TypesSafe($a) { try { return $a.GetTypes() } catch [System.Reflection.ReflectionTypeLoadException] { return $_.Exception.Types | Where-Object { $_ -ne $null } } }

function Format-Params($m) {
    try { return (($m.GetParameters() | ForEach-Object { "$($_.ParameterType.Name) $($_.Name)" + $(if ($_.IsOptional) { '=opt' } else { '' }) }) -join ', ') } catch { return '?' }
}

foreach ($a in $asms) {
    foreach ($t in (Get-TypesSafe $a)) {
        $match = $false
        foreach ($p in $TypePatterns) { if ($t.FullName -like $p) { $match = $true } }
        if (-not $match) { continue }
        $base = if ($t.BaseType) { $t.BaseType.Name } else { '' }
        $kind = if ($t.IsInterface) { 'interface' } elseif ($t.IsEnum) { 'enum' } elseif ($t.IsValueType) { 'struct' } elseif ($t.IsAbstract -and $t.IsSealed) { 'static class' } elseif ($t.IsAbstract) { 'abstract class' } else { 'class' }
        "=== [$($a.GetName().Name)] $kind $($t.FullName) : $base"
        if ($ListOnly) { continue }
        if ($t.IsEnum) { try { ($t.GetFields() | Where-Object { $_.IsLiteral } | ForEach-Object { $_.Name }) -join ', ' } catch { }; continue }
        try { foreach ($f in $t.GetFields($flags)) { $vis = if ($f.IsPublic) { 'public' } elseif ($f.IsFamily) { 'protected' } else { 'private' }; "  F $vis$(if ($f.IsStatic) {' static'}) $($f.FieldType.Name) $($f.Name)" } } catch { "  (fields error)" }
        try { foreach ($pr in $t.GetProperties($flags)) { $g = $pr.GetGetMethod($true); $s = $pr.GetSetMethod($true); $acc = ''; if ($g) { $acc += $(if ($g.IsPublic) { 'get;' } else { 'nonpub-get;' }) }; if ($s) { $acc += $(if ($s.IsPublic) { 'set;' } else { 'nonpub-set;' }) }; $st = if (($g -and $g.IsStatic) -or ($s -and $s.IsStatic)) { ' static' } else { '' }; $virt = if ($g -and $g.IsAbstract) { ' abstract' } elseif ($g -and $g.IsVirtual -and -not $g.IsFinal) { ' virtual' } else { '' }; "  P$st$virt $($pr.PropertyType.Name) $($pr.Name) { $acc }" } } catch { "  (props error)" }
        try { foreach ($c in $t.GetConstructors($flags)) { $vis = if ($c.IsPublic) { 'public' } elseif ($c.IsFamily) { 'protected' } else { 'private' }; "  C $vis ($(Format-Params $c))" } } catch { }
        try {
            foreach ($m in $t.GetMethods($flags)) {
                if ($m.IsSpecialName) { continue }
                $vis = if ($m.IsPublic) { 'public' } elseif ($m.IsFamilyOrAssembly) { 'protected internal' } elseif ($m.IsFamily) { 'protected' } elseif ($m.IsAssembly) { 'internal' } else { 'private' }
                $mod = ''; if ($m.IsStatic) { $mod += ' static' }; if ($m.IsAbstract) { $mod += ' abstract' } elseif ($m.IsVirtual -and -not $m.IsFinal) { $mod += ' virtual' }
                "  M $vis$mod $($m.ReturnType.Name) $($m.Name)($(Format-Params $m))"
            }
        } catch { "  (methods error)" }
    }
}
