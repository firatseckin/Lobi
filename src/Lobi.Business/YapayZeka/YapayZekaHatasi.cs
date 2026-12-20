namespace Lobi.Business.YapayZeka;

/// <summary>Yapay zekâ servisine ulaşılamadığında ya da servis hata döndüğünde fırlatılır; mesajı kullanıcıya gösterilir.</summary>
public class YapayZekaHatasi : Exception
{
    public YapayZekaHatasi(string mesaj, Exception? icHata = null)
        : base(mesaj, icHata)
    {
    }

    /// <summary>Servisin döndürdüğü HTTP durum kodu (bağlantı hatasında null).</summary>
    public int? DurumKodu { get; init; }
}
