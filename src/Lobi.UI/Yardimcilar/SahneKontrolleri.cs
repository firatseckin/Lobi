using System.Drawing.Drawing2D;
using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Sahne modunun eleme ağacı. <see cref="ElemeAgaciCizici"/>'den farkı: kaydırılmaz, verilen alanı doldurur ve
/// yazılar arka sıradan okunacak kadar büyüktür. Şampiyon ayrı bir sütun yerine finalin üstünde durur.
/// </summary>
internal sealed class SahneAgacCizimi : CizimKontrolu
{
    private const TextFormatFlags Bicim = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
        | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

    private ElemeTurnuvasi? _turnuva;
    private Dictionary<(int Tur, int No), Mac> _maclar = new();

    public void Goster(ElemeTurnuvasi turnuva)
    {
        _turnuva = turnuva;
        _maclar = turnuva.Maclar.ToDictionary(m => (m.Tur, m.EslesmeNo));
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = $"{turnuva.Ad} eleme ağacı. " + string.Join("; ", turnuva.Maclar.OrderBy(m => m.Tur).ThenBy(m => m.EslesmeNo)
            .Select(m => $"{turnuva.TurAdi(m.Tur)}: {m.Takim1.Ad} {Metinler.Skor(m)} {m.Takim2.Ad}"));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_turnuva is null || Width < O(200) || Height < O(150))
            return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var renk = TasarimRenkleri.Secili;
        int ilkTur = Math.Max(1, _turnuva.Katilimcilar.Count / 2);
        int turSayisi = (int)Math.Round(Math.Log2(ilkTur)) + 1;
        int ara = O(48), baslik = O(44);
        int sutun = Math.Min(O(480), (Width - ara * (turSayisi - 1)) / turSayisi);
        int sol = (Width - sutun * turSayisi - ara * (turSayisi - 1)) / 2;
        float aralik = (Height - baslik) / (float)ilkTur;
        int kutu = (int)Math.Min(O(132), aralik - O(10));

