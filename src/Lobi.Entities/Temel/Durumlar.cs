namespace Lobi.Entities;

public enum TurnuvaDurumu
{
    Hazirlaniyor,
    DevamEdiyor,
    Tamamlandi
}

public enum MacDurumu
{
    Planlandi,
    Oynandi,

    /// <summary>Maç sürüyor: sonucu henüz yok, oynanmamış sayılır. Mevcut değerler kaymasın diye sonda.</summary>
    Canli
}
