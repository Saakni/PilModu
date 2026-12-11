# PilModu - Dahili ekrana 60 Hz modu ekleme (EDID geçersiz kılma)
#
# Neden: Panelin (AUO B156HAN12.H) EDID'sinde yalnızca 1920x1080 @ 165 Hz zamanlaması var, bu yüzden Windows 60 Hz
# sunmuyor. Oysa panelin FreeSync/VRR aralığı 60-165 Hz: aynı piksel saati ve aynı yatay zamanlamayla yalnızca dikey
# boşluk uzatılınca panel 60 Hz'de çalışır (VRR'nin kare kare yaptığı şey de budur).
#
# Ne yapar:
#   1. Dahili ekranın EDID'sini okur ve doğrular (başlık, sağlama toplamı, ana zamanlama, 60 Hz alt sınırı, boş yuva).
#   2. Orijinal EDID'yi ve kayıt anahtarını yedekler (%LOCALAPPDATA%\PilModu\yedek).
#   3. EDID'deki boş tanımlayıcı yuvasına 60 Hz zamanlaması ekler; 165 Hz ana (tercih edilen) mod aynen kalır.
#   4. Sonucu ...\Device Parameters\EDID_OVERRIDE altına yazar (Windows'un EDID geçersiz kılma yeri).
#   Etkisi için yeniden başlatma gerekir. Geri almak için: 60Hz-Kaldir.ps1 (veya 60Hz-Kaldir.cmd).
#
# Dokunmadıkları: BIOS, sürücüler, NVIDIA ayarları, panelin kendi belleği (panele hiçbir şey yazılmaz).
#   -Deneme: hiçbir şey yazmadan (yönetici izni de istemeden) yapılacak değişikliği gösterir.
param([string]$YedekKlasoru = '', [string]$SonucDosyasi = '', [switch]$Deneme, [switch]$Yukseltildi)

$ErrorActionPreference = 'Stop'
if (-not $YedekKlasoru) { $YedekKlasoru = Join-Path $env:LOCALAPPDATA 'PilModu\yedek' }

function Yaz([string]$s) { Write-Host $s; if ($SonucDosyasi) { Add-Content -LiteralPath $SonucDosyasi -Value $s -Encoding UTF8 } }

