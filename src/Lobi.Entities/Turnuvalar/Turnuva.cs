namespace Lobi.Entities;

/// <summary>
/// Tüm turnuva türlerinin soyut atası. Kaç takımla oynanabileceğini, fikstürün nasıl
/// üretileceğini ve hangi skorların geçerli olduğunu her tür kendisi belirler (çok biçimlilik):
/// <see cref="LigTurnuvasi"/> herkesi herkesle eşleştirir, <see cref="ElemeTurnuvasi"/> kaybedeni eler.
/// </summary>
public abstract class Turnuva : BaseEntity
{
    private string _ad = string.Empty;
    private decimal _odulHavuzu;
    private int? _seriUzunlugu;

    public string Ad
    {
        get => _ad;
        set => _ad = Dogrula.BosOlamaz(value, "Turnuva adı", 80);
    }

    public DateTime BaslangicTarihi { get; set; } = DateTime.Today;

    /// <summary>Toplam ödül (TL).</summary>
    public decimal OdulHavuzu
    {
        get => _odulHavuzu;
        set
        {
            if (value < 0)
                throw new DogrulamaHatasi("Ödül havuzu negatif olamaz.", nameof(OdulHavuzu));
            _odulHavuzu = value;
        }
    }

    public TurnuvaDurumu Durum { get; set; } = TurnuvaDurumu.Hazirlaniyor;

    /// <summary>E-spor serisi: BO1, BO3 ya da BO5; null ise harita sayısı sınırsızdır (maçı organizatör bitirir).</summary>
    public int? SeriUzunlugu
    {
        get => _seriUzunlugu;
        set
        {
            if (value is not (null or 1 or 3 or 5))
                throw new DogrulamaHatasi("Seri uzunluğu BO1, BO3 ya da BO5 olabilir.", nameof(SeriUzunlugu));
            _seriUzunlugu = value;
        }
    }

    /// <summary>Seri uzunluğu belliyse ve bir takım gereken harita sayısına ulaştıysa true.</summary>
    public bool SeriBittiMi(int skor1, int skor2) => SeriUzunlugu is int seri && Math.Max(skor1, skor2) > seri / 2;

    /// <summary>Seri uzunluğu belliyse ve bu skorda kazanan henüz belli değilse true.</summary>
    public bool SeriSuruyorMu(int skor1, int skor2) => SeriUzunlugu is not null && !SeriBittiMi(skor1, skor2);

    /// <summary>Kayıtla kurulan turnuvada en fazla kaç takım onaylanabileceği; null ise <see cref="EnFazlaTakim"/>.</summary>
    public int? Kontenjan { get; set; }

    /// <summary>Örnek paketle mi geldi; maçları, oyları ve başvuruları da onunla kaldırılır.</summary>
    public bool Ornek { get; set; }

    public int OyunId { get; set; }

    public Oyun Oyun { get; set; } = null!;

    public ICollection<TurnuvaTakim> Katilimcilar { get; set; } = new List<TurnuvaTakim>();

    public ICollection<Mac> Maclar { get; set; } = new List<Mac>();

    /// <summary>Arayüzde gösterilen format adı.</summary>
    public abstract string FormatAdi { get; }

    /// <summary>Turun ekranda görünen adı (lig: "3. Hafta", eleme: "Yarı Final").</summary>
    public abstract string TurAdi(int tur);

    /// <summary>Bu turnuva türünde oynayabilecek en fazla takım sayısı.</summary>
    public abstract int EnFazlaTakim { get; }

    /// <summary>Bu turnuva türünün verilen takım sayısıyla oynanıp oynanamayacağını söyler.</summary>
    public abstract bool TakimSayisiUygunMu(int takimSayisi, out string? neden);

    /// <summary>Bu turnuva türünün oynanabildiği takım sayıları, küçükten büyüğe.</summary>
    public IReadOnlyList<int> UygunTakimSayilari() =>
        Enumerable.Range(1, EnFazlaTakim).Where(n => TakimSayisiUygunMu(n, out _)).ToList();

    /// <summary>
    /// Katılan takımlara göre ilk fikstürü üretir. Dönen maçlar henüz kaydedilmemiş nesnelerdir;
    /// kaydetmek iş katmanının görevidir.
    /// </summary>
    public abstract IReadOnlyList<Mac> FiksturOlustur(IReadOnlyList<Takim> takimlar);

    /// <summary>Bir maç sonucunun bu turnuva türünde geçerli olup olmadığını denetler.</summary>
    public virtual void SonucuDogrula(int skor1, int skor2)
    {
        if (skor1 < 0 || skor2 < 0)
            throw new DogrulamaHatasi("Skor negatif olamaz.");
    }

    protected void FiksturOncesiKontrol(IReadOnlyList<Takim> takimlar)
    {
        if (!TakimSayisiUygunMu(takimlar.Count, out var neden))
            throw new DogrulamaHatasi(neden ?? "Takım sayısı bu turnuva için uygun değil.");

        if (takimlar.Select(t => t.Id).Distinct().Count() != takimlar.Count)
            throw new DogrulamaHatasi("Aynı takım turnuvaya iki kez eklenemez.");

        if (takimlar.Any(t => t.OyunId != OyunId))
            throw new DogrulamaHatasi("Turnuvaya yalnızca turnuvanın oyunundaki takımlar katılabilir.");
    }

    protected Mac MacOlustur(Takim takim1, Takim takim2, int tur, int eslesmeNo) => new()
    {
        Turnuva = this,
        Takim1 = takim1,
        Takim1Id = takim1.Id,
        Takim2 = takim2,
        Takim2Id = takim2.Id,
        Tur = tur,
        EslesmeNo = eslesmeNo
    };

    public override string ToString() => $"{Ad} ({FormatAdi})";
}
