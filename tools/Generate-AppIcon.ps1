param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\assets')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

function New-RoundedRectanglePath {
    param(
        [System.Drawing.RectangleF]$Rectangle,
        [single]$Radius
    )

    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $diameter = $Radius * 2

    $path.AddArc($Rectangle.Left, $Rectangle.Top, $diameter, $diameter, 180, 90)
    $path.AddArc($Rectangle.Right - $diameter, $Rectangle.Top, $diameter, $diameter, 270, 90)
    $path.AddArc($Rectangle.Right - $diameter, $Rectangle.Bottom - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($Rectangle.Left, $Rectangle.Bottom - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()

    return $path
}

function New-IconBitmap {
    param([int]$Size)

    $scale = $Size / 256.0
    $bitmap = [System.Drawing.Bitmap]::new(
        $Size,
        $Size,
        [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)

    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.Clear([System.Drawing.Color]::Transparent)

        $backgroundRectangle = [System.Drawing.RectangleF]::new(
            [single](12 * $scale),
            [single](12 * $scale),
            [single](232 * $scale),
            [single](232 * $scale))
        $backgroundPath = New-RoundedRectanglePath `
            -Rectangle $backgroundRectangle `
            -Radius ([single](52 * $scale))

        try {
            $backgroundBrush = [System.Drawing.SolidBrush]::new(
                [System.Drawing.Color]::FromArgb(255, 23, 31, 49))
            $borderPen = [System.Drawing.Pen]::new(
                [System.Drawing.Color]::FromArgb(210, 99, 153, 255),
                [single][Math]::Max(1, 4 * $scale))

            try {
                $graphics.FillPath($backgroundBrush, $backgroundPath)
                $graphics.DrawPath($borderPen, $backgroundPath)
            }
            finally {
                $borderPen.Dispose()
                $backgroundBrush.Dispose()
            }
        }
        finally {
            $backgroundPath.Dispose()
        }

        $sunRectangle = [System.Drawing.RectangleF]::new(
            [single](64 * $scale),
            [single](39 * $scale),
            [single](128 * $scale),
            [single](128 * $scale))
        $sunBrush = [System.Drawing.SolidBrush]::new(
            [System.Drawing.Color]::FromArgb(255, 241, 246, 255))
        $shadeBrush = [System.Drawing.SolidBrush]::new(
            [System.Drawing.Color]::FromArgb(255, 52, 66, 94))
        $sunOutline = [System.Drawing.Pen]::new(
            [System.Drawing.Color]::FromArgb(235, 217, 229, 255),
            [single][Math]::Max(1, 4 * $scale))

        try {
            $graphics.FillEllipse($sunBrush, $sunRectangle)
            $graphics.SetClip([System.Drawing.RectangleF]::new(
                [single](128 * $scale),
                [single](36 * $scale),
                [single](68 * $scale),
                [single](136 * $scale)))
            $graphics.FillEllipse($shadeBrush, $sunRectangle)
            $graphics.ResetClip()
            $graphics.DrawEllipse($sunOutline, $sunRectangle)
        }
        finally {
            $sunOutline.Dispose()
            $shadeBrush.Dispose()
            $sunBrush.Dispose()
        }

        $trackWidth = [single][Math]::Max(1.2, 10 * $scale)
        $trackPen = [System.Drawing.Pen]::new(
            [System.Drawing.Color]::FromArgb(210, 218, 227, 244),
            $trackWidth)
        $activeTrackPen = [System.Drawing.Pen]::new(
            [System.Drawing.Color]::FromArgb(255, 76, 139, 255),
            $trackWidth)

        try {
            $trackPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
            $trackPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
            $activeTrackPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
            $activeTrackPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

            $trackY = [single](197 * $scale)
            $graphics.DrawLine(
                $trackPen,
                [single](49 * $scale),
                $trackY,
                [single](207 * $scale),
                $trackY)
            $graphics.DrawLine(
                $activeTrackPen,
                [single](49 * $scale),
                $trackY,
                [single](146 * $scale),
                $trackY)
        }
        finally {
            $activeTrackPen.Dispose()
            $trackPen.Dispose()
        }

        $knobRadius = [single][Math]::Max(1.4, 17 * $scale)
        $knobBrush = [System.Drawing.SolidBrush]::new(
            [System.Drawing.Color]::FromArgb(255, 84, 151, 255))
        $knobOutline = [System.Drawing.Pen]::new(
            [System.Drawing.Color]::FromArgb(255, 226, 237, 255),
            [single][Math]::Max(1, 3 * $scale))

        try {
            $knobRectangle = [System.Drawing.RectangleF]::new(
                [single](146 * $scale - $knobRadius),
                [single](197 * $scale - $knobRadius),
                [single]($knobRadius * 2),
                [single]($knobRadius * 2))
            $graphics.FillEllipse($knobBrush, $knobRectangle)
            $graphics.DrawEllipse($knobOutline, $knobRectangle)
        }
        finally {
            $knobOutline.Dispose()
            $knobBrush.Dispose()
        }
    }
    finally {
        $graphics.Dispose()
    }

    return $bitmap
}

$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
[System.IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$frames = @()
$pngPath = Join-Path $OutputDirectory 'ScreenShade.png'

foreach ($size in $sizes) {
    $bitmap = New-IconBitmap -Size $size
    $memoryStream = [System.IO.MemoryStream]::new()

    try {
        $bitmap.Save($memoryStream, [System.Drawing.Imaging.ImageFormat]::Png)

        if ($size -eq 256) {
            $bitmap.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
        }

        $frames += [pscustomobject]@{
            Size = $size
            Bytes = $memoryStream.ToArray()
        }
    }
    finally {
        $memoryStream.Dispose()
        $bitmap.Dispose()
    }
}

$icoPath = Join-Path $OutputDirectory 'ScreenShade.ico'
$fileStream = [System.IO.File]::Create($icoPath)
$writer = [System.IO.BinaryWriter]::new($fileStream)

try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)

    $imageOffset = 6 + (16 * $frames.Count)
    foreach ($frame in $frames) {
        $dimension = if ($frame.Size -ge 256) { 0 } else { $frame.Size }
        $writer.Write([byte]$dimension)
        $writer.Write([byte]$dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frame.Bytes.Length)
        $writer.Write([uint32]$imageOffset)
        $imageOffset += $frame.Bytes.Length
    }

    foreach ($frame in $frames) {
        $writer.Write([byte[]]$frame.Bytes)
    }
}
finally {
    $writer.Dispose()
}

Write-Host "Generated $icoPath"
Write-Host "Generated $pngPath"
