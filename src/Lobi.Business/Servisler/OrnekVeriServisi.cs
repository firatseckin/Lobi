using Lobi.DataAccess;
using Lobi.DataAccess.Tohumlama;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>Karşılama ekranındaki seçenekler.</summary>
public enum OrnekPaket
{
    Bos,
    Espor,
    HaliSaha
}

/// <summary>Veritabanındaki örnek kayıtların sayısı.</summary>
public record OrnekVeriOzeti(int TurnuvaSayisi, int TakimSayisi, int OyuncuSayisi)
{
    public bool Var => TurnuvaSayisi + TakimSayisi + OyuncuSayisi > 0;
}

/// <summary>Yüklemede eklenen, kaldırmada silinen kayıtların sayısı.</summary>
/// <param name="Notlar">Atlanan ya da yerinde bırakılan kayıtlar, kullanıcıya gösterilecek cümlelerle; sorun yoksa boş.</param>
public record OrnekVeriSonucu(int TurnuvaSayisi, int TakimSayisi, int OyuncuSayisi, IReadOnlyList<string> Notlar);

/// <summary>
/// Örnek paketleri yükler ve kaldırır. Örnek kayıtlar <c>Ornek</c> bayrağıyla ayrılır: bayraksız (kullanıcının) hiçbir
/// kayıt silinmez ve değiştirilmez, onların dayandığı örnekler de yerinde kalır. Her işlem ya bütünüyle uygulanır ya da
/// hiç uygulanmaz.
/// </summary>
public class OrnekVeriServisi
{
    /// <summary>
    /// "Boş başla" seçimi veritabanı dosyasının kendisinde, SQLite'ın uygulamalara ayırdığı user_version sayısında
    /// durur; böylece yeni bir veritabanında karşılama yeniden gelir.
    /// </summary>
    private const int BosBaslandi = 1;

    public bool VeritabaniBosMu() => VeritabaniServisi.Ozet().Bos;

    /// <summary>Karşılama ekranı gösterilsin mi: veritabanı boş ve daha önce "Boş başla" seçilmemiş.</summary>
    public bool KarsilamaGerekliMi()
    {
        if (!VeritabaniBosMu())
            return false;

        using var db = new LobiContext();
        return db.Database.SqlQueryRaw<int>("PRAGMA user_version").AsEnumerable().Single() != BosBaslandi;
    }

    public OrnekVeriOzeti Ozet()
    {
        using var db = new LobiContext();
        return new OrnekVeriOzeti(
            db.Turnuvalar.Count(t => t.Ornek), db.Takimlar.Count(t => t.Ornek), db.Oyuncular.Count(o => o.Ornek));
    }

    /// <summary>
    /// Paketi ekler; <see cref="OrnekPaket.Bos"/> yalnızca karşılamanın bir daha gelmemesini sağlar. Aynı adla kayıtlı
    /// oyun, takım ve turnuvalar yinelenmez, sonucun notlarında söylenir.
    /// </summary>
    public OrnekVeriSonucu Yukle(OrnekPaket paket)
    {
        if (paket == OrnekPaket.Bos)
        {
            using var db = new LobiContext();
            db.Database.ExecuteSqlRaw($"PRAGMA user_version = {BosBaslandi}");
            return new OrnekVeriSonucu(0, 0, 0, []);
        }

        return Uygula(db => PaketleriYukle(db, [PaketVerisi(paket)]));
    }

    /// <summary>
    /// Örnek kayıtları, örnek maçlara girilen sonuçlar ve örnek turnuvalara gelen başvurularla birlikte siler.
    /// </summary>
    public OrnekVeriSonucu OrnekleriKaldir() => Uygula(Kaldir);

    /// <summary>Sunumun başlangıç durumu: örnekleri kaldırır ve iki paketi baştan yükler.</summary>
    public OrnekVeriSonucu DemoHazirla() => Uygula(db =>
    {
        var kaldirilan = Kaldir(db);
        var yuklenen = PaketleriYukle(db, [EsporPaketi.Olustur(), HaliSahaPaketi.Olustur()]);
        return yuklenen with { Notlar = [.. kaldirilan.Notlar, .. yuklenen.Notlar] };
    });

    private static OrnekPaketVerisi PaketVerisi(OrnekPaket paket) => paket switch
    {
        OrnekPaket.Espor => EsporPaketi.Olustur(),
        OrnekPaket.HaliSaha => HaliSahaPaketi.Olustur(),
        _ => throw new ArgumentOutOfRangeException(nameof(paket), "Bilinmeyen örnek paket.")
    };

    private static OrnekVeriSonucu Uygula(Func<LobiContext, OrnekVeriSonucu> islem)
    {
        var sonuc = Yazma.Yap(islem);
        DegisiklikYayini.Bildir();
        return sonuc;
    }

    private static OrnekVeriSonucu PaketleriYukle(LobiContext db, IReadOnlyList<OrnekPaketVerisi> paketler)
    {
        var yukleyiciler = paketler.Select(p => new OrnekPaketYukleyici(db, p)).ToList();
        foreach (var yukleyici in yukleyiciler)
            yukleyici.Yukle();
        return new OrnekVeriSonucu(
            yukleyiciler.Sum(y => y.EklenenTurnuva),
            yukleyiciler.Sum(y => y.EklenenTakim),
            yukleyiciler.Sum(y => y.EklenenOyuncu),
            yukleyiciler.SelectMany(y => y.Notlar).ToList());
    }

