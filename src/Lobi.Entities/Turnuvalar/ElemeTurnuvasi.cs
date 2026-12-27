namespace Lobi.Entities;

/// <summary>Kaybedenin elendiği, 4, 8 veya 16 takımla oynanan turnuva.</summary>
public class ElemeTurnuvasi : Turnuva
{
    public override string FormatAdi => "Eleme";

    public override int EnFazlaTakim => 16;

    public override bool TakimSayisiUygunMu(int takimSayisi, out string? neden)
    {
        if (takimSayisi is 4 or 8 or 16)
        {
            neden = null;
            return true;
        }

        neden = "Eleme turnuvası 4, 8 veya 16 takımla oynanır.";
        return false;
    }

    /// <summary>
    /// İlk turu klasik ağaç düzeninde eşleştirir: listedeki sıra tohum sırasıdır,
    /// 8 takımda eşleşmeler 1-8, 4-5, 2-7, 3-6 olur; böylece 1 ve 2 ancak finalde karşılaşabilir.
    /// </summary>
    public override IReadOnlyList<Mac> FiksturOlustur(IReadOnlyList<Takim> takimlar)
    {
        FiksturOncesiKontrol(takimlar);

        var tohumlar = TohumSirasi(takimlar.Count);
        var maclar = new List<Mac>();
        for (int i = 0; i < tohumlar.Count; i += 2)
        {
            var takim1 = takimlar[tohumlar[i] - 1];
            var takim2 = takimlar[tohumlar[i + 1] - 1];
            maclar.Add(MacOlustur(takim1, takim2, 1, i / 2 + 1));
        }

        return maclar;
    }

    /// <summary>
    /// Bir turun tüm maçları oynandıysa kazananlardan sonraki turu üretir.
    /// Final oynandıysa boş liste döner. Maçların Takim1 ve Takim2 bilgileri yüklü olmalıdır.
    /// </summary>
    public IReadOnlyList<Mac> SonrakiTuruOlustur(IReadOnlyList<Mac> buTurunMaclari)
    {
        if (buTurunMaclari.Count == 0)
            throw new DogrulamaHatasi("Bu turda maç yok.");
        if (buTurunMaclari.Any(m => m.Durum != MacDurumu.Oynandi))
            throw new DogrulamaHatasi("Sonraki tura geçmek için bu turun tüm maçları oynanmalı.");
        if (buTurunMaclari.Count == 1)
            return Array.Empty<Mac>();

        var sirali = buTurunMaclari.OrderBy(m => m.EslesmeNo).ToList();
        int sonrakiTur = sirali[0].Tur + 1;
        var yeniMaclar = new List<Mac>();

        for (int i = 0; i < sirali.Count; i += 2)
        {
            var kazanan1 = sirali[i].Kazanan ?? throw new DogrulamaHatasi("Kazananı belli olmayan maç var.");
            var kazanan2 = sirali[i + 1].Kazanan ?? throw new DogrulamaHatasi("Kazananı belli olmayan maç var.");
            yeniMaclar.Add(MacOlustur(kazanan1, kazanan2, sonrakiTur, i / 2 + 1));
        }

        return yeniMaclar;
    }

    public override void SonucuDogrula(int skor1, int skor2)
    {
        base.SonucuDogrula(skor1, skor2);
        if (skor1 == skor2)
            throw new DogrulamaHatasi("Eleme maçında beraberlik olamaz, bir takım kazanmalı.");
    }

    public override string TurAdi(int tur)
    {
        // Katılımcılar yüklenmediyse takım sayısı ilk turdaki maç sayısından bulunur.
        int toplamTakim = Katilimcilar.Count > 0 ? Katilimcilar.Count : Maclar.Count(m => m.Tur == 1) * 2;
        return TurAdiniBul(tur, toplamTakim);
    }

    /// <summary>Turun adını verir: Final, Yarı Final, Çeyrek Final, Son 16.</summary>
    public static string TurAdiniBul(int tur, int toplamTakim)
    {
        int kalanTakim = toplamTakim >> (tur - 1);
        return kalanTakim switch
        {
            2 => "Final",
            4 => "Yarı Final",
            8 => "Çeyrek Final",
            16 => "Son 16",
            _ => $"{tur}. Tur"
        };
    }

    /// <summary>Ağaç düzeni için tohum sırası: 4 takım → 1,4,2,3; 8 takım → 1,8,4,5,2,7,3,6.</summary>
    private static List<int> TohumSirasi(int takimSayisi)
    {
        var sira = new List<int> { 1, 2 };
        while (sira.Count < takimSayisi)
        {
            int toplam = sira.Count * 2 + 1;
            sira = sira.SelectMany(t => new[] { t, toplam - t }).ToList();
        }

        return sira;
    }
}
