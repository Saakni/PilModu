// PilModu - modların uygulanması, ilk kurulum ve kaldırma
using System;
using System.Collections.Generic;
using System.IO;

namespace PilModu
{
    public class UygulamaSonucu
    {
        public List<string> Ozet = new List<string>();
        public List<string> Uyarilar = new List<string>();
    }

    public class ModYoneticisi
    {
        public Durum Durum;
        public Ayarlar Ayarlar;

        // Yeni bir yenileme hızı ilk kez uygulanınca arayüz onay ister: (ekran, yeniHz, eskiHz)
        public Action<EkranModu, int, int> YenilemeOnayiIste;

        public ModYoneticisi(Durum durum)
        {
            Durum = durum;
            Ayarlar = Ayarlar.Yukle();
        }

        // ---------------------------------------------------------------- kurulum

        public void IlkKurulum()
        {
            Gunluk.Yaz("İlk kurulum başlıyor");
            Guid aktif = GucApi.AktifPlan();
            string ad = GucApi.Ad(aktif) ?? "";
            Guid orijinal = aktif;
            if (ad.StartsWith("PilModu", StringComparison.OrdinalIgnoreCase))
            {
                orijinal = GucApi.Var(GucApi.BALANCED) ? GucApi.BALANCED : aktif;
                Gunluk.Yaz("Aktif plan zaten bir PilModu planı; orijinal olarak " + orijinal + " kullanılacak");
            }
            Durum.orijinalPlan = orijinal.ToString();
            Durum.orijinalPlanAdi = GucApi.Ad(orijinal);
            Gunluk.Yaz("Orijinal plan: " + Durum.orijinalPlanAdi + " (" + orijinal + ")");

            // 1) Hiçbir şey değişmeden önce yedek
            string zaman = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            GucApi.MetinYedegi(orijinal, Path.Combine(Yollar.YedekKlasoru, "orijinal-plan-" + zaman + "-qh.txt"));
            string pow = Path.Combine(Yollar.YedekKlasoru, "orijinal-plan-" + zaman + ".pow");
            bool tamam = GucApi.Disari(orijinal, pow, false);
            if (!tamam)
            {
                Gunluk.Yaz("powercfg /export yönetici izni istiyor; bir kez UAC onayı isteniyor");
                tamam = GucApi.Disari(orijinal, pow, true);
            }
            Gunluk.Yaz(tamam ? "Yedek alındı: " + pow : "powercfg /export yedeği alınamadı; yalnızca /qh metin yedeği var");

            // 2) Orijinal yenileme hızı
            string aygit = Ekran.DahiliEkranBul();
            EkranModu e = aygit != null ? Ekran.Simdiki(aygit) : null;
            Durum.orijinalYenilemeHizi = e != null ? e.Hz : 0;
            Gunluk.Yaz("Dahili ekran: " + (aygit ?? "bulunamadı") + (e != null ? " " + e.Genislik + "x" + e.Yukseklik + " @ " + e.Hz + " Hz" : ""));

            // 3) Planlar
            PlanlariHazirla();

            // 4) Windows ile başlat (varsayılan açık)
            try { Baslangic.Ayarla(true); } catch (Exception ex) { Gunluk.Hata("başlangıç kaydı", ex); }

            Durum.kurulumTamam = true;
            Durum.GecerliMod = Mod.Varsayilan;
            Durum.Kaydet();
            Gunluk.Yaz("İlk kurulum tamamlandı");
        }

        public void PlanlariHazirla()
        {
            if (Durum.mevcutPlaniDegistir) return;
            Guid kaynak = OrijinalPlan();
            Durum.normalPlan = PlanHazirla(Durum.normalPlan, "PilModu - Normal", kaynak);
            Durum.maksimumPlan = PlanHazirla(Durum.maksimumPlan, "PilModu - Maksimum", kaynak);
            if (Durum.normalPlan == null || Durum.maksimumPlan == null)
            {
                Durum.mevcutPlaniDegistir = true;
                Gunluk.Yaz("Özel plan oluşturulamadı; mevcut planın pil değerleri yedeklenip değiştirilecek");
            }
            Durum.Kaydet();
        }

