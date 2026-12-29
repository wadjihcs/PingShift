# Draws the app's icon into icon.ico. Only needed again if the logo changes. Run with: powershell -STA -File desktop\assets\icon.ps1
Add-Type -AssemblyName PresentationCore, WindowsBase
$images = foreach ($size in 16, 24, 32, 48, 256) {
    $v = New-Object Windows.Media.DrawingVisual; $d = $v.RenderOpen(); $k = $size / 32.0
    $d.PushTransform((New-Object Windows.Media.ScaleTransform $k, $k))
    $base = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(9, 11, 16)); $cyan = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(0, 229, 255))
    $pen = New-Object Windows.Media.Pen $cyan, 3; $pen.StartLineCap = 'Round'; $pen.EndLineCap = 'Round'
    $d.DrawRoundedRectangle($base, $null, (New-Object Windows.Rect 0, 0, 32, 32), 7, 7)
    $d.DrawGeometry($null, $pen, [Windows.Media.Geometry]::Parse('M10.5,21.5 C17,19 13,13 21.5,10.5'))
    $d.DrawEllipse($null, $pen, (New-Object Windows.Point 8, 22.5), 3, 3); $d.DrawEllipse($null, $pen, (New-Object Windows.Point 24, 9.5), 3, 3)
    $d.Pop(); $d.Close()
    $r = New-Object Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $r.Render($v)
    $e = New-Object Windows.Media.Imaging.PngBitmapEncoder; $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($r)); $m = New-Object IO.MemoryStream; $e.Save($m)
    , @($size, $m.ToArray())
}
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count); $at = 6 + 16 * $images.Count
foreach ($i in $images) { $b = [byte]($i[0] % 256); $w.Write($b); $w.Write($b); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$i[1].Length); $w.Write([uint32]$at); $at += $i[1].Length }
foreach ($i in $images) { $w.Write([byte[]]$i[1]) }
[IO.File]::WriteAllBytes("$PSScriptRoot\icon.ico", $out.ToArray()); "icon.ico $($out.Length) bytes"
