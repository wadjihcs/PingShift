param($exe, $t)
# Draws every page and state of the window to pictures, without opening it. Safe during a match.
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Xaml
# A copy of the app, so that made-up servers never land in the real one.
if (Test-Path "$t\copy") { Remove-Item -Recurse "$t\copy" }; Copy-Item -Recurse (Split-Path $exe) "$t\copy"; $app = "$t\copy"; if (Test-Path "$app\server.txt") { Remove-Item "$app\server.txt" }
[void][Reflection.Assembly]::LoadFrom("$app\PingShift.exe")
[Threading.SynchronizationContext]::SetSynchronizationContext((New-Object Windows.Threading.DispatcherSynchronizationContext))
function Wait-Task($task) {
  $until = (Get-Date).AddSeconds(40)
  while (-not $task.IsCompleted -and (Get-Date) -lt $until) {
    [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([Action]{ Start-Sleep -Milliseconds 20 }, [Windows.Threading.DispatcherPriority]::Background)
  }
  if ($task.IsFaulted) { "TASK FAILED: $($task.Exception.InnerException)" } elseif (-not $task.IsCompleted) { 'TASK TIMED OUT' }
}
function New-Ui($name, $lines, $server) {
  New-Item -ItemType Directory -Force "$t\$name" | Out-Null
  [IO.File]::WriteAllLines("$t\$name\settings.txt", [string[]]$lines)
  if ($server) { [IO.File]::WriteAllText("$app\server.txt", $server) }
  $script:ui = New-Object PingShift.Ui $app, "$t\$name"
  $w = $ui.Window; $c = $w.Content; $w.Content = $null
  $script:b = New-Object Windows.Controls.Border; $b.Resources = $w.Resources; $b.Child = $c; $b.Background = $w.Background; $b.UseLayoutRounding = $true
  [Windows.Documents.TextElement]::SetForeground($b, $w.Foreground); [Windows.Documents.TextElement]::SetFontFamily($b, $w.FontFamily); [Windows.Documents.TextElement]::SetFontSize($b, 14)
}
function Shot($name, $e = $b, $width = 1050, $height = 680) {
  $e.Measure((New-Object Windows.Size $width, $height)); $e.Arrange((New-Object Windows.Rect 0, 0, $width, $(if ([double]::IsInfinity($height)) { $e.DesiredSize.Height } else { $height }))); $e.UpdateLayout()
  $r = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]$e.ActualWidth), ([int]$e.ActualHeight), 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $r.Render($e)
  $p = New-Object Windows.Media.Imaging.PngBitmapEncoder; $p.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($r)); $f = [IO.File]::Create("$t\$name.png"); $p.Save($f); $f.Close()
}
function New-Match($ping, $jitter, $lost) {
  $g = New-Object PingShift.GamePing; $g.Written = Get-Date
  foreach ($i in 1..30) { $g.Values.Add((& $ping $i)); $g.Jitter.Add($jitter); $g.Lost.Add((& $lost $i)); $g.Sent.Add(300) }
  $g
}
$n = [NullString]::Value; $S = [PingShift.RelayState]; $now = Get-Date
$real = [PingShift.GamePing]::Read([PingShift.GamePing]::FindLogs(), 30)
"real reading: ping $($real.Latest), jitter $($real.Jitter[-1]), loss $($real.LossPercent) %, stable $($real.StablePercent) %, $($real.Values.Count) points"
$bad = New-Match { param($i) 146 + $i % 4 * 5 } 22 { param($i) if ($i % 5 -eq 0) { 9 } else { 0 } }
$good = New-Match { param($i) if ($i -lt 12) { 150 + $i % 4 * 5 } else { 48 + $i % 3 } } 2.4 { param($i) if ($i -eq 9) { 3 } else { 0 } }
$path = [PingShift.PathStatus]::Parse('status in_use=31:0,61:2 all=61:0,31:0,307:2,61:0,245:9,214:0,92:0,61:0,348:0,92:0,61:0,-:100,205:0,285:0,248:0,37:0 open=1002 received=5000')
$dead = [PingShift.PathStatus]::Parse('status in_use=-:100,-:100 all=-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100 open=1002 received=5000')

New-Ui 'fresh' @()
$ui.SetGame($bad, $now); $ui.Draw($S::Off, $null, $n, $false, $n); Shot '1-new-lagging'
$ui.SetGame($real, $real.Written); $ui.Draw($S::Off, $null, $n, $false, 'ShadowPing'); Shot '2-shadowping-live'
$ui.SetGame($null, $now); $ui.Draw($S::Off, $null, $n, $false, $n); Shot '3-no-data'
$ui.Go('relay'); Shot '4-relay-no-server'
$ui.Go('test'); Shot '5-test-empty'
0..3 | ForEach-Object { $ui.Row($_, $null) }; Shot '6-test-running'
$ui.Go('set'); Shot '7-settings'
Wait-Task ($ui.LoadGames()); $ui.Go('games'); Shot '8-games'

New-Ui 'used' @('normal=146.0') '203.0.113.7 Madrid'
$ui.SetGame($real, $real.Written.AddMinutes(5)); $ui.Draw($S::Off, $null, $n, $true, $n); Shot '9-ready-last-match'
$ui.Draw($S::Off, $null, $n, $true, 'ShadowPing'); Shot '10-blocked'
$ui.SetGame($good, $now); $ui.Draw($S::Starting, $null, 'Finding the fastest routes.', $true, $n); Shot '11-connecting'
$ui.Draw($S::On, $path, $n, $true, $n); Shot '12-on'
Shot '13-tray' $ui.MakeMini().Content 260 ([double]::PositiveInfinity)
$ui.Go('relay'); Shot '14-relay-on'; $ui.Go('dash')
$ui.Window.FindName('ViewWorld').IsChecked = $true; Shot '15-world'; $ui.Window.FindName('ViewNear').IsChecked = $true
$ui.SetGame($bad, $now); $ui.Draw($S::NoReply, $dead, "If it doesn't come back, turn the relay off to play normally.", $true, $n); Shot '16-no-reply'
foreach ($city in 'Marseille', 'Paris', 'Amsterdam') { New-Ui "city-$city" @('normal=146.0') "203.0.113.7 $city"; $ui.SetGame($good, $now); $ui.Draw($S::On, $path, $n, $true, $n); Shot "17-$city" }

"bad lines rejected: $($null -eq [PingShift.PathStatus]::Parse('hello') -and $null -eq [PingShift.PathStatus]::Parse('status in_use=1:0 all=1:0 open=x received=1') -and $null -eq [PingShift.PathStatus]::Parse($null))"
foreach ($a in '1.2', '203.0.113.7', 'abc', '203.0.113.7 & calc', '::1', '999.1.1.1', '') { [IO.File]::WriteAllText("$app\server.txt", $a); $p = New-Object PingShift.RelayServer $app; "server '$a' accepted: $($p.Exists) $($p.EndPoint)" }
$set = New-Object PingShift.Settings $t; $set.Installed = 'ABC'; $set.Tray = $false; $set.Normal = 146.2; $set.Save(); $back = New-Object PingShift.Settings $t
"settings survive: $($back.Installed -eq 'ABC' -and -not $back.Tray -and $back.Notify -and $back.Normal -eq 146.2)"
"other tunnel now: $([PingShift.OtherTunnel]::Find()); own tunnel up: $([PingShift.Tunnel]::IsUp)"
