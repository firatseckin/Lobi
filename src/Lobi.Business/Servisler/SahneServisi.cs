using Lobi.Entities;

namespace Lobi.Business.Servisler;

/// <summary>Sahne modunun görünümleri, ekrandaki sırasıyla.</summary>
public enum SahneGorunumu
{
    Agac,
    Skor,
    Krallik
}

/// <summary>
/// Canlı skor görünümü. <paramref name="Mac"/> hiç maç yoksa null'dır; kadroları ve olayları yüklüdür.
/// </summary>
/// <param name="MvpDegerleri">Oynanmış maçta MVP'nin o maçtaki değerleri (alan kodu → değer); girilmediyse null.</param>
/// <param name="Secenekler">Geçilebilecek maçların kimlikleri; gösterilen de içindedir.</param>
/// <param name="Canlilar">Şu an canlı olan maçlar; sonraki yenilemede "yeni canlı" ile karşılaştırmak için geri verilir.</param>
public record SahneSkoru(Mac? Mac, TaraftarTahmini Oylar, IReadOnlyDictionary<string, decimal>? MvpDegerleri,
    IReadOnlyList<int> Secenekler, IReadOnlyList<int> Canlilar);

/// <summary>Eleme ağacı görünümü; fikstürü olan eleme turnuvası yoksa <paramref name="Turnuva"/> null'dır.</summary>
/// <param name="KayitSuren">Turnuva yokken, kaydı süren eleme turnuvasının adı; o da yoksa null.</param>
public record SahneAgaci(ElemeTurnuvasi? Turnuva, string? KayitSuren, IReadOnlyList<int> Secenekler);

/// <summary>Bir oyunun bir krallık tablosu.</summary>
public record SahneTablosu(Oyun Oyun, KrallikTuru Tur);

/// <summary>Krallık görünümü; <paramref name="Secenekler"/> verisi olan tablolardır, hiç yoksa <paramref name="Tablo"/> null'dır.</summary>
public record SahneKralligi(SahneTablosu? Tablo, IReadOnlyList<SahneTablosu> Secenekler);

/// <summary>
/// Sahne modunda (projeksiyon) neyin gösterileceğini seçer. Her metot gösterilmekte olan kaydı alır: kayıt hâlâ
/// uygunsa o kalır, silindiyse ya da başka bir maç canlıya geçtiyse uygun olana geçilir.
/// </summary>
public class SahneServisi
{
    /// <summary>
    /// İstenen maç durdukça o kalır; az önce bittiyse salon sonucunu görür. İstenen yoksa canlı, o da yoksa sıradaki,
    /// oynanacak maç kalmadıysa son oynanan maç gelir. Canlı maçlar, canlı yokken sıradaki ve son maç arasında geçilebilir.
    /// </summary>
    /// <param name="bilinenCanlilar">
    /// Önceki yenilemedeki <see cref="SahneSkoru.Canlilar"/>. Verilirse ve bu arada başka bir maç canlıya geçtiyse,
    /// canlı olmayan maçın yerine o gelir; maç açıkça istendiyse null verilir.
    /// </param>
    public SahneSkoru Skor(int? macId = null, IReadOnlyList<int>? bilinenCanlilar = null)
    {
        var pano = new PanoServisi().Getir(int.MaxValue);
        var canlilar = pano.YaklasanMaclar.Where(m => m.Canli).Select(m => m.MacId).ToList();
        var secenekler = canlilar.Count > 0
            ? canlilar.ToList()
            : pano.YaklasanMaclar.Take(1).Concat(pano.SonSonuclar.Take(1)).Select(m => m.MacId).ToList();
        if (secenekler.Count == 0)
            return new SahneSkoru(null, new TaraftarTahmini(0, 0), null, secenekler, canlilar);

        int secili = secenekler[0];
        if (macId is int istenen && pano.YaklasanMaclar.Concat(pano.SonSonuclar).Any(m => m.MacId == istenen))
        {
            int? yeniCanli = canlilar.Contains(istenen) || bilinenCanlilar is null
                ? null
                : canlilar.Where(id => !bilinenCanlilar.Contains(id)).Select(id => (int?)id).FirstOrDefault();
            secili = yeniCanli ?? istenen;
            if (!secenekler.Contains(secili))
                secenekler.Insert(canlilar.Count, secili); // canlıların sonuna, canlı yoksa başa
        }

        var mac = new MacServisi().Getir(secili);
        if (mac is null) // iki sorgu arasında silindi; silen işlem yeni bir yenileme de tetikler
            return new SahneSkoru(null, new TaraftarTahmini(0, 0), null, [], []);

        return new SahneSkoru(
            mac,
            new TaraftarServisi().Tahmin(secili),
            mac.MvpOyuncuId is int mvp ? new IstatistikServisi().MacDegerleri(secili, mvp) : null,
            secenekler,
            canlilar);
    }

