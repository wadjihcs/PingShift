param($exe,$t,$relay)
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Xaml,System.Drawing
[void][Reflection.Assembly]::LoadFrom($exe)
$key="$t\keys\relay.key"; [IO.File]::WriteAllText($key, ('0123456789abcdef' * 4)); $game = @('127.9.9.9')
# 1. relay process: no server, then a server, then leftovers and a crash
$rp = New-Object PingShift.RelayProcess $relay
$rp.Start('127.0.0.1:51900', $key, $game); Start-Sleep 3; "no server: running $($rp.Running), answering $($rp.Answering)"
Copy-Item $relay "$t\server.exe" -Force; [IO.File]::WriteAllText("$t\clients.conf", "listen 127.0.0.1:51900`nclient $('0123456789abcdef' * 4)`n")
$srv = Start-Process "$t\server.exe" -ArgumentList 'server','"none.conf"' -PassThru -WindowStyle Hidden; Start-Sleep 1; "missing list: server exited $($srv.HasExited)"
$srv = Start-Process "$t\server.exe" -ArgumentList 'server',"`"$t\clients.conf`"" -PassThru -WindowStyle Hidden
Start-Sleep 3; "server up: answering $($rp.Answering), in use $($rp.Status.InUse.Count), all $($rp.Status.All.Count), ports open for the game $($rp.Status.Open)"
$rp2 = New-Object PingShift.RelayProcess $relay; $rp2.Start('127.0.0.1:51900', $key, $game); Start-Sleep 3
"second start replaced the first: old running $($rp.Running), new answering $($rp2.Answering)"
$srv.Kill(); Start-Sleep 5; "server gone: answering $($rp2.Answering)"
$rp2.Stop(); Start-Sleep 1; "left over: $(@(Get-Process pathrelay -ErrorAction SilentlyContinue | Where-Object Path -eq $relay).Count)"
$rp3 = New-Object PingShift.RelayProcess $relay; $rp3.Start('127.0.0.1:51900', "$t\none", $game); Start-Sleep 1; "bad key: running $($rp3.Running), says '$($rp3.Error)'"; $rp3.Stop()
# 2. the real window, off-screen and without taking the keyboard from anything
Add-Type -ReferencedAssemblies System.Drawing 'using System; using System.Runtime.InteropServices; public static class Grab { [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr w, out int id); public static string Front() { int id; GetWindowThreadProcessId(GetForegroundWindow(), out id); return System.Diagnostics.Process.GetProcessById(id).ProcessName; } }'
$front = [Grab]::Front()
$app = New-Object Windows.Application; $app.ShutdownMode = 'OnExplicitShutdown'
if (Test-Path "$t\live\settings.txt") { Remove-Item "$t\live\settings.txt" }   # an earlier run saved its own choices
$ui = New-Object PingShift.Ui (Split-Path $exe), "$t\live"
$w = $ui.Window; $w.WindowStartupLocation = 'Manual'; $w.Left = -9000; $w.Top = 0; $w.ShowActivated = $false; $w.ShowInTaskbar = $false
function Press($name) { $w.FindName($name).RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }
$ui.Run(); $w.Show()
$steps = New-Object Collections.Queue
$steps.Enqueue({ "window: '$($w.FindName('Badge').Text)', ping $($w.FindName('PingValue').Text), jitter $($w.FindName('JitterValue').Text), loss $($w.FindName('LossValue').Text), route $($w.FindName('RouteName').Text), size $([int]$w.ActualWidth)x$([int]$w.ActualHeight)"
  $w.FindName('NavTest').IsChecked = $true; Press 'RunTest'; "test button locked while testing: $(-not $w.FindName('RunTest').IsEnabled)" })
$steps.Enqueue({ })
$steps.Enqueue({ "test finished: $($w.FindName('RunTest').IsEnabled)";  })
$steps.Enqueue({ $w.Close(); "closing keeps it in the tray: hidden $(-not $w.IsVisible), still running $($null -ne [Windows.Application]::Current)"; $c = $w.FindName('SetTray'); $c.IsChecked = $false; Press 'SetTray'; "saved: $((Get-Content "$t\live\settings.txt") -join ' ')" })
$steps.Enqueue({ $w.Show(); $w.Close() })
$timer = New-Object Windows.Threading.DispatcherTimer; $timer.Interval = [TimeSpan]::FromSeconds(3)
$timer.Add_Tick({ if ($steps.Count) { & $steps.Dequeue() | Out-Host } else { 'DID NOT QUIT' | Out-Host; $app.Shutdown() } })
$timer.Start(); [void]$app.Run(); $ui.Leave()
"quit cleanly; program with the keyboard before: $front, after: $([Grab]::Front())"
