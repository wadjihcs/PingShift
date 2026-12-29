param($exe,$t)
# Draws every state of the window to pictures, without opening it.
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Xaml
[void][Reflection.Assembly]::LoadFrom($exe)
$ui = New-Object LeagueRelay.Ui (Split-Path $exe), "$t\data"
$w = $ui.Window; $c = $w.Content; $w.Content = $null
$b = New-Object Windows.Controls.Border; $b.Resources = $w.Resources; $b.Child = $c
$b.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Ground'); $b.SetResourceReference([Windows.Documents.TextElement]::ForegroundProperty, 'Ink')
[Windows.Documents.TextElement]::SetFontFamily($b, $w.FontFamily); [Windows.Documents.TextElement]::SetFontSize($b, 14); $b.UseLayoutRounding = $true
function Shot($name) {
  $b.Measure((New-Object Windows.Size 764, ([double]::PositiveInfinity))); $b.Arrange((New-Object Windows.Rect $b.DesiredSize)); $b.UpdateLayout()
  $r = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]$b.ActualWidth), ([int]$b.ActualHeight), 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $r.Render($b)
  $e = New-Object Windows.Media.Imaging.PngBitmapEncoder; $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($r)); $f = [IO.File]::Create("$t\$name.png"); $e.Save($f); $f.Close()
  "$name $([int]$b.ActualWidth)x$([int]$b.ActualHeight)"
}
$null_ = [NullString]::Value; $S = [LeagueRelay.RelayState]
$g = [LeagueRelay.GamePing]::Read([LeagueRelay.GamePing]::FindLogs(), 30)
$jump = New-Object LeagueRelay.GamePing; $jump.Written = Get-Date; 1..30 | ForEach-Object { $jump.Values.Add($(if ($_ -gt 9 -and $_ -lt 20) { 52 + $_ % 3 } else { 146 + $_ % 4 * 5 })) }
$ok = New-Object LeagueRelay.GamePing; $ok.Written = Get-Date; 1..30 | ForEach-Object { $ok.Values.Add($(if ($_ -lt 12) { 150 + $_ % 4 * 5 } else { 52 + $_ % 3 })) }
$p = [LeagueRelay.PathStatus]::Parse('status in_use=31:0,61:2 all=61:0,31:0,307:2,61:0,245:9,214:0,92:0,61:0,348:0,92:0,61:0,-:100,205:0,285:0,248:0,37:0')
$dead = [LeagueRelay.PathStatus]::Parse('status in_use=-:100,-:100 all=-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100,-:100')
foreach ($night in $true, $false) {
  $m = if ($night) { 'dark' } else { 'light' }; $ui.Theme($night)
  $ui.ShowGame($jump, (Get-Date)); $ui.ShowRelay($S::Off, $null, $null_, $false, $null_); Shot "$m-1-setup-lagging"
  $ui.ShowGame($g, $g.Written.AddMinutes(5)); $ui.ShowRelay($S::Off, $null, $null_, $false, 'ShadowPing'); Shot "$m-2-shadowping"
  $ui.Editing = $false
  $ui.ShowRelay($S::Off, $null, $null_, $true, $null_); Shot "$m-3-ready"
  $ui.ShowRelay($S::Off, $null, $null_, $true, 'ShadowPing'); Shot "$m-4-blocked"
  $ui.ShowGame($ok, (Get-Date)); $ui.ShowRelay($S::On, $p, $null_, $true, $null_); Shot "$m-5-on"
  $ui.ShowRelay($S::NoReply, $dead, "The server stopped answering. If it doesn't come back, turn the relay off to play over your normal connection.", $true, $null_); Shot "$m-6-noreply"
  $ui.ShowGame($null, (Get-Date)); $ui.ShowRelay($S::Off, $null, $null_, $false, $null_); Shot "$m-7-empty"
}
"bad lines rejected: $($null -eq [LeagueRelay.PathStatus]::Parse('hello') -and $null -eq [LeagueRelay.PathStatus]::Parse($null))"
$set = New-Object LeagueRelay.Settings $t; foreach ($a in '1.2','203.0.113.7','abc','203.0.113.7 & calc','::1','999.1.1.1') { $set.Server = $a; "address '$a' accepted: $($set.HasServer)" }
"other tunnel now: $([LeagueRelay.OtherTunnel]::Find()); own tunnel up: $([LeagueRelay.Tunnel]::IsUp)"