    /// <summary>Önce canlı maçı olan, sonra süren, en sonda biten eleme turnuvaları; kendi içinde yeniden eskiye.</summary>
    public SahneAgaci Agac(int? turnuvaId = null)
    {
        var elemeler = new TurnuvaServisi().Listele().OfType<ElemeTurnuvasi>().ToList();
        var secenekler = elemeler
            .Where(t => t.Maclar.Count > 0)
            .OrderByDescending(t => t.Maclar.Any(m => m.Durum == MacDurumu.Canli))
            .ThenBy(t => t.Durum == TurnuvaDurumu.Tamamlandi)
            .ThenByDescending(t => t.BaslangicTarihi)
            .ThenBy(t => t.Ad)
            .Select(t => t.Id)
            .ToList();
        if (secenekler.Count == 0)
            return new SahneAgaci(null, elemeler.FirstOrDefault()?.Ad, secenekler);

        int secili = turnuvaId is int id && secenekler.Contains(id) ? id : secenekler[0];
        return new SahneAgaci(new TurnuvaServisi().DetayGetir(secili) as ElemeTurnuvasi, null, secenekler);
    }

    /// <summary>Verisi olan tablolar; en son oynanan oyununkiler başta, oyunun içinde branşın sırasıyla.</summary>
    public SahneKralligi Krallik(int? oyunId = null, string? kod = null)
    {
        var secenekler = new TurnuvaServisi().Listele()
            .SelectMany(t => t.Maclar.Where(m => m.Durum == MacDurumu.Oynandi).Select(m => (t.Oyun, m.Tarih)))
            .GroupBy(x => x.Oyun.Id)
            .OrderByDescending(g => g.Max(x => x.Tarih) ?? DateTime.MinValue)
            .Select(g => g.First().Oyun)
            .SelectMany(oyun => oyun.Brans.Kralliklar.Where(tur => VerisiVar(oyun.Id, tur.Kod)).Select(tur => new SahneTablosu(oyun, tur)))
            .ToList();

        return new SahneKralligi(
            secenekler.FirstOrDefault(t => t.Oyun.Id == oyunId && t.Tur.Kod == kod)
                ?? secenekler.FirstOrDefault(t => t.Oyun.Id == oyunId)
                ?? secenekler.FirstOrDefault(),
            secenekler);
    }

    /// <summary>Listede <paramref name="yon"/> kadar ilerler, uçlarda başa ya da sona sarar; liste boşsa -1.</summary>
    /// <param name="sira">Gösterilenin sırası; listede yoksa -1.</param>
    public static int Komsu(int adet, int sira, int yon) =>
        adet == 0 ? -1 : ((sira + yon) % adet + adet) % adet;

    private static bool VerisiVar(int oyunId, string kod)
    {
        var servis = new IstatistikServisi();
        return kod switch
        {
            KrallikTuru.HaritaKodu => servis.HaritaSiralamasi(oyunId).Count > 0,
            KrallikTuru.MvpKodu => servis.MvpKralligi(oyunId).Count > 0,
            _ => servis.Krallik(oyunId, kod, ilk: 1).Count > 0
        };
    }
}
