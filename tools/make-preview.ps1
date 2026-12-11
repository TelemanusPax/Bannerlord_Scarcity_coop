<#
.SYNOPSIS
  Draws the Steam Workshop preview image (workshop\preview.png, 1280x720, well under Steam's 1 MB limit)
  with System.Drawing. Original artwork: gradients, simple shapes and text only.
#>
param([string]$OutFile = (Join-Path (Split-Path -Parent $PSScriptRoot) 'workshop\preview.png'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$w = 1280; $h = 720
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

# Background: night-steel gradient with a warm horizon glow.
$rect = New-Object System.Drawing.Rectangle 0, 0, $w, $h
$bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 18, 22, 30)), ([System.Drawing.Color]::FromArgb(255, 52, 40, 30)), 90
$g.FillRectangle($bg, $rect)
$glow = New-Object System.Drawing.Drawing2D.GraphicsPath
$glow.AddEllipse(-200, 430, 1680, 600)
$pgb = New-Object System.Drawing.Drawing2D.PathGradientBrush $glow
$pgb.CenterColor = [System.Drawing.Color]::FromArgb(150, 196, 120, 52)
$pgb.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 196, 120, 52))
$g.FillPath($pgb, $glow)

# Distant hills.
$hill = [System.Drawing.Point[]]@(
    (New-Object System.Drawing.Point 0, 600), (New-Object System.Drawing.Point 160, 548), (New-Object System.Drawing.Point 330, 590),
    (New-Object System.Drawing.Point 520, 530), (New-Object System.Drawing.Point 700, 585), (New-Object System.Drawing.Point 900, 540),
    (New-Object System.Drawing.Point 1090, 575), (New-Object System.Drawing.Point 1280, 535), (New-Object System.Drawing.Point 1280, 720),
    (New-Object System.Drawing.Point 0, 720))
$g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 14, 16, 20))), $hill)

# A row of lances on the ridge (simple strokes with pennants).
$shaft = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 10, 12, 15)), 5
$pennant = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 150, 32, 28))
foreach ($x in 1062, 1100, 1138, 1176, 1214) {
    $base = 585 + (($x * 7) % 17)
    $g.DrawLine($shaft, $x, $base, $x + 20, $base - 130)
    $tip = [System.Drawing.PointF[]]@((New-Object System.Drawing.PointF ($x + 18), ($base - 120)), (New-Object System.Drawing.PointF ($x + 52), ($base - 108)), (New-Object System.Drawing.PointF ($x + 16), ($base - 98)))
    $g.FillPolygon($pennant, $tip)
}

# Heater shield emblem.
$shield = New-Object System.Drawing.Drawing2D.GraphicsPath
$shield.AddLine(90, 150, 250, 150)
$shield.AddBezier(250, 150, 252, 300, 210, 360, 170, 400)
$shield.AddBezier(170, 400, 130, 360, 88, 300, 90, 150)
$shield.CloseFigure()
$g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 120, 26, 24))), $shield)
$g.DrawPath((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 205, 180, 120)), 8), $shield)
$chevron = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 205, 180, 120)), 22
$chevron.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Miter
$g.SetClip($shield)
$g.DrawLines($chevron, [System.Drawing.Point[]]@((New-Object System.Drawing.Point 104, 318), (New-Object System.Drawing.Point 170, 228), (New-Object System.Drawing.Point 236, 318)))
$g.ResetClip()
$g.DrawPath((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 205, 180, 120)), 8), $shield)

# Title and tagline.
$gold = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 226, 200, 140))
$pale = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 214, 214, 206))
$shadow = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(160, 0, 0, 0))
$titleFont = New-Object System.Drawing.Font 'Georgia', 84, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
$subFont = New-Object System.Drawing.Font 'Georgia', 34, ([System.Drawing.FontStyle]::Italic), ([System.Drawing.GraphicsUnit]::Pixel)
$listFont = New-Object System.Drawing.Font 'Segoe UI', 27, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$g.DrawString('SCARCITY & STEEL', $titleFont, $shadow, 293, 153)
$g.DrawString('SCARCITY & STEEL', $titleFont, $gold, 288, 148)
$g.DrawString('Every soldier precious. Every defeat costly.', $subFont, $pale, 292, 252)
$lines = @('Months to refill recruits  |  Recruiting rights  |  Battle-ready troops',
           'Heavy armour that matters  |  Cycle-charging cavalry  |  Culture that drifts',
           'Built for Bannerlord Co-op  |  Every feature can be switched off')
$y = 330
foreach ($l in $lines) { $g.DrawString($l, $listFont, $pale, 294, $y); $y += 44 }

$dir = Split-Path -Parent $OutFile
if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
$bmp.Save($OutFile, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
"Wrote $OutFile ($((Get-Item $OutFile).Length) bytes)"
