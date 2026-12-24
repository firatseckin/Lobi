using Lobi.Entities;

namespace Lobi.Business.Servisler;

/// <summary>
/// Takım gücü puanı (Elo yöntemi). Her takım 1000 puanla başlar; oynanan maçlar tarih sırasıyla işlenir,
/// kazanan kaybedenden puan alır. Güçlü takımı yenmek zayıf takımı yenmekten daha çok puan kazandırır.
/// İki takımın puan farkından maçı kazanma olasılığı çıkar.
/// </summary>
public static class LobiEndeksi
{
    public const double BaslangicPuani = 1000;

    /// <summary>Bir maçta el değiştirebilecek en çok puan.</summary>
    public const double K = 32;

    /// <summary>Verilen oynanmış maçlardan her takımın endeksini hesaplar; maçı olmayan takım listede yer almaz.</summary>
    public static Dictionary<int, double> Hesapla(IEnumerable<Mac> maclar)
    {
        var puanlar = new Dictionary<int, double>();

        foreach (var mac in maclar
                     .Where(m => m.Durum == MacDurumu.Oynandi && m.Skor1 is not null && m.Skor2 is not null)
                     .OrderBy(m => m.Tarih ?? DateTime.MinValue)
                     .ThenBy(m => m.Id))
        {
            double ra = puanlar.GetValueOrDefault(mac.Takim1Id, BaslangicPuani);
            double rb = puanlar.GetValueOrDefault(mac.Takim2Id, BaslangicPuani);
            double beklenen = KazanmaOlasiligi(ra, rb);
            double gercek = mac.Skor1 > mac.Skor2 ? 1 : mac.Skor1 < mac.Skor2 ? 0 : 0.5;
            double degisim = K * (gercek - beklenen);

            puanlar[mac.Takim1Id] = ra + degisim;
            puanlar[mac.Takim2Id] = rb - degisim;
        }

        return puanlar;
    }

    /// <summary>Puanı <paramref name="ra"/> olan takımın, puanı <paramref name="rb"/> olan takımı yenme olasılığı (0-1).</summary>
    public static double KazanmaOlasiligi(double ra, double rb) => 1.0 / (1.0 + Math.Pow(10, (rb - ra) / 400.0));
}
