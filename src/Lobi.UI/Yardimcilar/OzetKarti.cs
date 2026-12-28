using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Profillerdeki ve genel istatistiklerdeki özet kartı: başlık, skor yazısıyla büyük sayı ve altında açıklama.
/// Kendini tamamen kendisi çizer; renkleri seçili temadan alır, tema değişince yeniden çizilir.
/// </summary>
public class OzetKarti : Control
{
    private readonly Func<Color> _vurgu;
    private string _deger = "–";
    private string _altYazi = string.Empty;
    private bool _uzerinde;

    /// <param name="vurgu">Başlığın yanındaki işaretin rengi; temaya göre değişebildiği için her çizimde yeniden sorulur.</param>
    public OzetKarti(string baslik, Func<Color> vurgu)
    {
        Baslik = baslik;
        _vurgu = vurgu;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
    }

    public string Baslik { get; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Deger
    {
        get => _deger;
        set { _deger = value; Yenilendi(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string AltYazi
    {
        get => _altYazi;
        set { _altYazi = value; Yenilendi(); }
    }

    private void Yenilendi()
    {
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = $"{Baslik}: {_deger}. {_altYazi}";
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _uzerinde = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _uzerinde = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var renk = TasarimRenkleri.Secili;

        using (var yol = CizimKontrolu.Yuvarlak(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), O(12)))
        {
            using var zemin = new SolidBrush(renk.Yuzey);
            g.FillPath(zemin, yol);
            if (_uzerinde)
            {
                using var kalem = new Pen(renk.MorUstu, O(1));
                g.DrawPath(kalem, yol);
            }
        }

        const TextFormatFlags bicim = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        using var yazi = new Font(Font.FontFamily, O(13), GraphicsUnit.Pixel);
        int x = O(16), genislik = Width - 2 * x, satir = O(18), y = O(12);
        using (var isaret = CizimKontrolu.Yuvarlak(new RectangleF(x, y + (satir - O(10)) / 2f, O(4), O(10)), O(2)))
        using (var firca = new SolidBrush(_vurgu()))
            g.FillPath(firca, isaret);
        TextRenderer.DrawText(g, Baslik, yazi, new Rectangle(x + O(11), y, genislik - O(11), satir), renk.Metin2, bicim);

        int alt = Height - O(12) - satir;
        var sayi = new RectangleF(x, y + satir, genislik, alt - y - satir);
        SkorYazisi.Ciz(g, _deger, sayi, Math.Min(O(46), sayi.Height * 1.1f), renk.Metin, StringAlignment.Near);
        TextRenderer.DrawText(g, _altYazi, yazi, new Rectangle(x, alt, genislik, satir), renk.Metin2, bicim);
    }
}
