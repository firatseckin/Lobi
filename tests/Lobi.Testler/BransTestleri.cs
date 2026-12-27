using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Testler;

/// <summary>Branşların (e-spor, saha sporu) kendi kurallarını ve eski veritabanının yükseltilmesini sınar.</summary>
public sealed class BransTestleri
{
    [Fact]
    public void Espor_AlanlariKillDeathAsist()
    {
        var alanlar = Brans.Getir(BransTuru.Espor).IstatistikAlanlari;

        Assert.Equal(new[] { "K", "D", "A" }, alanlar.Select(a => a.Kod));
        Assert.Equal(new[] { "Kill", "Death", "Asist" }, alanlar.Select(a => a.Ad));
        Assert.Equal(new[] { true, false, true }, alanlar.Select(a => a.YuksekIyi));
    }

    [Fact]
    public void SahaSporu_AlanlariGolAsist()
    {
        var alanlar = Brans.Getir(BransTuru.SahaSporu).IstatistikAlanlari;

        Assert.Equal(new[] { "G", "A" }, alanlar.Select(a => a.Kod));
        Assert.Equal(new[] { "Gol", "Asist" }, alanlar.Select(a => a.Ad));
        Assert.All(alanlar, a => Assert.True(a.YuksekIyi));
    }

    [Fact]
    public void Espor_HaritaKullanir_SahaGolKullanir()
    {
        var espor = new Oyun().Brans; // Branş seçilmeyen oyun e-spordur.
        var saha = new Oyun { BransTuru = BransTuru.SahaSporu }.Brans;

        Assert.Equal(("E-spor", "Harita", true, false), (espor.Ad, espor.SkorBirimi, espor.HaritaKullanir, espor.GolOlayiKullanir));
        Assert.Equal(("Saha sporu", "Gol", false, true), (saha.Ad, saha.SkorBirimi, saha.HaritaKullanir, saha.GolOlayiKullanir));
    }

    [Fact]
    public void EskiVeritabani_YukseltilinceVeriKorunur()
    {
        using var veritabani = new TestVeritabani(migrate: false);

        // Branş öncesi şemada BransTuru sütunu yok; bu yüzden kayıtlar bugünkü modelle değil ham SQL ile eklenir.
        using (var db = veritabani.Context())
        {
            db.Database.Migrate("MacTahminleri");
            db.Database.ExecuteSqlRaw("""
                INSERT INTO Oyunlar (Id, Ad, Kisaltma, TakimBasinaOyuncu, OlusturmaTarihi)
                VALUES (1, 'Valorant', 'VAL', 5, '2026-01-01 12:00:00');

                INSERT INTO Takimlar (Id, Ad, Kisaltma, RozetRengi, OyunId, OlusturmaTarihi)
                VALUES (1, 'Anka', 'ANK', '#E63946', 1, '2026-01-01 12:00:00'),
                       (2, 'Poyraz', 'PYZ', '#2FA4E7', 1, '2026-01-01 12:00:00');

                INSERT INTO Turnuvalar (Id, Ad, BaslangicTarihi, OdulHavuzu, Durum, OyunId, Format,
                                        CiftDevreli, GalibiyetPuani, BeraberlikPuani, OlusturmaTarihi)
                VALUES (1, 'Eski Kupa', '2026-01-10 00:00:00', '1500.0', 'Tamamlandi', 1, 'Lig',
                        0, 3, 1, '2026-01-01 12:00:00');

                INSERT INTO TurnuvaTakimlari (TurnuvaId, TakimId, Sira, KatilimTarihi)
                VALUES (1, 1, 1, '2026-01-01 12:00:00'),
                       (1, 2, 2, '2026-01-01 12:00:00');

                INSERT INTO Maclar (Id, TurnuvaId, Takim1Id, Takim2Id, Tur, EslesmeNo, Tarih, Skor1, Skor2,
                                    Durum, OlusturmaTarihi)
                VALUES (1, 1, 1, 2, 1, 1, '2026-01-10 20:00:00', 2, 1, 'Oynandi', '2026-01-01 12:00:00');
                """);
        }

        using (var db = veritabani.Context())
            db.Database.Migrate();

        using var okuma = veritabani.Context();

        var oyun = Assert.Single(okuma.Oyunlar.ToList());
        Assert.Equal(("Valorant", "VAL", 5), (oyun.Ad, oyun.Kisaltma, oyun.TakimBasinaOyuncu));
        Assert.Equal(BransTuru.Espor, oyun.BransTuru);
        Assert.Equal(new[] { "Anka", "Poyraz" }, okuma.Takimlar.OrderBy(t => t.Id).Select(t => t.Ad).ToList());

        var turnuva = Assert.Single(okuma.Turnuvalar.Include(t => t.Katilimcilar).ToList());
        Assert.Equal(("Eski Kupa", 1500m, TurnuvaDurumu.Tamamlandi), (turnuva.Ad, turnuva.OdulHavuzu, turnuva.Durum));
        Assert.Equal(2, turnuva.Katilimcilar.Count);

        var mac = Assert.Single(okuma.Maclar.ToList());
        Assert.Equal((2, 1, MacDurumu.Oynandi), (mac.Skor1!.Value, mac.Skor2!.Value, mac.Durum));
    }
}
