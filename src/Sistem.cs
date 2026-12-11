// PilModu - Windows ile başlat, GPU tercihleri (UserGpuPreferences), masaüstü kısayolları
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace PilModu
{
    // İki yol birlikte kullanılır: HKCU\Run (Ayarlar > Başlangıç uygulamaları'nda görünür) ve kullanıcının kendi
    // "oturum açılınca" zamanlanmış görevi. Windows (Explorer) yeni eklenen Run girdisini sessizce atlayabildiği için
    // görev yedek yoldur. İkisi de çalışırsa tek örnek kilidi ikinci kopyayı sessizce kapatır. İkisi de yönetici izni istemez.
    static class Baslangic
    {
        const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string AD = "PilModu";
        const string GOREV = "PilModu";

        static string Komut { get { return "\"" + Yollar.ExeYolu + "\" --baslangic"; } }
        static string GorevIsaretDosyasi { get { return Path.Combine(Yollar.VeriKlasoru, "baslangic-gorevi.txt"); } }

        static bool RunVar()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RUN))
                return k != null && k.GetValue(AD) != null;
        }

        // İki yol hep birlikte açılıp kapatıldığı için menü durumu Run kaydından okunur (her seferinde schtasks çalıştırmamak için).
        public static bool AcikMi() { return RunVar(); }

        public static void Ayarla(bool acik)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RUN))
            {
                if (acik) k.SetValue(AD, Komut);
                else if (k.GetValue(AD) != null) k.DeleteValue(AD);
            }
            try { if (acik) GorevOlustur(); else GorevSil(); }
            catch (Exception ex) { Gunluk.Hata("başlangıç görevi", ex); }
            Gunluk.Yaz("Windows ile başlat: " + (acik ? "açık" : "kapalı"));
        }

        // Her açılışta: exe taşındıysa kayıtları yeni yola güncelle; Run açıkken görev eksikse oluştur.
        public static void YoluGuncelle()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RUN, true))
                {
                    if (k == null) return;
                    string v = k.GetValue(AD) as string;
                    if (v == null) return;   // kullanıcı kapatmış
                    if (v != Komut) { k.SetValue(AD, Komut); Gunluk.Yaz("Başlangıç kaydı yeni exe yoluna güncellendi"); }
                }
                string isaret = File.Exists(GorevIsaretDosyasi) ? File.ReadAllText(GorevIsaretDosyasi) : null;
                if (isaret != Yollar.ExeYolu || !GorevVar()) GorevOlustur();
            }
            catch (Exception ex) { Gunluk.Hata("başlangıç kaydı", ex); }
        }

        static bool GorevVar()
        {
            string cikti;
            return Schtasks("/Query /TN \"" + GOREV + "\"", out cikti) == 0;
        }

        static void GorevOlustur()
        {
            string kullanici = System.Security.SecurityElement.Escape(System.Security.Principal.WindowsIdentity.GetCurrent().Name);
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Description>PilModu: oturum açılınca tepsi uygulamasını başlatır</Description></RegistrationInfo>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + kullanici + "</UserId><Delay>PT5S</Delay></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + kullanici + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                "    <StartWhenAvailable>false</StartWhenAvailable>\r\n" +
                "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                "    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>\r\n" +
                "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "    <Hidden>false</Hidden>\r\n" +
                "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Priority>5</Priority>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + System.Security.SecurityElement.Escape(Yollar.ExeYolu) +
                "</Command><Arguments>--baslangic</Arguments></Exec></Actions>\r\n" +
                "</Task>\r\n";
            Directory.CreateDirectory(Yollar.VeriKlasoru);
            string dosya = Path.Combine(Yollar.VeriKlasoru, "baslangic-gorevi.xml");
            File.WriteAllText(dosya, xml, System.Text.Encoding.Unicode);
            try
            {
                string cikti;
                int rc = Schtasks("/Create /TN \"" + GOREV + "\" /XML \"" + dosya + "\" /F", out cikti);
                if (rc == 0) { File.WriteAllText(GorevIsaretDosyasi, Yollar.ExeYolu); Gunluk.Yaz("Başlangıç görevi oluşturuldu (oturum açılınca, 5 sn gecikmeli)"); }
                else Gunluk.Yaz("Başlangıç görevi oluşturulamadı (rc=" + rc + "): " + cikti.Trim());
            }
            finally { try { File.Delete(dosya); } catch { } }
        }

        static void GorevSil()
        {
            string cikti;
            if (GorevVar()) Gunluk.Yaz("Başlangıç görevi silindi: rc=" + Schtasks("/Delete /TN \"" + GOREV + "\" /F", out cikti));
            try { if (File.Exists(GorevIsaretDosyasi)) File.Delete(GorevIsaretDosyasi); } catch { }
        }

        static int Schtasks(string arg, out string cikti)
        {
            ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), arg);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd(), e = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } cikti = "zaman aşımı"; return -1; }
                cikti = o + e;
                return p.ExitCode;
            }
        }
    }

    public class GpuAday
    {
        public string Ad, Yol, Tur, MevcutDeger;
        public bool BizimKaydimiz;
        public bool DahiliMi { get { return GpuTercihleri.DegerAl(MevcutDeger, "GpuPreference") == "1"; } }
    }

    static class GpuTercihleri
    {
        const string ANAHTAR = @"Software\Microsoft\DirectX\UserGpuPreferences";

        static readonly string[] TarayiciExe = { "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "vivaldi.exe",
            "zen.exe", "librewolf.exe", "floorp.exe", "waterfox.exe", "browser.exe" };
        static readonly string[] OynaticiExe = { "vlc.exe", "mpc-hc64.exe", "mpc-hc.exe", "mpc-be64.exe", "mpc-be.exe", "PotPlayerMini64.exe",
            "PotPlayerMini.exe", "mpv.exe", "wmplayer.exe", "smplayer.exe", "kodi.exe", "GOM.exe" };

        public static List<GpuAday> Bul(Durum durum)
        {
            Dictionary<string, GpuAday> d = new Dictionary<string, GpuAday>(StringComparer.OrdinalIgnoreCase);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            // 1) Windows'a kayıtlı tarayıcılar
            foreach (RegistryKey kok in new RegistryKey[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                foreach (string yol in new string[] { @"SOFTWARE\Clients\StartMenuInternet", @"SOFTWARE\WOW6432Node\Clients\StartMenuInternet" })
                {
                    try
                    {
                        using (RegistryKey k = kok.OpenSubKey(yol))
                        {
                            if (k == null) continue;
                            foreach (string alt in k.GetSubKeyNames())
                            {
                                using (RegistryKey c = k.OpenSubKey(alt + @"\shell\open\command"))
                                {
                                    if (c == null) continue;
                                    string exe = KomuttanExe(c.GetValue("") as string);
                                    if (exe != null && !exe.EndsWith("iexplore.exe", StringComparison.OrdinalIgnoreCase))
                                        Ekle(d, exe, "Tarayıcı");
                                }
                            }
                        }
                    }
                    catch { }
                }
            }

            // 2) App Paths kayıtları
            foreach (string exe in TarayiciExe) AppPaths(d, exe, "Tarayıcı");
            foreach (string exe in OynaticiExe) AppPaths(d, exe, "Video oynatıcı");

            // 3) Bilinen kurulum klasörleri
            string[] bilinen = {
                Path.Combine(la, @"Google\Chrome\Application\chrome.exe"), "Tarayıcı",
                Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"), "Tarayıcı",
                Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"), "Tarayıcı",
                Path.Combine(pf, @"Mozilla Firefox\firefox.exe"), "Tarayıcı",
                Path.Combine(pf, @"Zen Browser\zen.exe"), "Tarayıcı",
                Path.Combine(la, @"Programs\Opera\opera.exe"), "Tarayıcı",
                Path.Combine(la, @"Programs\Opera GX\opera.exe"), "Tarayıcı",
                Path.Combine(la, @"BraveSoftware\Brave-Browser\Application\brave.exe"), "Tarayıcı",
                Path.Combine(pf, @"BraveSoftware\Brave-Browser\Application\brave.exe"), "Tarayıcı",
                Path.Combine(la, @"Vivaldi\Application\vivaldi.exe"), "Tarayıcı",
                Path.Combine(pf, @"VideoLAN\VLC\vlc.exe"), "Video oynatıcı",
                Path.Combine(pf86, @"VideoLAN\VLC\vlc.exe"), "Video oynatıcı",
                Path.Combine(pf, @"MPC-HC\mpc-hc64.exe"), "Video oynatıcı",
                Path.Combine(pf, @"K-Lite Codec Pack\MPC-HC64\mpc-hc64.exe"), "Video oynatıcı",
                Path.Combine(pf, @"MPC-BE x64\mpc-be64.exe"), "Video oynatıcı",
                Path.Combine(pf, @"DAUM\PotPlayer\PotPlayerMini64.exe"), "Video oynatıcı",
                Path.Combine(pf, @"mpv\mpv.exe"), "Video oynatıcı",
                Path.Combine(pf, @"Windows Media Player\wmplayer.exe"), "Video oynatıcı",
                Path.Combine(pf86, @"Windows Media Player\wmplayer.exe"), "Video oynatıcı",
                Path.Combine(pf, @"Kodi\kodi.exe"), "Video oynatıcı",
            };
            for (int i = 0; i < bilinen.Length; i += 2) Ekle(d, bilinen[i], bilinen[i + 1]);

            List<GpuAday> sonuc = new List<GpuAday>(d.Values);
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(ANAHTAR))
            {
                foreach (GpuAday a in sonuc)
                {
                    a.MevcutDeger = k == null ? null : k.GetValue(a.Yol) as string;
                    a.BizimKaydimiz = durum.gpuDegisiklikleri.Exists(delegate (GpuKaydi g) { return string.Equals(g.yol, a.Yol, StringComparison.OrdinalIgnoreCase); });
                }
            }
            sonuc.Sort(delegate (GpuAday x, GpuAday y)
            {
                int t = string.Compare(x.Tur, y.Tur, StringComparison.Ordinal);
                return t != 0 ? t : string.Compare(x.Ad, y.Ad, StringComparison.CurrentCultureIgnoreCase);
            });
            return sonuc;
        }

        static void AppPaths(Dictionary<string, GpuAday> d, string exe, string tur)
        {
            foreach (RegistryKey kok in new RegistryKey[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                try
                {
                    using (RegistryKey k = kok.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe))
                    {
                        if (k == null) continue;
                        string yol = KomuttanExe(k.GetValue("") as string);
                        if (yol != null) Ekle(d, yol, tur);
                    }
                }
                catch { }
            }
        }

        static string KomuttanExe(string komut)
        {
            if (string.IsNullOrEmpty(komut)) return null;
            komut = Environment.ExpandEnvironmentVariables(komut.Trim());
            string exe;
            if (komut.StartsWith("\""))
            {
                int son = komut.IndexOf('"', 1);
                exe = son > 0 ? komut.Substring(1, son - 1) : komut.Trim('"');
            }
            else
            {
                int i = komut.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                exe = i > 0 ? komut.Substring(0, i + 4) : komut;
            }
            return exe;
        }

        static void Ekle(Dictionary<string, GpuAday> d, string yol, string tur)
        {
            try
            {
                if (string.IsNullOrEmpty(yol) || !File.Exists(yol)) return;
                yol = Path.GetFullPath(yol);
                if (d.ContainsKey(yol)) return;
                string ad = null;
                try
                {
                    FileVersionInfo v = FileVersionInfo.GetVersionInfo(yol);
                    ad = !string.IsNullOrEmpty(v.FileDescription) ? v.FileDescription : v.ProductName;
                }
                catch { }
                if (string.IsNullOrEmpty(ad)) ad = Path.GetFileNameWithoutExtension(yol);
                if (yol.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), StringComparison.OrdinalIgnoreCase)
                    && Path.GetFileName(yol).Equals("wmplayer.exe", StringComparison.OrdinalIgnoreCase))
                    ad += " (32 bit)";
                GpuAday a = new GpuAday();
                a.Ad = ad; a.Yol = yol; a.Tur = tur;
                d[yol] = a;
            }
            catch { }
        }

        public static string DegerAl(string deger, string anahtar)
        {
            if (string.IsNullOrEmpty(deger)) return null;
            foreach (string parca in deger.Split(';'))
            {
                int e = parca.IndexOf('=');
                if (e > 0 && parca.Substring(0, e).Trim().Equals(anahtar, StringComparison.OrdinalIgnoreCase))
                    return parca.Substring(e + 1).Trim();
            }
            return null;
        }

        // Diğer ayarları (ör. SwapEffectUpgradeEnable) koruyarak GpuPreference=1 yazar.
        static string Birlestir(string mevcut)
        {
            List<string> parcalar = new List<string>();
            bool yazildi = false;
            if (!string.IsNullOrEmpty(mevcut))
            {
                foreach (string p in mevcut.Split(';'))
                {
                    if (p.Trim().Length == 0) continue;
                    if (p.Trim().StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase)) { parcalar.Add("GpuPreference=1"); yazildi = true; }
                    else parcalar.Add(p.Trim());
                }
            }
            if (!yazildi) parcalar.Insert(0, "GpuPreference=1");
            return string.Join(";", parcalar.ToArray()) + ";";
        }

        public static void DahiliyeSabitle(Durum durum, GpuAday a)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(ANAHTAR))
            {
                string mevcut = k.GetValue(a.Yol) as string;
                if (!durum.gpuDegisiklikleri.Exists(delegate (GpuKaydi g) { return string.Equals(g.yol, a.Yol, StringComparison.OrdinalIgnoreCase); }))
                {
                    GpuKaydi kayit = new GpuKaydi();
                    kayit.yol = a.Yol; kayit.oncekiDeger = mevcut;
                    durum.gpuDegisiklikleri.Add(kayit);
                }
                string yeni = Birlestir(mevcut);
                k.SetValue(a.Yol, yeni, RegistryValueKind.String);
                Gunluk.Yaz("GPU tercihi: " + a.Yol + " = " + yeni);
            }
        }

        // Bizim yazdığımız değeri, kullanıcı sonradan değiştirmediyse önceki haline döndürür.
        public static void GeriAl(Durum durum, string yol)
        {
            GpuKaydi kayit = durum.gpuDegisiklikleri.Find(delegate (GpuKaydi g) { return string.Equals(g.yol, yol, StringComparison.OrdinalIgnoreCase); });
            if (kayit == null) return;
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(ANAHTAR))
            {
                string mevcut = k.GetValue(yol) as string;
                if (DegerAl(mevcut, "GpuPreference") == "1")
                {
                    if (kayit.oncekiDeger == null) k.DeleteValue(yol, false);
                    else k.SetValue(yol, kayit.oncekiDeger, RegistryValueKind.String);
                    Gunluk.Yaz("GPU tercihi geri alındı: " + yol);
                }
            }
            durum.gpuDegisiklikleri.Remove(kayit);
        }

        public static void HepsiniGeriAl(Durum durum)
        {
            foreach (GpuKaydi g in durum.gpuDegisiklikleri.ToArray())
            {
                try { GeriAl(durum, g.yol); } catch (Exception ex) { Gunluk.Hata("GPU tercihi geri alma", ex); }
            }
        }
    }

    static class Kisayollar
    {
        public static List<string> Olustur(Durum durum)
        {
            string masaustu = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            List<string> olusan = new List<string>();
            Directory.CreateDirectory(Yollar.IkonKlasoru);
            Mod[] modlar = { Mod.Varsayilan, Mod.Normal, Mod.Maksimum };
            string[] argumanlar = { "--varsayilan", "--normal", "--maksimum" };
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object kabuk = Activator.CreateInstance(t);
            for (int i = 0; i < modlar.Length; i++)
            {
                string ikon = Path.Combine(Yollar.IkonKlasoru, modlar[i] + ".ico");
                try { Simgeler.IcoYaz(ikon, modlar[i]); } catch (Exception ex) { Gunluk.Hata("ikon dosyası", ex); }
                string lnk = Path.Combine(masaustu, "PilModu - " + ModAdlari.Goster(modlar[i]) + ".lnk");
                object k = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, kabuk, new object[] { lnk });
                Type kt = k.GetType();
                kt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, k, new object[] { Yollar.ExeYolu });
                kt.InvokeMember("Arguments", BindingFlags.SetProperty, null, k, new object[] { argumanlar[i] });
                kt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, k, new object[] { Yollar.ExeKlasoru });
                kt.InvokeMember("Description", BindingFlags.SetProperty, null, k, new object[] { "PilModu: " + ModAdlari.Goster(modlar[i]) });
                if (File.Exists(ikon)) kt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, k, new object[] { ikon + ",0" });
                kt.InvokeMember("Save", BindingFlags.InvokeMethod, null, k, null);
                olusan.Add(lnk);
                if (!durum.kisayolDosyalari.Contains(lnk)) durum.kisayolDosyalari.Add(lnk);
            }
            Gunluk.Yaz("Masaüstü kısayolları oluşturuldu: " + string.Join(", ", olusan.ToArray()));
            return olusan;
        }

        public static void Sil(Durum durum)
        {
            foreach (string lnk in durum.kisayolDosyalari)
            {
                try { if (File.Exists(lnk)) File.Delete(lnk); } catch (Exception ex) { Gunluk.Hata("kısayol silme", ex); }
            }
            durum.kisayolDosyalari.Clear();
        }
    }
}
