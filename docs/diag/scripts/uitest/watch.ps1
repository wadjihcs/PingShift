param($exe, $t)
# Checks what the app does while the relay is on and its server dies. Give it a build whose StopTunnel only returns: with the
# real one Windows would ask for permission, because this PC may have no tunnel.
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Xaml,System.Drawing
[void][Reflection.Assembly]::LoadFrom($exe)
$any = [Reflection.BindingFlags]'Instance,NonPublic,Public'; $app = New-Object Windows.Application
$ui = New-Object PingShift.Ui (Split-Path $exe), "$t\watch"; $type = $ui.GetType()
function Get-Part($n) { $type.GetField($n, $any).GetValue($ui) }
function Set-Part($n, $v) { $type.GetField($n, $any).SetValue($ui, $v) }
function Step {
  $task = $type.GetMethod('Check', $any).Invoke($ui, $null); $end = (Get-Date).AddSeconds(12)
  while (-not $task.IsCompleted -and (Get-Date) -lt $end) { [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([Action]{}, 'Background'); Start-Sleep -Milliseconds 20 }
  "state $(Get-Part 'state'), misses $(Get-Part 'misses'), error '$($task.Exception)'"
}
Set-Part 'state' ([PingShift.RelayState]::On)
1..3 | ForEach-Object { "miss ${_}: $(Step)" }
"message: $(Get-Part 'message')"
foreach ($s in 'Stopping', 'NoReply', 'Off') { Set-Part 'misses' 2; Set-Part 'state' ([PingShift.RelayState]::$s); "while ${s}: $(Step)" }
$ui.Leave()
