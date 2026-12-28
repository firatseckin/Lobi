using DevExpress.LookAndFeel;
using DevExpress.Skins;
using DevExpress.Utils.Frames;
using DevExpress.Utils.Svg;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid.Localization;
using Lobi.Business;
using Lobi.Business.YapayZeka;
using Lobi.Entities;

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

    /// <summary>
    /// Paletleri ekler, gövde yazısını ayarlar ve son seçilen temayı (yoksa koyuyu) açar. Pencere açılmadan önce bir kez çağrılır.
    /// </summary>
    public static void Hazirla()
    {
        if (YaziTipiVar(GovdeYazisi))
            WindowsFormsSettings.DefaultFont = new Font(GovdeYazisi, WindowsFormsSettings.DefaultFont.SizeInPoints);

        Localizer.Active = new TurkceDugmeler();
        GridLocalizer.Active = new TurkceTablo();
        UserLookAndFeel.Default.SetSkinStyle(Gorunum);
        PaletEkle(KoyuPalet, KoyuRenkler());
        PaletEkle(AcikPalet, AcikRenkler());
        Uygula(koyu: true);
        // Kayıtlı görünüm bu sürümde yoksa koyu tema kalır.
        if (GorunumAyari.Yukle() is { } kayitli && SkinManager.Default.Skins[kayitli.Gorunum] is not null)
            Uygula(kayitli.Gorunum, kayitli.Palet);
    }

    public static void Uygula(bool koyu) => Uygula(Gorunum, koyu ? KoyuPalet : AcikPalet);

    /// <summary>Kullanıcının seçtiği Lobi temasını uygular ve sonraki açılış için kaydeder.</summary>
    public static void Sec(bool koyu) => Sec(Gorunum, koyu ? KoyuPalet : AcikPalet);

    /// <summary>Kullanıcının seçtiği görünümü ve paleti uygular ve sonraki açılış için kaydeder.</summary>
    /// <param name="palet">null ise görünümün varsayılan paleti.</param>
    public static void Sec(string gorunum, string? palet)
    {
        Uygula(gorunum, palet);
        if (!new GorunumAyari(gorunum, palet).Kaydet())
        {
            throw new DogrulamaHatasi(
                "Tema değişti ama ayar dosyasına yazılamadığı için sonraki açılışta hatırlanmayacak.\n\n" + YapayZekaAyarlari.VarsayilanDosyaYolu);
        }
    }

    private static void Uygula(string gorunum, string? palet)
    {
        if (string.IsNullOrEmpty(palet))
            UserLookAndFeel.Default.SetSkinStyle(gorunum);
        else
            UserLookAndFeel.Default.SetSkinStyle(gorunum, palet);
    }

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

    /// <summary>Tabloların arama kutusu, sütun menüsü ve süzgeç metinleri.</summary>
    private sealed class TurkceTablo : GridLocalizer
    {
        public override string GetLocalizedString(GridStringId id) => id switch
        {
            GridStringId.FindControlFindButton => "Ara",
            GridStringId.FindControlClearButton => "Temizle",
            GridStringId.FindControlNextButton => "Sonraki",
            GridStringId.FindControlPrevButton => "Önceki",
            GridStringId.FindNullPrompt => "Ara...",
            GridStringId.MenuColumnSortAscending => "Artan sırala",
            GridStringId.MenuColumnSortDescending => "Azalan sırala",
            GridStringId.MenuColumnClearSorting => "Sıralamayı kaldır",
            GridStringId.MenuColumnClearAllSorting => "Bütün sıralamaları kaldır",
            GridStringId.MenuColumnGroup => "Bu sütuna göre grupla",
            GridStringId.MenuColumnUnGroup => "Gruplamayı kaldır",
            GridStringId.MenuColumnRemoveColumn => "Sütunu gizle",
            GridStringId.MenuColumnShowColumn => "Sütunu göster",
            GridStringId.MenuColumnColumnCustomization => "Sütun seç",
            GridStringId.MenuColumnBestFit => "Genişliği sığdır",
            GridStringId.MenuColumnBestFitAllColumns => "Bütün sütunları sığdır",
            GridStringId.MenuColumnFilterEditor => "Süzgeç düzenle",
            GridStringId.MenuColumnClearFilter => "Süzgeci kaldır",
            GridStringId.MenuColumnFindFilterShow => "Arama kutusunu göster",
            GridStringId.MenuColumnFindFilterHide => "Arama kutusunu gizle",
            GridStringId.MenuColumnAutoFilterRowShow => "Süzgeç satırını göster",
            GridStringId.MenuColumnAutoFilterRowHide => "Süzgeç satırını gizle",
            GridStringId.MenuColumnConditionalFormatting => "Koşullu biçimlendirme",
            GridStringId.MenuGroupPanelShow => "Gruplama alanını göster",
            GridStringId.MenuGroupPanelHide => "Gruplama alanını gizle",
            GridStringId.MenuGroupPanelFullExpand => "Hepsini aç",
            GridStringId.MenuGroupPanelFullCollapse => "Hepsini kapat",
            GridStringId.MenuGroupPanelClearGrouping => "Gruplamaları kaldır",
            GridStringId.MenuGroupRowExpand => "Aç",
            GridStringId.MenuGroupRowCollapse => "Kapat",
            GridStringId.FilterPanelCustomizeButton => "Süzgeç düzenle",
            GridStringId.PopupFilterAll => "(Hepsi)",
            GridStringId.PopupFilterCustom => "(Özel)",
            GridStringId.PopupFilterBlanks => "(Boş)",
            GridStringId.PopupFilterNonBlanks => "(Boş olmayan)",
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
