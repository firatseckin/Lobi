using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>Grafiklerde kullanılan etiket-değer çifti.</summary>
public record EtiketDeger(string Etiket, int Deger);

/// <summary>Bir takımın galibiyet sayısı (en çok kazananlar grafiği).</summary>
public record TakimGalibiyeti(Takim Takim, int Galibiyet, int Oynanan)
{
    public string TakimAdi => Takim.Ad;
}

/// <summary>Devam eden bir turnuvanın ilerlemesi.</summary>
public record TurnuvaIlerlemesi(int TurnuvaId, string TurnuvaAdi, string OyunAdi, int Oynanan, int Toplam)
{
    public int Kalan => Toplam - Oynanan;
}

/// <summary>Ana sayfadaki maç listeleri için bir satır; canlı maçta skor o anki skordur.</summary>
public record PanoMaci(int MacId, int TurnuvaId, string TurnuvaAdi, string TurAdi, string OyunKisaltma,
    DateTime? Tarih, Takim Takim1, Takim Takim2, int? Skor1, int? Skor2, bool Canli)
{
    public int? SeriUzunlugu { get; init; }

    /// <summary>E-sporda şu an kaçıncı haritanın oynandığı; maç canlı değilse ya da seri bittiyse null.</summary>
    public int? CanliHarita { get; init; }

    /// <summary>Canlı maçta seri belli olmuş, maç bitirilmeyi bekliyor.</summary>
    public bool SeriBitti { get; init; }

    public bool Oynandi => !Canli && Skor1 is not null;
}

/// <summary>
/// Ana sayfadaki bir turnuva satırı. Fikstürü olan turnuvada <paramref name="Dolu"/> oynanan, <paramref name="Toplam"/>
/// bütün maçlardır; kaydı sürende (<paramref name="Kayitta"/>) onaylı takım sayısı ve kontenjan.
/// </summary>
/// <param name="KayitAcik">Kayıt bağlantısı açılmış mı.</param>
public record PanoTurnuvasi(int TurnuvaId, string Ad, int Dolu, int Toplam, bool Kayitta, bool KayitAcik)
{
    public double Oran => Toplam == 0 ? 0 : Math.Min(1, Dolu / (double)Toplam);
}

/// <summary>Henüz maç yokken kullanıcının sıradaki işi.</summary>
public enum PanoAdimi
{
    OyunEkle,
    TurnuvaKur,

    /// <summary>Kaydı süren turnuva var; takımlar toplanınca fikstür oluşturulacak.</summary>
    KayitlariTopla
}

/// <summary>Biten bir turnuva ve şampiyonu.</summary>
public record PanoSampiyonu(int TurnuvaId, string TurnuvaAdi, string OyunAdi, Takim Takim, DateTime? Tarih);

/// <summary>Ana sayfanın tüm verisi; tek seferde hesaplanır.</summary>
public record PanoVerisi(
    int OyunSayisi,
    int TakimSayisi,
    int OyuncuSayisi,
    int AktifTurnuva,
    int TamamlananTurnuva,
    int OynananMac,
    int BekleyenMac,
    IReadOnlyList<EtiketDeger> OyunlaraGoreTakimlar,
    IReadOnlyList<TakimGalibiyeti> EnCokKazananlar,
    IReadOnlyList<TurnuvaIlerlemesi> AktifTurnuvalar,
    IReadOnlyList<PanoMaci> YaklasanMaclar,
    IReadOnlyList<PanoMaci> SonSonuclar,
    IReadOnlyList<PanoSampiyonu> SonSampiyonlar,
    IReadOnlyList<PanoTurnuvasi> Turnuvalar)
{
    /// <summary>Ana sayfanın büyük maçı: canlı maç, yoksa sıradaki, o da yoksa son oynanan.</summary>
    public PanoMaci? OneCikan => YaklasanMaclar.FirstOrDefault() ?? SonSonuclar.FirstOrDefault();

    public PanoAdimi Adim =>
        OyunSayisi == 0 ? PanoAdimi.OyunEkle
        : Turnuvalar.Any(t => t.Kayitta) ? PanoAdimi.KayitlariTopla
        : PanoAdimi.TurnuvaKur;

    /// <summary>
    /// Öne çıkanın altındaki liste: önce canlı ve sıradaki maçlar, sonra son sonuçlar. Üç satırdan itibaren her üç
    /// satırdan biri sonuçlara ayrılır; bir taraf az gelirse yerini öteki doldurur.
    /// </summary>
    public IReadOnlyList<PanoMaci> DigerMaclar(int enCok)
    {
        int? haric = OneCikan?.MacId;
        var sirada = YaklasanMaclar.Where(m => m.MacId != haric).ToList();
        var sonuclar = SonSonuclar.Where(m => m.MacId != haric).ToList();
        int sonucYeri = Math.Min(sonuclar.Count, enCok / 3);
        var ilk = sirada.Take(enCok - sonucYeri).ToList();
        return [.. ilk, .. sonuclar.Take(enCok - ilk.Count)];
    }
}