        static string PlanHazirla(string kayitli, string ad, Guid kaynak)
        {
            Guid g;
            if (TryGuid(kayitli, out g) && GucApi.Var(g)) return kayitli;
            Guid? bulunan = GucApi.AdlaBul(ad);
            if (bulunan != null) { Gunluk.Yaz("Mevcut plan yeniden kullanılıyor: " + ad); return bulunan.Value.ToString(); }
            try
            {
                Guid yeni = GucApi.Kopyala(kaynak, ad, "PilModu tarafından oluşturuldu. Şarj (AC) değerleri orijinal planla aynıdır; yalnızca pil (DC) değerleri farklıdır.");
                Gunluk.Yaz("Plan oluşturuldu: " + ad + " (" + yeni + ")");
                return yeni.ToString();
            }
            catch (Exception ex) { Gunluk.Hata("plan oluşturma: " + ad, ex); return null; }
        }

        static bool TryGuid(string s, out Guid g)
        {
            g = Guid.Empty;
            if (string.IsNullOrEmpty(s)) return false;
            try { g = new Guid(s); return true; } catch { return false; }
        }

        public Guid OrijinalPlan()
        {
            Guid g;
            if (TryGuid(Durum.orijinalPlan, out g) && GucApi.Var(g)) return g;
            Gunluk.Yaz("Orijinal plan bulunamadı; Dengeli (Balanced) kullanılıyor");
            return GucApi.Var(GucApi.BALANCED) ? GucApi.BALANCED : GucApi.AktifPlan();
        }

        bool MevcutPlanModu()
        {
            return Durum.mevcutPlaniDegistir || Ayarlar.ayriPlanlarKullan == false;
        }

        public Guid BeklenenPlan(Mod m)
        {
            if (m == Mod.Varsayilan || MevcutPlanModu()) return OrijinalPlan();
            Guid g;
            string kayit = m == Mod.Normal ? Durum.normalPlan : Durum.maksimumPlan;
            return TryGuid(kayit, out g) ? g : OrijinalPlan();
        }

        Guid TasarrufPlani(Mod m)
        {
            Guid g;
            string kayit = m == Mod.Normal ? Durum.normalPlan : Durum.maksimumPlan;
            if (TryGuid(kayit, out g) && GucApi.Var(g)) return g;
            Gunluk.Yaz(m + " planı bulunamadı, yeniden oluşturuluyor");
            if (m == Mod.Normal) Durum.normalPlan = null; else Durum.maksimumPlan = null;
            PlanlariHazirla();
            kayit = m == Mod.Normal ? Durum.normalPlan : Durum.maksimumPlan;
            if (TryGuid(kayit, out g)) return g;
            return OrijinalPlan();
        }

        // ---------------------------------------------------------------- uygulama

        public UygulamaSonucu Uygula(Mod mod, string neden)
        {
            Ayarlar = Ayarlar.Yukle();
            UygulamaSonucu s = new UygulamaSonucu();
            Gunluk.Yaz("=== Mod uygulanıyor: " + mod + " (" + neden + ")");
            int? oncekiParlaklik = Parlaklik.Oku();

            try { PlanUygula(mod, s); }
            catch (Exception ex) { Gunluk.Hata("güç planı", ex); s.Uyarilar.Add("Güç planı uygulanamadı: " + ex.Message); }

            try { EkranUygula(mod, s); }
            catch (Exception ex) { Gunluk.Hata("yenileme hızı", ex); s.Uyarilar.Add("Yenileme hızı değiştirilemedi"); }

            try { ParlaklikUygula(mod, oncekiParlaklik, s); }
            catch (Exception ex) { Gunluk.Hata("parlaklık", ex); s.Uyarilar.Add("Parlaklık ayarlanamadı"); }

            Durum.GecerliMod = mod;
            if (mod != Mod.Varsayilan) Durum.TasarrufModu = mod;
            Durum.Kaydet();
            Gunluk.Yaz("=== " + mod + " tamam. " + string.Join(", ", s.Ozet.ToArray())
                + (s.Uyarilar.Count > 0 ? " | Uyarılar: " + string.Join("; ", s.Uyarilar.ToArray()) : ""));
            return s;
        }

