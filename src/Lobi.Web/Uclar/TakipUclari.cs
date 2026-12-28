using System.Numerics;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.Web.Modeller;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Lobi.Web.Uclar;

/// <summary>Taraftarın takip bağlantısı: turnuvalar, maçlar, oylar ve tepkiler.</summary>
internal static class TakipUclari
{
    /// <summary>Ana sayfada gösterilebilecek en çok sıradaki maç.</summary>
    private const int SiradakiSiniri = 10;

    public static void TakipUclariniEkle(this IEndpointRouteBuilder uclar)
    {
        uclar.MapGet("/api/surum", (HttpContext istek) =>
        {
            Ortak.Yetki(istek, ErisimTuru.Takip);
            return Results.Json(new SurumYaniti(Ortak.IcerikSurumu()));
        });

        uclar.MapGet("/api/ozet", async (HttpContext istek) =>
        {
            Ortak.Yetki(istek, ErisimTuru.Takip);
            return await Ortak.Guncelse(istek, "ozet", Ortak.IcerikSurumu, Ozet);
        });

        uclar.MapGet("/api/turnuva/{id:int}", (HttpContext istek, int id) =>
        {
            Ortak.Yetki(istek, ErisimTuru.Takip);
            return Ortak.Guncelse(istek, $"turnuva/{id}", Ortak.IcerikSurumu, surum => TurnuvaBilgisi(id, surum));
        });

        // Oylar ve tepkiler yalnızca maç sayfasında görünür.
        uclar.MapGet("/api/mac/{id:int}", (HttpContext istek, int id) =>
        {
            Ortak.Yetki(istek, ErisimTuru.Takip);
            return Ortak.Guncelse(istek, MacAdi(id), () => Ortak.MacSurumu(id), surum => MacBilgisi(id, surum));
        });

        // Oy ve tepki sayfayı beklemeden güncellesin diye maçın yeni halini döndürür.
        uclar.MapPost("/api/mac/{id:int}/oy", async (HttpContext istek, int id) =>
        {
            Ortak.Yetki(istek, ErisimTuru.Takip);
            var cihaz = Ortak.Cihaz(istek);
            var oy = await Ortak.Govde<OyIstegi>(istek);
            new TaraftarServisi().KazananOyu(id, cihaz, oy.TakimId);
            return await MacYaniti(istek, id);
        });

        uclar.MapPost("/api/mac/{id:int}/mvp-oy", async (HttpContext istek, int id) =>
        {
            Ortak.Yetki(istek, ErisimTuru.Takip);
            var cihaz = Ortak.Cihaz(istek);
            var oy = await Ortak.Govde<MvpOyIstegi>(istek);
            new TaraftarServisi().MvpOyu(id, cihaz, oy.OyuncuId);
            return await MacYaniti(istek, id);
        });

        uclar.MapPost("/api/mac/{id:int}/tepki", async (HttpContext istek, int id) =>
        {
            Ortak.Yetki(istek, ErisimTuru.Takip);
            Ortak.Cihaz(istek);
            var tepki = await Ortak.Govde<TepkiIstegi>(istek);
            new TaraftarServisi().Tepki(id, tepki.Emoji);
            return await MacYaniti(istek, id);
        });
    }

    private static string MacAdi(int id) => $"mac/{id}";

    /// <summary>Yazmadan sonraki yanıt: isteği yapanın kendi oyunu ya da tepkisini de içerir.</summary>
    private static Task<IResult> MacYaniti(HttpContext istek, int id) =>
        Ortak.Yanit(istek, MacAdi(id), () => Ortak.MacSurumu(id), surum => MacBilgisi(id, surum));

    private static OzetYaniti Ozet(long surum)
    {
        var servis = new TurnuvaServisi();
        var kayitAcik = new ErisimServisi().AcikKayitTurnuvalari();
        var turnuvalar = servis.Listele().Select(t => servis.DetayGetir(t.Id)).OfType<Turnuva>().ToList();
        var maclar = turnuvalar.SelectMany(t => t.Maclar.Select(m => (Turnuva: t, Mac: m))).ToList();

        // Canlıya alınma anı saklanmadığı için "en son başlayan" maçın planlanan tarihine bakılır.
        var canli = maclar
            .Where(x => x.Mac.Durum == MacDurumu.Canli)
            .OrderByDescending(x => x.Mac.Tarih)
            .ThenByDescending(x => x.Mac.Id)
            .Select(x => Gorunumler.Satir(x.Turnuva, x.Mac, Gorunumler.CanliDurumu(x.Mac)))
            .ToList();
        var siradaki = maclar
            .Where(x => x.Mac.Durum == MacDurumu.Planlandi)
            .OrderBy(x => x.Mac.Tarih ?? DateTime.MaxValue)
            .ThenBy(x => x.Mac.Id)
            .Take(SiradakiSiniri)
            .Select(x => Gorunumler.Satir(x.Turnuva, x.Mac, null))
            .ToList();

        return new OzetYaniti(surum, turnuvalar.Select(t => Kart(t, kayitAcik)).ToList(), canli, siradaki);
    }

