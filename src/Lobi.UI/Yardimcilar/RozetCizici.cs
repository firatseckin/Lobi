using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Takım logoları: kullanıcı logo yüklediyse o, yüklemediyse kısaltma ve renkten çizilen yuvarlak rozet.
/// Aynı rozet tekrar tekrar çizilmesin diye sonuçlar önbellekte tutulur.
/// </summary>
internal static class RozetCizici
{
    private static readonly Dictionary<string, Image> Onbellek = new();

    public static Image TakimLogosu(Takim takim, int boyut = 64)
    {
        if (takim.Logo is { Length: > 0 } logo)
        {
            var anahtar = $"logo|{takim.Id}|{logo.Length}|{boyut}";
            if (!Onbellek.TryGetValue(anahtar, out var resim))
            {
                using var kaynak = ResimYardimcisi.ResimOlarak(logo)!;
                resim = Olcekle(kaynak, boyut);
                Onbellek[anahtar] = resim;
            }

            return resim;
        }

        return Ciz(takim.Kisaltma, takim.RozetRengi, boyut);
    }

    public static Image Ciz(string kisaltma, string renkKodu, int boyut = 64)
    {
        var anahtar = $"rozet|{kisaltma}|{renkKodu}|{boyut}";
        if (Onbellek.TryGetValue(anahtar, out var hazir))
            return hazir;

        var renk = ColorTranslator.FromHtml(renkKodu);
        var bmp = new Bitmap(boyut, boyut, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            using var zemin = new SolidBrush(renk);
            g.FillEllipse(zemin, 1, 1, boyut - 3, boyut - 3);

            // Açık renkli rozette koyu, koyu renkli rozette beyaz yazı.
            double parlaklik = 0.299 * renk.R + 0.587 * renk.G + 0.114 * renk.B;
            using var yazi = new SolidBrush(parlaklik > 160 ? Color.FromArgb(30, 30, 30) : Color.White);

            float punto = kisaltma.Length switch
            {
                <= 2 => boyut * 0.38f,
                3 => boyut * 0.30f,
                _ => boyut * 0.23f
            };
            using var font = new Font("Segoe UI", punto, FontStyle.Bold, GraphicsUnit.Pixel);
            using var bicim = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(kisaltma, font, yazi, new RectangleF(0, 1, boyut, boyut), bicim);
        }

        Onbellek[anahtar] = bmp;
        return bmp;
    }

    private static Image Olcekle(Image kaynak, int boyut)
    {
        var bmp = new Bitmap(boyut, boyut, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        double oran = Math.Min((double)boyut / kaynak.Width, (double)boyut / kaynak.Height);
        int w = (int)(kaynak.Width * oran), h = (int)(kaynak.Height * oran);
        g.DrawImage(kaynak, (boyut - w) / 2, (boyut - h) / 2, w, h);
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