        void PlanUygula(Mod mod, UygulamaSonucu s)
        {
            Guid orijinal = OrijinalPlan();
            if (mod == Mod.Varsayilan)
            {
                if (Durum.yedekDcDegerleri.Count > 0) GeriYukle(orijinal, s);
                uint rc = GucApi.AktifYap(orijinal);
                if (rc != 0) s.Uyarilar.Add("Orijinal plan etkinleştirilemedi (" + rc + ")");
                else s.Ozet.Add("Plan: " + (GucApi.Ad(orijinal) ?? orijinal.ToString()));
                Gunluk.Yaz("Aktif plan: " + GucApi.Ad(orijinal) + " rc=" + rc);
                return;
            }

            ModAyari ma = Ayarlar.ModIcin(mod);
            bool mevcutPlan = MevcutPlanModu();
            if (!mevcutPlan && Durum.yedekDcDegerleri.Count > 0) GeriYukle(orijinal, s); // yöntem değiştiyse önce eski değişiklikleri geri al
            Guid hedef = mevcutPlan ? orijinal : TasarrufPlani(mod);
            DegerleriYaz(hedef, ma, orijinal, mevcutPlan, s);
            uint rc2 = GucApi.AktifYap(hedef);
            Gunluk.Yaz("Aktif plan: " + GucApi.Ad(hedef) + " rc=" + rc2);
            if (rc2 != 0) s.Uyarilar.Add("Plan etkinleştirilemedi (" + rc2 + ")");

            if (ma.turbo == 0) s.Ozet.Add("Turbo kapalı");
            if (ma.enYuksekIslemciDurumu != null) s.Ozet.Add("İşlemci en fazla %" + ma.enYuksekIslemciDurumu);
            if (ma.enerjiPerformansTercihi != null) s.Ozet.Add("EPP " + ma.enerjiPerformansTercihi);
            if (ma.zamanlamaPolitikasi == 4) s.Ozet.Add("Verimli çekirdekler");
            if (ma.enerjiTasarrufuEsigi == 100) s.Ozet.Add("Enerji tasarrufu açık");
        }

        void DegerleriYaz(Guid plan, ModAyari m, Guid orijinal, bool mevcutPlan, UygulamaSonucu s)
        {
            List<KeyValuePair<GucAyari, int?>> eslesme = GucAyarlari.Eslestir(m);
            GucAyari P = GucAyarlari.PERSONALITY;

            if (!mevcutPlan)
            {
                // 1) Plan türü önce yazılır: türün değişmesi Windows'un o türe ait varsayılanlarını
                //    birçok pil ayarına geri yazar; bu yüzden ardından tüm ayarlar orijinalle eşitlenir.
                int? katman = null;
                foreach (KeyValuePair<GucAyari, int?> c in eslesme) if (c.Key == P) katman = c.Value;
                uint? oAc = GucApi.AcOku(orijinal, P), oDc = GucApi.DcOku(orijinal, P);
                if (oAc != null && GucApi.AcOku(plan, P) != oAc)
                {
                    GucApi.AcYaz(plan, P, oAc.Value);
                    Gunluk.Yaz("PERSONALITY (AC) orijinale döndürüldü: " + oAc);
                }
                uint? hedefDc = katman != null ? (uint?)katman.Value : oDc;
                uint? simdiDc = GucApi.DcOku(plan, P);
                if (hedefDc != null && simdiDc != hedefDc)
                {
                    uint rc = GucApi.DcYaz(plan, P, hedefDc.Value);
                    Gunluk.Yaz("PERSONALITY (DC): " + simdiDc + " -> " + hedefDc + " rc=" + rc);
                }

                // 2) Diğer tüm ayarlar (184 civarı) orijinal planla eşitlenir: AC her zaman, DC ise bu modun değiştirmedikleri.
                HashSet<string> tumuyle = new HashSet<string>();
                tumuyle.Add(P.Anahtar);
                HashSet<string> dcHaric = new HashSet<string>();
                foreach (KeyValuePair<GucAyari, int?> c in eslesme) if (c.Value != null) dcHaric.Add(c.Key.Anahtar);
                int n = GucApi.Esitle(plan, orijinal, tumuyle, dcHaric);
                Gunluk.Yaz("Orijinal planla eşitleme: " + n + " değer güncellendi");
            }

            // 3) Bu modun pil (DC) değerleri
            List<KeyValuePair<GucAyari, uint>> yazilacak = new List<KeyValuePair<GucAyari, uint>>();
            bool yedekDegisti = false;
            foreach (KeyValuePair<GucAyari, int?> cift in eslesme)
            {
                GucAyari a = cift.Key;
                if (a == P) continue;                               // plan türü yukarıda (mevcut plan yönteminde hiç değiştirilmez)
                if (!mevcutPlan && cift.Value == null) continue;    // eşitleme zaten orijinal değeri yazdı
                uint? mevcut = GucApi.DcOku(plan, a);
                if (mevcut == null)
                {
                    if (a.Istege) Gunluk.Yaz(a.Ad + " bu sistemde yok, atlandı");
                    else { s.Uyarilar.Add(a.Ad + " desteklenmiyor, atlandı"); Gunluk.Yaz(a.Ad + " okunamadı (desteklenmiyor), atlandı"); }
                    continue;
                }
                uint hedef;
                if (cift.Value != null) hedef = (uint)cift.Value.Value;
                else if (mevcutPlan)
                {
                    int y;
                    if (!Durum.yedekDcDegerleri.TryGetValue(a.Anahtar, out y)) continue; // hiç değiştirilmemiş
                    hedef = (uint)y;
                }
                else
                {
                    uint? o = GucApi.DcOku(orijinal, a);
                    if (o == null) continue;
                    hedef = o.Value;
                }
                if (mevcutPlan && !Durum.yedekDcDegerleri.ContainsKey(a.Anahtar) && mevcut.Value != hedef)
                {
                    Durum.yedekDcDegerleri[a.Anahtar] = (int)mevcut.Value;
                    yedekDegisti = true;
                }
                if (mevcut.Value != hedef) yazilacak.Add(new KeyValuePair<GucAyari, uint>(a, hedef));
            }
            if (yedekDegisti) Durum.Kaydet(); // değiştirmeden önce orijinal değerler diske

            foreach (KeyValuePair<GucAyari, uint> y in yazilacak)
            {
                uint eski = GucApi.DcOku(plan, y.Key) ?? 0;
                uint rc = GucApi.DcYaz(plan, y.Key, y.Value);
                if (rc != 0) { s.Uyarilar.Add(y.Key.Ad + " yazılamadı (" + rc + ")"); Gunluk.Yaz(y.Key.Ad + " yazılamadı rc=" + rc); }
                else Gunluk.Yaz(y.Key.Ad + " (DC): " + eski + " -> " + y.Value);
            }
        }

