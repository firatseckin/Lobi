using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.Web.Modeller;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Lobi.Web.Uclar;

/// <summary>Kaptanın kayıt bağlantısı ve takımın davet bağlantısı.</summary>
internal static class KayitUclari
{
    public static void KayitUclariniEkle(this IEndpointRouteBuilder uclar)
    {
        uclar.MapGet("/api/kayit", (HttpContext istek) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.Kayit);
            return Ortak.Guncelse(istek, surum => KayitSayfasi(anahtar, surum));
        });

        uclar.MapPost("/api/kayit", async (HttpContext istek) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.Kayit);
            var basvuru = await Ortak.Govde<BasvuruIstegi>(istek);
            var sonuc = new KayitServisi().BasvuruOlustur(anahtar, basvuru);
            return Results.Json(new BasvuruYaniti(sonuc.BasvuruId, sonuc.TakimDavetAnahtari));
        });

        uclar.MapGet("/api/takim-davet", (HttpContext istek) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.TakimDaveti);
            return Ortak.Guncelse(istek, surum => DavetSayfasi(anahtar, surum));
        });

        uclar.MapPost("/api/takim-davet", async (HttpContext istek) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.TakimDaveti);
            var oyuncu = await Ortak.Govde<KadroIstegi>(istek);
            new KayitServisi().OyuncuKatil(anahtar, oyuncu.Nick, oyuncu.Rol);
            return Results.Json(DavetSayfasi(anahtar, Ortak.Surum));
        });

        uclar.MapPost("/api/davet/katil", (HttpContext istek) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.TakimDaveti);
            new KayitServisi().DaveteKatil(anahtar);
            return Results.Json(DavetSayfasi(anahtar, Ortak.Surum));
        });
    }

    private static KayitYaniti KayitSayfasi(string anahtar, long surum)
    {
        var bilgi = new KayitServisi().KayitBilgisi(anahtar);
        var turnuva = bilgi.Turnuva;
        return new KayitYaniti(
            surum,
            turnuva.Id,
            turnuva.Ad,
            turnuva is LigTurnuvasi ? "lig" : "eleme",
            turnuva.FormatAdi,
            Gorunumler.Oyun(turnuva.Oyun),
            turnuva.BaslangicTarihi,
            bilgi.Kontenjan,
            bilgi.TakimSayisi,
            bilgi.KalanYer,
            bilgi.KadroSiniri,
            bilgi.Acik,
            bilgi.KapaliNedeni);
    }

    private static DavetYaniti DavetSayfasi(string anahtar, long surum)
    {
        var davet = new KayitServisi().DavetBilgisi(anahtar);
        var turnuva = davet.Turnuva;
        return new DavetYaniti(
            surum,
            turnuva.Id,
            turnuva.Ad,
            turnuva.FormatAdi,
            Gorunumler.Oyun(turnuva.Oyun),
            new DavetTakimi(davet.TakimAdi, davet.Kisaltma, davet.RozetRengi),
            davet.Davetli,
            davet.Durum switch
            {
                null => "davet",
                BasvuruDurumu.Bekliyor => "bekliyor",
                BasvuruDurumu.Onaylandi => "onaylandi",
                _ => "reddedildi"
            },
            davet.Acik,
            davet.Kadro,
            davet.KadroSiniri,
            Math.Max(0, davet.KadroSiniri - davet.Kadro.Count),
            OyuncuServisi.RolOnerileri(turnuva.Oyun.Kisaltma));
    }
}
