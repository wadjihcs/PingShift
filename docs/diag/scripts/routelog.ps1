param([datetime]$End, [string]$Out)
# Light logger: one process, one row every 2 s, no system queries, below-normal priority. -1 = no reply within 900 ms.
(Get-Process -Id $PID).PriorityClass = 'BelowNormal'
$t = [ordered]@{
    'router32_ms' = '192.168.1.1'; 'isp_hop_ms' = '10.104.25.101'; '172.29.23.10' = '172.29.23.10'
    '195.22.198.20' = '195.22.198.20'; '195.22.205.13' = '195.22.205.13'
    'madrid' = 'mad-es-ping.vultr.com'; 'paris' = 'par-fr-ping.vultr.com'; 'frankfurt' = 'fra-de-ping.vultr.com'
    'hetzner' = 'fsn1-speed.hetzner.com'; 'ovh' = 'proof.ovh.net'; '1.1.1.1' = '1.1.1.1'; '8.8.8.8' = '8.8.8.8'; '9.9.9.9' = '9.9.9.9'
}
$names = @($t.Keys); $ip = @{}; $p = @{}
foreach ($n in $names) {
    $ip[$n] = [Net.Dns]::GetHostAddresses($t[$n]) | Where-Object { $_.AddressFamily -eq 'InterNetwork' } | Select-Object -First 1
    $p[$n] = New-Object Net.NetworkInformation.Ping
}
$sw = New-Object IO.StreamWriter($Out, $false, (New-Object Text.UTF8Encoding($false)))
$sw.AutoFlush = $true
$sw.WriteLine('time,' + ($names -join ','))
$rows = 0
try {
    while ((Get-Date) -lt $End) {
        $t0 = Get-Date
        $tasks = @{}
        foreach ($n in $names) { $tasks[$n] = $p[$n].SendPingAsync($ip[$n], 900) }
        $v = foreach ($n in $names) {
            try { $r = $tasks[$n].GetAwaiter().GetResult(); if ($r.Status -eq 'Success') { $r.RoundtripTime } else { -1 } } catch { -1 }
        }
        $sw.WriteLine("$($t0.ToString('HH:mm:ss')),$($v -join ',')")
        $rows++
        $left = 2000 - ((Get-Date) - $t0).TotalMilliseconds
        if ($left -gt 0) { Start-Sleep -Milliseconds $left }
    }
} finally { $sw.Close() }
"done: $rows rows"
