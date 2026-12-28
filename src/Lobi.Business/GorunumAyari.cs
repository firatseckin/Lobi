using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lobi.Business.YapayZeka;

namespace Lobi.Business;

/// <summary>Kullanıcının seçtiği tema; Gemini anahtarıyla aynı ayar dosyasında durur ve sonraki açılışta uygulanır.</summary>
/// <param name="Palet">Görünümün renk paleti; paleti olmayan görünümde null.</param>
public sealed record GorunumAyari(string Gorunum, string? Palet)
{
    private const string Alan = "Tema";

    /// <summary>Kayıtlı seçim; hiç seçim yapılmadıysa ya da dosya okunamıyorsa null.</summary>
    public static GorunumAyari? Yukle()
    {
        try
        {
            var kayit = AyarDosyasi.Oku(YapayZekaAyarlari.VarsayilanDosyaYolu)?[Alan] as JsonObject;
            return kayit?.Deserialize<GorunumAyari>() is { Gorunum.Length: > 0 } ayar ? ayar : null;
        }
        catch (Exception hata) when (hata is JsonException or IOException or UnauthorizedAccessException)
        {
            return null; // tema okunamıyorsa uygulama varsayılan temayla açılır
        }
    }

    /// <summary>
    /// Seçimi kaydeder. Dosya bozuksa ya da yazılamıyorsa dokunmadan false döner: içindeki anahtar kurtarılabilir olabilir.
    /// </summary>
    public bool Kaydet()
    {
        try
        {
            string yol = YapayZekaAyarlari.VarsayilanDosyaYolu;
            if (AyarDosyasi.Oku(yol) is not { } icerik)
                return false;

            icerik[Alan] = JsonSerializer.SerializeToNode(this);
            AyarDosyasi.Yaz(yol, icerik);
            return true;
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            Trace.TraceError($"Tema seçimi kaydedilemedi: {hata.Message}");
            return false;
        }
    }
}
