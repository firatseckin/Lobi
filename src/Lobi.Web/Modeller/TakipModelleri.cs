namespace Lobi.Web.Modeller;

public record SurumYaniti(long Surum);

/// <summary>
/// "Turnuvalar" listesinin bir kartı. <paramref name="Format"/>: "lig" ya da "eleme"; <paramref name="Durum"/>:
/// "hazirlaniyor", "devamEdiyor", "tamamlandi"; <paramref name="Asama"/> oynanmakta olan turun adı.
/// </summary>
public record TurnuvaKarti(
    int Id,
    string Ad,
    string Format,
    string FormatAdi,
    string Durum,
    OyunBilgisi Oyun,
    DateTime BaslangicTarihi,
    decimal OdulHavuzu,
    int? SeriUzunlugu,
    string? Asama,
    int TakimSayisi,
    int? Kontenjan,
    bool KayitAcik,
    TakimBilgisi? Sampiyon,
    IReadOnlyList<int> TakimIdleri);

public record OzetYaniti(
    long Surum,
    IReadOnlyList<TurnuvaKarti> Turnuvalar,
    IReadOnlyList<MacSatiri> CanliMaclar,
    IReadOnlyList<MacSatiri> SiradakiMaclar);

/// <summary>
/// Bir hafta ya da eleme turu. <paramref name="MacSayisi"/> turda oynanacak maç sayısıdır; eleme ağacında
/// henüz eşleşmesi belli olmayan turların <paramref name="Maclar"/> listesi boştur.
/// </summary>
public record TurBilgisi(int Tur, string Ad, int MacSayisi, IReadOnlyList<MacSatiri> Maclar);

public record PuanBilgisi(
    int Sira,
    TakimBilgisi Takim,
    int Oynanan,
    int Galibiyet,
    int Beraberlik,
    int Maglubiyet,
    int Atilan,
    int Yenilen,
    int Averaj,
    int Puan);

/// <summary><paramref name="Takim"/> oyuncunun şu anki takımı turnuvada değilse null.</summary>
public record KrallikOyuncusu(
    int Sira,
    int OyuncuId,
    string Nick,
    TakimBilgisi? Takim,
    string TakimAdi,
    decimal Deger,
    int MacSayisi);

public record KrallikTablosu(string Kod, string Ad, IReadOnlyList<KrallikOyuncusu> Satirlar);

public record HaritaOrani(int Sira, TakimBilgisi Takim, int Kazanilan, int Oynanan, int Yuzde);

/// <summary>Lig dışında <paramref name="PuanDurumu"/>, e-spor dışında <paramref name="HaritaOranlari"/> null.</summary>
public record TurnuvaYaniti(
    long Surum,
    TurnuvaKarti Turnuva,
    IReadOnlyList<TurBilgisi> Turlar,
    IReadOnlyList<PuanBilgisi>? PuanDurumu,
    IReadOnlyList<KrallikTablosu> Kralliklar,
    IReadOnlyList<HaritaOrani>? HaritaOranlari);