        void GeriYukle(Guid orijinal, UygulamaSonucu s)
        {
            foreach (KeyValuePair<string, int> kv in new List<KeyValuePair<string, int>>(Durum.yedekDcDegerleri))
            {
                GucAyari a = Array.Find(GucAyarlari.Tumu, delegate (GucAyari x) { return x.Anahtar == kv.Key; });
                if (a == null) continue;
                uint rc = GucApi.DcYaz(orijinal, a, (uint)kv.Value);
                Gunluk.Yaz("Geri yüklendi " + a.Ad + " (DC) = " + kv.Value + " rc=" + rc);
                if (rc != 0) s.Uyarilar.Add(a.Ad + " geri yüklenemedi (" + rc + ")");
            }
            Durum.yedekDcDegerleri.Clear();
            Durum.Kaydet();
        }

        void EkranUygula(Mod mod, UygulamaSonucu s)
        {
            string aygit = Ekran.DahiliEkranBul();
            if (aygit == null) { Gunluk.Yaz("Dahili ekran bulunamadı (kapak kapalı olabilir), yenileme hızı atlandı"); return; }
            EkranModu e = Ekran.Simdiki(aygit);
            if (e == null) return;
            List<int> hizlar = Ekran.Hizlar(e);
            if (hizlar.Count == 0) return;
            Gunluk.Yaz("Dahili ekran " + aygit + " " + e.Genislik + "x" + e.Yukseklik + " şu an " + e.Hz + " Hz; desteklenen: " + string.Join(", ", hizlar.ConvertAll<string>(delegate (int h) { return h.ToString(); }).ToArray()));

            int hedef;
            string not = "";
            if (mod == Mod.Varsayilan)
            {
                int o = Durum.orijinalYenilemeHizi;
                if (o <= 0) return;
                hedef = hizlar.Contains(o) ? o : hizlar[hizlar.Count - 1];
            }
            else
            {
                int? istenen = Ayarlar.ModIcin(mod).yenilemeHizi;
                if (istenen == null) return;
                if (hizlar.Contains(istenen.Value)) hedef = istenen.Value;
                else
                {
                    hedef = hizlar[0];
                    not = " (" + istenen + " Hz desteklenmiyor)";
                    Gunluk.Yaz(istenen + " Hz desteklenmiyor; desteklenen en düşük hız: " + hedef + " Hz");
                }
                if (Durum.reddedilenYenilemeHizlari.Contains(hedef))
                {
                    s.Uyarilar.Add(hedef + " Hz daha önce reddedildiği için uygulanmadı");
                    return;
                }
            }

            if (hedef == e.Hz) { s.Ozet.Add(hedef + " Hz" + not); return; }
            int rc = Ekran.HizAyarla(e, hedef);
            if (rc != 0)
            {
                s.Uyarilar.Add(hedef + " Hz uygulanamadı (kod " + rc + ")");
                Gunluk.Yaz("ChangeDisplaySettingsEx " + hedef + " Hz rc=" + rc);
                return;
            }
            Gunluk.Yaz("Yenileme hızı: " + e.Hz + " -> " + hedef + " Hz");
            s.Ozet.Add(hedef + " Hz" + not);
            if (mod != Mod.Varsayilan && hedef != Durum.orijinalYenilemeHizi
                && !Durum.onaylananYenilemeHizlari.Contains(hedef) && YenilemeOnayiIste != null)
                YenilemeOnayiIste(e, hedef, e.Hz);
        }

