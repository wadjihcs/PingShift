param($exe,$t)
# Checks the app's own key: that it survives a restart and older versions' files. Writes the server texts for check_setup.py.
[void][Reflection.Assembly]::LoadFrom($exe)
$d = "$t\keytest"; if (Test-Path $d) { Remove-Item -Recurse $d }
$k = New-Object PingShift.Keys $d; "made: error '$($k.Prepare())', ready $($k.Ready), files: $((Get-ChildItem $d).Name -join ' ')"
$first = [IO.File]::ReadAllText("$d\keys.txt"); $k2 = New-Object PingShift.Keys $d; [void]$k2.Prepare(); "kept after a restart: $([IO.File]::ReadAllText("$d\keys.txt") -eq $first)"
$hex = -join ([Convert]::FromBase64String($first.Trim().Substring(7)) | ForEach-Object { $_.ToString('x2') }); "pathrelay gets the same key: $([IO.File]::ReadAllText("$d\relay.key") -eq $hex)"
[IO.File]::WriteAllText("$d\setup.sh", $k2.ServerSetup($true)); [IO.File]::WriteAllText("$d\update.sh", $k2.ServerSetup($false))
[IO.Directory]::CreateDirectory("$t\broken") | Out-Null; [IO.File]::WriteAllText("$t\broken\keys.txt", 'client=x'); $k3 = New-Object PingShift.Keys "$t\broken"; "damaged file: '$($k3.Prepare())', ready $($k3.Ready), untouched $([IO.File]::ReadAllText("$t\broken\keys.txt") -eq 'client=x')"
$old = "$t\oldkeys"; New-Item -ItemType Directory -Force $old | Out-Null; [IO.File]::WriteAllText("$old\keys.txt", "client=a`r`nserver=b`r`n$($first)relay=c"); [IO.File]::WriteAllText("$old\league.conf", 'x'); $k6 = New-Object PingShift.Keys $old; [void]$k6.Prepare()
"a file from the WireGuard version: ready $($k6.Ready), same key $([IO.File]::ReadAllText("$old\relay.key") -eq $hex), old tunnel file gone $(-not (Test-Path "$old\league.conf"))"

# The match servers whose traffic the relay takes: the usual one, and others of Riot's from League's log.
"nothing learned: $($k2.Servers)"; $k2.Learn('104.160.141.3'); $k2.Learn('104.160.141.3'); $k2.Learn('162.249.72.5'); $k2.Learn('8.8.8.8'); "one learned, others refused: $($k2.Servers)"
1..9 | ForEach-Object { $k2.Learn("104.160.142.$_") }; "after ten: $($k2.Servers.Count), first $($k2.Servers[0]), last $($k2.Servers[-1])"
$g = "$t\gamelogs\2026-12-29T20-00-00"; New-Item -ItemType Directory -Force $g | Out-Null; $csv = "$g\x_netstats.csv"
function Read-Match($rows) { [IO.File]::WriteAllText($csv, "network.packets_sent,network.peer_address,network.peer_port`n" + $rows); $r = [PingShift.GamePing]::MatchServer("$t\gamelogs"); if ($r) { $r } else { 'none' } }
"newest address: $(Read-Match "9,162.249.72.5,7024`n9,104.160.141.3,7024`n") (104.160.141.3 is right)"
"half-written line is skipped: $(Read-Match "9,162.249.72.5,7024`n9,104.160.14") (162.249.72.5 is right)"
"replay, home network, empty, junk: $(Read-Match "9,127.0.0.1,1`n") $(Read-Match "9,192.168.1.4,1`n") $(Read-Match "9,,1`n") $(Read-Match "9,1.2.3,1`n") (all none)"
[void](Read-Match "9,162.249.72.5,7024`n"); (Get-Item $csv).LastWriteTime = (Get-Date).AddSeconds(-40); "old match: $(if ([PingShift.GamePing]::MatchServer("$t\gamelogs")) { 'found' } else { 'none' }) (none is right)"
$f = "$t\friend"; New-Item -ItemType Directory -Force $f | Out-Null; [IO.File]::WriteAllText("$f\keys.txt", "number=3`n$first"); $k4 = New-Object PingShift.Keys $f; [void]$k4.Prepare()
"PC number 3: ready $($k4.Ready), number $($k4.Number)"
[IO.File]::WriteAllText("$f\keys.txt", "number=9`n$first"); $k5 = New-Object PingShift.Keys $f; [void]$k5.Prepare(); "a number that doesn't exist is refused: $(-not $k5.Ready)"
