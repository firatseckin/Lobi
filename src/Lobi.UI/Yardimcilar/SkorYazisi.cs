using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Skor ve takım kodu yazısı: uygulamaya gömülü "Archivo Skor" (Archivo, dar ve kalın; SIL OFL lisansı).
/// Bilgisayara kurulmadığı için yalnızca GDI+ ile çizilir; DevExpress etiketlerine ya da TextRenderer'a
/// bu yazı tipi verilmez, yazı <see cref="Ciz"/> ile çizilir.
/// </summary>
internal static class SkorYazisi
{
    private static readonly PrivateFontCollection Koleksiyon = new();
    private static readonly Lazy<FontFamily> AileYukleyici = new(Yukle);
    private static readonly Lazy<(float Ust, float Yukseklik)> BuyukHarf = new(BuyukHarfiOlc);

    public static FontFamily Aile => AileYukleyici.Value;

    /// <summary>
    /// Metni alanın ortasına (ya da soluna/sağına) çizer; sığmazsa küçültür. Dikeyde büyük harf yüksekliğine göre
    /// ortalanır, böylece Ç ve Ş'nin kuyruğu yazıyı kaydırmaz.
    /// </summary>
    /// <param name="piksel">Yazı boyu (em), <paramref name="g"/>'nin birimiyle.</param>
    public static void Ciz(Graphics g, string metin, RectangleF alan, float piksel, Color renk,
        StringAlignment yatay = StringAlignment.Center)
    {
        if (string.IsNullOrEmpty(metin) || alan.Width <= 0 || alan.Height <= 0)
            return;

        using var yol = Yol(metin, piksel);
        var sinir = yol.GetBounds();
        if (sinir.Width <= 0)
            return;

        float oran = Math.Min(1f, alan.Width / sinir.Width);
        float genislik = sinir.Width * oran;
        float x = yatay switch
        {
            StringAlignment.Near => alan.X,
            StringAlignment.Far => alan.Right - genislik,
            _ => alan.X + (alan.Width - genislik) / 2
        };
        float harf = BuyukHarf.Value.Yukseklik * piksel * oran;
        float y = alan.Y + (alan.Height - harf) / 2;

        using var donusum = new Matrix();
        donusum.Translate(x, y);
        donusum.Scale(oran, oran);
        donusum.Translate(-sinir.X, -BuyukHarf.Value.Ust * piksel);
        yol.Transform(donusum);

        var durum = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var firca = new SolidBrush(renk);
        g.FillPath(firca, yol);
        g.Restore(durum);
    }

    /// <summary>Metnin verilen boydaki genişliği.</summary>
    public static float Genislik(string metin, float piksel)
    {
        using var yol = Yol(metin, piksel);
        return yol.GetBounds().Width;
    }

    private static GraphicsPath Yol(string metin, float piksel)
    {
        var yol = new GraphicsPath();
        yol.AddString(metin, Aile, (int)FontStyle.Regular, piksel, PointF.Empty, StringFormat.GenericTypographic);
        return yol;
    }

    private static (float, float) BuyukHarfiOlc()
    {
        using var yol = Yol("H", 1000);
        var sinir = yol.GetBounds();
        return (sinir.Y / 1000, sinir.Height / 1000);
    }

    private static FontFamily Yukle()
    {
        using var akis = Gorseller.Akis("ArchivoSkor.ttf");
        var veri = new byte[akis.Length];
        akis.ReadExactly(veri);

        // GDI+ yazıyı bu bellekten okumaya devam eder; bilerek serbest bırakılmaz.
        var bellek = Marshal.AllocCoTaskMem(veri.Length);
        Marshal.Copy(veri, 0, bellek, veri.Length);
        Koleksiyon.AddMemoryFont(bellek, veri.Length);
        return Koleksiyon.Families[0];
    }
}
