# PilModu derleme betiği - .NET Framework 4.8 ile gelen csc.exe kullanılır (ek kurulum gerekmez)
$ErrorActionPreference = 'Stop'
$kok = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe bulunamadı: $csc" }

$cikti = Join-Path $kok 'bin'
New-Item -ItemType Directory -Force $cikti | Out-Null
$exe = Join-Path $cikti 'PilModu.exe'
$ico = Join-Path $cikti 'PilModu.ico'
$kaynaklar = Get-ChildItem (Join-Path $kok 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$ortak = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/utf8output', '/codepage:65001',
    "/win32manifest:$(Join-Path $kok 'src\app.manifest')",
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    '/r:System.Management.dll', '/r:System.Web.Extensions.dll')

function Invoke-Csc([string[]]$ek) {
    & $csc @ortak @ek "/out:$exe" @kaynaklar
    if ($LASTEXITCODE -ne 0) { throw "Derleme başarısız (csc çıkış kodu $LASTEXITCODE)" }
}

# 1) Simgesiz derle, 2) exe'den simgeyi üret, 3) simgeyle yeniden derle
Invoke-Csc @()
Start-Process -FilePath $exe -ArgumentList @('--ikon-olustur', "`"$ico`"") -Wait
if (-not (Test-Path $ico)) { throw 'Simge üretilemedi' }
Invoke-Csc @("/win32icon:$ico")
Get-Item $exe | Select-Object FullName, Length, LastWriteTime
