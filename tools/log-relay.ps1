param(
    [Parameter(Mandatory = $true)][Net.IPAddress]$Relay,
    [double]$Minutes = 40,
    [string]$OutDir = (Join-Path $PSScriptRoot '..\docs\diag\raw')
)
# One row every 2 s. -1 = no reply within 900 ms. relay_on = 1 while this PC has the match server's address, which only PingShift gives it.
(Get-Process -Id $PID).PriorityClass = 'BelowNormal'
$targets = [ordered]@{
    router = '192.168.1.1'; isp_hop = '10.104.25.101'; relay = "$Relay"
    sparkle = '195.22.198.20'; madrid = 'mad-es-ping.vultr.com'; frankfurt = 'fra-de-ping.vultr.com'
}
$names = @($targets.Keys); $ip = @{}; $ping = @{}
foreach ($n in $names) {
    $ip[$n] = [Net.Dns]::GetHostAddresses($targets[$n]) | Where-Object { $_.AddressFamily -eq 'InterNetwork' } | Select-Object -First 1
    $ping[$n] = New-Object Net.NetworkInformation.Ping
}
$out = Join-Path (Resolve-Path $OutDir) "$(Get-Date -Format 'yyyy-MM-ddTHH-mm')_relay.csv"
$sw = New-Object IO.StreamWriter($out, $false, (New-Object Text.UTF8Encoding($false)))
$sw.AutoFlush = $true
$sw.WriteLine('time,relay_on,' + ($names -join ','))
$end = (Get-Date).AddMinutes($Minutes)
try {
    while ((Get-Date) -lt $end) {
        $t0 = Get-Date
        $on = 0
        foreach ($nic in [Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces()) {
            foreach ($u in $nic.GetIPProperties().UnicastAddresses) { if ("$($u.Address)" -eq '162.249.72.5') { $on = 1 } }
        }
        $tasks = @{}
        foreach ($n in $names) { try { $tasks[$n] = $ping[$n].SendPingAsync($ip[$n], 900) } catch { $tasks[$n] = $null } }
        $v = foreach ($n in $names) {
            try { $r = $tasks[$n].GetAwaiter().GetResult(); if ($r.Status -eq 'Success') { $r.RoundtripTime } else { -1 } } catch { -1 }
        }
        $sw.WriteLine("$($t0.ToString('yyyy-MM-ddTHH:mm:ss')),$on,$($v -join ',')")
        $left = 2000 - ((Get-Date) - $t0).TotalMilliseconds
        if ($left -gt 0) { Start-Sleep -Milliseconds $left }
    }
} finally { $sw.Close() }
"wrote $out"