/// <summary>Ana sayfa (pano) için özet bilgileri ve listeleri hazırlar.</summary>
public class PanoServisi
{
    public PanoVerisi Getir(int listeUzunlugu = 6)
    {
        using var db = new LobiContext();

        var oyunlar = db.Oyunlar
            .OrderBy(o => o.Ad)
            .Select(o => new EtiketDeger(o.Ad, o.Takimlar.Count))
            .ToList();

        var turnuvalar = db.Turnuvalar
            .Include(t => t.Oyun)
            .Include(t => t.Katilimcilar).ThenInclude(k => k.Takim)
            .Include(t => t.Maclar).ThenInclude(m => m.Olaylar)
            .AsSplitQuery()
            .AsNoTrackingWithIdentityResolution()
            .ToList();

        // Takımlar katılımcılardan yüklendi; maçların takım bağlantıları kimliğe göre kurulur.
        var takimlar = turnuvalar.SelectMany(t => t.Katilimcilar).Select(k => k.Takim)
            .DistinctBy(t => t.Id).ToDictionary(t => t.Id);
        var maclar = turnuvalar.SelectMany(t => t.Maclar.Select(m => (Turnuva: t, Mac: m))).ToList();
        var oynanan = maclar.Where(x => x.Mac.Durum == MacDurumu.Oynandi).ToList();

        var enCokKazananlar = oynanan
            .SelectMany(x => new[] { x.Mac.Takim1Id, x.Mac.Takim2Id }.Select(id => (Id: id, Kazandi: KazananId(x.Mac) == id)))
            .GroupBy(x => x.Id)
            .Select(g => new TakimGalibiyeti(takimlar[g.Key], g.Count(x => x.Kazandi), g.Count()))
            .Where(t => t.Galibiyet > 0)
            .OrderByDescending(t => t.Galibiyet).ThenBy(t => t.Oynanan).ThenBy(t => t.TakimAdi)
            .Take(listeUzunlugu)
            .ToList();

        var aktifler = turnuvalar
            .Where(t => t.Durum != TurnuvaDurumu.Tamamlandi && t.Maclar.Count > 0)
            .OrderByDescending(t => t.BaslangicTarihi).ThenBy(t => t.Ad)
            .Take(5)
            .Select(t => new TurnuvaIlerlemesi(t.Id, t.Ad, t.Oyun.Ad,
                t.Maclar.Count(m => m.Durum == MacDurumu.Oynandi), t.Maclar.Count))
            .ToList();

        var acikKayitlar = db.ErisimAnahtarlari
            .Where(a => a.Tur == ErisimTuru.Kayit && a.Aktif && a.TurnuvaId != null)
            .Select(a => a.TurnuvaId!.Value)
            .ToHashSet();
        var surenler = turnuvalar
            .Where(t => t.Durum != TurnuvaDurumu.Tamamlandi)
            .OrderByDescending(t => t.Maclar.Count > 0).ThenByDescending(t => t.BaslangicTarihi).ThenBy(t => t.Ad)
            .Select(t => t.Maclar.Count > 0
                ? new PanoTurnuvasi(t.Id, t.Ad, t.Maclar.Count(m => m.Durum == MacDurumu.Oynandi), t.Maclar.Count, false, false)
                : new PanoTurnuvasi(t.Id, t.Ad, t.Katilimcilar.Count, t.Kontenjan ?? t.EnFazlaTakim, true, acikKayitlar.Contains(t.Id)))
            .ToList();

        var yaklasan = maclar
            .Where(x => x.Mac.Durum != MacDurumu.Oynandi && x.Turnuva.Durum != TurnuvaDurumu.Tamamlandi)
            // Canlı maçlar listenin başında durur; kısa listede kesilip kaybolmazlar.
            .OrderByDescending(x => x.Mac.Durum == MacDurumu.Canli)
            .ThenBy(x => x.Mac.Tarih ?? DateTime.MaxValue).ThenBy(x => x.Mac.Tur).ThenBy(x => x.Mac.EslesmeNo)
            .Take(listeUzunlugu)
            .Select(x => PanoMaciOlustur(x.Turnuva, x.Mac, takimlar))
            .ToList();

        var sonSonuclar = oynanan
            .OrderByDescending(x => x.Mac.Tarih ?? DateTime.MinValue).ThenByDescending(x => x.Mac.Id)
            .Take(listeUzunlugu)
            .Select(x => PanoMaciOlustur(x.Turnuva, x.Mac, takimlar))
            .ToList();

        var sampiyonlar = turnuvalar
            .Where(t => t.Durum == TurnuvaDurumu.Tamamlandi)
            .Select(t => (Turnuva: t, Sampiyon: SampiyonuBul(t, takimlar), Tarih: t.Maclar.Max(m => m.Tarih)))
            .Where(x => x.Sampiyon is not null)
            .OrderByDescending(x => x.Tarih ?? DateTime.MinValue)
            .Take(listeUzunlugu)
            .Select(x => new PanoSampiyonu(x.Turnuva.Id, x.Turnuva.Ad, x.Turnuva.Oyun.Ad, x.Sampiyon!, x.Tarih))
            .ToList();

        return new PanoVerisi(
            oyunlar.Count,
            db.Takimlar.Count(),
            db.Oyuncular.Count(),
            turnuvalar.Count(t => t.Durum != TurnuvaDurumu.Tamamlandi),
            turnuvalar.Count(t => t.Durum == TurnuvaDurumu.Tamamlandi),
            oynanan.Count,
            maclar.Count - oynanan.Count,
            oyunlar,
            enCokKazananlar,
            aktifler,
            yaklasan,
            sonSonuclar,
            sampiyonlar,
            surenler);
    }

