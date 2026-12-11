// PilModu - ayar dosyası (PilModu.json, exe'nin yanında) ve durum dosyası (%LOCALAPPDATA%\PilModu\durum.json)
using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace PilModu
{
    public enum Mod { Varsayilan, Normal, Maksimum }

    static class ModAdlari
    {
        public static string Goster(Mod m)
        {
            switch (m)
            {
                case Mod.Normal: return "Normal tasarruf";
                case Mod.Maksimum: return "Maksimum tasarruf";
                default: return "Varsayılan";
            }
        }

        public static bool Coz(string metin, out Mod mod)
        {
            mod = Mod.Varsayilan;
            if (string.IsNullOrEmpty(metin)) return false;
            string m = metin.Trim().TrimStart('-', '/').ToLowerInvariant();
            if (m == "varsayilan" || m == "varsayılan") { mod = Mod.Varsayilan; return true; }
            if (m == "normal") { mod = Mod.Normal; return true; }
            if (m == "maksimum" || m == "maximum") { mod = Mod.Maksimum; return true; }
            return false;
        }
    }

    // null olan her değer "dokunma" demektir: ilgili ayar orijinal plandaki pil (DC) değerinde kalır.
    public class ModAyari
    {
        public int? turbo { get; set; }                            // PERFBOOSTMODE (0 = kapalı)
        public int? enYuksekIslemciDurumu { get; set; }            // PROCTHROTTLEMAX, ...1, ...2 (%)
        public int? enerjiPerformansTercihi { get; set; }          // PERFEPP, ...1, ...2 (0 = performans, 100 = tasarruf)
        public int? zamanlamaPolitikasi { get; set; }              // SCHEDPOLICY (4 = verimli çekirdekleri tercih et)
        public int? kisaZamanlamaPolitikasi { get; set; }          // SHORTSCHEDPOLICY
        public int? enerjiTasarrufuEsigi { get; set; }             // ESBATTTHRESHOLD (100 = pilde hep açık)
        public int? enerjiTasarrufuParlaklikAgirligi { get; set; } // ESBRIGHTNESS (100 = Enerji tasarrufu ekranı ayrıca karartmaz)
        public int? pcieGucYonetimi { get; set; }                  // ASPM (0 kapalı, 1 orta, 2 en yüksek tasarruf)
        public bool? gucModuKatmaniniAtla { get; set; }            // true: pilde Windows güç modu katmanı bu planda devre dışı
        public int? yenilemeHizi { get; set; }                     // Hz; yoksa desteklenen en düşük hız
        public int? parlaklik { get; set; }                        // %
        public bool? programlariKapat { get; set; }                // kapatilacakProgramlar listesini kapat
    }

    public class KapatilacakProgram
    {
        public string ad { get; set; }
        public List<string> surecler { get; set; }        // .exe olmadan süreç adları; ilki ana süreç
        public string kapatmaArgumani { get; set; }       // varsa ana exe bu argümanla çalıştırılarak düzgün kapatılır (Steam: -shutdown)
    }

    public class Ayarlar
    {
        public string kisayol { get; set; }
        public bool? bildirimler { get; set; }
        public bool? ayriPlanlarKullan { get; set; }
        public int? programKapatmaBeklemesiSaniye { get; set; }
        public int? yenilemeOnaySuresiSaniye { get; set; }
        public ModAyari normal { get; set; }
        public ModAyari maksimum { get; set; }
        public List<KapatilacakProgram> kapatilacakProgramlar { get; set; }

        public static Ayarlar Varsayilanlar()
        {
            Ayarlar a = new Ayarlar();
            a.kisayol = "Ctrl+Shift+F10";
            a.bildirimler = true;
            a.ayriPlanlarKullan = true;
            a.programKapatmaBeklemesiSaniye = 10;
            a.yenilemeOnaySuresiSaniye = 15;

            ModAyari n = new ModAyari();
            n.turbo = 0;
            n.enYuksekIslemciDurumu = 99;
            n.enerjiPerformansTercihi = 75;
            n.gucModuKatmaniniAtla = true;
            n.yenilemeHizi = 60;
            n.programlariKapat = false;
            a.normal = n;

            ModAyari m = new ModAyari();
            m.turbo = 0;
            m.enYuksekIslemciDurumu = 70;
            m.enerjiPerformansTercihi = 85;
            m.zamanlamaPolitikasi = 4;
            m.kisaZamanlamaPolitikasi = 4;
            m.enerjiTasarrufuEsigi = 100;
            m.enerjiTasarrufuParlaklikAgirligi = 100;
            m.pcieGucYonetimi = 2;
            m.gucModuKatmaniniAtla = true;
            m.yenilemeHizi = 60;
            m.parlaklik = 40;
            m.programlariKapat = true;
            a.maksimum = m;

            a.kapatilacakProgramlar = new List<KapatilacakProgram>();
            a.kapatilacakProgramlar.Add(Program_("Steam", "-shutdown", "steam", "steamwebhelper"));
            a.kapatilacakProgramlar.Add(Program_("CurseForge", null, "CurseForge"));
            a.kapatilacakProgramlar.Add(Program_("Parsec", null, "parsecd"));
            return a;
        }

        static KapatilacakProgram Program_(string ad, string arg, params string[] surecler)
        {
            KapatilacakProgram p = new KapatilacakProgram();
            p.ad = ad;
            p.kapatmaArgumani = arg;
            p.surecler = new List<string>(surecler);
            return p;
        }

        public ModAyari ModIcin(Mod m)
        {
            return m == Mod.Maksimum ? maksimum : (m == Mod.Normal ? normal : null);
        }

        // Ayar dosyasını her mod değişiminde yeniden okur; böylece dosyadaki değişiklikler yeniden başlatmadan geçerli olur.
        public static Ayarlar Yukle()
        {
            string yol = Yollar.AyarDosyasi;
            if (!File.Exists(yol))
            {
                Ayarlar v = Varsayilanlar();
                try { Json.Yaz(yol, v); Gunluk.Yaz("Varsayılan ayar dosyası oluşturuldu: " + yol); }
                catch (Exception ex) { Gunluk.Hata("ayar dosyası yazılamadı", ex); }
                return v;
            }
            try
            {
                Ayarlar a = Json.Oku<Ayarlar>(yol);
                if (a == null) throw new InvalidDataException("boş dosya");
                a.Tamamla();
                return a;
            }
            catch (Exception ex)
            {
                Gunluk.Hata("PilModu.json okunamadı, varsayılan değerler kullanılıyor", ex);
                SonOkumaHatasi = ex.Message;
                return Varsayilanlar();
            }
        }

        public static string SonOkumaHatasi;

        void Tamamla()
        {
            Ayarlar v = Varsayilanlar();
            if (string.IsNullOrEmpty(kisayol)) kisayol = v.kisayol;
            if (bildirimler == null) bildirimler = true;
            if (ayriPlanlarKullan == null) ayriPlanlarKullan = true;
            programKapatmaBeklemesiSaniye = Sinirla(programKapatmaBeklemesiSaniye ?? 10, 1, 120);
            yenilemeOnaySuresiSaniye = Sinirla(yenilemeOnaySuresiSaniye ?? 15, 5, 120);
            if (normal == null) normal = new ModAyari();
            if (maksimum == null) maksimum = new ModAyari();
            if (kapatilacakProgramlar == null) kapatilacakProgramlar = new List<KapatilacakProgram>();
            SinirlaMod(normal);
            SinirlaMod(maksimum);
            SonOkumaHatasi = null;
        }

        static void SinirlaMod(ModAyari m)
        {
            m.turbo = Sinirla(m.turbo, 0, 6);
            m.enYuksekIslemciDurumu = Sinirla(m.enYuksekIslemciDurumu, 5, 100);
            m.enerjiPerformansTercihi = Sinirla(m.enerjiPerformansTercihi, 0, 100);
            m.zamanlamaPolitikasi = Sinirla(m.zamanlamaPolitikasi, 0, 5);
            m.kisaZamanlamaPolitikasi = Sinirla(m.kisaZamanlamaPolitikasi, 0, 5);
            m.enerjiTasarrufuEsigi = Sinirla(m.enerjiTasarrufuEsigi, 0, 100);
            m.enerjiTasarrufuParlaklikAgirligi = Sinirla(m.enerjiTasarrufuParlaklikAgirligi, 0, 100);
            m.pcieGucYonetimi = Sinirla(m.pcieGucYonetimi, 0, 2);
            m.yenilemeHizi = Sinirla(m.yenilemeHizi, 1, 1000);
            m.parlaklik = Sinirla(m.parlaklik, 0, 100);
        }

        static int? Sinirla(int? d, int min, int max)
        {
            if (d == null) return null;
            return Math.Max(min, Math.Min(max, d.Value));
        }
    }

    public class GpuKaydi
    {
        public string yol { get; set; }
        public string oncekiDeger { get; set; }   // null: değer yoktu
    }

    public class Durum
    {
        public int surum { get; set; }
        public bool kurulumTamam { get; set; }
        public string orijinalPlan { get; set; }
        public string orijinalPlanAdi { get; set; }
        public int orijinalYenilemeHizi { get; set; }
        public string normalPlan { get; set; }
        public string maksimumPlan { get; set; }
        public bool mevcutPlaniDegistir { get; set; }              // özel plan oluşturulamadıysa true
        public Dictionary<string, int> yedekDcDegerleri { get; set; } // mevcut plan değiştirildiyse orijinal DC değerleri
        public string aktifMod { get; set; }
        public string sonTasarrufModu { get; set; }
        public int? oncekiParlaklik { get; set; }
        public int? uygulananParlaklik { get; set; }
        public bool otomatikGecis { get; set; }
        public bool calisiyor { get; set; }                        // temiz kapanışta false yapılır
        public bool gpuSoruldu { get; set; }
        public List<GpuKaydi> gpuDegisiklikleri { get; set; }
        public List<int> onaylananYenilemeHizlari { get; set; }
        public List<int> reddedilenYenilemeHizlari { get; set; }
        public List<string> kisayolDosyalari { get; set; }

        [ScriptIgnore]
        public Mod GecerliMod
        {
            get { Mod m; return ModAdlari.Coz(aktifMod, out m) ? m : Mod.Varsayilan; }
            set { aktifMod = value.ToString(); }
        }

        [ScriptIgnore]
        public Mod TasarrufModu
        {
            get { Mod m; return ModAdlari.Coz(sonTasarrufModu, out m) && m != Mod.Varsayilan ? m : Mod.Normal; }
            set { sonTasarrufModu = value.ToString(); }
        }

        public static Durum Yeni()
        {
            Durum d = new Durum();
            d.surum = 1;
            d.aktifMod = "Varsayilan";
            d.sonTasarrufModu = "Normal";
            d.otomatikGecis = true;
            d.Tamamla();
            return d;
        }

        void Tamamla()
        {
            if (yedekDcDegerleri == null) yedekDcDegerleri = new Dictionary<string, int>();
            if (gpuDegisiklikleri == null) gpuDegisiklikleri = new List<GpuKaydi>();
            if (onaylananYenilemeHizlari == null) onaylananYenilemeHizlari = new List<int>();
            if (reddedilenYenilemeHizlari == null) reddedilenYenilemeHizlari = new List<int>();
            if (kisayolDosyalari == null) kisayolDosyalari = new List<string>();
        }

        public static Durum Yukle()
        {
            try
            {
                if (File.Exists(Yollar.DurumDosyasi))
                {
                    Durum d = Json.Oku<Durum>(Yollar.DurumDosyasi);
                    if (d != null) { d.Tamamla(); return d; }
                }
            }
            catch (Exception ex) { Gunluk.Hata("durum.json okunamadı, yeni durum oluşturuluyor", ex); }
            return Yeni();
        }

        public void Kaydet()
        {
            try { Json.Yaz(Yollar.DurumDosyasi, this); }
            catch (Exception ex) { Gunluk.Hata("durum.json yazılamadı", ex); }
        }
    }
}
