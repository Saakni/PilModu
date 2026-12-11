// PilModu - dahili ekran yenileme hızı (Win32), parlaklık (WMI), pil bilgisi
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace PilModu
{
    public class EkranModu
    {
        public string Aygit;
        public int Genislik, Yukseklik, Bit, Hz;
    }

    static class Ekran
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields;
            public int dmPositionX, dmPositionY;
            public int dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string dev, ref DEVMODE dm, IntPtr hwnd, uint flags, IntPtr lParam);
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint np, out uint nm);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint np, IntPtr paths, ref uint nm, IntPtr modes, IntPtr topo);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(IntPtr packet);

        const int ENUM_CURRENT_SETTINGS = -1;
        const int DM_BITSPERPEL = 0x40000, DM_PELSWIDTH = 0x80000, DM_PELSHEIGHT = 0x100000, DM_DISPLAYFREQUENCY = 0x400000;
        const uint CDS_UPDATEREGISTRY = 0x1, CDS_TEST = 0x2;
        const uint QDC_ONLY_ACTIVE_PATHS = 0x2;
        const int PATH_SIZE = 72, MODE_SIZE = 64;

        // Dahili panel: çıkış teknolojisi INTERNAL / gömülü DisplayPort / gömülü UDI / LVDS.
        static bool DahiliMi(uint tech)
        {
            return tech == 0x80000000u || tech == 11 || tech == 13 || tech == 6;
        }

        // Dahili panelin GDI adını (\\.\DISPLAYn) döndürür. Harici monitörler ve sanal ekranlar (Parsec) dahil edilmez.
        public static string DahiliEkranBul()
        {
            uint np, nm;
            if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out np, out nm) != 0 || np == 0) return null;
            IntPtr P = Marshal.AllocHGlobal((int)np * PATH_SIZE);
            IntPtr M = Marshal.AllocHGlobal((int)Math.Max(1, nm) * MODE_SIZE);
            try
            {
                if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, P, ref nm, M, IntPtr.Zero) != 0) return null;
                for (int i = 0; i < np; i++)
                {
                    IntPtr p = new IntPtr(P.ToInt64() + i * PATH_SIZE);
                    uint tech = (uint)Marshal.ReadInt32(p, 36);
                    if (!DahiliMi(tech)) continue;
                    long kaynakAdaptor = Marshal.ReadInt64(p, 0);
                    int kaynakId = Marshal.ReadInt32(p, 8);
                    IntPtr s = Marshal.AllocHGlobal(84);
                    try
                    {
                        for (int b = 0; b < 84; b++) Marshal.WriteByte(s, b, 0);
                        Marshal.WriteInt32(s, 0, 1);       // DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME
                        Marshal.WriteInt32(s, 4, 84);
                        Marshal.WriteInt64(s, 8, kaynakAdaptor);
                        Marshal.WriteInt32(s, 16, kaynakId);
                        if (DisplayConfigGetDeviceInfo(s) == 0)
                            return Marshal.PtrToStringUni(new IntPtr(s.ToInt64() + 20));
                    }
                    finally { Marshal.FreeHGlobal(s); }
                }
                return null;
            }
            finally { Marshal.FreeHGlobal(P); Marshal.FreeHGlobal(M); }
        }

        public static EkranModu Simdiki(string aygit)
        {
            DEVMODE dm = Yeni();
            if (!EnumDisplaySettings(aygit, ENUM_CURRENT_SETTINGS, ref dm)) return null;
            EkranModu e = new EkranModu();
            e.Aygit = aygit; e.Genislik = dm.dmPelsWidth; e.Yukseklik = dm.dmPelsHeight; e.Bit = dm.dmBitsPerPel; e.Hz = dm.dmDisplayFrequency;
            return e;
        }

        // Aynı çözünürlük ve renk derinliğindeki desteklenen yenileme hızları
        public static List<int> Hizlar(EkranModu e)
        {
            SortedSet<int> s = new SortedSet<int>();
            for (int i = 0; ; i++)
            {
                DEVMODE dm = Yeni();
                if (!EnumDisplaySettings(e.Aygit, i, ref dm)) break;
                if (dm.dmPelsWidth == e.Genislik && dm.dmPelsHeight == e.Yukseklik && dm.dmBitsPerPel == e.Bit && dm.dmDisplayFrequency > 1)
                    s.Add(dm.dmDisplayFrequency);
            }
            return new List<int>(s);
        }

        // Çözünürlüğü koruyarak yalnızca yenileme hızını değiştirir. 0 = başarılı (DISP_CHANGE_SUCCESSFUL).
        public static int HizAyarla(EkranModu e, int hz)
        {
            DEVMODE dm = Yeni();
            if (!EnumDisplaySettings(e.Aygit, ENUM_CURRENT_SETTINGS, ref dm)) return -99;
            dm.dmPelsWidth = e.Genislik;
            dm.dmPelsHeight = e.Yukseklik;
            dm.dmBitsPerPel = e.Bit;
            dm.dmDisplayFrequency = hz;
            dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_BITSPERPEL | DM_DISPLAYFREQUENCY;
            int test = ChangeDisplaySettingsEx(e.Aygit, ref dm, IntPtr.Zero, CDS_TEST, IntPtr.Zero);
            if (test != 0) return test;
            int rc = ChangeDisplaySettingsEx(e.Aygit, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
            if (rc == -3) // DISP_CHANGE_NOTUPDATED: kayıt defterine yazılamadı, yalnızca bu oturum için uygula
                rc = ChangeDisplaySettingsEx(e.Aygit, ref dm, IntPtr.Zero, 0, IntPtr.Zero);
            return rc;
        }

        static DEVMODE Yeni()
        {
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            return dm;
        }
    }

    static class Parlaklik
    {
        // WMI bir COM arabirimidir. Başka bir süreçten SendMessage ile gelen mesaj işlenirken (ör. Windows kapanışındaki
        // WM_QUERYENDSESSION) STA iş parçacığından COM çağrısı yapılamaz (RPC_E_CANTCALLOUT_ININPUTSYNCCALL; .NET bunu
        // InvalidCastException olarak gösterir). Bu yüzden WMI çağrıları ayrı bir MTA iş parçacığında yapılır.
        public static int? Oku() { return MtaIle<int?>(WmiOku, null); }
        public static bool Ayarla(int deger) { return MtaIle<bool>(delegate { return WmiAyarla(deger); }, false); }

        static T MtaIle<T>(Func<T> is_, T zamanAsimindaDeger)
        {
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.MTA) return is_();
            T sonuc = zamanAsimindaDeger;
            bool bitti = false;
            Thread t = new Thread(delegate () { T r = is_(); sonuc = r; bitti = true; });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            if (!t.Join(5000) || !bitti) { Gunluk.Yaz("Parlaklık: WMI 5 sn içinde yanıt vermedi, atlandı"); return zamanAsimindaDeger; }
            return sonuc;
        }

        static int? WmiOku()
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\WMI",
                    "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE"))
                {
                    foreach (ManagementObject o in s.Get())
                        using (o) return Convert.ToInt32(o["CurrentBrightness"]);
                }
            }
            catch (Exception ex) { Gunluk.Hata("parlaklık okunamadı", ex); }
            return null;
        }

        static bool WmiAyarla(int deger)
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\WMI",
                    "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        using (o)
                        {
                            ManagementBaseObject p = o.GetMethodParameters("WmiSetBrightness");
                            p["Timeout"] = (uint)0;
                            p["Brightness"] = (byte)Math.Max(0, Math.Min(100, deger));
                            o.InvokeMethod("WmiSetBrightness", p, null);
                            return true;
                        }
                    }
                }
                Gunluk.Yaz("Parlaklık: WmiMonitorBrightnessMethods örneği yok, atlandı");
            }
            catch (Exception ex) { Gunluk.Hata("parlaklık ayarlanamadı", ex); }
            return false;
        }
    }

    static class Pil
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
            public int BatteryLifeTime, BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);

        public static SYSTEM_POWER_STATUS Durum()
        {
            SYSTEM_POWER_STATUS s;
            GetSystemPowerStatus(out s);
            return s;
        }

        // Pil yoksa veya durum bilinmiyorsa şarjda sayılır.
        public static bool SarjdaMi()
        {
            SYSTEM_POWER_STATUS s = Durum();
            if (s.ACLineStatus == 0) return false;
            return true;
        }

        static readonly CultureInfo TR = new CultureInfo("tr-TR");

        // Menü açılınca bir kez okunur (sürekli yoklama yok).
        public static string GucSatiri()
        {
            try
            {
                long desarj = 0, sarj = 0; bool cevrimici = false, bulundu = false;
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\WMI",
                    "SELECT PowerOnline, Discharging, Charging, DischargeRate, ChargeRate FROM BatteryStatus"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        using (o)
                        {
                            bulundu = true;
                            if (Convert.ToBoolean(o["PowerOnline"])) cevrimici = true;
                            if (Convert.ToBoolean(o["Discharging"])) desarj += Convert.ToInt64(o["DischargeRate"]);
                            if (Convert.ToBoolean(o["Charging"])) sarj += Convert.ToInt64(o["ChargeRate"]);
                        }
                    }
                }
                if (!bulundu) return "Güç: pil bilgisi yok";
                if (desarj > 0) return "Anlık tüketim: " + (desarj / 1000.0).ToString("0.0", TR) + " W";
                if (sarj > 0) return "Şarj oluyor: +" + (sarj / 1000.0).ToString("0.0", TR) + " W";
                return cevrimici ? "Şarjda (pil kullanılmıyor)" : "Anlık tüketim: ölçülemedi";
            }
            catch (Exception ex)
            {
                Gunluk.Hata("BatteryStatus okunamadı", ex);
                return "Anlık tüketim: okunamadı";
            }
        }

        public static string KalanSatiri()
        {
            SYSTEM_POWER_STATUS s = Durum();
            string yuzde = s.BatteryLifePercent <= 100 ? " (%" + s.BatteryLifePercent + ")" : "";
            if (s.ACLineStatus == 1) return "Şarjda" + yuzde;
            if (s.BatteryLifeTime < 0) return "Kalan süre: hesaplanıyor" + yuzde;
            int dk = s.BatteryLifeTime / 60;
            return "Tahmini kalan süre: " + (dk / 60) + " sa " + (dk % 60) + " dk" + yuzde;
        }
    }
}
