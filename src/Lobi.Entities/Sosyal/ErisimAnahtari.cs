namespace Lobi.Entities;

/// <summary>Bir erişim anahtarının telefondan neye izin verdiği.</summary>
public enum ErisimTuru
{
    /// <summary>Turnuvayı takip etme (taraftar).</summary>
    Takip,

    /// <summary>Turnuvaya takım başvurusu yapma.</summary>
    Kayit,

    /// <summary>Takım davetiyle oyuncu olarak katılma.</summary>
    TakimDaveti,

    /// <summary>Maçın canlı olaylarını girme.</summary>
    Hakem
}

/// <summary>
/// Telefondan açılan bağlantıdaki gizli anahtar. Türüne göre bir turnuvaya, takıma, maça ya da
/// başvuruya bağlıdır; bağlı olduğu kayıt silinince anahtar da silinir.
/// </summary>
public class ErisimAnahtari : BaseEntity
{
    /// <summary>Anahtarın uzunluğu: 16 rastgele baytın base64url yazımı.</summary>
    public const int AnahtarSiniri = 22;

    private string _anahtar = string.Empty;

    /// <summary>Büyük/küçük harfe duyarlı, benzersiz anahtar metni.</summary>
    public string Anahtar
    {
        get => _anahtar;
        set => _anahtar = Dogrula.BosOlamaz(value, "Erişim anahtarı", AnahtarSiniri);
    }

    public ErisimTuru Tur { get; set; }

    public int? TurnuvaId { get; set; }

    public int? TakimId { get; set; }

    public int? MacId { get; set; }

    public int? BasvuruId { get; set; }

    /// <summary>false ise bağlantı kapatılmıştır.</summary>
    public bool Aktif { get; set; } = true;
}
