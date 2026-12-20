using System.Text.Json;
using Lobi.Entities;

namespace Lobi.Business.YapayZeka;

/// <summary>
/// Gemini API anahtarı ve model seçimi. Kullanıcının kendi klasöründe
/// (%APPDATA%\Lobi\ayarlar.json) saklanır; proje klasöründe olmadığı için GitHub'a hiç gitmez.
/// </summary>
public sealed class YapayZekaAyarlari
{
    public const string VarsayilanModel = "gemini-3.6-flash";

    /// <summary>Ayarlar penceresinde önerilen modeller (Aralık 2026 itibarıyla Gemini API'de geçerli olanlar).</summary>
    public static readonly IReadOnlyList<string> OnerilenModeller = new[]
    {
        "gemini-3.6-flash",
        "gemini-3.8-flash",
        "gemini-3.5-flash-lite"
    };

    private static readonly JsonSerializerOptions JsonAyari = new() { WriteIndented = true };

    public string? ApiAnahtari { get; set; }

    public string Model { get; set; } = VarsayilanModel;

    public static string VarsayilanDosyaYolu =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lobi", "ayarlar.json");

    public bool AnahtarVar => !string.IsNullOrWhiteSpace(ApiAnahtari);

    /// <summary>Ayarları dosyadan okur; dosya yoksa ya da bozuksa varsayılan ayarlar döner.</summary>
    public static YapayZekaAyarlari Yukle(string? dosyaYolu = null)
    {
        string yol = dosyaYolu ?? VarsayilanDosyaYolu;
        try
        {
            if (File.Exists(yol))
            {
                var ayarlar = JsonSerializer.Deserialize<YapayZekaAyarlari>(File.ReadAllText(yol));
                if (ayarlar is not null)
                {
                    if (string.IsNullOrWhiteSpace(ayarlar.Model))
                        ayarlar.Model = VarsayilanModel;
                    return ayarlar;
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // Okunamayan ayar dosyası uygulamayı durdurmaz; kullanıcı anahtarı yeniden girer.
        }

        return new YapayZekaAyarlari();
    }

    public void Kaydet(string? dosyaYolu = null)
    {
        string yol = dosyaYolu ?? VarsayilanDosyaYolu;
        Directory.CreateDirectory(Path.GetDirectoryName(yol)!);

        ApiAnahtari = string.IsNullOrWhiteSpace(ApiAnahtari) ? null : ApiAnahtari.Trim();
        Model = string.IsNullOrWhiteSpace(Model) ? VarsayilanModel : Model.Trim();
        File.WriteAllText(yol, JsonSerializer.Serialize(this, JsonAyari));
    }

    /// <summary>Ayarlara göre yapay zekâ servisini oluşturur; anahtar yoksa kullanıcıyı uyarır.</summary>
    public IYapayZekaServisi ServisOlustur() =>
        AnahtarVar
            ? new GeminiServisi(ApiAnahtari!, Model)
            : throw new DogrulamaHatasi("Gemini API anahtarı ayarlanmamış. AI Spiker ekranındaki Ayarlar düğmesinden ekleyin.");
}
