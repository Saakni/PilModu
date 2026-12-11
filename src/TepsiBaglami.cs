// PilModu - sistem tepsisi: menü, kısayol, güç olayları, oturum kapanışı, tek örnek iletişimi
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace PilModu
{
    class TepsiBaglami : ApplicationContext
    {
        readonly NotifyIcon ikon = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly ModYoneticisi yonetici;
        readonly Durum durum;
        readonly MesajPenceresi pencere;
        readonly SynchronizationContext ui;
        readonly System.Windows.Forms.Timer gucGecikmesi = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer parlaklikKontrol = new System.Windows.Forms.Timer();  // mod başına en fazla 2 kez çalışır, yoklama değil
        int parlaklikKontrolKalan;
        Mod parlaklikKontrolModu;

        ToolStripMenuItem baslik, gucSatiri, kalanSatiri, kisayolSatiri, miVarsayilan, miNormal, miMaksimum, miOtomatik, miBaslangic;
        bool sonBilinenSarj, bekleyenSarj;
        bool kapaniyor, oturumBitiyor;
        Mod oturumOncesiMod;
        bool planDisaridanDegisti;
        int programKapatmaSuruyor;
        YenilemeOnayFormu onayFormu;
        GpuFormu gpuFormu;
        string kisayolMetni = "";

        const int KISAYOL_ID = 1;

        public TepsiBaglami(string komut)
        {
            Gunluk.Yaz("##### PilModu başlatıldı (" + Yollar.ExeYolu + ") komut=" + (komut ?? "-"));
            durum = Durum.Yukle();
            yonetici = new ModYoneticisi(durum);
            yonetici.YenilemeOnayiIste = YenilemeOnayiGoster;

            MenuyuKur();
            ikon.ContextMenuStrip = menu;
            ikon.Icon = Simgeler.Tepsi(durum.GecerliMod);
            ikon.Text = "PilModu";
            ikon.MouseUp += IkonTiklandi;
            ikon.Visible = true;
            ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            pencere = new MesajPenceresi(this);

            bool ilk = !durum.kurulumTamam;
            if (ilk)
            {
                try { yonetici.IlkKurulum(); }
                catch (Exception ex) { Gunluk.Hata("ilk kurulum", ex); Bildir("PilModu", "İlk kurulumda hata: " + ex.Message + " (ayrıntı günlükte)"); }
            }
            else
            {
                Baslangic.YoluGuncelle();
                yonetici.PlanlariHazirla(); // silinmiş plan varsa yeniden oluştur
            }

            bool cokmus = !ilk && durum.calisiyor;
            if (cokmus) Gunluk.Yaz("Önceki çalışma düzgün kapanmamış (çökme veya Görev Yöneticisi)");
            durum.calisiyor = true;
            durum.Kaydet();

            sonBilinenSarj = Pil.SarjdaMi();
            gucGecikmesi.Interval = 1500;
            gucGecikmesi.Tick += GucGecikmesiDoldu;
            parlaklikKontrol.Tick += ParlaklikKontrolZamani;
            pencere.GucBildirimleriniKaydet();
            KisayoluKaydet();

            // Açılış modu
            Mod hedef; string neden; bool bildir;
            Mod komutModu;
            if (komut != null && ModAdlari.Coz(komut, out komutModu)) { hedef = komutModu; neden = "komut satırı"; bildir = true; }
            else if (sonBilinenSarj) { hedef = Mod.Varsayilan; neden = cokmus ? "beklenmedik kapanış sonrası, şarjda" : "açılış, şarjda"; bildir = cokmus && durum.GecerliMod != Mod.Varsayilan; }
            else if (cokmus) { hedef = durum.GecerliMod; neden = "beklenmedik kapanış sonrası, pilde"; bildir = true; }
            else if (durum.otomatikGecis) { hedef = durum.TasarrufModu; neden = "açılış, pilde"; bildir = true; }
            else { hedef = Mod.Varsayilan; neden = "açılış"; bildir = false; }
            ModUygula(hedef, neden, bildir);

            if (ilk) Bildir("PilModu çalışıyor", "Modlar arasında geçmek için " + kisayolMetni + " veya tepsi simgesini kullan.");
            if (!durum.gpuSoruldu) GpuFormunuAc(true);
            if (Ayarlar.SonOkumaHatasi != null)
                Bildir("PilModu.json okunamadı", "Varsayılan değerler kullanılıyor: " + Ayarlar.SonOkumaHatasi);            if (komut == "kisayollar") KomutGeldi("kisayollar");
        }

        // ------------------------------------------------------------------ menü

        void MenuyuKur()
        {
            baslik = new ToolStripMenuItem("PilModu");
            baslik.Font = new Font(menu.Font, FontStyle.Bold);
            baslik.Enabled = false;
            gucSatiri = new ToolStripMenuItem("Anlık tüketim: …"); gucSatiri.Enabled = false;
            kalanSatiri = new ToolStripMenuItem("Kalan süre: …"); kalanSatiri.Enabled = false;
            kisayolSatiri = new ToolStripMenuItem(""); kisayolSatiri.Enabled = false;

            miVarsayilan = new ToolStripMenuItem("Varsayılan", null, delegate { ModUygula(Mod.Varsayilan, "menü", true); });
            miNormal = new ToolStripMenuItem("Normal tasarruf", null, delegate { ModUygula(Mod.Normal, "menü", true); });
            miMaksimum = new ToolStripMenuItem("Maksimum tasarruf", null, delegate { ModUygula(Mod.Maksimum, "menü", true); });
            miVarsayilan.Image = Simgeler.Ciz(Mod.Varsayilan, 16);
            miNormal.Image = Simgeler.Ciz(Mod.Normal, 16);
            miMaksimum.Image = Simgeler.Ciz(Mod.Maksimum, 16);

            miOtomatik = new ToolStripMenuItem("Şarja takınca Varsayılan, çekince tasarruf modu", null, delegate
            {
                durum.otomatikGecis = !durum.otomatikGecis;
                durum.Kaydet();
                Gunluk.Yaz("Otomatik geçiş: " + durum.otomatikGecis);
                GorunumuGuncelle();
            });
            miBaslangic = new ToolStripMenuItem("Windows ile başlat", null, delegate
            {
                try { Baslangic.Ayarla(!Baslangic.AcikMi()); } catch (Exception ex) { Gunluk.Hata("başlangıç", ex); }
                GorunumuGuncelle();
            });

            ToolStripMenuItem araclar = new ToolStripMenuItem("Araçlar");
            araclar.DropDownItems.Add("GPU tercihleri…", null, delegate { GpuFormunuAc(false); });
            araclar.DropDownItems.Add("Masaüstüne mod kısayolları ekle", null, delegate { KomutGeldi("kisayollar"); });
            araclar.DropDownItems.Add("Ayar dosyasını aç (PilModu.json)", null, delegate { Ac("notepad.exe", "\"" + Yollar.AyarDosyasi + "\""); });
            araclar.DropDownItems.Add("Günlüğü aç", null, delegate { Ac("notepad.exe", "\"" + Yollar.GunlukDosyasi + "\""); });
            araclar.DropDownItems.Add("Veri klasörünü aç", null, delegate { Ac("explorer.exe", "\"" + Yollar.VeriKlasoru + "\""); });

            menu.Items.Add(baslik);
            menu.Items.Add(gucSatiri);
            menu.Items.Add(kalanSatiri);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miVarsayilan);
            menu.Items.Add(miNormal);
            menu.Items.Add(miMaksimum);
            menu.Items.Add(kisayolSatiri);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miOtomatik);
            menu.Items.Add(miBaslangic);
            menu.Items.Add(araclar);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Kaldır…", null, delegate { Kaldir(); });
            menu.Items.Add("Çıkış", null, delegate { Cikis(); });
            menu.Opening += delegate { MenuAciliyor(); };
        }

        void MenuAciliyor()
        {
            GorunumuGuncelle();
            gucSatiri.Text = "Anlık tüketim: ölçülüyor…";
            kalanSatiri.Text = Pil.KalanSatiri();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string g = Pil.GucSatiri();
                string k = Pil.KalanSatiri();
                ui.Post(delegate { gucSatiri.Text = g; kalanSatiri.Text = k; }, null);
            });
        }

        void IkonTiklandi(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            MethodInfo mi = typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi != null) mi.Invoke(ikon, null);
        }

        void GorunumuGuncelle()
        {
            Mod m = durum.GecerliMod;
            ikon.Icon = Simgeler.Tepsi(m);
            string t = "PilModu: " + ModAdlari.Goster(m) + (planDisaridanDegisti ? " (plan dışarıdan değişti)" : "");
            ikon.Text = t.Length > 63 ? t.Substring(0, 63) : t;
            baslik.Text = "PilModu — " + ModAdlari.Goster(m) + (planDisaridanDegisti ? " (plan dışarıdan değişti)" : "");
            miVarsayilan.Checked = m == Mod.Varsayilan;
            miNormal.Checked = m == Mod.Normal;
            miMaksimum.Checked = m == Mod.Maksimum;
            miOtomatik.Checked = durum.otomatikGecis;
            bool bas = false;
            try { bas = Baslangic.AcikMi(); } catch { }
            miBaslangic.Checked = bas;
            kisayolSatiri.Text = string.IsNullOrEmpty(kisayolMetni) ? "Kısayol: yok" : "Sıradaki moda geç: " + kisayolMetni;
        }

        static void Ac(string exe, string arg)
        {
            try { Process.Start(exe, arg); } catch (Exception ex) { Gunluk.Hata("açma: " + exe, ex); }
        }

        void Bildir(string baslikMetni, string metin)
        {
            Ayarlar a = yonetici.Ayarlar;
            if (a != null && a.bildirimler == false) return;
            try
            {
                if (baslikMetni.Length > 63) baslikMetni = baslikMetni.Substring(0, 63);
                if (metin.Length > 250) metin = metin.Substring(0, 247) + "…";
                ikon.ShowBalloonTip(3000, baslikMetni, metin, ToolTipIcon.None);
            }
            catch (Exception ex) { Gunluk.Hata("bildirim", ex); }
        }

        // ------------------------------------------------------------------ modlar

        // WMI çağrıları sırasında Windows mesaj işlediği için, uygulama sürerken gelen istekler sıraya alınır (iç içe çalışmaz).
        bool uyguluyor;
        Mod hedefMod;
        Mod? bekleyenMod;
        string bekleyenNeden;
        bool bekleyenBildir;

        void ModUygula(Mod mod, string neden, bool bildir)
        {
            if (uyguluyor)
            {
                bekleyenMod = mod; bekleyenNeden = neden; bekleyenBildir = bildir;
                Gunluk.Yaz("Uygulama sürerken yeni istek sıraya alındı: " + mod);
                return;
            }
            uyguluyor = true;
            hedefMod = mod;
            try
            {
                if (onayFormu != null) { onayFormu.Iptal(); onayFormu = null; }
                UygulamaSonucu s;
                try { s = yonetici.Uygula(mod, neden); }
                catch (Exception ex)
                {
                    Gunluk.Hata("mod uygulama", ex);
                    s = new UygulamaSonucu();
                    s.Uyarilar.Add("Beklenmeyen hata: " + ex.Message);
                }
                planDisaridanDegisti = false;
                GorunumuGuncelle();

                if (bildir)
                {
                    string b = ModAdlari.Goster(mod);
                    if (neden == "Şarja takıldı" || neden == "Şarjdan çekildi") b = neden + " → " + b;
                    string metin = string.Join(" · ", s.Ozet.ToArray());
                    if (s.Uyarilar.Count > 0) metin += (metin.Length > 0 ? "\r\n" : "") + "Uyarı: " + string.Join("; ", s.Uyarilar.ToArray());
                    Bildir(b, metin.Length > 0 ? metin : "Uygulandı");
                }

                ModAyari ma = yonetici.Ayarlar.ModIcin(mod);
                if (ma != null && ma.programlariKapat == true) ProgramlariKapat();

                // Windows güç kaynağı / plan değişiminden sonra parlaklığı gecikmeli olarak eski değere çekebiliyor:
                // 3 ve 10 sn sonra birer kez kontrol et.
                parlaklikKontrol.Stop();
                if (ma != null && ma.parlaklik != null)
                {
                    parlaklikKontrolModu = mod; parlaklikKontrolKalan = 2;
                    parlaklikKontrol.Interval = 3000; parlaklikKontrol.Start();
                }
            }
            finally { uyguluyor = false; }

            if (bekleyenMod != null)
            {
                Mod b2 = bekleyenMod.Value; string n2 = bekleyenNeden; bool bb2 = bekleyenBildir;
                bekleyenMod = null;
                ui.Post(delegate { ModUygula(b2, n2, bb2); }, null);
            }
        }

        void ProgramlariKapat()
        {
            if (Interlocked.CompareExchange(ref programKapatmaSuruyor, 1, 0) != 0) return;
            List<KapatilacakProgram> liste = yonetici.Ayarlar.kapatilacakProgramlar;
            int bekle = yonetici.Ayarlar.programKapatmaBeklemesiSaniye ?? 10;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> uyarilar = new List<string>();
                List<string> kapanan = new List<string>();
                try { kapanan = Programlar.Kapat(liste, bekle, uyarilar); }
                catch (Exception ex) { Gunluk.Hata("program kapatma", ex); }
                finally { Interlocked.Exchange(ref programKapatmaSuruyor, 0); }
                if (kapanan.Count == 0 && uyarilar.Count == 0) { Gunluk.Yaz("Kapatılacak açık program yoktu"); return; }
                ui.Post(delegate
                {
                    string metin = kapanan.Count > 0 ? string.Join(", ", kapanan.ToArray()) : "";
                    if (uyarilar.Count > 0) metin += (metin.Length > 0 ? "\r\n" : "") + string.Join("; ", uyarilar.ToArray());
                    Bildir("Kapatılan programlar", metin);
                }, null);
            });
        }

        public void KisayolBasildi()
        {
            Mod m = uyguluyor ? (bekleyenMod ?? hedefMod) : durum.GecerliMod;
            Mod sonraki = m == Mod.Varsayilan ? Mod.Normal : (m == Mod.Normal ? Mod.Maksimum : Mod.Varsayilan);
            ModUygula(sonraki, "kısayol", true);
        }

        void YenilemeOnayiGoster(EkranModu e, int yeniHz, int eskiHz)
        {
            if (onayFormu != null) onayFormu.Iptal();
            int sure = yonetici.Ayarlar.yenilemeOnaySuresiSaniye ?? 15;
            YenilemeOnayFormu f = new YenilemeOnayFormu(yeniHz, eskiHz, sure);
            f.Sonuc += delegate (bool? sonuc)
            {
                yonetici.YenilemeOnaySonucu(e, yeniHz, eskiHz, sonuc);
                if (sonuc != true) Bildir("Yenileme hızı geri alındı", eskiHz + " Hz'e dönüldü.");
            };
            f.FormClosed += delegate { if (onayFormu == f) onayFormu = null; };
            onayFormu = f;
            f.Show();
            f.Activate();
        }

        void GpuFormunuAc(bool ilkKez)
        {
            try
            {
                if (gpuFormu != null && !gpuFormu.IsDisposed) { gpuFormu.Activate(); return; }
                List<GpuAday> adaylar = GpuTercihleri.Bul(durum);
                Gunluk.Yaz("GPU adayları: " + adaylar.Count);
                if (adaylar.Count == 0)
                {
                    durum.gpuSoruldu = true; durum.Kaydet();
                    if (!ilkKez) MessageBox.Show("Tarayıcı veya video oynatıcı bulunamadı.", "PilModu");
                    return;
                }
                gpuFormu = new GpuFormu(durum, adaylar, ilkKez);
                gpuFormu.FormClosed += delegate { gpuFormu = null; };
                gpuFormu.Show();
                gpuFormu.Activate();
            }
            catch (Exception ex) { Gunluk.Hata("GPU formu", ex); }
        }

        // ------------------------------------------------------------------ komutlar (diğer örnekten)

        public void KomutGeldi(string komut)
        {
            ui.Post(delegate
            {
                Gunluk.Yaz("Komut alındı: " + komut);
                Mod m;
                if (ModAdlari.Coz(komut, out m)) { ModUygula(m, "komut satırı", true); return; }
                switch (komut)
                {
                    case "dongu": KisayolBasildi(); break;
                    case "cikis": Cikis(); break;
                    case "kisayollar":
                        try
                        {
                            List<string> l = Kisayollar.Olustur(durum);
                            durum.Kaydet();
                            Bildir("Masaüstü kısayolları", l.Count + " kısayol oluşturuldu.");
                        }
                        catch (Exception ex) { Gunluk.Hata("kısayollar", ex); Bildir("Masaüstü kısayolları", "Oluşturulamadı: " + ex.Message); }
                        break;
                    case "baslangic": break;
                    default:
                        Bildir("PilModu zaten çalışıyor", "Etkin mod: " + ModAdlari.Goster(durum.GecerliMod));
                        break;
                }
            }, null);
        }

        // ------------------------------------------------------------------ güç olayları

        public void GucKaynagiBildirimi(bool sarjda)
        {
            // Kısa süreli dalgalanmalara karşı 1,5 sn bekle (tek seferlik zamanlayıcı, yoklama değil)
            bekleyenSarj = sarjda;
            gucGecikmesi.Stop();
            gucGecikmesi.Start();
        }

        void GucGecikmesiDoldu(object sender, EventArgs e)
        {
            gucGecikmesi.Stop();
            if (kapaniyor || oturumBitiyor) return;
            bool sarjda = bekleyenSarj;
            if (sarjda == sonBilinenSarj) return;
            sonBilinenSarj = sarjda;
            Gunluk.Yaz("Güç kaynağı değişti: " + (sarjda ? "şarj (AC)" : "pil (DC)") + ", otomatik geçiş " + (durum.otomatikGecis ? "açık" : "kapalı"));
            if (!durum.otomatikGecis) return;
            if (sarjda) ModUygula(Mod.Varsayilan, "Şarja takıldı", true);
            else ModUygula(durum.TasarrufModu, "Şarjdan çekildi", true);
        }

        void ParlaklikKontrolZamani(object sender, EventArgs e)
        {
            parlaklikKontrol.Stop();
            if (kapaniyor || oturumBitiyor || uyguluyor) return;
            try { yonetici.ParlaklikDogrula(parlaklikKontrolModu); } catch (Exception ex) { Gunluk.Hata("parlaklık kontrolü", ex); }
            if (--parlaklikKontrolKalan > 0) { parlaklikKontrol.Interval = 7000; parlaklikKontrol.Start(); }
        }

        public void UyanmaBildirimi()
        {
            Gunluk.Yaz("Uykudan uyanıldı");
            GucKaynagiBildirimi(Pil.SarjdaMi());
        }

        public void AktifPlanBildirimi(Guid plan)
        {
            if (kapaniyor || oturumBitiyor || uyguluyor) return;   // kendi geçişimizin bildirimi
            Guid beklenen;
            try { beklenen = yonetici.BeklenenPlan(durum.GecerliMod); } catch { return; }
            bool harici = plan != beklenen;
            if (harici && !planDisaridanDegisti) Gunluk.Yaz("Aktif plan dışarıdan değişti: " + (GucApi.Ad(plan) ?? plan.ToString()));
            planDisaridanDegisti = harici;
            GorunumuGuncelle();
        }

        // ------------------------------------------------------------------ oturum kapanışı / çıkış

        public void OturumBitiyor()
        {
            if (oturumBitiyor || kapaniyor) return;
            oturumBitiyor = true;
            oturumOncesiMod = durum.GecerliMod;
            Gunluk.Yaz("Windows kapanıyor / oturum kapanıyor: Varsayılan'a dönülüyor");
            if (onayFormu != null) { onayFormu.Iptal(); onayFormu = null; }
            try { yonetici.Uygula(Mod.Varsayilan, "oturum kapanıyor"); } catch (Exception ex) { Gunluk.Hata("oturum kapanışı", ex); }
            durum.calisiyor = false;
            durum.Kaydet();
        }

        public void OturumBitti(bool gercekten)
        {
            if (gercekten)
            {
                Gunluk.Yaz("Oturum sona erdi");
                ikon.Visible = false;
                return;
            }
            if (!oturumBitiyor) return;
            oturumBitiyor = false;
            Gunluk.Yaz("Kapanış iptal edildi; önceki moda dönülüyor: " + oturumOncesiMod);
            durum.calisiyor = true;
            durum.Kaydet();
            // Mesaj işleyicisinin (SendMessage bağlamı) dışında, UI kuyruğundan uygula
            Mod m = oturumOncesiMod;
            if (m != Mod.Varsayilan) ui.Post(delegate { if (!kapaniyor && !oturumBitiyor) ModUygula(m, "kapanış iptal edildi", false); }, null);
        }

        void Cikis()
        {
            if (kapaniyor) return;
            kapaniyor = true;
            Gunluk.Yaz("Çıkış: Varsayılan'a dönülüyor");
            if (onayFormu != null) { onayFormu.Iptal(); onayFormu = null; }
            try { yonetici.Uygula(Mod.Varsayilan, "çıkış"); } catch (Exception ex) { Gunluk.Hata("çıkış", ex); }
            durum.calisiyor = false;
            durum.Kaydet();
            Bitir();
        }

        void Kaldir()
        {
            DialogResult c = MessageBox.Show(
                "PilModu kaldırılsın mı?\r\n\r\n" +
                "• Orijinal güç planı ve yenileme hızı geri yüklenir\r\n" +
                "• PilModu güç planları silinir\r\n" +
                "• Windows ile başlat kaydı, GPU tercihleri ve masaüstü kısayolları geri alınır\r\n\r\n" +
                "Exe, PilModu.json ve yedek klasörü silinmez.",
                "PilModu - Kaldır", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (c != DialogResult.Yes) return;
            kapaniyor = true;
            List<string> yapilan;
            try { yapilan = yonetici.Kaldir(); }
            catch (Exception ex) { Gunluk.Hata("kaldırma", ex); yapilan = new List<string>(); yapilan.Add("Hata: " + ex.Message); }
            MessageBox.Show("PilModu kaldırıldı.\r\n\r\n" + string.Join("\r\n", yapilan.ToArray()) +
                "\r\n\r\nExe ve PilModu.json'u silebilirsin. Yedekler ve günlük: " + Yollar.VeriKlasoru +
                "\r\n60 Hz modunu da kaldırmak istersen araclar\\60Hz-Kaldir.ps1 betiğini çalıştır.",
                "PilModu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Bitir();
        }

        void Bitir()
        {
            try { pencere.KisayoluBirak(KISAYOL_ID); } catch { }
            ikon.Visible = false;
            ikon.Dispose();
            pencere.DestroyHandle();
            Gunluk.Yaz("PilModu kapandı");
            ExitThread();
        }

        // ------------------------------------------------------------------ kısayol

        void KisayoluKaydet()
        {
            string metin = yonetici.Ayarlar.kisayol;
            uint mods, vk;
            if (!KisayolCoz(metin, out mods, out vk))
            {
                Gunluk.Yaz("Kısayol anlaşılamadı: " + metin);
                Bildir("Kısayol geçersiz", "\"" + metin + "\" anlaşılamadı. Örnek: Ctrl+Shift+F10");
                return;
            }
            if ((mods & 0x3) == 0x3) // Ctrl+Alt
                Gunluk.Yaz("Uyarı: Ctrl+Alt kısayolları Türkçe klavyede AltGr ile çakışabilir: " + metin);
            if (pencere.KisayolKaydet(KISAYOL_ID, mods | 0x4000 /* MOD_NOREPEAT */, vk))
            {
                kisayolMetni = metin;
                Gunluk.Yaz("Kısayol kaydedildi: " + metin);
            }
            else
            {
                Gunluk.Yaz("Kısayol kaydedilemedi (başka bir program kullanıyor olabilir): " + metin);
                Bildir("Kısayol kaydedilemedi", metin + " başka bir program tarafından kullanılıyor olabilir.");
            }
        }

        static bool KisayolCoz(string metin, out uint mods, out uint vk)
        {
            mods = 0; vk = 0;
            if (string.IsNullOrEmpty(metin)) return false;
            foreach (string parca in metin.Split('+'))
            {
                string p = parca.Trim();
                string k = p.ToLowerInvariant();
                if (k == "ctrl" || k == "control") mods |= 0x2;
                else if (k == "shift") mods |= 0x4;
                else if (k == "alt") mods |= 0x1;
                else if (k == "win") mods |= 0x8;
                else if (p.Length == 1 && char.IsDigit(p[0])) vk = (uint)Keys.D0 + (uint)(p[0] - '0');
                else
                {
                    Keys tus;
                    if (!Enum.TryParse(p, true, out tus)) return false;
                    vk = (uint)tus;
                }
            }
            return vk != 0 && mods != 0;
        }
    }

    // Gizli üst düzey pencere: WM_HOTKEY, WM_COPYDATA, WM_POWERBROADCAST ve WM_QUERYENDSESSION alır.
    // (Yalnızca mesaj pencereleri WM_QUERYENDSESSION yayınını almadığı için normal, görünmez bir pencere kullanılır.)
    class MesajPenceresi : NativeWindow
    {
        public const string BASLIK = "PilModu.MesajPenceresi.6f1c";

        const int WM_QUERYENDSESSION = 0x11, WM_ENDSESSION = 0x16, WM_COPYDATA = 0x4A, WM_HOTKEY = 0x312, WM_POWERBROADCAST = 0x218;
        const int PBT_APMRESUMEAUTOMATIC = 0x12, PBT_POWERSETTINGCHANGE = 0x8013;
        static readonly Guid GUID_ACDC_POWER_SOURCE = new Guid("5d3e9a59-e9d5-4b00-a6bd-ff34ff516548");
        static readonly Guid GUID_ACTIVE_POWERSCHEME = new Guid("31f9f286-5084-42fe-b720-2b0264993763");

        [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, int flags);
        [DllImport("user32.dll")] static extern bool UnregisterPowerSettingNotification(IntPtr h);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);

        [StructLayout(LayoutKind.Sequential)]
        struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }

        readonly TepsiBaglami sahip;
        readonly List<IntPtr> kayitlar = new List<IntPtr>();

        public MesajPenceresi(TepsiBaglami sahip)
        {
            this.sahip = sahip;
            CreateParams cp = new CreateParams();
            cp.Caption = BASLIK;
            cp.Style = 0;
            cp.ExStyle = 0x80; // WS_EX_TOOLWINDOW
            CreateHandle(cp);
        }

        public void GucBildirimleriniKaydet()
        {
            Guid g1 = GUID_ACDC_POWER_SOURCE, g2 = GUID_ACTIVE_POWERSCHEME;
            IntPtr h1 = RegisterPowerSettingNotification(Handle, ref g1, 0);
            IntPtr h2 = RegisterPowerSettingNotification(Handle, ref g2, 0);
            if (h1 != IntPtr.Zero) kayitlar.Add(h1); else Gunluk.Yaz("Güç kaynağı bildirimi kaydedilemedi");
            if (h2 != IntPtr.Zero) kayitlar.Add(h2);
        }

        public bool KisayolKaydet(int id, uint mods, uint vk) { return RegisterHotKey(Handle, id, mods, vk); }
        public void KisayoluBirak(int id) { UnregisterHotKey(Handle, id); }

        public override void DestroyHandle()
        {
            foreach (IntPtr h in kayitlar) UnregisterPowerSettingNotification(h);
            kayitlar.Clear();
            base.DestroyHandle();
        }

        protected override void WndProc(ref Message m)
        {
            try
            {
                switch (m.Msg)
                {
                    case WM_HOTKEY:
                        sahip.KisayolBasildi();
                        return;
                    case WM_COPYDATA:
                        {
                            COPYDATASTRUCT cds = (COPYDATASTRUCT)Marshal.PtrToStructure(m.LParam, typeof(COPYDATASTRUCT));
                            string s = cds.cbData > 0 && cds.lpData != IntPtr.Zero ? Marshal.PtrToStringUni(cds.lpData, cds.cbData / 2).TrimEnd('\0') : "";
                            sahip.KomutGeldi(s);
                            m.Result = (IntPtr)1;
                            return;
                        }
                    case WM_POWERBROADCAST:
                        {
                            int w = m.WParam.ToInt32();
                            if (w == PBT_POWERSETTINGCHANGE && m.LParam != IntPtr.Zero)
                            {
                                Guid g = (Guid)Marshal.PtrToStructure(m.LParam, typeof(Guid));
                                int uzunluk = Marshal.ReadInt32(m.LParam, 16);
                                IntPtr veri = new IntPtr(m.LParam.ToInt64() + 20);
                                if (g == GUID_ACDC_POWER_SOURCE && uzunluk >= 4)
                                    sahip.GucKaynagiBildirimi(Marshal.ReadInt32(veri) == 0);
                                else if (g == GUID_ACTIVE_POWERSCHEME && uzunluk >= 16)
                                    sahip.AktifPlanBildirimi((Guid)Marshal.PtrToStructure(veri, typeof(Guid)));
                            }
                            else if (w == PBT_APMRESUMEAUTOMATIC)
                                sahip.UyanmaBildirimi();
                            m.Result = (IntPtr)1;
                            return;
                        }
                    case WM_QUERYENDSESSION:
                        sahip.OturumBitiyor();
                        m.Result = (IntPtr)1;
                        return;
                    case WM_ENDSESSION:
                        sahip.OturumBitti(m.WParam != IntPtr.Zero);
                        m.Result = IntPtr.Zero;
                        return;
                }
            }
            catch (Exception ex) { Gunluk.Hata("pencere mesajı 0x" + m.Msg.ToString("X"), ex); }
            base.WndProc(ref m);
        }
    }
}
