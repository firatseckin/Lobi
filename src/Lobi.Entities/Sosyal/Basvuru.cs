namespace Lobi.Entities;

/// <summary>Takım başvurusunun durumu.</summary>
public enum BasvuruDurumu
{
    Bekliyor,
    Onaylandi,
    Reddedildi
}

/// <summary>
/// Telefondan bir turnuvaya yapılan takım başvurusu. Onaylanana kadar takım ve oyuncu kayıtlarından
/// ayrı durur; alanları <see cref="Takim"/> ile aynı kurallarla doğrulanır.
/// </summary>
public class Basvuru
{
    private string _takimAdi = string.Empty;
    private string _kisaltma = string.Empty;
    private string _rozetRengi = "#607D8B";

    public int Id { get; set; }

    public int TurnuvaId { get; set; }

    /// <summary>
    /// Başvurunun kayıtlı takımı: davet edilen takım ya da onaylanınca kurulan takım. Yeni takımın başvurusunda
    /// onaya kadar, takım silinirse de sonrasında null.
    /// </summary>
    public int? MevcutTakimId { get; set; }

    /// <summary>
    /// Başvuru kayıtlı bir takıma gönderilen davetin kabulü mü. Takım silinince <see cref="MevcutTakimId"/>
    /// boşaldığı için ayrıca tutulur: böyle bir başvurudan yeni takım kurulmaz.
    /// </summary>
    public bool Davetli { get; set; }

    public string TakimAdi
    {
        get => _takimAdi;
        set => _takimAdi = Dogrula.BosOlamaz(value, "Takım adı", Takim.AdSiniri);
    }

    /// <summary>Rozette yazan 2-5 harflik kısaltma.</summary>
    public string Kisaltma
    {
        get => _kisaltma;
        set => _kisaltma = Dogrula.Kisaltma(value, nameof(Kisaltma), Takim.KisaltmaSiniri);
    }

    /// <summary>Rozetin arka plan rengi, #RRGGBB biçiminde.</summary>
    public string RozetRengi
    {
        get => _rozetRengi;
        set => _rozetRengi = Dogrula.RenkKodu(value, "Rozet rengi");
    }

    /// <summary>Örnek paketle mi geldi; onaylanınca kurulan takım da örnek sayılır.</summary>
    public bool Ornek { get; set; }

    public BasvuruDurumu Durum { get; set; }

    public DateTime Tarih { get; set; } = DateTime.Now;

    public ICollection<BasvuruOyuncusu> Oyuncular { get; set; } = new List<BasvuruOyuncusu>();
}
