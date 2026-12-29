param($exe, $t)
# Checks what the app does while the relay is on and its server dies, or the match gets no answer. Needs no server, and asks
# for no permission: without the service there is nothing to switch off.
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Xaml,System.Drawing
[void][Reflection.Assembly]::LoadFrom($exe)
$any = [Reflection.BindingFlags]'Instance,NonPublic,Public'; $app = New-Object Windows.Application
[Threading.SynchronizationContext]::SetSynchronizationContext((New-Object Windows.Threading.DispatcherSynchronizationContext))
$ui = New-Object PingShift.Ui (Split-Path $exe), "$t\watch"; $type = $ui.GetType()
function Get-Part($n) { $type.GetField($n, $any).GetValue($ui) }
function Set-Part($n, $v) { $type.GetField($n, $any).SetValue($ui, $v) }
function Step {
  $task = $type.GetMethod('Check', $any).Invoke($ui, $null); $end = (Get-Date).AddSeconds(12)
  while (-not $task.IsCompleted -and (Get-Date) -lt $end) { [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([Action]{}, 'Background'); Start-Sleep -Milliseconds 20 }
  "state $(Get-Part 'state'), misses $(Get-Part 'misses'), error '$($task.Exception)'"
}
Set-Part 'state' ([PingShift.RelayState]::On)
# Without a running relay the first look is enough.
"relay gone: $(Step)"
"message: $(Get-Part 'message')"
foreach ($s in 'Stopping', 'NoReply', 'Off') { Set-Part 'misses' 2; Set-Part 'state' ([PingShift.RelayState]::$s); "while ${s}: $(Step)" }
# Whether the match's traffic arrives: bytes received at a number of seconds after turning on.
$listen = $type.GetMethod('Listen', $any); $zero = [DateTime]::UtcNow
function Hear($name, $playing, $points) {
  Set-Part 'state' ([PingShift.RelayState]::On); Set-Part 'message' $null; Set-Part 'playing' $playing; Set-Part 'heard' ([long]500); Set-Part 'heardAt' $zero
  $said = foreach ($p in $points) { [void]$listen.Invoke($ui, @([long]$p[1], $zero.AddSeconds($p[0]))); if (Get-Part 'message') { "$($p[0])s: silent" } else { "$($p[0])s: fine" } }
  "${name}: $($said -join ', ')"
}
Hear 'match flows' $true @(@(2, 9000), @(20, 90000), @(40, 180000))
Hear 'nothing but a handshake, then it flows' $true @(@(10, 500), @(19, 592), @(21, 592), @(30, 592), @(32, 5000))
Hear 'flow stops' $true @(@(2, 9000), @(12, 9000), @(23, 9092))
Hear 'no match' $false @(@(10, 500), @(60, 592))
Hear 'match ends while silent' $true @(@(21, 500), @(22, 500)); Set-Part 'playing' $false; [void]$listen.Invoke($ui, @([long]500, $zero.AddSeconds(24))); "  then message '$(Get-Part 'message')'"
# A match on a server the relay takes, with no answer for 20 s, is given its normal route back. Another server's match is left alone.
$relay = Get-Part 'relay'; $sleep = Start-Process ping.exe -ArgumentList '-n','60','127.0.0.1' -WindowStyle Hidden -PassThru; $sleepId = $sleep.Id
$relay.GetType().GetField('process', $any).SetValue($relay, $sleep); $relay.GetType().GetField('at', $any).SetValue($relay, [DateTime]::UtcNow.AddMinutes(5))
$relay.Status = [PingShift.PathStatus]::Parse('status in_use=41:0 all=41:0 open=1002 received=500')
foreach ($m in '104.160.141.3', '162.249.72.5') {
  Set-Part 'state' ([PingShift.RelayState]::On); Set-Part 'message' $null; Set-Part 'misses' 0; Set-Part 'playing' $true; Set-Part 'match' $m; Set-Part 'taken' ([string[]]@('162.249.72.5'))
  Set-Part 'heard' ([long]500); Set-Part 'heardAt' ([DateTime]::UtcNow.AddSeconds(-21)); "silent match on ${m}: $(Step), says '$(Get-Part 'message')'"
}
$ui.Leave(); "stand-in for the relay ended: $(-not (Get-Process -Id $sleepId -ErrorAction SilentlyContinue))"
