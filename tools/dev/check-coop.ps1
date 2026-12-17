# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/check-coop.ps1 -CoopBin '<Coop>\bin\Win64_Shipping_Client'
#
# Checks the staged module against a Bannerlord Coop build without launching the game (for example a new Coop release
# unpacked into a scratch folder, or the Steam Workshop copy, steamapps\workshop\content\261550\3770450698):
#   1. Coop's version and game dependencies, and whether its 0Harmony is the same build as ours (DECISIONS P5);
#   2. every Coop member the mod looks up by reflection: chat (players, messages, server router, client service,
#      chat box), the recruitment purchase, the forced volunteers' outcome, Hero.IsPlayerHero, the player registry, the option that lets
#      wounded players fight, the session container, the server flag,
#      the list of connected players (that it still can be read as a list: v0.1.9 changed its shape) and save-and-stop;
#   3. the session check (DECISIONS CO3): no session reads false, Coop's SetContainer true, Clear false; and whether the mod
#      sees a connection in Coop's real list of players (its ConnectionCollection in such a session: none, then one); and
#      whether it finds the party behind one of Coop's own ids in Coop's real list of objects (CO32: the hold gets
#      "PartyBase_x" for the party x; Coop's list also takes the short form, and knows nobody by another party's id);
#   4. the game methods both patch, from Coop's [HarmonyPatch] attributes and its computed targets, and whether a prefix of
#      ours that can skip the original sits on one of them (that would also skip Coop's sync code there). "Ours" includes
#      the built-in RTS Camera and Command System, whose patches are applied by hand (rts-patches.ps1).
# It loads Coop's assemblies, calls its patch classes' TargetMethod(s) lookups and fills those lists, nothing else. Nothing is
# written to the game folder or the mod's log. Exit code 1 if a lookup is missing, the session check misreads, or a
# skipping prefix of ours shares a method with Coop.
# No [Parameter(Mandatory)] here: Windows PowerShell 5.1 leaves $PSScriptRoot empty in the defaults of such a script.
param(
    [string]$CoopBin = '',
    [string]$ModuleBin = (Join-Path $PSScriptRoot '..\..\artifacts\module\ScarcityAndSteel\bin\Win64_Shipping_Client'),
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord'
)
$ErrorActionPreference = 'Stop'
if (-not $CoopBin) { throw "Pass -CoopBin: Coop's bin\Win64_Shipping_Client folder." }
$ModuleBin = (Resolve-Path $ModuleBin).Path
$CoopBin = (Resolve-Path $CoopBin).Path
$problems = New-Object System.Collections.Generic.List[string]

# Resolve assemblies from our module, the game, its modules and, last, Coop (so the game's DLLs and our 0Harmony win).
$dirs = @($ModuleBin, (Join-Path $Game 'bin\Win64_Shipping_Client')) +
    @(Get-ChildItem (Join-Path $Game 'Modules\*\bin\Win64_Shipping_Client') -Directory | ForEach-Object FullName) + @($CoopBin)
$script:index = @{}
foreach ($d in $dirs) {
    Get-ChildItem $d -Filter *.dll | ForEach-Object { if (-not $script:index.ContainsKey($_.BaseName)) { $script:index[$_.BaseName] = $_.FullName } }
}
[AppDomain]::CurrentDomain.add_AssemblyResolve({
    param($sender, $e)
    $n = (New-Object Reflection.AssemblyName($e.Name)).Name
    if ($script:index.ContainsKey($n)) { return [Reflection.Assembly]::LoadFrom($script:index[$n]) }
    return $null
})

# ---------------------------------------------------------------- 1. versions
$coopXml = Join-Path $CoopBin '..\..\SubModule.xml'
if (Test-Path $coopXml) {
    $x = [xml](Get-Content $coopXml)
    $deps = @($x.Module.DependedModules.DependedModule | ForEach-Object { $_.Id + ' ' + $_.DependentVersion }) -join ', '
    "Coop $($x.Module.Version.value), depends on: $deps"
}
$ourHarmony = Join-Path $ModuleBin '0Harmony.dll'
$coopHarmony = Join-Path $CoopBin '0Harmony.dll'
if (Test-Path $coopHarmony) {
    $a = [Reflection.AssemblyName]::GetAssemblyName($ourHarmony).FullName + ' ' + (Get-Item $ourHarmony).VersionInfo.ProductVersion
    $b = [Reflection.AssemblyName]::GetAssemblyName($coopHarmony).FullName + ' ' + (Get-Item $coopHarmony).VersionInfo.ProductVersion
    if ($a -eq $b) { "0Harmony: the same build as ours ($a)" }
    else { $problems.Add("0Harmony differs: ours $a, Coop's $b"); "0Harmony DIFFERS: ours $a; Coop's $b" }
}

