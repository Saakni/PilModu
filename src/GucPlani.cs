// PilModu - Windows güç planı API'si (powrprof.dll). powercfg.exe çalıştırmadan, takma ad yerine GUID ile çalışır.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PilModu
{
    public class GucAyari
    {
        public string Ad;
        public Guid Alt;
        public Guid Ayar;
        public bool Istege;   // "1"/"2" sürümleri: sistemde yoksa sessizce atlanır

        public GucAyari(string ad, string alt, string ayar, bool istege)
        {
            Ad = ad; Alt = new Guid(alt); Ayar = new Guid(ayar); Istege = istege;
        }

        public string Anahtar { get { return Alt.ToString() + "/" + Ayar.ToString(); } }
    }

    static class GucAyarlari
    {
        public const string SUB_PROCESSOR = "54533251-82be-4824-96c1-47b60b740d00";
        public const string SUB_ENERGYSAVER = "de830923-a562-41af-a086-e3a2c6bad2da";
        public const string SUB_PCIEXPRESS = "501a4d13-42af-4429-9fd1-a8218c268e20";
        public const string SUB_NONE = "fea3413e-7e05-4911-9a71-700331f1c294";
        public const string SUB_VIDEO = "7516b95f-f776-4464-8c53-06167f40cc99";

        public static readonly GucAyari PERFBOOSTMODE = new GucAyari("PERFBOOSTMODE", SUB_PROCESSOR, "be337238-0d82-4146-a960-4f3749d470c7", false);
        public static readonly GucAyari PROCTHROTTLEMAX = new GucAyari("PROCTHROTTLEMAX", SUB_PROCESSOR, "bc5038f7-23e0-4960-96da-33abaf5935ec", false);
        public static readonly GucAyari PROCTHROTTLEMAX1 = new GucAyari("PROCTHROTTLEMAX1", SUB_PROCESSOR, "bc5038f7-23e0-4960-96da-33abaf5935ed", true);
        public static readonly GucAyari PROCTHROTTLEMAX2 = new GucAyari("PROCTHROTTLEMAX2", SUB_PROCESSOR, "bc5038f7-23e0-4960-96da-33abaf5935ee", true);
        public static readonly GucAyari PERFEPP = new GucAyari("PERFEPP", SUB_PROCESSOR, "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", false);
        public static readonly GucAyari PERFEPP1 = new GucAyari("PERFEPP1", SUB_PROCESSOR, "36687f9e-e3a5-4dbf-b1dc-15eb381c6864", true);
        public static readonly GucAyari PERFEPP2 = new GucAyari("PERFEPP2", SUB_PROCESSOR, "36687f9e-e3a5-4dbf-b1dc-15eb381c6865", true);
        public static readonly GucAyari SCHEDPOLICY = new GucAyari("SCHEDPOLICY", SUB_PROCESSOR, "93b8b6dc-0698-4d1c-9ee4-0644e900c85d", false);
        public static readonly GucAyari SHORTSCHEDPOLICY = new GucAyari("SHORTSCHEDPOLICY", SUB_PROCESSOR, "bae08b81-2d5e-4688-ad6a-13243356654b", false);
        public static readonly GucAyari ESBATTTHRESHOLD = new GucAyari("ESBATTTHRESHOLD", SUB_ENERGYSAVER, "e69653ca-cf7f-4f05-aa73-cb833fa90ad4", false);
        public static readonly GucAyari ESBRIGHTNESS = new GucAyari("ESBRIGHTNESS", SUB_ENERGYSAVER, "13d09884-f74e-474a-a852-b6bde8ad03a8", false);
        public static readonly GucAyari ASPM = new GucAyari("ASPM", SUB_PCIEXPRESS, "ee12f906-d277-404b-b6da-e5fa1a576df5", false);
        public static readonly GucAyari PERSONALITY = new GucAyari("PERSONALITY", SUB_NONE, "245d8541-3943-4422-b025-13a784f679b7", false);
        // Windows parlaklığı plan içinde saklar ve güç kaynağı / plan değişiminde bu değeri (gecikmeli) uygular.
        public static readonly GucAyari VIDEONORMALLEVEL = new GucAyari("VIDEONORMALLEVEL", SUB_VIDEO, "aded5e82-b909-4619-9949-f5d71dac0bcb", true);

        public static readonly GucAyari[] Tumu = new GucAyari[] {
            PERFBOOSTMODE, PROCTHROTTLEMAX, PROCTHROTTLEMAX1, PROCTHROTTLEMAX2,
            PERFEPP, PERFEPP1, PERFEPP2, SCHEDPOLICY, SHORTSCHEDPOLICY,
            ESBATTTHRESHOLD, ESBRIGHTNESS, ASPM, PERSONALITY, VIDEONORMALLEVEL };

        // Mod ayarındaki her alanın hangi güç ayarlarına yazılacağı. Değer null => orijinal plandaki DC değeri.
        public static List<KeyValuePair<GucAyari, int?>> Eslestir(ModAyari m)
        {
            List<KeyValuePair<GucAyari, int?>> l = new List<KeyValuePair<GucAyari, int?>>();
            l.Add(Cift(PERFBOOSTMODE, m.turbo));
            l.Add(Cift(PROCTHROTTLEMAX, m.enYuksekIslemciDurumu));
            l.Add(Cift(PROCTHROTTLEMAX1, m.enYuksekIslemciDurumu));
            l.Add(Cift(PROCTHROTTLEMAX2, m.enYuksekIslemciDurumu));
            l.Add(Cift(PERFEPP, m.enerjiPerformansTercihi));
            l.Add(Cift(PERFEPP1, m.enerjiPerformansTercihi));
            l.Add(Cift(PERFEPP2, m.enerjiPerformansTercihi));
            l.Add(Cift(SCHEDPOLICY, m.zamanlamaPolitikasi));
            l.Add(Cift(SHORTSCHEDPOLICY, m.kisaZamanlamaPolitikasi));
            l.Add(Cift(ESBATTTHRESHOLD, m.enerjiTasarrufuEsigi));
            l.Add(Cift(ESBRIGHTNESS, m.enerjiTasarrufuParlaklikAgirligi));
            l.Add(Cift(ASPM, m.pcieGucYonetimi));
            // Plan türü pilde "Güç tasarrufu" (0) olunca Windows güç modu katmanı bu planda devreye girmez.
            l.Add(Cift(PERSONALITY, (m.gucModuKatmaniniAtla ?? false) ? (int?)0 : null));
            // Pil parlaklığı planın içine de yazılır; böylece Windows şarjdan çekilince %100'ü değil modun değerini uygular.
            l.Add(Cift(VIDEONORMALLEVEL, m.parlaklik));
            return l;
        }

        static KeyValuePair<GucAyari, int?> Cift(GucAyari a, int? d) { return new KeyValuePair<GucAyari, int?>(a, d); }
    }

    static class GucApi
    {
        public static readonly Guid BALANCED = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");

        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr guid);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] static extern uint PowerDuplicateScheme(IntPtr root, ref Guid src, ref IntPtr dest);
        [DllImport("powrprof.dll")] static extern uint PowerDeleteScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] static extern uint PowerWriteFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buf, uint size);
        [DllImport("powrprof.dll")] static extern uint PowerWriteDescription(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buf, uint size);
        [DllImport("powrprof.dll")] static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buf, ref uint size);
        [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
        [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr root, IntPtr scheme, IntPtr sub, uint accessFlags, uint index, byte[] buffer, ref uint size);
        [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid g);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
        [DllImport("powrprof.dll", EntryPoint = "PowerEnumerate")] static extern uint PowerEnumerateAlt(IntPtr root, IntPtr scheme, ref Guid sub, uint accessFlags, uint index, byte[] buffer, ref uint size);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        const uint ACCESS_SCHEME = 16, ACCESS_SUBGROUP = 17, ACCESS_INDIVIDUAL_SETTING = 18;

        static List<KeyValuePair<Guid, Guid>> tumAyarlar;

        // Sistemde tanımlı tüm güç ayarları (alt grup, ayar). Gizli ayarlar dahil.
        public static List<KeyValuePair<Guid, Guid>> TumAyarlar()
        {
            if (tumAyarlar != null) return tumAyarlar;
            List<KeyValuePair<Guid, Guid>> l = new List<KeyValuePair<Guid, Guid>>();
            List<Guid> altlar = new List<Guid>();
            for (uint i = 0; i < 256; i++)
            {
                byte[] b = new byte[16]; uint boyut = 16;
                if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ACCESS_SUBGROUP, i, b, ref boyut) != 0) break;
                altlar.Add(new Guid(b));
            }
            Guid yok = new Guid(GucAyarlari.SUB_NONE);
            if (!altlar.Contains(yok)) altlar.Add(yok);
            foreach (Guid alt in altlar)
            {
                Guid a = alt;
                for (uint i = 0; i < 1024; i++)
                {
                    byte[] b = new byte[16]; uint boyut = 16;
                    if (PowerEnumerateAlt(IntPtr.Zero, IntPtr.Zero, ref a, ACCESS_INDIVIDUAL_SETTING, i, b, ref boyut) != 0) break;
                    l.Add(new KeyValuePair<Guid, Guid>(alt, new Guid(b)));
                }
            }
            tumAyarlar = l;
            return l;
        }

        public static uint AcYaz(Guid plan, GucAyari a, uint deger)
        {
            Guid s = a.Alt, k = a.Ayar;
            return PowerWriteACValueIndex(IntPtr.Zero, ref plan, ref s, ref k, deger);
        }

        // Hedef plandaki her ayarı kaynak planla aynı yapar (AC ve DC).
        // tumuyleHaric: hiç dokunulmayan ayarlar; dcHaric: yalnızca DC değerine dokunulmayan ayarlar. Değişen ayar sayısını döndürür.
        public static int Esitle(Guid hedef, Guid kaynak, HashSet<string> tumuyleHaric, HashSet<string> dcHaric)
        {
            int degisen = 0;
            foreach (KeyValuePair<Guid, Guid> kv in TumAyarlar())
            {
                string anahtar = kv.Key.ToString() + "/" + kv.Value.ToString();
                if (tumuyleHaric.Contains(anahtar)) continue;
                Guid s = kv.Key, k = kv.Value;
                uint kAc, hAc, kDc, hDc;
                if (PowerReadACValueIndex(IntPtr.Zero, ref kaynak, ref s, ref k, out kAc) == 0
                    && PowerReadACValueIndex(IntPtr.Zero, ref hedef, ref s, ref k, out hAc) == 0 && kAc != hAc)
                {
                    if (PowerWriteACValueIndex(IntPtr.Zero, ref hedef, ref s, ref k, kAc) == 0) degisen++;
                }
                if (dcHaric.Contains(anahtar)) continue;
                if (PowerReadDCValueIndex(IntPtr.Zero, ref kaynak, ref s, ref k, out kDc) == 0
                    && PowerReadDCValueIndex(IntPtr.Zero, ref hedef, ref s, ref k, out hDc) == 0 && kDc != hDc)
                {
                    if (PowerWriteDCValueIndex(IntPtr.Zero, ref hedef, ref s, ref k, kDc) == 0) degisen++;
                }
            }
            return degisen;
        }

        public static Guid AktifPlan()
        {
            IntPtr p;
            uint rc = PowerGetActiveScheme(IntPtr.Zero, out p);
            if (rc != 0) throw new InvalidOperationException("PowerGetActiveScheme hata " + rc);
            Guid g = (Guid)Marshal.PtrToStructure(p, typeof(Guid));
            LocalFree(p);
            return g;
        }

        public static uint AktifYap(Guid plan)
        {
            return PowerSetActiveScheme(IntPtr.Zero, ref plan);
        }

        public static Guid Kopyala(Guid kaynak, string ad, string aciklama)
        {
            IntPtr hedef = IntPtr.Zero;
            uint rc = PowerDuplicateScheme(IntPtr.Zero, ref kaynak, ref hedef);
            if (rc != 0 || hedef == IntPtr.Zero) throw new InvalidOperationException("PowerDuplicateScheme hata " + rc);
            Guid g = (Guid)Marshal.PtrToStructure(hedef, typeof(Guid));
            LocalFree(hedef);
            byte[] b = Encoding.Unicode.GetBytes(ad + "\0");
            rc = PowerWriteFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, (uint)b.Length);
            if (rc != 0) Gunluk.Yaz("Plan adı yazılamadı (" + rc + ")");
            b = Encoding.Unicode.GetBytes(aciklama + "\0");
            PowerWriteDescription(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, (uint)b.Length);
            return g;
        }

        public static string Ad(Guid plan)
        {
            uint boyut = 0;
            if (PowerReadFriendlyName(IntPtr.Zero, ref plan, IntPtr.Zero, IntPtr.Zero, null, ref boyut) != 0 || boyut == 0)
                return null;
            byte[] b = new byte[boyut];
            if (PowerReadFriendlyName(IntPtr.Zero, ref plan, IntPtr.Zero, IntPtr.Zero, b, ref boyut) != 0) return null;
            return Encoding.Unicode.GetString(b, 0, (int)boyut).TrimEnd('\0');
        }

        public static bool Var(Guid plan) { return Ad(plan) != null; }

        public static uint Sil(Guid plan) { return PowerDeleteScheme(IntPtr.Zero, ref plan); }

        public static List<Guid> Planlar()
        {
            List<Guid> l = new List<Guid>();
            for (uint i = 0; i < 256; i++)
            {
                byte[] buf = new byte[16];
                uint boyut = 16;
                uint rc = PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ACCESS_SCHEME, i, buf, ref boyut);
                if (rc != 0) break;
                l.Add(new Guid(buf));
            }
            return l;
        }

        public static Guid? AdlaBul(string ad)
        {
            foreach (Guid g in Planlar())
                if (string.Equals(Ad(g), ad, StringComparison.OrdinalIgnoreCase)) return g;
            return null;
        }

        public static uint? DcOku(Guid plan, GucAyari a)
        {
            uint v; Guid s = a.Alt, k = a.Ayar;
            return PowerReadDCValueIndex(IntPtr.Zero, ref plan, ref s, ref k, out v) == 0 ? (uint?)v : null;
        }

        public static uint? AcOku(Guid plan, GucAyari a)
        {
            uint v; Guid s = a.Alt, k = a.Ayar;
            return PowerReadACValueIndex(IntPtr.Zero, ref plan, ref s, ref k, out v) == 0 ? (uint?)v : null;
        }

        public static uint DcYaz(Guid plan, GucAyari a, uint deger)
        {
            Guid s = a.Alt, k = a.Ayar;
            return PowerWriteDCValueIndex(IntPtr.Zero, ref plan, ref s, ref k, deger);
        }

        public static Guid? EtkinKatman()
        {
            try { Guid g; return PowerGetEffectiveOverlayScheme(out g) == 0 ? (Guid?)g : null; }
            catch { return null; }
        }

        public static string KatmanAdi(Guid? g)
        {
            if (g == null) return "?";
            string s = g.Value.ToString();
            if (s.StartsWith("961cc777")) return "En iyi güç verimliliği";
            if (s.StartsWith("ded574b5")) return "En iyi performans";
            if (g.Value == Guid.Empty) return "Yok (Dengeli)";
            return s;
        }

        // powercfg /export standart kullanıcıyla 0x522 (yetki yok) verir; o durumda bir kez yönetici izni istenir.
        public static bool Disari(Guid plan, string dosya, bool yonetici)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("powercfg.exe",
                    "/export \"" + dosya + "\" " + plan.ToString());
                if (yonetici)
                {
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    psi.WindowStyle = ProcessWindowStyle.Hidden;
                }
                else
                {
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                }
                using (Process p = Process.Start(psi))
                {
                    if (!yonetici) { p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); }
                    p.WaitForExit(60000);
                }
                FileInfo fi = new FileInfo(dosya);
                bool tamam = fi.Exists && fi.Length > 0;
                if (!tamam && fi.Exists) fi.Delete();
                return tamam;
            }
            catch (Exception ex)
            {
                Gunluk.Hata("powercfg /export" + (yonetici ? " (yönetici)" : ""), ex);
                return false;
            }
        }

        // Yönetici gerektirmeyen ikinci yedek: powercfg /qh metin dökümü
        public static void MetinYedegi(Guid plan, string dosya)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("powercfg.exe", "/qh " + plan.ToString());
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                using (Process p = Process.Start(psi))
                {
                    string cikti = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(30000);
                    File.WriteAllText(dosya, cikti, new UTF8Encoding(false));
                }
            }
            catch (Exception ex) { Gunluk.Hata("powercfg /qh yedeği", ex); }
        }
    }
}
