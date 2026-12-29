param([datetime]$Start,[string]$Out,[int]$Count=200,[switch]$SkipPathping)
while((Get-Date) -lt $Start){ Start-Sleep -Seconds ([math]::Max(1,[math]::Min(30,($Start-(Get-Date)).TotalSeconds))) }
New-Item -ItemType Directory -Force $Out | Out-Null
$s=Get-Date -Format 'yyyy-MM-ddTHH-mm'
$server='162.249.72.5'
$f=Get-ChildItem 'D:\Riot Games\League of Legends\Logs\GameLogs\*\*_netstats.csv' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if($f){ $ip=(Get-Content $f.FullName -TotalCount 3 | ConvertFrom-Csv | Select-Object -Last 1).'network.peer_address'; if($ip -match '^\d+(\.\d+){3}$'){ $server=$ip } }
$ctx=@("started $(Get-Date -Format s)","server $server from $($f.Name)","League match running: $([bool](Get-Process 'League of Legends' -ErrorAction SilentlyContinue))")
$ctx+=Get-NetAdapter -Physical | ForEach-Object { "$($_.Name) $($_.Status) $($_.LinkSpeed)" }
$ctx+=netsh wlan show interfaces | Select-String '^\s+(Band|Channel|Signal|Rssi|Receive rate|Transmit rate)' | ForEach-Object { $_.Line.Trim() }
$ctx | Out-File "$Out\${s}_context.txt" -Encoding utf8
$jobs=@()
foreach($t in @(@('isp-hop1','10.104.25.101'),@('last-visible-hop','195.22.205.13'))){
  $jobs+=Start-Job { param($ip,$n,$f) ping -n $n $ip | Out-File $f -Encoding utf8 } -ArgumentList $t[1],$Count,"$Out\${s}_ping-$($t[0]).txt" }
foreach($z in 32,1400){ $jobs+=Start-Job { param($n,$z,$f) ping -n $n -l $z 192.168.1.1 | Out-File $f -Encoding utf8 } -ArgumentList ([int]($Count*1.5)),$z,"$Out\${s}_ping-router-${z}b.txt" }
$jobs+=Start-Job { param($ip,$f) tracert -d $ip | Out-File $f -Encoding utf8 } -ArgumentList $server,"$Out\${s}_tracert-server.txt"
if(-not $SkipPathping){ $jobs+=Start-Job { param($ip,$f) pathping -n $ip | Out-File $f -Encoding utf8 } -ArgumentList $server,"$Out\${s}_pathping-server.txt" }
$jobs | Wait-Job -Timeout 900 | Out-Null
"finished $(Get-Date -Format s); jobs: $(($jobs | ForEach-Object State) -join ',')" | Out-File "$Out\${s}_context.txt" -Append -Encoding utf8
$jobs | Remove-Job -Force
Get-ChildItem $Out -Filter "${s}_*" | ForEach-Object { "== $($_.Name)"; Get-Content $_.FullName | Select-Object -Last 14 }