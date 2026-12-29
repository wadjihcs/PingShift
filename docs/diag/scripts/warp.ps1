$w='C:\Program Files\Cloudflare\Cloudflare WARP\warp-cli.exe'; $s=Split-Path $PSCommandPath
function Test-Match { [bool](Get-Process 'League of Legends' -ErrorAction SilentlyContinue) }
function Get-Trace { try { ((Invoke-WebRequest -UseBasicParsing 'https://1.1.1.1/cdn-cgi/trace' -TimeoutSec 5).Content -split "`n" | Select-String '^(colo|warp)=') -join ' ' } catch { 'no internet' } }
$end=(Get-Date).AddMinutes(75); $quiet=0
while($quiet -lt 15){ if((Get-Date) -gt $end){ 'Gave up: still in a match after 75 minutes. Cloudflare left off.'; exit }; if(Test-Match){$quiet=0}else{$quiet++}; Start-Sleep 1 }
"match closed $(Get-Date -Format 'HH:mm:ss')"; "--- OFF: $(Get-Trace)"; python "$s\tls.py"
if(Test-Match){ 'A new match started. Cloudflare left off.'; exit }
& $w --accept-tos connect; $ok=$false
for($i=0;$i -lt 25;$i++){ Start-Sleep 1; if((& $w --accept-tos status) -match 'Connected' -and (Get-Trace) -match 'warp=(on|plus)'){ $ok=$true; break } }
if(-not $ok){ & $w --accept-tos status; & $w --accept-tos disconnect; "Did not connect, so it was turned off again. $(Get-Trace)"; exit }
"--- ON $(Get-Date -Format 'HH:mm:ss'): $(Get-Trace)"; python "$s\tls.py"
"--- route to the match server"; Find-NetRoute -RemoteIPAddress 162.249.72.5 | Select-Object -First 1 | ForEach-Object { $_.InterfaceAlias }
& $w --accept-tos tunnel stats | Select-String 'protocol|latency|loss' | ForEach-Object Line
"finished $(Get-Date -Format 'HH:mm:ss'), Cloudflare left on; match running: $(Test-Match)"
