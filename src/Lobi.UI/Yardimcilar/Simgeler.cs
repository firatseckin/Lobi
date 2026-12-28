using System.IO;
using System.Text;
using DevExpress.Utils.Svg;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Uygulamanın tek renkli çizgi simgeleri: Kaynaklar/ikonlar klasöründeki Lucide dosyaları (ISC lisansı).
/// Sabitler en çok kullanılan simgelerin adlarıdır.
/// </summary>
internal static class Simgeler
{
    public const string Ekle = "plus";
    public const string Duzenle = "pencil";
    public const string Sil = "trash-2";
    public const string Yenile = "refresh-cw";
    public const string Onayla = "check";
    public const string Takvim = "calendar-days";
    public const string Mikrofon = "mic";
    public const string Pdf = "file-text";
    public const string Yazdir = "printer";
    public const string Profil = "id-card";
    public const string Takim = "shield";
    public const string YapayZeka = "sparkles";

    /// <summary>
    /// Simgeyi verilen renkte getirir. DevExpress "currentColor" tanımadığı için renk çizime yazılır; tema
    /// değişince simge yeniden istenmelidir.
    /// </summary>
    /// <param name="ad">Uzantısız dosya adı, örn. "trophy".</param>
    public static SvgImage Cizgi(string ad, Color renk)
    {
        using var okuyucu = new StreamReader(Gorseller.Akis($"ikonlar.{ad}.svg"));
        string svg = okuyucu.ReadToEnd().Replace("#B8AFC8", ColorTranslator.ToHtml(Color.FromArgb(renk.R, renk.G, renk.B)));
        using var akis = new MemoryStream(Encoding.UTF8.GetBytes(svg));
        return SvgImage.FromStream(akis);
    }

    /// <summary>Simgenin marka morundaki hali: iki temada da okunur, tema değişince yenilenmesi gerekmez.</summary>
    public static SvgImage Getir(string ad) => Cizgi(ad, MarkaRenkleri.Mor);
}
