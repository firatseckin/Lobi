using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>
/// Bir oyuncunun bir maçtaki girilen değerleri; sırası branşın istatistik alanlarıdır
/// (e-sporda Kill, Death, Asist).
/// </summary>
public record IstatistikSatiri(int OyuncuId, int Deger1, int Deger2, int Deger3);

/// <summary>
/// İstatistik giriş tablosunda bir oyuncu. <paramref name="TakimId"/> oyuncu artık iki takımda da
/// değilse, <paramref name="Degerler"/> kayıtlı verisi yoksa null'dır.
/// </summary>
public record IstatistikGirisSatiri(int OyuncuId, string Nick, int? TakimId, IstatistikSatiri? Degerler);

/// <summary>
/// Krallık tablosunun bir satırı. Eşit değerdeki oyuncular aynı sırayı paylaşır; <paramref name="TakimAdi"/>
/// oyuncunun şu anki takımıdır. <paramref name="MacSayisi"/> e-sporda oyuncunun verisi olan, saha sporunda
/// takımının oynadığı maç sayısıdır (<see cref="Brans.TakimMaclariSayilir"/>).
/// </summary>
public record KrallikSatiri(int Sira, int OyuncuId, string Nick, string TakimAdi, decimal Deger, int MacSayisi);

/// <summary>Harita kazanma oranı tablosunun bir satırı: takımın kazandığı ve oynadığı harita sayısı.</summary>
public record HaritaOraniSatiri(int Sira, int TakimId, int Kazanilan, int Oynanan)
{
    public int Yuzde => (int)Math.Round(100.0 * Kazanilan / Oynanan);
}

/// <summary>
/// Oyuncunun istatistik özeti: maç sayısı (<see cref="KrallikSatiri"/> ile aynı kural), alan koduna göre
/// toplamlar ve maç başına ortalamalar (e-sporda toplamlarda ayrıca "KD" oranı bulunur). Sayılacak maç
/// yoksa sözlükler boştur.
/// </summary>
public record OyuncuIstatistikOzeti(
    int MacSayisi,
    IReadOnlyDictionary<string, decimal> Toplamlar,
    IReadOnlyDictionary<string, decimal> MacBasina);

/// <summary>
/// Oyuncu istatistikleri, krallık tabloları ve MVP önerisi. Yalnızca oynanmış maçlar sayılır; değerlerin
/// nereden ve nasıl hesaplanacağına oyunun branşı karar verir (<see cref="Brans"/>).
/// </summary>
public class IstatistikServisi
{
    /// <summary>
    /// Oynanmış bir e-spor maçının istatistiklerini kaydeder. Gönderilen liste maçın tamamıdır: listede
    /// olmayan eski satırlar silinir, boş liste maçın istatistiklerini temizler.
    /// </summary>
    public void IstatistikGir(int macId, IReadOnlyList<IstatistikSatiri> satirlar)
    {
        Yazma.Yap(db => Yaz(db, macId, satirlar));
        DegisiklikYayini.Bildir();
    }

