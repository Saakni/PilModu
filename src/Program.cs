// PilModu - giriş noktası: tek örnek, komut satırı, çalışan örneğe komut iletme
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("PilModu")]
[assembly: AssemblyDescription("PilModu - pil tasarrufu modları")]
[assembly: AssemblyProduct("PilModu")]
[assembly: AssemblyCompany("PilModu")]
[assembly: AssemblyCopyright("PilModu")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: ComVisible(false)]

namespace PilModu
{
    static class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, ref COPYDATASTRUCT l, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

        [StructLayout(LayoutKind.Sequential)]
        struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }

        static readonly string[] GecerliKomutlar = { "varsayilan", "varsayılan", "normal", "maksimum", "dongu", "kisayollar", "cikis", "baslangic" };

        [STAThread]
        static int Main(string[] args)
        {
            // Derleme sırasında exe simgesini üretmek için: PilModu.exe --ikon-olustur <dosya.ico>
            if (args.Length >= 2 && args[0] == "--ikon-olustur")
            {
                Simgeler.IcoYaz(args[1], Mod.Normal);
                return 0;
            }

            string komut = null;
            foreach (string a in args)
            {
                string k = a.Trim().TrimStart('-', '/').ToLowerInvariant();
                if (Array.IndexOf(GecerliKomutlar, k) >= 0) komut = k == "varsayılan" ? "varsayilan" : k;
            }

            bool yeni;
            using (Mutex m = new Mutex(true, @"Local\PilModu.TekOrnek", out yeni))
            {
                if (!yeni)
                {
                    if (komut != "baslangic") Ilet(komut ?? "goster");
                    return 0;
                }
                if (komut == "cikis") return 0; // çalışan örnek yok

                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate (object s, ThreadExceptionEventArgs e) { Gunluk.Hata("işlenmeyen (UI)", e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e)
                {
                    Exception ex = e.ExceptionObject as Exception;
                    if (ex != null) Gunluk.Hata("işlenmeyen", ex);
                };
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TepsiBaglami(komut));
                GC.KeepAlive(m);
            }
            return 0;
        }

        static void Ilet(string komut)
        {
            IntPtr h = IntPtr.Zero;
            for (int i = 0; i < 50 && h == IntPtr.Zero; i++)  // ilk örnek henüz açılıyorsa en fazla 5 sn bekle
            {
                h = FindWindow(null, MesajPenceresi.BASLIK);
                if (h == IntPtr.Zero) Thread.Sleep(100);
            }
            if (h == IntPtr.Zero) return;
            AllowSetForegroundWindow(-1);
            IntPtr veri = Marshal.StringToHGlobalUni(komut);
            try
            {
                COPYDATASTRUCT cds = new COPYDATASTRUCT();
                cds.dwData = (IntPtr)1;
                cds.cbData = (komut.Length + 1) * 2;
                cds.lpData = veri;
                IntPtr sonuc;
                SendMessageTimeout(h, 0x4A, IntPtr.Zero, ref cds, 0x2 /* SMTO_ABORTIFHUNG */, 5000, out sonuc);
            }
            finally { Marshal.FreeHGlobal(veri); }
        }
    }
}
