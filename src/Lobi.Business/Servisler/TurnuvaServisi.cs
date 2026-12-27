using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

public enum TurnuvaFormati
{
    Lig,
    Eleme
}

/// <summary>Yeni turnuva penceresinden gelen bilgiler. TakimIdleri'nin sırası tohum sırasıdır.</summary>
public record TurnuvaIstegi(
    string Ad,
    int OyunId,
    TurnuvaFormati Format,
    DateTime BaslangicTarihi,
    decimal OdulHavuzu,
    bool CiftDevreli,
    IReadOnlyList<int> TakimIdleri,
    bool KuraCek,
    int? SeriUzunlugu = null)
{
    /// <summary>
    /// Kayıtla kurulan turnuvada onaylanabilecek en fazla takım sayısı; null ise formatın üst sınırı.
    /// Yalnızca <see cref="TurnuvaServisi.KayitliOlustur"/> kullanır.
    /// </summary>
    public int? Kontenjan { get; init; }
}

public class TurnuvaServisi
{
    /// <summary>Maçlar her turda bu saatte başlar (örn. 18:00).</summary>
    public const int MacSaati = 18;

    /// <summary>Verilen formatın oynanabildiği takım sayıları; kayıtla kurulan turnuvanın kontenjanı bunlardan seçilir.</summary>
    public static IReadOnlyList<int> UygunTakimSayilari(TurnuvaFormati format) =>
        BosTurnuva(format, ciftDevreli: false).UygunTakimSayilari();

    private static Turnuva BosTurnuva(TurnuvaFormati format, bool ciftDevreli) => format switch
    {
        TurnuvaFormati.Lig => new LigTurnuvasi { CiftDevreli = ciftDevreli },
        TurnuvaFormati.Eleme => new ElemeTurnuvasi(),
        _ => throw new ArgumentOutOfRangeException(nameof(format), "Bilinmeyen turnuva formatı.")
    };

    public List<Turnuva> Listele()
    {
        using var db = new LobiContext();
        return db.Turnuvalar
            .Include(t => t.Oyun)
            .Include(t => t.Katilimcilar)
            .Include(t => t.Maclar)
            .AsSplitQuery()
            .AsNoTracking()
            .OrderByDescending(t => t.BaslangicTarihi)
            .ThenBy(t => t.Ad)
            .ToList();
    }

    /// <summary>Turnuvayı oyunu, katılımcıları ve maçlarıyla (iki takım dahil) getirir.</summary>
    public Turnuva? DetayGetir(int id)
    {
        using var db = new LobiContext();
        return db.Turnuvalar
            .Include(t => t.Oyun)
            .Include(t => t.Katilimcilar).ThenInclude(k => k.Takim)
            .Include(t => t.Maclar).ThenInclude(m => m.Takim1)
            .Include(t => t.Maclar).ThenInclude(m => m.Takim2)
            .Include(t => t.Maclar).ThenInclude(m => m.Olaylar) // canlı maçın skoru olaylardadır
            .AsSplitQuery()
            .AsNoTrackingWithIdentityResolution()
            .FirstOrDefault(t => t.Id == id);
    }

    /// <summary>
    /// Turnuvayı seçilen formatta oluşturur, takımları ekler ve fikstürü üretir.
    /// Fikstürün nasıl üretileceğine turnuvanın türü karar verir (çok biçimlilik).
    /// </summary>
    public Turnuva Olustur(TurnuvaIstegi istek)
    {
        var turnuva = Yazma.Yap(db => Olustur(db, istek));
        DegisiklikYayini.Bildir();
        return turnuva;
    }

    /// <summary>
    /// Takımları kayıtla toplanacak turnuvayı oluşturur: katılımcısı ve fikstürü yoktur, durumu
    /// "hazırlanıyor"dur. İstekteki takım listesi ve kura seçimi kullanılmaz; kura, kayıtlar kapatılırken çekilir.
    /// </summary>
    public Turnuva KayitliOlustur(TurnuvaIstegi istek)
    {
        var turnuva = Yazma.Yap(db =>
        {
            var yeni = YeniTurnuva(db, istek);
            if (istek.Kontenjan is int kontenjan && !yeni.TakimSayisiUygunMu(kontenjan, out var neden))
                throw new DogrulamaHatasi($"Kontenjan uygun değil. {neden}", nameof(Turnuva.Kontenjan));

            yeni.Kontenjan = istek.Kontenjan;
            db.Turnuvalar.Add(yeni);
            db.SaveChanges();
            return yeni;
        });

        DegisiklikYayini.Bildir();
        return turnuva;
    }

