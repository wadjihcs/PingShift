# Tests the app and its installer: the borders between its layers, every rule in it, its pages, and the real relay with a server on this PC.
# It installs nothing and leaves the real service alone. Build the app first. The pictures end up in -Out.
param([string]$App, [string]$Out)
$ErrorActionPreference = 'Stop'
$desktop = Split-Path $PSScriptRoot
. "$desktop\compiler.ps1"
if (-not $App) { $App = Join-Path (Split-Path $desktop) 'app' }
if (-not $Out) { $Out = Join-Path ([IO.Path]::GetTempPath()) 'skippr-tests' }
New-Item -ItemType Directory -Force $Out | Out-Null
$src = "$desktop\src"

# Each group of layers has to compile without the others, and without what it must not touch: the inner ones know no window,
# no network card and no file on the disk of this PC. That is what keeps the rules apart from the details.
$layers = [ordered]@{
    'Domain'                          = @($basic, @('Domain'))
    'Domain, UseCases'                = @($basic, @('Domain', 'UseCases'))
    'Domain, UseCases, Infrastructure' = @(($basic + $service), @('Domain', 'UseCases', 'Infrastructure'))
    'Domain, UseCases, Presentation'  = @(($basic + $screen), @('Domain', 'UseCases', 'Presentation'))
}
foreach ($name in $layers.Keys) {
    Invoke-Compiler library "$Out\layer.dll" $layers[$name][0] ($layers[$name][1] | ForEach-Object { Get-Code "$src\$_" })
    "Layers: $name stand on their own"
}
$reaching = Get-ChildItem "$src\Domain", "$src\UseCases" -Filter *.cs -Recurse | Select-String 'System\.(IO\.(File|Directory|Path)|Diagnostics|Net\.NetworkInformation)|Microsoft\.Win32|DllImport|\bFile\.|\bProcess\.'
if ($reaching) { throw "The inner layers reach for this PC: $reaching" }

# The installer in the tests carries a server that doesn't exist, whatever this PC's app has.
$packed = "$Out\packed"
New-Item -ItemType Directory -Force "$packed\fonts" | Out-Null
Copy-Item "$App\Skippr.exe", "$App\pathrelay.exe" $packed
Copy-Item "$App\fonts\*" "$packed\fonts"
Set-Content "$packed\server.txt" '203.0.113.7 Nowhere'

$inside = (Get-Inside $Out) + (Get-SetupFiles $packed)
Invoke-Compiler exe "$Out\Tests.exe" ($basic + $service + $screen) (((Get-Code $src) + (Get-Code "$desktop\setup") | Where-Object { $_ -notlike '*\Program.cs' }) + (Get-Code $PSScriptRoot)) $inside
$kinds = 'Fast', 'Window', 'Start', 'Real'
$running = foreach ($kind in $kinds) {
    $folder = "$Out\$kind"
    if (Test-Path $folder) { Remove-Item -Recurse $folder }
    New-Item -ItemType Directory $folder | Out-Null
    $p = Start-Process "$Out\Tests.exe" -ArgumentList $kind, "`"$folder`"", "`"$App`"" -NoNewWindow -PassThru -RedirectStandardOutput "$folder.txt"
    [void]$p.Handle                         # keeps the exit code readable
    $p
}
$running | Wait-Process -Timeout 90
Get-Content -Encoding UTF8 ($kinds | ForEach-Object { "$Out\$_.txt" })
"Pictures: $Out\Window\pictures"
if ($running | Where-Object { $_.ExitCode -ne 0 }) { exit 1 }
