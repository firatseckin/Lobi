namespace Lobi.Entities;

/// <summary>Her takımın diğer tüm takımlarla oynadığı, puan tablosuyla sonuçlanan turnuva.</summary>
public class LigTurnuvasi : Turnuva
{
    /// <summary>true ise her eşleşme rövanşlı (iki kez) oynanır.</summary>
    public bool CiftDevreli { get; set; }

    public int GalibiyetPuani { get; set; } = 3;

    public int BeraberlikPuani { get; set; } = 1;

    public override string FormatAdi => CiftDevreli ? "Lig (çift devre)" : "Lig";

    public override string TurAdi(int tur) => $"{tur}. Hafta";

    public override int EnFazlaTakim => 20;

    public override bool TakimSayisiUygunMu(int takimSayisi, out string? neden)
    {
        if (takimSayisi < 3)
        {
            neden = "Lig için en az 3 takım gerekir.";
            return false;
        }

        if (takimSayisi > EnFazlaTakim)
        {
            neden = $"Lig en fazla {EnFazlaTakim} takımla oynanabilir.";
            return false;
        }

        neden = null;
        return true;
    }

    /// <summary>
    /// Çember (round-robin) yöntemi: ilk takım sabit kalır, diğerleri her turda bir sıra kayar.
    /// Takım sayısı tekse her turda bir takım bay geçer.
    /// </summary>
    public override IReadOnlyList<Mac> FiksturOlustur(IReadOnlyList<Takim> takimlar)
    {
        FiksturOncesiKontrol(takimlar);

        var sira = new List<Takim?>(takimlar);
        if (sira.Count % 2 == 1)
            sira.Add(null); // bay

        int n = sira.Count;
        var maclar = new List<Mac>();

        for (int tur = 1; tur < n; tur++)
        {
            int eslesmeNo = 1;
            for (int i = 0; i < n / 2; i++)
            {
                var a = sira[i];
                var b = sira[n - 1 - i];
                if (a is null || b is null)
                    continue;

                // Ev sahibi avantajı dengelensin diye tek ve çift turlarda yer değiştir.
                var (takim1, takim2) = tur % 2 == 1 ? (a, b) : (b, a);
                maclar.Add(MacOlustur(takim1, takim2, tur, eslesmeNo++));
            }

            var son = sira[n - 1];
            sira.RemoveAt(n - 1);
            sira.Insert(1, son);
        }

        if (CiftDevreli)
        {
            int ilkDevreTurSayisi = n - 1;
            var rovanslar = maclar
                .Select(m => MacOlustur(m.Takim2, m.Takim1, m.Tur + ilkDevreTurSayisi, m.EslesmeNo))
                .ToList();
            maclar.AddRange(rovanslar);
        }

        return maclar;
    }

    /// <summary>
    /// Oynanmış maçlardan puan tablosunu hesaplar. Sıralama: puan, averaj, atılan, takım adı.
    /// </summary>
    public List<PuanSatiri> PuanDurumuHesapla(IEnumerable<Takim> takimlar, IEnumerable<Mac> maclar)
    {
        var tablo = takimlar.ToDictionary(t => t.Id, t => new PuanSatiri(t));

        foreach (var mac in maclar.Where(m => m.Durum == MacDurumu.Oynandi))
        {
            if (mac.Skor1 is not int skor1 || mac.Skor2 is not int skor2)
                continue;
            if (!tablo.TryGetValue(mac.Takim1Id, out var satir1) || !tablo.TryGetValue(mac.Takim2Id, out var satir2))
                continue;

            satir1.MacEkle(skor1, skor2);
            satir2.MacEkle(skor2, skor1);
        }

        foreach (var satir in tablo.Values)
            satir.PuanHesapla(GalibiyetPuani, BeraberlikPuani);

        var sirali = tablo.Values
            .OrderByDescending(s => s.Puan)
            .ThenByDescending(s => s.Averaj)
            .ThenByDescending(s => s.Atilan)
            .ThenBy(s => s.TakimAdi)
            .ToList();

        for (int i = 0; i < sirali.Count; i++)
            sirali[i].Sira = i + 1;

        return sirali;
    }
}
