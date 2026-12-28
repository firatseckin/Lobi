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
/// oyuncu takımdayken oynanan maçların sayısıdır (<see cref="Brans.TakimMaclariSayilir"/>).
/// </summary>
public record KrallikSatiri(int Sira, int OyuncuId, string Nick, string TakimAdi, decimal Deger, int MacSayisi);

/// <summary>Harita kazanma oranı tablosunun bir satırı: takımın kazandığı ve oynadığı harita sayısı.</summary>
public record HaritaOraniSatiri(int Sira, int TakimId, int Kazanilan, int Oynanan)
{
    public int Yuzde => (int)Math.Round(100.0 * Kazanilan / Oynanan);
}

/// <summary>
/// Krallıklar ekranının bir satırı: sıralama, oyuncunun şu anki takımı ve aynı kapsamdaki bütün toplamları
/// (alan kodu → değer; MVP seçilmiş ama istatistiği girilmemiş oyuncuda boş).
/// </summary>
public record KrallikAyrintisi(KrallikSatiri Satir, Takim Takim, IReadOnlyDictionary<string, decimal> Toplamlar);

/// <summary>Harita kazanma oranı satırı ve takımı.</summary>
public record TakimHaritaOrani(HaritaOraniSatiri Satir, Takim Takim);

/// <summary>Takım kadrosunun bir istatistik alanındaki en iyi oyuncusu.</summary>
public record TakimLideri(IstatistikAlani Alan, int OyuncuId, string Nick, decimal Deger);

