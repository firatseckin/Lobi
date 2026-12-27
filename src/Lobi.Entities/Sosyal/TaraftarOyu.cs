namespace Lobi.Entities;

/// <summary>Taraftar oyunun türü: maçı kim kazanır ya da maçın en iyi oyuncusu kim.</summary>
public enum OyTuru
{
    Kazanan,
    Mvp
}

/// <summary>
/// Bir telefonun bir maça verdiği oy. Aynı cihaz bir maçta her türden en fazla bir oy kullanır.
/// </summary>
public class TaraftarOyu
{
    /// <summary>Cihaz kimliğinin en fazla uzunluğu (karakter).</summary>
    public const int CihazKimligiSiniri = 64;

    private string _cihazKimligi = string.Empty;

    public int Id { get; set; }

    public int MacId { get; set; }

    /// <summary>Oyu veren telefonu ayırt eden kimlik; kişisel bilgi içermez.</summary>
    public string CihazKimligi
    {
        get => _cihazKimligi;
        set => _cihazKimligi = Dogrula.BosOlamaz(value, "Cihaz kimliği", CihazKimligiSiniri);
    }

    public OyTuru Tur { get; set; }

    /// <summary>Kazanan oyunda seçilen takım.</summary>
    public int? TakimId { get; set; }

    /// <summary>MVP oyunda seçilen oyuncu.</summary>
    public int? OyuncuId { get; set; }

    public DateTime Tarih { get; set; } = DateTime.Now;
}
