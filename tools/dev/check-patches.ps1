# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/check-patches.ps1 [-ModuleBin <dir>]
#
# Static check that every Harmony patch class in ScarcityAndSteel.dll binds to the INSTALLED game assemblies, without
# launching the game. It loads the game's DLLs, our DLL and our bundled 0Harmony into this throwaway PowerShell process
# and applies each patch class exactly as FeatureHost.Load does (Harmony.CreateClassProcessor(type).Patch()).
# Nothing is written to the game folder or to the mod's log (Log.Init is never called).
#
# Classes whose Prepare() returns false are reported as "skipped" (for example the Coop chat patches when Coop's
# assemblies are not loaded here). Exit code 1 if any class fails.
param(
    [string]$ModuleBin = (Join-Path $PSScriptRoot '..\..\artifacts\module\ScarcityAndSteel\bin\Win64_Shipping_Client'),
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord'
)
$ErrorActionPreference = 'Stop'
$ModuleBin = (Resolve-Path $ModuleBin).Path

$dirs = @($ModuleBin, "$Game\bin\Win64_Shipping_Client") +
        (Get-ChildItem "$Game\Modules\*\bin\Win64_Shipping_Client" -Directory | ForEach-Object { $_.FullName })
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
""
"Patched game methods:"
foreach ($m in $harmony.GetPatchedMethods()) { "  " + $m.DeclaringType.FullName + "." + $m.Name }
""
"$($patchTypes.Count) patch classes: $ok applied, $skipped skipped, $failed failed."
if ($failed -gt 0) { exit 1 }
