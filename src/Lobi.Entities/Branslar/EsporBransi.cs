namespace Lobi.Entities;

/// <summary>E-spor: skor kazanılan harita sayısıdır; istatistikler kill, death ve asisttir.</summary>
public sealed class EsporBransi : Brans
{
    public override string Ad => "E-spor";

    public override string SkorBirimi => "Harita";

    public override bool HaritaKullanir => true;

    public override bool GolOlayiKullanir => false;

    public override IReadOnlyList<IstatistikAlani> IstatistikAlanlari { get; } =
    [
        new("K", "Kill", YuksekIyi: true),
        new("D", "Death", YuksekIyi: false),
        new("A", "Asist", YuksekIyi: true)
    ];

    public override IReadOnlyList<IstatistikAlani> KrallikAlanlari =>
        [.. IstatistikAlanlari, new("KD", "K/D", YuksekIyi: true)];

    public override IReadOnlyList<KrallikTuru> Kralliklar { get; } =
    [
        new("K", "Kill krallığı"),
        new("A", "Asist krallığı"),
        new("KD", "K/D sıralaması"),
        KrallikTuru.Mvp,
        KrallikTuru.Harita
    ];

    /// <summary>Girilen satırları toplar; "KD" kill/death oranıdır (death 0 ise kill sayısı).</summary>
    public override Dictionary<int, Dictionary<string, decimal>> Toplamlar(
        IReadOnlyList<Mac> maclar, IReadOnlyList<OyuncuMacIstatistigi> satirlar)
    {
        var oynananlar = maclar.Where(m => m.Durum == MacDurumu.Oynandi).Select(m => m.Id).ToHashSet();
        return satirlar
            .Where(s => oynananlar.Contains(s.MacId))
            .GroupBy(s => s.OyuncuId)
            .ToDictionary(g => g.Key, g =>
            {
                decimal kill = g.Sum(s => s.Deger1);
                decimal death = g.Sum(s => s.Deger2);
                decimal oran = death == 0 ? kill : Math.Round(kill / death, 2, MidpointRounding.AwayFromZero);
                return new Dictionary<string, decimal>
                {
                    ["K"] = kill,
                    ["D"] = death,
                    ["A"] = g.Sum(s => s.Deger3),
                    ["KD"] = oran
                };
            });
    }

    /// <summary>En yüksek (Kill + Asist) / Death (death 0 ise 1 sayılır); eşitlikte çok kill, az death.</summary>
    protected override int? KazananinEnIyisi(Mac mac, int kazananTakimId, IReadOnlyList<OyuncuMacIstatistigi> satirlar)
    {
        var takim = (kazananTakimId == mac.Takim1Id ? mac.Takim1 : mac.Takim2)
            ?? throw new InvalidOperationException("MVP önerisi için maçın takımları ve kadroları yüklenmiş olmalı.");
        var kadro = takim.Oyuncular.Select(o => o.Id).ToHashSet();

        return satirlar
            .Where(s => s.MacId == mac.Id && kadro.Contains(s.OyuncuId))
            .OrderByDescending(s => (s.Deger1 + s.Deger3) / (double)Math.Max(s.Deger2, 1))
            .ThenByDescending(s => s.Deger1)
            .ThenBy(s => s.Deger2)
            .ThenBy(s => s.OyuncuId)
            .Select(s => (int?)s.OyuncuId)
            .FirstOrDefault();
    }
}
