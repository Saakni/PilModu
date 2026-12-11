// PilModu - Maksimum modda listedeki programları kapatma: önce düzgün kapatma, gerekirse sonlandırma
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PilModu
{
    static class Programlar
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        static string ExeYolu(Process p)
        {
            IntPtr h = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, p.Id);
            if (h == IntPtr.Zero) return null;
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int boyut = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref boyut) ? sb.ToString() : null;
            }
            finally { CloseHandle(h); }
        }

        static List<Process> Bul(IEnumerable<string> adlar)
        {
            int oturum = Process.GetCurrentProcess().SessionId;
            List<Process> l = new List<Process>();
            foreach (string ad in adlar)
            {
                if (string.IsNullOrEmpty(ad)) continue;
                string temiz = ad.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? ad.Substring(0, ad.Length - 4) : ad;
                foreach (Process p in Process.GetProcessesByName(temiz))
                {
                    if (p.SessionId == oturum) l.Add(p); else p.Dispose();
                }
            }
            return l;
        }

        delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);

        // Süreçlerin sahipsiz üst düzey pencerelerine WM_CLOSE gönderir (tepsiye küçülmüş uygulamalar dahil).
        static int PencereleriKapat(List<Process> surecler)
        {
            HashSet<int> pidler = new HashSet<int>();
            foreach (Process p in surecler) { try { if (!p.HasExited) pidler.Add(p.Id); } catch { } }
            int sayi = 0;
            EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                int pid;
                GetWindowThreadProcessId(h, out pid);
                if (pidler.Contains(pid) && GetWindow(h, 4 /* GW_OWNER */) == IntPtr.Zero)
                {
                    PostMessage(h, 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero);
                    sayi++;
                }
                return true;
            }, IntPtr.Zero);
            return sayi;
        }

        static bool HepsiKapandi(List<Process> l)
        {
            foreach (Process p in l)
            {
                try { if (!p.HasExited) return false; } catch { }
            }
            return true;
        }

        // Kapatılan programların adlarını döndürür. Arka plan iş parçacığında çalıştırılır.
        public static List<string> Kapat(List<KapatilacakProgram> liste, int beklemeSaniye, List<string> uyarilar)
        {
            List<string> kapatilanlar = new List<string>();
            foreach (KapatilacakProgram prog in liste)
            {
                if (prog == null || prog.surecler == null || prog.surecler.Count == 0) continue;
                string ad = string.IsNullOrEmpty(prog.ad) ? prog.surecler[0] : prog.ad;
                List<Process> surecler = Bul(prog.surecler);
                if (surecler.Count == 0) continue;
                try
                {
                    // 1) Düzgün kapatma
                    bool argumanla = false;
                    if (!string.IsNullOrEmpty(prog.kapatmaArgumani))
                    {
                        string anaAd = prog.surecler[0];
                        foreach (Process p in surecler)
                        {
                            if (!string.Equals(p.ProcessName, anaAd.Replace(".exe", ""), StringComparison.OrdinalIgnoreCase)) continue;
                            string exe = ExeYolu(p);
                            if (exe == null) continue;
                            try
                            {
                                ProcessStartInfo psi = new ProcessStartInfo(exe, prog.kapatmaArgumani);
                                psi.UseShellExecute = false;
                                Process.Start(psi);
                                argumanla = true;
                                Gunluk.Yaz(ad + ": düzgün kapatma komutu gönderildi (" + exe + " " + prog.kapatmaArgumani + ")");
                            }
                            catch (Exception ex) { Gunluk.Hata(ad + " kapatma komutu", ex); }
                            break;
                        }
                    }
                    int pencereSayisi = 0;
                    if (!argumanla)
                    {
                        pencereSayisi = PencereleriKapat(surecler);
                        Gunluk.Yaz(ad + ": " + pencereSayisi + " pencereye kapatma isteği (WM_CLOSE) gönderildi");
                    }

                    // 2) Bekle (kapatılacak pencere yoksa kısa bekle)
                    int bekle = (argumanla || pencereSayisi > 0) ? beklemeSaniye : Math.Min(2, beklemeSaniye);
                    Stopwatch sw = Stopwatch.StartNew();
                    while (sw.Elapsed.TotalSeconds < bekle && !HepsiKapandi(surecler))
                        System.Threading.Thread.Sleep(250);

                    // 3) Hâlâ açıksa sonlandır (yeni doğan yardımcı süreçler dahil)
                    bool zorla = false;
                    if (!HepsiKapandi(surecler))
                    {
                        foreach (Process p in Bul(prog.surecler))
                        {
                            try { if (!p.HasExited) { p.Kill(); zorla = true; } }
                            catch (Exception ex) { uyarilar.Add(ad + " kapatılamadı (" + ex.Message + ")"); Gunluk.Hata(ad + " sonlandırma", ex); }
                        }
                    }
                    kapatilanlar.Add(zorla ? ad + " (zorla)" : ad);
                    Gunluk.Yaz(ad + (zorla ? ": düzgün kapanmadı, sonlandırıldı" : ": düzgün kapandı"));
                }
                finally
                {
                    foreach (Process p in surecler) p.Dispose();
                }
            }
            return kapatilanlar;
        }
    }
}
