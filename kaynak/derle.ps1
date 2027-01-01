# Transfer Radari'ni derler. Windows'un icindeki .NET Framework derleyicisini kullanir, ek program gerekmez.
#   derle.ps1                         -> ..\TransferRadari.exe
#   derle.ps1 -Deneme -Cikti <klasor> -> senaryo calistirabilen deneme surumu (bkz. Deneme.cs)
param([switch]$Deneme, [string]$Cikti)

$ErrorActionPreference = 'Stop'
$kok = Split-Path -Parent $PSScriptRoot
if (-not $Cikti) { $Cikti = $kok }
$net = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$winmd = 'C:\Windows\System32\WinMetadata'
$bilesen = Join-Path $kok 'bilesenler'

$basvuru = @(
  'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Net.Http.dll',
  'System.Web.Extensions.dll', 'System.Xml.dll', 'System.Xml.Linq.dll', 'System.Runtime.dll',
  'System.Runtime.InteropServices.WindowsRuntime.dll', 'System.Runtime.WindowsRuntime.dll'
) | ForEach-Object { "/r:$net\$_" }
$basvuru += 'Windows.UI.winmd', 'Windows.Data.winmd', 'Windows.Foundation.winmd' | ForEach-Object { "/r:$winmd\$_" }
$basvuru += 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll' | ForEach-Object { "/r:$bilesen\$_" }

$secenek = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001', '/warn:4',
  "/win32icon:$bilesen\simge.ico", "/win32manifest:$PSScriptRoot\uygulama.manifest", "/out:$Cikti\TransferRadari.exe")
if ($Deneme) { $secenek += '/define:DENEME' }

New-Item -ItemType Directory -Force $Cikti | Out-Null
& "$net\csc.exe" $secenek $basvuru "$PSScriptRoot\*.cs"
if ($LASTEXITCODE -ne 0) { throw "Derleme basarisiz ($LASTEXITCODE)" }

if ($Cikti -ne $kok) {
  Copy-Item "$kok\TransferRadari.exe.config" $Cikti -Force
  Copy-Item $bilesen $Cikti -Recurse -Force
}
"Tamam: $Cikti\TransferRadari.exe"
