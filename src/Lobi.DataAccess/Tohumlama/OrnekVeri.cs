using Lobi.Entities;

namespace Lobi.DataAccess.Tohumlama;

// Örnek paketlerin tanımı: yalnızca veri. Paketi iş katmanındaki OrnekVeriServisi kurallara uyarak yükler;
// skorlar, istatistikler ve oylar orada sabit tohumlu bir Random ile üretilir.

public sealed record OrnekOyuncu(string Nick, string Rol);

/// <param name="Guc">1 (zayıf) ile 8 (güçlü) arası; üretilen sonuçlarda kimin ağır bastığını belirler.</param>
public sealed record OrnekTakim(string Ad, string Kisaltma, string Renk, int Guc, IReadOnlyList<OrnekOyuncu> Kadro);

/// <param name="Eski">null ise oyuncunun ilk takımıdır.</param>
public sealed record OrnekTransfer(string? Eski, string Yeni, DateTime Tarih);

/// <summary>Bir oyuncunun kurgusal biyografisi ve takım geçmişi.</summary>
public sealed record OrnekKariyer(string Takim, string Nick, string Biyografi, params OrnekTransfer[] Gecmis);

/// <summary>
/// Kaydı süren turnuvaya onay bekleyen başvuru. Oyunda bu adda bir takım varsa başvuru, davetin kabulüdür; yoksa
/// <paramref name="Kadro"/> ile yeni takım başvurusudur.
/// </summary>
public sealed record OrnekBasvuru(string TakimAdi, string Kisaltma, string Renk, IReadOnlyList<OrnekOyuncu> Kadro);

/// <summary>Paketteki bir turnuva. Günler yükleme gününe göredir (eksi: geçmiş); paket hiç eskimez.</summary>
/// <param name="Lig">false ise elemedir.</param>
/// <param name="BaslangicGunu">İlk turun günü.</param>
/// <param name="TurAraligi">İki tur arasındaki gün sayısı.</param>
/// <param name="OynananTur">Sonuçları girilmiş ilk turların sayısı; elemede son tura kadar oynanırsa şampiyon belli olur.</param>
/// <param name="Takimlar">Takım adları, tohum sırasıyla.</param>
public sealed record OrnekTurnuva(
    string Ad, bool Lig, int? SeriUzunlugu, decimal Odul, int BaslangicGunu, int TurAraligi, int OynananTur,
    IReadOnlyList<string> Takimlar)
{
    /// <summary>Günün ilk maçının saati.</summary>
    public int IlkSaat { get; init; } = 18;

    /// <summary>true ise turun maçları tek sahada birer saat arayla oynanır; değilse aynı anda.</summary>
    public bool SaatSaat { get; init; }

    /// <summary>Doluysa turnuvanın kaydı sürmektedir: fikstürü yoktur, <see cref="Takimlar"/> onaylı takımlardır.</summary>
    public int? Kontenjan { get; init; }

    public IReadOnlyList<OrnekBasvuru> Basvurular { get; init; } = [];
}

public sealed record OrnekOyun(string Ad, string Kisaltma, BransTuru Brans, int TakimBasinaOyuncu)
{
    public required IReadOnlyList<OrnekTakim> Takimlar { get; init; }

    public IReadOnlyList<OrnekKariyer> Kariyerler { get; init; } = [];

    public required IReadOnlyList<OrnekTurnuva> Turnuvalar { get; init; }

    /// <summary>E-sporda oynanan haritalar. Boşsa seri "1. oyun, 2. oyun" diye gider ve skor öldürme sayısıdır (LoL).</summary>
    public IReadOnlyList<string> Haritalar { get; init; } = [];
}

/// <summary>
/// Karşılama ekranından ya da Ayarlar'dan yüklenen örnek paket. Takım ve oyuncu isimleri kurgusaldır ya da gerçek
/// isimlere açık göndermedir; hiçbir kurumla bağlantısı yoktur.
/// </summary>
public sealed record OrnekPaketVerisi(string Ad, IReadOnlyList<OrnekOyun> Oyunlar);
