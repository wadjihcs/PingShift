param([datetime]$End, [string]$Out)
# One row a second: every hop that answers on the route to the match server, plus three public hosts for comparison.
# -1 = no reply within 900 ms.
$targets = '192.168.1.1','10.104.25.101','10.104.25.5','172.29.23.10','195.22.198.20','195.22.205.13','1.1.1.1','8.8.8.8','9.9.9.9'
$p = @{}; foreach ($t in $targets) { $p[$t] = New-Object Net.NetworkInformation.Ping }
$sw = New-Object IO.StreamWriter($Out, $false, (New-Object Text.UTF8Encoding($false)))
$sw.AutoFlush = $true
$sw.WriteLine('time,' + ($targets -join ','))
$n = 0
try {
    while ((Get-Date) -lt $End) {
        $t0 = Get-Date
        $tasks = @{}
        foreach ($t in $targets) { $tasks[$t] = $p[$t].SendPingAsync($t, 900) }
        $v = foreach ($t in $targets) {
            try { $r = $tasks[$t].GetAwaiter().GetResult(); if ($r.Status -eq 'Success') { $r.RoundtripTime } else { -1 } } catch { -1 }
        }
        $sw.WriteLine("$($t0.ToString('HH:mm:ss')),$($v -join ',')")
        $n++
        $left = 1000 - ((Get-Date) - $t0).TotalMilliseconds
        if ($left -gt 0) { Start-Sleep -Milliseconds $left }
    }
} finally { $sw.Close() }
"done: $n rows"