[Reflection.Assembly]::LoadFrom($ourHarmony) | Out-Null
$modAsm = [Reflection.Assembly]::LoadFrom((Join-Path $ModuleBin 'ScarcityAndSteel.dll'))
$coopAsms = @()
foreach ($name in 'Common', 'GameInterface', 'Coop.Core', 'Coop', 'Missions', 'Coop.Naval', 'Missions.Naval') {
    $p = Join-Path $CoopBin "$name.dll"
    if (Test-Path $p) { $coopAsms += [Reflection.Assembly]::LoadFrom($p) }
}
if ($coopAsms.Count -eq 0) { throw "No Coop assemblies (Common.dll, GameInterface.dll, Coop.Core.dll, Coop.dll) in $CoopBin." }
$st = [Reflection.BindingFlags]'NonPublic,Public,Static'
$role = $modAsm.GetType('ScarcityAndSteel.Infrastructure.NetworkRole', $true)
$role.GetMethod('Refresh').Invoke($null, @()) | Out-Null
"As at module load: CoopEnabled " + $role.GetProperty('CoopEnabled').GetValue($null) + ", CoopActive " +
    $role.GetProperty('CoopActive').GetValue($null) + ", log file ScarcityAndSteel_" + $role.GetProperty('LogName').GetValue($null) + ".log"

