# Makes a large, see-through picture of each XAML file in a folder, with the part of Windows that the app is drawn with.
param([string]$Folder, [double]$Width = 1200)
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
foreach ($file in Get-ChildItem $Folder -Filter *.xaml) {
    $canvas = [Windows.Markup.XamlReader]::Parse([IO.File]::ReadAllText($file.FullName))
    $scale = $Width / $canvas.Width
    $canvas.LayoutTransform = New-Object Windows.Media.ScaleTransform $scale, $scale
    $size = New-Object Windows.Size $Width, ($canvas.Height * $scale)
    $canvas.Measure($size); $canvas.Arrange((New-Object Windows.Rect $size)); $canvas.UpdateLayout()
    $picture = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]$size.Width), ([int]$size.Height), 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $picture.Render($canvas)
    $png = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($picture))
    $out = [IO.File]::Create([IO.Path]::ChangeExtension($file.FullName, ".png")); $png.Save($out); $out.Close()
}
