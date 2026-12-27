namespace Lobi.Entities;

/// <summary>Hatanın neden kaynaklandığı; web sunucusu yanıtın durum kodunu buna göre seçer.</summary>
public enum HataTuru
{
    /// <summary>Girilen değer kurala uymuyor.</summary>
    Gecersiz,

    /// <summary>İstek geçerli ama kaydın şu anki durumu izin vermiyor (kapanmış oylama, bitmiş maç, dolu kadro).</summary>
    Cakisma,

    /// <summary>İstenen kayıt yok.</summary>
    Bulunamadi
}

/// <summary>
/// Bir varlığa kurallara aykırı bir değer verildiğinde fırlatılır.
/// Arayüz bu hatayı yakalayıp kullanıcıya anlaşılır bir mesaj gösterir.
/// </summary>
public class DogrulamaHatasi : Exception
{
    public DogrulamaHatasi(string mesaj, string? alan = null, HataTuru tur = HataTuru.Gecersiz) : base(mesaj)
    {
        Alan = alan;
        Tur = tur;
    }

    /// <summary>Hatanın ilgili olduğu alanın adı (örn. "Nick"); bilinmiyorsa null.</summary>
    public string? Alan { get; }

    public HataTuru Tur { get; }
}
