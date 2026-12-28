using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>
/// Takım ve oyuncu profili ekranlarının ortak atası: üstte avatar, başlık ve düğmeler, altında dört özet kartı,
/// onun altında türeyen formun eklediği grup satırları. Yerleşim pencere genişliğine göre yapılır.
/// </summary>
public abstract class ProfilFormu : XtraForm, IYenilenebilir, IKendiBasligi
{
    protected const int AvatarBoyutu = 84;
    private const int Kenar = 18;
    private const int Aralik = 14;
    private const int KartYuksekligi = 98; // ekran ölçeğiyle büyür
    private const int EnAzGenislik = 1000;

    private readonly List<SimpleButton> _butonlar = new();
    private readonly List<(int Yukseklik, (Control Kontrol, float Oran)[] Gruplar)> _satirlar = new();
    private readonly OzetKarti[] _kartlar;
    private bool _yerlesiyor;

    protected ProfilFormu(params OzetKarti[] kartlar)
    {
        AutoScroll = true;
        _kartlar = kartlar;

        Avatar = new PictureEdit { Size = new Size(AvatarBoyutu, AvatarBoyutu), BorderStyle = BorderStyles.NoBorder };
        Avatar.Properties.SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Zoom;
        Avatar.Properties.ShowMenu = false;
        Avatar.Properties.ReadOnly = true;
        Avatar.BackColor = Color.Transparent;
        Avatar.Properties.Appearance.BackColor = Color.Transparent;

        LblBaslik = new LabelControl { AllowHtmlString = true };
        LblBaslik.Appearance.Font = new Font("Segoe UI Semibold", 22f);
        LblAlt = new LabelControl { AllowHtmlString = true };
        LblAlt.Appearance.Font = new Font("Segoe UI", 10.5f);

        Controls.Add(Avatar);
        Controls.Add(LblBaslik);
        Controls.Add(LblAlt);
        Controls.AddRange(_kartlar);

        Resize += (_, _) => Yerlestir();
        Load += (_, _) =>
        {
            Yerlestir();
            Islem.Guvenli(this, VerileriYenile);
        };

        EventHandler temaDegisti = (_, _) => { foreach (var kart in _kartlar) kart.Invalidate(); };
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        FormClosed += (_, _) => UserLookAndFeel.Default.StyleChanged -= temaDegisti;
    }

    protected PictureEdit Avatar { get; }

    protected LabelControl LblBaslik { get; }

    protected LabelControl LblAlt { get; }

    /// <summary>Alt başlığın altına yerleşen isteğe bağlı kontrol (örn. son maçlar şeridi).</summary>
    protected Control? BaslikAltKontrolu { get; set; }

    public abstract void VerileriYenile();

    /// <summary>Başlığın sağına, sağdan sola sıralanan bir düğme ekler.</summary>
    protected SimpleButton Buton(string yazi, string simge, Action islem)
    {
        var buton = new SimpleButton { Text = yazi, Size = new Size(140, 38) };
        buton.ImageOptions.SvgImage = Simgeler.Getir(simge);
        buton.ImageOptions.SvgImageSize = new Size(18, 18);
        buton.Click += (_, _) => Islem.Guvenli(this, islem);
        _butonlar.Add(buton);
        Controls.Add(buton);
        return buton;
    }

    /// <summary>Yan yana grup satırı ekler; genişlikler oranlara göre paylaşılır. Son satır pencerenin altına kadar uzar.</summary>
    protected void SatirEkle(int yukseklik, params (Control Kontrol, float Oran)[] gruplar)
    {
        _satirlar.Add((yukseklik, gruplar));
        foreach (var (kontrol, _) in gruplar)
            Controls.Add(kontrol);
    }

    /// <summary>Profili gösterilen kayıt silinmişse ekranı kapatır.</summary>
    protected void KayitYoksaKapat(Action yukle)
    {
        try
        {
            yukle();
        }
        catch (DogrulamaHatasi)
        {
            BeginInvoke(Close);
        }
    }

    protected void Yerlestir()
    {
        if (_yerlesiyor)
            return;
        _yerlesiyor = true;
        try
        {
            int x0 = Kenar + AutoScrollPosition.X;
            int y = Kenar + AutoScrollPosition.Y;
            int w = Math.Max(EnAzGenislik, ClientSize.Width) - 2 * Kenar;

            Avatar.Location = new Point(x0, y);
            int metinX = x0 + Avatar.Width + 16;
            LblBaslik.Location = new Point(metinX, y - 2);
            LblAlt.Location = new Point(metinX + 2, LblBaslik.Bottom + 2);
            int baslikAlti = LblAlt.Bottom;
            if (BaslikAltKontrolu is not null)
            {
                BaslikAltKontrolu.Location = new Point(metinX + 2, LblAlt.Bottom + 8);
                baslikAlti = BaslikAltKontrolu.Bottom;
            }

            int bx = x0 + w;
            foreach (var buton in Enumerable.Reverse(_butonlar))
            {
                bx -= buton.Width;
                buton.Location = new Point(bx, y + 14);
                bx -= 10;
            }

            y = Math.Max(Avatar.Bottom, baslikAlti) + 18;
            int kartYuksekligi = LogicalToDeviceUnits(KartYuksekligi);
            Sirala(_kartlar.Select(k => ((Control)k, 1f)).ToArray(), x0, y, w, kartYuksekligi);
            y += kartYuksekligi + Aralik;

            for (int i = 0; i < _satirlar.Count; i++)
            {
                var (yukseklik, gruplar) = _satirlar[i];
                if (i == _satirlar.Count - 1)
                    yukseklik = Math.Max(yukseklik, ClientSize.Height - (y - AutoScrollPosition.Y) - Kenar);
                Sirala(gruplar, x0, y, w, yukseklik);
                y += yukseklik + Aralik;
            }

            AutoScrollMinSize = new Size(EnAzGenislik, y - Aralik + Kenar - AutoScrollPosition.Y);
        }
        finally
        {
            _yerlesiyor = false;
        }
    }

    private static void Sirala((Control Kontrol, float Oran)[] kontroller, int x, int y, int genislik, int yukseklik)
    {
        if (kontroller.Length == 0)
            return;

        float toplam = kontroller.Sum(k => k.Oran);
        int kullanilabilir = genislik - Aralik * (kontroller.Length - 1);
        int kx = x;
        for (int i = 0; i < kontroller.Length; i++)
        {
            int kw = i == kontroller.Length - 1
                ? x + genislik - kx
                : (int)Math.Round(kullanilabilir * kontroller[i].Oran / toplam);
            kontroller[i].Kontrol.Bounds = new Rectangle(kx, y, kw, yukseklik);
            kx += kw + Aralik;
        }
    }
}
