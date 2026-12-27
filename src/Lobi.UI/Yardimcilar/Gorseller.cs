using System.IO;
using System.Reflection;

namespace Lobi.UI.Yardimcilar;

/// <summary>Uygulamaya gömülü Lobi logosu ve simgesi (Kaynaklar klasörü).</summary>
internal static class Gorseller
{
    private static readonly Lazy<Icon> SimgeYukleyici = new(() => new Icon(Akis("lobi.ico")));
    private static readonly Lazy<Image> LogoYukleyici = new(() => Image.FromStream(Akis("lobi_256.png")));
    private static readonly Lazy<Image> KucukLogoYukleyici = new(() => Image.FromStream(Akis("lobi_128.png")));

    /// <summary>Pencere ve görev çubuğu simgesi.</summary>
    public static Icon UygulamaSimgesi => SimgeYukleyici.Value;

    /// <summary>256 piksel logo.</summary>
    public static Image Logo => LogoYukleyici.Value;

    /// <summary>128 piksel logo (açılış ekranı için).</summary>
    public static Image KucukLogo => KucukLogoYukleyici.Value;

    /// <summary>Kaynaklar klasöründen gömülen dosya.</summary>
    public static Stream Akis(string dosya) =>
        Assembly.GetExecutingAssembly().GetManifestResourceStream("Lobi.UI.Kaynaklar." + dosya)
        ?? throw new InvalidOperationException($"Gömülü kaynak bulunamadı: {dosya}");
}