    private static TurnuvaKarti Kart(Turnuva turnuva, IReadOnlySet<int> kayitAcik)
    {
        var siradaki = turnuva.Maclar
            .Where(m => m.Durum != MacDurumu.Oynandi)
            .OrderBy(m => m.Durum == MacDurumu.Canli ? 0 : 1)
            .ThenBy(m => m.Tur)
            .FirstOrDefault();
        var sampiyon = MacServisi.Sampiyon(turnuva);

        return new TurnuvaKarti(
            turnuva.Id,
            turnuva.Ad,
            turnuva is LigTurnuvasi ? "lig" : "eleme",
            turnuva.FormatAdi,
            turnuva.Durum switch
            {
                TurnuvaDurumu.Hazirlaniyor => "hazirlaniyor",
                TurnuvaDurumu.DevamEdiyor => "devamEdiyor",
                _ => "tamamlandi"
            },
            Gorunumler.Oyun(turnuva.Oyun),
            turnuva.BaslangicTarihi,
            turnuva.OdulHavuzu,
            turnuva.SeriUzunlugu,
            siradaki is null ? null : turnuva.TurAdi(siradaki.Tur),
            turnuva.Katilimcilar.Count,
            turnuva.Kontenjan,
            kayitAcik.Contains(turnuva.Id) && turnuva.Durum == TurnuvaDurumu.Hazirlaniyor && turnuva.Maclar.Count == 0,
            sampiyon is null ? null : Gorunumler.Takim(sampiyon),
            turnuva.Katilimcilar.OrderBy(k => k.Sira).Select(k => k.TakimId).ToList());
    }

    private static TurnuvaYaniti TurnuvaBilgisi(int id, long surum)
    {
        var turnuva = new TurnuvaServisi().DetayGetir(id)
            ?? throw new DogrulamaHatasi("Turnuva bulunamadı; silinmiş olabilir.", tur: HataTuru.Bulunamadi);
        var brans = turnuva.Oyun.Brans;
        var takimlar = turnuva.Katilimcilar.ToDictionary(k => k.TakimId, k => Gorunumler.Takim(k.Takim));

        var puanDurumu = (turnuva as LigTurnuvasi)?
            .PuanDurumuHesapla(turnuva.Katilimcilar.Select(k => k.Takim), turnuva.Maclar)
            .Select(s => new PuanBilgisi(
                s.Sira, takimlar[s.Takim.Id], s.Oynanan, s.Galibiyet, s.Beraberlik, s.Maglubiyet,
                s.Atilan, s.Yenilen, s.Averaj, s.Puan))
            .ToList();
        var haritaOranlari = brans.HaritaKullanir
            ? new IstatistikServisi().HaritaOranlari(id)
                .Select(s => new HaritaOrani(s.Sira, takimlar[s.TakimId], s.Kazanilan, s.Oynanan, s.Yuzde))
                .ToList()
            : null;

        return new TurnuvaYaniti(
            surum,
            Kart(turnuva, new ErisimServisi().AcikKayitTurnuvalari()),
            Turlar(turnuva),
            puanDurumu,
            Kralliklar(turnuva, takimlar.Values),
            haritaOranlari);
    }

    private static List<TurBilgisi> Turlar(Turnuva turnuva)
    {
        TurBilgisi Tur(int tur, int? beklenen)
        {
            var maclar = turnuva.Maclar
                .Where(m => m.Tur == tur)
                .OrderBy(m => m.EslesmeNo)
                .Select(m => Gorunumler.Satir(turnuva, m, Gorunumler.CanliDurumu(m)))
                .ToList();
            return new TurBilgisi(tur, turnuva.TurAdi(tur), beklenen ?? maclar.Count, maclar);
        }

        // Elemede eşleşmesi henüz belli olmayan turlar da ağaçta yer alır.
        if (turnuva is ElemeTurnuvasi && turnuva.Maclar.Count > 0)
        {
            int takimSayisi = turnuva.Katilimcilar.Count;
            return Enumerable.Range(1, BitOperations.Log2((uint)takimSayisi))
                .Select(tur => Tur(tur, takimSayisi >> tur))
                .ToList();
        }

        return turnuva.Maclar.Select(m => m.Tur).Distinct().Order().Select(tur => Tur(tur, null)).ToList();
    }

