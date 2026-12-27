using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;
using Lobi.Business.Servisler;
using Lobi.Entities;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Yardimcilar;

/// <summary>Onaylanan bir takımın karosu ya da kontenjandaki boş yer. Takım karosuna basılınca <see cref="Control.Click"/> gelir.</summary>
internal sealed class TakimKarosu : CizimKontrolu
{
    private Takim? _takim;
    private bool _uzerinde;

    public TakimKarosu()
    {
        SetStyle(ControlStyles.Selectable, true);
        AccessibleRole = AccessibleRole.PushButton;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Takim? Takim
    {
        get => _takim;
        set
        {
            _takim = value;
            TabStop = value is not null;
            Cursor = value is null ? Cursors.Default : Cursors.Hand;
            AccessibleName = value?.Ad ?? "Boş yer";
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var tema = TasarimRenkleri.Secili;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        const TextFormatFlags bicim = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
            | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        using var yol = Yuvarlak(new RectangleF(1, 1, Width - 3, Height - 3), O(6));
        using var kucuk = new Font(Font.FontFamily, O(12), FontStyle.Bold, GraphicsUnit.Pixel);

        if (_takim is null)
        {
            using var kesik = new Pen(tema.Cizgi, O(2)) { DashStyle = DashStyle.Dash };
            g.DrawPath(kesik, yol);
            using var yazi = new Font(Font.FontFamily, O(13), FontStyle.Regular, GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, "Boş yer", yazi, ClientRectangle, tema.Metin2, bicim);
            return;
        }

        var renk = Renk(_takim.RozetRengi, TasarimRenkleri.Koyu.Yuzey2);
        var ust = TakimRengi.UstundekiYazi(renk);
        using (var firca = new SolidBrush(renk))
            g.FillPath(firca, yol);
        // 16 ve 20 takımlık turnuvada karolar iki sıradır; alçak karoda yalnızca kısaltma sığar.
        bool adVar = Height >= O(64);
        SkorYazisi.Ciz(g, _takim.Kisaltma, new RectangleF(O(6), adVar ? O(10) : 0, Width - O(12), adVar ? O(30) : Height), O(adVar ? 34 : 26), ust);
        if (adVar)
            TextRenderer.DrawText(g, _takim.Ad, kucuk, new Rectangle(O(4), O(46), Width - O(8), O(20)), ust, bicim);

        if (_uzerinde || Focused)
        {
            using var kalem = new Pen(Focused ? tema.MorUstu : ust, O(2));
            g.DrawPath(kalem, yol);
        }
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

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override bool IsInputKey(Keys tus) => tus == Keys.Enter || base.IsInputKey(tus);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_takim is not null && e.KeyCode is Keys.Enter or Keys.Space)
            OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }
}

/// <summary>Onay bekleyen başvurunun kartı: takım renginde başlık, kadro, boş yerler, Onayla ve Reddet.</summary>
internal sealed class BasvuruKarti : CizimKontrolu
{
    private const int BaslikYuksekligi = 78;
    private const int SatirYuksekligi = 34;
    private const int AltYukseklik = 64;

    private readonly SimpleButton _btnOnayla;
    private readonly SimpleButton _btnReddet;
    private BekleyenBasvuru _basvuru;
    private int _kadroSiniri;

    public BasvuruKarti(BekleyenBasvuru basvuru, int kadroSiniri, Action<BekleyenBasvuru> onayla, Action<BekleyenBasvuru> reddet)
    {
        (_basvuru, _kadroSiniri) = (basvuru, kadroSiniri);
        _btnOnayla = Dugme(this, "Onayla", () => onayla(_basvuru));
        _btnReddet = Dugme(this, "Reddet", () => reddet(_basvuru));
        Controls.AddRange(new Control[] { _btnOnayla, _btnReddet });
        TemayiUygula();
        Goster(basvuru, kadroSiniri);
    }

    public int BasvuruId => _basvuru.BasvuruId;

    /// <summary>Kartın bütün kadroyu gösterdiği yükseklik.</summary>
    public int IstenenYukseklik => O(BaslikYuksekligi + 8 + Math.Max(_kadroSiniri, _basvuru.Kadro.Count) * SatirYuksekligi + AltYukseklik);