    private static OrnekVeriSonucu Kaldir(LobiContext db)
    {
        var kalanlar = KullanicininDayandigiTakimlar(db);

        // Maçlar, olaylar, istatistikler, oylar, başvurular ve bağlantı anahtarları turnuvayla birlikte silinir.
        int turnuva = db.Turnuvalar.Where(t => t.Ornek).ExecuteDelete();
        // Kullanıcının takımına geçmiş örnek oyuncu artık o takımın kadrosudur; kalan takımın kadrosu da bozulmaz.
        int oyuncu = db.Oyuncular.Where(o => o.Ornek && o.Takim.Ornek && !kalanlar.Contains(o.TakimId)).ExecuteDelete();
        int takim = db.Takimlar.Where(t => t.Ornek && !kalanlar.Contains(t.Id)).ExecuteDelete();
        db.Oyunlar.Where(o => o.Ornek && !o.Takimlar.Any() && !o.Turnuvalar.Any()).ExecuteDelete();

        var notlar = new List<string>();
        var kalanAdlar = db.Takimlar.Where(t => t.Ornek).OrderBy(t => t.Ad).Select(t => t.Ad).ToList();
        if (kalanAdlar.Count > 0)
            notlar.Add($"Senin eklediğin kayıtlar kullandığı için yerinde bırakılan örnek takım: {OrnekPaketYukleyici.Say(kalanAdlar)}.");
        return new OrnekVeriSonucu(turnuva, takim, oyuncu, notlar);
    }

    /// <summary>
    /// Kullanıcının bir kaydının dayandığı takımların kimlikleri: silinirlerse o kayıt da silinir, eksilir ya da
    /// bağlantısını yitirir.
    /// </summary>
    private static List<int> KullanicininDayandigiTakimlar(LobiContext db)
    {
        var takimlar = new HashSet<int>();

        // Kullanıcının turnuvalarında oynayan, başvuran ve davet edilenler.
        takimlar.UnionWith(db.TurnuvaTakimlari.Where(k => !k.Turnuva.Ornek).Select(k => k.TakimId));
        takimlar.UnionWith(db.Maclar.Where(m => !m.Turnuva.Ornek).Select(m => m.Takim1Id));
        takimlar.UnionWith(db.Maclar.Where(m => !m.Turnuva.Ornek).Select(m => m.Takim2Id));
        var ornekTurnuvalar = db.Turnuvalar.Where(t => t.Ornek).Select(t => t.Id);
        takimlar.UnionWith(db.Basvurular
            .Where(b => b.MevcutTakimId != null && !ornekTurnuvalar.Contains(b.TurnuvaId))
            .Select(b => b.MevcutTakimId!.Value));
        takimlar.UnionWith(db.ErisimAnahtarlari
            .Where(a => a.TakimId != null && (a.TurnuvaId == null || !ornekTurnuvalar.Contains(a.TurnuvaId.Value)))
            .Select(a => a.TakimId!.Value));

        // Kullanıcının oyuncuları ve kullanıcının takımına geçmiş örnek oyuncular: kadrosu ve kariyeri.
        var kullaniciOyunculari = db.Oyuncular.Where(o => !o.Ornek || !o.Takim.Ornek);
        takimlar.UnionWith(kullaniciOyunculari.Select(o => o.TakimId));
        takimlar.UnionWith(kullaniciOyunculari.SelectMany(o => o.Transferler)
            .Where(t => t.EskiTakimId != null).Select(t => t.EskiTakimId!.Value));
        takimlar.UnionWith(kullaniciOyunculari.SelectMany(o => o.Transferler)
            .Where(t => t.YeniTakimId != null).Select(t => t.YeniTakimId!.Value));

        // Kullanıcının turnuvalarında istatistiği, golü, MVP'liği ya da oyu olup sonradan takım değiştirenler.
        var maclar = db.Maclar.Where(m => !m.Turnuva.Ornek);
        var macIdleri = maclar.Select(m => m.Id);
        var oyuncular = new HashSet<int>();
        oyuncular.UnionWith(db.OyuncuMacIstatistikleri.Where(i => macIdleri.Contains(i.MacId)).Select(i => i.OyuncuId));
        oyuncular.UnionWith(db.MacOlaylari.Where(o => macIdleri.Contains(o.MacId) && o.OyuncuId != null).Select(o => o.OyuncuId!.Value));
        oyuncular.UnionWith(db.MacOlaylari.Where(o => macIdleri.Contains(o.MacId) && o.AsistOyuncuId != null).Select(o => o.AsistOyuncuId!.Value));
        oyuncular.UnionWith(maclar.Where(m => m.MvpOyuncuId != null).Select(m => m.MvpOyuncuId!.Value));
        oyuncular.UnionWith(db.TaraftarOylari.Where(o => macIdleri.Contains(o.MacId) && o.OyuncuId != null).Select(o => o.OyuncuId!.Value));
        var oyuncuListesi = oyuncular.ToList();
        takimlar.UnionWith(db.Oyuncular.Where(o => oyuncuListesi.Contains(o.Id)).Select(o => o.TakimId));

        return takimlar.ToList();
    }
}
