param(
    [string]$PngPath = "OverlayUtility.App/Assets/app-icon.png",
    [string]$IcoPath = "OverlayUtility.App/Assets/app.ico"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

function New-RoundedRectanglePath {
    param(
        [float]$X,
        [float]$Y,
        [float]$Width,
        [float]$Height,
        [float]$Radius
    )

    $diameter = $Radius * 2
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.StartFigure() | Out-Null
    $path.AddArc($X, $Y, $diameter, $diameter, 180, 90) | Out-Null
    $path.AddArc($X + $Width - $diameter, $Y, $diameter, $diameter, 270, 90) | Out-Null
    $path.AddArc($X + $Width - $diameter, $Y + $Height - $diameter, $diameter, $diameter, 0, 90) | Out-Null
    $path.AddArc($X, $Y + $Height - $diameter, $diameter, $diameter, 90, 90) | Out-Null
    $path.CloseFigure() | Out-Null
    return $path
}

function New-LeafPath {
    param(
        [float]$CenterX,
        [float]$CenterY,
        [float]$Scale
    )

    $path = New-Object System.Drawing.Drawing2D.GraphicsPath

    $path.StartFigure() | Out-Null
    $path.AddBezier(
        $CenterX - (14 * $Scale), $CenterY + (6 * $Scale),
        $CenterX - (6 * $Scale),  $CenterY - (16 * $Scale),
        $CenterX + (18 * $Scale), $CenterY - (14 * $Scale),
        $CenterX + (20 * $Scale), $CenterY + (2 * $Scale)) | Out-Null
    $path.AddBezier(
        $CenterX + (20 * $Scale), $CenterY + (2 * $Scale),
        $CenterX + (6 * $Scale),  $CenterY + (16 * $Scale),
        $CenterX - (12 * $Scale), $CenterY + (16 * $Scale),
        $CenterX - (14 * $Scale), $CenterY + (6 * $Scale)) | Out-Null
    $path.CloseFigure() | Out-Null

    return $path
}

function New-IconBitmap {
    param(
        [int]$Size
    )

    $bitmap = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)

    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.Clear([System.Drawing.Color]::Transparent)

        $padding = $Size * 0.09
        $panelSize = $Size - ($padding * 2)
        $panelRadius = $Size * 0.22

        $panelPath = New-RoundedRectanglePath -X $padding -Y $padding -Width $panelSize -Height $panelSize -Radius $panelRadius

        try {
            $panelBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
                [System.Drawing.PointF]::new([float]$padding, [float]$padding),
                [System.Drawing.PointF]::new([float]($padding + $panelSize), [float]($padding + $panelSize)),
                [System.Drawing.Color]::FromArgb(255, 16, 24, 40),
                [System.Drawing.Color]::FromArgb(255, 11, 18, 32))
            $graphics.FillPath($panelBrush, $panelPath)
            $panelBrush.Dispose()

            $panelBorderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(88, 255, 255, 255), [Math]::Max(1.5, $Size * 0.012))
            $graphics.DrawPath($panelBorderPen, $panelPath)
            $panelBorderPen.Dispose()
        }
        finally {
            $panelPath.Dispose()
        }

        $lensCenterX = $Size * 0.48
        $lensCenterY = $Size * 0.55
        $lensRadius = $Size * 0.25
        $lensRect = [System.Drawing.RectangleF]::new(
            [float]($lensCenterX - $lensRadius),
            [float]($lensCenterY - $lensRadius),
            [float]($lensRadius * 2),
            [float]($lensRadius * 2))

        $ringWidth = [Math]::Max(2.0, $Size * 0.052)
        $ringColor = [System.Drawing.Color]::FromArgb(255, 140, 246, 255)
        $ringPen = New-Object System.Drawing.Pen($ringColor, $ringWidth)
        $graphics.DrawEllipse($ringPen, $lensRect)
        $ringPen.Dispose()

        $innerGlowRect = [System.Drawing.RectangleF]::new(
            [float]($lensRect.X + ($ringWidth * 0.8)),
            [float]($lensRect.Y + ($ringWidth * 0.8)),
            [float]($lensRect.Width - ($ringWidth * 1.6)),
            [float]($lensRect.Height - ($ringWidth * 1.6)))
        $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
        $glowPath.AddEllipse($innerGlowRect) | Out-Null
        $innerGlowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
        $innerGlowBrush.CenterColor = [System.Drawing.Color]::FromArgb(120, 132, 244, 255)
        $innerGlowBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(12, 132, 244, 255))
        $graphics.FillEllipse($innerGlowBrush, $innerGlowRect)
        $innerGlowBrush.Dispose()
        $glowPath.Dispose()

        $highlightPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(185, 255, 255, 255), [Math]::Max(1.0, $Size * 0.028))
        $highlightPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $highlightPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $graphics.DrawArc(
            $highlightPen,
            $lensRect.X + ($Size * 0.01),
            $lensRect.Y + ($Size * 0.01),
            $lensRect.Width - ($Size * 0.02),
            $lensRect.Height - ($Size * 0.02),
            214,
            88)
        $highlightPen.Dispose()

        $leafScale = $Size / 256.0
        $leafPath = New-LeafPath -CenterX ($Size * 0.72) -CenterY ($Size * 0.22) -Scale $leafScale

        try {
            $leafBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
                [System.Drawing.PointF]::new([float]($Size * 0.66), [float]($Size * 0.14)),
                [System.Drawing.PointF]::new([float]($Size * 0.82), [float]($Size * 0.30)),
                [System.Drawing.Color]::FromArgb(255, 181, 255, 236),
                [System.Drawing.Color]::FromArgb(255, 85, 233, 208))
            $graphics.FillPath($leafBrush, $leafPath)
            $leafBrush.Dispose()

            $leafPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(100, 255, 255, 255), [Math]::Max(1.0, $Size * 0.009))
            $graphics.DrawPath($leafPen, $leafPath)
            $leafPen.Dispose()
        }
        finally {
            $leafPath.Dispose()
        }

        $shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(70, 0, 0, 0))
        $graphics.FillEllipse(
            $shadowBrush,
            $Size * 0.28,
            $Size * 0.72,
            $Size * 0.42,
            $Size * 0.08)
        $shadowBrush.Dispose()

        return $bitmap
    }
    catch {
        $graphics.Dispose()
        $bitmap.Dispose()
        throw
    }
    finally {
        $graphics.Dispose()
    }
}

