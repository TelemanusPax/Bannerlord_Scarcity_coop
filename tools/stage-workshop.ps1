<#
.SYNOPSIS
  Stages the Steam Workshop upload for TaleWorlds' uploader (TaleWorlds.MountAndBlade.SteamWorkshop.exe):
  checks the built module, then writes workshop\WorkshopCreate.xml (first upload) and workshop\WorkshopUpdate.xml
  (later updates) with the description from workshop\description.bbcode.

.DESCRIPTION
  Build first (dotnet build ScarcityAndSteel.sln -c Release); the build stages the module to
  artifacts\module\ScarcityAndSteel. See UPLOAD.md for the upload itself.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\stage-workshop.ps1
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\stage-workshop.ps1 -ItemId 1234567890 -ChangeNotes "Fixes"
#>
param(
    [string]$ItemId = '',
    [string]$ChangeNotes = 'Update.',
    [ValidateSet('Public', 'FriendsOnly', 'Private')]
    [string]$Visibility = 'FriendsOnly',
    [string]$GameVersionTag = 'v1.5.7'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$module = Join-Path $root 'artifacts\module\ScarcityAndSteel'
$workshop = Join-Path $root 'workshop'
$image = Join-Path $workshop 'preview.png'
$descriptionFile = Join-Path $workshop 'description.bbcode'
$maxDescription = 8000   # Steam's limit for a Workshop item description
$maxImageBytes = 1MB     # TaleWorlds' uploader limit for the preview image

function Assert-File([string]$path, [string]$what) {
    if (-not (Test-Path $path)) { throw "$what not found: $path" }
}

Assert-File (Join-Path $module 'SubModule.xml') 'Built module (run dotnet build ScarcityAndSteel.sln -c Release)'
foreach ($dll in 'ScarcityAndSteel.dll', 'ScarcityAndSteel.Core.dll', '0Harmony.dll') {
    Assert-File (Join-Path $module "bin\Win64_Shipping_Client\$dll") $dll
}
if (Test-Path (Join-Path $module '.sns-dev-deploy')) { throw 'The staged module contains the dev-deploy marker; rebuild it.' }
Assert-File $image 'Preview image'
$imageBytes = (Get-Item $image).Length
if ($imageBytes -ge $maxImageBytes) { throw "Preview image is $imageBytes bytes; the uploader needs less than 1 MB." }
Assert-File $descriptionFile 'Workshop description'

$description = [IO.File]::ReadAllText($descriptionFile).Replace("`r`n", "`n").Trim()
if ($description.Length -gt $maxDescription) {
    throw "Description is $($description.Length) characters; Steam allows $maxDescription."
}

# Attribute values: escape markup characters and keep line breaks as character references (a parser turns literal
# line breaks inside attributes into spaces).
function ConvertTo-XmlAttribute([string]$value) {
    [Security.SecurityElement]::Escape($value).Replace("`n", '&#10;')
}

$tags = @('Partial Conversion', 'Native', 'Singleplayer', $GameVersionTag)
$tagXml = ($tags | ForEach-Object { "            <Tag Value=`"$(ConvertTo-XmlAttribute $_)`"/>" }) -join "`n"
$moduleValue = ConvertTo-XmlAttribute $module
$imageValue = ConvertTo-XmlAttribute $image

$create = @"
<?xml version="1.0" encoding="utf-8"?>
<Tasks>
    <CreateItem/>
    <UpdateItem>
        <ModuleFolder Value="$moduleValue"/>
        <ItemDescription Value="$(ConvertTo-XmlAttribute $description)"/>
        <Tags>
$tagXml
        </Tags>
        <Image Value="$imageValue"/>
        <Visibility Value="$Visibility"/>
    </UpdateItem>
</Tasks>
"@

$itemValue = if ($ItemId) { ConvertTo-XmlAttribute $ItemId } else { 'PUT-THE-ITEM-ID-HERE' }
$update = @"
<?xml version="1.0" encoding="utf-8"?>
<Tasks>
    <GetItem>
        <ItemId Value="$itemValue"/>
    </GetItem>
    <UpdateItem>
        <ModuleFolder Value="$moduleValue"/>
        <ChangeNotes Value="$(ConvertTo-XmlAttribute $ChangeNotes)"/>
        <Tags>
$tagXml
        </Tags>
    </UpdateItem>
</Tasks>
"@

$utf8 = New-Object Text.UTF8Encoding($false)
$createPath = Join-Path $workshop 'WorkshopCreate.xml'
$updatePath = Join-Path $workshop 'WorkshopUpdate.xml'
[IO.File]::WriteAllText($createPath, $create.Replace("`r`n", "`n"), $utf8)
[IO.File]::WriteAllText($updatePath, $update.Replace("`r`n", "`n"), $utf8)

# Both files must parse, and the description must survive the round trip unchanged.
foreach ($path in $createPath, $updatePath) { [xml](Get-Content -Raw $path) | Out-Null }
$roundTrip = ([xml](Get-Content -Raw $createPath)).Tasks.UpdateItem.ItemDescription.Value
if ($roundTrip -ne $description) { throw 'The description did not survive XML escaping unchanged.' }

"Staged:"
"  $createPath  (first upload, visibility $Visibility)"
"  $updatePath  (updates; item id: $(if ($ItemId) { $ItemId } else { 'not set yet' }))"
"  module $module"
"  image $image ($imageBytes bytes), description $($description.Length)/$maxDescription characters"
"  tags: $($tags -join ', ')"
