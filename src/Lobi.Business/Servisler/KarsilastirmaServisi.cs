using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>Karşılaştırmada bir takımın özeti.</summary>
public record TakimOzeti(
    Takim Takim,
    Istatistik Istatistik,
    IReadOnlyList<MacSonucu> SonBesMac,
    int Endeks,
    int EndeksSirasi,
    int OyundakiTakimSayisi,
    int SampiyonlukSayisi,
    KadroSatiri? MvpLideri,
    PuanSatiri? Puan);

/// <summary>İki takımın yan yana karşılaştırması; bir maç için yapıldıysa maç ve turnuvası da yüklüdür.</summary>
public record Karsilastirma(
    TakimOzeti Takim1,
    TakimOzeti Takim2,
    KazanmaSansi Sans,
    IReadOnlyList<TakimMaci> AralarindakiMaclar,
    Mac? Mac,
    string? TurAdi,
    IReadOnlyList<string> OrnekSkorlar)
{
    public double Takim1Olasiligi => Sans.Olasilik1;

    public double Takim2Olasiligi => 1 - Takim1Olasiligi;

    /// <summary>Maç lig maçıysa beraberlik olabilir; eleme maçında ya da maçsız karşılaştırmada olamaz.</summary>
    public bool BeraberlikOlabilir => Mac?.Turnuva is LigTurnuvasi;
}

/// <summary>
/// İki takımı karşılaştırır: Lobi endeksi ve kazanma olasılığı, istatistikler, form, kupalar,
/// aralarındaki maçlar ve (lig maçıysa) puan durumundaki yerleri. AI tahmininin girdisi de budur.
/// </summary>
public class KarsilastirmaServisi
{
    private readonly ProfilServisi _profilServisi = new();

    /// <summary>Bir maçın iki takımını karşılaştırır; maçın kendisi endeks hesabına katılmaz.</summary>
    public Karsilastirma MacIcin(int macId)
    {
        using var db = new LobiContext();
        var mac = db.Maclar
            .Include(m => m.Turnuva).ThenInclude(t => t.Oyun)
            .Include(m => m.Turnuva).ThenInclude(t => t.Katilimcilar).ThenInclude(k => k.Takim)
            .Include(m => m.Turnuva).ThenInclude(t => t.Maclar)
            .Include(m => m.Takim1)
            .Include(m => m.Takim2)
            .AsSplitQuery()
            .AsNoTrackingWithIdentityResolution()
            .FirstOrDefault(m => m.Id == macId)
            ?? throw new DogrulamaHatasi("Maç bulunamadı; silinmiş olabilir.");

        return Olustur(db, mac.Takim1Id, mac.Takim2Id, mac);
    }

    /// <summary>Herhangi bir maçtan bağımsız olarak aynı oyundaki iki takımı karşılaştırır.</summary>
    public Karsilastirma Takimlar(int takim1Id, int takim2Id)
    {
        if (takim1Id == takim2Id)
            throw new DogrulamaHatasi("Karşılaştırmak için iki farklı takım seçin.");

        using var db = new LobiContext();
        var oyunlar = db.Takimlar.Where(t => t.Id == takim1Id || t.Id == takim2Id).Select(t => t.OyunId).ToList();
        if (oyunlar.Count != 2)
            throw new DogrulamaHatasi("Takımlardan biri bulunamadı; silinmiş olabilir.");
        if (oyunlar[0] != oyunlar[1])
            throw new DogrulamaHatasi("Yalnızca aynı oyunun takımları karşılaştırılabilir.");

        return Olustur(db, takim1Id, takim2Id, null);
    }

    private Karsilastirma Olustur(LobiContext db, int takim1Id, int takim2Id, Mac? mac)
    {
        var profil1 = _profilServisi.TakimProfili(takim1Id);
        var profil2 = _profilServisi.TakimProfili(takim2Id);
        int oyunId = profil1.Takim.OyunId;

        // Endeks: oyundaki oynanmış maçlar; bir maç için yapıldıysa o maça girerkenki hali ("kim bildi" ile aynı kural).
        int? haricMacId = mac?.Id;
        var oynananlar = db.Maclar
            .Where(m => m.Turnuva.OyunId == oyunId && m.Durum == MacDurumu.Oynandi && m.Id != haricMacId)
            .AsNoTracking()
            .ToList();
        var endeksler = LobiEndeksi.Hesapla(mac is null ? oynananlar : LobiEndeksi.MacOncekiler(oynananlar, mac));
        var oyunTakimlari = db.Takimlar.Where(t => t.OyunId == oyunId).Select(t => t.Id).ToList();
        var siralama = oyunTakimlari
            .OrderByDescending(id => endeksler.GetValueOrDefault(id, LobiEndeksi.BaslangicPuani))
            .ToList();

        double e1 = endeksler.GetValueOrDefault(takim1Id, LobiEndeksi.BaslangicPuani);
        double e2 = endeksler.GetValueOrDefault(takim2Id, LobiEndeksi.BaslangicPuani);

        // Maç oynanmışsa ekran "maç öncesi" durumu gösterir: maçın kendisi istatistiğe, forma,
        // puan durumuna ve (bu turnuvanın) kupa sayısına katılmaz.
        bool macOynandi = mac?.Durum == MacDurumu.Oynandi;

        List<PuanSatiri>? tablo = mac?.Turnuva is LigTurnuvasi lig
            ? lig.PuanDurumuHesapla(lig.Katilimcilar.Select(k => k.Takim), lig.Maclar.Where(m => m.Id != haricMacId))
            : null;

        TakimOzeti Ozet(TakimProfili p, double endeks)
        {
            var maclar = p.Maclar.Where(m => m.MacId != haricMacId).ToList();
            var sonBes = maclar.Where(m => m.Sonuc != MacSonucu.Oynanmadi).Take(5).Select(m => m.Sonuc).Reverse().ToList();
            int kupa = p.Turnuvalar.Count(t => t.Sampiyon && !(macOynandi && t.TurnuvaId == mac!.TurnuvaId));

            return new TakimOzeti(
                p.Takim,
                Istatistik.Hesapla(maclar),
                sonBes,
                (int)Math.Round(endeks),
                siralama.IndexOf(p.Takim.Id) + 1,
                oyunTakimlari.Count,
                kupa,
                p.Kadro.Where(k => k.MvpSayisi > 0).OrderByDescending(k => k.MvpSayisi).FirstOrDefault(),
                tablo?.FirstOrDefault(s => s.Takim.Id == p.Takim.Id));
        }

        var aralarinda = profil1.Maclar
            .Where(m => m.Rakip.Id == takim2Id && m.Sonuc != MacSonucu.Oynanmadi && m.MacId != haricMacId)
            .ToList();

        // AI'a skor biçimini göstermek için örnek skorlar: önce bu turnuvadan, yoksa aynı oyundan.
        var ornekKaynak = mac?.Turnuva.Maclar.Where(m => m.Durum == MacDurumu.Oynandi).ToList() is { Count: > 0 } turnuvaMaclari
            ? turnuvaMaclari
            : oynananlar;
        var ornekler = ornekKaynak
            .Select(m => $"{Math.Max(m.Skor1!.Value, m.Skor2!.Value)}-{Math.Min(m.Skor1!.Value, m.Skor2!.Value)}")
            .Distinct()
            .Take(6)
            .ToList();

        return new Karsilastirma(
            Ozet(profil1, e1),
            Ozet(profil2, e2),
            LobiEndeksi.Sans(e1, e2),
            aralarinda,
            mac,
            mac is null ? null : mac.Turnuva.TurAdi(mac.Tur),
            ornekler);
    }
}
