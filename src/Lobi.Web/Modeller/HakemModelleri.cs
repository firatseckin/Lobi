namespace Lobi.Web.Modeller;

/// <summary>Hakem paneli: yalnızca anahtarın maçı. <paramref name="SeriBitti"/> ise harita girilemez.</summary>
public record HakemYaniti(
    long Surum,
    MacSatiri Mac,
    IReadOnlyList<OyuncuKaydi> Kadro1,
    IReadOnlyList<OyuncuKaydi> Kadro2,
    IReadOnlyList<OlayBilgisi> Olaylar,
    bool SeriBitti);