function Save-IconFile {
    param(
        [string]$Path,
        [byte[][]]$Frames,
        [int[]]$Sizes
    )

    $stream = [System.IO.File]::Create($Path)
    $writer = New-Object System.IO.BinaryWriter($stream)

    try {
        $writer.Write([UInt16]0)
        $writer.Write([UInt16]1)
        $writer.Write([UInt16]$Frames.Length)

        $offset = 6 + ($Frames.Length * 16)

        for ($index = 0; $index -lt $Frames.Length; $index++) {
            $size = $Sizes[$index]
            $frame = $Frames[$index]

            $writer.Write([byte]([Math]::Min($size, 255) % 256))
            $writer.Write([byte]([Math]::Min($size, 255) % 256))
            $writer.Write([byte]0)
            $writer.Write([byte]0)
            $writer.Write([UInt16]1)
            $writer.Write([UInt16]32)
            $writer.Write([UInt32]$frame.Length)
            $writer.Write([UInt32]$offset)

            $offset += $frame.Length
        }

        foreach ($frame in $Frames) {
            $writer.Write($frame)
        }
    }
    finally {
        $writer.Dispose()
        $stream.Dispose()
    }
}

$pngFullPath = [System.IO.Path]::GetFullPath($PngPath)
$icoFullPath = [System.IO.Path]::GetFullPath($IcoPath)

[System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($pngFullPath)) | Out-Null
[System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($icoFullPath)) | Out-Null

$previewBitmap = New-IconBitmap -Size 512
try {
    $previewBitmap.Save($pngFullPath, [System.Drawing.Imaging.ImageFormat]::Png)
}
finally {
    $previewBitmap.Dispose()
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = New-Object System.Collections.Generic.List[byte[]]

foreach ($size in $sizes) {
    $bitmap = New-IconBitmap -Size $size
    try {
        $memory = New-Object System.IO.MemoryStream
        try {
            $bitmap.Save($memory, [System.Drawing.Imaging.ImageFormat]::Png)
            $frames.Add($memory.ToArray())
        }
        finally {
            $memory.Dispose()
        }
    }
    finally {
        $bitmap.Dispose()
    }
}

Save-IconFile -Path $icoFullPath -Frames $frames.ToArray() -Sizes $sizes

Write-Host "Generated icon assets:"
Write-Host " - $pngFullPath"
Write-Host " - $icoFullPath"
