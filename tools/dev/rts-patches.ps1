# Dot-sourced by check-patches.ps1 and check-coop.ps1 (DECISIONS RT1).
#
# The built-in RTS Camera and Command System apply their Harmony patches by hand, not with [HarmonyPatch] classes: their
# submodules call each patch class's static Patch(Harmony) method at start, and the command system's logic calls
# Patch_MovementOrder.Patch() (its own Harmony instance) at the first battle. Invoke-RtsPatches reads those calls from
# the two submodules' source, so the list is always the one the game runs, and makes them on the check's Harmony instance
# in this throwaway PowerShell process: the checks then see the game methods RTS Camera patches too.
#
# Skipped on purpose: the patches for The Old Realms (RTSCamera.Patch.TOR_fix, applied only with TOR_Core installed), the
# War Sails ones when the game has no NavalDLC, and with -CoopLoaded the calls the submodule makes only without Coop
# (lines with "!RtsHost.CoopLoaded", DECISIONS RT6).

# Harmony ids whose patches count as ours besides the check's own instance.
$script:RtsOwnHarmonyIds = @('RTSCommandPatchMovementOrder')

$script:RtsSubModules = @(
    @{ Asm = 'ScarcityAndSteel.RtsCamera'; Source = 'src\ScarcityAndSteel.Rts\RTSCamera\src\RTSCameraSubModule.cs' },
    @{ Asm = 'ScarcityAndSteel.RtsCommand'; Source = 'src\ScarcityAndSteel.Rts\RTSCamera.CommandSystem\src\CommandSystemSubModule.cs' }
)

function Invoke-RtsPatches {
    param([Parameter(Mandatory = $true)] $Harmony, [Parameter(Mandatory = $true)][string]$ModuleBin, [string]$Game, [switch]$CoopLoaded)
    $result = [pscustomobject]@{ Applied = 0; Failed = 0; Skipped = 0; Lines = New-Object System.Collections.Generic.List[string] }
    $repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
    $navalBin = if ($Game) { Join-Path $Game 'Modules\NavalDLC\bin\Win64_Shipping_Client' } else { '' }
    $naval = $navalBin -and (Test-Path (Join-Path $navalBin 'NavalDLC.dll'))
    # In the game the War Sails assemblies are loaded before any RTS patch; some patches look their targets up by name.
    if ($naval) { Get-ChildItem $navalBin -Filter 'NavalDLC*.dll' | ForEach-Object { try { [Reflection.Assembly]::LoadFrom($_.FullName) | Out-Null } catch { } } }
    $h = if ($Harmony -is [System.Management.Automation.PSObject]) { $Harmony.psobject.BaseObject } else { $Harmony }
    $harmonyType = $h.GetType()
    $static = [Reflection.BindingFlags]'Public,Static'
    foreach ($sub in $script:RtsSubModules) {
        $path = Join-Path $ModuleBin ($sub.Asm + '.dll')
        $source = Join-Path $repo $sub.Source
        if (-not (Test-Path $path)) { $result.Failed++; $result.Lines.Add("FAIL  $($sub.Asm).dll is missing from $ModuleBin"); continue }
        if (-not (Test-Path $source)) { $result.Failed++; $result.Lines.Add("FAIL  $($sub.Source) is missing"); continue }
        $asm = [Reflection.Assembly]::LoadFrom($path)
        try { $types = $asm.GetTypes() } catch [Reflection.ReflectionTypeLoadException] { $types = $_.Exception.Types | Where-Object { $_ } }
        # Every "X.Patch(_harmony)" call on a line that is not commented out, in the order the submodule makes them.
        $calls = New-Object System.Collections.Generic.List[string]
        foreach ($line in Get-Content $source) {
            if ($line.TrimStart().StartsWith('//')) { continue }
            foreach ($m in [regex]::Matches($line, '\b(\w+)\.Patch\(_harmony\)')) {
                $name = $m.Groups[1].Value
                if ($CoopLoaded -and $line -match '!RtsHost\.CoopLoaded') { $result.Skipped++; $result.Lines.Add("SKIP  $($sub.Asm) $name (left out with Coop loaded)"); continue }
                if (-not $calls.Contains($name)) { $calls.Add($name) }
            }
        }
        if ($sub.Asm -eq 'ScarcityAndSteel.RtsCommand') { $calls.Add('Patch_MovementOrder') }
        foreach ($name in $calls) {
            $candidates = @($types | Where-Object { $_.IsClass -and $_.Name -eq $name })
            $label = "$($sub.Asm) $name"
            if ($candidates.Count -ne 1) { $result.Failed++; $result.Lines.Add("FAIL  ${label}: $($candidates.Count) classes of that name"); continue }
            $t = $candidates[0]
            $label = "$($sub.Asm) $($t.FullName)"
            if ($t.Namespace -match '\.TOR_fix$') { $result.Skipped++; $result.Lines.Add("SKIP  $label (The Old Realms only)"); continue }
            if ($t.Namespace -match '\.Naval$' -and -not $naval) { $result.Skipped++; $result.Lines.Add("SKIP  $label (no War Sails in this game)"); continue }
            $byHarmony = $t.GetMethod('Patch', $static, $null, [Type[]]@($harmonyType), $null)
            $own = $t.GetMethod('Patch', $static, $null, [Type[]]@(), $null)
            try {
                if ($byHarmony) {
                    $callArgs = New-Object object[] 1
                    $callArgs[0] = $h
                    $ok = $byHarmony.Invoke($null, $callArgs)
                }
                elseif ($own) { $ok = $own.Invoke($null, (New-Object object[] 0)) }
                else { throw "no static Patch method" }
                # void Patch methods (CommandBattleBehavior) return nothing; a bool false means the class caught an error.
                if ($ok -eq $false) { $result.Failed++; $result.Lines.Add("FAIL  $label (its Patch returned false: a target was not found)") }
                else { $result.Applied++; $result.Lines.Add("OK    $label") }
            }
            catch {
                $result.Failed++
                $ex = $_.Exception
                while ($ex.InnerException) { $ex = $ex.InnerException }
                $result.Lines.Add("FAIL  ${label}: " + $ex.GetType().Name + ': ' + $ex.Message)
            }
        }
    }
    return $result
}
