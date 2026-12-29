param([datetime]$End, [string]$Out)
# One row a second: router ping (32 and 1400 bytes), first ISP hop ping, Wi-Fi link speed, whether a match is running.
# -1 = no reply within 900 ms.
$ErrorActionPreference = 'Continue'
$p1 = New-Object Net.NetworkInformation.Ping
$p2 = New-Object Net.NetworkInformation.Ping
$p3 = New-Object Net.NetworkInformation.Ping
$small = New-Object byte[] 32
$big = New-Object byte[] 1400
function Get-Rtt($task) {
    try { $r = $task.GetAwaiter().GetResult(); if ($r.Status -eq 'Success') { return $r.RoundtripTime } } catch { }
    return -1
}
$sw = New-Object IO.StreamWriter($Out, $false, (New-Object Text.UTF8Encoding($false)))
$sw.AutoFlush = $true
$sw.WriteLine('time,router32_ms,router1400_ms,isp_hop_ms,link_rx_mbps,link_tx_mbps,in_match')
$i = 0; $rx = ''; $tx = ''; $game = 0
try {
    while ((Get-Date) -lt $End) {
        $t0 = Get-Date
        if ($i % 5 -eq 0) {
            $a = Get-NetAdapter -Name 'Wi-Fi' -ErrorAction SilentlyContinue
            if ($a) { $rx = $a.ReceiveLinkSpeed / 1e6; $tx = $a.TransmitLinkSpeed / 1e6 } else { $rx = ''; $tx = '' }
            $game = [int][bool](Get-Process -Name 'League of Legends' -ErrorAction SilentlyContinue)
        }
        $a1 = $p1.SendPingAsync('192.168.1.1', 900, $small)
        $a2 = $p2.SendPingAsync('192.168.1.1', 900, $big)
        $a3 = $p3.SendPingAsync('10.104.25.101', 900, $small)
        $v1 = Get-Rtt $a1; $v2 = Get-Rtt $a2; $v3 = Get-Rtt $a3
        $sw.WriteLine("$($t0.ToString('HH:mm:ss')),$v1,$v2,$v3,$rx,$tx,$game")
        $i++
        $left = 1000 - ((Get-Date) - $t0).TotalMilliseconds
        if ($left -gt 0) { Start-Sleep -Milliseconds $left }
    }
} finally { $sw.Close() }
"done: $i rows"
