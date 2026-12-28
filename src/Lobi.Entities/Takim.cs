namespace Lobi.Entities;

/// <summary>Bir oyunda yarışan takım. Logosu yoksa arayüz, kısaltma ve rozet renginden bir rozet çizer.</summary>
public class Takim : BaseEntity
{
    /// <summary>Takım adının en fazla uzunluğu (karakter).</summary>
    public const int AdSiniri = 50;

    /// <summary>Kısaltmanın en fazla uzunluğu (karakter).</summary>
    public const int KisaltmaSiniri = 5;

    private string _ad = string.Empty;
    private string _kisaltma = string.Empty;
    private string _rozetRengi = "#607D8B";

    public string Ad
    {
        get => _ad;
        set => _ad = Dogrula.BosOlamaz(value, "Takım adı", AdSiniri);
    }

    /// <summary>Rozette yazan 2-5 harflik kısaltma (örn. BKL).</summary>
    public string Kisaltma
    {
        get => _kisaltma;
        set => _kisaltma = Dogrula.Kisaltma(value, nameof(Kisaltma), KisaltmaSiniri);
    }

    /// <summary>Rozetin arka plan rengi, #RRGGBB biçiminde.</summary>
    public string RozetRengi
    {
        get => _rozetRengi;
        set => _rozetRengi = Dogrula.RenkKodu(value, "Rozet rengi");
    }

    /// <summary>Kullanıcının yüklediği logo resmi; yüklenmediyse null.</summary>
    public byte[]? Logo { get; set; }

    /// <summary>
    /// Örnek paketle mi geldi. Örnekler Ayarlar'dan topluca kaldırılabilir; kullanıcının eklediği kayda dokunulmaz.
    /// </summary>
    public bool Ornek { get; set; }

    public int OyunId { get; set; }

    public Oyun Oyun { get; set; } = null!;

    public ICollection<Oyuncu> Oyuncular { get; set; } = new List<Oyuncu>();

    public ICollection<TurnuvaTakim> Turnuvalari { get; set; } = new List<TurnuvaTakim>();

    public override string ToString() => Ad;
}
