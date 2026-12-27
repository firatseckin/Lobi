namespace Lobi.Web.Modeller;

/// <summary>Maç sayfasındaki kadro satırı: oyuncu ve aldığı taraftar MVP oyu.</summary>
public record KadroOyuncusu(int Id, string Nick, string? Rol, int MvpOy, int? MvpYuzde);

/// <summary>"Kim kazanır?" oylaması; <paramref name="Acik"/> ise oy verilebilir.</summary>
public record TaraftarBilgisi(int Oy1, int Oy2, int Toplam, int? Yuzde1, bool Acik);

/// <summary>Maça girerkenki Lobi endeksi, kazanma olasılıkları (yüzde) ve oranlar. Eşitlikte favori null.</summary>
public record EndeksBilgisi(
    int Puan1,
    int Puan2,
    int Yuzde1,
    int Yuzde2,
    int? FavoriTakimId,
    decimal Oran1,
    decimal Oran2);

public record AiTahminBilgisi(int Skor1, int Skor2, string? Gerekce);

public record IstatistikDegeri(string Kod, string Ad, decimal Deger);

/// <summary>Organizatörün seçtiği resmi MVP ve bu maçtaki değerleri (girilmediyse liste boş).</summary>
public record MvpBilgisi(int OyuncuId, string Nick, int? TakimId, IReadOnlyList<IstatistikDegeri> Istatistikler);

/// <summary>Taraftarın MVP'si oylaması; oyuncu başına sayılar kadrolardadır.</summary>
public record MvpOylamasi(bool Acik, int Toplam, int? LiderOyuncuId);

/// <summary>Bir kaynağın seçimi (<paramref name="TakimId"/> null: beraberlik) ve bilip bilmediği.</summary>
public record Tahminci(int? TakimId, bool Bildi);

public record KimBildiBilgisi(Tahminci? Endeks, Tahminci? Ai, Tahminci? Taraftar);

public record MacYaniti(
    long Surum,
    MacSatiri Mac,
    IReadOnlyList<KadroOyuncusu> Kadro1,
    IReadOnlyList<KadroOyuncusu> Kadro2,
    IReadOnlyList<OlayBilgisi> Olaylar,
    TaraftarBilgisi Taraftar,
    EndeksBilgisi Endeks,
    AiTahminBilgisi? AiTahmin,
    IReadOnlyDictionary<string, int> Tepkiler,
    MvpBilgisi? Mvp,
    MvpOylamasi MvpOylamasi,
    KimBildiBilgisi? KimBildi,
    string? AiOzet,
    string? YayinBaglantisi);
