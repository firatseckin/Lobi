namespace Lobi.Business.YapayZeka;

/// <summary>
/// Metin üreten bir yapay zekâ servisi. AI Spiker yalnızca bu arayüzü bilir; Gemini yerine başka
/// bir sağlayıcı (ya da testlerde sahte bir servis) kullanmak için yeni bir sınıf yazmak yeterlidir.
/// </summary>
public interface IYapayZekaServisi
{
    /// <summary>Ekranda gösterilecek ad, örn. "Google Gemini (gemini-3.6-flash)".</summary>
    string SaglayiciAdi { get; }

    /// <summary>Sistem talimatı ve istemden metin üretir. Hata olursa <see cref="YapayZekaHatasi"/> fırlatır.</summary>
    Task<string> MetinUretAsync(string sistemTalimati, string istem, CancellationToken iptal = default);
}
