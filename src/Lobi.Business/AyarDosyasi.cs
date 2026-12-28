using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lobi.Business;

/// <summary>
/// Ortak ayar dosyasını (ayarlar.json) alan alan günceller: her ayar yalnızca kendi alanlarını yazar, dosyadaki
/// öteki değerler olduğu gibi kalır.
/// </summary>
internal static class AyarDosyasi
{
    private static readonly JsonSerializerOptions Bicim = new() { WriteIndented = true };

    /// <summary>Dosyanın içeriği; dosya yoksa boş nesne, içeriği ayar dosyası değilse null.</summary>
    public static JsonObject? Oku(string yol)
    {
        if (!File.Exists(yol))
            return new JsonObject();

        try
        {
            return JsonNode.Parse(File.ReadAllText(yol)) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Önce yanına yazıp sonra yerine koyar: yarıda kesilen bir kayıt anahtarı silmesin.</summary>
    public static void Yaz(string yol, JsonObject icerik)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(yol)!);
        string gecici = yol + ".yeni";
        File.WriteAllText(gecici, icerik.ToJsonString(Bicim));
        File.Move(gecici, yol, overwrite: true);
    }
}
