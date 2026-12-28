namespace Lobi.Entities;

/// <summary>Saha sporu (halı saha): skor atılan gol sayısıdır; istatistikler gol ve asisttir.</summary>
public sealed class SahaSporuBransi : Brans
{
    public override string Ad => "Saha sporu";

    public override string SkorBirimi => "Gol";

    public override bool HaritaKullanir => false;

    public override bool GolOlayiKullanir => true;

    public override IReadOnlyList<IstatistikAlani> IstatistikAlanlari { get; } =
    [
        new("G", "Gol", YuksekIyi: true),
        new("A", "Asist", YuksekIyi: true)
    ];

    public override IReadOnlyList<KrallikTuru> Kralliklar { get; } =
    [
        new("G", "Gol krallığı"),
        new("A", "Asist krallığı"),
        KrallikTuru.Mvp
    ];

    public override bool TakimMaclariSayilir => true;

    /// <summary>Gol ve asistler gol olaylarından sayılır; elle girilen satırlar kullanılmaz.</summary>
    public override Dictionary<int, Dictionary<string, decimal>> Toplamlar(
        IReadOnlyList<Mac> maclar, IReadOnlyList<OyuncuMacIstatistigi> satirlar) =>
        Say(maclar.Where(m => m.Durum == MacDurumu.Oynandi).SelectMany(m => m.Olaylar));

    /// <summary>Golün kimin için atıldığı olayda yazar; oyuncunun bugünkü takımına bakılmaz.</summary>
    public override Dictionary<int, Dictionary<string, decimal>> TakimToplamlari(
        IReadOnlyList<Mac> maclar, IReadOnlyList<OyuncuMacIstatistigi> satirlar, int takimId) =>
        Say(maclar.Where(m => m.Durum == MacDurumu.Oynandi).SelectMany(m => m.Olaylar).Where(o => o.TakimId == takimId));

    /// <summary>En yüksek gol × 2 + asist; eşitlikte çok gol.</summary>
    protected override int? KazananinEnIyisi(Mac mac, int kazananTakimId, IReadOnlyList<OyuncuMacIstatistigi> satirlar) =>
        // Takım olaydan okunur: oyuncu maçtan sonra transfer olsa da golü o gün oynadığı takımındır.
        Say(mac.Olaylar.Where(o => o.TakimId == kazananTakimId))
            .OrderByDescending(x => x.Value["G"] * 2 + x.Value["A"])
            .ThenByDescending(x => x.Value["G"])
            .ThenBy(x => x.Key)
            .Select(x => (int?)x.Key)
            .FirstOrDefault();

    private static Dictionary<int, Dictionary<string, decimal>> Say(IEnumerable<MacOlayi> olaylar)
    {
        var toplamlar = new Dictionary<int, Dictionary<string, decimal>>();

        void Ekle(int? oyuncuId, string kod)
        {
            if (oyuncuId is not int id)
                return;
            if (!toplamlar.TryGetValue(id, out var degerler))
                toplamlar[id] = degerler = new Dictionary<string, decimal> { ["G"] = 0, ["A"] = 0 };
            degerler[kod]++;
        }

        foreach (var gol in olaylar.Where(o => o.Tur == OlayTuru.Gol))
        {
            Ekle(gol.OyuncuId, "G");
            Ekle(gol.AsistOyuncuId, "A");
        }

        return toplamlar;
    }
}
