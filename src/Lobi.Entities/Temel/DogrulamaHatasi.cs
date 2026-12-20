namespace Lobi.Entities;

/// <summary>
/// Bir varlığa kurallara aykırı bir değer verildiğinde fırlatılır.
/// Arayüz bu hatayı yakalayıp kullanıcıya anlaşılır bir mesaj gösterir.
/// </summary>
public class DogrulamaHatasi : Exception
{
    public DogrulamaHatasi(string mesaj, string? alan = null) : base(mesaj)
    {
        Alan = alan;
    }

    /// <summary>Hatanın ilgili olduğu alanın adı (örn. "Nick"); bilinmiyorsa null.</summary>
    public string? Alan { get; }
}
