using System.Runtime.InteropServices;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using Lobi.Business.Servisler;

namespace Lobi.UI.Yardimcilar;

/// <summary>Yerleşimini kendi yapan ekranların ortak etiket ve düğmeleri.</summary>
internal static class EkranOgeleri
{
    /// <summary>Yeri ekranın yerleşimiyle verilen, tek satırlık, dikeyde ortalı etiket.</summary>
    public static LabelControl Etiket(string yazi = "")
    {
        var etiket = new LabelControl { Text = yazi, AutoSizeMode = LabelAutoSizeMode.None, AutoEllipsis = true, UseMnemonic = false };
        etiket.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        return etiket;
    }

    /// <summary>Yeri dışarıdan verilen, birden çok satıra bölünen etiket.</summary>
    public static LabelControl Paragraf(string yazi = "")
    {
        var etiket = Etiket(yazi);
        etiket.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        etiket.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        return etiket;
    }

    /// <summary>Bölüm ve kart başlığı.</summary>
    public static LabelControl Baslik(string yazi, float punto = 13.5f)
    {
        var etiket = Etiket(yazi);
        etiket.Appearance.Font = Tema.BaslikYazisi(punto);
        return etiket;
    }

    /// <summary>Hataları <see cref="Islem.Guvenli"/> ile gösteren düğme.</summary>
    public static SimpleButton Dugme(Control sahip, string yazi, Action islem)
    {
        var dugme = new SimpleButton { Text = yazi };
        dugme.ImageOptions.SvgImageSize = new Size(18, 18);
        dugme.ImageOptions.SvgImageColorizationMode = SvgImageColorizationMode.None; // beyaz simge, paletin "beyazına" çevrilmesin
        dugme.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter; // simge kenarda değil yazının yanında
        dugme.ImageOptions.ImageToTextIndent = 6;
        dugme.Click += (_, _) => Islem.Guvenli(sahip, islem);
        return dugme;
    }

    /// <summary>Düğmeyi ana (mor) ya da ikincil görünüme geçirir; tema değişince yeniden çağrılmalıdır.</summary>
    /// <param name="simge">Çizgi simgenin adı; null ise simgesizdir.</param>
    public static void Boya(SimpleButton dugme, string? simge, bool ana = false)
    {
        var renk = TasarimRenkleri.Secili;
        ana &= dugme.Enabled; // basılamayan düğme öne çıkmaz
        dugme.Appearance.BackColor = ana ? DXSkinColors.FillColors.Primary : Color.Empty;
        dugme.Appearance.ForeColor = ana ? renk.MorUzeri : Color.Empty;
        dugme.ImageOptions.SvgImage = simge is null
            ? null
            : Simgeler.Cizgi(simge, ana ? renk.MorUzeri : dugme.Enabled ? renk.Metin : renk.Metin2);
    }

    /// <summary>Tasarımdaki 14 piksellik gövde yazısı; DevExpress'in varsayılanı 11 pikseldir.</summary>
    public static Font GovdeYazisi() => new(WindowsFormsSettings.DefaultFont.FontFamily, 10.2f);

    public static int Genislik(SimpleButton dugme) =>
        Math.Max(dugme.LogicalToDeviceUnits(96), dugme.CalcBestSize().Width + dugme.LogicalToDeviceUnits(16));
}

/// <summary>Metinlerin uygulama dışına çıktığı yer: pano ve WhatsApp.</summary>
internal static class Paylas
{
    /// <summary>Adresi varsayılan tarayıcıda açar; ekran denemelerinde tarayıcı açılmasın diye değiştirilebilir.</summary>
    internal static Action<string> AdresAc { get; set; } = adres =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(adres) { UseShellExecute = true });

    /// <summary>WhatsApp'ı metin hazır yazılmış olarak açar; kime gönderileceğini kullanıcı seçer.</summary>
    public static void WhatsApp(string metin) => AdresAc(AiDuyuruServisi.WhatsAppBaglantisi(metin));

    public static void Kopyala(string metin)
    {
        try
        {
            // Panoyu o an başka bir program tutuyorsa kısa süre yeniden denenir.
            Clipboard.SetDataObject(metin.ReplaceLineEndings(Environment.NewLine), copy: true, retryTimes: 5, retryDelay: 60);
        }
        catch (ExternalException)
        {
            throw new Lobi.Entities.DogrulamaHatasi("Pano şu an başka bir program tarafından kullanılıyor. Birkaç saniye sonra yeniden deneyin.");
        }
    }
}
