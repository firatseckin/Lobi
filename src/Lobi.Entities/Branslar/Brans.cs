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

    /// <summary>Maç skorunun neyi saydığı ("Harita", "Gol").</summary>
    public abstract string SkorBirimi { get; }

    /// <summary>Maç, harita harita oynanan bir seri mi?</summary>
    public abstract bool HaritaKullanir { get; }

    /// <summary>Canlı skor gol olaylarıyla mı tutuluyor?</summary>
    public abstract bool GolOlayiKullanir { get; }

    /// <summary>Oyuncu başına tutulan istatistikler, ekranda gösterilecekleri sırayla.</summary>
    public abstract IReadOnlyList<IstatistikAlani> IstatistikAlanlari { get; }

    /// <summary>Verilen türün branş nesnesini döner.</summary>
    public static Brans Getir(BransTuru tur) => tur switch
    {
        BransTuru.Espor => Espor,
        BransTuru.SahaSporu => SahaSporu,
        _ => throw new DogrulamaHatasi("Geçersiz branş.")
    };

    public override string ToString() => Ad;
}
