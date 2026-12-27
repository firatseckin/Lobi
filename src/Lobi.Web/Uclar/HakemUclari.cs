using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.Web.Modeller;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Lobi.Web.Uclar;

/// <summary>
/// Maça özel hakem bağlantısı. Maç her zaman anahtardan okunur; maçı bitiren uç yoktur (organizatör bitirir).
/// </summary>
internal static class HakemUclari
{
    public static void HakemUclariniEkle(this IEndpointRouteBuilder uclar)
    {
        uclar.MapGet("/api/hakem", (HttpContext istek) =>
        {
            int macId = HakemMaci(istek);
            return Ortak.Guncelse(istek, surum => Panel(macId, surum));
        });

        uclar.MapPost("/api/hakem/baslat", (HttpContext istek) =>
            Uygula(HakemMaci(istek), (servis, macId) => servis.CanliBaslat(macId)));

        uclar.MapPost("/api/hakem/harita", async (HttpContext istek) =>
        {
            int macId = HakemMaci(istek);
            var harita = await Ortak.Govde<HaritaIstegi>(istek);
            return Uygula(macId, (servis, id) => servis.HaritaEkle(id, harita.HaritaAdi, harita.Skor1, harita.Skor2));
        });

        uclar.MapPost("/api/hakem/gol", async (HttpContext istek) =>
        {
            int macId = HakemMaci(istek);
            var gol = await Ortak.Govde<GolIstegi>(istek);
            return Uygula(macId, (servis, id) =>
                servis.GolEkle(id, gol.TakimId, gol.OyuncuId, gol.AsistOyuncuId, gol.Dakika));
        });

        uclar.MapPost("/api/hakem/anlik", async (HttpContext istek) =>
        {
            int macId = HakemMaci(istek);
            var skor = await Ortak.Govde<AnlikIstegi>(istek);
            return Uygula(macId, (servis, id) => servis.AnlikHaritaSkoru(id, skor.Skor1, skor.Skor2));
        });

        uclar.MapPost("/api/hakem/geri-al", (HttpContext istek) =>
            Uygula(HakemMaci(istek), (servis, macId) => servis.SonOlayiGeriAl(macId)));
    }

    private static int HakemMaci(HttpContext istek) =>
        Ortak.Yetki(istek, ErisimTuru.Hakem).MacId ?? throw Gorunumler.MacBulunamadi();

    private static IResult Uygula(int macId, Action<CanliMacServisi, int> islem)
    {
        islem(new CanliMacServisi(), macId);
        return Results.Json(Panel(macId, Ortak.Surum));
    }

    private static HakemYaniti Panel(int macId, long surum)
    {
        var baglam = Gorunumler.MacYukle(macId);
        var (turnuva, mac, durum) = baglam;

        static List<OyuncuKaydi> Kadro(Takim takim) =>
            takim.Oyuncular.OrderBy(o => o.Id).Select(o => new OyuncuKaydi(o.Id, o.Nick, o.Rol)).ToList();

        // Serinin bitip bitmediğine maçın kendi kuralı karar verir.
        mac.Olaylar = durum.Olaylar.ToList();

        return new HakemYaniti(
            surum,
            Gorunumler.Satir(turnuva, mac, durum),
            Kadro(mac.Takim1),
            Kadro(mac.Takim2),
            Gorunumler.Olaylar(baglam),
            mac.SeriBitti);
    }
}
