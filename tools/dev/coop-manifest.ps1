# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/coop-manifest.ps1 -Zip '<BannerlordCoop-vX.zip>' -Version vX -OutFile src/ScarcityAndSteel.Setup/Payload/coop-vX.sha256
#
# Writes the per-file SHA-256 list of a Bannerlord Coop release zip in the format ScarcityAndSteel-Setup embeds
# (src/ScarcityAndSteel.Setup/Payload): two '#' lines naming the release and the zip's own SHA-256, then
# "<sha256>  <path inside the zip's Coop folder>" per file, sorted like the existing list. ASCII, LF line ends.
# Reads the zip only; check the zip against the Coop team's release first (DEV_GUIDE, "Co-op setup").
param(
    [string]$Zip = '',
    [string]$Version = '',
    [string]$OutFile = ''
)
$ErrorActionPreference = 'Stop'
if (-not $Zip -or -not $Version) { throw 'Give -Zip and -Version (and -OutFile to write the list instead of printing it).' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$path = (Resolve-Path -LiteralPath $Zip).Path
$zipSha = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()

$sha = [Security.Cryptography.SHA256]::Create()
$keys = New-Object 'System.Collections.Generic.List[string]'
$lines = New-Object 'System.Collections.Generic.List[string]'
$archive = [IO.Compression.ZipFile]::OpenRead($path)
try {
    foreach ($entry in $archive.Entries) {
        $name = $entry.FullName.Replace('\', '/')
        if (-not $name.StartsWith('Coop/', [StringComparison]::Ordinal) -or $name.EndsWith('/')) { continue }
        $stream = $entry.Open()
        try { $hash = -join ($sha.ComputeHash($stream) | ForEach-Object { $_.ToString('x2') }) } finally { $stream.Dispose() }
        $relative = $name.Substring(5)
        $keys.Add($relative.ToLowerInvariant())
        $lines.Add("$hash  $relative")
    }
} finally {
    $archive.Dispose()
}
if ($lines.Count -eq 0) { throw "No files under Coop/ in $path." }
$keyArray = $keys.ToArray()
$lineArray = $lines.ToArray()
[Array]::Sort($keyArray, $lineArray, [StringComparer]::Ordinal)

$text = "# Bannerlord Coop $Version, files of the Coop folder in $(Split-Path -Leaf $path) (sha256 $zipSha).`n" +
        "# Format: sha256, two spaces, path inside the Coop folder.`n" +
        (($lineArray -join "`n") + "`n")
if ($OutFile) {
    $full = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutFile)
    [IO.File]::WriteAllText($full, $text, (New-Object Text.UTF8Encoding $false))
    "$($lineArray.Length) files, zip sha256 $zipSha, written to $full"
} else {
    $text.TrimEnd("`n")
}
