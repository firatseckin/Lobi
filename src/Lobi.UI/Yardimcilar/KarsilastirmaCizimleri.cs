using System.Drawing.Drawing2D;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>Kendi çizen küçük kontrollerin ortak ayarları: saydam zemin, çift tamponlu çizim, ekran ölçeği.</summary>
internal abstract class CizimKontrolu : Control
{
    protected CizimKontrolu()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    /// <summary>Yazı ölçerken verilecek sınır; Size.Empty verilirse "..." ile kısaltılan yazı sıfıra sığdırılmaya çalışılır.</summary>
    protected static readonly Size Sinirsiz = new(int.MaxValue, int.MaxValue);

    /// <summary>
    /// Sahne modunda ölçek ekran ayarından değil projeksiyonun boyundan gelir; null ise ekranın kendi ölçeği kullanılır.
    /// </summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float? SahneOlcegi
    {
        get;
        set
        {
            field = value;
            Invalidate();
        }
    }

    protected float Olcek => SahneOlcegi ?? DeviceDpi / 96f;

    protected int O(float piksel) => (int)Math.Round(piksel * Olcek);

    /// <summary>Temanın yazı rengi: koyu temada açık, açık temada koyu.</summary>
    protected static Color YaziRengi => TasarimRenkleri.Secili.Metin;

    /// <summary>Köşeleri yuvarlatılmış dikdörtgen.</summary>
    public static GraphicsPath Yuvarlak(RectangleF alan, float yaricap)
    {
        var yol = new GraphicsPath();
        float d = Math.Min(yaricap * 2, Math.Min(alan.Width, alan.Height));
        if (d <= 0)
        {
            yol.AddRectangle(alan);
            return yol;
        }

        yol.AddArc(alan.X, alan.Y, d, d, 180, 90);
        yol.AddArc(alan.Right - d, alan.Y, d, d, 270, 90);
        yol.AddArc(alan.Right - d, alan.Bottom - d, d, d, 0, 90);
        yol.AddArc(alan.X, alan.Bottom - d, d, d, 90, 90);
        yol.CloseFigure();
        return yol;
    }

    public static Color Renk(string hex, Color yedek)
    {
        try
        {
            return ColorTranslator.FromHtml(hex);
        }
        catch (Exception)
        {
            return yedek;
        }
    }
}

/// <summary>İki takımın payını (kazanma olasılığı ya da taraftar oyu) takım renklerinde iki parçalı bir çubukla gösterir.</summary>
internal sealed class OlasilikCubugu : CizimKontrolu
{
    private double _oran1 = 0.5;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color Renk1 { get; set; } = MarkaRenkleri.Mor;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color Renk2 { get; set; } = MarkaRenkleri.Mavi;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Etiket1 { get; set; } = string.Empty;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Etiket2 { get; set; } = string.Empty;

    /// <summary>Birinci takımın kazanma olasılığı (0-1).</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public double Oran1
    {
        get => _oran1;
        set
        {
            _oran1 = Math.Clamp(value, 0, 1);
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var alan = new RectangleF(0, 0, Width - 0.5f, Height - 0.5f);
        float bolme = (float)(alan.Width * _oran1);

        using var yol = Yuvarlak(alan, O(8));
        var eski = g.Save();
        g.SetClip(yol);
        using (var f1 = new SolidBrush(Renk1))
            g.FillRectangle(f1, 0, 0, bolme, Height);
        using (var f2 = new SolidBrush(Renk2))
            g.FillRectangle(f2, bolme, 0, Width - bolme, Height);
        // Renkleri yakın iki takımda da sınır görünsün.
        if (_oran1 is > 0 and < 1)
        {
            using var ara = new SolidBrush(TasarimRenkleri.Secili.Zemin);
            g.FillRectangle(ara, bolme - O(1), 0, O(2), Height);
        }

        g.Restore(eski);

        int yuzde1 = (int)Math.Round(_oran1 * 100);
        EtiketCiz(g, $"{Etiket1}  %{yuzde1}", new RectangleF(0, 0, bolme, Height), Renk1, StringAlignment.Near);
        EtiketCiz(g, $"%{100 - yuzde1}  {Etiket2}", new RectangleF(bolme, 0, Width - bolme, Height), Renk2, StringAlignment.Far);
    }

    /// <summary>Kendi yarısına sığmayan etiket yazılmaz: öteki yarının üstüne taşarsa rengi okunmaz.</summary>
    private void EtiketCiz(Graphics g, string metin, RectangleF yari, Color zemin, StringAlignment yatay)
    {
        float boy = Math.Min(O(22), Height * 0.62f);
        yari.Inflate(-O(12), 0);
        if (SkorYazisi.Genislik(metin, boy) <= yari.Width)
            SkorYazisi.Ciz(g, metin, yari, boy, TakimRengi.UstundekiYazi(zemin), yatay);
    }
}

/// <summary>"Kim bildi?" şeridinde bir kaynak: seçtiği takım ve tutturup tutturmadığı.</summary>
/// <param name="Takim">Seçtiği takım; seçim yoksa ya da berabere dediyse null.</param>
/// <param name="Secim">Takım yoksa yerine yazılan metin ("Oylar eşitti").</param>
/// <param name="Bildi">Seçim yoksa null.</param>
internal sealed record BilenSatiri(string Kaynak, Takim? Takim, string Secim, bool? Bildi);

/// <summary>Maçtan sonra Lobi endeksi, AI ve taraftarın seçimini yan yana gösterir: "kim bildi?".</summary>
internal sealed class KimBildiSeridi : CizimKontrolu
{
    private IReadOnlyList<BilenSatiri> _satirlar = [];

