using Lobi.Entities;

namespace Lobi.DataAccess.Tohumlama;

public static partial class OrnekVeri
{
    /// <summary>
    /// Birkaç tanınmış örnek oyuncuya kurgusal kariyer geçmişi ve kısa biyografi ekler; profil ekranı boş görünmesin diye.
    /// Yalnızca hiç transfer kaydı yokken çalışır; oyuncu ya da takım silinmişse o oyuncuyu atlar.
    /// Geçmişler ve yazılar uygulamaya özgü kurgudur.
    /// </summary>
    public static bool KariyerleriEkle(LobiContext db)
    {
        if (db.TransferKayitlari.Any())
            return false;

        var oyunlar = db.Oyunlar.ToDictionary(o => o.Id, o => o.Kisaltma);
        var takimlar = db.Takimlar.ToList();
        var oyuncular = db.Oyuncular.ToList();
        bool eklendi = false;

        Takim? TakimBul(string oyun, string ad) => takimlar.FirstOrDefault(t => t.Ad == ad && oyunlar[t.OyunId] == oyun);

        void Ekle(string oyun, string nick, string biyografi, params (string? Eski, string Yeni, DateTime Tarih)[] gecmis)
        {
            var guncel = gecmis.Length > 0 ? TakimBul(oyun, gecmis[^1].Yeni) : null;
            var oyuncu = oyuncular.FirstOrDefault(o => o.Nick == nick && (guncel is null || o.TakimId == guncel.Id));
            if (oyuncu is null)
                return;

            foreach (var (eskiAd, yeniAd, tarih) in gecmis)
            {
                var eski = eskiAd is null ? null : TakimBul(oyun, eskiAd);
                var yeni = TakimBul(oyun, yeniAd);
                db.TransferKayitlari.Add(new TransferKaydi
                {
                    OyuncuId = oyuncu.Id,
                    EskiTakimId = eski?.Id,
                    EskiTakimAdi = eskiAd,
                    YeniTakimId = yeni?.Id,
                    YeniTakimAdi = yeniAd,
                    Tarih = tarih
                });
            }

            if (gecmis.Length > 0)
                oyuncu.TakimaKatilmaTarihi = gecmis[^1].Tarih;
            oyuncu.Biyografi ??= biyografi;
            eklendi = true;
        }

        Ekle("LoL", "Realer",
            "T2'nin orta koridordaki değişmez ismi. Kariyerine T2'de başladı ve başka forma giymedi; sakin oyunu ve maçın son anlarında yaptığı hamlelerle Lobi liglerinin en tanınan oyuncusu.",
            (null, "T2", new DateTime(2013, 2, 1)));
        Ekle("LoL", "Chewy",
            "Hanwha Half-Life'ta geçen yılların ardından Gen.H'ye katılan orta koridor oyuncusu. Hatasız koridor evresi ve sabırlı oyun anlayışıyla tanınır.",
            ("Hanwha Half-Life", "Gen.H", new DateTime(2022, 11, 20)));
        Ekle("LoL", "NoCap",
            "Cloud10'dan G3 Esports'a geçen, risk almaktan çekinmeyen orta koridor oyuncusu. Takımının saldırgan oyun planının merkezinde yer alır.",
            ("Cloud10", "G3 Esports", new DateTime(2019, 11, 20)));
        Ekle("VAL", "Rouge",
            "Frantic'teki döneminin ardından BKL Esports'a katılan enerjik oyuncu. Kısa sürede takımın Valorant kadrosunun yüzü oldu.",
            ("Frantic", "BKL Esports (Big King Life)", new DateTime(2024, 11, 15)));
        Ekle("CS2", "NiKe",
            "Sert tüfek oyunuyla bilinen deneyimli yıldız. KATZ ve Natus Perdere formalarının ardından Pigeons Esports'a katıldı; takımının en çok güvendiği isimlerden biri.",
            ("KATZ", "Natus Perdere", new DateTime(2023, 7, 1)),
            ("Natus Perdere", "Pigeons Esports", new DateTime(2025, 1, 10)));
        Ekle("CS2", "dank",
            "Team Sprite'ın altyapısından çıkan genç yetenek. Saldırgan giriş oyunuyla kısa sürede takımının vazgeçilmez ismi oldu.",
            (null, "Team Sprite", new DateTime(2023, 2, 1)));

        // Transfer kaydı olmayan ama biyografisi olan yıldız: kayıtlardan önceden beri takımında.
        var zyw = oyuncular.FirstOrDefault(o => o.Nick == "ZywTwo");
        if (zyw is not null && zyw.Biyografi is null)
        {
            zyw.Biyografi = "Team Vitamin'in keskin nişancısı. Takımın oyun planı çoğu zaman onun etrafında kurulur; rakipler onu durdurulması gereken ilk isim olarak görür.";
            eklendi = true;
        }

        db.SaveChanges();
        return eklendi;
    }
}
