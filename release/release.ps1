# Tells every installed Skippr something. It only works on the PC with the key that signs (see docs\server.md, part 7).
#
#   release\release.ps1 new       tests and builds the version in the code, puts it on GitHub, and offers it to every PC
#   release\release.ps1 end       Skippr has ended: it doesn't start any more, on any PC
#   release\release.ps1 reopen    takes that back
#
# -Try does the same without GitHub: the update and the notice only go into that folder.
param([Parameter(Mandatory)][ValidateSet('new', 'end', 'reopen')][string]$What, [string]$Try)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$repository = 'wadjihcs/Skippr'
$notice = "$PSScriptRoot\notice.txt"
$name = 'Skippr-Update.exe'
# Outside the code's folder, so that no copy of that folder ever holds it.
$key = "$HOME\.skippr\release-key.xml"

function Invoke-Git { & git -C $root @args; if ($LASTEXITCODE -ne 0) { throw "git $($args[0]) didn't work, so nothing was published." } }

function Get-Said([string]$file) {
    $said = @{}
    if (Test-Path $file) { Get-Content $file | ForEach-Object { $name, $value = $_ -split '=', 2; $said[$name] = $value } }
    $said
}

# Every PC checks this signature with the public half of the key, which is built into the app.
function Get-Signature([string]$text) {
    $rsa = New-Object Security.Cryptography.RSACryptoServiceProvider
    $rsa.PersistKeyInCsp = $false
    try {
        $rsa.FromXmlString([IO.File]::ReadAllText($key))
        if ($rsa.ToXmlString($false) -ne [IO.File]::ReadAllText("$root\desktop\assets\release-key.xml").Trim()) { throw "This key doesn't belong to the one in the app. No PC would believe it." }
        [Convert]::ToBase64String($rsa.SignData([Text.Encoding]::UTF8.GetBytes($text), 'SHA256'))
    }
    finally { $rsa.Dispose() }
}

# GitHub shows the update to everybody, so it must not hold what server.txt says. Get-SetupFiles leaves that file out if it isn't there.
function New-Update([string]$folder) {
    & "$root\desktop\build.ps1" -Out "$folder\app" | Out-Null
    & "$root\desktop\tests\test.ps1" -App "$folder\app" | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'A test failed, so nothing was published.' }
    & "$root\desktop\setup\build.ps1" -App "$folder\app" -Out $folder | Out-Null
    Move-Item "$folder\Skippr-Setup.exe" "$folder\$name" -Force
    $bytes = [IO.File]::ReadAllBytes("$folder\$name")
    $texts = [Text.Encoding]::ASCII.GetString($bytes), [Text.Encoding]::Unicode.GetString($bytes), [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1)
    $private = if (Test-Path "$root\app\server.txt") { (Get-Content "$root\app\server.txt" -Raw) -split '\s+' | Where-Object { $_ -match '\.' } }
    foreach ($address in $private) { if ($texts | Where-Object { $_.Contains($address) }) { throw "The update holds your server's address, so it wasn't published." } }
    "$folder\$name"
}

if (-not (Test-Path $key)) { throw "The key that signs isn't on this PC: $key" }
if (-not $Try) {
    if (Invoke-Git status --porcelain) { throw 'Commit your changes first, so that GitHub shows the code of what it offers.' }
    Invoke-Git fetch --quiet origin
    if ((Invoke-Git rev-parse HEAD) -ne (Invoke-Git rev-parse origin/main)) { throw 'Push your commits first.' }
}
$said = Get-Said $notice
$folder = if ($Try) { $Try } else { Join-Path ([IO.Path]::GetTempPath()) 'skippr-release' }
New-Item -ItemType Directory -Force $folder | Out-Null
$folder = (Resolve-Path $folder).Path

if ($What -eq 'new') {
    $version = [regex]::Match([IO.File]::ReadAllText("$root\desktop\src\AssemblyInfo.cs"), 'AssemblyVersion\("(\d+\.\d+\.\d+)').Groups[1].Value
    if ($said.version -and [Version]$version -le [Version]$said.version) { throw "Version $($said.version) is out already. Raise the number in desktop\src\AssemblyInfo.cs first." }
    $update = New-Update $folder
    $said.version = $version
    $said.size = (Get-Item $update).Length
    $said.sha256 = (Get-FileHash $update -Algorithm SHA256).Hash.ToLowerInvariant()
}
elseif (-not $said.version) { throw 'release\notice.txt is missing, so there is nothing to end or reopen. Get it back from GitHub first.' }
$state = if ($What -eq 'end') { 'ended' } else { 'open' }
$text = "number=$(1 + $said.number)`nversion=$($said.version)`nsize=$($said.size)`nsha256=$($said.sha256)`nstate=$state`n"
$signed = $text + "signature=$(Get-Signature $text)`n"
if ($Try) {
    [IO.File]::WriteAllText("$folder\notice.txt", $signed)
    "Only tried: $folder"
    return
}

# The file comes first, so that no PC hears of an update that isn't there.
if ($What -eq 'new') {
    & gh release create "v$version" $update --repo $repository --target (Invoke-Git rev-parse HEAD) --title "Skippr $version" --notes 'An installed Skippr gets this file by itself. It only updates, and brings no server.'
    if ($LASTEXITCODE -ne 0) { throw "GitHub didn't take the update, so no PC was told about it." }
}
[IO.File]::WriteAllText($notice, $signed)
Invoke-Git add $notice
Invoke-Git commit --quiet -m $(switch ($What) { 'new' { "Skippr $version is out" } 'end' { 'Skippr has ended' } 'reopen' { 'Skippr is open again' } })
Invoke-Git push --quiet origin main
switch ($What) {
    'new' { "Skippr $version is out. Every PC hears of it when Skippr starts, or within six hours while it runs." }
    'end' { "Skippr has ended. It closes on every PC that is online when it starts, or within six hours while it runs. To stop it at once, stop the server." }
    'reopen' { 'Skippr starts again on every PC that is online.' }
}
