# Programin bir saatini, X'in istek payini taklit eden sahte X'e karsi hizla yasar (bkz. Deneme.cs, SahteX). Aga cikmaz, yarim dakika surer.
#   x-payi.ps1 [-Exe <hazir deneme surumu>]
param([string]$Exe)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$k = Join-Path ([IO.Path]::GetTempPath()) "radar-x-payi-$PID"
New-Item -ItemType Directory -Force $k | Out-Null
if (-not $Exe) { & "$PSScriptRoot\..\derle.ps1" -Deneme -Cikti "$k\prog" | Out-Null; $Exe = "$k\prog\TransferRadari.exe" }

# Once: program baslarken X'in payindan harcanmis olan. Ara: ayni muhabire iki bakis arasinda en cok kac dakika gecebilir.
$kosullar = @(
  @{ Ad = '4 muhabir'; Sayi = 4; Once = 0; Red = 0; Ara = 1.5 }
  @{ Ad = '10 muhabir'; Sayi = 10; Once = 0; Red = 0; Ara = 3 }
  @{ Ad = '17 muhabir'; Sayi = 17; Once = 0; Red = 0; Ara = 5 }
  @{ Ad = '10 muhabir, pay bitmek uzereyken'; Sayi = 10; Once = 140; Red = 2; Ara = 15.5 }
)
foreach ($q in $kosullar) {
  $q.Klasor = Join-Path $k ($q.Ad -replace '\W', '-')
  New-Item -ItemType Directory -Force $q.Klasor | Out-Null
  $m = (1..$q.Sayi | ForEach-Object { "{`"ad`":`"Kisi $_`",`"kullanici`":`"kisi$_`",`"yazimlar`":[`"Kisi $_`"],`"tanindi`":true}" }) -join ','
  Set-Content "$($q.Klasor)\ayarlar.json" "{`"bildirim`":false,`"haberSiteleri`":false,`"xAraligi`":1,`"kurulumGoruldu`":true,`"muhabirler`":[$m]}" -Encoding Ascii
  Set-Content "$($q.Klasor)\senaryo.txt" 'xyasa 60' -Encoding Ascii
  $q.Surec = Start-Process $Exe -PassThru -ArgumentList "--veri `"$($q.Klasor)`" --senaryo `"$($q.Klasor)\senaryo.txt`" --cikti `"$($q.Klasor)\cikti.txt`" --saat 30 --sahte-x $($q.Once)"
}
$son = (Get-Date).AddSeconds(90)
$kalan = 0
foreach ($q in $kosullar) {
  if (-not $q.Surec.WaitForExit([int][Math]::Max(1, ($son - (Get-Date)).TotalMilliseconds))) { $q.Surec.Kill() }
  $yazi = if (Test-Path "$($q.Klasor)\cikti.txt") { Get-Content "$($q.Klasor)\cikti.txt" -Raw -Encoding UTF8 } else { 'sure doldu, sonuc yok' }
  $oldu = $yazi -match '^xyasa> (\d+) muhabir, \d+ tur, \D*(\d+), \D*([\d.]+) dk, [^:]*: (.*)' -and [int]$Matches[1] -eq $q.Sayi -and
    [int]$Matches[2] -le $q.Red -and [double]::Parse($Matches[3], [cultureinfo]::InvariantCulture) -le $q.Ara -and $Matches[4] -notmatch 'giris' -and $Matches[4].Trim().EndsWith('calisiyor')
  if (-not $oldu) { $kalan++ }
  $(if ($oldu) { 'GECTI ' } else { 'KALDI ' }) + $q.Ad + ' | ' + $yazi.Trim()
}
Start-Sleep -Milliseconds 800
Remove-Item $k -Recurse -Force -ErrorAction SilentlyContinue
if ($kalan) { "$kalan deneme kaldi"; exit 1 }
'Hepsi gecti'
