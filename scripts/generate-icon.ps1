<#
.SYNOPSIS
    Generates custom WinSlim application icons (appicon.png and multi-size icon.ico)
    in GitHub Dark visual style without external image dependencies.
#>
param(
    [string]$OutputDir = (Join-Path $PSScriptRoot '..\src\WinSlim.App\Assets')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath {
    param(
        [float]$X,
        [float]$Y,
        [float]$Width,
        [float]$Height,
        [float]$Radius
    )
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = [float]([Math]::Min($Radius * 2.0, [Math]::Min($Width, $Height)))
    if ($d -le 0.5) {
        $path.AddRectangle((New-Object System.Drawing.RectangleF($X, $Y, $Width, $Height)))
        return $path
    }
    $path.AddArc($X, $Y, $d, $d, 180, 90)
    $path.AddArc([float]($X + $Width - $d), $Y, $d, $d, 270, 90)
    $path.AddArc([float]($X + $Width - $d), [float]($Y + $Height - $d), $d, $d, 0, 90)
    $path.AddArc($X, [float]($Y + $Height - $d), $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-WinSlimBitmap {
    param([int]$Size)

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$Size
    $pad = [float]([Math]::Max(1.0, $s * 0.045))
    $rectSize = [float]($s - ($pad * 2.0))
    $radius = [float]($s * 0.22)

    # GitHub Dark rounded tile (#161b22 -> #0d1117)
    $pt1 = New-Object System.Drawing.PointF($pad, $pad)
    $pt2 = New-Object System.Drawing.PointF([float]($pad + $rectSize), [float]($pad + $rectSize))
    $cTop = [System.Drawing.Color]::FromArgb(255, 22, 27, 34)
    $cBot = [System.Drawing.Color]::FromArgb(255, 13, 17, 23)

    $bgPath = New-RoundedRectPath -X $pad -Y $pad -Width $rectSize -Height $rectSize -Radius $radius
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($pt1, $pt2, $cTop, $cBot)
    $g.FillPath($bgBrush, $bgPath)

    # Subtle ambient radial glow top-left (#58a6ff)
    $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glowPath.AddEllipse($pad, $pad, [float]($rectSize * 0.90), [float]($rectSize * 0.90))
    $glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
    $glowBrush.CenterColor = [System.Drawing.Color]::FromArgb(52, 88, 166, 255)
    $glowBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 88, 166, 255))
    $g.SetClip($bgPath)
    $g.FillPath($glowBrush, $glowPath)
    $g.ResetClip()

    # Outer border (#30363d)
    $borderWidth = [float]([Math]::Max(1.0, $s * 0.032))
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 48, 54, 61), $borderWidth)
    $g.DrawPath($borderPen, $bgPath)

    # Stylized 4-pane slim window grid (GitHub Dark Blue #58a6ff & #2f81f7)
    $gridSize = [float]($s * 0.50)
    $gap = [float]([Math]::Max(1.2, $s * 0.055))
    $tileSize = [float](($gridSize - $gap) / 2.0)
    $tileRadius = [float]([Math]::Max(1.0, $s * 0.045))
    $startX = [float](($s - $gridSize) / 2.0)
    $startY = [float](($s - $gridSize) / 2.0)

    $blueStroke = [float]([Math]::Max(1.2, $s * 0.052))
    $bluePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 88, 166, 255), $blueStroke)
    $bluePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $blueFill = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(46, 47, 129, 247))
    $greenBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 63, 185, 80))
    $greenSoft = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(54, 63, 185, 80))
    $greenPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 63, 185, 80), $blueStroke)
    $greenPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $greenPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $greenPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    # Top-left, Top-right, Bottom-left panes
    $panes = @(
        @($startX, $startY),
        @([float]($startX + $tileSize + $gap), $startY),
        @($startX, [float]($startY + $tileSize + $gap))
    )

    foreach ($p in $panes) {
        $pPath = New-RoundedRectPath -X $p[0] -Y $p[1] -Width $tileSize -Height $tileSize -Radius $tileRadius
        $g.FillPath($blueFill, $pPath)
        $g.DrawPath($bluePen, $pPath)
        $pPath.Dispose()
    }

    # Bottom-right pane: optimized green slim badge with lightning/speed bolt
    $brX = [float]($startX + $tileSize + $gap)
    $brY = [float]($startY + $tileSize + $gap)
    $brPath = New-RoundedRectPath -X $brX -Y $brY -Width $tileSize -Height $tileSize -Radius $tileRadius
    $g.FillPath($greenSoft, $brPath)
    $g.DrawPath($greenPen, $brPath)
    $brPath.Dispose()

    # Crisp optimization bolt cutting across bottom-right corner
    if ($Size -ge 24) {
        $boltPts = @(
            (New-Object System.Drawing.PointF([float]($brX + $tileSize * 0.56), [float]($brY + $tileSize * 0.14))),
            (New-Object System.Drawing.PointF([float]($brX + $tileSize * 0.24), [float]($brY + $tileSize * 0.54))),
            (New-Object System.Drawing.PointF([float]($brX + $tileSize * 0.52), [float]($brY + $tileSize * 0.54))),
            (New-Object System.Drawing.PointF([float]($brX + $tileSize * 0.42), [float]($brY + $tileSize * 0.88))),
            (New-Object System.Drawing.PointF([float]($brX + $tileSize * 0.78), [float]($brY + $tileSize * 0.44))),
            (New-Object System.Drawing.PointF([float]($brX + $tileSize * 0.50), [float]($brY + $tileSize * 0.44)))
        )
        $g.FillPolygon($greenBrush, $boltPts)
    }

    $greenPen.Dispose()
    $greenSoft.Dispose()
    $greenBrush.Dispose()
    $blueFill.Dispose()
    $bluePen.Dispose()
    $borderPen.Dispose()
    $glowBrush.Dispose()
    $glowPath.Dispose()
    $bgBrush.Dispose()
    $bgPath.Dispose()
    $g.Dispose()

    return $bmp
}

