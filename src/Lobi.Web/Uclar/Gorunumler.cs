using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.Web.Modeller;

namespace Lobi.Web.Uclar;

/// <summary>Bir maçı turnuvası, iki kadrosu ve o anki haliyle birlikte tutar.</summary>
internal sealed record MacBaglami(Turnuva Turnuva, Mac Mac, CanliDurum Durum);

/// <summary>Varlıkları telefona giden modellere çevirir; birden çok uç grubunun kullandıkları buradadır.</summary>
internal static class Gorunumler
{
    public static TakimBilgisi Takim(Takim takim) => new(takim.Id, takim.Ad, takim.Kisaltma, takim.RozetRengi);

    public static OyunBilgisi Oyun(Oyun oyun) =>
        new(oyun.Id, oyun.Ad, oyun.Kisaltma, BransKodu(oyun), oyun.Brans.Ad, oyun.TakimBasinaOyuncu);

    /// <summary>Canlı maçın skoru ve son dakikası olaylardadır; diğer maçlar için null döner.</summary>
    public static CanliDurum? CanliDurumu(Mac mac) =>
        mac.Durum == MacDurumu.Canli ? new CanliMacServisi().Durum(mac.Id) : null;

    public static MacSatiri Satir(Turnuva turnuva, Mac mac, CanliDurum? canli)
    {
        var durum = canli?.Durum ?? mac.Durum;
        bool basladi = durum != MacDurumu.Planlandi;
        return new MacSatiri(
            mac.Id,
            turnuva.Id,
            turnuva.Ad,
            mac.Tur,
            turnuva.TurAdi(mac.Tur),
            mac.EslesmeNo,
            mac.Tarih,
            durum switch
            {
                MacDurumu.Canli => "canli",
                MacDurumu.Oynandi => "oynandi",
                _ => "planlandi"
            },
            BransKodu(turnuva.Oyun),
            turnuva.SeriUzunlugu,
            Takim(mac.Takim1),
            Takim(mac.Takim2),
            basladi ? canli?.Skor1 ?? mac.Skor1 : null,
            basladi ? canli?.Skor2 ?? mac.Skor2 : null,
            canli?.AnlikSkor1,
            canli?.AnlikSkor2,
            canli?.Olaylar.Max(o => o.Dakika));
    }

    public static MacBaglami MacYukle(int macId)
    {
        var mac = new MacServisi().Getir(macId) ?? throw MacBulunamadi();
        var turnuva = new TurnuvaServisi().DetayGetir(mac.TurnuvaId) ?? throw MacBulunamadi();
        return new MacBaglami(turnuva, mac, new CanliMacServisi().Durum(macId));
    }

    /// <summary>Olaylar giriş sırasıyla (en eskisi başta), oyuncu nickleriyle.</summary>
    public static List<OlayBilgisi> Olaylar(MacBaglami baglam)
    {
        var (_, mac, durum) = baglam;
        var nickler = mac.Takim1.Oyuncular.Concat(mac.Takim2.Oyuncular).ToDictionary(o => o.Id, o => o.Nick);
        var servis = new OyuncuServisi();

        OyuncuBilgisi? Oyuncu(int? oyuncuId)
        {
            if (oyuncuId is not int id)
                return null;
            // Maçtan sonra takım değiştiren oyuncu iki kadroda da yoktur.
            var nick = nickler.GetValueOrDefault(id) ?? servis.Getir(id)?.Nick;
            return nick is null ? null : new OyuncuBilgisi(id, nick);
        }

        return durum.Olaylar
            .Select(o => new OlayBilgisi(
                o.Id,
                o.Tur == OlayTuru.Gol ? "gol" : "harita",
                o.TakimId,
                Oyuncu(o.OyuncuId),
                Oyuncu(o.AsistOyuncuId),
                o.Dakika,
                o.HaritaAdi,
                o.HaritaSkor1,
                o.HaritaSkor2))
            .ToList();
    }

    public static DogrulamaHatasi MacBulunamadi() =>
        new("Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.", tur: HataTuru.Bulunamadi);

    private static string BransKodu(Oyun oyun) => oyun.BransTuru == BransTuru.SahaSporu ? "saha" : "espor";
}
