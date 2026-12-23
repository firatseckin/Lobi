namespace Lobi.Entities;

/// <summary>
/// Bir oyuncunun takım değiştirmesi. Oyuncunun kariyeri bu kayıtlardan çıkarılır.
/// Takım sonradan silinse de geçmiş kaybolmasın diye takım adları da saklanır.
/// </summary>
public class TransferKaydi : BaseEntity
{
    public int OyuncuId { get; set; }

    public Oyuncu Oyuncu { get; set; } = null!;

    /// <summary>Ayrıldığı takım; oyuncu uygulamaya ilk kez eklendiyse null.</summary>
    public int? EskiTakimId { get; set; }

    public Takim? EskiTakim { get; set; }

    public string? EskiTakimAdi { get; set; }

    /// <summary>Katıldığı takım; takım sonradan silinirse null olur, adı kalır.</summary>
    public int? YeniTakimId { get; set; }

    public Takim? YeniTakim { get; set; }

    public string YeniTakimAdi { get; set; } = string.Empty;

    public DateTime Tarih { get; set; } = DateTime.Now;

    /// <summary>Oyuncunun ilk takımına katılışı mı (kariyerin başlangıcı)?</summary>
    public bool IlkKayitMi => EskiTakimId is null && EskiTakimAdi is null;

    public override string ToString() =>
        IlkKayitMi ? $"{YeniTakimAdi} takımına katıldı" : $"{EskiTakimAdi} → {YeniTakimAdi}";
}
