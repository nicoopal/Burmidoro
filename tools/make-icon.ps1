# Genera src\Burmidoro\Assets\burmidoro.ico (arco ojival dorado con roseton carmesi).
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File tools\make-icon.ps1
Add-Type -AssemblyName System.Drawing

$out = Join-Path $PSScriptRoot '..\src\Burmidoro\Assets\burmidoro.ico'
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256

function New-ArchPath([float]$s) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $l = 0.13 * $s; $r = 0.87 * $s; $b = 0.97 * $s; $sp = 0.43 * $s; $ax = 0.5 * $s; $ay = 0.03 * $s
    $p.AddLine($l, $b, $l, $sp)
    $p.AddBezier($l, $sp, $l, (0.24 * $s), (0.30 * $s), (0.09 * $s), $ax, $ay)
    $p.AddBezier($ax, $ay, (0.70 * $s), (0.09 * $s), $r, (0.24 * $s), $r, $sp)
    $p.AddLine($r, $sp, $r, $b)
    $p.CloseFigure()
    return $p
}

function New-IconPng([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)

    $gold = [System.Drawing.Color]::FromArgb(255, 212, 175, 55)
    $goldDark = [System.Drawing.Color]::FromArgb(255, 140, 104, 40)
    $arch = New-ArchPath $s
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush ((New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF 0, $s), ([System.Drawing.Color]::FromArgb(255, 46, 24, 28)), ([System.Drawing.Color]::FromArgb(255, 12, 8, 9)))
    $g.FillPath($bg, $arch)
    $pw = [Math]::Max(1.0, $s * 0.05)
    $g.DrawPath((New-Object System.Drawing.Pen $gold, $pw), $arch)

    # Roseton
    $cx = 0.5 * $s; $cy = 0.60 * $s; $R = 0.25 * $s
    $rose = New-Object System.Drawing.Drawing2D.GraphicsPath
    $rose.AddEllipse(($cx - $R), ($cy - $R), (2 * $R), (2 * $R))
    $rb = New-Object System.Drawing.Drawing2D.PathGradientBrush $rose
    $rb.CenterColor = [System.Drawing.Color]::FromArgb(255, 230, 60, 80)
    $rb.SurroundColors = @([System.Drawing.Color]::FromArgb(255, 110, 12, 32))
    $g.FillPath($rb, $rose)
    if ($s -ge 32) {
        $pen = New-Object System.Drawing.Pen $goldDark, ([Math]::Max(1.0, $s * 0.018))
        for ($i = 0; $i -lt 8; $i++) {
            $a = $i * [Math]::PI / 4
            $g.DrawLine($pen, $cx, $cy, ($cx + [Math]::Cos($a) * $R), ($cy + [Math]::Sin($a) * $R))
        }
        $ir = $R * 0.38
        $g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 30, 20, 60))), ($cx - $ir), ($cy - $ir), (2 * $ir), (2 * $ir))
        $g.DrawEllipse($pen, ($cx - $ir), ($cy - $ir), (2 * $ir), (2 * $ir))
    }
    $g.DrawEllipse((New-Object System.Drawing.Pen $gold, ([Math]::Max(1.0, $s * 0.035))), ($cx - $R), ($cy - $R), (2 * $R), (2 * $R))
    $dot = [Math]::Max(1.0, $s * 0.05)
    $g.FillEllipse((New-Object System.Drawing.SolidBrush $gold), ($cx - $dot), ($cy - $dot), (2 * $dot), (2 * $dot))

    # Cruz en el apice (solo tamanios grandes)
    if ($s -ge 48) {
        $cw = $s * 0.014; $ch = $s * 0.17; $cyy = 0.235 * $s
        $gb = New-Object System.Drawing.SolidBrush $gold
        $g.FillRectangle($gb, ($cx - $cw), ($cyy - $ch * 0.55), (2 * $cw), $ch)
        $g.FillRectangle($gb, ($cx - $ch * 0.32), ($cyy - $ch * 0.28), ($ch * 0.64), (2 * $cw))
    }
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return , $ms.ToArray()
}

$pngs = @(); foreach ($s in $sizes) { $pngs += , (New-IconPng $s) }
$fs = [System.IO.File]::Create($out)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $pngs[$i].Length
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s }))); $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$len); $bw.Write([UInt32]$offset); $offset += $len
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Close()
Write-Host "Icono generado: $out"