/// <summary>
/// Takım profilindeki istatistikler: kadrodaki her oyuncunun özeti (oyuncuId → özet) ve verisi olan alanların
/// liderleri. Yalnızca bu takım için yapılanlar sayılır; transfer olan oyuncunun önceki takımındaki değerleri girmez.
/// </summary>
public record TakimIstatistikleri(
    IReadOnlyDictionary<int, OyuncuIstatistikOzeti> Oyuncular,
    IReadOnlyList<TakimLideri> Liderler);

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
        var macSayilari = MacSayilari(db, brans, maclar, satirlar, oyuncular.Keys);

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
        var macSayilari = MacSayilari(db, brans, maclar, satirlar, oyuncular.Keys)
            .ToDictionary(x => x.Key, x => Math.Max(x.Value, sayilar[x.Key]));

        return Sirala(
            sayilar.Select(x => (x.Key, (decimal)x.Value)), yuksekIyi: true, oyuncular, macSayilari, int.MaxValue);
    }

    /// <summary>
    /// Krallıklar ekranındaki oyuncu tablosu. <paramref name="kod"/> branşın <see cref="Brans.Kralliklar"/>
    /// kodlarından biridir; sıralama <see cref="Krallik"/> ve <see cref="MvpKralligi"/> ile aynıdır.
    /// </summary>
    public List<KrallikAyrintisi> KrallikAyrintilari(int oyunId, string kod, int? turnuvaId = null, int ilk = 10)
    {
        var satirlar = kod == KrallikTuru.MvpKodu
            ? MvpKralligi(oyunId, turnuvaId).Take(ilk).ToList()
            : Krallik(oyunId, kod, turnuvaId, ilk);
        if (satirlar.Count == 0)
            return new List<KrallikAyrintisi>();

        using var db = new LobiContext();
        var brans = db.Oyunlar.AsNoTracking().First(o => o.Id == oyunId).Brans;
        var (maclar, veriler) = VeriyiYukle(db, db.Maclar.Where(m =>
            m.Turnuva.OyunId == oyunId && (turnuvaId == null || m.TurnuvaId == turnuvaId)));
        var toplamlar = brans.Toplamlar(maclar, veriler);
        var idler = satirlar.Select(s => s.OyuncuId).ToList();
        var takimlar = db.Oyuncular
            .Include(o => o.Takim)
            .AsNoTracking()
            .Where(o => idler.Contains(o.Id))
            .ToDictionary(o => o.Id, o => o.Takim);

        return satirlar
            .Where(s => takimlar.ContainsKey(s.OyuncuId)) // iki sorgu arasında silinmiş olabilir
            .Select(s => new KrallikAyrintisi(
                s, takimlar[s.OyuncuId], toplamlar.GetValueOrDefault(s.OyuncuId) ?? new Dictionary<string, decimal>()))
            .ToList();
    }

    /// <summary>Turnuvadaki takımların harita kazanma oranı; kuralı <see cref="HaritaSiralamasi"/> anlatır.</summary>
    public List<HaritaOraniSatiri> HaritaOranlari(int turnuvaId)
    {
        using var db = new LobiContext();
        var turnuva = db.Turnuvalar.AsNoTracking().FirstOrDefault(t => t.Id == turnuvaId)
            ?? throw new DogrulamaHatasi("Turnuva bulunamadı; silinmiş olabilir.", tur: HataTuru.Bulunamadi);
        return HaritaSiralamasi(turnuva.OyunId, turnuvaId).Select(s => s.Satir).ToList();
    }

    /// <summary>
    /// Oyundaki (ya da tek turnuvasındaki) takımların harita kazanma oranı; e-sporda maç skoru kazanılan harita
    /// sayısıdır. Harita oynamamış takım listede yer almaz; harita kullanmayan branşta liste boştur.
    /// </summary>
    public List<TakimHaritaOrani> HaritaSiralamasi(int oyunId, int? turnuvaId = null)
    {
        using var db = new LobiContext();
        var brans = db.Oyunlar.AsNoTracking().FirstOrDefault(o => o.Id == oyunId)?.Brans
            ?? throw new DogrulamaHatasi("Oyun bulunamadı; silinmiş olabilir.", tur: HataTuru.Bulunamadi);
        if (!brans.HaritaKullanir)
            return new List<TakimHaritaOrani>();

        var oynananlar = db.Maclar
            .Include(m => m.Takim1)
            .Include(m => m.Takim2)
            .AsNoTracking()
            .Where(m => m.Durum == MacDurumu.Oynandi && m.Turnuva.OyunId == oyunId
                && (turnuvaId == null || m.TurnuvaId == turnuvaId))
            .ToList();
        var siralanan = oynananlar
            .SelectMany(m => new[]
            {
                (Takim: m.Takim1, Kazanilan: m.Skor1!.Value, Oynanan: m.Skor1!.Value + m.Skor2!.Value),
                (Takim: m.Takim2, Kazanilan: m.Skor2!.Value, Oynanan: m.Skor1!.Value + m.Skor2!.Value)
            })
            .GroupBy(x => x.Takim.Id)
            .Select(g => (g.First().Takim, Kazanilan: g.Sum(x => x.Kazanilan), Oynanan: g.Sum(x => x.Oynanan)))
            .Where(x => x.Oynanan > 0)
            .OrderByDescending(x => (double)x.Kazanilan / x.Oynanan)
            .ThenByDescending(x => x.Kazanilan)
            .ThenBy(x => x.Takim.Ad, StringComparer.CurrentCulture);

        var tablo = new List<TakimHaritaOrani>();
        foreach (var x in siralanan)
        {
            var onceki = tablo.Count > 0 ? tablo[^1].Satir : null;
            // Aynı oran (çapraz çarpımla, yuvarlamadan) aynı sırayı paylaşır.
            int sira = onceki is not null && (long)onceki.Kazanilan * x.Oynanan == (long)x.Kazanilan * onceki.Oynanan
                ? onceki.Sira
                : tablo.Count + 1;
            tablo.Add(new TakimHaritaOrani(new HaritaOraniSatiri(sira, x.Takim.Id, x.Kazanilan, x.Oynanan), x.Takim));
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
    /// <param name="sonMac">Verilirse yalnızca oyuncunun sayılan en yeni bu kadar maçı ("son 5 maçta 1.24 K/D").</param>
    public OyuncuIstatistikOzeti OyuncuOzeti(int oyuncuId, int? sonMac = null)
    {
        using var db = new LobiContext();
        return Ozet(db, oyuncuId, sonMac);
    }

    /// <summary>Takımın bugünkü kadrosunun istatistikleri ve her alandaki lideri.</summary>
    public TakimIstatistikleri TakimIstatistikleri(int takimId)
    {
        using var db = new LobiContext();
        var takim = db.Takimlar
            .Include(t => t.Oyun)
            .Include(t => t.Oyuncular)
            .AsNoTrackingWithIdentityResolution()
            .FirstOrDefault(t => t.Id == takimId)
            ?? throw new DogrulamaHatasi("Takım bulunamadı; silinmiş olabilir.");
        var brans = takim.Oyun.Brans;

        var (maclar, satirlar) = VeriyiYukle(db, db.Maclar.Where(m => m.Takim1Id == takimId || m.Takim2Id == takimId));
        var kadro = takim.Oyuncular.ToDictionary(o => o.Id);
        var kariyerler = Kariyerler(db, kadro.Keys);
        var macBul = maclar.ToDictionary(m => m.Id);

        // Yalnızca bu takım için yapılanlar: gol olayının takımı bellidir, e-spor satırı kariyer dönemiyle eşlenir.
        var takimSatirlari = satirlar
            .Where(s => kariyerler.TryGetValue(s.OyuncuId, out var k) && TakimAdinaOynadi(k, macBul[s.MacId], takimId))
            .ToList();
        var toplamlar = brans.TakimToplamlari(maclar, takimSatirlari, takimId);
        var takimSatirlariMacla = takimSatirlari.ToLookup(s => s.MacId);
        var verisiOlanlar = maclar.ToDictionary(
            m => m.Id, m => brans.TakimToplamlari([m], takimSatirlariMacla[m.Id].ToList(), takimId));
        var macSayilari = kadro.Keys.ToDictionary(id => id, id => maclar.Count(m =>
            verisiOlanlar[m.Id].ContainsKey(id)
            || brans.TakimMaclariSayilir && MactakiTakimi(kariyerler[id], m) == takimId));

        var liderler = new List<TakimLideri>();
        foreach (var alan in brans.KrallikAlanlari.Where(a => a.YuksekIyi))
        {
            var degerler = kadro.Keys
                .Where(id => toplamlar.TryGetValue(id, out var t) && t[alan.Kod] > 0)
                .Select(id => (id, toplamlar[id][alan.Kod]));
            if (Sirala(degerler, yuksekIyi: true, kadro, macSayilari, ilk: 1).FirstOrDefault() is { } lider)
                liderler.Add(new TakimLideri(alan, lider.OyuncuId, lider.Nick, lider.Deger));
        }

        return new TakimIstatistikleri(
            kadro.Keys.ToDictionary(id => id, id => OzetOlustur(brans, macSayilari[id], toplamlar.GetValueOrDefault(id))),
            liderler);
    }

    internal static OyuncuIstatistikOzeti Ozet(LobiContext db, int oyuncuId, int? sonMac = null)
    {
        var oyuncu = db.Oyuncular
            .Include(o => o.Takim).ThenInclude(t => t.Oyun)
            .AsNoTracking()
            .FirstOrDefault(o => o.Id == oyuncuId)
            ?? throw new DogrulamaHatasi("Oyuncu bulunamadı; silinmiş olabilir.");
        var brans = oyuncu.Takim.Oyun.Brans;
        int oyunId = oyuncu.Takim.OyunId;

        var (maclar, satirlar) = VeriyiYukle(db, db.Maclar.Where(m => m.Turnuva.OyunId == oyunId));
        var sayilanlar = SayilanMaclar(db, brans, maclar, satirlar, [oyuncuId])[oyuncuId];
        if (sonMac is int adet)
        {
            sayilanlar = sayilanlar
                .OrderByDescending(m => m.Tarih ?? DateTime.MinValue)
                .ThenByDescending(m => m.Id)
                .Take(adet)
                .ToList();
        }

        return OzetOlustur(brans, sayilanlar.Count, brans.Toplamlar(sayilanlar, satirlar).GetValueOrDefault(oyuncuId));
    }

    private static OyuncuIstatistikOzeti OzetOlustur(Brans brans, int macSayisi, Dictionary<string, decimal>? toplamlar)
    {
        if (macSayisi == 0)
            return new OyuncuIstatistikOzeti(0, new Dictionary<string, decimal>(), new Dictionary<string, decimal>());

        // Takımı oynamış ama kendisi gol ya da asist yapmamış oyuncunun değerleri sıfırdır.
        toplamlar ??= brans.IstatistikAlanlari.ToDictionary(a => a.Kod, _ => 0m);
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

    private static Dictionary<int, int> MacSayilari(LobiContext db,
        Brans brans, List<Mac> maclar, List<OyuncuMacIstatistigi> satirlar, IEnumerable<int> oyuncuIdleri) =>
        SayilanMaclar(db, brans, maclar, satirlar, oyuncuIdleri).ToDictionary(x => x.Key, x => x.Value.Count);

    /// <summary>
    /// Verilen oyuncuların sayılan maçları: verisi olan maçlar ve, branş öyle sayıyorsa, takımının oyuncu o
    /// takımdayken oynadığı diğer maçlar (<see cref="ProfilServisi"/> ile aynı kariyer dönemleri).
    /// </summary>
    private static Dictionary<int, List<Mac>> SayilanMaclar(LobiContext db,
        Brans brans, List<Mac> maclar, List<OyuncuMacIstatistigi> satirlar, IEnumerable<int> oyuncuIdleri)
    {
        var idler = oyuncuIdleri.ToList();
        var kariyerler = brans.TakimMaclariSayilir ? Kariyerler(db, idler) : [];
        var macSatirlari = satirlar.ToLookup(s => s.MacId);
        var verisiOlanlar = maclar.ToDictionary(m => m.Id, m => brans.Toplamlar([m], macSatirlari[m.Id].ToList()));

        return idler.ToDictionary(id => id, id => maclar
            .Where(m => verisiOlanlar[m.Id].ContainsKey(id)
                || kariyerler.TryGetValue(id, out var kariyer) && MactakiTakimi(kariyer, m) is not null)
            .ToList());
    }

    /// <summary>Oyuncuların kariyer dönemleri (oyuncuId → dönemler).</summary>
    private static Dictionary<int, List<KariyerDonemi>> Kariyerler(LobiContext db, IReadOnlyCollection<int> oyuncuIdleri)
    {
        var oyuncular = db.Oyuncular
            .Include(o => o.Takim)
            .Include(o => o.Transferler)
            .AsSplitQuery()
            .AsNoTrackingWithIdentityResolution()
            .Where(o => oyuncuIdleri.Contains(o.Id))
            .ToList();
        var takimIdleri = oyuncular
            .SelectMany(o => o.Transferler.SelectMany(t => new[] { t.EskiTakimId, t.YeniTakimId }).OfType<int>().Append(o.TakimId))
            .Distinct()
            .ToList();
        var takimlar = db.Takimlar.AsNoTracking().Where(t => takimIdleri.Contains(t.Id)).ToDictionary(t => t.Id);
        return oyuncular.ToDictionary(o => o.Id, o => ProfilServisi.KariyerOlustur(o, takimlar));
    }

    /// <summary>Oyuncunun maç günü oynadığı takım bu maçtaysa kimliği; değilse ya da o güne ait dönem yoksa null.</summary>
    private static int? MactakiTakimi(IEnumerable<KariyerDonemi> kariyer, Mac mac) =>
        kariyer
            .Where(d => ProfilServisi.DonemIcinde(mac.Tarih, d))
            .Select(d => d.Takim?.Id)
            .FirstOrDefault(id => id == mac.Takim1Id || id == mac.Takim2Id);

    /// <summary>
    /// E-spor satırında takım yazmaz; oyuncunun o günkü dönemine bakılır. Oyuncu uygulamaya maçtan sonra
    /// eklendiyse o günü kapsayan dönem yoktur, bugünkü takımı sayılır.
    /// </summary>
    private static bool TakimAdinaOynadi(IReadOnlyCollection<KariyerDonemi> kariyer, Mac mac, int takimId) =>
        kariyer.Any(d => ProfilServisi.DonemIcinde(mac.Tarih, d))
            ? MactakiTakimi(kariyer, mac) == takimId
            : kariyer.Any(d => d.Guncel && d.Takim?.Id == takimId) && (mac.Takim1Id == takimId || mac.Takim2Id == takimId);

    private static DogrulamaHatasi MacBulunamadi() =>
        new("Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.");
}