        public void YenilemeOnaySonucu(EkranModu e, int yeniHz, int eskiHz, bool? sonuc)
        {
            if (sonuc == true)
            {
                if (!Durum.onaylananYenilemeHizlari.Contains(yeniHz)) Durum.onaylananYenilemeHizlari.Add(yeniHz);
                Gunluk.Yaz(yeniHz + " Hz kullanıcı tarafından onaylandı");
            }
            else
            {
                EkranModu simdi = Ekran.Simdiki(e.Aygit);
                if (simdi != null && simdi.Hz == yeniHz)
                {
                    int rc = Ekran.HizAyarla(simdi, eskiHz);
                    Gunluk.Yaz(yeniHz + " Hz " + (sonuc == false ? "reddedildi" : "onaylanmadı (süre doldu)") + "; " + eskiHz + " Hz'e dönüldü rc=" + rc);
                }
                if (sonuc == false && !Durum.reddedilenYenilemeHizlari.Contains(yeniHz)) Durum.reddedilenYenilemeHizlari.Add(yeniHz);
            }
            Durum.Kaydet();
        }

        void ParlaklikUygula(Mod mod, int? oncekiParlaklik, UygulamaSonucu s)
        {
            int? hedef = mod == Mod.Varsayilan ? null : Ayarlar.ModIcin(mod).parlaklik;
            int? simdi = Parlaklik.Oku();
            if (simdi == null && oncekiParlaklik == null) return; // WMI parlaklığı yok

            if (hedef != null)
            {
                if (Durum.oncekiParlaklik == null) Durum.oncekiParlaklik = oncekiParlaklik;
                if (simdi != hedef) Parlaklik.Ayarla(hedef.Value);
                Durum.uygulananParlaklik = hedef;
                s.Ozet.Add("Parlaklık %" + hedef);
                Gunluk.Yaz("Parlaklık: " + oncekiParlaklik + " -> " + hedef + " (geri dönüş için saklanan: " + Durum.oncekiParlaklik + ")");
                return;
            }

            int? geri = oncekiParlaklik; // plan değişimi parlaklığı oynatırsa kullanıcının değerini koru
            if (Durum.uygulananParlaklik != null)
            {
                if (oncekiParlaklik != null && Durum.oncekiParlaklik != null
                    && Math.Abs(oncekiParlaklik.Value - Durum.uygulananParlaklik.Value) <= 1)
                {
                    geri = Durum.oncekiParlaklik;
                    s.Ozet.Add("Parlaklık %" + geri + " (geri yüklendi)");
                }
                else Gunluk.Yaz("Parlaklık elle değiştirilmiş; eski değere dönülmedi");
                Durum.uygulananParlaklik = null;
                Durum.oncekiParlaklik = null;
            }
            if (geri != null && simdi != geri)
            {
                Parlaklik.Ayarla(geri.Value);
                Gunluk.Yaz("Parlaklık: " + simdi + " -> " + geri);
            }
        }

