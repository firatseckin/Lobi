using System.Text.Json;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Microsoft.AspNetCore.Http;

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

    public static long Surum => SurumTabani + DegisiklikYayini.Surum;

    /// <summary>Anahtar açık ve beklenen türdeyse kaydını döndürür; yoksa 403.</summary>
    public static ErisimAnahtari Yetki(HttpContext istek, ErisimTuru tur) =>
        new ErisimServisi().Coz(Anahtar(istek), tur) ?? throw Gecersiz();

    /// <summary>İstekteki anahtar açık bir hakem anahtarı mı (hız sınırı için; yetkiyi uç denetler).</summary>
    public static bool HakemAnahtariGecerli(HttpContext istek) =>
        new ErisimServisi().Coz(Anahtar(istek), ErisimTuru.Hakem) is not null;

    /// <summary>
    /// Anahtar beklenen türdeyse (kapalı olsa da) metnini döndürür; yoksa 403. Kapalı bağlantıda ne
    /// denileceğine <see cref="KayitServisi"/> karar verir.
    /// </summary>
    public static string BilinenAnahtar(HttpContext istek, ErisimTuru tur) =>
        new ErisimServisi().Bul(Anahtar(istek), tur)?.Anahtar ?? throw Gecersiz();

    /// <summary>
    /// Telefonun gönderdiği sürüm (v) güncelse boş 204; değilse <paramref name="uret"/> sonucu. Sürüm veriden
    /// önce okunur: okurken gelen bir yazma bir sonraki yoklamada yeniden istenir.
    /// </summary>
    public static IResult Guncelse<T>(HttpContext istek, Func<long, T> uret)
    {
        long surum = Surum;
        return long.TryParse(istek.Request.Query["v"], out var eldeki) && eldeki == surum
            ? Results.NoContent()
            : Results.Json(uret(surum));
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
