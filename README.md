# PilModu

Acer Nitro AN515-58 için tek tıkla veya tek kısayolla üç pil modu arasında geçiş yapan küçük bir sistem tepsisi uygulaması. Tek bir .exe dosyasıdır ve Windows'ta zaten bulunan .NET Framework 4.8 ile çalışır. Mod değiştirirken yönetici izni (UAC) istemez.

| Mod | Ne yapar |
|---|---|
| **Varsayılan** | İlk kurulumda yedeklenen plana (Balanced), orijinal yenileme hızına (165 Hz) ve tasarruf öncesi parlaklığa döner. |
| **Normal tasarruf** | Pilde: turbo kapalı, işlemci en fazla %99, EPP 75, Windows güç modu katmanı devre dışı. Ekran 60 Hz (60 Hz eklentisi kuruluysa). |
| **Maksimum tasarruf** | Normal'e ek olarak işlemci en fazla %70, EPP 85, işler verimli (E) çekirdeklere, Enerji tasarrufu pilde hep açık, PCIe en fazla tasarruf, parlaklık %40. Steam, CurseForge ve Parsec kapatılır. |

Tasarruf modları yalnızca **pil (DC)** değerlerini değiştirir. Şarj (AC) değerleri orijinal planla birebir aynı kalır. Bu yüzden uygulama kapalı veya çökmüş olsa bile şarja takınca işlemci tam performansa döner.

## Kullanım

- **Tepsi simgesi:** sol veya sağ tıkla menüyü aç. Simge moda göre değişir: gri şimşek Varsayılan, yeşil **N** Normal, turuncu **M** Maksimum. Menünün üstünde anlık güç tüketimi (W) ve Windows'un tahmini kalan süresi görünür.
- **Kısayol:** `Ctrl+Shift+F10` modlar arasında sırayla geçer (Varsayılan → Normal → Maksimum → Varsayılan). Ctrl+Alt+harf kullanılmadı, çünkü Türkçe klavyede AltGr ile çakışır.
- **Otomatik geçiş** (menüden açılıp kapatılır): şarja takınca Varsayılan'a, şarjdan çekince en son seçilen tasarruf moduna geçer. Bunun için sürekli yoklama yapılmaz, Windows'un güç kaynağı olayı kullanılır.
- **Komut satırı:** `PilModu.exe --varsayilan`, `--normal`, `--maksimum`, `--dongu` (kısayolla aynı), `--cikis`. Uygulama zaten açıksa komut çalışan örneğe iletilir. Menüdeki **Araçlar → Masaüstüne mod kısayolları ekle** her mod için masaüstüne bir kısayol oluşturur.
- **Windows ile başlat:** varsayılan olarak açık. Oturum açılınca iki yoldan başlatılır: HKCU\Run kaydı ve Görev Zamanlayıcı'daki "PilModu" görevi. Görev, oturum açıldıktan 5 saniye sonra çalışır ve Windows'un Run kaydını atladığı durumlar için yedektir. İkisi birden çalışırsa ikinci kopya kendiliğinden kapanır. Kapatmak için menüdeki seçeneği kullan; bu ikisini birlikte kapatır. Görev Yöneticisi'ndeki başlangıç anahtarı yalnızca Run kaydını etkiler.
- **GPU tercihleri (Araçlar menüsünde):** tarayıcıları ve video oynatıcıları Windows grafik ayarlarında "Güç tasarrufu" (Intel Iris Xe) GPU'suna sabitler. Böylece RTX 4060 bu programlar yüzünden uyanmaz.

### Güvenli dönüş

| Durum | Ne olur |
|---|---|
| Menü → **Çıkış** | Önce Varsayılan'a dönülür, sonra uygulama kapanır. |
| Windows kapatma, yeniden başlatma veya oturum kapatma | Windows'a izin verilmeden önce Varsayılan eşzamanlı olarak uygulanır. Kapanış iptal edilirse önceki moda dönülür. |
| Çökme veya Görev Yöneticisi ile sonlandırma | Bir sonraki açılışta fark edilir: şarjdaysa Varsayılan, pildeyse son mod uygulanır. |
| Uygulama hiç çalışmıyorken şarja takma | AC değerlerine dokunulmadığı için işlemci yine tam performansla çalışır. |

## Ayarlar (`PilModu.json`)

Dosya, `PilModu.exe` ile aynı klasördedir (`%LOCALAPPDATA%\Programs\PilModu`). Menüdeki **Araçlar → Ayar dosyasını aç** ile açılabilir. Her mod uygulanırken dosya yeniden okunur: değiştirip kaydettikten sonra menüden modu yeniden seçmen yeterli. Kısayol değişikliği için uygulamayı yeniden başlat. Bir alan `null` ise o ayara dokunulmaz ve orijinal plandaki değer kullanılır.