        // İlk tur eşit aralıklı, sonraki turlar iki besleyen maçın ortasında.
        var merkezler = Enumerable.Range(0, ilkTur).Select(i => baslik + aralik * (i + 0.5f)).ToArray();
        for (int tur = 1; tur <= turSayisi; tur++)
        {
            int x = sol + (tur - 1) * (sutun + ara);
            BasligiCiz(g, _turnuva, tur, new Rectangle(x, 0, sutun, baslik), renk);
            var sonraki = merkezler.Chunk(2).Select(c => c.Average()).ToArray();
            for (int i = 0; i < merkezler.Length; i++)
            {
                var mac = _maclar.GetValueOrDefault((tur, i + 1));
                if (tur < turSayisi)
                {
                    bool oynandi = mac?.Durum == MacDurumu.Oynandi;
                    using var kalem = new Pen(oynandi ? renk.MorUstu : renk.Cizgi, O(oynandi ? 4 : 2));
                    float ortaX = x + sutun + ara / 2f;
                    float y = merkezler[i], hedefY = sonraki[i / 2];
                    g.DrawLines(kalem, new PointF[] { new(x + sutun, y), new(ortaX, y), new(ortaX, hedefY), new(x + sutun + ara, hedefY) });
                }

                KutuCiz(g, new Rectangle(x, (int)(merkezler[i] - kutu / 2f), sutun, kutu), mac, renk);
            }

            if (tur == turSayisi)
                SampiyonuCiz(g, new Rectangle(x, baslik, sutun, (int)(merkezler[0] - kutu / 2f) - baslik), renk);
            merkezler = sonraki;
        }
    }

    private void BasligiCiz(Graphics g, ElemeTurnuvasi turnuva, int tur, Rectangle alan, TasarimRenkleri renk)
    {
        using var ornek = Tema.BaslikYazisi(10f);
        using var ad = new Font(ornek.FontFamily, O(24), GraphicsUnit.Pixel);
        using var yazi = new Font(Font.FontFamily, O(18), GraphicsUnit.Pixel);
        string metin = turnuva.TurAdi(tur);
        var satir = new Rectangle(alan.X, alan.Y, alan.Width, O(34));
        TextRenderer.DrawText(g, metin, ad, satir, renk.Metin, Bicim);
        DateTime tarih = turnuva.Maclar.Where(m => m.Tur == tur).Min(m => m.Tarih) ?? TurnuvaServisi.MacTarihi(turnuva, tur);
        int x = TextRenderer.MeasureText(g, metin, ad, Sinirsiz, Bicim).Width + O(12);
        TextRenderer.DrawText(g, $"{Metinler.Gun(tarih)} {tarih:HH:mm}", yazi,
            new Rectangle(alan.X + x, alan.Y + O(3), Math.Max(0, alan.Width - x), O(34)), renk.Metin2, Bicim);
    }

    private void KutuCiz(Graphics g, Rectangle alan, Mac? mac, TasarimRenkleri renk)
    {
        bool canli = mac?.Durum == MacDurumu.Canli;
        using (var yol = Yuvarlak(alan, O(10)))
        {
            using (var firca = new SolidBrush(renk.Yuzey))
                g.FillPath(firca, yol);
            using var kalem = new Pen(canli ? renk.Canli : renk.Cizgi, O(canli ? 4 : 1));
            g.DrawPath(kalem, yol);
        }

        int yari = alan.Height / 2;
        using (var kalem = new Pen(renk.Cizgi, O(1)))
            g.DrawLine(kalem, alan.X + O(12), alan.Y + yari, alan.Right - O(12), alan.Y + yari);
        for (int i = 0; i < 2; i++)
        {
            var satir = new Rectangle(alan.X + O(12), alan.Y + i * yari, alan.Width - O(24), yari);
            if (mac is null)
            {
                using var yazi = new Font(Font.FontFamily, Math.Min(O(22), yari * 0.5f), GraphicsUnit.Pixel);
                TextRenderer.DrawText(g, "Kazanan bekleniyor", yazi, satir, renk.Metin2, Bicim);
                continue;
            }

            var takim = i == 0 ? mac.Takim1 : mac.Takim2;
            int? skor = canli ? (i == 0 ? mac.CanliSkor.Skor1 : mac.CanliSkor.Skor2) : i == 0 ? mac.Skor1 : mac.Skor2;
            TakimCiz(g, satir, takim, skor, kazandi: mac.Kazanan?.Id == takim.Id, elendi: mac.Kazanan is { } k && k.Id != takim.Id, renk);
        }
    }

    private void TakimCiz(Graphics g, Rectangle satir, Takim takim, int? skor, bool kazandi, bool elendi, TasarimRenkleri renk)
    {
        int plaka = (int)Math.Min(O(44), satir.Height * 0.74f), plakaEni = RozetCizici.Genislik(plaka);
        RozetCizici.TakimCiz(g, takim, new RectangleF(satir.X, satir.Y + (satir.Height - plaka) / 2f, plakaEni, plaka));

        var yaziRengi = elendi ? renk.Metin2 : renk.Metin;
        int skorEni = skor is null ? 0 : (int)(satir.Height * 0.8f);
        using var ad = new Font(Font.FontFamily, Math.Min(O(30), satir.Height * 0.52f), kazandi ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        int x = satir.X + plakaEni + O(12);
        TextRenderer.DrawText(g, takim.Ad, ad, new Rectangle(x, satir.Y, Math.Max(0, satir.Right - skorEni - O(6) - x), satir.Height), yaziRengi, Bicim);
        if (skor is int deger)
        {
            SkorYazisi.Ciz(g, $"{deger}", new RectangleF(satir.Right - skorEni, satir.Y, skorEni, satir.Height),
                satir.Height * 0.95f, kazandi ? renk.MorMetin : yaziRengi, StringAlignment.Far);
        }
    }

    /// <summary>Finalin üstündeki boşluk: final bitince altın kart, öncesinde kesik çizgili boş yer.</summary>
    private void SampiyonuCiz(Graphics g, Rectangle bosluk, TasarimRenkleri renk)
    {
        int h = Math.Min(O(170), bosluk.Height - O(24));
        if (h < O(60))
            return;

        var alan = new Rectangle(bosluk.X, bosluk.Bottom - O(24) - h, bosluk.Width, h);
        var sampiyon = _turnuva!.Durum == TurnuvaDurumu.Tamamlandi ? MacServisi.Sampiyon(_turnuva) : null;
        using var yol = Yuvarlak(alan, O(12));
        using var yazi = new Font(Font.FontFamily, O(20), FontStyle.Bold, GraphicsUnit.Pixel);
        if (sampiyon is null)
        {
            using var kalem = new Pen(renk.Cizgi, O(2)) { DashStyle = DashStyle.Dash };
            g.DrawPath(kalem, yol);
            TextRenderer.DrawText(g, "Şampiyon burada", yazi, alan, renk.Metin2, Bicim | TextFormatFlags.HorizontalCenter);
            return;
        }

        using (var firca = new SolidBrush(renk.Altin))
            g.FillPath(firca, yol);
        int pay = O(20);
        TextRenderer.DrawText(g, "Şampiyon", yazi, new Rectangle(alan.X + pay, alan.Y + O(12), alan.Width - 2 * pay, O(28)), renk.AltinUzeri, Bicim);
        int plaka = Math.Min(O(84), h - O(64)), plakaEni = RozetCizici.Genislik(plaka), y = alan.Y + O(46);
        RozetCizici.TakimCiz(g, sampiyon, new RectangleF(alan.X + pay, y, plakaEni, plaka));
        int x = alan.X + pay + plakaEni + O(16);
        using var ornek = Tema.BaslikYazisi(10f);
        using var ad = new Font(ornek.FontFamily, O(32), GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, sampiyon.Ad, ad, new Rectangle(x, y, alan.Right - O(12) - x, plaka), renk.AltinUzeri,
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding
            | (TextRenderer.MeasureText(g, sampiyon.Ad, ad, Sinirsiz, Bicim).Width <= alan.Right - O(12) - x
                ? TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter
                : TextFormatFlags.Default));
    }
}

