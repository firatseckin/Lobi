using DevExpress.LookAndFeel;
using DevExpress.Skins;

namespace Lobi.UI.Yardimcilar;

/// <summary>Eleme ağacının renkleri: ekranda temadan, PDF'te beyaz kâğıda uygun sabit renkler.</summary>
public sealed record AgacRenkleri(Color Zemin, Color Kutu, Color Cerceve, Color Yazi, Color SolukYazi, Color Vurgu, Color Cizgi, Color Altin)
{
    /// <summary>Seçili DevExpress temasına (koyu ya da açık) göre renkler.</summary>
    public static AgacRenkleri Temadan()
    {
        var skin = CommonSkins.GetSkin(UserLookAndFeel.Default);
        Color zemin = skin.Colors.GetColor(CommonColors.Control);
        Color yazi = skin.Colors.GetColor(CommonColors.ControlText);
        bool koyu = zemin.GetBrightness() < 0.5f;
        Color kutu = Karistir(zemin, koyu ? Color.White : Color.Black, koyu ? 0.07f : 0.04f);
        return new AgacRenkleri(zemin, kutu, Karistir(kutu, yazi, 0.18f), yazi, Karistir(yazi, zemin, 0.45f),
            MarkaRenkleri.Mor, Karistir(zemin, yazi, 0.30f), MarkaRenkleri.Altin);
    }

    /// <summary>Beyaz kâğıt için (PDF rapor).</summary>
    public static AgacRenkleri Baski { get; } = new(
        Color.White, Color.FromArgb(246, 246, 250), Color.FromArgb(206, 206, 218), Color.FromArgb(30, 30, 40),
        Color.FromArgb(135, 135, 150), MarkaRenkleri.Mor, Color.FromArgb(180, 180, 195), Color.FromArgb(214, 150, 0));

    public static Color Karistir(Color a, Color b, float oran) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * oran),
        (int)(a.G + (b.G - a.G) * oran),
        (int)(a.B + (b.B - a.B) * oran));
}
