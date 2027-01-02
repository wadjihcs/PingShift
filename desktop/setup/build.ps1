# Packs the built app into one file that installs it: dist\Skippr-Setup.exe. Build the app first.
# If app\server.txt is there, its address travels inside, so the result stays off GitHub. Keys never travel inside.
param([string]$App, [string]$Out)
$ErrorActionPreference = 'Stop'
$desktop = Split-Path $PSScriptRoot
. "$desktop\compiler.ps1"
$root = Split-Path $desktop
if (-not $App) { $App = Join-Path $root 'app' }
if (-not $Out) { $Out = Join-Path $root 'dist' }
New-Item -ItemType Directory -Force $Out | Out-Null
$src = "$desktop\src"
$code = (Get-Code $PSScriptRoot) + (Get-Code "$src\Domain") + (Get-Code "$src\UseCases") + (Get-Code "$src\Infrastructure") + (Get-Code "$src\Presentation\Steel") + "$src\AssemblyInfo.cs"
# The look, and the dial, which is the installer's picture.
$code += 'Theme.cs', 'Wording.cs', 'Instruments\Dial.cs', 'Instruments\Knob.cs', 'Instruments\Lights.cs', 'Instruments\Ring.cs' | ForEach-Object { "$src\Presentation\$_" }
$inside = (Get-SetupFiles $App) + "/resource:$src\Presentation\Theme.xaml,Theme.xaml" + "/resource:$root\pathrelay\src\domain\riot.txt,riot.txt" + "/win32icon:$desktop\assets\icon.ico"
Invoke-Compiler winexe "$Out\Skippr-Setup.exe" ($basic + $service + $screen) $code $inside
"Built $Out\Skippr-Setup.exe"
