# Disegna smile.ico: la stessa faccina di UI\Face.cs, con la bocca a boomerang.
Add-Type -AssemblyName PresentationCore, WindowsBase
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$sizes = 16, 20, 24, 32, 48, 64, 128, 256
$mouth = 'M -0.6,0.12 Q -0.42,0.14 -0.3,0.26 Q 0,0.48 0.3,0.26 Q 0.42,0.14 0.6,0.12 Q 0.66,0.24 0.56,0.34 Q 0,0.98 -0.56,0.34 Q -0.66,0.24 -0.6,0.12 Z'
$convert = [System.Windows.Media.BrushConverter]::new()
$yellow = $convert.ConvertFrom('#FFC72C'); $ink = $convert.ConvertFrom('#2A2118')

$images = foreach ($s in $sizes) {
    $v = [System.Windows.Media.DrawingVisual]::new()
    $dc = $v.RenderOpen()
    $dc.PushTransform([System.Windows.Media.MatrixTransform]::new($s * 0.49, 0, 0, $s * 0.49, $s / 2, $s / 2))
    $dc.DrawEllipse($yellow, $null, '0,0', 1, 1)
    $dc.DrawEllipse($ink, $null, '-0.34,-0.24', 0.13, 0.17)
    $dc.DrawEllipse($ink, $null, '0.34,-0.24', 0.13, 0.17)
    $dc.DrawGeometry($ink, $null, [System.Windows.Media.Geometry]::Parse($mouth))
    $dc.Close()
    $bmp = [System.Windows.Media.Imaging.RenderTargetBitmap]::new($s, $s, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($v)
    $png = [System.Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $m = [System.IO.MemoryStream]::new(); $png.Save($m)
    , $m.ToArray()
}

$out = [System.IO.BinaryWriter]::new([System.IO.File]::Create((Join-Path $here 'smile.ico')))
$out.Write([uint16]0); $out.Write([uint16]1); $out.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $side = [byte]($sizes[$i] % 256)
    $out.Write($side); $out.Write($side); $out.Write([uint16]0); $out.Write([uint16]1); $out.Write([uint16]32)
    $out.Write([uint32]$images[$i].Length); $out.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($b in $images) { $out.Write([byte[]]$b) }
$out.Close()
