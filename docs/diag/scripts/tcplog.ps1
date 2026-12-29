param([datetime]$End, [string]$Out, [int]$EverySeconds = 10)
# TCP connect time (one round trip) next to a ping taken at the same moment. -1 = no answer within 900 ms.
(Get-Process -Id $PID).PriorityClass = 'BelowNormal'
$hosts = [ordered]@{ madrid = 'mad-es-ping.vultr.com'; paris = 'par-fr-ping.vultr.com'; frankfurt = 'fra-de-ping.vultr.com'; hetzner = 'fsn1-speed.hetzner.com'; ovh = 'proof.ovh.net'; cloudflare = '1.1.1.1' }
$names = @($hosts.Keys); $ip = @{}; $ping = @{}
foreach ($n in $names) {
    $ip[$n] = [Net.Dns]::GetHostAddresses($hosts[$n]) | Where-Object { $_.AddressFamily -eq 'InterNetwork' } | Select-Object -First 1
    $ping[$n] = New-Object Net.NetworkInformation.Ping
}
function Get-TcpMs($addr) {
    $s = New-Object Net.Sockets.Socket([Net.Sockets.AddressFamily]::InterNetwork, [Net.Sockets.SocketType]::Stream, [Net.Sockets.ProtocolType]::Tcp)
    try {
        $w = [Diagnostics.Stopwatch]::StartNew()
        $r = $s.BeginConnect($addr, 443, $null, $null)
        if ($r.AsyncWaitHandle.WaitOne(900) -and $s.Connected) { return [int]$w.Elapsed.TotalMilliseconds }
        return -1
    } catch { return -1 } finally { $s.Close() }
}
$sw = New-Object IO.StreamWriter($Out, $false, (New-Object Text.UTF8Encoding($false)))
$sw.AutoFlush = $true
$sw.WriteLine('time,' + (($names | ForEach-Object { "${_}_tcp,${_}_ping" }) -join ','))
try {
    while ((Get-Date) -lt $End) {
        $t0 = Get-Date
        $v = foreach ($n in $names) {
            $task = $ping[$n].SendPingAsync($ip[$n], 900)
            Get-TcpMs $ip[$n]
            try { $p = $task.GetAwaiter().GetResult(); if ($p.Status -eq 'Success') { $p.RoundtripTime } else { -1 } } catch { -1 }
        }
        $sw.WriteLine("$($t0.ToString('HH:mm:ss')),$($v -join ',')")
        $left = 1000 * $EverySeconds - ((Get-Date) - $t0).TotalMilliseconds
        if ($left -gt 0) { Start-Sleep -Milliseconds $left }
    }
} finally { $sw.Close() }
"done"
