using Lobi.Entities;

namespace Lobi.Business.Servisler;

/// <summary>
/// İki takımın endeksinden çıkan kazanma şansı. <paramref name="Olasilik1"/> birinci takımın olasılığıdır (0-1);
/// <paramref name="Favori"/> 1 birinci takım, -1 ikinci takım, 0 endeksler eşit.
/// </summary>
public record KazanmaSansi(double Olasilik1, int Favori)
{
    public int Yuzde1 => (int)Math.Round(100 * Olasilik1);

    public int Yuzde2 => 100 - Yuzde1;

    public decimal Oran1 => LobiEndeksi.Oran(Olasilik1);

    public decimal Oran2 => LobiEndeksi.Oran(1 - Olasilik1);
}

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

    /// <summary>İki takımın endeksine göre favori, kazanma yüzdeleri ve oranlar.</summary>
    public static KazanmaSansi Sans(double puan1, double puan2) =>
        new(KazanmaOlasiligi(puan1, puan2), Math.Sign(puan1 - puan2));

    /// <summary>Oran yalnızca güç göstergesidir: 1 / olasılık, iki ondalık; olasılık en az 0.01 sayılır.</summary>
    public static decimal Oran(double olasilik) => Math.Round(1m / (decimal)Math.Max(olasilik, 0.01), 2);

    /// <summary>
    /// Maça girerkenki endekse sayılacak maçlar. Oynanmış maçta yalnızca işlem sırasında (tarih, kimlik) ondan
    /// önce gelenler sayılır (sonradan oynananlar "maç öncesi"ni değiştirmez); oynanmamış maçta hepsi sayılır.
    /// </summary>
    public static IEnumerable<Mac> MacOncekiler(IEnumerable<Mac> maclar, Mac mac)
    {
        if (mac.Durum != MacDurumu.Oynandi)
            return maclar.Where(m => m.Id != mac.Id);

        var sira = (mac.Tarih ?? DateTime.MinValue, mac.Id);
        return maclar.Where(m => (m.Tarih ?? DateTime.MinValue, m.Id).CompareTo(sira) < 0);
    }
}
