namespace Lobi.Web.Modeller;

// Telefona giden JSON'un biçimi: alan adları camelCase yazılır. Varlıklar doğrudan gönderilmez;
// yalnızca buradaki alanlar dışarı çıkar.

public record TakimBilgisi(int Id, string Ad, string Kisaltma, string RozetRengi);

public record OyuncuBilgisi(int Id, string Nick);

public record OyuncuKaydi(int Id, string Nick, string? Rol);

/// <summary><paramref name="Brans"/>: "espor" ya da "saha".</summary>
public record OyunBilgisi(int Id, string Ad, string Kisaltma, string Brans, string BransAdi, int TakimBasinaOyuncu);

/// <summary>
/// Listelerde ve maç sayfasında aynı maç satırı. <paramref name="Durum"/>: "planlandi", "canli", "oynandi".
/// Skor planlanmış maçta null, canlıda olaylardan, bitmişte sonuçtan gelir.
/// </summary>
public record MacSatiri(
    int Id,
    int TurnuvaId,
    string TurnuvaAdi,
    int Tur,
    string TurAdi,
    int EslesmeNo,
    DateTime? Tarih,
    string Durum,
    string Brans,
    int? SeriUzunlugu,
    TakimBilgisi Takim1,
    TakimBilgisi Takim2,
    int? Skor1,
    int? Skor2,
    int? AnlikSkor1,
    int? AnlikSkor2,
    int? SonDakika);

/// <summary>Canlı maç olayı. <paramref name="Tur"/>: "harita" ya da "gol".</summary>
public record OlayBilgisi(
    int Id,
    string Tur,
    int TakimId,
    OyuncuBilgisi? Oyuncu,
    OyuncuBilgisi? Asist,
    int? Dakika,
    string? HaritaAdi,
    int? Skor1,
    int? Skor2);

public record HataYaniti(string Hata);
