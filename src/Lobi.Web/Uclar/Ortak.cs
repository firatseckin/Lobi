using System.Text.Json;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Lobi.Web.Uclar;

/// <summary>Web katmanının kendi reddi (anahtar, başlık, gövde, hız); mesajı telefona olduğu gibi gider.</summary>
internal sealed class WebHatasi(int durum, string mesaj) : Exception(mesaj)
{
    public int Durum { get; } = durum;
}

/// <summary>Uçların ortak işleri: anahtar denetimi, sürüm yoklaması ve istek okuma.</summary>
internal static class Ortak
{
    public const string Okunamadi = "İstek okunamadı: alanları kontrol edin.";
    public const string CokBuyuk = "İstek çok büyük.";

    // Sürüm her açılışta başka bir tabandan başlar: uygulama yeniden açılınca telefonda kalan eski
    // numara "güncel" sayılmaz.
    private static readonly long SurumTabani = DateTimeOffset.UtcNow.ToUnixTimeSeconds() * 1000;

    private static readonly JsonSerializerOptions Okuma = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    /// <summary>Oy ve tepki dışındaki her değişiklikte artan sürüm; onları göstermeyen sayfalar bunu kullanır.</summary>
    public static long IcerikSurumu() => SurumTabani + DegisiklikYayini.IcerikSurumu;

    /// <summary>
    /// Maç sayfasının sürümü: içerik değişince ve bu maça oy ya da tepki gelince artar. İki sayaç da hiç
    /// azalmadığı için toplamları ancak ikisi de aynıyken aynı kalır.
    /// </summary>
    public static long MacSurumu(int macId) => IcerikSurumu() + DegisiklikYayini.OySurumu(macId);

    /// <summary>Anahtar açık ve beklenen türdeyse kaydını döndürür; yoksa 403.</summary>
    public static ErisimAnahtari Yetki(HttpContext istek, ErisimTuru tur) =>
        new ErisimServisi().Coz(Anahtar(istek), tur) ?? throw Gecersiz();

    /// <summary>İstekteki anahtar açık bir hakem anahtarıysa kendisi (hız sınırı için; yetkiyi uç denetler).</summary>
    public static string? GecerliHakemAnahtari(HttpContext istek) =>
        new ErisimServisi().Coz(Anahtar(istek), ErisimTuru.Hakem)?.Anahtar;

    /// <summary>
    /// Anahtar beklenen türdeyse (kapalı olsa da) metnini döndürür; yoksa 403. Kapalı bağlantıda ne
    /// denileceğine <see cref="KayitServisi"/> karar verir.
    /// </summary>
    public static string BilinenAnahtar(HttpContext istek, ErisimTuru tur) =>
        new ErisimServisi().Bul(Anahtar(istek), tur)?.Anahtar ?? throw Gecersiz();

    /// <summary>
    /// Telefonun gönderdiği sürüm (v) güncelse boş 204; değilse <see cref="Yanit"/>.
    /// </summary>
    /// <remarks>
    /// Yalnızca HttpContext alan uç "async ... await" ile yazılmalıdır: Task döndüren düz lambda RequestDelegate
    /// sayılır ve sonucu sessizce atılır.
    /// </remarks>
    public static async Task<IResult> Guncelse<T>(HttpContext istek, string ad, Func<long> surum, Func<long, T> uret) =>
        long.TryParse(istek.Request.Query["v"], out var eldeki) && eldeki == surum()
            ? Results.NoContent()
            : await Yanit(istek, ad, surum, uret);

    /// <summary>
    /// Yanıtın bu sürümdeki hazır hali; yoksa üretilir (<see cref="YanitOnbellegi"/>). Sürüm veriden önce
    /// okunur: okurken gelen bir yazma bir sonraki yoklamada yeniden istenir.
    /// </summary>
    public static async Task<IResult> Yanit<T>(HttpContext istek, string ad, Func<long> surum, Func<long, T> uret)
    {
        var bicim = istek.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        var govde = await istek.RequestServices.GetRequiredService<YanitOnbellegi>().AlAsync(
            ad, surum, s => JsonSerializer.SerializeToUtf8Bytes(uret(s), bicim), istek.RequestAborted);
        return Results.Bytes(govde, "application/json; charset=utf-8");
    }

    public static string Cihaz(HttpContext istek)
    {
        var cihaz = istek.Request.Headers["X-Cihaz"].ToString();
        return string.IsNullOrWhiteSpace(cihaz)
            ? throw new WebHatasi(StatusCodes.Status400BadRequest, "Cihaz kimliği (X-Cihaz başlığı) eksik.")
            : cihaz;
    }

    /// <summary>
    /// JSON gövdeyi okur; <see cref="LobiSunucusu.GovdeSiniri"/> baytı aşarsa 413, okunamazsa 400.
    /// </summary>
    public static async Task<T> Govde<T>(HttpContext istek)
    {
        var tampon = new byte[LobiSunucusu.GovdeSiniri + 1];
        int uzunluk = await istek.Request.Body.ReadAtLeastAsync(
            tampon, tampon.Length, throwOnEndOfStream: false, istek.RequestAborted);
        if (uzunluk > LobiSunucusu.GovdeSiniri)
            throw new WebHatasi(StatusCodes.Status413PayloadTooLarge, CokBuyuk);

        try
        {
            return JsonSerializer.Deserialize<T>(tampon.AsSpan(0, uzunluk), Okuma)
                ?? throw new WebHatasi(StatusCodes.Status400BadRequest, Okunamadi);
        }
        catch (JsonException)
        {
            throw new WebHatasi(StatusCodes.Status400BadRequest, Okunamadi);
        }
    }

    private static string Anahtar(HttpContext istek) => istek.Request.Query["k"].ToString();

    private static WebHatasi Gecersiz() =>
        new(StatusCodes.Status403Forbidden, "Bağlantı geçersiz ya da kapatılmış.");
}