# ---------------------------------------------------------------- 2. lookups
function Get-NullMembers($type, [string[]]$only) {
    $nulls = @()
    foreach ($f in $type.GetFields($st)) {
        $t = $f.FieldType
        if (-not ([Reflection.MemberInfo].IsAssignableFrom($t) -or [Delegate].IsAssignableFrom($t)) -or $f.IsLiteral -or $f.IsInitOnly) { continue }
        if ($only -and ($only -notcontains $f.Name)) { continue }
        if ($null -eq $f.GetValue($null)) { $nulls += $f.Name }
    }
    return $nulls
}
function Report([string]$what, [bool]$ok, [string]$detail) {
    if ($ok) { "  ok       $what" } else { $problems.Add("$what $detail"); "  MISSING  $what $detail" }
}
""
"Coop members the mod looks up:"
$chat = $modAsm.GetType('ScarcityAndSteel.Features.Recruitment.CoopChat', $true)
foreach ($g in 'Players', 'Messages', 'Server', 'Client', 'ChatBox') {
    Report "chat: $g" ([bool]$chat.GetMethod($g, $st).Invoke($null, @())) ''
}
$nulls = @(Get-NullMembers $chat)
Report 'chat: every member' ($nulls.Count -eq 0) ($nulls -join ', ')
$fee = $modAsm.GetType('ScarcityAndSteel.Features.Recruitment.CoopRecruitFeePatch', $true)
$fee.GetMethod('Resolve', $st).Invoke($null, @()) | Out-Null
$nulls = @(Get-NullMembers $fee @('_target', '_objectManager', '_tryGetObject', '_sellerId', '_troopId', '_slotIndex'))
Report 'recruitment purchase (TroopRosterInterface.HandleOnRecruitmentDone and its cart)' ($nulls.Count -eq 0) ($nulls -join ', ')
$forced = $modAsm.GetType('ScarcityAndSteel.Features.Recruitment.CoopForcedRecruitsPatch', $true)
$forced.GetMethod('Resolve', $st).Invoke($null, @()) | Out-Null
$nulls = @(Get-NullMembers $forced @('_target', '_compute'))
Report 'forced volunteers (VillageHostileActionInterface.ApplyForceVolunteersOutcome and ComputeVolunteerCount)' ($nulls.Count -eq 0) ($nulls -join ', ')
$rph = $modAsm.GetType('ScarcityAndSteel.Features.Recruitment.PlayerHeroes', $true)
Report 'HeroExtensions.IsPlayerHero (recruiting rights)' ($null -ne $rph.GetMethod('Resolve', $st).Invoke($null, @())) ''
$blw = $modAsm.GetType('ScarcityAndSteel.Features.Coop.BattleListWatch', $true)
Report 'ModConfigProvider.ModOptions.PlayerWoundedBattleEntry (battle lists, CO46)' ($null -ne $blw.GetMethod('WoundedPlayersFight', $st).Invoke($null, @())) ''
$sph = $modAsm.GetType('ScarcityAndSteel.Features.Skills.PlayerHeroes', $true)
Report 'PlayerManager.TryGetControlledObjectInfo (skills)' ($null -ne $sph.GetMethod('CoopLookup', $st).Invoke($null, @())) ''
$cds = $modAsm.GetType('ScarcityAndSteel.Features.Coop.CoopDialogState', $true)
Report 'PlayerPartyInteractionDialogState.HasActiveState / Phase (march together)' ([bool]$cds.GetProperty('Found', $st).GetValue($null)) ''
$tpn = $modAsm.GetType('ScarcityAndSteel.Features.Towns.CoopTournamentPrizeNamePatch', $true)
Report 'TournamentUIController.GetPreparationPrizeName (three tournament prizes)' ($null -ne $tpn.GetMethod('Resolve', $st).Invoke($null, @())) ''
$csh = $modAsm.GetType('ScarcityAndSteel.Features.Coop.CoopSiegeHoldPatch', $true)
$csh.GetMethod('Resolve', $st).Invoke($null, @()) | Out-Null
$nulls = @(Get-NullMembers $csh @('_target', '_objects', '_tryGetParty'))
Report 'ConversationPartyHold.TryEngage (co-op sieges: besiegers not held for players inside)' ($nulls.Count -eq 0) ($nulls -join ', ')
$found = 'not read'
try {
    # Coop knows a party by an id of its own, so the lookup is tried on its real object list, with one party in it.
    $gia = $coopAsms | Where-Object { $_.GetName().Name -eq 'GameInterface' } | Select-Object -First 1
    $inst = [Reflection.BindingFlags]'Public,NonPublic,Instance'
    $objects = $gia.GetType('GameInterface.Services.ObjectManager.ObjectManager', $true).GetConstructors()[0].Invoke(@($null))
    $tracker = $gia.GetType('GameInterface.Services.MapEvents.ConversationPartyTracker', $true).GetConstructors()[0].Invoke(@($objects))
    $blank = [Runtime.Serialization.FormatterServices]
    $partyBase = [AppDomain]::CurrentDomain.Load('TaleWorlds.CampaignSystem').GetType('TaleWorlds.CampaignSystem.Party.PartyBase', $true)
    $mobile = $blank::GetUninitializedObject($partyBase.GetProperty('MobileParty').PropertyType)
    $base = $blank::GetUninitializedObject($partyBase)
    $partyBase.GetField('<MobileParty>k__BackingField', $inst).SetValue($base, $mobile)
    $added = $objects.GetType().GetMethod('AddExisting', [Type[]]@([string], [object])).Invoke($objects, @('PartyBase_player_1', $base))
    $partyOf = $csh.GetMethod('PartyOf', $st)
    $right = [object]::ReferenceEquals($partyOf.Invoke($null, @($tracker, 'PartyBase_player_1')), $mobile)
    $short = [object]::ReferenceEquals($partyOf.Invoke($null, @($tracker, 'player_1')), $mobile)
    $other = $null -ne $partyOf.Invoke($null, @($tracker, 'PartyBase_player_2'))
    $found = "added $added, found $right, by the short id $short, by another id $other"
}
catch { $found = "failed: $($_.Exception.GetBaseException().Message)" }
Report "the party behind Coop's own id, in Coop's real list of objects ($found)" ($found -eq 'added True, found True, by the short id True, by another id False') ''
$hid = $null
try {
    $gim = ($coopAsms | Where-Object { $_.GetName().Name -eq 'GameInterface' } | Select-Object -First 1).GetType('GameInterface.GameInterfaceModule', $false)
    if ($gim) { $hid = $gim.GetField('HarmonyId', $st).GetRawConstantValue() }
} catch { $hid = "unreadable: $($_.Exception.GetBaseException().Message)" }
$ourId = $modAsm.GetType('ScarcityAndSteel.Features.Coop.CoopSiege', $true).GetField('CoopHarmonyId', $st).GetRawConstantValue()
Report "Coop's Harmony id is $ourId (co-op sieges: break-in during an assault)" ($hid -eq $ourId) "(Coop's is '$hid')"
$srv = $modAsm.GetType('ScarcityAndSteel.Features.Coop.CoopServer', $true)
Report "Coop's list of connected players, readable (the server closes after the host)" (-not $srv.GetProperty('SessionListMissing', $st).GetValue($null)) ''
$nulls = @(Get-NullMembers $srv @('_getCoordinator', '_schedule', '_cancel', '_describe', '_phase'))
Report "Coop's save-and-stop, IServerShutdownCoordinator (the server closes after the host)" ($nulls.Count -eq 0) ($nulls -join ', ')
$isServer = $role.GetMethod('FindCoopIsServer', $st).Invoke($null, @())
Report 'Common.ModInformation.IsServer (server flag)' ($null -ne $isServer) ''
$session = $role.GetMethod('FindCoopSession', $st).Invoke($null, @())
Report 'ContainerProvider.TryGetContainer (session check)' ($null -ne $session) ''

