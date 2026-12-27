using DevExpress.LookAndFeel;
using DevExpress.Skins;
using DevExpress.Utils.Frames;
using DevExpress.Utils.Svg;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Uygulamanın teması: DevExpress WXI görünümünün üstüne tasarım dilinin renklerinden kurulan iki palet
/// ("Lobi Koyu" ve "Lobi Açık"). Paletler WXI'nin kendi paletleri gibi listelenir ve seçilir.
/// </summary>
internal static class Tema
{
    public const string KoyuPalet = "Lobi Koyu";
    public const string AcikPalet = "Lobi Açık";

    private const string Gorunum = "WXI";
    private const string GovdeYazisi = "Segoe UI Variable Text"; // Windows 10'da yoktur

    /// <summary>Paletleri ekler, gövde yazısını ayarlar ve koyu temayı açar. Pencere açılmadan önce bir kez çağrılır.</summary>
    public static void Hazirla()
    {
        if (YaziTipiVar(GovdeYazisi))
            WindowsFormsSettings.DefaultFont = new Font(GovdeYazisi, WindowsFormsSettings.DefaultFont.SizeInPoints);

        Localizer.Active = new TurkceDugmeler();
        UserLookAndFeel.Default.SetSkinStyle(Gorunum);
        PaletEkle(KoyuPalet, KoyuRenkler());
        PaletEkle(AcikPalet, AcikRenkler());
        Uygula(koyu: true);
    }

    public static void Uygula(bool koyu) =>
        UserLookAndFeel.Default.SetSkinStyle(Gorunum, koyu ? KoyuPalet : AcikPalet);

    /// <summary>Seçili tema (Lobi paletleri dışında bir DevExpress teması da olabilir) koyu mu?</summary>
    public static bool KoyuMu => FrameHelper.IsDarkSkin(UserLookAndFeel.Default);

    /// <summary>Başlık yazısı: Segoe UI Variable Display Semibold, yoksa Segoe UI Semibold.</summary>
    public static Font BaslikYazisi(float punto) =>
        new(YaziTipiVar("Segoe UI Variable Display Semib") ? "Segoe UI Variable Display Semib" : "Segoe UI Semibold", punto);

    /// <summary>İleti pencerelerinin düğmeleri; DevExpress'in Türkçe metinleri pakette gelmez.</summary>
    private sealed class TurkceDugmeler : Localizer
    {
        public override string GetLocalizedString(StringId id) => id switch
        {
            StringId.XtraMessageBoxOkButtonText => "Tamam",
            StringId.XtraMessageBoxYesButtonText => "Evet",
            StringId.XtraMessageBoxNoButtonText => "Hayır",
            StringId.XtraMessageBoxCancelButtonText => "İptal",
            _ => base.GetLocalizedString(id)
        };
    }

    private static bool YaziTipiVar(string ad)
    {
        using var yazi = new Font(ad, 10f);
        return yazi.Name == ad;
    }

    private static void PaletEkle(string ad, (string Ad, Color Renk)[] renkler)
    {
        var paletler = CommonSkins.GetSkin(UserLookAndFeel.Default).CustomSvgPalettes;
        if (paletler[ad] is not null)
            return;

        var palet = new SvgPalette();
        foreach (var (renkAdi, renk) in renkler)
            palet.Colors.Add(new SvgColor(renkAdi, renk));
        paletler.Add(new SvgPaletteKey(paletler.Count, ad), palet);
    }

    // Renk adları WXI'nin kendi paletindeki adlardır; eksik kalan renk WXI'nin açık varsayılanına düşer.
    private static (string, Color)[] KoyuRenkler()
    {
        var r = TasarimRenkleri.Koyu;
        return Palet(r,
            ara: Color.FromArgb(0x1C, 0x18, 0x25), basili: Color.FromArgb(0x39, 0x33, 0x48),
            pasif: Color.FromArgb(0x7A, 0x71, 0x8C), belirginCizgi: Color.FromArgb(0x6B, 0x62, 0x80),
            inceCizgi: Color.FromArgb(0x33, 0x2D, 0x42), morBasili: Color.FromArgb(0x5A, 0x38, 0xD6),
            kirmizi: r.CanliMetin, mavi: Color.FromArgb(0x7F, 0xB2, 0xFF), sari: r.Altin);
    }

    private static (string, Color)[] AcikRenkler()
    {
        var r = TasarimRenkleri.Acik;
        return Palet(r,
            ara: Color.FromArgb(0xF9, 0xF7, 0xFC), basili: Color.FromArgb(0xDA, 0xD2, 0xE9),
            pasif: Color.FromArgb(0x9A, 0x90, 0xAC), belirginCizgi: Color.FromArgb(0x9A, 0x90, 0xAC),
            inceCizgi: Color.FromArgb(0xE0, 0xD9, 0xEC), morBasili: Color.FromArgb(0x47, 0x26, 0xB8),
            kirmizi: r.Canli, mavi: Color.FromArgb(0x2A, 0x6F, 0xD6), sari: Color.FromArgb(0xC9, 0x86, 0x00));
    }

    private static (string, Color)[] Palet(TasarimRenkleri r, Color ara, Color basili, Color pasif, Color belirginCizgi,
        Color inceCizgi, Color morBasili, Color kirmizi, Color mavi, Color sari) =>
    [
        ("Background 200", r.Yuzey),
        ("Background 100", ara),
        ("Background 0", r.Zemin),
        ("Background -100", r.Yuzey2),
        ("Background -200", basili),
        ("Foreground 100", r.Metin),
        ("Foreground 50", r.Metin2),
        ("Foreground 25", pasif),
        ("Edit Background 0", r.Yuzey),
        ("Edit Background -50", ara),
        ("Edit Background -100", r.MorZemin),
        ("Edit Background -200", AgacRenkleri.Karistir(r.MorZemin, r.Mor, 0.18f)),
        ("Edit Background -300", r.Yuzey2),
        ("Edit Foreground 100", r.Metin),
        ("Edit Foreground 50", r.Metin2),
        ("Edit Foreground 25", pasif),
        ("Line 100", belirginCizgi),
        ("Line 50", r.Cizgi),
        ("Line 25", inceCizgi),
        ("Line Gradient 100", belirginCizgi), // düğme ve alan kenarları; WXI'de alt kenarı koyulaşan geçiştir
        ("Line Gradient 50", r.Cizgi),
        ("Primary Background 100", r.MorMetin),
        ("Primary Background 0", r.Mor),
        ("Primary Background -100", r.MorUstu),
        ("Primary Background -200", morBasili),
        ("Primary Foreground 100", r.MorUzeri),
        ("Primary Foreground 25", r.MorMetin),
        ("Secondary Background 0", r.Zemin),
        ("Secondary Background -100", r.Yuzey2),
        ("Secondary Background -200", basili),
        ("Secondary Foreground 100", r.Metin),
        ("Secondary Foreground 25", pasif),
        ("Red", kirmizi),
        ("Green", r.Olumlu),
        ("Blue", mavi),
        ("Yellow", sari),
        ("Purple", r.MorMetin),
        ("Black", r.Metin),
        ("Gray", r.Metin2),
        ("White", r.Yuzey)
    ];
}