    public void Goster(IReadOnlyList<BilenSatiri> satirlar)
    {
        _satirlar = satirlar;
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = "Kim bildi? " + string.Join("; ", satirlar.Select(s => $"{s.Kaynak}: {s.Takim?.Ad ?? s.Secim} {SonucMetni(s)}".TrimEnd()));
        Invalidate();
    }

    private static string SonucMetni(BilenSatiri satir) => satir.Bildi switch
    {
        true => "Bildi",
        false => "Bilemedi",
        null => string.Empty
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_satirlar.Count == 0)
            return;

        var g = e.Graphics;
        var renk = TasarimRenkleri.Secili;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        const TextFormatFlags bicim = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        using var kalin = new Font(Font.FontFamily, O(14), FontStyle.Bold, GraphicsUnit.Pixel);
        using var yazi = new Font(Font.FontFamily, O(14), GraphicsUnit.Pixel);
        float ara = O(12), w = (Width - ara * (_satirlar.Count - 1)) / _satirlar.Count;
        for (int i = 0; i < _satirlar.Count; i++)
        {
            var satir = _satirlar[i];
            var alan = new RectangleF(i * (w + ara), 0, w - 0.5f, Height - 0.5f);
            using (var yol = Yuvarlak(alan, O(8)))
            using (var firca = new SolidBrush(renk.Yuzey))
                g.FillPath(firca, yol);

            int x = (int)alan.X + O(14), sag = (int)alan.Right - O(12);
            string sonuc = SonucMetni(satir);
            if (sonuc.Length > 0)
            {
                bool bildi = satir.Bildi == true;
                int genislik = TextRenderer.MeasureText(g, sonuc, kalin, Sinirsiz, bicim).Width + O(18);
                var etiket = new Rectangle(sag - genislik, (Height - O(26)) / 2, genislik, O(26));
                using var yol = Yuvarlak(etiket, O(4));
                using var firca = new SolidBrush(bildi ? renk.OlumluZemin : renk.Yuzey2);
                g.FillPath(firca, yol);
                TextRenderer.DrawText(g, sonuc, kalin, etiket, bildi ? renk.Olumlu : renk.Metin2,
                    bicim | TextFormatFlags.HorizontalCenter);
                sag = etiket.X - O(8);
            }

            int kaynak = Math.Min(TextRenderer.MeasureText(g, satir.Kaynak, kalin, Sinirsiz, bicim).Width + O(2), Math.Max(0, sag - x));
            TextRenderer.DrawText(g, satir.Kaynak, kalin, new Rectangle(x, 0, kaynak, Height), renk.Metin, bicim);
            x += kaynak + O(10);
            if (satir.Takim is not null)
            {
                int plaka = O(26);
                RozetCizici.TakimCiz(g, satir.Takim, new RectangleF(x, (Height - plaka) / 2f, RozetCizici.Genislik(plaka), plaka));
            }
            else
            {
                TextRenderer.DrawText(g, satir.Secim, yazi, new Rectangle(x, 0, Math.Max(0, sag - x), Height), renk.Metin2, bicim);
            }
        }
    }
}

