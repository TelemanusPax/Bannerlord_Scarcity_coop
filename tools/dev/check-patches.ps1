# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/check-patches.ps1 [-ModuleBin <dir>]
#
# Static check that every Harmony patch class in ScarcityAndSteel.dll, and every patch of the built-in RTS Camera and
# Command System (rts-patches.ps1), binds to the INSTALLED game assemblies, without launching the game. It loads the game's DLLs, our DLL and our bundled 0Harmony into this throwaway PowerShell process
# and applies each patch class exactly as FeatureHost.Load does (Harmony.CreateClassProcessor(type).Patch()).
# Nothing is written to the game folder or to the mod's log (Log.Init is never called).
#
# Classes whose Prepare() returns false are reported as "skipped" (for example the Coop chat patches when Coop's
# assemblies are not loaded here). Exit code 1 if any class fails.
#
# With -CoopBin (Coop's bin\Win64_Shipping_Client folder) it also loads Coop's assemblies and calls NetworkRole.Refresh()
# with no Coop session running, which is how a player's game stands at module load, so the Coop-only classes are applied
# to Coop's real methods too. Example (the Steam Workshop copy of Coop):
#   tools/dev/check-patches.ps1 -CoopBin 'C:\Program Files (x86)\Steam\steamapps\workshop\content\261550\3770450698\bin\Win64_Shipping_Client'
param(
    [string]$ModuleBin = (Join-Path $PSScriptRoot '..\..\artifacts\module\ScarcityAndSteel\bin\Win64_Shipping_Client'),
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord',
    [string]$CoopBin = ''
)
$ErrorActionPreference = 'Stop'
$ModuleBin = (Resolve-Path $ModuleBin).Path

$dirs = @($ModuleBin, "$Game\bin\Win64_Shipping_Client") +
        (Get-ChildItem "$Game\Modules\*\bin\Win64_Shipping_Client" -Directory | ForEach-Object { $_.FullName })
if ($CoopBin) {
    # Last, so the game's DLLs and our 0Harmony win over Coop's copies.
    $CoopBin = (Resolve-Path $CoopBin).Path
    $dirs += $CoopBin
}
$script:index = @{}
foreach ($d in $dirs) {
    Get-ChildItem $d -Filter *.dll | ForEach-Object {
        if (-not $script:index.ContainsKey($_.BaseName)) { $script:index[$_.BaseName] = $_.FullName }
    }
}
[System.AppDomain]::CurrentDomain.add_AssemblyResolve({
    param($sender, $e)
    $n = (New-Object System.Reflection.AssemblyName($e.Name)).Name
    if ($script:index.ContainsKey($n)) { return [System.Reflection.Assembly]::LoadFrom($script:index[$n]) }
    return $null
})

$harmonyAsm = [System.Reflection.Assembly]::LoadFrom((Join-Path $ModuleBin '0Harmony.dll'))
$mod = [System.Reflection.Assembly]::LoadFrom((Join-Path $ModuleBin 'ScarcityAndSteel.dll'))
"Harmony " + $harmonyAsm.GetName().Version + "; mod " + $mod.GetName().Version + " from " + $ModuleBin

if ($CoopBin) {
    foreach ($name in 'Common', 'GameInterface', 'Coop.Core', 'Coop', 'Missions', 'Coop.Naval', 'Missions.Naval') {
        $path = Join-Path $CoopBin "$name.dll"
        if (Test-Path $path) { [System.Reflection.Assembly]::LoadFrom($path) | Out-Null }
    }
    $coopXml = Join-Path $CoopBin '..\..\SubModule.xml'
    $coopVersion = '?'
    if (Test-Path $coopXml) { $coopVersion = ([xml](Get-Content $coopXml)).Module.Version.value }
    $role = $mod.GetType('ScarcityAndSteel.Infrastructure.NetworkRole', $true)
    $role.GetMethod('Refresh').Invoke($null, @()) | Out-Null
    "Coop $coopVersion from $CoopBin"
    "As at module load: CoopEnabled " + $role.GetProperty('CoopEnabled').GetValue($null) + ", CoopActive " +
        $role.GetProperty('CoopActive').GetValue($null) + ", role " + $role.GetProperty('Name').GetValue($null) +
        ", log file ScarcityAndSteel_" + $role.GetProperty('LogName').GetValue($null) + ".log."
}

