# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/release-manifest.ps1 -Zip '<BannerlordCoop-vX.zip>' -Version vX -OutFile src/ScarcityAndSteel.Setup/Payload/coop-vX.sha256
#    or, for TAOM.CoopCompat: ... -Zip '<TAOM-Tools-Source-vY.zip>' -Version vX -Name TAOM.CoopCompat -Folder TAOM-Tools-Source/compat/TAOM.CoopCompat.157/vX -OutFile src/ScarcityAndSteel.Setup/Payload/taom-coopcompat-vX.sha256
#
# Writes the per-file SHA-256 list of a module in a release zip, in the format the setups embed
# (src/ScarcityAndSteel.Setup/Payload): two '#' lines naming the release and the zip's own SHA-256, then
# "<sha256>  <path inside the zip's module folder>" per file, sorted like the existing lists. ASCII, LF line ends.
# Reads the zip only; check the zip against its makers' release first (DEV_GUIDE, "Co-op setup").
param(
    [string]$Zip = '',
    [string]$Version = '',
    [string]$Name = 'Bannerlord Coop',
    [string]$Folder = 'Coop',
    [string]$OutFile = ''
)
$ErrorActionPreference = 'Stop'
if (-not $Zip -or -not $Version) { throw 'Give -Zip and -Version (and -OutFile to write the list instead of printing it).' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$path = (Resolve-Path -LiteralPath $Zip).Path
$zipSha = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
$prefix = $Folder.Trim('/') + '/'

$sha = [Security.Cryptography.SHA256]::Create()
$keys = New-Object 'System.Collections.Generic.List[string]'
$lines = New-Object 'System.Collections.Generic.List[string]'
$archive = [IO.Compression.ZipFile]::OpenRead($path)
try {
    foreach ($entry in $archive.Entries) {
        $file = $entry.FullName.Replace('\', '/')
        if (-not $file.StartsWith($prefix, [StringComparison]::Ordinal) -or $file.EndsWith('/')) { continue }
        $stream = $entry.Open()
        try { $hash = -join ($sha.ComputeHash($stream) | ForEach-Object { $_.ToString('x2') }) } finally { $stream.Dispose() }
        $relative = $file.Substring($prefix.Length)
        $keys.Add($relative.ToLowerInvariant())
        $lines.Add("$hash  $relative")
    }
} finally {
    $archive.Dispose()
}
if ($lines.Count -eq 0) { throw "No files under $prefix in $path." }
$keyArray = $keys.ToArray()
$lineArray = $lines.ToArray()
[Array]::Sort($keyArray, $lineArray, [StringComparer]::Ordinal)

$text = "# $Name $Version, files of the $($prefix.TrimEnd('/')) folder in $(Split-Path -Leaf $path) (sha256 $zipSha).`n" +
        "# Format: sha256, two spaces, path inside the $(Split-Path -Leaf $prefix.TrimEnd('/')) folder.`n" +
        (($lineArray -join "`n") + "`n")
if ($OutFile) {
    $full = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutFile)
    [IO.File]::WriteAllText($full, $text, (New-Object Text.UTF8Encoding $false))
    "$($lineArray.Length) files, zip sha256 $zipSha, written to $full"
} else {
    $text.TrimEnd("`n")
}
