using DevExpress.XtraEditors;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Yardimcilar;

/// <summary>Boş bir alanın anlattığı: burada ne olacağı ve sıradaki iş.</summary>
/// <param name="Simge">Çizgi simgenin adı.</param>
/// <param name="Dugme">null ise düğme yoktur.</param>
internal sealed record BosBilgi(string Simge, string Baslik, string Aciklama, string? Dugme = null, Action? Eylem = null);

/// <summary>
/// Boş ekran ya da kart: ne görüneceğini anlatır ve sıradaki işin düğmesini verir. Büyük biçimi ortalıdır ve
/// üstünde Lobi'nin iki plakası durur; kart içindeki küçük biçimi sola dayalıdır.
/// </summary>
internal sealed class BosDurum : CizimKontrolu
{
    private const int EnCokMetin = 440;

    private const TextFormatFlags MetinBicimi =
        TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

    private readonly bool _kucuk;
    private readonly SimpleButton _dugme;
    private BosBilgi _bilgi = new("inbox", string.Empty, string.Empty);

    /// <param name="kucuk">Kart içinde kullanılan, plakasız ve sola dayalı biçim.</param>
    public BosDurum(bool kucuk = false)
    {
        _kucuk = kucuk;
        _dugme = Dugme(this, string.Empty, () => _bilgi.Eylem?.Invoke());
        _dugme.Appearance.Font = GovdeYazisi();
        Controls.Add(_dugme);
        AccessibleRole = AccessibleRole.Grouping;
    }

    public void Goster(BosBilgi bilgi)
    {
        _bilgi = bilgi;
        AccessibleName = $"{bilgi.Baslik}. {bilgi.Aciklama}";
        _dugme.Text = bilgi.Dugme ?? string.Empty;
        _dugme.Visible = bilgi.Dugme is not null;
        TemayiUygula();
        Yerlestir();
    }

    public void TemayiUygula()
    {
        Boya(_dugme, null, ana: !_kucuk);
        Invalidate();
    }

    /// <summary>Küçük biçimin verilen genişlikte istediği yükseklik.</summary>
    public int GerekenYukseklik(int genislik) =>
        BaslikYuksekligi + O(4) + AciklamaYuksekligi(genislik) + (_dugme.Visible || _bilgi.Dugme is not null ? O(10) + O(34) : 0);

    private int BaslikYuksekligi => O(_kucuk ? 22 : 30);

    private Font BaslikYazisi() => _kucuk
        ? new Font(Font.FontFamily, O(14), FontStyle.Bold, GraphicsUnit.Pixel)
        : new Font(Tema.BaslikYazisi(10f).FontFamily, O(22), GraphicsUnit.Pixel);

    private Font AciklamaYazisi() => new(Font.FontFamily, O(_kucuk ? 13 : 15), GraphicsUnit.Pixel);

    private int AciklamaYuksekligi(int genislik)
    {
        using var yazi = AciklamaYazisi();
        return TextRenderer.MeasureText(_bilgi.Aciklama, yazi, new Size(Math.Max(1, genislik), int.MaxValue), MetinBicimi).Height;
    }

    /// <summary>Çizimin ve düğmenin ortak ölçüleri.</summary>
    private (int Y, int X, int Genislik, int Aciklama) Olcu()
    {
        if (_kucuk)
            return (0, 0, Width, AciklamaYuksekligi(Width));

        int genislik = Math.Max(1, Math.Min(O(EnCokMetin), Width - O(32)));
        int aciklama = AciklamaYuksekligi(genislik);
        int toplam = O(52) + O(22) + BaslikYuksekligi + O(6) + aciklama + (_bilgi.Dugme is null ? 0 : O(18) + O(36));
        // Göz ortası, geometrik ortanın biraz üstündedir.
        return (Math.Max(O(8), (int)((Height - toplam) * 0.42f)), (Width - genislik) / 2, genislik, aciklama);
    }

    private void Yerlestir()
    {
        if (_bilgi.Dugme is null || Width < O(40))
            return;

        var (y, x, genislik, aciklama) = Olcu();
        int dugme = Math.Min(Genislik(_dugme), genislik);
        if (_kucuk)
            _dugme.Bounds = new Rectangle(0, BaslikYuksekligi + O(4) + aciklama + O(10), dugme, O(34));
        else
            _dugme.Bounds = new Rectangle(x + (genislik - dugme) / 2, y + O(52) + O(22) + BaslikYuksekligi + O(6) + aciklama + O(18), dugme, O(36));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Yerlestir();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var renk = TasarimRenkleri.Secili;
        var (y, x, genislik, aciklama) = Olcu();
        using var baslik = BaslikYazisi();
        using var yazi = AciklamaYazisi();
        var hiza = _kucuk ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter;
        if (!_kucuk)
        {
            PlakalariCiz(e, y);
            y += O(52) + O(22);
        }

        TextRenderer.DrawText(g, _bilgi.Baslik, baslik, new Rectangle(x, y, genislik, BaslikYuksekligi), renk.Metin,
            hiza | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        y += BaslikYuksekligi + O(_kucuk ? 4 : 6);
        TextRenderer.DrawText(g, _bilgi.Aciklama, yazi, new Rectangle(x, y, genislik, aciklama), renk.Metin2, hiza | MetinBicimi);
    }

    /// <summary>Rakibini bekleyen iki plaka: LO ve BI, aralarında ekranın simgesi.</summary>
    private void PlakalariCiz(PaintEventArgs e, int y)
    {
        var renk = TasarimRenkleri.Secili;
        int yukseklik = O(52), plaka = RozetCizici.Genislik(yukseklik), ara = O(64), orta = Width / 2;
        string Kod(Color c) => ColorTranslator.ToHtml(Color.FromArgb(c.R, c.G, c.B));
        RozetCizici.PlakaCiz(e.Graphics, new RectangleF(orta - ara / 2 - plaka, y, plaka, yukseklik), "LO", Kod(renk.Mor));
        RozetCizici.PlakaCiz(e.Graphics, new RectangleF(orta + ara / 2, y, plaka, yukseklik), "BI", Kod(renk.MorZemin));
        int simge = O(30);
        using var onbellek = new DevExpress.Utils.Drawing.GraphicsCache(e);
        onbellek.DrawSvgImage(Simgeler.Cizgi(_bilgi.Simge, renk.MorMetin),
            new Rectangle(orta - simge / 2, y + (yukseklik - simge) / 2, simge, simge), null);
    }
}
