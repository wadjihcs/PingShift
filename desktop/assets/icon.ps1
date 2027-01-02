# Draws the app's icon into icon.ico: a cut silver plate with the S of the name. Only needed again if the look changes.
# Run with: powershell -STA -ExecutionPolicy Bypass -File desktop\assets\icon.ps1
param([string]$Out = "$PSScriptRoot\icon.ico")
$ErrorActionPreference = 'Stop'
$parts = 'PresentationCore', 'PresentationFramework', 'WindowsBase', 'System.Xaml'
Add-Type -AssemblyName $parts
# The plate and the letter are the same ones that the window draws.
Add-Type -ReferencedAssemblies $parts -Path ('Draw', 'Lettering', 'Metal' | ForEach-Object { "$PSScriptRoot\..\src\Presentation\Steel\$_.cs" })
$draw = [Skippr.Presentation.Steel.Draw]; $metal = [Skippr.Presentation.Steel.Metal]; $letters = [Skippr.Presentation.Steel.Letters]

# Each size has its own measures, so that the edges and the three bars of the S lie on whole pixels where they can.
$sizes = @(
    @{ Size = 16; Letter = 12; Cut = 3; Line = 0; Edge = 1 }
    @{ Size = 24; Letter = 16; Cut = 5; Line = 1; Edge = 1 }
    @{ Size = 32; Letter = 22; Cut = 7; Line = 1; Edge = 2 }
    @{ Size = 48; Letter = 32; Cut = 11; Line = 1; Edge = 3 }
    @{ Size = 256; Letter = 168; Cut = 56; Line = 4; Edge = 13 }
)

function New-Picture([double]$size, [double]$letter, [double]$cut, [double]$line, [double]$edge) {
    $visual = New-Object Windows.Media.DrawingVisual
    $c = $visual.RenderOpen()
    $outer = $draw::Corners([double[]]($cut, 0, $size, 0, $size, ($size - $cut), ($size - $cut), $size, 0, $size, 0, $cut))
    $c.DrawGeometry($draw::Paint('#14161D', 1), $null, $draw::Polygon($outer))
    $plate = $metal::Inset($outer, $line)
    $shape = $draw::Polygon($plate)
    $c.DrawGeometry($metal::Silver($shape.Bounds), $null, $shape)
    $metal::Edges($c, $plate, (New-Object Skippr.Presentation.Steel.Bevel $edge, '#545965', '#FFFFFF', $false))
    $k = $letter / 100
    $c.PushTransform((New-Object Windows.Media.MatrixTransform $k, 0, 0, $k, (($size - $letters::Places('S')[1] * $k) / 2), (($size - $letter) / 2)))
    $letters::Word($c, 'S', $draw::Paint('#14161D', 1))
    $c.Close()
    $picture = New-Object Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $picture.Render($visual)
    $png = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($picture))
    $bytes = New-Object IO.MemoryStream
    $png.Save($bytes)
    , $bytes.ToArray()
}

$pictures = @($sizes | ForEach-Object { , (New-Picture $_.Size $_.Letter $_.Cut $_.Line $_.Edge) })
$file = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $file
foreach ($number in 0, 1, $sizes.Count) { $w.Write([uint16]$number) }
$at = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $side = [byte]($sizes[$i].Size % 256)           # 0 stands for 256
    $w.Write($side); $w.Write($side); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pictures[$i].Length); $w.Write([uint32]$at)
    $at += $pictures[$i].Length
}
foreach ($picture in $pictures) { $w.Write([byte[]]$picture) }
[IO.File]::WriteAllBytes($Out, $file.ToArray())
"$Out $($file.Length) bytes"