        // Mod uygulandıktan birkaç saniye sonra tek seferlik kontrol: Windows parlaklığı eski değere geri çektiyse yeniden ayarla.
        // Kullanıcı bu arada başka bir değere getirdiyse dokunma.
        public void ParlaklikDogrula(Mod mod)
        {
            if (mod == Mod.Varsayilan || Durum.GecerliMod != mod) return;
            ModAyari ma = Ayarlar.ModIcin(mod);
            if (ma == null || ma.parlaklik == null || Durum.uygulananParlaklik == null) return;
            int? simdi = Parlaklik.Oku();
            if (simdi == null || Math.Abs(simdi.Value - ma.parlaklik.Value) <= 1) return;
            if (Durum.oncekiParlaklik != null && Math.Abs(simdi.Value - Durum.oncekiParlaklik.Value) <= 1)
            {
                Gunluk.Yaz("Parlaklık Windows tarafından %" + simdi + " değerine geri çekilmiş; yeniden %" + ma.parlaklik);
                Parlaklik.Ayarla(ma.parlaklik.Value);
            }
            else Gunluk.Yaz("Parlaklık sonradan %" + simdi + " olmuş (elle değiştirildi sayıldı, dokunulmadı)");
        }

        // ---------------------------------------------------------------- kaldırma

        public List<string> Kaldir()
        {
            List<string> yapilan = new List<string>();
            Uygula(Mod.Varsayilan, "kaldırma");
            Guid orijinal = OrijinalPlan();
            yapilan.Add("Orijinal plan etkin: " + GucApi.Ad(orijinal));
            if (Durum.orijinalYenilemeHizi > 0) yapilan.Add("Yenileme hızı: " + Durum.orijinalYenilemeHizi + " Hz");

            List<Guid> silinecek = new List<Guid>();
            Guid g;
            if (TryGuid(Durum.normalPlan, out g)) silinecek.Add(g);
            if (TryGuid(Durum.maksimumPlan, out g)) silinecek.Add(g);
            foreach (Guid p in GucApi.Planlar())
            {
                string ad = GucApi.Ad(p) ?? "";
                if (ad.StartsWith("PilModu - ", StringComparison.OrdinalIgnoreCase) && !silinecek.Contains(p)) silinecek.Add(p);
            }
            foreach (Guid p in silinecek)
            {
                if (!GucApi.Var(p)) continue;
                string ad = GucApi.Ad(p);
                if (GucApi.AktifPlan() == p) GucApi.AktifYap(orijinal);
                uint rc = GucApi.Sil(p);
                Gunluk.Yaz("Plan silindi: " + ad + " rc=" + rc);
                yapilan.Add(rc == 0 ? "Silindi: " + ad : ad + " silinemedi (" + rc + ")");
            }

            try { Baslangic.Ayarla(false); yapilan.Add("Başlangıç kaydı kaldırıldı"); }
            catch (Exception ex) { Gunluk.Hata("başlangıç kaydı", ex); }
            int gpu = Durum.gpuDegisiklikleri.Count;
            GpuTercihleri.HepsiniGeriAl(Durum);
            if (gpu > 0) yapilan.Add("GPU tercihleri geri alındı (" + gpu + ")");
            if (Durum.kisayolDosyalari.Count > 0) { Kisayollar.Sil(Durum); yapilan.Add("Masaüstü kısayolları silindi"); }

            try { if (File.Exists(Yollar.DurumDosyasi)) File.Delete(Yollar.DurumDosyasi); } catch (Exception ex) { Gunluk.Hata("durum silme", ex); }
            if (EdidGecersizKilmaVarMi())
                yapilan.Add("DİKKAT: 60 Hz eklentisi (EDID) hâlâ kurulu. Kaldırmak için araclar\\60Hz-Kaldir.cmd çalıştırıp (yönetici izni ister) bilgisayarı yeniden başlatın.");
            Gunluk.Yaz("Kaldırma tamamlandı: " + string.Join("; ", yapilan.ToArray()));
            return yapilan;
        }

        // 60Hz-Ekle.ps1 ile kurulan EDID geçersiz kılma var mı? (yalnızca okur; silmek yönetici izni ister)
        static bool EdidGecersizKilmaVarMi()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey ekranlar = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY"))
                {
                    if (ekranlar == null) return false;
                    foreach (string model in ekranlar.GetSubKeyNames())
                        using (Microsoft.Win32.RegistryKey m = ekranlar.OpenSubKey(model))
                        {
                            if (m == null) continue;
                            foreach (string ornek in m.GetSubKeyNames())
                                using (Microsoft.Win32.RegistryKey o = m.OpenSubKey(ornek + @"\Device Parameters\EDID_OVERRIDE"))
                                    if (o != null) return true;
                        }
                }
            }
            catch (Exception ex) { Gunluk.Hata("EDID kontrolü", ex); }
            return false;
        }
    }
}
