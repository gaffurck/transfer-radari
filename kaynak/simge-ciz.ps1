# Uygulama simgesini cizer: bicilmis cim, orta yuvarlak, sari kart. Cikti: ..\bilesenler\simge.ico
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$hedef = Join-Path (Split-Path -Parent $PSScriptRoot) 'bilesenler\simge.ico'

function New-Frame([int]$n) {
  $b = New-Object Drawing.Bitmap $n, $n, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [Drawing.Graphics]::FromImage($b)
  $g.SmoothingMode = 'AntiAlias'
  $g.PixelOffsetMode = 'HighQuality'
  $k = $n / 256.0
  $g.ScaleTransform($k, $k)

  $kose = New-Object Drawing.Drawing2D.GraphicsPath
  $r = 104
  $kose.AddArc(4, 4, $r, $r, 180, 90); $kose.AddArc(252 - $r, 4, $r, $r, 270, 90)
  $kose.AddArc(252 - $r, 252 - $r, $r, $r, 0, 90); $kose.AddArc(4, 252 - $r, $r, $r, 90, 90); $kose.CloseFigure()
  $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(23, 80, 58))), $kose)
  if ($n -ge 32) {
    $g.SetClip($kose)
    $serit = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(29, 98, 71))
    $g.FillRectangle($serit, 4, 66, 248, 62); $g.FillRectangle($serit, 4, 190, 248, 62)
    $g.ResetClip()
  }

  # Kucuk boylarda cizgiler kalinlasir ki simge okunur kalsin.
  $kalin = if ($n -le 20) { 30 } elseif ($n -le 32) { 24 } else { 16 }
  $tebesir = [Drawing.Color]::FromArgb(244, 247, 242)
  $kalem = New-Object Drawing.Pen $tebesir, $kalin
  $g.DrawEllipse($kalem, 42, 62, 144, 144)
  if ($n -ge 24) { $g.DrawLine($kalem, 114, 62, 114, 206) }
  $firca = New-Object Drawing.SolidBrush $tebesir
  $nokta = if ($n -le 20) { 44 } else { 38 }
  $g.FillEllipse($firca, 114 - $nokta / 2, 134 - $nokta / 2, $nokta, $nokta)

  $g.TranslateTransform(186, 78); $g.RotateTransform(12)
  $golge = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(23, 80, 58))
  $g.FillRectangle($golge, -48, -62, 96, 124)
  $g.FillRectangle((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(243, 198, 58))), -36, -50, 72, 100)
  $g.Dispose()
  return $b
}

# 64 ve alti klasik DIB, ustu PNG: eski ve yeni butun Windows parcalari okuyabilsin.
function ConvertTo-Dib([Drawing.Bitmap]$b) {
  $n = $b.Width
  $ms = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ms
  $w.Write([int]40); $w.Write([int]$n); $w.Write([int]($n * 2)); $w.Write([int16]1); $w.Write([int16]32)
  $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0)
  $d = $b.LockBits((New-Object Drawing.Rectangle 0, 0, $n, $n), 'ReadOnly', 'Format32bppArgb')
  $satir = New-Object byte[] ($n * 4)
  for ($y = $n - 1; $y -ge 0; $y--) {
    [Runtime.InteropServices.Marshal]::Copy([IntPtr]($d.Scan0.ToInt64() + $y * $d.Stride), $satir, 0, $satir.Length)
    $w.Write($satir)
  }
  $b.UnlockBits($d)
  $maske = [int]([Math]::Ceiling($n / 32.0) * 4 * $n)
  $w.Write((New-Object byte[] $maske))
  return , $ms.ToArray()
}

$boylar = 16, 20, 24, 32, 40, 48, 64, 128, 256
$kareler = foreach ($n in $boylar) {
  $b = New-Frame $n
  if ($n -le 64) { $veri = ConvertTo-Dib $b } else { $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $veri = $ms.ToArray() }
  [pscustomobject]@{ N = $n; Veri = $veri }
}
$cikti = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $cikti
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$kareler.Count)
$konum = 6 + 16 * $kareler.Count
foreach ($k in $kareler) {
  $kenar = if ($k.N -eq 256) { 0 } else { $k.N }
  $w.Write([byte]$kenar); $w.Write([byte]$kenar); $w.Write([byte]0); $w.Write([byte]0); $w.Write([int16]1); $w.Write([int16]32)
  $w.Write([int]$k.Veri.Length); $w.Write([int]$konum); $konum += $k.Veri.Length
}
foreach ($k in $kareler) { $w.Write([byte[]]$k.Veri) }
[IO.File]::WriteAllBytes($hedef, $cikti.ToArray())
"Tamam: $hedef ($($cikti.Length) bayt)"
