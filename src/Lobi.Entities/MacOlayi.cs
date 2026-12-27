namespace Lobi.Entities;

/// <summary>Canlı maç olayının türü: e-sporda biten harita, saha sporunda gol.</summary>
public enum OlayTuru
{
    Harita,
    Gol
}

/// <summary>Sonuç ekranında girilen bir harita satırı; skorlar maçın Takım 1 ve Takım 2'sinindir.</summary>
public sealed record HaritaGirisi(string Ad, int Skor1, int Skor2);

/// <summary>
/// Canlı maçta yaşanan tek bir olay. Olaylar <see cref="Mac.HaritaEkle"/> ve <see cref="Mac.GolEkle"/>
/// ile kurallara uygun üretilir; sonradan değiştirilmez, yanlışsa geri alınıp yeniden girilir.
/// </summary>
public class MacOlayi
{
    public int Id { get; init; }

    public int MacId { get; init; }

    public OlayTuru Tur { get; init; }

    /// <summary>Skoru yazılan takım: golü atan takım ya da haritayı kazanan takım.</summary>
    public int TakimId { get; init; }

    /// <summary>Golü atan oyuncu; bilinmiyorsa (ya da harita olayında) null.</summary>
    public int? OyuncuId { get; init; }

    public int? AsistOyuncuId { get; init; }

    public int? Dakika { get; init; }

    public string? HaritaAdi { get; init; }

    /// <summary>Harita skoru, maçın Takım 1'i açısından.</summary>
    public int? HaritaSkor1 { get; init; }

    public int? HaritaSkor2 { get; init; }

    public DateTime Zaman { get; init; } = DateTime.Now;
}
