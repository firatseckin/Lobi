namespace Lobi.Entities;

/// <summary>Bir takımın oyuncusu.</summary>
public class Oyuncu : BaseEntity
{
    /// <summary>Biyografinin en fazla uzunluğu (karakter).</summary>
    public const int BiyografiSiniri = 600;

    /// <summary>Nickin en fazla uzunluğu (karakter).</summary>
    public const int NickSiniri = 30;

    /// <summary>Rolün en fazla uzunluğu (karakter).</summary>
    public const int RolSiniri = 20;

    private string _nick = string.Empty;
    private string? _rol;
    private string? _biyografi;

    public string Nick
    {
        get => _nick;
        set => _nick = Dogrula.BosOlamaz(value, "Nick", NickSiniri);
    }

    /// <summary>Oyundaki rolü (LoL için Üst, Orman, Orta, Nişancı, Destek); boş bırakılabilir.</summary>
    public string? Rol
    {
        get => _rol;
        set => _rol = string.IsNullOrWhiteSpace(value) ? null : Dogrula.BosOlamaz(value, "Rol", RolSiniri);
    }

    /// <summary>Oyuncu hakkında kısa tanıtım yazısı; elle yazılır ya da AI ile önerilir.</summary>
    public string? Biyografi
    {
        get => _biyografi;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                _biyografi = null;
                return;
            }

            var metin = value.Trim();
            if (metin.Length > BiyografiSiniri)
                throw new DogrulamaHatasi($"Biyografi en fazla {BiyografiSiniri} karakter olabilir (şu an {metin.Length}).", nameof(Biyografi));
            _biyografi = metin;
        }
    }

    /// <summary>Örnek paketle mi geldi; örnek bir takıma sonradan eklenen oyuncuda false.</summary>
    public bool Ornek { get; set; }

    public int TakimId { get; set; }

    public Takim Takim { get; set; } = null!;

    /// <summary>Şu anki takımına katıldığı tarih; uygulamaya kayıtlardan önce katıldıysa null.</summary>
    public DateTime? TakimaKatilmaTarihi { get; set; }

    /// <summary>Takım değişikliklerinin geçmişi (kariyer).</summary>
    public ICollection<TransferKaydi> Transferler { get; set; } = new List<TransferKaydi>();

    public override string ToString() => Nick;
}
