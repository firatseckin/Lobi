using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Takım plakaları: kullanıcı logo yüklediyse o, yüklemediyse takım renginde dikdörtgen üstünde kısaltma.
/// Boy hep yüksekliktir; genişlik <see cref="Genislik"/> ile 46:30 oranından çıkar. Logolar da aynı ölçüdeki
/// saydam alana sığdırılır, böylece listelerde sütunlar hizalı kalır. Resimler önbellekte tutulur.
/// </summary>
internal static class RozetCizici
{
    private const float Oran = 46f / 30f;
    private const float KoseOrani = 4f / 30f;
    private const float YaziOrani = 18f / 30f;

    private static readonly Dictionary<string, Image> Onbellek = new();

    /// <summary>Verilen yükseklikteki plakanın genişliği.</summary>
    public static int Genislik(int yukseklik) => (int)Math.Round(yukseklik * Oran);

    /// <summary>Takımın logosu ya da plakası, <see cref="Genislik"/> × <paramref name="yukseklik"/> piksel.</summary>
    public static Image TakimLogosu(Takim takim, int yukseklik = 28)
    {
        if (takim.Logo is not { Length: > 0 } logo)
            return Plaka(takim.Kisaltma, takim.RozetRengi, yukseklik);

        return OnbellektenAl($"logo|{takim.Id}|{logo.Length}|{yukseklik}", Genislik(yukseklik), yukseklik,
            (g, alan) => LogoCiz(g, logo, alan));
    }

    /// <summary>Kısaltma plakası resmi.</summary>
    public static Image Plaka(string kisaltma, string renkKodu, int yukseklik = 28) =>
        OnbellektenAl($"plaka|{kisaltma}|{renkKodu}|{yukseklik}|{Tema.KoyuMu}", Genislik(yukseklik), yukseklik,
            (g, alan) => PlakaCiz(g, alan, kisaltma, renkKodu));

    /// <summary>Oyuncunun baş harfleri, takım renginde kare karo.</summary>
    public static Image OyuncuKarosu(string basHarfler, string renkKodu, int boyut = 32) =>
        OnbellektenAl($"karo|{basHarfler}|{renkKodu}|{boyut}|{Tema.KoyuMu}", boyut, boyut,
            (g, alan) => PlakaCiz(g, alan, basHarfler, renkKodu));

    /// <summary>
    /// Takım kartının üst bandı: takım renginde zemin, solda dev kısaltma, logo yüklendiyse sağda logo. Üst köşeler
    /// kartınki gibi yuvarlaktır. Pencere boyuna göre değiştiği için önbelleğe girmez; saklamak çağırana aittir.
    /// </summary>
    public static Bitmap KartBandi(Takim takim, int genislik, int yukseklik, int kose)
    {
        var bmp = new Bitmap(genislik, yukseklik, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var renk = CizimKontrolu.Renk(takim.RozetRengi, TasarimRenkleri.Koyu.Yuzey2);
        using (var yol = CizimKontrolu.Yuvarlak(new RectangleF(0, 0, genislik, yukseklik + 2 * kose), kose))
        using (var zemin = new SolidBrush(renk))
            g.FillPath(zemin, yol);

        float pay = yukseklik * 0.15f, logoEni = takim.Logo is { Length: > 0 } ? yukseklik * 0.9f : 0;
        SkorYazisi.Ciz(g, takim.Kisaltma, new RectangleF(pay, 0, genislik - 2 * pay - logoEni, yukseklik), yukseklik * 0.8f,
            TakimRengi.UstundekiYazi(renk), StringAlignment.Near);
        if (takim.Logo is { Length: > 0 } logo)
            LogoCiz(g, logo, new RectangleF(genislik - pay - logoEni * 0.8f, yukseklik * 0.14f, logoEni * 0.8f, yukseklik * 0.72f));
        return bmp;
    }

    /// <summary>
    /// Takımı doğrudan çizer (logo ya da plaka). Resimden farklı olarak ölçeklenen çizimlerde (eleme ağacı, PDF) keskin kalır.
    /// </summary>
    public static void TakimCiz(Graphics g, Takim takim, RectangleF alan)
    {
        if (takim.Logo is { Length: > 0 } logo)
            LogoCiz(g, logo, alan);
        else
            PlakaCiz(g, alan, takim.Kisaltma, takim.RozetRengi);
    }

    /// <summary>Plakayı verilen alana çizer; yazı sığmazsa küçülür. Yazı rengi WCAG kontrastına göre seçilir.</summary>
    public static void PlakaCiz(Graphics g, RectangleF alan, string metin, string renkKodu)
    {
        var renk = CizimKontrolu.Renk(renkKodu, TasarimRenkleri.Koyu.Yuzey2);
        var durum = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        float kose = Math.Max(2f, alan.Height * KoseOrani);
        using (var yol = CizimKontrolu.Yuvarlak(alan, kose))
        using (var zemin = new SolidBrush(renk))
            g.FillPath(zemin, yol);

        using (var ic = CizimKontrolu.Yuvarlak(RectangleF.Inflate(alan, -0.5f, -0.5f), kose - 0.5f))
        using (var kalem = new Pen(TasarimRenkleri.Secili.KodCizgi))
            g.DrawPath(kalem, ic);

        float pay = alan.Height * 0.12f;
        SkorYazisi.Ciz(g, metin, RectangleF.Inflate(alan, -pay, 0), alan.Height * YaziOrani, TakimRengi.UstundekiYazi(renk));
        g.Restore(durum);
    }

    private static void LogoCiz(Graphics g, byte[] logo, RectangleF alan)
    {
        using var kaynak = ResimYardimcisi.ResimOlarak(logo)!;
        float oran = Math.Min(alan.Width / kaynak.Width, alan.Height / kaynak.Height);
        float w = kaynak.Width * oran, h = kaynak.Height * oran;
        var eski = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(kaynak, alan.X + (alan.Width - w) / 2, alan.Y + (alan.Height - h) / 2, w, h);
        g.InterpolationMode = eski;
    }

    private static Image OnbellektenAl(string anahtar, int genislik, int yukseklik, Action<Graphics, RectangleF> ciz)
    {
        if (Onbellek.TryGetValue(anahtar, out var hazir))
            return hazir;

        var bmp = new Bitmap(genislik, yukseklik, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
            ciz(g, new RectangleF(0, 0, genislik, yukseklik));

        Onbellek[anahtar] = bmp;
        return bmp;
    }
}

internal static class ResimYardimcisi
{
    /// <summary>Resmi en fazla verilen boyuta küçültüp PNG olarak byte dizisine çevirir.</summary>
    public static byte[] PngOlarak(Image resim, int enFazla = 128)
    {
        double oran = Math.Min(1.0, Math.Min((double)enFazla / resim.Width, (double)enFazla / resim.Height));
        int w = Math.Max(1, (int)(resim.Width * oran));
        int h = Math.Max(1, (int)(resim.Height * oran));

        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(resim, 0, 0, w, h);
        }

        using var akis = new MemoryStream();
        bmp.Save(akis, ImageFormat.Png);
        return akis.ToArray();
    }

    public static Image? ResimOlarak(byte[]? veri)
    {
        if (veri is not { Length: > 0 })
            return null;

        using var akis = new MemoryStream(veri);
        using var gecici = Image.FromStream(akis);
        return new Bitmap(gecici);
    }

    public static string RenkKodu(Color renk) => $"#{renk.R:X2}{renk.G:X2}{renk.B:X2}";
}