# ---------------------------------------------------------------- 3. session check
if ($session) {
    $gi = $coopAsms | Where-Object { $_.GetName().Name -eq 'GameInterface' } | Select-Object -First 1
    $cp = $gi.GetType('GameInterface.ContainerProvider', $true)
    $autofac = [Reflection.Assembly]::LoadFrom((Join-Path $CoopBin 'Autofac.dll'))
    $builderType = $autofac.GetType('Autofac.ContainerBuilder', $true)
    $optionsType = $autofac.GetType('Autofac.Builder.ContainerBuildOptions', $true)
    $container = $builderType.GetMethod('Build', [Type[]]@($optionsType)).Invoke([Activator]::CreateInstance($builderType), @([Enum]::ToObject($optionsType, 0)))
    $before = $session.Invoke()
    $cp.GetMethod('SetContainer').Invoke($null, @($container)) | Out-Null
    $during = $session.Invoke()
    $cp.GetMethod('Clear').Invoke($null, @()) | Out-Null
    $after = $session.Invoke()
    Report "session check reads false / true / false (read $before / $during / $after)" ((-not $before) -and $during -and (-not $after)) ''

    # A lookup by name can't tell that a type changed its shape (v0.1.9 did this to the list of players), so the list is used.
    $read = 'not read'
    try {
        $core = $coopAsms | Where-Object { $_.GetName().Name -eq 'Coop.Core' } | Select-Object -First 1
        $listType = $core.GetType('Coop.Core.Server.Connections.ConnectionCollection', $true)
        $broker = [Activator]::CreateInstance(($coopAsms | Where-Object { $_.GetName().Name -eq 'Common' } | Select-Object -First 1).GetType('Common.Messaging.MessageBroker', $true), $true)
        $list = $listType.GetConstructors()[0].Invoke(@($broker, $null))
        $states = $listType.GetProperty('ConnectionStates').GetValue($list)
        $peerType = $states.GetType().GetGenericArguments()[0]
        $peer = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($peerType)
        [Net.IPEndPoint].GetField('m_Address', [Reflection.BindingFlags]'NonPublic,Instance').SetValue($peer, [Net.IPAddress]::Loopback)
        $builder = [Activator]::CreateInstance($builderType)
        $register = $autofac.GetType('Autofac.RegistrationExtensions', $true).GetMethods() | Where-Object { $_.Name -eq 'RegisterInstance' } | Select-Object -First 1
        $registration = $register.MakeGenericMethod($listType).Invoke($null, @($builder, $list))
        $as = $registration.GetType().GetMethods() | Where-Object { $_.Name -eq 'As' -and -not $_.IsGenericMethod -and $_.GetParameters()[0].ParameterType -eq [Type[]] } | Select-Object -First 1
        $as.Invoke($registration, (, [Type[]]@($core.GetType('Coop.Core.Server.Connections.IConnectionCollection', $true)))) | Out-Null
        $cp.GetMethod('SetContainer').Invoke($null, @($builderType.GetMethod('Build', [Type[]]@($optionsType)).Invoke($builder, @([Enum]::ToObject($optionsType, 0))))) | Out-Null
        $anyone = $srv.GetMethod('AnyoneConnected', $st)
        $none = $anyone.Invoke($null, @())
        $states.GetType().GetMethod('TryAdd').Invoke($states, @($peer, $null)) | Out-Null
        $one = $anyone.Invoke($null, @())
        $read = "read $none / $one"
    }
    catch { $read = "read failed: $($_.Exception.GetBaseException().Message)" }
    finally { $cp.GetMethod('Clear').Invoke($null, @()) | Out-Null }
    Report "the mod sees nobody, then somebody in Coop's list of players ($read)" ($read -eq 'read False / True') ''
}

