<#
Draws Wakeful's three tray icons and saves them as .ico files next to this script.
This script is the source artwork. Run it again after changing a shape or color:

    pwsh assets/generate-icons.ps1

Shapes are drawn on a 16 x 16 grid and scaled up, because 16 pixels is the usual tray size.
The dark tile keeps each icon readable on both light and dark taskbars.
#>
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$tile = [Drawing.ColorTranslator]::FromHtml('#05070D')
$cyan = [Drawing.ColorTranslator]::FromHtml('#27D3E0')
$gray = [Drawing.ColorTranslator]::FromHtml('#8CA6AD')
$sizes = 16, 20, 24, 32, 40, 48, 64, 256

# Bright filled eye: Wakeful is keeping the PC awake.
function Add-OpenEye($graphics) {
    $shape = [Drawing.Drawing2D.GraphicsPath]::new()
    $shape.AddBezier(1, 8, 4, 2, 12, 2, 15, 8)
    $shape.AddBezier(15, 8, 12, 14, 4, 14, 1, 8)
    $graphics.FillPath([Drawing.SolidBrush]::new($cyan), $shape)
    $graphics.FillEllipse([Drawing.SolidBrush]::new($tile), 5.5, 5.5, 5, 5)
}

# Half-closed outline: switched on, waiting for the schedule.
function Add-HalfClosedEye($graphics) {
    $pen = [Drawing.Pen]::new($cyan, 1.5)
    $graphics.DrawLine($pen, 1, 7, 15, 7)
    $graphics.DrawBezier($pen, 1.5, 7, 4, 14, 12, 14, 14.5, 7)
    $graphics.FillPie([Drawing.SolidBrush]::new($cyan), 5.5, 4.5, 5, 5, 0, 180)
}

# Closed gray eye with lashes: idle or paused.
function Add-ClosedEye($graphics) {
    $pen = [Drawing.Pen]::new($gray, 1.5)
    $graphics.DrawBezier($pen, 1.5, 6, 4, 11, 12, 11, 14.5, 6)
    $graphics.DrawLine($pen, 8, 10, 8, 13)
    $graphics.DrawLine($pen, 4, 9, 2.8, 11.5)
    $graphics.DrawLine($pen, 12, 9, 13.2, 11.5)
}

# Draws one size and returns it as PNG bytes.
function Get-PngBytes([scriptblock] $draw, [int] $size) {
    $bitmap = [Drawing.Bitmap]::new($size, $size)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = 'AntiAlias'
    $graphics.PixelOffsetMode = 'Half'    # Centers shapes on the pixel grid
    $graphics.Clear($tile)
    $graphics.ScaleTransform($size / 16, $size / 16)
    & $draw $graphics

    $stream = [IO.MemoryStream]::new()
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $bitmap.Dispose()
    return , $stream.ToArray()
}

# An .ico file is a 6-byte header, a 16-byte entry per image, then the images themselves.
function Save-Icon([string] $name, [scriptblock] $draw) {
    $images = foreach ($size in $sizes) { , (Get-PngBytes $draw $size) }
    $writer = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot/$name.ico"))

    $writer.Write([uint16] 0)             # Reserved
    $writer.Write([uint16] 1)             # 1 = icon
    $writer.Write([uint16] $sizes.Count)

    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dimension = [byte] ($sizes[$i] % 256)      # 0 means 256
        $writer.Write($dimension)                   # Width
        $writer.Write($dimension)                   # Height
        $writer.Write([uint16] 0)                   # No palette, reserved
        $writer.Write([uint16] 1)                   # Color planes
        $writer.Write([uint16] 32)                  # Bits per pixel
        $writer.Write([uint32] $images[$i].Length)
        $writer.Write([uint32] $offset)
        $offset += $images[$i].Length
    }

    foreach ($image in $images) { $writer.Write([byte[]] $image) }
    $writer.Dispose()
    Write-Host "Saved $name.ico"
}

Save-Icon 'active' ${function:Add-OpenEye}
Save-Icon 'waiting' ${function:Add-HalfClosedEye}
Save-Icon 'idle' ${function:Add-ClosedEye}
