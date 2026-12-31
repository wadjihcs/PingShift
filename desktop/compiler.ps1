# What build.ps1 and tests\test.ps1 have in common: the C# compiler that is part of Windows, and what goes into the program.
$net = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$basic = 'System.dll', 'System.Core.dll'
$service = , 'System.ServiceProcess.dll'
$screen = 'System.Xaml.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'WPF\PresentationFramework.dll', 'WPF\PresentationCore.dll', 'WPF\WindowsBase.dll'

function Get-Code([string]$folder) { Get-ChildItem $folder -Filter *.cs -Recurse | ForEach-Object { $_.FullName } }

function Invoke-Compiler([string]$kind, [string]$to, [string[]]$references, [string[]]$code, [string[]]$more) {
    & "$net\csc.exe" /nologo /utf8output /codepage:65001 /warn:4 /warnaserror /optimize /platform:x64 "/target:$kind" "/out:$to" ($references | ForEach-Object { "/r:$net\$_" }) $more $code
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path $to -Leaf) did not compile." }
}

# pathrelay's source and detour.py travel inside the app, for the text that sets up the server. The tests at the end of each file stay out,
# because a cloud's box for start-up texts takes 64 KB at most. The lock file stays out too: pathrelay has no dependencies, and
# Ubuntu 24.04's cargo is too old for that format.
function New-RelayPackage([string]$folder) {
    $relay = "$(Split-Path $PSScriptRoot)\pathrelay"
    $pack = Join-Path $folder "pathrelay-$PID"
    New-Item -ItemType Directory -Force "$pack\src" | Out-Null
    Copy-Item "$relay\Cargo.toml", "$(Split-Path $relay)\server\detour.py" $pack
    Copy-Item "$relay\src\*" "$pack\src" -Recurse
    Get-ChildItem "$pack\src" -Filter *.rs -Recurse | ForEach-Object {
        [IO.File]::WriteAllText($_.FullName, ([IO.File]::ReadAllText($_.FullName) -replace '(?s)\r?\n#\[cfg\(test\)\]\r?\nmod tests \{.*$', "`n"))
    }
    & "$env:windir\System32\tar.exe" --options gzip:compression-level=9 -czf "$pack.tgz" -C $pack Cargo.toml detour.py src
    $packed = $LASTEXITCODE
    Remove-Item -Recurse $pack
    if ($packed -ne 0) { throw 'pathrelay could not be packed.' }
    "$pack.tgz"
}

# Everything the program needs besides pathrelay.exe and the fonts is built into it, under its own file name.
function Get-Inside([string]$temporary) {
    $root = Split-Path $PSScriptRoot
    $files = @(Get-ChildItem "$PSScriptRoot\src" -Filter *.xaml -Recurse | ForEach-Object { $_.FullName }) + "$PSScriptRoot\assets\dots.txt", "$root\pathrelay\src\domain\riot.txt", "$root\server\setup.sh"
    $files | ForEach-Object { "/resource:$_,$(Split-Path $_ -Leaf)" }
    "/resource:$(New-RelayPackage $temporary),pathrelay.tgz"
}

# What the installer carries: its window, and the app's own files under the paths they get on the other PC.
function Get-SetupFiles([string]$app) {
    "/resource:$PSScriptRoot\setup\Setup.xaml,Setup.xaml"
    $files = @('Skippr.exe', 'pathrelay.exe') + (Get-ChildItem "$app\fonts" -File | ForEach-Object { "fonts/$($_.Name)" })
    if (Test-Path "$app\server.txt") { $files += 'server.txt' }
    $files | ForEach-Object { "/resource:$app\$($_.Replace('/', '\')),app/$_" }
}
