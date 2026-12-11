// PilModu - temel yardımcılar: dosya yolları, günlük, JSON
using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PilModu
{
    static class Yollar
    {
        public static readonly string ExeYolu = Application.ExecutablePath;
        public static readonly string ExeKlasoru = Path.GetDirectoryName(ExeYolu);
        public static readonly string AyarDosyasi = Path.Combine(ExeKlasoru, "PilModu.json");
        public static readonly string VeriKlasoru = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PilModu");
        public static readonly string DurumDosyasi = Path.Combine(VeriKlasoru, "durum.json");
        public static readonly string GunlukDosyasi = Path.Combine(VeriKlasoru, "PilModu.log");
        public static readonly string YedekKlasoru = Path.Combine(VeriKlasoru, "yedek");
        public static readonly string IkonKlasoru = Path.Combine(VeriKlasoru, "ikonlar");

        static Yollar()
        {
            try
            {
                Directory.CreateDirectory(VeriKlasoru);
                Directory.CreateDirectory(YedekKlasoru);
            }
            catch { }
        }
    }

    static class Gunluk
    {
        static readonly object kilit = new object();

        public static void Yaz(string mesaj)
        {
            try
            {
                lock (kilit)
                {
                    string yol = Yollar.GunlukDosyasi;
                    FileInfo fi = new FileInfo(yol);
                    if (fi.Exists && fi.Length > 1024 * 1024)
                    {
                        string eski = yol + ".old";
                        if (File.Exists(eski)) File.Delete(eski);
                        File.Move(yol, eski);
                    }
                    File.AppendAllText(yol,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + mesaj + Environment.NewLine,
                        new UTF8Encoding(false));
                }
            }
            catch { }
        }

        public static void Hata(string baglam, Exception ex)
        {
            Yaz("HATA [" + baglam + "] " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    static class Json
    {
        public static T Oku<T>(string yol)
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            return s.Deserialize<T>(File.ReadAllText(yol, Encoding.UTF8));
        }

        // Önce geçici dosyaya yazar, sonra yerine koyar: yazma sırasında çökme olursa eski dosya bozulmaz.
        public static void Yaz(string yol, object nesne)
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            string metin = Guzellestir(s.Serialize(nesne));
            string gecici = yol + ".tmp";
            File.WriteAllText(gecici, metin, new UTF8Encoding(false));
            if (File.Exists(yol))
            {
                try { File.Replace(gecici, yol, null); return; }
                catch { }
                File.Copy(gecici, yol, true);
                File.Delete(gecici);
            }
            else
            {
                File.Move(gecici, yol);
            }
        }

        public static string Guzellestir(string json)
        {
            StringBuilder sb = new StringBuilder();
            int girinti = 0;
            bool metinIcinde = false, kacis = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (metinIcinde)
                {
                    sb.Append(c);
                    if (kacis) kacis = false;
                    else if (c == '\\') kacis = true;
                    else if (c == '"') metinIcinde = false;
                    continue;
                }
                switch (c)
                {
                    case '"':
                        metinIcinde = true; sb.Append(c); break;
                    case '{':
                    case '[':
                        if (i + 1 < json.Length && (json[i + 1] == '}' || json[i + 1] == ']'))
                        {
                            sb.Append(c).Append(json[i + 1]); i++; break;
                        }
                        // Kısa sayı/metin dizilerini tek satırda tut
                        if (c == '[')
                        {
                            int kapanis = json.IndexOf(']', i);
                            if (kapanis > 0 && kapanis - i < 70 && json.IndexOf('{', i, kapanis - i) < 0
                                && json.IndexOf('"', i, kapanis - i) < 0)
                            {
                                sb.Append(json.Substring(i, kapanis - i + 1).Replace(",", ", "));
                                i = kapanis; break;
                            }
                        }
                        sb.Append(c).Append("\r\n"); girinti++; sb.Append(' ', girinti * 2); break;
                    case '}':
                    case ']':
                        sb.Append("\r\n"); girinti--; sb.Append(' ', girinti * 2); sb.Append(c); break;
                    case ',':
                        sb.Append(c).Append("\r\n"); sb.Append(' ', girinti * 2); break;
                    case ':':
                        sb.Append(": "); break;
                    default:
                        sb.Append(c); break;
                }
            }
            return sb.ToString() + "\r\n";
        }
    }
}