    private static int? KazananId(Mac mac) =>
        mac.Skor1 > mac.Skor2 ? mac.Takim1Id : mac.Skor2 > mac.Skor1 ? mac.Takim2Id : null;

    private static PanoMaci PanoMaciOlustur(Turnuva turnuva, Mac mac, IReadOnlyDictionary<int, Takim> takimlar)
    {
        bool canli = mac.Durum == MacDurumu.Canli;
        bool seriBitti = canli && turnuva.SeriBittiMi(mac.CanliSkor.Skor1, mac.CanliSkor.Skor2);
        return new(mac.Id, turnuva.Id, turnuva.Ad, turnuva.TurAdi(mac.Tur), turnuva.Oyun.Kisaltma, mac.Tarih,
            takimlar[mac.Takim1Id], takimlar[mac.Takim2Id],
            canli ? mac.CanliSkor.Skor1 : mac.Skor1, canli ? mac.CanliSkor.Skor2 : mac.Skor2, canli)
        {
            SeriUzunlugu = turnuva.SeriUzunlugu,
            SeriBitti = seriBitti,
            CanliHarita = canli && !seriBitti && turnuva.Oyun.Brans.HaritaKullanir
                ? mac.Olaylar.Count(o => o.Tur == OlayTuru.Harita) + 1
                : null
        };
    }

    private static Takim? SampiyonuBul(Turnuva turnuva, IReadOnlyDictionary<int, Takim> takimlar)
    {
        // Sampiyon hesabı maçların takım bağlantılarına bakar; kimlikten bağlanmamış olabileceği için önce bağlanır.
        foreach (var mac in turnuva.Maclar)
        {
            mac.Takim1 ??= takimlar[mac.Takim1Id];
            mac.Takim2 ??= takimlar[mac.Takim2Id];
        }

        return MacServisi.Sampiyon(turnuva) is { } s ? takimlar[s.Id] : null;
    }
}
