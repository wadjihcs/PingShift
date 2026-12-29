param($exe, $t)
# Checks the Windows service's parts without permission. Installs and changes nothing on this PC.
[void][Reflection.Assembly]::LoadFrom($exe)
$C = [PingShift.Claims]; $S = [PingShift.Setup]; $T_ = [PingShift.Tunnel]; $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
"Riot's addresses: $(('162.249.72.5','162.249.79.255','104.160.141.3','185.40.64.65','151.106.255.1' | ForEach-Object { $C::IsRiot($_) }) -join ' ') (all True)"
"others: $(('162.249.80.0','162.249.71.255','192.168.1.4','127.0.0.1','8.8.8.8','1.2','','::1','162.249.72.5 & calc' | ForEach-Object { $C::IsRiot($_) }) -join ' ') (all False)"
"this PC has $($C::Now().Count) of Riot's addresses, service installed: $($T_::ServiceExists)"
$one = 12; function Read-Args($a) { $r = [PingShift.ClaimService]::Read([string[]]$a); if ($r) { "$($r.Item1): $($r.Item2 -join ' ')" } else { 'refused' } }
"start with one server: $(Read-Args '12','162.249.72.5'); two: $(Read-Args '12','162.249.72.5','104.160.141.3')"
"nothing, no server, no number, a bank's address, too many: $(Read-Args @()), $(Read-Args @('12')), $(Read-Args 'x','162.249.72.5'), $(Read-Args '12','162.249.72.5','93.184.216.34'), $(Read-Args (@('12') + @('162.249.72.5') * 10))"
$sd = New-Object Security.AccessControl.RawSecurityDescriptor $S::Rights($sid); $mine = $sd.DiscretionaryAcl | Where-Object { $_.SecurityIdentifier.Value -eq $sid }
"service rights are valid; this user gets 0x$($mine.AccessMask.ToString('x')) (0x34 = see, start, stop)"
"steps for sc.exe:"; $S::Steps('C:\Program Files\PingShift\PingShift.exe', 'THIS-USER') | ForEach-Object { "  $_" }
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole('Administrators')
if (-not $admin) {
  try { $C::Add('162.249.72.5'); 'ADDED WITHOUT PERMISSION?' } catch { "adding an address without permission: $($_.Exception.InnerException.NativeErrorCode) (5 = refused; anything else means the request itself is wrong)" }
  $p = Start-Process $exe -ArgumentList '--install', $sid -Wait -PassThru; "installing without permission: exit $($p.ExitCode) (1 is right), service installed: $($T_::ServiceExists)"
  $p = Start-Process $exe -ArgumentList '--install', 'nonsense' -Wait -PassThru; "a wrong user: exit $($p.ExitCode) (1 is right)"
}
"switching a missing service on is refused calmly: $(-not $T_::On(1, [string[]]@('162.249.72.5')).Result); off is fine, nothing is taken: $($T_::Off().Result)"
