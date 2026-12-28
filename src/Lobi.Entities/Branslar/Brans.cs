namespace Lobi.Entities;

/// <summary>Bir oyunun bağlı olduğu branşın veritabanında saklanan kodu.</summary>
public enum BransTuru
{
    Espor = 0,
    SahaSporu = 1
}

/// <summary>
/// Tüm branşların soyut atası. Skor birimini, canlı olay türlerini ve istatistik alanlarını her branş
/// kendisi belirler (strateji deseni): <see cref="Oyun"/> somut kalır, davranış buradan gelir.
/// </summary>
public abstract class Brans
{
    private static readonly Brans Espor = new EsporBransi();
    private static readonly Brans SahaSporu = new SahaSporuBransi();

    /// <summary>Arayüzde gösterilen branş adı.</summary>
    public abstract string Ad { get; }

    /// <summary>Cümle içinde geçen adı: "e-spor", "saha sporu".</summary>
    public string KucukAd => Ad.ToLowerInvariant();

    /// <summary>Maç skorunun neyi saydığı ("Harita", "Gol").</summary>
    public abstract string SkorBirimi { get; }

    /// <summary>Maç, harita harita oynanan bir seri mi?</summary>
    public abstract bool HaritaKullanir { get; }

    /// <summary>Canlı skor gol olaylarıyla mı tutuluyor?</summary>
    public abstract bool GolOlayiKullanir { get; }

    /// <summary>Oyuncu başına tutulan istatistikler, ekranda gösterilecekleri sırayla.</summary>
    public abstract IReadOnlyList<IstatistikAlani> IstatistikAlanlari { get; }

    /// <summary>Krallık tablosu tutulan alanlar: istatistik alanları ve varsa onlardan türetilen oranlar.</summary>
    public virtual IReadOnlyList<IstatistikAlani> KrallikAlanlari => IstatistikAlanlari;

    /// <summary>Krallıklar ekranında gösterilen tablolar, sekme sırasıyla. Düşüğü iyi olan alanın (death) krallığı olmaz.</summary>
    public abstract IReadOnlyList<KrallikTuru> Kralliklar { get; }

    /// <summary>
    /// true ise oyuncunun maç sayısına takımının oynadığı her maç girer (kadro tutulmayan branşlar);
    /// false ise yalnızca oyuncunun verisi olan maçlar sayılır.
    /// </summary>
    public virtual bool TakimMaclariSayilir => false;

    /// <summary>
    /// Oyuncu başına toplamlar (oyuncuId → alan kodu → değer). Yalnızca oynanmış maçlar sayılır; bu maçlarda
    /// verisi olmayan oyuncu sözlükte yer almaz. Saha sporunda maçların olayları yüklü olmalıdır.
    /// </summary>
    public abstract Dictionary<int, Dictionary<string, decimal>> Toplamlar(
        IReadOnlyList<Mac> maclar, IReadOnlyList<OyuncuMacIstatistigi> satirlar);

    /// <summary>
    /// <see cref="Toplamlar"/>'ın tek takım için yapılanı. Satırda takım yazmayan branşta <paramref name="satirlar"/>
    /// önceden o takımın satırlarına indirilmiş olmalıdır.
    /// </summary>
    public virtual Dictionary<int, Dictionary<string, decimal>> TakimToplamlari(
        IReadOnlyList<Mac> maclar, IReadOnlyList<OyuncuMacIstatistigi> satirlar, int takimId) =>
        Toplamlar(maclar, satirlar);

    /// <summary>
    /// Maçın MVP önerisi: kazanan (canlı maçta o an önde olan) takımın en iyi değerlere sahip oyuncusu.
    /// Maç başlamadıysa, skor eşitse ya da o takımın verisi yoksa null. Maçın takımları, kadroları ve
    /// olayları yüklü olmalıdır.
    /// </summary>
    public int? MvpOner(Mac mac, IReadOnlyList<OyuncuMacIstatistigi> satirlar)
    {
        var (skor1, skor2) = mac.Durum switch
        {
            MacDurumu.Oynandi => (mac.Skor1!.Value, mac.Skor2!.Value),
            MacDurumu.Canli => mac.CanliSkor,
            _ => (0, 0)
        };
        return MvpOner(mac, skor1, skor2, satirlar);
    }

    /// <summary>Aynı öneri, henüz kaydedilmemiş bir skora göre (sonuç ekranı için).</summary>
    public int? MvpOner(Mac mac, int skor1, int skor2, IReadOnlyList<OyuncuMacIstatistigi> satirlar) =>
        skor1 == skor2 ? null : KazananinEnIyisi(mac, skor1 > skor2 ? mac.Takim1Id : mac.Takim2Id, satirlar);

    /// <summary>Kazanan takımın branşa göre en iyi oyuncusu; takımın verisi yoksa null.</summary>
    protected abstract int? KazananinEnIyisi(Mac mac, int kazananTakimId, IReadOnlyList<OyuncuMacIstatistigi> satirlar);

    /// <summary>Verilen türün branş nesnesini döner.</summary>
    public static Brans Getir(BransTuru tur) => tur switch
    {
        BransTuru.Espor => Espor,
        BransTuru.SahaSporu => SahaSporu,
        _ => throw new DogrulamaHatasi("Geçersiz branş.")
    };

    public override string ToString() => Ad;
}
