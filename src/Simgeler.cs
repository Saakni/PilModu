// PilModu - simgeler çalışma anında çizilir (harici dosya yok). Pil gövdesi rengi modu gösterir.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PilModu
{
    static class Simgeler
    {
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        static readonly Dictionary<Mod, Icon> onbellek = new Dictionary<Mod, Icon>();

        public static Color Renk(Mod m)
        {
            switch (m)
            {
                case Mod.Normal: return Color.FromArgb(67, 160, 71);     // yeşil
                case Mod.Maksimum: return Color.FromArgb(251, 140, 0);   // turuncu
                default: return Color.FromArgb(144, 164, 174);           // gri-mavi
            }
        }

        static string Harf(Mod m)
        {
            return m == Mod.Normal ? "N" : (m == Mod.Maksimum ? "M" : "");
        }

        public static Bitmap Ciz(Mod m, int s)
        {
            Bitmap b = new Bitmap(s, s, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                float k = s / 16f;
                RectangleF govde = new RectangleF(0.5f * k, 3f * k, 13f * k, 10f * k);
                RectangleF uc = new RectangleF(13.5f * k, 6f * k, 2f * k, 4f * k);
                using (GraphicsPath yol = Yuvarlak(govde, 2f * k))
                using (SolidBrush dolgu = new SolidBrush(Renk(m)))
                using (Pen kenar = new Pen(Color.FromArgb(230, 25, 25, 25), Math.Max(1f, 1f * k)))
                {
                    g.FillPath(dolgu, yol);
                    g.DrawPath(kenar, yol);
                }
                using (SolidBrush ucf = new SolidBrush(Color.FromArgb(230, 25, 25, 25)))
                    g.FillRectangle(ucf, uc);

                string h = Harf(m);
                if (h.Length > 0)
                {
                    using (Font f = new Font("Segoe UI", 8.5f * k, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString(h, f, Brushes.White, new RectangleF(govde.X, govde.Y + 0.3f * k, govde.Width, govde.Height), sf);
                    }
                }
                else
                {
                    // Varsayılan: şimşek benzeri çizgi
                    using (Pen p = new Pen(Color.White, Math.Max(1.2f, 1.6f * k)))
                    {
                        p.LineJoin = LineJoin.Round;
                        g.DrawLines(p, new PointF[] {
                            new PointF(8f * k, 4.5f * k), new PointF(5.5f * k, 8.3f * k),
                            new PointF(8.5f * k, 8.3f * k), new PointF(6f * k, 11.5f * k) });
                    }
                }
            }
            return b;
        }

        static GraphicsPath Yuvarlak(RectangleF r, float y)
        {
            GraphicsPath p = new GraphicsPath();
            float d = y * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Icon Tepsi(Mod m)
        {
            Icon i;
            if (onbellek.TryGetValue(m, out i)) return i;
            int s = Math.Max(16, SystemInformation.SmallIconSize.Width);
            using (Bitmap b = Ciz(m, s))
            {
                IntPtr h = b.GetHicon();
                using (Icon gecici = Icon.FromHandle(h)) i = (Icon)gecici.Clone();
                DestroyIcon(h);
            }
            onbellek[m] = i;
            return i;
        }

        // PNG gömülü çok boyutlu .ico dosyası yazar (exe simgesi ve masaüstü kısayolları için).
        public static void IcoYaz(string dosya, Mod m)
        {
            int[] boyutlar = { 16, 20, 24, 32, 48, 64, 256 };
            List<byte[]> pngler = new List<byte[]>();
            foreach (int s in boyutlar)
            {
                using (Bitmap b = Ciz(m, s))
                using (MemoryStream ms = new MemoryStream())
                {
                    b.Save(ms, ImageFormat.Png);
                    pngler.Add(ms.ToArray());
                }
            }
            using (FileStream fs = new FileStream(dosya, FileMode.Create))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)boyutlar.Length);
                int ofset = 6 + 16 * boyutlar.Length;
                for (int i = 0; i < boyutlar.Length; i++)
                {
                    int s = boyutlar[i];
                    w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)(s >= 256 ? 0 : s));
                    w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(pngler[i].Length); w.Write(ofset);
                    ofset += pngler[i].Length;
                }
                foreach (byte[] p in pngler) w.Write(p);
            }
        }
    }
}