| Alan | Windows ayarı | Anlamı |
|---|---|---|
| `turbo` | PERFBOOSTMODE | 0 = turbo kapalı (en büyük tasarruf), 2 = Windows varsayılanı (agresif turbo). |
| `enYuksekIslemciDurumu` | PROCTHROTTLEMAX (ve P/E çekirdek varyantları 1, 2) | İşlemci frekans tavanı, yüzde olarak. 99, turbonun kesin kapalı kalmasını sağlar. 70 ise tavanı yaklaşık %70'e indirir. |
| `enerjiPerformansTercihi` | PERFEPP (ve varyantları 1, 2) | İşlemciye verilen ipucu: 0 = performans, 100 = tasarruf. Balanced'in pil değeri 50'dir. |
| `zamanlamaPolitikasi` / `kisaZamanlamaPolitikasi` | SCHEDPOLICY / SHORTSCHEDPOLICY | İşlerin P ve E çekirdeklere dağıtımı. 4 = verimli (E) çekirdekleri tercih et, 5 = otomatik (Windows varsayılanı). |
| `enerjiTasarrufuEsigi` | ESBATTTHRESHOLD | Pil yüzdesi bu değere inince Enerji tasarrufu açılır. 100 = pildeyken her zaman açık. |
| `enerjiTasarrufuParlaklikAgirligi` | ESBRIGHTNESS | Enerji tasarrufu açıkken parlaklığın yüzde kaçına inileceği. 100 = ayrıca kısma; böylece %40 parlaklık %40 kalır. |
| `pcieGucYonetimi` | ASPM | PCIe bağlantı güç yönetimi: 0 kapalı, 1 orta, 2 en fazla tasarruf. |
| `gucModuKatmaniniAtla` | PERSONALITY (pilde "Güç tasarrufu") | Windows'un *Ayarlar → Güç modu* katmanı bu planlarda devreye girmez, böylece kendi EPP gibi değerlerini bizimkilerin üstüne yazamaz. Orijinal plandaki diğer tüm değerler bu sırada yeniden eşitlenir. |
| `yenilemeHizi` | (ekran) | Yalnızca dahili ekran için hedef Hz; çözünürlüğe ve harici ekranlara dokunulmaz. Hedef hız yoksa desteklenen en düşük hız kullanılır. Yeni bir hız ilk kez denenirken 15 saniyelik onay penceresi açılır. **Geri al** (veya Enter/Esc) eski hıza döner ve o hız bir daha denenmez. Süre dolarsa yalnızca eski hıza dönülür; bir sonraki seferde yeniden sorulur. |
| `parlaklik` | (WMI) ve VIDEONORMALLEVEL | Yüzde olarak. Değer planın pil parlaklığına da yazılır; böylece Windows şarjdan çekince %100'e geri döndürmez. Varsayılan'a geçince tasarruf öncesi parlaklık geri yüklenir; bu arada parlaklığı elle değiştirdiysen dokunulmaz. |
| `programlariKapat` | | `kapatilacakProgramlar` listesindeki programları kapatır. Önce düzgün kapatma denenir (Steam için `-shutdown`, diğerlerine pencere kapatma mesajı). `programKapatmaBeklemesiSaniye` içinde kapanmazlarsa zorla sonlandırılır. Kapananlar bildirimde listelenir. |
| `ayriPlanlarKullan` | | `true` olunca "PilModu - Normal" ve "PilModu - Maksimum" adlı ayrı planlar kullanılır. `false` olunca mevcut plan yedeklenip değiştirilir. |
| `kisayol`, `bildirimler`, `yenilemeOnaySuresiSaniye` | | Kısayol tuşu, mod değişince bildirim gösterilip gösterilmeyeceği ve onay penceresinin süresi. |

### Maksimum'da video takılıyorsa

Önce ayar dosyasında işlemci tavanını yükselt, gerekirse aşağıdakileri sırayla dene. Her değişiklikten sonra dosyayı kaydet ve menüden **Maksimum**'u yeniden seç.

1. `"enYuksekIslemciDurumu": 70` değerini **80** yap. Yetmezse **85** veya **90** dene.
2. Hâlâ takılıyorsa `"enerjiPerformansTercihi": 85` değerini **70** yap.
3. Son çare olarak `"zamanlamaPolitikasi": 4` değerini **5** (otomatik) yap; böylece video çözme P çekirdeklerde de çalışabilir.

Tarayıcının GPU tercihinin Intel'e sabitli olduğundan da emin ol (Araçlar → GPU tercihleri…). Intel Iris Xe donanımsal video çözme yapar ve RTX'e göre çok daha az güç harcar.

## 60 Hz eklentisi (isteğe bağlı, bir kerelik)

