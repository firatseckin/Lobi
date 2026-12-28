using DevExpress.Utils.Svg;
using DevExpress.XtraEditors;
using Lobi.Business.Servisler;
using Lobi.UI.Yardimcilar;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Formlar;

/// <summary>
/// Boş veritabanıyla ilk açılışta ana pencereden önce gelen ekran: boş başla ya da iki örnek paketten birini yükle.
/// Seçim yapılmadan kapatılırsa uygulama boş açılır ve ekran sonraki açılışta yeniden gelir.
/// </summary>
public class KarsilamaFormu : XtraForm
{
    private const int Kenar = 24;
    private const int KartArasi = 24;

    private readonly OrnekVeriServisi _servis = new();
    private readonly KarsilamaBasligi _baslik = new();
    private readonly KarsilamaKarti[] _kartlar;
    private bool _yukleniyor;

    public KarsilamaFormu()
    {
        Text = "Lobi";
        IconOptions.Icon = Gorseller.UygulamaSimgesi;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        _kartlar =
        [
            new KarsilamaKarti("bos", TasarimRenkleri.Koyu.MorZemin, "Boş başla",
                "Kendi oyununu, takımlarını ve ilk turnuvanı sen ekle.",
                "Boş başla", ana: true, k => Sec(k, OrnekPaket.Bos)),
            new KarsilamaKarti("espor", Color.FromArgb(0x4A, 0x2F, 0xC0), "E-Spor Ligi örneği",
                "3 oyun, 24 kurgusal takım ve 120 oyuncu. Şampiyonu belli bir kupa, süren bir lig ve kaydı açık bir eleme.",
                "E-spor örneğini yükle", ana: false, k => Sec(k, OrnekPaket.Espor)),
            new KarsilamaKarti("halisaha", Color.FromArgb(0x2E, 0x7D, 0x32), "Halı Saha Ligi örneği",
                "8 mahalle takımı ve 56 oyuncu. Yarısı oynanmış bir lig, şampiyonu belli bir kupa ve gol krallığı hazır.",
                "Halı saha örneğini yükle", ana: false, k => Sec(k, OrnekPaket.HaliSaha))
        ];
        Controls.Add(_baslik);
        Controls.AddRange(_kartlar);

        // Küçük ya da çok büyütülmüş ekranda pencere ekrandan taşmasın; kartlar kalan yere göre daralır.
        var alan = Screen.PrimaryScreen?.WorkingArea.Size ?? new Size(1366, 728);
        var cerceve = Size - ClientSize;
        var istenen = LogicalToDeviceUnits(new Size(1236, 584));
        ClientSize = new Size(Math.Min(istenen.Width, alan.Width - cerceve.Width), Math.Min(istenen.Height, alan.Height - cerceve.Height));
        Yerlestir();
        Shown += (_, _) => Activate(); // açılış ekranı kapanırken odak başka bir uygulamaya geçebilir
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_kartlar is not null)
            Yerlestir();
    }

    private void Yerlestir()
    {
        int kenar = LogicalToDeviceUnits(Kenar), ara = LogicalToDeviceUnits(KartArasi);
        _baslik.Bounds = new Rectangle(kenar, LogicalToDeviceUnits(20), ClientSize.Width - 2 * kenar, LogicalToDeviceUnits(88));
        int ust = _baslik.Bottom + LogicalToDeviceUnits(28);
        int genislik = (ClientSize.Width - 2 * kenar - 2 * ara) / 3;
        for (int i = 0; i < _kartlar.Length; i++)
            _kartlar[i].Bounds = new Rectangle(kenar + i * (genislik + ara), ust, genislik, ClientSize.Height - ust - kenar);
    }

    /// <summary>Paketin yüklenmesi birkaç saniye sürebilir; pencere donmasın diye arka planda yapılır.</summary>
    private async void Sec(KarsilamaKarti kart, OrnekPaket paket)
    {
        if (_yukleniyor)
            return;

        Mesgul(kart, true);
        try
        {
            await Task.Run(() => _servis.Yukle(paket));
            _yukleniyor = false;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception hata)
        {
            Mesgul(kart, false);
            XtraMessageBox.Show(this, "Seçimin uygulanamadı, veritabanı değişmedi.\n\nAyrıntı: " + hata.Message, "Lobi",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void Mesgul(KarsilamaKarti secilen, bool mesgul)
    {
        _yukleniyor = mesgul;
        UseWaitCursor = mesgul;
        foreach (var kart in _kartlar)
            kart.Mesgul(mesgul, kart == secilen);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        e.Cancel |= _yukleniyor && e.CloseReason == CloseReason.UserClosing;
        base.OnFormClosing(e);
    }

    /// <summary>Logo, slogan ve soru.</summary>
    private sealed class KarsilamaBasligi : CizimKontrolu
    {
        public KarsilamaBasligi()
        {
            AccessibleRole = AccessibleRole.StaticText;
            AccessibleName = $"{Slogan} {Soru}";
        }

        private const string Slogan = "Turnuvan tek ekranda.";
        private const string Soru = "Nasıl başlamak istersin? Örnekleri sonradan Ayarlar’dan kaldırabilirsin.";

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var renk = TasarimRenkleri.Secili;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(Gorseller.Logo, new Rectangle(0, 0, Height, Height));

            int x = Height + O(24);
            using var aile = Tema.BaslikYazisi(10f);
            using var baslik = new Font(aile.FontFamily, O(44), GraphicsUnit.Pixel);
            using var yazi = new Font(Font.FontFamily, O(16), GraphicsUnit.Pixel);
            const TextFormatFlags bicim = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding
                | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
            TextRenderer.DrawText(g, Slogan, baslik, new Rectangle(x, 0, Width - x, O(56)), renk.Metin, bicim);
            TextRenderer.DrawText(g, Soru, yazi, new Rectangle(x, O(58), Width - x, O(26)), renk.Metin2, bicim);
        }
    }

    /// <summary>Üstünde çizim, altında ad, açıklama ve düğme olan seçenek.</summary>
    private sealed class KarsilamaKarti : CizimKontrolu
    {
        private const TextFormatFlags MetinBicimi = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        private readonly SvgImage _cizim;
        private readonly Color _cizimZemini;
        private readonly string _ad;
        private readonly string _aciklama;
        private readonly string _dugmeYazisi;
        private readonly bool _ana;
        private readonly SimpleButton _dugme;
        private Image? _resim;

        public KarsilamaKarti(string cizim, Color cizimZemini, string ad, string aciklama, string dugme, bool ana, Action<KarsilamaKarti> secildi)
        {
            using (var akis = Gorseller.Akis($"karsilama.{cizim}.svg"))
                _cizim = SvgImage.FromStream(akis);
            (_cizimZemini, _ad, _aciklama, _dugmeYazisi, _ana) = (cizimZemini, ad, aciklama, dugme, ana);
            _dugme = Dugme(this, dugme, () => secildi(this));
            _dugme.Appearance.Font = GovdeYazisi();
            _dugme.AccessibleDescription = aciklama;
            Boya(_dugme, null, ana);
            Controls.Add(_dugme);
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = ad;
        }

        public void Mesgul(bool mesgul, bool secilen)
        {
            _dugme.Enabled = !mesgul;
            _dugme.Text = mesgul && secilen ? "Hazırlanıyor..." : _dugmeYazisi;
            Boya(_dugme, null, _ana);
        }

        /// <summary>Çizim 380x230 oranındadır; kart kısaysa metne yer kalsın diye alttan ve üstten kırpılır.</summary>
        private int CizimYuksekligi => Math.Max(0, Math.Min(Width * 230 / 380, Height - O(196)));

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int pay = O(20), yukseklik = O(40);
            _dugme.Bounds = new Rectangle(pay, Height - pay - yukseklik, Math.Max(0, Width - 2 * pay), yukseklik);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var renk = TasarimRenkleri.Secili;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var kart = Yuvarlak(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), O(12));
            using (var firca = new SolidBrush(renk.Yuzey))
                g.FillPath(firca, kart);

            int cizim = CizimYuksekligi;
            if (cizim > 0)
            {
                var durum = g.Save();
                g.SetClip(new Rectangle(0, 0, Width, cizim));
                using (var firca = new SolidBrush(_cizimZemini))
                    g.FillPath(firca, kart);
                g.SetClip(kart, System.Drawing.Drawing2D.CombineMode.Intersect);
                var boyut = new Size(Width, Width * 230 / 380);
                if (_resim?.Size != boyut)
                {
                    _resim?.Dispose();
                    _resim = SvgBitmap.Create(_cizim).Render(boyut, null);
                }
                g.DrawImage(_resim, new Rectangle(new Point(0, (cizim - boyut.Height) / 2), boyut));
                g.Restore(durum);
            }

            int pay = O(20), y = cizim + pay;
            using var aile = Tema.BaslikYazisi(10f);
            using var baslik = new Font(aile.FontFamily, O(20), GraphicsUnit.Pixel);
            using var yazi = new Font(Font.FontFamily, O(14), GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, _ad, baslik, new Rectangle(pay, y, Width - 2 * pay, O(28)), renk.Metin,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            y += O(28) + O(6);
            TextRenderer.DrawText(g, _aciklama, yazi, new Rectangle(pay, y, Width - 2 * pay, Math.Max(0, _dugme.Top - y)), renk.Metin2, MetinBicimi);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _resim?.Dispose();
            base.Dispose(disposing);
        }
    }
}
