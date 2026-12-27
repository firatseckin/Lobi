namespace Lobi.Entities;

/// <summary>
/// Bir oyuncunun bir maçtaki istatistik toplamı. Değerlerin anlamını ve sırasını oyunun branşı belirler
/// (<see cref="Brans.IstatistikAlanlari"/>; e-sporda Kill, Death, Asist).
/// </summary>
public class OyuncuMacIstatistigi
{
    /// <summary>Tek bir değerin üst sınırı.</summary>
    public const int DegerSiniri = 999;

    private int _deger1;
    private int _deger2;
    private int _deger3;

    public int MacId { get; set; }

    public int OyuncuId { get; set; }

    public int Deger1
    {
        get => _deger1;
        set => _deger1 = Sinirla(value, nameof(Deger1));
    }

    public int Deger2
    {
        get => _deger2;
        set => _deger2 = Sinirla(value, nameof(Deger2));
    }

    public int Deger3
    {
        get => _deger3;
        set => _deger3 = Sinirla(value, nameof(Deger3));
    }

    private static int Sinirla(int deger, string alan) =>
        deger is >= 0 and <= DegerSiniri
            ? deger
            : throw new DogrulamaHatasi($"İstatistik değeri 0 ile {DegerSiniri} arasında olmalı.", alan);
}
