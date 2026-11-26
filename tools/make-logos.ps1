# Regenerates site/img/*.png from logo.jpeg (Windows PowerShell 5.1 + Node).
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
