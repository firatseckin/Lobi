using System.Drawing.Drawing2D;
using DevExpress.Utils.Drawing;
using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>Enter ve boşluk tuşuyla da basılabilen kart ya da satır.</summary>
internal abstract class BasilabilirKart : BasilabilirCizim
{
    protected const TextFormatFlags TekSatir = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
        | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;

    protected BasilabilirKart() => AccessibleRole = AccessibleRole.PushButton;

    protected override bool IsInputKey(Keys tus) => tus == Keys.Enter || base.IsInputKey(tus);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
            OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }

    /// <summary>Üzerindeyken ince, odaktayken kalın çerçeve.</summary>
    protected void CerceveCiz(Graphics g, float kose, Color uzerinde)
    {
        if (!Uzerinde && !Focused)
            return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float kalinlik = O(Focused ? 2 : 1), ic = kalinlik / 2;
        using var yol = Yuvarlak(new RectangleF(ic, ic, Width - 1 - kalinlik, Height - 1 - kalinlik), kose);
        using var kalem = new Pen(Focused ? TasarimRenkleri.Secili.MorUstu : uzerinde, kalinlik);
        g.DrawPath(kalem, yol);
    }
}

/// <summary>Tek satırlık skor bandı: iki uçta takım renginde kod blokları, ortada skor ya da saat.</summary>
internal sealed class MacBandi : BasilabilirKart
{
    private PanoMaci? _mac;

    public PanoMaci? Mac => _mac;

    public void Goster(PanoMaci mac)
    {
        _mac = mac;
        AccessibleName = $"{mac.Takim1.Ad} - {mac.Takim2.Ad}, {(mac.Canli ? "canlı " : string.Empty)}{Orta(mac)} {Alt(mac)}, {mac.TurnuvaAdi}, {mac.TurAdi}";
        Invalidate();
    }

    private static string Orta(PanoMaci mac) =>
        mac.Skor1 is not null ? $"{mac.Skor1}–{mac.Skor2}" : mac.Tarih?.ToString("HH:mm") ?? "–";

    private static string Alt(PanoMaci mac) => mac.Canli ? string.Empty : Metinler.Gun(mac.Tarih);

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_mac is not { } mac || Width < O(160))
            return;

        var g = e.Graphics;
        var renk = TasarimRenkleri.Secili;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var yol = Yuvarlak(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), O(8));
        using (var zemin = new SolidBrush(renk.Yuzey))
            g.FillPath(zemin, yol);
        g.SetClip(yol);

        int kod = O(58), orta = O(88);
        KodCiz(g, mac.Takim1, new Rectangle(0, 0, kod, Height));
        KodCiz(g, mac.Takim2, new Rectangle(Width - kod, 0, kod, Height));

        var ortaAlan = new Rectangle((Width - orta) / 2, 0, orta, Height);
        if (mac.Canli)
        {
            g.SmoothingMode = SmoothingMode.None;
            using var kirmizi = new SolidBrush(renk.Canli);
            g.FillRectangle(kirmizi, ortaAlan);
            g.SmoothingMode = SmoothingMode.AntiAlias;
        }

        string alt = Alt(mac);
        int altYuksekligi = alt.Length == 0 ? 0 : O(16);
        SkorYazisi.Ciz(g, Orta(mac), new RectangleF(ortaAlan.X + O(4), alt.Length == 0 ? 0 : O(6), orta - O(8), Height - altYuksekligi - (alt.Length == 0 ? 0 : O(12))),
            O(26), mac.Canli ? renk.CanliUzeri : renk.Metin);
        if (alt.Length > 0)
        {
            using var kucuk = new Font(Font.FontFamily, O(12), GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, alt, kucuk, new Rectangle(ortaAlan.X, Height - O(8) - altYuksekligi, orta, altYuksekligi), renk.Metin2,
                TekSatir | TextFormatFlags.HorizontalCenter);
        }

        int ad = ortaAlan.X - kod - O(12) - O(6);
        AdCiz(g, mac.Takim1, new Rectangle(kod + O(12), 0, ad, Height), mac.Oynandi && mac.Skor1 < mac.Skor2, TextFormatFlags.Left);
        AdCiz(g, mac.Takim2, new Rectangle(ortaAlan.Right + O(6), 0, ad, Height), mac.Oynandi && mac.Skor2 < mac.Skor1, TextFormatFlags.Right);
        g.ResetClip();
        CerceveCiz(g, O(8), renk.Cizgi);
    }

    private void AdCiz(Graphics g, Takim takim, Rectangle alan, bool yenik, TextFormatFlags hiza)
    {
        var renk = TasarimRenkleri.Secili;
        using var yazi = new Font(Font.FontFamily, O(14), yenik ? FontStyle.Regular : FontStyle.Bold, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, takim.Ad, yazi, alan, yenik ? renk.Metin2 : renk.Metin, TekSatir | hiza);
    }

    private void KodCiz(Graphics g, Takim takim, Rectangle alan)
    {
        var zemin = Renk(takim.RozetRengi, TasarimRenkleri.Koyu.Yuzey2);
        using (var firca = new SolidBrush(zemin))
            g.FillRectangle(firca, alan);
        if (takim.Logo is { Length: > 0 })
            RozetCizici.TakimCiz(g, takim, Rectangle.Inflate(alan, -O(6), -O(6)));
        else
            SkorYazisi.Ciz(g, takim.Kisaltma, Rectangle.Inflate(alan, -O(5), 0), O(23), TakimRengi.UstundekiYazi(zemin));
    }
}

