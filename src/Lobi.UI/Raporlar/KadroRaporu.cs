using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Lobi.Entities;
using static Lobi.UI.Raporlar.RaporOgeleri;

namespace Lobi.UI.Raporlar;

/// <summary>Tüm oyunların takımları ve kadroları; oyunlara göre bölümlere ayrılır.</summary>
public class KadroRaporu : XtraReport
{
    /// <param name="takimlar">Oyunu ve oyuncuları yüklü takımlar.</param>
    public KadroRaporu(IReadOnlyList<Takim> takimlar)
    {
        var baslik = SayfayiHazirla(this, "Takım Kadroları");
        int oyuncu = takimlar.Sum(t => t.Oyuncular.Count);
        baslik.HeightF = BaslikEkle(baslik, "Takım kadroları", "Takımlar ve oyuncular",
            $"{takimlar.Select(t => t.OyunId).Distinct().Count()} oyun  •  {takimlar.Count} takım  •  {oyuncu} oyuncu") + 4;

        foreach (var oyun in takimlar.GroupBy(t => t.Oyun.Ad).OrderBy(g => g.Key))
        {
            var bant = new SubBand();
            float y = BolumBasligi(bant, $"{oyun.Key}  ({oyun.Count()} takım)", 6);
            var satirlar = oyun.OrderBy(t => t.Ad).Select(t => new[]
            {
                t.Ad,
                t.Kisaltma,
                t.Oyuncular.Count == 0
                    ? "-"
                    : string.Join(", ", t.Oyuncular.OrderBy(o => o.Id).Select(o => o.Rol is null ? o.Nick : $"{o.Nick} ({o.Rol})"))
            }).ToList();

            var tablo = Tablo(y, new float[] { 190, 60, 497 }, new[] { "Takım", "Kısa", "Kadro" }, satirlar,
                new[] { TextAlignment.MiddleLeft, TextAlignment.MiddleCenter, TextAlignment.MiddleLeft });
            bant.Controls.Add(tablo);
            bant.HeightF = y + tablo.HeightF + 10;
            baslik.SubBands.Add(bant);
        }
    }
}
