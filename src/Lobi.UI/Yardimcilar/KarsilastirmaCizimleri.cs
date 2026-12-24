using System.Drawing.Drawing2D;
using DevExpress.LookAndFeel;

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

    protected float Olcek => DeviceDpi / 96f;

    protected int O(float piksel) => (int)Math.Round(piksel * Olcek);

    /// <summary>Temanın yazı rengi: koyu temada açık, açık temada koyu.</summary>
    protected static Color YaziRengi =>
        DevExpress.Utils.Frames.FrameHelper.IsDarkSkin(UserLookAndFeel.Default)
            ? Color.FromArgb(236, 236, 236)
            : Color.FromArgb(32, 32, 32);

    protected static GraphicsPath Yuvarlak(RectangleF alan, float yaricap)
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

/// <summary>İki takımın kazanma olasılığını takım renklerinde iki parçalı bir çubukla gösterir.</summary>
internal sealed class OlasilikCubugu : CizimKontrolu
{
    private static readonly Font Yazi = new("Segoe UI Semibold", 10f);
    private double _oran1 = 0.5;

    public OlasilikCubugu() => Height = O(34);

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
        var alan = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        float bolme = alan.X + (float)(alan.Width * _oran1);

        using var yol = Yuvarlak(alan, alan.Height / 2);
        var eski = g.Clip;
        g.SetClip(yol);
        using (var f1 = new SolidBrush(Renk1))
            g.FillRectangle(f1, alan.X, alan.Y, bolme - alan.X, alan.Height);
        using (var f2 = new SolidBrush(Renk2))
            g.FillRectangle(f2, bolme, alan.Y, alan.Right - bolme, alan.Height);
        using (var golge = new LinearGradientBrush(alan, Color.FromArgb(50, Color.White), Color.FromArgb(0, Color.White), LinearGradientMode.Vertical))
            g.FillRectangle(golge, alan);
        g.Clip = eski;

        var ic = Rectangle.Round(alan);
        ic.Inflate(-O(14), 0);
        string sol = $"{Etiket1}  %{Math.Round(_oran1 * 100)}";
        string sag = $"%{Math.Round((1 - _oran1) * 100)}  {Etiket2}";
        TextRenderer.DrawText(g, sol, Yazi, ic, YaziUzerinde(Renk1), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, sag, Yazi, ic, YaziUzerinde(Renk2), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }

    /// <summary>Zemin açık renkliyse koyu, koyu renkliyse beyaz yazı.</summary>
    private static Color YaziUzerinde(Color zemin) =>
        zemin.R * 0.299 + zemin.G * 0.587 + zemin.B * 0.114 > 160 ? Color.FromArgb(25, 25, 25) : Color.White;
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