# ---------------------------------------------------------------- 4. methods both patch
$harmony = New-Object HarmonyLib.Harmony('check.scarcityandsteel')
$patchAttr = [HarmonyLib.HarmonyPatch]
try { $types = $modAsm.GetTypes() } catch [Reflection.ReflectionTypeLoadException] { $types = $_.Exception.Types | Where-Object { $_ } }
$applied = 0; $failed = 0; $skipped = @()
foreach ($t in $types | Where-Object { $_.IsClass -and -not $_.ContainsGenericParameters -and $_.IsDefined($patchAttr, $false) }) {
    try {
        $replaced = $harmony.CreateClassProcessor($t).Patch()   # an empty list when the class's Prepare() says no
        if ($replaced -and $replaced.Count -gt 0) { $applied++ } else { $skipped += $t.Name }
    }
    catch { $failed++; $problems.Add("our patch class $($t.FullName) failed: $($_.Exception.GetBaseException().Message)") }
}
""
"Our patch classes: $applied applied, $failed failed, $($skipped.Count) skipped by their Prepare()" + $(if ($skipped.Count) { ': ' + ($skipped -join ', ') } else { '' }) + '.'
. (Join-Path $PSScriptRoot 'rts-patches.ps1')
$rts = Invoke-RtsPatches -Harmony $harmony -ModuleBin $ModuleBin -Game $Game -CoopLoaded
"RTS Camera and Command System patch classes: $($rts.Applied) applied, $($rts.Failed) failed, $($rts.Skipped) skipped" +
    " (The Old Realms only, War Sails missing, or left out with Coop loaded)."
foreach ($line in $rts.Lines | Where-Object { $_ -like 'FAIL*' }) { $problems.Add("RTS: " + $line.Substring(6)) }
$owners = @('check.scarcityandsteel') + $script:RtsOwnHarmonyIds
$ours = @{}
foreach ($m in [HarmonyLib.Harmony]::GetAllPatchedMethods()) {
    $info = [HarmonyLib.Harmony]::GetPatchInfo($m)
    if (-not ($info.Owners | Where-Object { $owners -contains $_ })) { continue }
    $skips = @($info.Prefixes | Where-Object { $owners -contains $_.owner -and $_.PatchMethod.ReturnType -eq [bool] })
    $ours[$m.DeclaringType.FullName + '.' + $m.Name] = @{ Skips = ($skips | ForEach-Object { $_.PatchMethod.DeclaringType.Name }) }
}

