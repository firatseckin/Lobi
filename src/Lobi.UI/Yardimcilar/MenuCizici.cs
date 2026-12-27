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

    public static void Ciz(CustomDrawElementEventArgs e, bool secili, float olcek)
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
    }

    private static void Yaz(GraphicsCache cache, string metin, Font yazi, Color renk, Rectangle alan, VertAlignment dikey)
    {
        using var bicim = new StringFormat
        {
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter,
            LineAlignment = dikey == VertAlignment.Bottom ? StringAlignment.Far : StringAlignment.Center
        };
        cache.DrawString(metin, yazi, cache.GetSolidBrush(renk), alan, bicim);
    }
}
