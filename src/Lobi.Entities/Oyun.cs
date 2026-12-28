namespace Lobi.Entities;

/// <summary>Turnuvaların oynandığı oyun (League of Legends, Valorant, Counter-Strike 2...).</summary>
public class Oyun : BaseEntity
{
    private string _ad = string.Empty;
    private string _kisaltma = string.Empty;
    private int _takimBasinaOyuncu = 5;

    public string Ad
    {
        get => _ad;
        set => _ad = Dogrula.BosOlamaz(value, "Oyun adı", 50);
    }

    public string Kisaltma
    {
        get => _kisaltma;
        set => _kisaltma = Dogrula.BosOlamaz(value, "Kısaltma", 10);
    }

    public int TakimBasinaOyuncu
    {
        get => _takimBasinaOyuncu;
        set
        {
            if (value is < 1 or > 10)
                throw new DogrulamaHatasi("Takım başına oyuncu sayısı 1 ile 10 arasında olmalı.", nameof(TakimBasinaOyuncu));
            _takimBasinaOyuncu = value;
        }
    }

    /// <summary>Oyunun branşı; branş seçilmeyen oyun e-spordur.</summary>
    public BransTuru BransTuru { get; set; } = BransTuru.Espor;

    /// <summary>Branşa özgü davranış (skor birimi, olay türleri, istatistik alanları).</summary>
    public Brans Brans => Brans.Getir(BransTuru);

    /// <summary>Örnek paketle mi geldi; kullanıcının eklediği kayıtta false.</summary>
    public bool Ornek { get; set; }

    public ICollection<Takim> Takimlar { get; set; } = new List<Takim>();

    public ICollection<Turnuva> Turnuvalar { get; set; } = new List<Turnuva>();

    public override string ToString() => Ad;
}
