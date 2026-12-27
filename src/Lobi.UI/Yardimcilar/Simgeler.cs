using System.IO;
using System.Text;
using DevExpress.Images;
using DevExpress.Utils.Svg;

namespace Lobi.UI.Yardimcilar;

/// <summary>DevExpress'in hazır SVG simge kütüphanesinden simge getirir.</summary>
internal static class Simgeler
{
    public const string Ekle = "icon builder/actions_add.svg";
    public const string Duzenle = "icon builder/actions_edit.svg";
    public const string Sil = "icon builder/actions_trash.svg";
    public const string Yenile = "icon builder/actions_refresh.svg";
    public const string Onayla = "icon builder/actions_check.svg";
    public const string Takvim = "icon builder/actions_calendar.svg";
    public const string Mikrofon = "icon builder/electronics_microphone.svg";
    public const string Pdf = "export/exporttopdf.svg";
    public const string Yazdir = "icon builder/actions_print.svg";
    public const string Rapor = "business objects/bo_report.svg";
    public const string Profil = "outlook inspired/employeeprofile.svg";
    public const string Takim = "outlook inspired/employees.svg";
    public const string YapayZeka = "miscellaneous/ai.svg";
    public const string Karsilastir = "dashboards/cards.svg";

    /// <summary>
    /// Kaynaklar/ikonlar klasöründeki tek renkli çizgi simge (Lucide, ISC lisansı). DevExpress "currentColor"
    /// tanımadığı için renk çizime yazılır; tema değişince simge yeniden istenmelidir.
    /// </summary>
    /// <param name="ad">Uzantısız dosya adı, örn. "trophy".</param>
    public static SvgImage Cizgi(string ad, Color renk)
    {
        using var okuyucu = new StreamReader(Gorseller.Akis($"ikonlar.{ad}.svg"));
        string svg = okuyucu.ReadToEnd().Replace("#B8AFC8", ColorTranslator.ToHtml(Color.FromArgb(renk.R, renk.G, renk.B)));
        using var akis = new MemoryStream(Encoding.UTF8.GetBytes(svg));
        return SvgImage.FromStream(akis);
    }

    /// <summary>Simgeyi getirir; bulunamazsa null döner (buton simgesiz görünür).</summary>
    public static SvgImage? Getir(string yol)
    {
        try
        {
            return ImageResourceCache.Default.GetSvgImage("svgimages/" + yol)
                ?? ImageResourceCache.Default.GetSvgImage("svgimages/" + yol.Replace(" ", "%20"));
        }
        catch (Exception)
        {
            return null;
        }
    }
}
