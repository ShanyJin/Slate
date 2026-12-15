# Windows application icon matching the two strokes in the navigation rail.
Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(128,128)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = 'AntiAlias'
$graphics.Clear([Drawing.Color]::FromArgb(28,29,32))
$mint = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#81dfc6'))
$blue = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#97baff'))
$graphics.FillPolygon($mint, [Drawing.Point[]]@('10,68','42,12','118,12','102,40','58,40','42,68'))
$graphics.FillPolygon($blue, [Drawing.Point[]]@('118,60','86,116','10,116','26,88','70,88','86,60'))
$png = [IO.MemoryStream]::new()
$bitmap.Save($png,[Drawing.Imaging.ImageFormat]::Png)
$ico = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot '../.research/Slate.ico')))
try {
    $ico.Write([byte[]]@(0,0,1,0,1,0,128,128,0,0,1,0,32,0))
    $ico.Write([int]$png.Length)
    $ico.Write([int]22)
    $ico.Write($png.ToArray())
} finally {
    $ico.Dispose()
    $png.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
    $mint.Dispose()
    $blue.Dispose()
}
