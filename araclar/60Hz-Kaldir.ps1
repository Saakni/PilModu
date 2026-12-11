# PilModu - 60Hz-Ekle.ps1'in eklediği EDID geçersiz kılmayı kaldırır (dahili ekran fabrika EDID'sine döner).
# Kaldırmadan önce mevcut geçersiz kılmayı .reg olarak yedekler. Etkisi için yeniden başlatma gerekir.
# Geçersiz kılma 60Hz-Ekle.ps1'in yaptığına benzemiyorsa (ör. CRU ile yapılmışsa) -Zorla verilmedikçe dokunmaz.
param([string]$YedekKlasoru = '', [string]$SonucDosyasi = '', [switch]$Zorla, [switch]$Yukseltildi)

$ErrorActionPreference = 'Stop'
if (-not $YedekKlasoru) { $YedekKlasoru = Join-Path $env:LOCALAPPDATA 'PilModu\yedek' }

function Yaz([string]$s) { Write-Host $s; if ($SonucDosyasi) { Add-Content -LiteralPath $SonucDosyasi -Value $s -Encoding UTF8 } }

$yonetici = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $yonetici) {
    if ($Yukseltildi) { Write-Host 'Yönetici izni alınamadı.'; exit 2 }
    New-Item -ItemType Directory -Force -Path $YedekKlasoru | Out-Null
    $sonuc = Join-Path $YedekKlasoru ('60hz-kaldir-sonuc-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.txt')
    Write-Host 'Yönetici izni isteniyor (UAC)...'
    $arg = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-YedekKlasoru', "`"$YedekKlasoru`"", '-SonucDosyasi', "`"$sonuc`"", '-Yukseltildi')
    if ($Zorla) { $arg += '-Zorla' }
    try { $p = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -WindowStyle Hidden -ArgumentList $arg }
    catch { Write-Host "UAC onaylanmadı, hiçbir şey değiştirilmedi. ($($_.Exception.Message))"; exit 3 }
    if (Test-Path -LiteralPath $sonuc) { Get-Content -LiteralPath $sonuc -Encoding UTF8 | ForEach-Object { Write-Host $_ } }
    exit $p.ExitCode
}

try {
    # Dahili ekran (bağlı değilse kayıtlı tüm ekranlarda geçersiz kılma aranır)
    $dahili = @(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorConnectionParams -ErrorAction SilentlyContinue | Where-Object {
        $_.Active -and (@([uint32]2147483648, 6, 11, 13) -contains [uint32]$_.VideoOutputTechnology) })
    $ornekler = @()
    if ($dahili.Count -ge 1) { $ornekler = @($dahili | ForEach-Object { $_.InstanceName -replace '_\d+$', '' }) }
    else {
        $ornekler = @(Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Enum\DISPLAY' | Get-ChildItem |
            Where-Object { Test-Path -LiteralPath "$($_.PSPath)\Device Parameters\EDID_OVERRIDE" } |
            ForEach-Object { 'DISPLAY\' + $_.PSParentPath.Split('\')[-1] + '\' + $_.PSChildName })
    }
    $yapildi = 0
    foreach ($ornek in $ornekler) {
        $parametreYolu = "HKLM:\SYSTEM\CurrentControlSet\Enum\$ornek\Device Parameters"
        $ovYol = "$parametreYolu\EDID_OVERRIDE"
        if (-not (Test-Path -LiteralPath $ovYol)) { Yaz "$ornek : EDID geçersiz kılma yok, yapılacak bir şey yok."; continue }

        # 60Hz-Ekle.ps1'in yaptığı mı? (gerçek EDID ile yalnızca tek bir tanımlayıcı yuvası + sağlama baytı farklı olmalı)
        $edid = [byte[]](Get-ItemProperty -LiteralPath $parametreYolu -Name EDID -ErrorAction SilentlyContinue).EDID
        $ov0 = [byte[]](Get-ItemProperty -LiteralPath $ovYol -Name '0' -ErrorAction SilentlyContinue).'0'
        $bizim = $false
        if ($edid -and $ov0 -and $edid.Length -ge 128 -and $ov0.Length -eq 128) {
            $farkli = @(0..126 | Where-Object { $edid[$_] -ne $ov0[$_] })
            $yuvalar = @($farkli | ForEach-Object { if ($_ -ge 72 -and $_ -le 89) { 72 } elseif ($_ -ge 90 -and $_ -le 107) { 90 } elseif ($_ -ge 108 -and $_ -le 125) { 108 } else { -1 } } | Sort-Object -Unique)
            $bizim = ($farkli.Count -gt 0 -and $yuvalar.Count -eq 1 -and $yuvalar[0] -ne -1)
        }
        if (-not $bizim -and -not $Zorla) {
            Yaz "$ornek : Geçersiz kılma 60Hz-Ekle.ps1'in yaptığına benzemiyor (başka bir araçla yapılmış olabilir). Dokunulmadı; yine de kaldırmak için -Zorla kullanın."
            continue
        }
        New-Item -ItemType Directory -Force -Path $YedekKlasoru | Out-Null
        $ts = Get-Date -Format 'yyyyMMdd-HHmmss'
        $regYolu = Join-Path $YedekKlasoru ("edid-override-silinen-" + ($ornek -replace '[\\&]', '_') + "-$ts.reg")
        & reg.exe export "HKLM\SYSTEM\CurrentControlSet\Enum\$ornek\Device Parameters\EDID_OVERRIDE" "$regYolu" /y | Out-Null
        Remove-Item -LiteralPath $ovYol -Recurse -Force
        Yaz "$ornek : EDID geçersiz kılma kaldırıldı (yedek: $regYolu)"
        $yapildi++
    }
    if ($yapildi -gt 0) { Yaz ''; Yaz 'TAMAM: Etkin olması için bilgisayarı YENİDEN BAŞLATIN. Ekran yalnızca 165 Hz''e döner.' }
    exit 0
} catch {
    Yaz "HATA: $($_.Exception.Message)"
    exit 1
}
