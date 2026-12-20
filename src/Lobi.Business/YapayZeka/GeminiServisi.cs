using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Lobi.Business.YapayZeka;

/// <summary>
/// Google Gemini API'sine HttpClient ile doğrudan istek atan servis (generateContent uç noktası).
/// API anahtarı adres satırına değil "x-goog-api-key" başlığına yazılır.
/// </summary>
public sealed class GeminiServisi : IYapayZekaServisi
{
    private const string AdresKalibi = "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent";

    // HttpClient her istekte yeniden oluşturulmaz; tek örnek bağlantıları yeniden kullanır.
    private static readonly HttpClient OrtakIstemci = new() { Timeout = TimeSpan.FromSeconds(60) };

    private readonly HttpClient _istemci;
    private readonly string _apiAnahtari;
    private readonly string _model;

    /// <param name="istemci">Testlerde sahte yanıt veren bir HttpClient verilebilir; verilmezse ortak istemci kullanılır.</param>
    public GeminiServisi(string apiAnahtari, string model, HttpClient? istemci = null)
    {
        if (string.IsNullOrWhiteSpace(apiAnahtari))
            throw new ArgumentException("API anahtarı boş olamaz.", nameof(apiAnahtari));
        if (string.IsNullOrWhiteSpace(model))
            throw new ArgumentException("Model adı boş olamaz.", nameof(model));

        _apiAnahtari = apiAnahtari.Trim();
        _model = model.Trim();
        _istemci = istemci ?? OrtakIstemci;
    }

    public string SaglayiciAdi => $"Google Gemini ({_model})";

    public async Task<string> MetinUretAsync(string sistemTalimati, string istem, CancellationToken iptal = default)
    {
        var govde = new
        {
            systemInstruction = new { parts = new[] { new { text = sistemTalimati } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = istem } } } },
            generationConfig = new { temperature = 0.9 }
        };

        using var istek = new HttpRequestMessage(HttpMethod.Post, string.Format(AdresKalibi, Uri.EscapeDataString(_model)))
        {
            Content = JsonContent.Create(govde)
        };
        istek.Headers.Add("x-goog-api-key", _apiAnahtari);

        HttpResponseMessage yanit;
        try
        {
            yanit = await _istemci.SendAsync(istek, iptal).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new YapayZekaHatasi("Gemini'ye bağlanılamadı. İnternet bağlantınızı kontrol edin.", ex);
        }
        catch (TaskCanceledException ex) when (!iptal.IsCancellationRequested)
        {
            throw new YapayZekaHatasi("Gemini zamanında yanıt vermedi. Biraz sonra tekrar deneyin.", ex);
        }

        using (yanit)
        {
            string json = await yanit.Content.ReadAsStringAsync(iptal).ConfigureAwait(false);
            if (!yanit.IsSuccessStatusCode)
                throw new YapayZekaHatasi(HataMesaji((int)yanit.StatusCode, json)) { DurumKodu = (int)yanit.StatusCode };

            return YanittanMetin(json);
        }
    }

    /// <summary>
    /// Yanıttaki ilk adayın metin parçalarını birleştirir. Modelin "düşünme" parçaları (thought) atlanır.
    /// </summary>
    private static string YanittanMetin(string json)
    {
        try
        {
            using var belge = JsonDocument.Parse(json);
            var kok = belge.RootElement;

            if (kok.TryGetProperty("candidates", out var adaylar) && adaylar.GetArrayLength() > 0)
            {
                var aday = adaylar[0];
                var metin = new StringBuilder();
                if (aday.TryGetProperty("content", out var icerik) && icerik.TryGetProperty("parts", out var parcalar))
                {
                    foreach (var parca in parcalar.EnumerateArray())
                    {
                        bool dusunce = parca.TryGetProperty("thought", out var d) && d.ValueKind == JsonValueKind.True;
                        if (!dusunce && parca.TryGetProperty("text", out var yazi))
                            metin.Append(yazi.GetString());
                    }
                }

                if (metin.Length > 0)
                    return metin.ToString().Trim();

                string sebep = aday.TryGetProperty("finishReason", out var f) ? f.GetString() ?? "?" : "?";
                throw new YapayZekaHatasi($"Gemini boş yanıt döndürdü (sebep: {sebep}). Tekrar deneyin.");
            }

            if (kok.TryGetProperty("promptFeedback", out var geriBildirim) &&
                geriBildirim.TryGetProperty("blockReason", out var engel))
                throw new YapayZekaHatasi($"Gemini isteği engelledi (sebep: {engel.GetString()}).");

            throw new YapayZekaHatasi("Gemini'den anlaşılmayan bir yanıt geldi.");
        }
        catch (JsonException ex)
        {
            throw new YapayZekaHatasi("Gemini'den gelen yanıt okunamadı.", ex);
        }
    }

    /// <summary>HTTP hata kodunu ve servisin mesajını kullanıcıya anlaşılır bir Türkçe mesaja çevirir.</summary>
    private string HataMesaji(int kod, string json)
    {
        string? servisMesaji = null;
        try
        {
            using var belge = JsonDocument.Parse(json);
            if (belge.RootElement.TryGetProperty("error", out var hata) && hata.TryGetProperty("message", out var mesaj))
                servisMesaji = mesaj.GetString();
        }
        catch (JsonException)
        {
            // Gövde JSON değilse yalnızca durum kodu kullanılır.
        }

        bool anahtarHatasi = servisMesaji?.Contains("API key", StringComparison.OrdinalIgnoreCase) == true;
        string aciklama = kod switch
        {
            400 when anahtarHatasi => "API anahtarı geçersiz. Ayarlardan anahtarı kontrol edin.",
            400 => "Gemini isteği kabul etmedi.",
            401 or 403 => "API anahtarının bu modele erişim izni yok. Anahtarı ya da modeli değiştirin.",
            404 => $"\"{_model}\" modeli bulunamadı. Ayarlardan başka bir model seçin.",
            429 => "Gemini kullanım sınırı doldu (ücretsiz katman dakikalık/günlük sınırı). Biraz bekleyip tekrar deneyin ya da başka bir model seçin.",
            >= 500 => "Gemini şu an yanıt veremiyor. Biraz sonra tekrar deneyin.",
            _ => $"Gemini hata döndürdü (HTTP {kod})."
        };

        return string.IsNullOrWhiteSpace(servisMesaji) ? aciklama : $"{aciklama}\n\nAyrıntı: {servisMesaji}";
    }
}
