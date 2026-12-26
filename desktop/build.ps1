# Builds the app into app\ with the C# compiler that is part of Windows. Build pathrelay first.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$net = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$out = Join-Path $root 'app'
New-Item -ItemType Directory -Force $out | Out-Null
$refs = 'System.dll', 'System.Core.dll', 'System.Xaml.dll', 'System.Windows.Forms.dll', 'WPF\PresentationFramework.dll', 'WPF\PresentationCore.dll', 'WPF\WindowsBase.dll' |
    ForEach-Object { "/r:$net\$_" }
& "$net\csc.exe" /nologo /utf8output /codepage:65001 /warn:4 /optimize /target:winexe /platform:x64 "/out:$out\LeagueRelay.exe" $refs "/resource:$PSScriptRoot\Window.xaml,Window.xaml" "$PSScriptRoot\Core.cs" "$PSScriptRoot\App.cs"
if ($LASTEXITCODE -ne 0) { throw 'The app did not compile.' }
Copy-Item (Join-Path $root 'pathrelay\target\release\pathrelay.exe') $out -Force
"Built $out\LeagueRelay.exe"
