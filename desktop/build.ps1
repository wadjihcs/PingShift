# Builds the app into app\ with the C# compiler that is part of Windows. Build pathrelay first.
param([string]$Out)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$net = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if (-not $Out) { $Out = Join-Path $root 'app' }
New-Item -ItemType Directory -Force $out | Out-Null
$refs = 'System.dll', 'System.Core.dll', 'System.Xaml.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.ServiceProcess.dll', 'WPF\PresentationFramework.dll', 'WPF\PresentationCore.dll', 'WPF\WindowsBase.dll' |
    ForEach-Object { "/r:$net\$_" }
# pathrelay's source travels inside the app, for the text that sets up the server. It has no dependencies, so its lock
# file stays out: Ubuntu 24.04's cargo is too old for that format.
$source = Join-Path ([IO.Path]::GetTempPath()) "pathrelay-$PID.tgz"
# The tests at the end of each file stay out too: Oracle accepts 32 KB of text at most.
$pack = Join-Path ([IO.Path]::GetTempPath()) "pathrelay-$PID"
New-Item -ItemType Directory -Force "$pack\src" | Out-Null
Copy-Item "$root\pathrelay\Cargo.toml" $pack
Copy-Item "$root\pathrelay\src\*" "$pack\src" -Recurse
Get-ChildItem "$pack\src" -Filter *.rs -Recurse | ForEach-Object {
    [IO.File]::WriteAllText($_.FullName, ([IO.File]::ReadAllText($_.FullName) -replace '(?s)\r?\n#\[cfg\(test\)\]\r?\nmod tests \{.*$', "`n"))
}
& "$env:windir\System32\tar.exe" --options gzip:compression-level=9 -czf $source -C $pack Cargo.toml src
$packed = $LASTEXITCODE
Remove-Item -Recurse $pack
if ($packed -ne 0) { throw 'pathrelay could not be packed.' }
& "$net\csc.exe" /nologo /utf8output /codepage:65001 /warn:4 /optimize /target:winexe /platform:x64 "/win32icon:$PSScriptRoot\icon.ico" "/out:$out\PingShift.exe" $refs "/resource:$PSScriptRoot\Window.xaml,Window.xaml" "/resource:$PSScriptRoot\dots.txt,dots.txt" "/resource:$source,pathrelay.tgz" "/resource:$root\server\setup.sh,server-setup.sh" (Get-ChildItem $PSScriptRoot -Filter *.cs | ForEach-Object { $_.FullName })
$built = $LASTEXITCODE
Remove-Item $source
if ($built -ne 0) { throw 'The app did not compile.' }
Copy-Item (Join-Path $root 'pathrelay\target\release\pathrelay.exe') $out -Force
New-Item -ItemType Directory -Force "$out\fonts" | Out-Null
Copy-Item "$PSScriptRoot\fonts\*" "$out\fonts" -Force
"Built $out\PingShift.exe"