$patchAttr = $harmonyAsm.GetType('HarmonyLib.HarmonyPatch', $true)
try { $types = $mod.GetTypes() } catch [System.Reflection.ReflectionTypeLoadException] {
    $_.Exception.LoaderExceptions | Select-Object -First 5 | ForEach-Object { "LOADER: " + $_.Message }
    $types = $_.Exception.Types | Where-Object { $_ -ne $null }
}
$patchTypes = $types | Where-Object { $_.IsClass -and -not $_.ContainsGenericParameters -and $_.IsDefined($patchAttr, $false) } |
              Sort-Object FullName

$harmony = New-Object HarmonyLib.Harmony('check.scarcityandsteel')
$ok = 0; $skipped = 0; $failed = 0
foreach ($t in $patchTypes) {
    try {
        $patched = $harmony.CreateClassProcessor($t).Patch()
        $n = if ($patched) { @($patched).Count } else { 0 }
        if ($n -eq 0) { $skipped++; "SKIP  " + $t.FullName + " (Prepare returned false or no target)" }
        else { $ok++; "OK    " + $t.FullName + " (" + $n + " method" + $(if ($n -ne 1) { 's' } else { '' }) + ")" }
    }
    catch {
        $failed++
        $ex = $_.Exception
        while ($ex.InnerException) { $ex = $ex.InnerException }
        "FAIL  " + $t.FullName + ": " + $ex.GetType().Name + ": " + $ex.Message
    }
}
# The built-in RTS Camera (DECISIONS RT1): its patches are applied by hand, as its submodules do at start.
. (Join-Path $PSScriptRoot 'rts-patches.ps1')
$rts = Invoke-RtsPatches -Harmony $harmony -ModuleBin $ModuleBin -Game $Game
""
"RTS Camera and Command System (applied by hand, as their submodules do):"
$rts.Lines | ForEach-Object { "  $_" }
if ($CoopBin) {
    $flags = [System.Reflection.BindingFlags]'Public,NonPublic,Static'
    $chat = $mod.GetType('ScarcityAndSteel.Features.Recruitment.CoopChat', $true)
    $fee = $mod.GetType('ScarcityAndSteel.Features.Recruitment.CoopRecruitFeePatch', $true)
    ""
    "Coop hooks: server " + $chat.GetProperty('ServerHooked', $flags).GetValue($null) + ", client " +
        $chat.GetProperty('ClientHooked', $flags).GetValue($null) + ", recruit fee " + $fee.GetProperty('Hooked', $flags).GetValue($null) + "."
    $missing = @($chat.GetField('Reported', $flags).GetValue($null) | Where-Object { $_ -like 'missing:*' })
    foreach ($part in $missing) { "Coop part not found: " + $part.Substring(8) }
}
""
"Patched game methods:"
$owners = @('check.scarcityandsteel') + $script:RtsOwnHarmonyIds
$listed = 0
foreach ($m in @([HarmonyLib.Harmony]::GetAllPatchedMethods())) {
    $info = [HarmonyLib.Harmony]::GetPatchInfo($m)
    if (@($info.Owners | Where-Object { $owners -contains $_ }).Count -gt 0) { $listed++; "  " + $m.DeclaringType.FullName + "." + $m.Name }
}
if ($listed -eq 0) { "  none found (" + @([HarmonyLib.Harmony]::GetAllPatchedMethods()).Count + " patched in this process)" }
""
"$($patchTypes.Count) patch classes: $ok applied, $skipped skipped, $failed failed. RTS Camera: $($rts.Applied) applied, " +
    "$($rts.Skipped) skipped, $($rts.Failed) failed."
if ($failed -gt 0 -or $rts.Failed -gt 0) { exit 1 }
