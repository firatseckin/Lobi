namespace Lobi.Entities;

/// <summary>Bir branşta oyuncu başına tutulan istatistik alanı.</summary>
/// <param name="Kod">Kısa kod ("K", "G"...).</param>
/// <param name="Ad">Ekranda görünen ad.</param>
/// <param name="YuksekIyi">Yüksek değer iyiyse true (death gibi alanlarda false).</param>
public record IstatistikAlani(string Kod, string Ad, bool YuksekIyi);
