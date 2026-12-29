param($exe, $t)
# Checks the parts behind the window with the real network. Shows nothing on the screen and sends only small pings and DNS questions.
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Xaml
[void][Reflection.Assembly]::LoadFrom($exe)
$watch = [Diagnostics.Stopwatch]::StartNew()
foreach ($step in 'Router', 'Provider', 'Abroad') { $f = [PingShift.Diagnose]::$step.Invoke().Result; "{0,-9} ping {1,-14} loss {2,-5} grade {3}  {4}" -f $step, $f.Ping, $f.Loss, $f.Grade, $f.Text }
"diagnostics took $([math]::Round($watch.Elapsed.TotalSeconds, 1)) s"
$watch.Restart(); $list = [PingShift.GameList]::Find(); "games found in $($watch.ElapsedMilliseconds) ms:"
$list | ForEach-Object { "  {0,-20} installed {1,-5} relay {2,-5} picture {3}" -f $_.Name, $_.Installed, $_.Supported, [bool]$_.Art }
"missing relay file handled: $(-not (New-Object PingShift.RelayProcess "$t\nothing.exe").Start('203.0.113.7:51900', "$t\none.key"))"
New-Item -ItemType Directory -Force "$t\checks" | Out-Null
$ui = New-Object PingShift.Ui (Split-Path $exe), "$t\checks"; $w = $ui.Window
$w.FindName('Server').Text = '203.0.113.9'; $w.FindName('Cities').Children[1].IsChecked = $true
"typed address and city are saved: $((Get-Content "$t\checks\settings.txt") -join ' ')"
$w.FindName('Search').Text = 'dota'; "searching opens the Games page: $($w.FindName('PageGames').Visibility -eq 'Visible')"
$w.FindName('NavTest').IsChecked = $true; "menu opens Diagnostics and hides Games: $($w.FindName('PageTest').Visibility -eq 'Visible' -and $w.FindName('PageGames').Visibility -ne 'Visible')"
"start with Windows is off until asked: $($w.FindName('SetStart').IsChecked -eq $false)"