    /// <summary>Aynı başvurunun yeni halini gösterir; kart ve düğmeleri yerinde kalır.</summary>
    public void Goster(BekleyenBasvuru basvuru, int kadroSiniri)
    {
        (_basvuru, _kadroSiniri) = (basvuru, kadroSiniri);
        _btnOnayla.AccessibleName = $"{basvuru.TakimAdi} başvurusunu onayla";
        _btnReddet.AccessibleName = $"{basvuru.TakimAdi} başvurusunu reddet";
        AccessibleRole = AccessibleRole.Grouping;
        AccessibleName = $"{basvuru.TakimAdi}, {AltYazi}, {string.Join(", ", basvuru.Kadro.Select(o => o.Nick))}";
        Invalidate();
    }

    public void TemayiUygula()
    {
        Boya(_btnOnayla, "check", ana: true);
        Boya(_btnReddet, "x");
        Invalidate();
    }

    private string AltYazi =>
        (_basvuru.Davetli ? "Davetini kabul etti" : "Yeni takım")
        + (_basvuru.Kadro.Count == 0 ? ", kadro boş" : $", kadroda {_basvuru.Kadro.Count} kişi");

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int p = O(16), y = Height - p - O(36), reddet = O(110);
        _btnReddet.Bounds = new Rectangle(Width - p - reddet, y, reddet, O(36));
        _btnOnayla.Bounds = new Rectangle(p, y, Math.Max(0, _btnReddet.Left - O(8) - p), O(36));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var tema = TasarimRenkleri.Secili;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var kart = Yuvarlak(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), O(12));
        using (var zemin = new SolidBrush(tema.Yuzey))
            g.FillPath(zemin, kart);

        const TextFormatFlags bicim = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;
        var renk = Renk(_basvuru.RozetRengi, TasarimRenkleri.Koyu.Yuzey2);
        var ust = TakimRengi.UstundekiYazi(renk);
        int p = O(16), baslik = O(BaslikYuksekligi);
        g.SetClip(kart);
        using (var firca = new SolidBrush(renk))
            g.FillRectangle(firca, 0, 0, Width, baslik);

        float kod = Math.Min(SkorYazisi.Genislik(_basvuru.Kisaltma, O(54)), Width * 0.4f);
        SkorYazisi.Ciz(g, _basvuru.Kisaltma, new RectangleF(p, 0, kod, baslik), O(54), ust, StringAlignment.Near);
        int x = p + (int)kod + p;
        using var buyuk = new Font(Font.FontFamily, O(18), FontStyle.Bold, GraphicsUnit.Pixel);
        using var normal = new Font(Font.FontFamily, O(14), FontStyle.Regular, GraphicsUnit.Pixel);
        using var kalin = new Font(Font.FontFamily, O(14), FontStyle.Bold, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, _basvuru.TakimAdi, buyuk, new Rectangle(x, O(14), Width - x - p, O(26)), ust, bicim);
        TextRenderer.DrawText(g, AltYazi, normal, new Rectangle(x, O(41), Width - x - p, O(22)), ust, bicim);
        g.ResetClip();

        using var cizgi = new Pen(tema.Cizgi);
        int satir = O(SatirYuksekligi), y = baslik + O(8), rol = Math.Min(O(130), Width / 3);
        for (int i = 0; i < Math.Max(_kadroSiniri, _basvuru.Kadro.Count); i++, y += satir)
        {
            if (y + satir > Height - O(AltYukseklik) + O(2))
                break;
            if (i > 0)
                g.DrawLine(cizgi, p, y, Width - p, y);
            if (i >= _basvuru.Kadro.Count)
            {
                TextRenderer.DrawText(g, "Boş yer", normal, new Rectangle(p, y, Width - 2 * p, satir), tema.Metin2, bicim);
                continue;
            }

            var oyuncu = _basvuru.Kadro[i];
            TextRenderer.DrawText(g, oyuncu.Nick, kalin, new Rectangle(p, y, Width - 2 * p - rol - O(8), satir), tema.Metin, bicim);
            if (oyuncu.Rol is not null)
                TextRenderer.DrawText(g, oyuncu.Rol, normal, new Rectangle(Width - p - rol, y, rol, satir), tema.Metin2, bicim | TextFormatFlags.Right);
        }
    }
}
