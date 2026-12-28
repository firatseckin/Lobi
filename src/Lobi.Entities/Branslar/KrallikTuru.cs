namespace Lobi.Entities;

/// <summary>Krallıklar ekranındaki bir tablo.</summary>
/// <param name="Kod">Oyuncu istatistiğinin alan kodu ya da aşağıdaki özel kodlardan biri.</param>
/// <param name="Baslik">Ekranda görünen ad ("Gol krallığı").</param>
public record KrallikTuru(string Kod, string Baslik)
{
    /// <summary>Kim kaç maçta MVP seçildi.</summary>
    public const string MvpKodu = "MVP";

    /// <summary>Takımların harita kazanma oranı; satırları oyuncu değil takımdır.</summary>
    public const string HaritaKodu = "H";

    public static KrallikTuru Mvp { get; } = new(MvpKodu, "MVP");

    public static KrallikTuru Harita { get; } = new(HaritaKodu, "Harita kazanma oranı");
}