/// <summary>Son şampiyonun altın kartı.</summary>
internal sealed class SampiyonKarti : BasilabilirKart
{
    private PanoSampiyonu? _sampiyon;

    public PanoSampiyonu? Sampiyon => _sampiyon;

    public void Goster(PanoSampiyonu sampiyon)
    {
        _sampiyon = sampiyon;
        AccessibleName = $"{sampiyon.TurnuvaAdi} şampiyonu: {sampiyon.Takim.Ad}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_sampiyon is null)
            return;

        var g = e.Graphics;
        var renk = TasarimRenkleri.Secili;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var yol = Yuvarlak(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), O(12)))
        using (var altin = new SolidBrush(renk.Altin))
            g.FillPath(altin, yol);

        int kupa = O(32), pay = O(14);
        using (var onbellek = new GraphicsCache(e))
            onbellek.DrawSvgImage(Simgeler.Cizgi("trophy", renk.AltinUzeri), new Rectangle(pay, (Height - kupa) / 2, kupa, kupa), null);

        int plakaYuksekligi = O(40), plaka = RozetCizici.Genislik(plakaYuksekligi);
        RozetCizici.TakimCiz(g, _sampiyon.Takim, new RectangleF(Width - pay - plaka, (Height - plakaYuksekligi) / 2f, plaka, plakaYuksekligi));

        int x = pay + kupa + O(12), genislik = Width - pay - plaka - O(10) - x;
        int y = (Height - O(18) - O(30)) / 2;
        using var kucuk = new Font(Font.FontFamily, O(12), GraphicsUnit.Pixel);
        using var aile = Tema.BaslikYazisi(10f);
        // Uzun ad önce küçülür, yine sığmazsa kısaltılır.
        int boy = O(23);
        while (boy > O(16) && AdGenisligi(boy) > genislik)
            boy--;
        int AdGenisligi(int piksel)
        {
            using var yazi = new Font(aile.FontFamily, piksel, GraphicsUnit.Pixel);
            return TextRenderer.MeasureText(g, _sampiyon.Takim.Ad, yazi, Sinirsiz, TekSatir).Width;
        }

        using var ad = new Font(aile.FontFamily, boy, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, $"{_sampiyon.TurnuvaAdi} şampiyonu", kucuk, new Rectangle(x, y, genislik, O(18)), renk.AltinUzeri, TekSatir);
        TextRenderer.DrawText(g, _sampiyon.Takim.Ad, ad, new Rectangle(x, y + O(18), genislik, O(30)), renk.AltinUzeri, TekSatir);
        CerceveCiz(g, O(11), renk.AltinUzeri);
    }
}