/// <summary>Karşılaştırmada bir ölçüt: iki takımın değeri, gösterilecek metinleri ve büyük değerin mi iyi olduğu.</summary>
internal sealed record Olcut(string Ad, double Deger1, double Deger2, string Metin1, string Metin2, bool BuyukIyi = true);

/// <summary>
/// Ölçütleri satır satır çizer: solda birinci takımın, sağda ikinci takımın değeri, ortada ölçütün adı;
/// altında ortadan iki yana uzanan çubuklar. Daha iyi olan taraf kalın yazılır ve tam renkle çizilir.
/// </summary>
internal sealed class KarsilastirmaCubuklari : CizimKontrolu
{
    private static readonly Font DegerYazisi = new("Segoe UI", 10.5f);
    private static readonly Font IyiYazisi = new("Segoe UI Semibold", 10.5f);
    private static readonly Font AdYazisi = new("Segoe UI", 9f);
    private IReadOnlyList<Olcut> _olcutler = Array.Empty<Olcut>();

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color Renk1 { get; set; } = MarkaRenkleri.Mor;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color Renk2 { get; set; } = MarkaRenkleri.Mavi;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<Olcut> Olcutler
    {
        get => _olcutler;
        set
        {
            _olcutler = value;
            Invalidate();
        }
    }

    /// <summary>Tüm ölçütlerin sığması için gereken yükseklik.</summary>
    public int GerekenYukseklik => O(10) + _olcutler.Count * SatirYuksekligi;

    private int SatirYuksekligi => O(44);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var yazi = YaziRengi;
        var soluk = Color.FromArgb(150, yazi);
        int kenar = O(14);
        int genislik = Width - 2 * kenar;
        int orta = Width / 2;
        int cubukYarim = Math.Max(10, genislik / 2 - O(4));

        int y = O(6);
        foreach (var olcut in _olcutler)
        {
            int kiyas = olcut.Deger1.CompareTo(olcut.Deger2) * (olcut.BuyukIyi ? 1 : -1);
            var ustSatir = new Rectangle(kenar, y, genislik, O(22));
            TextRenderer.DrawText(g, olcut.Metin1, kiyas > 0 ? IyiYazisi : DegerYazisi, ustSatir, kiyas >= 0 ? yazi : soluk,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, olcut.Metin2, kiyas < 0 ? IyiYazisi : DegerYazisi, ustSatir, kiyas <= 0 ? yazi : soluk,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, olcut.Ad, AdYazisi, ustSatir, soluk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            // Çubuklar: değerler 0 ile en büyük arasında ölçeklenir; eksi değerler (örn. averaj) için taban kaydırılır.
            double taban = Math.Min(0, Math.Min(olcut.Deger1, olcut.Deger2));
            double tavan = Math.Max(Math.Max(olcut.Deger1, olcut.Deger2), taban + 1e-9);
            float Oran(double v) => (float)((v - taban) / (tavan - taban));
            float cy = y + O(27);
            float yukseklik = O(7);
            var zemin = Color.FromArgb(40, yazi);

            using (var zeminFirca = new SolidBrush(zemin))
            {
                using var solZemin = Yuvarlak(new RectangleF(orta - cubukYarim, cy, cubukYarim - O(2), yukseklik), yukseklik / 2);
                using var sagZemin = Yuvarlak(new RectangleF(orta + O(2), cy, cubukYarim - O(2), yukseklik), yukseklik / 2);
                g.FillPath(zeminFirca, solZemin);
                g.FillPath(zeminFirca, sagZemin);
            }

            float w1 = (cubukYarim - O(2)) * Oran(olcut.Deger1);
            float w2 = (cubukYarim - O(2)) * Oran(olcut.Deger2);
            if (w1 > 0.5f)
            {
                using var f = new SolidBrush(kiyas >= 0 ? Renk1 : Color.FromArgb(110, Renk1));
                using var yol = Yuvarlak(new RectangleF(orta - O(2) - w1, cy, w1, yukseklik), yukseklik / 2);
                g.FillPath(f, yol);
            }

            if (w2 > 0.5f)
            {
                using var f = new SolidBrush(kiyas <= 0 ? Renk2 : Color.FromArgb(110, Renk2));
                using var yol = Yuvarlak(new RectangleF(orta + O(2), cy, w2, yukseklik), yukseklik / 2);
                g.FillPath(f, yol);
            }

            y += SatirYuksekligi;
        }
    }
}
