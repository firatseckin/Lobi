using System.Text;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.Web.Modeller;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using QRCoder;

namespace Lobi.Web.Uclar;

/// <summary>Kaptanın kayıt bağlantısı ve takımın davet bağlantısı.</summary>
internal static class KayitUclari
{
    public static void KayitUclariniEkle(this IEndpointRouteBuilder uclar)
    {
        uclar.MapGet("/api/kayit", async (HttpContext istek) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.Kayit);
            return await Ortak.Guncelse(istek, $"kayit/{anahtar}", Ortak.IcerikSurumu, surum => KayitSayfasi(anahtar, surum));
        });

        uclar.MapPost("/api/kayit", async (HttpContext istek, BasvuruSiniri sinir) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.Kayit);
            var basvuru = await Ortak.Govde<BasvuruIstegi>(istek);
            var cihaz = Ortak.Cihaz(istek);
            if (!sinir.YerAyir(cihaz))
            {
                throw new WebHatasi(StatusCodes.Status429TooManyRequests,
                    $"Bir dakikada en fazla {BasvuruSiniri.DakikadaEnFazla} takım kaydedebilirsin. Biraz bekleyip yeniden dene.");
            }

            try
            {
                var sonuc = new KayitServisi().BasvuruOlustur(anahtar, basvuru);
                return Results.Json(new BasvuruYaniti(sonuc.BasvuruId, sonuc.TakimDavetAnahtari));
            }
            catch
            {
                sinir.GeriVer(cihaz);
                throw;
            }
        });

        uclar.MapGet("/api/takim-davet", async (HttpContext istek) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.TakimDaveti);
            return await Ortak.Guncelse(istek, $"davet/{anahtar}", Ortak.IcerikSurumu, surum => DavetSayfasi(anahtar, surum));
        });

        // Kaptanın ekranındaki karekod. Dışarıdan görünen adresi (tünel, yerel ağ) yalnızca telefon bilir.
        uclar.MapGet("/api/takim-davet/qr", (HttpContext istek, string? adres) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.TakimDaveti);
            if (adres is not { Length: <= 200 }
                || !Uri.TryCreate(adres, UriKind.Absolute, out var kok)
                || kok.Scheme is not ("http" or "https"))
                throw new WebHatasi(StatusCodes.Status400BadRequest, Ortak.Okunamadi);

            return Results.Text(
                Karekod($"{kok.GetLeftPart(UriPartial.Authority)}/?k={anahtar}#/takim"), "image/svg+xml");
        });

        uclar.MapPost("/api/takim-davet", async (HttpContext istek) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.TakimDaveti);
            var oyuncu = await Ortak.Govde<KadroIstegi>(istek);
            new KayitServisi().OyuncuKatil(anahtar, oyuncu.Nick, oyuncu.Rol);
            return Results.Json(DavetSayfasi(anahtar, Ortak.IcerikSurumu()));
        });

        uclar.MapPost("/api/davet/katil", (HttpContext istek) =>
        {
            var anahtar = Ortak.BilinenAnahtar(istek, ErisimTuru.TakimDaveti);
            new KayitServisi().DaveteKatil(anahtar);
            return Results.Json(DavetSayfasi(anahtar, Ortak.IcerikSurumu()));
        });
    }

    /// <summary>Metnin karekodu: beyaz zeminde siyah kareler, standart boş kenarıyla.</summary>
    private static string Karekod(string metin)
    {
        using var uretici = new QRCodeGenerator();
        using var veri = uretici.CreateQrCode(metin, QRCodeGenerator.ECCLevel.M);
        var kareler = veri.ModuleMatrix;
        var yol = new StringBuilder();
        for (int satir = 0; satir < kareler.Count; satir++)
        {
            for (int sutun = 0; sutun < kareler.Count; sutun++)
            {
                if (kareler[satir][sutun])
                    yol.Append($"M{sutun} {satir}h1v1h-1z");
            }
        }

        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {kareler.Count} {kareler.Count}\" " +
            $"shape-rendering=\"crispEdges\"><path fill=\"#fff\" d=\"M0 0h{kareler.Count}v{kareler.Count}H0z\"/>" +
            $"<path d=\"{yol}\"/></svg>";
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
