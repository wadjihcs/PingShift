param($exe, $t)
# Shows the real window, maximized window, corner message and tray window for a few seconds, and takes pictures. Not during a match.
if (Get-Process 'League of Legends' -ErrorAction SilentlyContinue) { 'A match is running, so nothing was shown.'; return }
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Xaml, System.Drawing
[void][Reflection.Assembly]::LoadFrom($exe)
$app = New-Object Windows.Application; $app.ShutdownMode = 'OnExplicitShutdown'
$ui = New-Object PingShift.Ui (Split-Path $exe), "$t\screen"; $w = $ui.Window; $w.ShowActivated = $false; $w.Topmost = $true
function Shot($x, $name) {
  $p = $x.PointToScreen((New-Object Windows.Point 0, 0)); $q = $x.PointToScreen((New-Object Windows.Point $x.ActualWidth, $x.ActualHeight))
  $b = New-Object Drawing.Bitmap ([int]($q.X - $p.X)), ([int]($q.Y - $p.Y)); $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen([int]$p.X, [int]$p.Y, 0, 0, $b.Size); $b.Save("$t\$name.png"); "$name $($b.Width)x$($b.Height)"
}
$ui.Run(); $w.Show()
$steps = New-Object Collections.Queue
$steps.Enqueue({ Shot $w 'screen-window'; $w.WindowState = 'Maximized' })
$steps.Enqueue({ Shot $w 'screen-max'; $w.WindowState = 'Normal'; $w.Hide(); $ui.Toast('League of Legends is open', 'Turn the relay on before champion select.') })
$steps.Enqueue({ $n = @($app.Windows | Where-Object { $_.IsVisible })[0]; Shot $n 'screen-toast'; $ui.ShowMini(); })
$steps.Enqueue({ $m = $ui.MakeMini(); if ($m.IsVisible) { Shot $m 'screen-tray' } else { 'tray window lost focus and closed itself' } })
$timer = New-Object Windows.Threading.DispatcherTimer; $timer.Interval = [TimeSpan]::FromSeconds(1.5)
$timer.Add_Tick({ if ($steps.Count) { & $steps.Dequeue() | Out-Host } else { $app.Shutdown() } })
$timer.Start(); [void]$app.Run(); $ui.Leave()