function Write-MultiSizeIco {
    param(
        [string]$IcoPath,
        [int[]]$Sizes
    )

    $pngBuffers = New-Object System.Collections.ArrayList
    foreach ($sz in $Sizes) {
        $bmp = New-WinSlimBitmap -Size $sz
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        [void]$pngBuffers.Add(@($sz, $ms.ToArray()))
        $ms.Dispose()
        $bmp.Dispose()
    }

    $fs = [System.IO.File]::Open($IcoPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
    $bw = New-Object System.IO.BinaryWriter($fs)

    $bw.Write([UInt16]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]$pngBuffers.Count)

    $offset = 6 + (16 * $pngBuffers.Count)
    foreach ($entry in $pngBuffers) {
        $sz = [int]$entry[0]
        $bytes = [byte[]]$entry[1]
        $dim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
        $bw.Write($dim)
        $bw.Write($dim)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([UInt16]1)
        $bw.Write([UInt16]32)
        $bw.Write([UInt32]$bytes.Length)
        $bw.Write([UInt32]$offset)
        $offset += $bytes.Length
    }

    foreach ($entry in $pngBuffers) {
        $bytes = [byte[]]$entry[1]
        $bw.Write($bytes)
    }

    $bw.Flush()
    $bw.Dispose()
    $fs.Dispose()
}

if (-not (Test-Path $OutputDir)) {
    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
}

$resolvedOut = (Resolve-Path $OutputDir).Path
$pngPath = Join-Path $resolvedOut 'appicon.png'
$icoPath = Join-Path $resolvedOut 'icon.ico'

$mainBmp = New-WinSlimBitmap -Size 256
$mainBmp.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
$mainBmp.Dispose()

Write-MultiSizeIco -IcoPath $icoPath -Sizes @(16, 24, 32, 48, 64, 128, 256)

Write-Host "Generated PNG: $pngPath"
Write-Host "Generated ICO: $icoPath"