$all = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance,DeclaredOnly'
function Read-Target($attrs) {
    $r = @{ Type = $null; Method = $null; Kind = $null }
    foreach ($a in $attrs) {
        if ($a.AttributeType.FullName -ne 'HarmonyLib.HarmonyPatch') { continue }
        foreach ($arg in $a.ConstructorArguments) {
            if ($arg.Value -is [Type]) { $r.Type = $arg.Value }
            elseif ($arg.Value -is [string]) { $r.Method = $arg.Value }
            elseif ($arg.ArgumentType.FullName -eq 'HarmonyLib.MethodType') { $r.Kind = [int]$arg.Value }
        }
    }
    return $r
}
$coopTargets = @{}
$namedSet = New-Object 'System.Collections.Generic.HashSet[string]'
$computedSet = New-Object 'System.Collections.Generic.HashSet[string]'
function Add-CoopTarget([string]$key, [string]$what, [bool]$computed) {
    if ($computed) { [void]$computedSet.Add($key) } else { [void]$namedSet.Add($key) }
    if (-not $coopTargets.ContainsKey($key)) { $coopTargets[$key] = New-Object System.Collections.Generic.List[string] }
    $coopTargets[$key].Add($what)
}
$computedFailed = 0
$unnamed = 0
foreach ($asm in $coopAsms) {
    try { $ctypes = $asm.GetTypes() } catch [Reflection.ReflectionTypeLoadException] { $ctypes = $_.Exception.Types | Where-Object { $_ } }
    foreach ($t in $ctypes) {
        $classAttrs = $null
        try { $classAttrs = [Reflection.CustomAttributeData]::GetCustomAttributes($t) } catch { continue }
        if (-not ($classAttrs | Where-Object { $_.AttributeType.FullName -eq 'HarmonyLib.HarmonyPatch' })) { continue }
        $methods = @(); try { $methods = $t.GetMethods($all) } catch { }
        $computed = @($methods | Where-Object { ($_.Name -eq 'TargetMethod' -or $_.Name -eq 'TargetMethods') -and $_.IsStatic -and $_.GetParameters().Count -eq 0 })
        if ($computed.Count) {
            try { foreach ($m in @($computed[0].Invoke($null, @()))) { if ($m) { Add-CoopTarget ($m.DeclaringType.FullName + '.' + $m.Name) ("computed (" + $t.Name + ")") $true } } }
            catch { $computedFailed++ }
            continue
        }
        $cls = Read-Target $classAttrs
        foreach ($m in $methods) {
            $mAttrs = @(); try { $mAttrs = [Reflection.CustomAttributeData]::GetCustomAttributes($m) } catch { }
            $kindAttr = @($mAttrs | Where-Object { $_.AttributeType.FullName -match '^HarmonyLib\.Harmony(Prefix|Postfix|Transpiler|Finalizer)$' })
            if (-not (('Prefix', 'Postfix', 'Transpiler', 'Finalizer') -contains $m.Name) -and $kindAttr.Count -eq 0) { continue }
            $mp = Read-Target $mAttrs
            $type = if ($mp.Type) { $mp.Type } else { $cls.Type }
            $method = if ($mp.Method) { $mp.Method } else { $cls.Method }
            $kind = if ($null -ne $mp.Kind) { $mp.Kind } else { $cls.Kind }
            if (-not $type) { continue }
            if ($kind -eq 1) { $method = 'get_' + $method } elseif ($kind -eq 2) { $method = 'set_' + $method } elseif ($kind -eq 3) { $method = '.ctor' }
            if (-not $method) { $unnamed++; continue }
            $patchKind = if ($kindAttr.Count) { $kindAttr[0].AttributeType.Name -replace '^Harmony', '' -replace 'Attribute$', '' } else { $m.Name }
            Add-CoopTarget ($type.FullName + '.' + $method) ("$patchKind (" + $t.Name + ")") $false
        }
    }
}
""
"Coop patches $($coopTargets.Count) game methods: $($namedSet.Count) named in its [HarmonyPatch] attributes, $($computedSet.Count) computed" +
    " by its TargetMethod(s) ($computedFailed lookup(s) failed, $unnamed patch method(s) without a method name skipped)."
"Game methods both patch:"
$shared = 0
foreach ($key in ($ours.Keys | Sort-Object)) {
    if (-not $coopTargets.ContainsKey($key)) { continue }
    $shared++
    $skip = $ours[$key].Skips
    "  $key"
    "      Coop: " + (($coopTargets[$key] | Sort-Object -Unique) -join '; ')
    if ($skip) {
        $problems.Add("a prefix of ours can skip $key, which Coop also patches")
        "      OURS CAN SKIP IT: " + ($skip -join ', ')
    }
}
if ($shared -eq 0) { "  none" }
""
if ($problems.Count -eq 0) { "RESULT PASS: every lookup found, the session check reads right, $applied patch classes applied, no prefix of ours can skip a method Coop patches ($shared shared)." }
else { "RESULT FAIL:"; $problems | ForEach-Object { "  $_" }; exit 1 }