    /// <summary>
    /// Verilen takımları katılımcı olarak sıralar (zaten katılanların yalnızca sırası güncellenir), fikstürü
    /// üretir ve turnuvayı başlatır. Turnuvanın katılımcıları ve maçları yüklü olmalıdır; kaydetmek çağırana aittir.
    /// </summary>
    internal static void FiksturuUret(LobiContext db, Turnuva t, IReadOnlyList<Takim> takimlar, bool kuraCek)
    {
        if (kuraCek)
            takimlar = takimlar.OrderBy(_ => Random.Shared.Next()).ToList();

        for (int i = 0; i < takimlar.Count; i++)
        {
            var takim = takimlar[i];
            var katilimci = t.Katilimcilar.FirstOrDefault(k => k.TakimId == takim.Id);
            if (katilimci is null)
                t.Katilimcilar.Add(new TurnuvaTakim { Takim = takim, TakimId = takim.Id, Sira = i + 1 });
            else
                katilimci.Sira = i + 1;
        }

        foreach (var mac in t.FiksturOlustur(takimlar))
        {
            mac.Tarih = MacTarihi(t, mac.Tur);
            t.Maclar.Add(mac);
        }

        t.Durum = TurnuvaDurumu.DevamEdiyor;
    }

    private static Turnuva Olustur(LobiContext db, TurnuvaIstegi istek)
    {
        var turnuva = YeniTurnuva(db, istek);

        if (!turnuva.TakimSayisiUygunMu(istek.TakimIdleri.Count, out var neden))
            throw new DogrulamaHatasi($"{neden} Şu an {istek.TakimIdleri.Count} takım seçili.", "Takimlar");

        var bulunan = db.Takimlar.Where(t => istek.TakimIdleri.Contains(t.Id)).ToDictionary(t => t.Id);
        var takimlar = istek.TakimIdleri
            .Select(id => bulunan.TryGetValue(id, out var t)
                ? t
                : throw new DogrulamaHatasi("Seçilen takımlardan biri bulunamadı; listeyi yenileyin."))
            .ToList();

        FiksturuUret(db, turnuva, takimlar, istek.KuraCek);
        db.Turnuvalar.Add(turnuva);
        db.SaveChanges();
        return turnuva;
    }

    /// <summary>İstekteki bilgilerle henüz kaydedilmemiş, takımsız turnuvayı kurar.</summary>
    private static Turnuva YeniTurnuva(LobiContext db, TurnuvaIstegi istek)
    {
        var turnuva = BosTurnuva(istek.Format, istek.CiftDevreli);
        turnuva.Ad = istek.Ad;
        turnuva.OyunId = istek.OyunId;
        turnuva.BaslangicTarihi = istek.BaslangicTarihi.Date;
        turnuva.OdulHavuzu = istek.OdulHavuzu;
        turnuva.SeriUzunlugu = istek.SeriUzunlugu;

        if (!db.Oyunlar.Any(o => o.Id == istek.OyunId))
            throw new DogrulamaHatasi("Turnuvanın oyununu seçin.", nameof(Turnuva.OyunId));
        AdBenzersizOlmali(db, turnuva.Ad, haricId: 0);

        return turnuva;
    }

    /// <summary>
    /// Adı, başlangıç tarihini ve ödülü günceller. Başlangıç tarihi kayarsa henüz oynanmamış maçlar da kayar.
    /// Format ve takımlar sonradan değiştirilemez (fikstür bunlara göre üretildi).
    /// </summary>
    public void BilgileriGuncelle(int id, string ad, DateTime baslangicTarihi, decimal odulHavuzu)
    {
        Yazma.Yap(db =>
        {
            var turnuva = db.Turnuvalar.Include(t => t.Maclar).FirstOrDefault(t => t.Id == id)
                ?? throw new DogrulamaHatasi("Turnuva bulunamadı; silinmiş olabilir.");

            turnuva.Ad = ad;
            AdBenzersizOlmali(db, turnuva.Ad, haricId: id);
            turnuva.OdulHavuzu = odulHavuzu;

            var kayma = baslangicTarihi.Date - turnuva.BaslangicTarihi.Date;
            if (kayma != TimeSpan.Zero)
            {
                foreach (var mac in turnuva.Maclar.Where(m => m.Durum != MacDurumu.Oynandi && m.Tarih.HasValue))
                    mac.Tarih = mac.Tarih!.Value + kayma;
                turnuva.BaslangicTarihi = baslangicTarihi.Date;
            }

            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
    }

    /// <summary>Turnuvayı maçları ve katılımcı kayıtlarıyla birlikte siler (takımlar silinmez).</summary>
    public void Sil(int id)
    {
        Yazma.Yap(db =>
        {
            var turnuva = db.Turnuvalar.Find(id)
                ?? throw new DogrulamaHatasi("Turnuva bulunamadı; zaten silinmiş olabilir.");
            db.Turnuvalar.Remove(turnuva);
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
    }

    /// <summary>Bir turun maç tarihi: ilk tur başlangıç günü, sonraki her tur ertesi gün, saat 18:00.</summary>
    public static DateTime MacTarihi(Turnuva turnuva, int tur) =>
        turnuva.BaslangicTarihi.Date.AddDays(tur - 1).AddHours(MacSaati);

    private static void AdBenzersizOlmali(LobiContext db, string ad, int haricId)
    {
        var kucuk = ad.ToLowerInvariant();
        if (db.Turnuvalar.Any(t => t.Id != haricId && t.Ad.ToLower() == kucuk))
            throw new DogrulamaHatasi($"\"{ad}\" adında bir turnuva zaten var.", nameof(Turnuva.Ad));
    }
}