    /// <summary>
    /// <see cref="IstatistikGir"/> kaydının kendisi; işlemi (transaction) ve yayını çağıran yönetir.
    /// Sonuçla birlikte kaydeden <see cref="MacServisi.SonucKaydet"/> de kullanır.
    /// </summary>
    internal static void Yaz(LobiContext db, int macId, IReadOnlyList<IstatistikSatiri> satirlar)
    {
        var mac = db.Maclar.Include(m => m.Turnuva).ThenInclude(t => t.Oyun).FirstOrDefault(m => m.Id == macId)
            ?? throw MacBulunamadi();
        if (mac.Turnuva.Oyun.Brans.GolOlayiKullanir)
            throw new DogrulamaHatasi("Bu branşta istatistikler gol olaylarından hesaplanır; ayrıca girilmez.");
        if (mac.Durum != MacDurumu.Oynandi)
            throw new DogrulamaHatasi("İstatistik yalnızca sonucu girilmiş bir maça eklenebilir.");

        var idler = satirlar.Select(s => s.OyuncuId).ToHashSet();
        if (idler.Count != satirlar.Count)
            throw new DogrulamaHatasi("Aynı oyuncu için iki istatistik satırı girilemez.");

        var mevcut = db.OyuncuMacIstatistikleri.Where(i => i.MacId == macId).ToDictionary(i => i.OyuncuId);
        var oyuncular = db.Oyuncular.Where(o => idler.Contains(o.Id)).ToDictionary(o => o.Id);

        foreach (var satir in satirlar)
        {
            if (!oyuncular.TryGetValue(satir.OyuncuId, out var oyuncu))
                throw new DogrulamaHatasi("Seçilen oyuncu bulunamadı; silinmiş olabilir.");

            if (!mevcut.TryGetValue(satir.OyuncuId, out var kayit))
            {
                // Kayıtlı satır yeniden denetlenmez: oyuncu maçtan sonra takım değiştirmiş olabilir.
                if (oyuncu.TakimId != mac.Takim1Id && oyuncu.TakimId != mac.Takim2Id)
                    throw new DogrulamaHatasi($"{oyuncu.Nick} bu maçtaki takımlardan birinde oynamıyor.");
                kayit = new OyuncuMacIstatistigi { MacId = macId, OyuncuId = satir.OyuncuId };
                db.OyuncuMacIstatistikleri.Add(kayit);
            }

            kayit.Deger1 = satir.Deger1;
            kayit.Deger2 = satir.Deger2;
            kayit.Deger3 = satir.Deger3;
        }

        db.OyuncuMacIstatistikleri.RemoveRange(mevcut.Values.Where(k => !idler.Contains(k.OyuncuId)));
        db.SaveChanges();
    }

    /// <summary>
    /// İstatistik giriş tablosunun satırları: iki takımın bugünkü kadroları ve verisi kayıtlı olup sonradan
    /// kadrodan ayrılmış oyuncular (en sonda). <see cref="IstatistikGir"/> listenin tamamını değiştirdiği
    /// için ayrılan oyuncunun verisi de listede durmalıdır.
    /// </summary>
    public List<IstatistikGirisSatiri> GirisListesi(int macId)
    {
        using var db = new LobiContext();
        var mac = db.Maclar.AsNoTracking().FirstOrDefault(m => m.Id == macId) ?? throw MacBulunamadi();
        var kayitlar = db.OyuncuMacIstatistikleri.AsNoTracking()
            .Where(i => i.MacId == macId)
            .ToDictionary(i => i.OyuncuId, i => new IstatistikSatiri(i.OyuncuId, i.Deger1, i.Deger2, i.Deger3));
        var kayitliIdler = kayitlar.Keys.ToList();

        return db.Oyuncular.AsNoTracking()
            .Where(o => o.TakimId == mac.Takim1Id || o.TakimId == mac.Takim2Id || kayitliIdler.Contains(o.Id))
            .AsEnumerable()
            .OrderBy(o => o.TakimId == mac.Takim1Id ? 0 : o.TakimId == mac.Takim2Id ? 1 : 2)
            .ThenBy(o => o.Id)
            .Select(o => new IstatistikGirisSatiri(
                o.Id,
                o.Nick,
                o.TakimId == mac.Takim1Id || o.TakimId == mac.Takim2Id ? o.TakimId : null,
                kayitlar.GetValueOrDefault(o.Id)))
            .ToList();
    }

    /// <summary>
    /// Oyunun (ya da tek turnuvasının) krallık tablosu. <paramref name="alanKodu"/> branşın
    /// <see cref="Brans.KrallikAlanlari"/> kodlarından biridir ("G", "A", "K", "KD"...).
    /// </summary>
    public List<KrallikSatiri> Krallik(int oyunId, string alanKodu, int? turnuvaId = null, int ilk = 10)
    {
        using var db = new LobiContext();
        var brans = db.Oyunlar.AsNoTracking().FirstOrDefault(o => o.Id == oyunId)?.Brans
            ?? throw new DogrulamaHatasi("Oyun bulunamadı; silinmiş olabilir.");
        var alan = brans.KrallikAlanlari.FirstOrDefault(a => a.Kod == alanKodu)
            ?? throw new DogrulamaHatasi($"{brans.Ad} branşında \"{alanKodu}\" krallığı tutulmuyor.");
        if (ilk < 1)
            throw new DogrulamaHatasi("Listelenecek oyuncu sayısı en az 1 olmalı.");

        var (maclar, satirlar) = VeriyiYukle(db, db.Maclar.Where(m =>
            m.Turnuva.OyunId == oyunId && (turnuvaId == null || m.TurnuvaId == turnuvaId)));
        var toplamlar = brans.Toplamlar(maclar, satirlar);
        var oyuncuIdleri = toplamlar.Keys.ToList();
        var oyuncular = db.Oyuncular
            .Include(o => o.Takim)
            .AsNoTracking()
            .Where(o => oyuncuIdleri.Contains(o.Id))
            .ToDictionary(o => o.Id);
        var macSayilari = MacSayilari(brans, maclar, satirlar, oyuncular.Values);

        // Yükseği iyi olan alanda sıfır listeye girmez; death gibi alanda ise sıfır en iyi değerdir.
        var degerler = toplamlar
            .Select(x => (OyuncuId: x.Key, Deger: x.Value[alan.Kod]))
            .Where(x => !alan.YuksekIyi || x.Deger > 0);
        return Sirala(degerler, alan.YuksekIyi, oyuncular, macSayilari, ilk);
    }