Panelin (AUO B156HAN12.H) kendi bilgisinde yalnızca 165 Hz var, bu yüzden Windows 60 Hz sunmuyor. Oysa panelin FreeSync aralığı 60–165 Hz. `araclar\60Hz-Ekle.cmd` aynı piksel saati ve yatay zamanlamayla, yalnızca dikey boşluğu uzatılmış bir 1920x1080 @ 60 Hz zamanlaması ekler. Bunu Windows'un EDID geçersiz kılma kaydı (`...\Device Parameters\EDID_OVERRIDE`) üzerinden yapar. Panele, BIOS'a veya sürücülere hiçbir şey yazılmaz. 165 Hz ana mod olduğu gibi kalır.

- **Eklemek için:** `60Hz-Ekle.cmd`'yi çalıştır, yönetici iznini onayla, sonra bilgisayarı yeniden başlat. Orijinal EDID önceden `%LOCALAPPDATA%\PilModu\yedek` klasörüne yedeklenir. `60Hz-Ekle.ps1 -Deneme` ise hiçbir şey yazmadan yapılacak değişikliği gösterir.
- **Yeniden başlattıktan sonra:** bir tasarruf modu seçince 60 Hz denenir ve 15 saniyelik onay penceresi açılır. Görüntü bozuksa **Esc**'ye bas: 165 Hz'e döner ve 60 Hz bir daha denenmez. Hiçbir şeye basmazsan da 15 saniye içinde 165 Hz'e kendiliğinden döner.
- **Kaldırmak için:** `60Hz-Kaldir.cmd`'yi çalıştır, yönetici iznini onayla ve bilgisayarı yeniden başlat.
- **Bu bilgisayarda denendi:** Intel sürücüsü eklentiyi kabul ediyor. Windows 1920x1080 için 60 ve 165 Hz sunuyor ve 60 Hz onaylandı. Hız değişimi yaklaşık 1,5 saniye sürer ve ekran bu sırada bir an kararır.

## Kaldırma

1. Menüden **Kaldır…**'ı seç ve onayla. Bu adım:
   - orijinal planı (Balanced) ve 165 Hz'i geri yükler,
   - "PilModu - …" planlarını siler,
   - Windows ile başlatma kaydını ve "PilModu" zamanlanmış görevini kaldırır,
   - GPU sabitlemelerini ve masaüstü kısayollarını geri alır.
2. Uygulama kapandıktan sonra `%LOCALAPPDATA%\Programs\PilModu` klasörünü sil.
3. 60 Hz eklentisini kurduysan `araclar\60Hz-Kaldir.cmd`'yi çalıştır ve bilgisayarı yeniden başlat. Klasörü silmeden önce bu betiği bir yere kopyala.
4. İstersen günlük ve yedeklerin bulunduğu `%LOCALAPPDATA%\PilModu` klasörünü de sil.

## Dosyalar

| Yer | İçerik |
|---|---|
| `%LOCALAPPDATA%\Programs\PilModu` | `PilModu.exe`, `PilModu.json`, `araclar\` |
| `%LOCALAPPDATA%\PilModu\PilModu.log` | Günlük. Her mod değişikliği, yazılan her değer, atlanan veya desteklenmeyen ayarlar ve hatalar buraya yazılır (1 MB'ta döner). Menüden **Araçlar → Günlüğü aç** ile açılır. |
| `%LOCALAPPDATA%\PilModu\yedek` | İlk kurulumdaki plan yedeği (`.pow`, `powercfg /import` ile geri yüklenebilir) ve metin dökümü (`-qh.txt`), EDID yedekleri. |
| `%LOCALAPPDATA%\PilModu\durum.json` | Etkin mod, orijinal plan ve Hz, saklanan parlaklık, GPU değişiklikleri. |
| `%LOCALAPPDATA%\PilModu\PilModu-kurulum-ve-testler.log` | Kurulum ve ilk testler sırasındaki günlük (arşiv). |

## Dokunulmayanlar

BIOS, fan kontrolü, undervolt, işlemci güç limitleri (PL1/PL2, MSR, WinRing0 vb. çekirdek sürücüleri), Aygıt Yöneticisi ve NVIDIA sürücü ayarları. Desteklenmeyen bir ayar uygulamayı çökertmez: o ayar atlanır ve günlüğe yazılır.

## Kaynaktan derleme

`derle.ps1` Windows'taki .NET Framework 4.8 derleyicisiyle (`csc.exe`) `bin\PilModu.exe` dosyasını üretir; ek bir SDK gerekmez. `test\Test-PilModu.ps1 -Ayrinti` uygulamadan bağımsız olarak etkin planın tüm değerlerini (powercfg), yenileme hızını, parlaklığı, güç modu katmanını ve Enerji tasarrufu durumunu okur ve orijinal planla karşılaştırır.
