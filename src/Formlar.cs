// PilModu - küçük pencereler: GPU sabitleme seçimi ve yenileme hızı onayı
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PilModu
{
    class GpuFormu : Form
    {
        readonly Durum durum;
        readonly List<GpuAday> adaylar;
        readonly CheckedListBox liste;

        public GpuFormu(Durum durum, List<GpuAday> adaylar, bool ilkKez)
        {
            this.durum = durum;
            this.adaylar = adaylar;
            Text = "PilModu - Dahili GPU tercihi";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            TopMost = true;
            Icon = Simgeler.Tepsi(Mod.Normal);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(680, 330);

            Label aciklama = new Label();
            aciklama.Text = "Bulunan tarayıcılar ve video oynatıcılar aşağıda. İşaretlediklerin Windows grafik ayarlarında " +
                "\"Güç tasarrufu\" (Intel Iris Xe) olarak sabitlenir; böylece RTX 4060 bu programlar yüzünden uyanmaz.\r\n" +
                "Menüdeki \"Kaldır\" bu değişiklikleri geri alır. Bu pencereye daha sonra menüden \"GPU tercihleri…\" ile dönebilirsin.";
            aciklama.SetBounds(12, 10, 656, 64);
            Controls.Add(aciklama);

            liste = new CheckedListBox();
            liste.CheckOnClick = true;
            liste.IntegralHeight = false;
            liste.HorizontalScrollbar = true;
            liste.SetBounds(12, 78, 656, 200);
            foreach (GpuAday a in adaylar)
            {
                string durumMetni = a.DahiliMi ? "şu an: Intel'e sabit" :
                    (GpuTercihleri.DegerAl(a.MevcutDeger, "GpuPreference") == "2" ? "şu an: RTX'e sabit" : "şu an: Windows karar verir");
                liste.Items.Add(a.Ad + "  [" + a.Tur + ", " + durumMetni + "]  " + a.Yol, ilkKez || a.DahiliMi);
            }
            Controls.Add(liste);

            Button tamam = new Button();
            tamam.Text = "Seçilenleri Intel GPU'ya sabitle";
            tamam.SetBounds(388, 290, 200, 30);
            tamam.Click += delegate { Uygula(); };
            Controls.Add(tamam);

            Button vazgec = new Button();
            vazgec.Text = "Şimdi değil";
            vazgec.SetBounds(594, 290, 74, 30);
            vazgec.Click += delegate { Close(); };
            Controls.Add(vazgec);
            AcceptButton = tamam;
            CancelButton = vazgec;

            // Yalnızca kullanıcı yanıtlarsa (düğme veya X) "soruldu" sayılır; uygulama kapanırken kapanırsa sonraki açılışta yeniden sorulur.
            FormClosing += delegate (object s, FormClosingEventArgs e)
            {
                if (e.CloseReason == CloseReason.UserClosing) { durum.gpuSoruldu = true; durum.Kaydet(); }
            };
        }

        void Uygula()
        {
            int sabit = 0, geri = 0;
            for (int i = 0; i < adaylar.Count; i++)
            {
                GpuAday a = adaylar[i];
                try
                {
                    if (liste.GetItemChecked(i))
                    {
                        if (!a.DahiliMi) { GpuTercihleri.DahiliyeSabitle(durum, a); sabit++; }
                    }
                    else if (a.BizimKaydimiz && a.DahiliMi)
                    {
                        GpuTercihleri.GeriAl(durum, a.Yol); geri++;
                    }
                }
                catch (Exception ex) { Gunluk.Hata("GPU tercihi: " + a.Yol, ex); }
            }
            durum.Kaydet();
            Gunluk.Yaz("GPU formu: " + sabit + " program sabitlendi, " + geri + " geri alındı");
            Close();
        }
    }

    class YenilemeOnayFormu : Form
    {
        public event Action<bool?> Sonuc;   // true: onay, false: red, null: süre doldu
        readonly Timer zamanlayici = new Timer();
        readonly Label etiket = new Label();
        readonly int yeniHz, eskiHz;
        int kalan;
        bool bitti;

        public YenilemeOnayFormu(int yeniHz, int eskiHz, int sure)
        {
            this.yeniHz = yeniHz; this.eskiHz = eskiHz; kalan = sure;
            Text = "PilModu - Yenileme hızı";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ShowInTaskbar = true;
            Icon = Simgeler.Tepsi(Mod.Normal);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(420, 130);

            etiket.SetBounds(12, 12, 396, 64);
            Controls.Add(etiket);
            Yaz();

            Button evet = new Button();
            evet.Text = "Görüntü düzgün, koru";
            evet.SetBounds(120, 88, 160, 30);
            evet.Click += delegate { Bitir(true); };
            Controls.Add(evet);

            Button hayir = new Button();
            hayir.Text = "Geri al";
            hayir.SetBounds(288, 88, 120, 30);
            hayir.Click += delegate { Bitir(false); };
            Controls.Add(hayir);
            // Görüntü bozuksa kullanıcı ekranı göremeden tuşa basabilir: Enter, Esc ve varsayılan odak "Geri al"da.
            AcceptButton = hayir;
            CancelButton = hayir;
            ActiveControl = hayir;

            zamanlayici.Interval = 1000;
            zamanlayici.Tick += delegate
            {
                kalan--;
                if (kalan <= 0) Bitir(null); else Yaz();
            };
            zamanlayici.Start();
            FormClosing += delegate { if (!bitti) Bitir(null, false); };
        }

        void Yaz()
        {
            etiket.Text = "Dahili ekran " + yeniHz + " Hz'e geçirildi. Görüntü düzgün mü?\r\n\r\n" +
                kalan + " saniye içinde onaylamazsan " + eskiHz + " Hz'e geri dönülecek.";
        }

        void Bitir(bool? sonuc) { Bitir(sonuc, true); }

        void Bitir(bool? sonuc, bool kapat)
        {
            if (bitti) return;
            bitti = true;
            zamanlayici.Stop();
            Action<bool?> h = Sonuc;
            if (h != null) h(sonuc);
            if (kapat) Close();
        }

        // Mod yeniden değişirse soru geçersiz kalır: olay tetiklenmeden kapat.
        public void Iptal()
        {
            if (bitti) return;
            bitti = true;
            zamanlayici.Stop();
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) zamanlayici.Dispose();
            base.Dispose(disposing);
        }
    }
}
