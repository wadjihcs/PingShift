# Builds the app into app\ with the C# compiler that is part of Windows. Build pathrelay first.
param([string]$Out)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\compiler.ps1"
$root = Split-Path $PSScriptRoot
if (-not $Out) { $Out = Join-Path $root 'app' }
$temporary = Join-Path ([IO.Path]::GetTempPath()) "pingshift-$PID"
New-Item -ItemType Directory -Force "$Out\fonts", $temporary | Out-Null
try { Invoke-Compiler winexe "$Out\PingShift.exe" ($basic + $service + $screen) (Get-Code "$PSScriptRoot\src") ((Get-Inside $temporary) + "/win32icon:$PSScriptRoot\assets\icon.ico") }
finally { Remove-Item -Recurse $temporary }
Copy-Item "$root\pathrelay\target\release\pathrelay.exe" $Out -Force
Copy-Item "$PSScriptRoot\assets\fonts\*" "$Out\fonts" -Force
"Built $Out\PingShift.exe"
