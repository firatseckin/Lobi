using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using DevExpress.LookAndFeel;
using DevExpress.Skins;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Ana sayfadaki özet kartı: büyük sayı, başlık ve alt yazı. Kendini tamamen kendisi çizer;
/// renkleri seçili temadan (koyu/açık) alır, tema değişince yeniden çizilir.
/// </summary>
public class OzetKarti : Control
{
    private static readonly Font DegerYazisi = new("Segoe UI Semibold", 24f);
    private static readonly Font BaslikYazisi = new("Segoe UI", 10.5f);
    private static readonly Font AltYazisi = new("Segoe UI Semibold", 9f);

    private readonly Func<Color> _vurgu;
    private string _deger = "–";
    private string _altYazi = string.Empty;
    private bool _uzerinde;

    /// <param name="vurgu">Kartın vurgu rengi; temaya göre değişebildiği için her çizimde yeniden sorulur.</param>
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
        set { _deger = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string AltYazi
    {
        get => _altYazi;
        set { _altYazi = value; Invalidate(); }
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
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var skin = CommonSkins.GetSkin(UserLookAndFeel.Default);
        Color zemin = skin.Colors.GetColor(CommonColors.Control);
        Color yazi = skin.Colors.GetColor(CommonColors.ControlText);
        Color vurgu = _vurgu();
        bool koyu = zemin.GetBrightness() < 0.5f;

        Color kart = Karistir(zemin, koyu ? Color.White : Color.Black, koyu ? 0.06f : 0.035f);
        if (_uzerinde)
            kart = Karistir(kart, vurgu, 0.08f);

        var alan = new Rectangle(0, 0, Width - 1, Height - 1);
        using var yol = YuvarlakKose(alan, 12);

        // Soldan vurgu rengine hafif geçiş, ince çerçeve.
        using (var firca = new LinearGradientBrush(alan, Karistir(kart, vurgu, 0.20f), kart, LinearGradientMode.Horizontal))
            g.FillPath(firca, yol);
        using (var kalem = new Pen(Karistir(kart, vurgu, 0.35f)))
            g.DrawPath(kalem, yol);

        // Sol kenarda vurgu çubuğu.
        using (var cubuk = YuvarlakKose(new Rectangle(0, 0, 6, Height - 1), 3))
        using (var firca = new SolidBrush(vurgu))
            g.FillPath(firca, cubuk);

        int x = 20;
        using (var firca = new SolidBrush(Karistir(yazi, zemin, 0.30f)))
            g.DrawString(Baslik, BaslikYazisi, firca, x, 12);
        using (var firca = new SolidBrush(yazi))
            g.DrawString(Deger, DegerYazisi, firca, x - 2, 30);
        using (var firca = new SolidBrush(vurgu))
            g.DrawString(AltYazi, AltYazisi, firca, x, Height - 25);
    }

    private static Color Karistir(Color a, Color b, float oran) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * oran),
        (int)(a.G + (b.G - a.G) * oran),
        (int)(a.B + (b.B - a.B) * oran));

    private static GraphicsPath YuvarlakKose(Rectangle r, int yaricap)
    {
        int d = yaricap * 2;
        var yol = new GraphicsPath();
        yol.AddArc(r.X, r.Y, d, d, 180, 90);
        yol.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        yol.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        yol.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        yol.CloseFigure();
        return yol;
    }
}
