using DevExpress.Utils;
using DevExpress.Utils.Drawing;
using DevExpress.XtraBars.Navigation;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Ana menünün çizimi: grup adı küçük ve soluk, öğeler çizgi simgeli, seçili öğe mor zeminli yuvarlak köşeli.
/// </summary>
internal static class MenuCizici
{
    private static readonly Font OgeYazisi = new("Segoe UI", 10.5f);
    private static readonly Font SeciliYazi = new("Segoe UI Semibold", 10.5f);
    private static readonly Font GrupYazisi = new("Segoe UI", 9f);

    /// <param name="sayi">Öğenin sağındaki rozette yazan sayı (bekleyen başvuru); 0 ise rozet yoktur.</param>
    public static void Ciz(CustomDrawElementEventArgs e, bool secili, float olcek, int sayi = 0)
    {
        int O(float piksel) => (int)Math.Round(piksel * olcek);

        var renk = TasarimRenkleri.Secili;
        var alan = e.ObjectInfo.HeaderBounds;
        e.Handled = true;

        if (e.Element.Style == ElementStyle.Group)
        {
            var yaziAlani = new Rectangle(alan.X + O(18), alan.Y, alan.Width - O(24), alan.Height - O(3));
            Yaz(e.Cache, e.Element.Text, GrupYazisi, renk.Metin2, yaziAlani, VertAlignment.Bottom);
            return;
        }

        var kutu = new Rectangle(alan.X + O(8), alan.Y, alan.Width - O(16), alan.Height - O(1));
        bool uzerinde = (e.ObjectInfo.State & (ObjectState.Hot | ObjectState.Pressed)) != 0;
        if (secili || uzerinde)
        {
            using var yol = CizimKontrolu.Yuvarlak(kutu, O(6));
            e.Cache.FillPath(e.Cache.GetSolidBrush(secili ? renk.MorZemin : renk.Yuzey2), yol);
        }

        int simge = O(18);
        var simgeAlani = new Rectangle(kutu.X + O(10), kutu.Y + (kutu.Height - simge) / 2, simge, simge);
        if (e.Element.ImageOptions.SvgImage is { } svg)
            e.Cache.DrawSvgImage(svg, simgeAlani, null);

        var metin = new Rectangle(simgeAlani.Right + O(12), kutu.Y, kutu.Right - simgeAlani.Right - O(20), kutu.Height);
        Yaz(e.Cache, e.Element.Text, secili ? SeciliYazi : OgeYazisi, renk.Metin, metin, VertAlignment.Center);

        if (sayi <= 0)
            return;
        string yazi = sayi > 99 ? "99+" : sayi.ToString();
        int genislik = O(yazi.Length == 1 ? 20 : 14 + 7 * yazi.Length), yukseklik = O(20);
        var rozet = new Rectangle(kutu.Right - O(8) - genislik, kutu.Y + (kutu.Height - yukseklik) / 2, genislik, yukseklik);
        using var daire = CizimKontrolu.Yuvarlak(rozet, yukseklik / 2f);
        e.Cache.FillPath(e.Cache.GetSolidBrush(renk.Mor), daire);
        Yaz(e.Cache, yazi, GrupYazisi, renk.MorUzeri, rozet, VertAlignment.Center, StringAlignment.Center);
    }

    private static void Yaz(GraphicsCache cache, string metin, Font yazi, Color renk, Rectangle alan, VertAlignment dikey,
        StringAlignment yatay = StringAlignment.Near)
    {
        using var bicim = new StringFormat
        {
            Alignment = yatay,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter,
            LineAlignment = dikey == VertAlignment.Bottom ? StringAlignment.Far : StringAlignment.Center
        };
        cache.DrawString(metin, yazi, cache.GetSolidBrush(renk), alan, bicim);
    }
}
