namespace Lobi.Entities;

/// <summary>Turnuva ile takım arasındaki çoka-çok ilişkinin ara tablosu.</summary>
public class TurnuvaTakim
{
    public int TurnuvaId { get; set; }

    public Turnuva Turnuva { get; set; } = null!;

    public int TakimId { get; set; }

    public Takim Takim { get; set; } = null!;

    /// <summary>Tohum sırası (1 = en güçlü). Eleme turnuvasında eşleşmeleri belirler.</summary>
    public int Sira { get; set; }

    public DateTime KatilimTarihi { get; set; } = DateTime.Now;
}
