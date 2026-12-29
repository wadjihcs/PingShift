param($exe,$t)
# Checks the app's own keys: RFC 7748 vectors, and that keys survive a restart. Writes the server text for check_setup.py.
[void][Reflection.Assembly]::LoadFrom($exe)
function Bytes($h) { [byte[]]$b = for ($i=0; $i -lt $h.Length; $i+=2) { [Convert]::ToByte($h.Substring($i,2),16) }; ,$b }
function Hex($b) { -join ($b | ForEach-Object { $_.ToString('x2') }) }
$X = [PingShift.X25519]
"RFC vector 1: $((Hex ($X::Multiply((Bytes 'a546e36bf0527c9d3b16154b82465edd62144c0ac1fc5a18506a2244ba449ac4'),(Bytes 'e6db6867583030db3594c1a424b15f7c726624ec26b3353b10a903a6d0ab1c4c')))) -eq 'c3da55379de9c6908e94ea4df28d084f32eccf03491c71f754b4075577a28552')"
"RFC vector 2: $((Hex ($X::Multiply((Bytes '4b66e9d4d1b4673c5ad22691957d6af5c11b6421e0ea01d42ca4169e7918ba0d'),(Bytes 'e5210f12786811d3f4b7959d0538ae2c31dbe7106fc03c3efc4cd549c715a493')))) -eq '95cbde9476e8907d7aade45cb4b873f88b595a68799fa152e6f8f7647aac7957')"
$d = "$t\keytest"; if (Test-Path $d) { Remove-Item -Recurse $d }
$k = New-Object PingShift.Keys $d; "made: error '$($k.Prepare())', ready $($k.Ready)"
$first = [IO.File]::ReadAllText("$d\keys.txt"); $k2 = New-Object PingShift.Keys $d; [void]$k2.Prepare(); "kept after a restart: $([IO.File]::ReadAllText("$d\keys.txt") -eq $first)"
[IO.File]::WriteAllText("$d\setup.sh", $k2.ServerSetup())
[IO.Directory]::CreateDirectory("$t\broken") | Out-Null; [IO.File]::WriteAllText("$t\broken\keys.txt", 'client=x'); $k3 = New-Object PingShift.Keys "$t\broken"; "damaged file: '$($k3.Prepare())', ready $($k3.Ready), untouched $([IO.File]::ReadAllText("$t\broken\keys.txt") -eq 'client=x')"

# The match server: taken from League's log, and put into the tunnel's file while the match runs.
function Allowed { (Get-Content "$d\league.conf" | Where-Object { $_ -like 'AllowedIPs*' }) -replace 'AllowedIPs = ' }
"nothing learned: $(Allowed)"; $k2.Learn('104.160.141.3'); "one learned: $(Allowed)"
$mark = [PingShift.Tunnel]::Mark("$d\league.conf"); $k2.Learn('104.160.141.3'); "the same one again changes nothing: $($mark -eq [PingShift.Tunnel]::Mark("$d\league.conf"))"
1..9 | ForEach-Object { $k2.Learn("104.160.142.$_") }; $a = (Allowed) -split ', '; "after ten: $($a.Count - 1) learned, first $($a[1]), last $($a[-1])"
$k2.Forget(); "after the match: $(Allowed)"
$g = "$t\gamelogs\2026-12-29T20-00-00"; New-Item -ItemType Directory -Force $g | Out-Null; $csv = "$g\x_netstats.csv"
function Read-Match($rows) { [IO.File]::WriteAllText($csv, "network.packets_sent,network.peer_address,network.peer_port`n" + $rows); $r = [PingShift.GamePing]::MatchServer("$t\gamelogs"); if ($r) { $r } else { 'none' } }
"newest address: $(Read-Match "9,162.249.72.5,7024`n9,104.160.141.3,7024`n") (104.160.141.3 is right)"
"half-written line is skipped: $(Read-Match "9,162.249.72.5,7024`n9,104.160.14") (162.249.72.5 is right)"
"replay, home network, empty, junk: $(Read-Match "9,127.0.0.1,1`n") $(Read-Match "9,192.168.1.4,1`n") $(Read-Match "9,,1`n") $(Read-Match "9,1.2.3,1`n") (all none)"
[void](Read-Match "9,162.249.72.5,7024`n"); (Get-Item $csv).LastWriteTime = (Get-Date).AddSeconds(-40); "old match: $(if ([PingShift.GamePing]::MatchServer("$t\gamelogs")) { 'found' } else { 'none' }) (none is right)"
$f = "$t\friend"; New-Item -ItemType Directory -Force $f | Out-Null; [IO.File]::WriteAllText("$f\keys.txt", "number=3`n$first"); $k4 = New-Object PingShift.Keys $f; [void]$k4.Prepare()
"PC number 3: ready $($k4.Ready), $(((Get-Content "$f\league.conf") -match '^(Address|Allowed)') -join '; ')"
[IO.File]::WriteAllText("$f\keys.txt", "number=9`n$first"); $k5 = New-Object PingShift.Keys $f; [void]$k5.Prepare(); "a number that doesn't exist is refused: $(-not $k5.Ready)"
