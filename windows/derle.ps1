# TVyiAc.exe'yi derler. Ek kurulum gerekmez: Windows'un kendi .NET Framework
# C# derleyicisi (csc.exe) kullanilir. Cikti: windows\cikti\TVyiAc.exe
$ErrorActionPreference = 'Stop'
$burasi = Split-Path -Parent $MyInvocation.MyCommand.Path
$cikti = Join-Path $burasi 'cikti'
New-Item -ItemType Directory -Force $cikti | Out-Null

# --- simge: basit bir TV cizimi, PNG gomulu .ico (16-256 px) ---
Add-Type -AssemblyName System.Drawing
function Tv-Png([int]$n) {
    $b = New-Object System.Drawing.Bitmap $n, $n
    $g = [System.Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $k = [float]$n / 64
    $govde = New-Object System.Drawing.Drawing2D.GraphicsPath
    $r = 8 * $k; $x = 4 * $k; $y = 8 * $k; $w = 56 * $k; $h = 38 * $k
    $govde.AddArc($x, $y, $r, $r, 180, 90); $govde.AddArc($x + $w - $r, $y, $r, $r, 270, 90)
    $govde.AddArc($x + $w - $r, $y + $h - $r, $r, $r, 0, 90); $govde.AddArc($x, $y + $h - $r, $r, $r, 90, 90)
    $govde.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 33, 37, 41))), $govde)
    $ekran = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF (0, (12 * $k))), (New-Object System.Drawing.PointF (0, (42 * $k))), ([System.Drawing.Color]::FromArgb(255, 61, 220, 132)), ([System.Drawing.Color]::FromArgb(255, 24, 140, 90))
    $g.FillRectangle($ekran, 8 * $k, 12 * $k, 48 * $k, 30 * $k)
    $ayak = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 33, 37, 41))
    $g.FillRectangle($ayak, 28 * $k, 46 * $k, 8 * $k, 6 * $k)
    $g.FillRectangle($ayak, 18 * $k, 52 * $k, 28 * $k, 4 * $k)
    # ekranda fare oku
    $ok = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF (26 * $k), (17 * $k)), (New-Object System.Drawing.PointF (26 * $k), (36 * $k)),
        (New-Object System.Drawing.PointF (31 * $k), (31 * $k)), (New-Object System.Drawing.PointF (39 * $k), (31 * $k)))
    $g.FillPolygon([System.Drawing.Brushes]::White, $ok)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
    return , $ms.ToArray()
}
$boylar = 16, 24, 32, 48, 64, 128, 256
$pngler = @($boylar | ForEach-Object { , (Tv-Png $_) })
$ico = New-Object System.IO.MemoryStream
$yaz = New-Object System.IO.BinaryWriter $ico
$yaz.Write([uint16]0); $yaz.Write([uint16]1); $yaz.Write([uint16]$boylar.Count)
$konum = 6 + 16 * $boylar.Count
for ($i = 0; $i -lt $boylar.Count; $i++) {
    $n = $boylar[$i]; $v = if ($n -ge 256) { 0 } else { $n }
    $yaz.Write([byte]$v); $yaz.Write([byte]$v); $yaz.Write([byte]0); $yaz.Write([byte]0)
    $yaz.Write([uint16]1); $yaz.Write([uint16]32)
    $yaz.Write([uint32]$pngler[$i].Length); $yaz.Write([uint32]$konum)
    $konum += $pngler[$i].Length
}
foreach ($p in $pngler) { $yaz.Write($p) }
$yaz.Flush()
$icoYol = Join-Path $cikti 'TVyiAc.ico'
[System.IO.File]::WriteAllBytes($icoYol, $ico.ToArray())

# --- derleme ---
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
& $csc /nologo /target:winexe /optimize+ /codepage:65001 "/out:$(Join-Path $cikti 'TVyiAc.exe')" "/win32icon:$icoYol" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll (Join-Path $burasi 'TVyiAc.cs')
if ($LASTEXITCODE -ne 0) { throw "Derleme basarisiz" }
Write-Host "Hazir: $(Join-Path $cikti 'TVyiAc.exe')"
