<#
.SYNOPSIS
  Copies the staged module (artifacts\module\ScarcityAndSteel) into the game's Modules folder for local testing,
  or removes that test copy again.

.DESCRIPTION
  The test copy carries a marker file (.sns-dev-deploy). The script refuses to overwrite or delete a
  ScarcityAndSteel folder without that marker, or the .sns-setup marker that ScarcityAndSteel-Setup.exe leaves, so a
  hand-installed copy is never clobbered.
  Remove the test copy once you subscribe to the Workshop item: two modules with the same Id confuse the launcher.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\deploy.ps1            # build first, then deploy
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\deploy.ps1 -Remove    # delete the test copy
#>
param(
    [string]$GameFolder = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord',
    [switch]$Remove
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$stage = Join-Path $root 'artifacts\module\ScarcityAndSteel'
$target = Join-Path $GameFolder 'Modules\ScarcityAndSteel'
$marker = Join-Path $target '.sns-dev-deploy'

if (-not (Test-Path (Join-Path $GameFolder 'bin\Win64_Shipping_Client\Bannerlord.exe'))) {
    throw "Bannerlord not found at '$GameFolder'. Pass -GameFolder."
}

$setupMarker = Join-Path $target '.sns-setup'
if ((Test-Path $target) -and -not (Test-Path $marker) -and -not (Test-Path $setupMarker)) {
    throw "'$target' exists but was not created by this script or by ScarcityAndSteel-Setup. Not touching it."
}

if ($Remove) {
    if (Test-Path $target) { Remove-Item -LiteralPath $target -Recurse -Force; "Removed test copy: $target" }
    else { "No test copy at $target" }
    return
}

if (-not (Test-Path (Join-Path $stage 'SubModule.xml'))) {
    throw "Nothing staged at '$stage'. Run: dotnet build ScarcityAndSteel.sln -c Release"
}

if (Test-Path $target) { Remove-Item -LiteralPath $target -Recurse -Force }
Copy-Item -LiteralPath $stage -Destination $target -Recurse
Set-Content -LiteralPath $marker -Value "Test copy deployed by tools\deploy.ps1 on $(Get-Date -Format s). Delete with tools\deploy.ps1 -Remove." -Encoding UTF8
"Deployed $stage -> $target"
