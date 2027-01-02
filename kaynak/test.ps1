# Kulup etiketi, gruplama ve X payi testlerini derleyip calistirir; ag ya da tarayici kullanmaz.
$ErrorActionPreference = 'Stop'
$cikti = Join-Path ([IO.Path]::GetTempPath()) 'radar-testler.exe'
$kaynak = 'test\Testler.cs', 'Depo.cs', 'Modeller.cs', 'XPayi.cs', 'Yazi.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /nologo /codepage:65001 /r:System.Web.Extensions.dll "/out:$cikti" $kaynak
if ($LASTEXITCODE -ne 0) { throw "Derleme basarisiz ($LASTEXITCODE)" }
& $cikti
exit $LASTEXITCODE
