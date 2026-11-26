# Regenerates site/img/*.png, site/favicon.ico and site/apple-touch-icon.png
# from logo.jpeg (Windows PowerShell 5.1 + Node).
#   powershell -ExecutionPolicy Bypass -File tools\make-logos.ps1
# Crop box trims the JPEG's white padding; widths match how each image is shown:
#   logo-260/520       page header, 1x/2x (light theme)
#   logo-dark-260/520  page header, 1x/2x (dark theme, grey lettering lightened)
#   logo-460           Story image, drawn at 460px on the 1080px canvas
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Add-Type -Path "$PSScriptRoot\LogoTool.cs" -ReferencedAssemblies System.Drawing
$out = "$root\site\img"
New-Item -ItemType Directory -Force $out | Out-Null
$src = "$root\logo.jpeg"
[LogoTool]::Export($src, 47, 92, 1033, 384, $null, "$out\logo", [int[]](260, 460, 520))
[LogoTool]::Export($src, 47, 92, 1033, 384, "#D6D7D9", "$out\logo-dark", [int[]](260, 520))
node "$PSScriptRoot\pngcrush.js" (Get-ChildItem "$out\*.png").FullName

# Favicons from the block graphic only (square crop around the blocks, no text).
#   site/favicon.ico           16/32px pixel art (tools/favicon-*.txt) + 48px scaled
#   site/apple-touch-icon.png  180px on white (iOS fills transparency with black)
$tmp = Join-Path ([IO.Path]::GetTempPath()) "wbf-favicon"
New-Item -ItemType Directory -Force $tmp | Out-Null
[LogoTool]::Export($src, 46, 69, 428, 428, $null, "$tmp\blocks", [int[]](48, 512))
node "$PSScriptRoot\pngcrush.js" "$tmp\blocks-48.png"
node "$PSScriptRoot\make-favicon.js" "$root\site\favicon.ico" "$PSScriptRoot\favicon-16.txt" "$PSScriptRoot\favicon-32.txt" "$tmp\blocks-48.png"

$touch = New-Object System.Drawing.Bitmap 180, 180
$g = [System.Drawing.Graphics]::FromImage($touch)
$g.Clear([System.Drawing.Color]::White)
$g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingQuality = 'HighQuality'
$blocks = [System.Drawing.Image]::FromFile("$tmp\blocks-512.png")
$g.DrawImage($blocks, 22, 22, 136, 136)   # ~12% padding so iOS rounding doesn't clip the blocks
$blocks.Dispose(); $g.Dispose()
$touch.Save("$root\site\apple-touch-icon.png", [System.Drawing.Imaging.ImageFormat]::Png); $touch.Dispose()
node "$PSScriptRoot\pngcrush.js" "$root\site\apple-touch-icon.png"
Remove-Item -Recurse -Force $tmp
