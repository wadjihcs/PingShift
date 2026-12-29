param($exe, $t)
# Checks the one command that needs permission, with stand-ins for WireGuard and sc.exe. Installs and changes nothing on this PC.
[void][Reflection.Assembly]::LoadFrom($exe)
$T_ = [PingShift.Tunnel]; $d = "$t\tunnel test"; if (Test-Path $d) { Remove-Item -Recurse $d }; New-Item -ItemType Directory $d | Out-Null
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
# A window program like wireguard.exe: takes a moment, logs its arguments, and fails on /uninstall like the real one without a tunnel.
[IO.File]::WriteAllText("$d\fake.cs", 'class P { static int Main(string[] a) { System.Threading.Thread.Sleep(500); System.IO.File.AppendAllText(System.AppDomain.CurrentDomain.BaseDirectory + "log.txt", System.AppDomain.CurrentDomain.FriendlyName + " | " + string.Join(" | ", a) + "\r\n"); return a.Length > 0 && (a[0] == "/uninstalltunnelservice" || System.IO.File.Exists(System.AppDomain.CurrentDomain.BaseDirectory + a[0].Trim((char)47) + ".fail")) ? 5 : 0; } }')
& $csc /nologo /target:winexe "/out:$d\wire guard.exe" "$d\fake.cs"; & $csc /nologo /target:exe "/out:$d\fakesc.exe" "$d\fake.cs"
[IO.File]::WriteAllText("$d\league.conf", 'test'); $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$cmd = $T_::InstallCommand("$d\league.conf", "$d\wire guard.exe", "$d\Program Files", "`"$d\fakesc.exe`"", $sid, $false)
$p = Start-Process cmd.exe -ArgumentList $cmd -Wait -PassThru -WindowStyle Hidden; "install command: exit $($p.ExitCode) (0 is right), steps in order:"
Get-Content "$d\log.txt" | ForEach-Object { "  $($_ -replace [regex]::Escape($sid), 'THIS-USER')" }
"file copied: $(Test-Path "$d\Program Files\league.conf"); who may use it: $(((icacls "$d\Program Files\league.conf") -join ' ') -replace '.*league.conf\s+' -replace 'Successfully.*')"
New-Item "$d\installtunnelservice.fail" | Out-Null; Remove-Item "$d\log.txt"
$p = Start-Process cmd.exe -ArgumentList $cmd.Replace("$d\Program Files", "$d\second") -Wait -PassThru -WindowStyle Hidden; "a failed step is noticed: exit $($p.ExitCode), later steps skipped: $(-not (Select-String -Quiet 'sdset' "$d\log.txt"))"
"WireGuard is only installed when missing: $($T_::InstallCommand('a', 'b', 'c', 'd', 'e', $true).Contains('winget')) $(-not $cmd.Contains('winget'))"
$sd = New-Object Security.AccessControl.RawSecurityDescriptor $T_::Rights($sid); $mine = $sd.DiscretionaryAcl | Where-Object { $_.SecurityIdentifier.Value -eq $sid }
"service rights are valid; this user gets 0x$($mine.AccessMask.ToString('x')) (0x34 = see, start, stop)"
"real tunnel installed: $($T_::ServiceExists); switching a missing tunnel is refused calmly: $(-not $T_::Switch($true).Result)"
$one = $T_::Mark("$d\league.conf"); [IO.File]::WriteAllText("$d\league.conf", 'new keys'); "new keys are noticed: $($one -ne $T_::Mark("$d\league.conf"))"
"bytes received without a tunnel: $($T_::Received()) (0 is right)"
$up = [Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() | Where-Object { $_.OperationalStatus -eq 'Up' -and $_.GetIPProperties().GatewayAddresses.Count } | Select-Object -First 1
$was = $up.GetIPStatistics().BytesReceived; [void](Test-Connection 9.9.9.9 -Count 2 -Quiet); "the same counter grows on a real connection: $($up.GetIPStatistics().BytesReceived -gt $was)"
