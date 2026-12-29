param($exe,$t)
# Checks the app's own keys: RFC 7748 vectors, and that keys survive a restart. Writes the server text for check_setup.py.
[void][Reflection.Assembly]::LoadFrom($exe)
function Bytes($h) { [byte[]]$b = for ($i=0; $i -lt $h.Length; $i+=2) { [Convert]::ToByte($h.Substring($i,2),16) }; ,$b }
function Hex($b) { -join ($b | ForEach-Object { $_.ToString('x2') }) }
$X = [LeagueRelay.X25519]
"RFC vector 1: $((Hex ($X::Multiply((Bytes 'a546e36bf0527c9d3b16154b82465edd62144c0ac1fc5a18506a2244ba449ac4'),(Bytes 'e6db6867583030db3594c1a424b15f7c726624ec26b3353b10a903a6d0ab1c4c')))) -eq 'c3da55379de9c6908e94ea4df28d084f32eccf03491c71f754b4075577a28552')"
"RFC vector 2: $((Hex ($X::Multiply((Bytes '4b66e9d4d1b4673c5ad22691957d6af5c11b6421e0ea01d42ca4169e7918ba0d'),(Bytes 'e5210f12786811d3f4b7959d0538ae2c31dbe7106fc03c3efc4cd549c715a493')))) -eq '95cbde9476e8907d7aade45cb4b873f88b595a68799fa152e6f8f7647aac7957')"
$d = "$t\keytest"; if (Test-Path $d) { Remove-Item -Recurse $d }
$k = New-Object LeagueRelay.Keys $d; "made: error '$($k.Prepare())', ready $($k.Ready)"
$first = [IO.File]::ReadAllText("$d\keys.txt"); $k2 = New-Object LeagueRelay.Keys $d; [void]$k2.Prepare(); "kept after a restart: $([IO.File]::ReadAllText("$d\keys.txt") -eq $first)"
[IO.File]::WriteAllText("$d\setup.sh", $k2.ServerSetup())
[IO.Directory]::CreateDirectory("$t\broken") | Out-Null; [IO.File]::WriteAllText("$t\broken\keys.txt", 'client=x'); $k3 = New-Object LeagueRelay.Keys "$t\broken"; "damaged file: '$($k3.Prepare())', ready $($k3.Ready), untouched $([IO.File]::ReadAllText("$t\broken\keys.txt") -eq 'client=x')"