# --- Yönetici değilse kendini UAC ile yeniden başlat (yedek klasörü bu kullanıcınınki olarak aktarılır)
$yonetici = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $yonetici -and -not $Deneme) {
    if ($Yukseltildi) { Write-Host 'Yönetici izni alınamadı.'; exit 2 }
    New-Item -ItemType Directory -Force -Path $YedekKlasoru | Out-Null
    $sonuc = Join-Path $YedekKlasoru ('60hz-ekle-sonuc-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.txt')
    Write-Host 'Yönetici izni isteniyor (UAC)...'
    try {
        $p = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -WindowStyle Hidden -ArgumentList @(
            '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"",
            '-YedekKlasoru', "`"$YedekKlasoru`"", '-SonucDosyasi', "`"$sonuc`"", '-Yukseltildi')
    } catch { Write-Host "UAC onaylanmadı, hiçbir şey değiştirilmedi. ($($_.Exception.Message))"; exit 3 }
    if (Test-Path -LiteralPath $sonuc) { Get-Content -LiteralPath $sonuc -Encoding UTF8 | ForEach-Object { Write-Host $_ } }
    exit $p.ExitCode
}

try {
    # --- Dahili ekranı bul (bağlantı türü "dahili" / gömülü DisplayPort)
    $dahili = @(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorConnectionParams | Where-Object {
        $_.Active -and (@([uint32]2147483648, 6, 11, 13) -contains [uint32]$_.VideoOutputTechnology) })
    if ($dahili.Count -ne 1) { Yaz "HATA: Dahili ekran bulunamadı veya birden fazla ($($dahili.Count)). Hiçbir şey değiştirilmedi."; exit 10 }
    $ornek = $dahili[0].InstanceName -replace '_\d+$', ''
    $parametreYolu = "HKLM:\SYSTEM\CurrentControlSet\Enum\$ornek\Device Parameters"
    $ovYol = "$parametreYolu\EDID_OVERRIDE"
    $edid = [byte[]](Get-ItemProperty -LiteralPath $parametreYolu -Name EDID).EDID
    $model = ($ornek -split '\\')[1]
    Yaz "Dahili ekran: $ornek  (EDID $($edid.Length) bayt)"

    # --- Doğrulama
    if ($edid.Length -lt 128 -or ($edid.Length % 128) -ne 0) { Yaz 'HATA: EDID uzunluğu geçersiz.'; exit 11 }
    $baslik = [byte[]](0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00)
    for ($i = 0; $i -lt 8; $i++) { if ($edid[$i] -ne $baslik[$i]) { Yaz 'HATA: EDID başlığı geçersiz.'; exit 11 } }
    $toplam = 0; for ($i = 0; $i -lt 128; $i++) { $toplam += $edid[$i] }
    if (($toplam % 256) -ne 0) { Yaz 'HATA: EDID sağlama toplamı tutmuyor.'; exit 11 }

    function Dtd([byte[]]$e, [int]$o) {
        $pc = ($e[$o] + 256 * $e[$o + 1]) * 10000
        if ($pc -eq 0) { return $null }
        $ha = $e[$o + 2] + 256 * ($e[$o + 4] -shr 4); $hb = $e[$o + 3] + 256 * ($e[$o + 4] -band 15)
        $va = $e[$o + 5] + 256 * ($e[$o + 7] -shr 4); $vb = $e[$o + 6] + 256 * ($e[$o + 7] -band 15)
        [pscustomobject]@{ Pclk = $pc; HA = $ha; HB = $hb; VA = $va; VB = $vb; Hz = $pc / (($ha + $hb) * ($va + $vb)) }
    }

    $ana = Dtd $edid 54
    if (-not $ana) { Yaz 'HATA: İlk tanımlayıcı bir zamanlama değil.'; exit 12 }
    Yaz ("Ana mod: {0}x{1} @ {2:N2} Hz (piksel saati {3} MHz, toplam {4}x{5})" -f $ana.HA, $ana.VA, $ana.Hz, ($ana.Pclk / 1e6), ($ana.HA + $ana.HB), ($ana.VA + $ana.VB))
    foreach ($o in 54, 72, 90, 108) {
        $d = Dtd $edid $o
        if ($d -and [math]::Abs($d.Hz - 60) -lt 0.5) { Yaz "EDID'de zaten 60 Hz zamanlaması var; değişiklik gerekmiyor."; exit 0 }
    }

    # Panelin bildirdiği dikey aralık (tanımlayıcı 0xFD) 60 Hz'i kapsamalı
    $minV = $null
    foreach ($o in 72, 90, 108) {
        if ($edid[$o] -eq 0 -and $edid[$o + 1] -eq 0 -and $edid[$o + 3] -eq 0xFD) {
            $minV = $edid[$o + 5] + $(if ($edid[$o + 4] -band 1) { 255 } else { 0 })
            Yaz "Panelin bildirdiği dikey aralık: $minV - $($edid[$o + 6] + $(if ($edid[$o + 4] -band 2) { 255 } else { 0 })) Hz"
        }
    }
    if ($null -eq $minV -or $minV -gt 60) { Yaz 'HATA: Panel 60 Hz alt sınırı bildirmiyor; güvenli değil, hiçbir şey değiştirilmedi.'; exit 13 }

    # 60 Hz için gereken dikey toplam (piksel saati ve yatay zamanlama aynı kalır)
    $vt = [math]::Round($ana.Pclk / (($ana.HA + $ana.HB) * 60))
    $vb = $vt - $ana.VA
    $hz = $ana.Pclk / (($ana.HA + $ana.HB) * $vt)
    if ($vb -gt 4095 -or $vb -le $ana.VB -or [math]::Abs($hz - 60) -gt 0.1) { Yaz "HATA: 60 Hz zamanlaması EDID sınırlarına sığmıyor (dikey boşluk $vb)."; exit 14 }

    # Boş yuva: üretici tanımlı (0x00-0x0F) veya dolgu (0x10) tanımlayıcı
    $yuva = $null
    foreach ($o in 72, 90, 108) { if ($edid[$o] -eq 0 -and $edid[$o + 1] -eq 0 -and $edid[$o + 2] -eq 0 -and $edid[$o + 3] -le 0x10) { $yuva = $o; break } }
    if ($null -eq $yuva) { Yaz 'HATA: EDID''de boş tanımlayıcı yuvası yok; hiçbir şey değiştirilmedi.'; exit 15 }

    # Yeni blok 0: ana zamanlamanın kopyası, yalnızca dikey boşluk farklı (fazlası arka boşluğa düşer)
    $blk = [byte[]]$edid[0..127]
    for ($i = 0; $i -lt 18; $i++) { $blk[$yuva + $i] = $edid[54 + $i] }
    $blk[$yuva + 6] = [byte]($vb -band 0xFF)
    $blk[$yuva + 7] = [byte]((($ana.VA -shr 8) -shl 4) -bor (($vb -shr 8) -band 0x0F))
    $t = 0; for ($i = 0; $i -lt 127; $i++) { $t += $blk[$i] }
    $blk[127] = [byte]((256 - ($t % 256)) % 256)
    $kontrol = Dtd $blk $yuva
    Yaz ("Eklenecek mod: {0}x{1} @ {2:N3} Hz (dikey toplam {3}, dikey boşluk {4}; yuva {5})" -f $kontrol.HA, $kontrol.VA, $kontrol.Hz, $vt, $vb, $yuva)
    if ($Deneme) {
        Yaz ('Ana zamanlama  [54]: ' + (($edid[54..71] | ForEach-Object { '{0:X2}' -f $_ }) -join ' '))
        Yaz ("Yeni zamanlama [$yuva]: " + (($blk[$yuva..($yuva + 17)] | ForEach-Object { '{0:X2}' -f $_ }) -join ' '))
        $s = 0; foreach ($x in $blk) { $s += $x }
        Yaz ("Yeni sağlama baytı: 0x{0:X2} (blok toplamı mod 256 = {1}); değişen bayt sayısı: {2}" -f $blk[127], ($s % 256), @(0..127 | Where-Object { $edid[$_] -ne $blk[$_] }).Count)
        Yaz "Hedef: $ovYol  (şu an var mı: $(Test-Path -LiteralPath $ovYol))"
        Yaz 'DENEME: hiçbir şey yazılmadı.'
        exit 0
    }

    # --- Daha önce bir geçersiz kılma var mı?
    if (Test-Path -LiteralPath $ovYol) {
        $mevcut = (Get-ItemProperty -LiteralPath $ovYol -Name '0' -ErrorAction SilentlyContinue).'0'
        if ($mevcut -and $mevcut.Length -eq 128 -and -not (Compare-Object $mevcut $blk -SyncWindow 0)) { Yaz '60 Hz eklentisi zaten kurulu. Etkin değilse bilgisayarı yeniden başlatın.'; exit 0 }
        Yaz 'HATA: Bu ekranda başka bir EDID geçersiz kılma zaten var (ör. CRU). Üzerine yazılmadı.'; exit 16
    }

    # --- Yedek
    New-Item -ItemType Directory -Force -Path $YedekKlasoru | Out-Null
    $ts = Get-Date -Format 'yyyyMMdd-HHmmss'
    $binYolu = Join-Path $YedekKlasoru "edid-$model-orijinal-$ts.bin"
    [IO.File]::WriteAllBytes($binYolu, $edid)
    $regYolu = Join-Path $YedekKlasoru "edid-$model-device-parameters-$ts.reg"
    & reg.exe export "HKLM\SYSTEM\CurrentControlSet\Enum\$ornek\Device Parameters" "$regYolu" /y | Out-Null
    Yaz "Yedek: $binYolu"

    # --- Yaz: blok 0 değiştirilmiş, uzantı blokları aynen
    New-Item -Path $ovYol -Force | Out-Null
    New-ItemProperty -LiteralPath $ovYol -Name '0' -PropertyType Binary -Value $blk -Force | Out-Null
    for ($b = 1; $b -lt ($edid.Length / 128); $b++) {
        New-ItemProperty -LiteralPath $ovYol -Name "$b" -PropertyType Binary -Value ([byte[]]$edid[(128 * $b)..(128 * $b + 127)]) -Force | Out-Null
    }
    $geri = (Get-ItemProperty -LiteralPath $ovYol -Name '0').'0'
    if (Compare-Object $geri $blk -SyncWindow 0) { Yaz 'HATA: Yazılan değer geri okunamadı; geri alınıyor.'; Remove-Item -LiteralPath $ovYol -Recurse -Force; exit 17 }

    Yaz ''
    Yaz 'TAMAM: 60 Hz modu eklendi. Etkin olması için bilgisayarı YENİDEN BAŞLATIN.'
    Yaz 'Yeniden başlattıktan sonra PilModu tasarruf modlarında 60 Hz''i deneyecek ve 15 sn içinde onayınızı isteyecek;'
    Yaz 'onaylamazsanız 165 Hz''e kendiliğinden döner. Tamamen geri almak için: 60Hz-Kaldir.cmd + yeniden başlatma.'
    exit 0
} catch {
    Yaz "HATA: $($_.Exception.Message)"
    exit 1
}