    /// <summary>
    /// Kim kaç maçta MVP seçildi (organizatörün resmi MVP'si); <see cref="KrallikSatiri.Deger"/> MVP sayısıdır.
    /// </summary>
    public List<KrallikSatiri> MvpKralligi(int oyunId, int? turnuvaId = null)
    {
        using var db = new LobiContext();
        var brans = db.Oyunlar.AsNoTracking().FirstOrDefault(o => o.Id == oyunId)?.Brans
            ?? throw new DogrulamaHatasi("Oyun bulunamadı; silinmiş olabilir.", tur: HataTuru.Bulunamadi);

        var (maclar, satirlar) = VeriyiYukle(db, db.Maclar.Where(m =>
            m.Turnuva.OyunId == oyunId && (turnuvaId == null || m.TurnuvaId == turnuvaId)));
        var sayilar = maclar
            .Where(m => m.MvpOyuncuId is not null)
            .GroupBy(m => m.MvpOyuncuId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
        var idler = sayilar.Keys.ToList();
        var oyuncular = db.Oyuncular
            .Include(o => o.Takim)
            .AsNoTracking()
            .Where(o => idler.Contains(o.Id))
            .ToDictionary(o => o.Id);
        // İstatistiği girilmemiş e-spor maçında da MVP seçilebildiği için maç sayısı MVP sayısından az olamaz.
        var macSayilari = MacSayilari(brans, maclar, satirlar, oyuncular.Values)
            .ToDictionary(x => x.Key, x => Math.Max(x.Value, sayilar[x.Key]));

        return Sirala(
            sayilar.Select(x => (x.Key, (decimal)x.Value)), yuksekIyi: true, oyuncular, macSayilari, int.MaxValue);
    }

    /// <summary>
    /// Turnuvadaki takımların harita kazanma oranı; e-sporda maç skoru kazanılan harita sayısıdır. Harita
    /// oynamamış takım listede yer almaz; harita kullanmayan branşta liste boştur.
    /// </summary>
    public List<HaritaOraniSatiri> HaritaOranlari(int turnuvaId)
    {
        using var db = new LobiContext();
        var turnuva = db.Turnuvalar
            .Include(t => t.Oyun)
            .Include(t => t.Katilimcilar).ThenInclude(k => k.Takim)
            .Include(t => t.Maclar)
            .AsSplitQuery()
            .AsNoTracking()
            .FirstOrDefault(t => t.Id == turnuvaId)
            ?? throw new DogrulamaHatasi("Turnuva bulunamadı; silinmiş olabilir.", tur: HataTuru.Bulunamadi);
        if (!turnuva.Oyun.Brans.HaritaKullanir)
            return new List<HaritaOraniSatiri>();

        var oynananlar = turnuva.Maclar.Where(m => m.Durum == MacDurumu.Oynandi).ToList();
        var siralanan = turnuva.Katilimcilar
            .Select(k => (
                k.Takim,
                Kazanilan: oynananlar.Sum(m =>
                    m.Takim1Id == k.TakimId ? m.Skor1!.Value : m.Takim2Id == k.TakimId ? m.Skor2!.Value : 0),
                Oynanan: oynananlar.Where(m => m.Takim1Id == k.TakimId || m.Takim2Id == k.TakimId)
                    .Sum(m => m.Skor1!.Value + m.Skor2!.Value)))
            .Where(x => x.Oynanan > 0)
            .OrderByDescending(x => (double)x.Kazanilan / x.Oynanan)
            .ThenByDescending(x => x.Kazanilan)
            .ThenBy(x => x.Takim.Ad, StringComparer.CurrentCulture);

        var tablo = new List<HaritaOraniSatiri>();
        foreach (var x in siralanan)
        {
            var onceki = tablo.Count > 0 ? tablo[^1] : null;
            // Aynı oran (çapraz çarpımla, yuvarlamadan) aynı sırayı paylaşır.
            int sira = onceki is not null && (long)onceki.Kazanilan * x.Oynanan == (long)x.Kazanilan * onceki.Oynanan
                ? onceki.Sira
                : tablo.Count + 1;
            tablo.Add(new HaritaOraniSatiri(sira, x.Takim.Id, x.Kazanilan, x.Oynanan));
        }

        return tablo;
    }

    /// <summary>Değerleri sıraya dizer; eşit değerdeki oyuncular aynı sırayı paylaşır.</summary>
    private static List<KrallikSatiri> Sirala(
        IEnumerable<(int OyuncuId, decimal Deger)> degerler,
        bool yuksekIyi,
        IReadOnlyDictionary<int, Oyuncu> oyuncular,
        IReadOnlyDictionary<int, int> macSayilari,
        int ilk)
    {
        var siralanan = degerler
            .OrderBy(x => yuksekIyi ? -x.Deger : x.Deger)
            .ThenBy(x => macSayilari[x.OyuncuId])
            .ThenBy(x => oyuncular[x.OyuncuId].Nick, StringComparer.CurrentCulture)
            .ThenBy(x => x.OyuncuId)
            .Take(ilk);

        var tablo = new List<KrallikSatiri>();
        foreach (var (oyuncuId, deger) in siralanan)
        {
            int sira = tablo.Count > 0 && tablo[^1].Deger == deger ? tablo[^1].Sira : tablo.Count + 1;
            var oyuncu = oyuncular[oyuncuId];
            tablo.Add(new KrallikSatiri(sira, oyuncuId, oyuncu.Nick, oyuncu.Takim.Ad, deger, macSayilari[oyuncuId]));
        }

        return tablo;
    }

    /// <summary>
    /// Oyuncunun tek maçtaki değerleri (alan kodu → değer). Maç oynanmadıysa ya da oyuncunun o maçta
    /// verisi yoksa null.
    /// </summary>
    public IReadOnlyDictionary<string, decimal>? MacDegerleri(int macId, int oyuncuId)
    {
        using var db = new LobiContext();
        var brans = db.Maclar
            .Include(m => m.Turnuva).ThenInclude(t => t.Oyun)
            .AsNoTracking()
            .FirstOrDefault(m => m.Id == macId)
            ?.Turnuva.Oyun.Brans
            ?? throw MacBulunamadi();

        var (maclar, satirlar) = VeriyiYukle(db, db.Maclar.Where(m => m.Id == macId));
        return brans.Toplamlar(maclar, satirlar).GetValueOrDefault(oyuncuId);
    }

    /// <summary>Oyuncunun şu anki takımının oyunundaki istatistik özeti.</summary>
    public OyuncuIstatistikOzeti OyuncuOzeti(int oyuncuId)
    {
        using var db = new LobiContext();
        return Ozet(db, oyuncuId);
    }

    internal static OyuncuIstatistikOzeti Ozet(LobiContext db, int oyuncuId)
    {
        var oyuncu = db.Oyuncular
            .Include(o => o.Takim).ThenInclude(t => t.Oyun)
            .AsNoTracking()
            .FirstOrDefault(o => o.Id == oyuncuId)
            ?? throw new DogrulamaHatasi("Oyuncu bulunamadı; silinmiş olabilir.");
        var brans = oyuncu.Takim.Oyun.Brans;
        int oyunId = oyuncu.Takim.OyunId;

        var (maclar, satirlar) = VeriyiYukle(db, db.Maclar.Where(m => m.Turnuva.OyunId == oyunId));
        int macSayisi = MacSayilari(brans, maclar, satirlar, [oyuncu])[oyuncuId];
        if (macSayisi == 0)
            return new OyuncuIstatistikOzeti(0, new Dictionary<string, decimal>(), new Dictionary<string, decimal>());

        // Takımı oynamış ama kendisi gol ya da asist yapmamış oyuncunun değerleri sıfırdır.
        var toplamlar = brans.Toplamlar(maclar, satirlar).GetValueOrDefault(oyuncuId)
            ?? brans.IstatistikAlanlari.ToDictionary(a => a.Kod, _ => 0m);
        var macBasina = brans.IstatistikAlanlari.ToDictionary(
            a => a.Kod,
            a => Math.Round(toplamlar[a.Kod] / macSayisi, 2, MidpointRounding.AwayFromZero));
        return new OyuncuIstatistikOzeti(macSayisi, toplamlar, macBasina);
    }

    /// <summary>Maçın verisine göre önerilen MVP; öneri yoksa null. Kaydetmez, organizatör onaylar.</summary>
    public int? MvpOnerisi(int macId)
    {
        using var db = new LobiContext();
        var mac = OneriIcinYukle(db, macId);
        var satirlar = db.OyuncuMacIstatistikleri.AsNoTracking().Where(i => i.MacId == macId).ToList();

        return mac.Turnuva.Oyun.Brans.MvpOner(mac, satirlar);
    }

    /// <summary>
    /// Sonuç ekranında yazılan, henüz kaydedilmemiş skor ve istatistiklere göre önerilen MVP. Saha sporunda
    /// öneri maçın gol olaylarından çıkar, <paramref name="satirlar"/> kullanılmaz.
    /// </summary>
    public int? MvpOnerisi(int macId, int skor1, int skor2, IReadOnlyList<IstatistikSatiri> satirlar)
    {
        using var db = new LobiContext();
        var mac = OneriIcinYukle(db, macId);
        var girilenler = satirlar
            .Select(s => new OyuncuMacIstatistigi
            {
                MacId = macId,
                OyuncuId = s.OyuncuId,
                Deger1 = s.Deger1,
                Deger2 = s.Deger2,
                Deger3 = s.Deger3
            })
            .ToList();

        return mac.Turnuva.Oyun.Brans.MvpOner(mac, skor1, skor2, girilenler);
    }

    private static Mac OneriIcinYukle(LobiContext db, int macId) =>
        db.Maclar
            .Include(m => m.Turnuva).ThenInclude(t => t.Oyun)
            .Include(m => m.Takim1).ThenInclude(t => t.Oyuncular)
            .Include(m => m.Takim2).ThenInclude(t => t.Oyuncular)
            .Include(m => m.Olaylar)
            .AsSplitQuery()
            .AsNoTrackingWithIdentityResolution()
            .FirstOrDefault(m => m.Id == macId)
        ?? throw MacBulunamadi();

    /// <summary>Sorgudaki maçlardan oynanmış olanları (olaylarıyla) ve onların istatistik satırlarını yükler.</summary>
    private static (List<Mac> Maclar, List<OyuncuMacIstatistigi> Satirlar) VeriyiYukle(LobiContext db, IQueryable<Mac> maclar)
    {
        var oynananlar = maclar.Where(m => m.Durum == MacDurumu.Oynandi);
        return (
            oynananlar.Include(m => m.Olaylar).AsNoTracking().ToList(),
            db.OyuncuMacIstatistikleri.AsNoTracking().Where(i => oynananlar.Any(m => m.Id == i.MacId)).ToList());
    }

    /// <summary>
    /// Verilen oyuncuların maç sayıları: verisi olan maçlar ve, branş öyle sayıyorsa, takımının oynadığı
    /// diğer maçlar. Verisi olan maçlar hep sayıldığı için transfer olan oyuncunun eski maçları kaybolmaz.
    /// </summary>
    private static Dictionary<int, int> MacSayilari(
        Brans brans, List<Mac> maclar, List<OyuncuMacIstatistigi> satirlar, IEnumerable<Oyuncu> oyuncular)
    {
        var macSatirlari = satirlar.ToLookup(s => s.MacId);
        var verisiOlanlar = maclar.ToDictionary(m => m.Id, m => brans.Toplamlar([m], macSatirlari[m.Id].ToList()));

        return oyuncular.ToDictionary(o => o.Id, o => maclar.Count(m =>
            verisiOlanlar[m.Id].ContainsKey(o.Id)
            || brans.TakimMaclariSayilir && (m.Takim1Id == o.TakimId || m.Takim2Id == o.TakimId)));
    }

    private static DogrulamaHatasi MacBulunamadi() =>
        new("Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.");
}