/// <summary>Süren bir turnuva: adı, durumu ve ilerleme çubuğu.</summary>
internal sealed class TurnuvaSatiri : BasilabilirKart
{
    /// <summary>%100 ölçekteki yükseklik.</summary>
    public const int Yukseklik = 54;

    private PanoTurnuvasi? _turnuva;

    public PanoTurnuvasi? Turnuva => _turnuva;

    public void Goster(PanoTurnuvasi turnuva)
    {
        _turnuva = turnuva;
        AccessibleName = $"{turnuva.Ad}, {Durum(turnuva)}";
        Invalidate();
    }

    private static string Durum(PanoTurnuvasi t) => t.Kayitta
        ? $"{(t.KayitAcik ? "Kayıt açık" : "Kayıt açılmadı")}, {t.Dolu} / {t.Toplam} takım"
        : $"{t.Dolu} / {t.Toplam} maç oynandı";

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_turnuva is not { } turnuva)
            return;

        var g = e.Graphics;
        var renk = TasarimRenkleri.Secili;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int x = O(8), genislik = Width - 2 * x, y = O(9);
        if (Uzerinde || Focused)
        {
            using var yol = Yuvarlak(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), O(8));
            using var zemin = new SolidBrush(renk.Yuzey2);
            g.FillPath(zemin, yol);
        }

        using var kalin = new Font(Font.FontFamily, O(14), FontStyle.Bold, GraphicsUnit.Pixel);
        using var kucuk = new Font(Font.FontFamily, O(13), GraphicsUnit.Pixel);
        string durum = Durum(turnuva);
        int durumGenisligi = Math.Min(genislik * 2 / 3, TextRenderer.MeasureText(g, durum, kucuk, Sinirsiz, TekSatir).Width + O(2));
        TextRenderer.DrawText(g, turnuva.Ad, kalin, new Rectangle(x, y, genislik - durumGenisligi - O(10), O(20)), renk.Metin, TekSatir);
        TextRenderer.DrawText(g, durum, kucuk, new Rectangle(x + genislik - durumGenisligi, y, durumGenisligi, O(20)), renk.Metin2,
            TekSatir | TextFormatFlags.Right);

        var cubuk = new RectangleF(x, y + O(27), genislik, O(6));
        using (var yol = Yuvarlak(cubuk, O(3)))
        using (var bos = new SolidBrush(Uzerinde || Focused ? renk.Cizgi : renk.Yuzey2))
            g.FillPath(bos, yol);
        if (turnuva.Dolu > 0)
        {
            cubuk.Width = Math.Max(O(6), (float)(genislik * turnuva.Oran));
            using var yol = Yuvarlak(cubuk, O(3));
            using var dolu = new SolidBrush(renk.MorUstu);
            g.FillPath(dolu, yol);
        }

        if (Focused)
            CerceveCiz(g, O(8), renk.MorUstu);
    }
}

/// <summary>Küçük durum etiketi: "İnternete açık" yeşil, ötekiler nötr.</summary>
internal sealed class DurumEtiketi : CizimKontrolu
{
    private string _metin = string.Empty;
    private bool _olumlu;

    public DurumEtiketi() => AccessibleRole = AccessibleRole.StaticText;

    private Font Yazi() => new(Font.FontFamily, O(13), FontStyle.Bold, GraphicsUnit.Pixel);

    public int IstenenGenislik
    {
        get
        {
            using var yazi = Yazi();
            return TextRenderer.MeasureText(_metin, yazi, Sinirsiz, TextFormatFlags.NoPadding).Width + O(18);
        }
    }

    public void Goster(string metin, bool olumlu)
    {
        (_metin, _olumlu) = (metin, olumlu);
        AccessibleName = metin;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var renk = TasarimRenkleri.Secili;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var yol = Yuvarlak(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), O(4)))
        using (var zemin = new SolidBrush(_olumlu ? renk.OlumluZemin : renk.Yuzey2))
            g.FillPath(zemin, yol);
        using var yazi = Yazi();
        TextRenderer.DrawText(g, _metin, yazi, ClientRectangle, _olumlu ? renk.Olumlu : renk.Metin2,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }
}