/// <summary>Sahne modunda krallığın dördüncüden sonrası: sığan satırlar, kaydırma yoktur.</summary>
internal sealed class SahneSiralamasi : CizimKontrolu
{
    private const TextFormatFlags Bicim = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
        | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

    private const int EnAzSatir = 52;

    private IReadOnlyList<KralSatiri> _satirlar = [];
    private IReadOnlyList<string> _basliklar = [];

    public void Goster(IReadOnlyList<KralSatiri> satirlar, IReadOnlyList<string> basliklar)
    {
        (_satirlar, _basliklar) = (satirlar, basliklar);
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = string.Join("; ", satirlar.Select(s => $"{s.Sira}. {s.Ad} {s.Deger}"));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int baslik = O(32), sigan = (Height - baslik) / O(EnAzSatir);
        if (_satirlar.Count == 0 || sigan < 1)
            return;

        var g = e.Graphics;
        var renk = TasarimRenkleri.Secili;
        int sayi = Math.Min(sigan, _satirlar.Count), h = Math.Min(O(64), (Height - baslik) / sigan);
        using var kucuk = new Font(Font.FontFamily, O(18), GraphicsUnit.Pixel);
        using var yazi = new Font(Font.FontFamily, O(24), GraphicsUnit.Pixel);
        using var kalin = new Font(Font.FontFamily, O(24), FontStyle.Bold, GraphicsUnit.Pixel);
        using var cizgi = new Pen(renk.Cizgi, O(1));

        // Dar alanda ad sütununa yer kalsın diye en sondaki sayılar bırakılır; asıl değer hep görünür.
        int sutun = O(118), sayiAdedi = Math.Clamp((Width - O(420)) / sutun, 1, _basliklar.Count);
        int sayilar = Width - sayiAdedi * sutun;
        for (int s = 0; s < sayiAdedi; s++)
        {
            TextRenderer.DrawText(g, _basliklar[s], kucuk, new Rectangle(sayilar + s * sutun, 0, sutun - O(12), baslik), renk.Metin2,
                Bicim | TextFormatFlags.Right);
        }

        for (int i = 0; i < sayi; i++)
        {
            var satir = _satirlar[i];
            int y = baslik + i * h, plaka = O(36), x = O(58);
            g.DrawLine(cizgi, 0, y, Width, y);
            TextRenderer.DrawText(g, $"{satir.Sira}.", yazi, new Rectangle(O(6), y, O(50), h), renk.Metin2, Bicim);
            RozetCizici.TakimCiz(g, satir.Takim, new RectangleF(x, y + (h - plaka) / 2f, RozetCizici.Genislik(plaka), plaka));
            x += RozetCizici.Genislik(plaka) + O(14);
            int ad = Math.Min(TextRenderer.MeasureText(g, satir.Ad, kalin, Sinirsiz, Bicim).Width + O(2), Math.Max(0, sayilar - x));
            TextRenderer.DrawText(g, satir.Ad, kalin, new Rectangle(x, y, ad, h), renk.Metin, Bicim);
            x += ad + O(12);
            if (satir.OyuncuId is not null && sayilar - x > O(60))
                TextRenderer.DrawText(g, satir.Takim.Ad, kucuk, new Rectangle(x, y, sayilar - x, h), renk.Metin2, Bicim);
            for (int s = 0; s < sayiAdedi; s++)
            {
                TextRenderer.DrawText(g, satir.Sutunlar[s], s == 0 ? kalin : yazi, new Rectangle(sayilar + s * sutun, y, sutun - O(12), h),
                    s == 0 ? renk.Metin : renk.Metin2, Bicim | TextFormatFlags.Right);
            }
        }
    }
}