    /// <summary>Branşın krallıkları ve MVP sayıları; "Takımım" golcüleri süzebilsin diye tam liste.</summary>
    private static List<KrallikTablosu> Kralliklar(Turnuva turnuva, IEnumerable<TakimBilgisi> takimlar)
    {
        var servis = new IstatistikServisi();
        // Takım adı bir oyunda benzersizdir; yine de eski bir kayıtta yinelenmiş olsa istek düşmesin.
        var adla = takimlar.DistinctBy(t => t.Ad).ToDictionary(t => t.Ad);

        List<KrallikOyuncusu> Satirlar(IEnumerable<KrallikSatiri> satirlar) => satirlar
            .Select(s => new KrallikOyuncusu(
                s.Sira, s.OyuncuId, s.Nick, adla.GetValueOrDefault(s.TakimAdi), s.TakimAdi, s.Deger, s.MacSayisi))
            .ToList();

        return turnuva.Oyun.Brans.KrallikAlanlari
            .Select(a => new KrallikTablosu(
                a.Kod, a.Ad, Satirlar(servis.Krallik(turnuva.OyunId, a.Kod, turnuva.Id, int.MaxValue))))
            .Append(new KrallikTablosu("MVP", "MVP", Satirlar(servis.MvpKralligi(turnuva.OyunId, turnuva.Id))))
            .ToList();
    }

    private static MacYaniti MacBilgisi(int id, long surum)
    {
        var baglam = Gorunumler.MacYukle(id);
        var (turnuva, mac, durum) = baglam;
        var servis = new TaraftarServisi();
        var tahmin = servis.Tahmin(id);
        var mvpOylari = servis.MvpOylari(id);
        int mvpToplam = mvpOylari.Values.Sum();
        var (puan1, puan2) = servis.MacOncesiEndeks(id);

        List<KadroOyuncusu> Kadro(Takim takim) => takim.Oyuncular
            .OrderBy(o => o.Id)
            .Select(o =>
            {
                int oy = mvpOylari.GetValueOrDefault(o.Id);
                int? yuzde = mvpToplam == 0 ? null : (int)Math.Round(100.0 * oy / mvpToplam);
                return new KadroOyuncusu(o.Id, o.Nick, o.Rol, oy, yuzde);
            })
            .ToList();

        return new MacYaniti(
            surum,
            Gorunumler.Satir(turnuva, mac, durum),
            Kadro(mac.Takim1),
            Kadro(mac.Takim2),
            Gorunumler.Olaylar(baglam),
            new TaraftarBilgisi(
                tahmin.Oy1, tahmin.Oy2, tahmin.Toplam, tahmin.Yuzde1, durum.Durum == MacDurumu.Planlandi),
            Endeks(mac, puan1, puan2),
            mac.TahminVar ? new AiTahminBilgisi(mac.TahminSkor1!.Value, mac.TahminSkor2!.Value, mac.AiTahmin) : null,
            servis.Tepkiler(id),
            ResmiMvp(baglam),
            new MvpOylamasi(durum.Durum == MacDurumu.Oynandi, mvpToplam, servis.Mvp(id)?.OyuncuId),
            KimBildi(mac, servis.KimBildi(id), Math.Sign(puan1 - puan2), Math.Sign(tahmin.Oy1 - tahmin.Oy2)),
            mac.AiOzet,
            mac.YayinBaglantisi);
    }

    private static EndeksBilgisi Endeks(Mac mac, double puan1, double puan2)
    {
        var sans = LobiEndeksi.Sans(puan1, puan2);
        return new EndeksBilgisi(
            (int)Math.Round(puan1),
            (int)Math.Round(puan2),
            sans.Yuzde1,
            sans.Yuzde2,
            SecilenTakim(mac, sans.Favori),
            sans.Oran1,
            sans.Oran2);
    }

    private static MvpBilgisi? ResmiMvp(MacBaglami baglam)
    {
        var (turnuva, mac, _) = baglam;
        if (mac.MvpOyuncu is not { } mvp)
            return null;

        var degerler = new IstatistikServisi().MacDegerleri(mac.Id, mvp.Id);
        int? takimId = mvp.TakimId == mac.Takim1Id || mvp.TakimId == mac.Takim2Id ? mvp.TakimId : null;
        return new MvpBilgisi(mvp.Id, mvp.Nick, takimId, degerler is null
            ? []
            : turnuva.Oyun.Brans.IstatistikAlanlari
                .Select(a => new IstatistikDegeri(a.Kod, a.Ad, degerler[a.Kod]))
                .ToList());
    }

    private static KimBildiBilgisi? KimBildi(Mac mac, KimBildi bilen, int endeks, int taraftar)
    {
        Tahminci? Kaynak(bool? bildi, int secim) =>
            bildi is bool sonuc ? new Tahminci(SecilenTakim(mac, secim), sonuc) : null;

        if (bilen is { Endeks: null, Ai: null, Taraftar: null })
            return null;

        int ai = mac.TahminVar ? Math.Sign(mac.TahminSkor1!.Value - mac.TahminSkor2!.Value) : 0;
        return new KimBildiBilgisi(Kaynak(bilen.Endeks, endeks), Kaynak(bilen.Ai, ai), Kaynak(bilen.Taraftar, taraftar));
    }

    /// <summary>1 birinci takım, -1 ikinci takım, 0 hiçbiri.</summary>
    private static int? SecilenTakim(Mac mac, int isaret) =>
        isaret > 0 ? mac.Takim1Id : isaret < 0 ? mac.Takim2Id : null;
}
