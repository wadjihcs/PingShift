param($exe,$t)
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Xaml
[void][Reflection.Assembly]::LoadFrom($exe)
$ui = New-Object LeagueRelay.Ui $t
$c = $ui.Window.Content; $ui.Window.Content = $null
$b = New-Object Windows.Controls.Border; $b.Background = $ui.Window.Background; $b.Width = 420; $b.Resources = $ui.Window.Resources; $b.Child = $c
[Windows.Documents.TextElement]::SetForeground($b, $ui.Window.Foreground); [Windows.Documents.TextElement]::SetFontFamily($b, $ui.Window.FontFamily); [Windows.Documents.TextElement]::SetFontSize($b, 14)
function Shot($name) {
  $b.Measure((New-Object Windows.Size 420, ([double]::PositiveInfinity))); $b.Arrange((New-Object Windows.Rect $b.DesiredSize)); $b.UpdateLayout()
  $r = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]420), ([int]$b.ActualHeight), 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $r.Render($b)
  $e = New-Object Windows.Media.Imaging.PngBitmapEncoder; $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($r)); $f = [IO.File]::Create("$t\$name.png"); $e.Save($f); $f.Close()
}
$g = [LeagueRelay.GamePing]::Read([LeagueRelay.GamePing]::FindLogs(), 30)
"real log: $($g.Values.Count) readings, latest $([math]::Round($g.Latest)), written $($g.Written)"
$S = [LeagueRelay.RelayState]
$ui.ShowGame($g, $g.Written.AddSeconds(4)); $ui.ShowRelay($S::Off, $null, [NullString]::Value, $false); Shot '1-setup'
$ui.ShowGame($g, $g.Written.AddMinutes(5)); $ui.ShowRelay($S::Off, $null, [NullString]::Value, $true); Shot '2-ready'
$p = [LeagueRelay.PathStatus]::Parse('status in_use=31:0,61:2 all=61:0,31:0,307:2,61:0,245:9,214:0,92:0,61:0,348:0,92:0,61:0,-:100,205:0,285:0,248:0,37:0')
$ok = New-Object LeagueRelay.GamePing; $ok.Written = Get-Date; 1..30 | ForEach-Object { $ok.Values.Add($(if ($_ -lt 16) { 150 + $_ % 4 * 5 } else { 52 + $_ % 3 })) }
$ui.ShowGame($ok, (Get-Date)); $ui.ShowRelay($S::On, $p, [NullString]::Value, $true); Shot '3-on'
$ui.ShowRelay($S::NoReply, $p, "The server stopped answering. If it doesn't come back, turn the relay off to play over your normal connection.", $true); Shot '4-noreply'
"bad lines rejected: $($null -eq [LeagueRelay.PathStatus]::Parse('hello') -and $null -eq [LeagueRelay.PathStatus]::Parse($null))"
$set = New-Object LeagueRelay.Settings "$t\x.txt"; foreach ($a in '1.2','203.0.113.7','abc','203.0.113.7 & calc','::1','999.1.1.1') { $set.Server = $a; "address '$a' accepted: $($set.HasServer)" }
[LeagueRelay.Tunnel]::UpCommand('C:\Users\A B\league.conf'); [LeagueRelay.Tunnel]::DownCommand(); "tunnel up: $([LeagueRelay.Tunnel]::IsUp)"
