using System.Text.Json;
using System.Text.Json.Nodes;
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

    public string? ApiAnahtari { get; set; }

    public string Model { get; set; } = VarsayilanModel;

    private static string? _geciciDosyaYolu;

    public static string VarsayilanDosyaYolu =>
        _geciciDosyaYolu ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lobi", "ayarlar.json");

    /// <summary>
    /// Dönen nesne kapatılana kadar <see cref="VarsayilanDosyaYolu"/> verilen yolu döndürür (testler için).
    /// Geçersiz kılma tüm uygulamayı etkiler; iç içe kullanılırsa ters sırayla kapatılmalıdır.
    /// </summary>
    public static IDisposable Gecici(string dosyaYolu)
    {
        var onceki = _geciciDosyaYolu;
        _geciciDosyaYolu = dosyaYolu;
        return new Kapsam(() => _geciciDosyaYolu = onceki);
    }

    private sealed class Kapsam(Action geriAl) : IDisposable
    {
        private Action? _geriAl = geriAl;

        public void Dispose()
        {
            _geriAl?.Invoke();
            _geriAl = null;
        }
    }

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

    /// <summary>Anahtarı ve modeli yazar; dosyadaki öteki ayarlar (tema) korunur. Bozuk dosyanın yerine yenisi yazılır.</summary>
    public void Kaydet(string? dosyaYolu = null)
    {
        string yol = dosyaYolu ?? VarsayilanDosyaYolu;
        ApiAnahtari = string.IsNullOrWhiteSpace(ApiAnahtari) ? null : ApiAnahtari.Trim();
        Model = string.IsNullOrWhiteSpace(Model) ? VarsayilanModel : Model.Trim();

        var icerik = AyarDosyasi.Oku(yol) ?? new JsonObject();
        icerik[nameof(ApiAnahtari)] = ApiAnahtari;
        icerik[nameof(Model)] = Model;
        AyarDosyasi.Yaz(yol, icerik);
    }

    /// <summary>Ayarlara göre yapay zekâ servisini oluşturur; anahtar yoksa kullanıcıyı uyarır.</summary>
    public IYapayZekaServisi ServisOlustur() =>
        AnahtarVar
            ? new GeminiServisi(ApiAnahtari!, Model)
            : throw new DogrulamaHatasi("Gemini API anahtarı ayarlanmamış. AI Spiker ekranındaki Ayarlar düğmesinden ekleyin.");
}
