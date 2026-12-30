# Draws the app icon and writes it as a multi-size .ico (and, with -Preview, as a PNG sheet).
# The mark is the one Presentation/Controls/Logo.cs draws inside the app: a gold tile cut like
# three piano keys. Keep the proportions in step with that file.
#
#   powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
param(
    [string]$Out = (Join-Path $PSScriptRoot '..\src\Batuta\Assets\batuta.ico'),
    [string]$Preview = ''
)

Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

$Sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$GoldTop = [Drawing.Color]::FromArgb(0xF9, 0xC6, 0x55)
$GoldBottom = [Drawing.Color]::FromArgb(0xEF, 0xA9, 0x27)
$GoldDeep = [Drawing.Color]::FromArgb(0xC9, 0x8A, 0x1B)
$Ink = [Drawing.Color]::FromArgb(0x1A, 0x12, 0x02)

function New-RoundedRect([single]$x, [single]$y, [single]$width, [single]$height, [single]$radius) {
    $d = [math]::Max(1, $radius * 2)
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $width - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $width - $d, $y + $height - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $height - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-Mark([int]$size) {
    $bitmap = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([Drawing.Color]::Transparent)

    # Large sizes leave a little air around the tile, like the other icons on the taskbar.
    $pad = if ($size -ge 48) { [math]::Round($size * 0.04) } else { 0 }
    $side = $size - 2 * $pad
    $tile = New-RoundedRect $pad $pad $side $side ($side * 0.24)
    $bounds = New-Object Drawing.RectangleF $pad, $pad, $side, $side
    $gold = New-Object Drawing.Drawing2D.LinearGradientBrush $bounds, $GoldTop, $GoldBottom, 90
    $g.FillPath($gold, $tile)
    $g.SetClip($tile)

    $keyWidth = [math]::Max(2, [math]::Round($side * 0.2))
    $keyHeight = [math]::Round($side * 0.58)
    $keyCorner = $side * 0.05
    $line = [math]::Max(1, [math]::Round($side * 0.045))
    $first = [math]::Round($side / 3 - $keyWidth / 2)
    $lefts = $first, ($side - $first - $keyWidth)

    $deep = New-Object Drawing.SolidBrush $GoldDeep
    $ink = New-Object Drawing.SolidBrush $Ink
    foreach ($left in $lefts) {
        $x = $pad + $left
        $middle = [math]::Floor($x + ($keyWidth - $line) / 2)
        $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::None
        $g.FillRectangle($deep, [single]$middle, [single]($pad + $keyHeight), [single]$line, [single]($side - $keyHeight))
        $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $key = New-RoundedRect $x ($pad - $keyCorner * 2) $keyWidth ($keyHeight + $keyCorner * 2) $keyCorner
        $g.FillPath($ink, $key)
        $key.Dispose()
    }

    $deep.Dispose(); $ink.Dispose(); $gold.Dispose(); $tile.Dispose(); $g.Dispose()
    return $bitmap
}

# One .ico image: a PNG for 256 px, a 32-bit bitmap for the rest (the form every tool reads).
function Get-IconImage([Drawing.Bitmap]$bitmap) {
    $size = $bitmap.Width
    $stream = New-Object IO.MemoryStream
    if ($size -ge 256) {
        $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
        return ,$stream.ToArray()
    }

    $area = New-Object Drawing.Rectangle 0, 0, $size, $size
    $data = $bitmap.LockBits($area, [Drawing.Imaging.ImageLockMode]::ReadOnly, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $pixels = New-Object byte[] ($size * $size * 4)
    [Runtime.InteropServices.Marshal]::Copy($data.Scan0, $pixels, 0, $pixels.Length)
    $bitmap.UnlockBits($data)

    $writer = New-Object IO.BinaryWriter $stream
    $maskRow = [int]([math]::Ceiling($size / 32.0) * 4)
    $writer.Write([int]40); $writer.Write([int]$size); $writer.Write([int]($size * 2))
    $writer.Write([int16]1); $writer.Write([int16]32); $writer.Write([int]0)
    $writer.Write([int]($pixels.Length + $maskRow * $size))
    $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0)
    for ($row = $size - 1; $row -ge 0; $row--) { $writer.Write($pixels, $row * $size * 4, $size * 4) }
    $writer.Write((New-Object byte[] ($maskRow * $size)))
    $writer.Flush()
    return ,$stream.ToArray()
}

$bitmaps = @($Sizes | ForEach-Object { New-Mark $_ })
$images = @($bitmaps | ForEach-Object { ,(Get-IconImage $_) })

$file = New-Object IO.MemoryStream
$icon = New-Object IO.BinaryWriter $file
$icon.Write([int16]0); $icon.Write([int16]1); $icon.Write([int16]$Sizes.Count)
$offset = 6 + 16 * $Sizes.Count
for ($i = 0; $i -lt $Sizes.Count; $i++) {
    $edge = if ($Sizes[$i] -ge 256) { 0 } else { $Sizes[$i] }
    $icon.Write([byte]$edge); $icon.Write([byte]$edge); $icon.Write([byte]0); $icon.Write([byte]0)
    $icon.Write([int16]1); $icon.Write([int16]32)
    $icon.Write([int]$images[$i].Length); $icon.Write([int]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $icon.Write($image) }
$icon.Flush()

$target = [IO.Path]::GetFullPath($Out)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
[IO.File]::WriteAllBytes($target, $file.ToArray())
Write-Output "Wrote $target ($($file.Length) bytes, $($Sizes.Count) sizes)"

if ($Preview) {
    $width = 24
    foreach ($size in $Sizes) { $width += $size + 24 }
    $sheet = New-Object Drawing.Bitmap $width, 304
    $g = [Drawing.Graphics]::FromImage($sheet)
    $g.Clear([Drawing.Color]::FromArgb(0x20, 0x20, 0x24))
    $g.FillRectangle([Drawing.Brushes]::WhiteSmoke, 0, 152, $width, 152)
    $x = 24
    foreach ($bitmap in $bitmaps) {
        if ($bitmap.Width -le 128) {
            $g.DrawImageUnscaled($bitmap, $x, 12)
            $g.DrawImageUnscaled($bitmap, $x, 164)
        } else {
            $g.DrawImage($bitmap, $x, 12, 128, 128)
            $g.DrawImage($bitmap, $x, 164, 128, 128)
        }
        $x += [math]::Min(128, $bitmap.Width) + 24
    }
    $g.Dispose()
    $sheet.Save([IO.Path]::GetFullPath($Preview), [Drawing.Imaging.ImageFormat]::Png)
    $sheet.Dispose()
    Write-Output "Wrote preview $Preview"
}
$bitmaps | ForEach-Object { $_.Dispose() }
