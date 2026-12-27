using Lobi.Business.Servisler;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Testler;

/// <summary>Sosyal veri modeli: erişim anahtarları, taraftar oyları, tepki sayaçları ve takım başvuruları.</summary>
public sealed class SosyalModelTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;

    public SosyalModelTestleri() => _ornek = _veritabani.OrnekKur();

    public void Dispose() => _veritabani.Dispose();

    [Fact]
    public void AyniCihazAyniOyTuru_IkinciKayitReddedilir()
    {
        var mac = TurnuvaOlustur().Maclar.First();
        Ekle(Oy(mac, "telefon-1", OyTuru.Kazanan));
        // Aynı cihaz öbür oy türünü, başka cihaz da aynı türü kullanabilir.
        Ekle(Oy(mac, "telefon-1", OyTuru.Mvp));
        Ekle(Oy(mac, "telefon-2", OyTuru.Kazanan));

        Assert.Throws<DbUpdateException>(() => Ekle(Oy(mac, "telefon-1", OyTuru.Kazanan)));

        using var db = _veritabani.Context();
        Assert.Equal(3, db.TaraftarOylari.Count());
    }

    [Fact]
    public void TaraftarOyu_CihazKimligiBosVeyaUzunOlamaz()
    {
        Assert.Throws<DogrulamaHatasi>(() => new TaraftarOyu { CihazKimligi = "  " });
        Assert.Throws<DogrulamaHatasi>(() => new TaraftarOyu { CihazKimligi = new string('a', 65) });
        Assert.Equal(64, new TaraftarOyu { CihazKimligi = new string('a', 64) }.CihazKimligi.Length);
    }

    [Fact]
    public void Basvuru_AdSiniriTakimlaAyni()
    {
        Assert.Throws<DogrulamaHatasi>(() => new Basvuru { TakimAdi = new string('a', 81) });

        // Sınır Takım ile birebir aynı: 50 karakter geçer, 51 geçmez.
        var enUzun = new string('a', 50);
        Assert.Equal(enUzun, new Basvuru { TakimAdi = enUzun }.TakimAdi);
        Assert.Equal(enUzun, new Takim { Ad = enUzun }.Ad);
        Assert.Throws<DogrulamaHatasi>(() => new Basvuru { TakimAdi = enUzun + "a" });
        Assert.Throws<DogrulamaHatasi>(() => new Takim { Ad = enUzun + "a" });
    }

    [Fact]
    public void Basvuru_AlanlariTakimVeOyuncuGibiDogrulanir()
    {
        Assert.Throws<DogrulamaHatasi>(() => new Basvuru { TakimAdi = "   " });
        Assert.Throws<DogrulamaHatasi>(() => new Basvuru { Kisaltma = "A" });
        Assert.Throws<DogrulamaHatasi>(() => new Basvuru { Kisaltma = "ABCDEF" });
        Assert.Throws<DogrulamaHatasi>(() => new Basvuru { RozetRengi = "kırmızı" });
        Assert.Throws<DogrulamaHatasi>(() => new BasvuruOyuncusu { Nick = " " });
        Assert.Throws<DogrulamaHatasi>(() => new BasvuruOyuncusu { Nick = new string('a', 31) });
        Assert.Throws<DogrulamaHatasi>(() => new BasvuruOyuncusu { Rol = new string('a', 21) });

        var basvuru = new Basvuru { Kisaltma = " yeni ", RozetRengi = "#aabbcc" };
        Assert.Equal("YENI", basvuru.Kisaltma);
        Assert.Equal("#AABBCC", basvuru.RozetRengi);
        Assert.Equal(BasvuruDurumu.Bekliyor, basvuru.Durum);
        Assert.Null(new BasvuruOyuncusu { Rol = "  " }.Rol);
    }

    [Fact]
    public void Basvuru_ScriptMetniDuzSaklanir()
    {
        const string metin = "<script>x</script>";
        var turnuva = TurnuvaOlustur();

        Ekle(YeniBasvuru(turnuva.Id, metin, new BasvuruOyuncusu { Nick = metin, Rol = "<b>&amp;</b>" }));

        using var db = _veritabani.Context();
        var kayitli = db.Basvurular.Include(b => b.Oyuncular).Single();
        Assert.Equal(metin, kayitli.TakimAdi);
        var oyuncu = Assert.Single(kayitli.Oyuncular);
        Assert.Equal(metin, oyuncu.Nick);
        Assert.Equal("<b>&amp;</b>", oyuncu.Rol);
    }

    [Fact]
    public void ErisimAnahtari_Benzersiz()
    {
        Ekle(new ErisimAnahtari { Anahtar = "AbCdEfGhIjKlMnOpQrStUv", Tur = ErisimTuru.Takip });
        // base64url büyük/küçük harfe duyarlıdır: harf farkı başka anahtar demektir.
        Ekle(new ErisimAnahtari { Anahtar = "abcdefghijklmnopqrstuv", Tur = ErisimTuru.Takip });

        Assert.Throws<DbUpdateException>(() =>
            Ekle(new ErisimAnahtari { Anahtar = "AbCdEfGhIjKlMnOpQrStUv", Tur = ErisimTuru.Hakem }));

        using var db = _veritabani.Context();
        Assert.Equal(2, db.ErisimAnahtarlari.Count());
        Assert.All(db.ErisimAnahtarlari, a => Assert.True(a.Aktif));
    }

    [Fact]
    public void TepkiSayaci_MacVeEmojiBasinaTekSatir()
    {
        var mac = TurnuvaOlustur().Maclar.First();
        Ekle(new TepkiSayaci { MacId = mac.Id, Emoji = "🔥", Adet = 3 });
        Ekle(new TepkiSayaci { MacId = mac.Id, Emoji = "😂", Adet = 1 });

        Assert.Throws<DbUpdateException>(() => Ekle(new TepkiSayaci { MacId = mac.Id, Emoji = "🔥" }));

        using var db = _veritabani.Context();
        Assert.Equal(3, db.TepkiSayaclari.Single(s => s.MacId == mac.Id && s.Emoji == "🔥").Adet);
    }

    [Fact]
    public void TurnuvaSilinince_SosyalKayitlarDaSilinir()
    {
        var turnuva = TurnuvaOlustur();
        SosyalKayitlarEkle(turnuva);

        new TurnuvaServisi().Sil(turnuva.Id);

        using var db = _veritabani.Context();
        Assert.Empty(db.ErisimAnahtarlari);
        Assert.Empty(db.TaraftarOylari);
        Assert.Empty(db.TepkiSayaclari);
        Assert.Empty(db.Basvurular);
        Assert.Empty(db.BasvuruOyunculari);
        Assert.Equal(8, db.Takimlar.Count());
    }

    [Fact]
    public void MacSilinince_MacaBagliKayitlarSilinir()
    {
        var turnuva = TurnuvaOlustur();
        SosyalKayitlarEkle(turnuva);

        using (var db = _veritabani.Context())
        {
            db.Maclar.Remove(db.Maclar.Find(turnuva.Maclar.First().Id)!);
            db.SaveChanges();
        }

        using var kontrol = _veritabani.Context();
        Assert.Empty(kontrol.TaraftarOylari);
        Assert.Empty(kontrol.TepkiSayaclari);
        // Turnuvaya ve başvuruya ait anahtarlar ile başvurunun kendisi kalır.
        Assert.Equal(
            new[] { ErisimTuru.Kayit, ErisimTuru.TakimDaveti },
            kontrol.ErisimAnahtarlari.AsEnumerable().Select(a => a.Tur).Order());
        Assert.Single(kontrol.Basvurular);
    }

    [Fact]
    public void TakimSilinince_AnahtariSilinirBasvurusuKalir()
    {
        var turnuva = TurnuvaOlustur();
        int takimId = _ornek.LolTakimIdleri[0]; // Turnuvada yer almadığı için silinebilir.
        var basvuru = YeniBasvuru(turnuva.Id, "Çınar", new BasvuruOyuncusu { Nick = "Çınar1" });
        basvuru.MevcutTakimId = takimId;
        Ekle(basvuru);
        Ekle(new ErisimAnahtari { Anahtar = "takim", Tur = ErisimTuru.TakimDaveti, TakimId = takimId });

        new TakimServisi().Sil(takimId);

        using var db = _veritabani.Context();
        Assert.Empty(db.ErisimAnahtarlari);
        var kalan = db.Basvurular.Include(b => b.Oyuncular).Single();
        Assert.Null(kalan.MevcutTakimId);
        Assert.Equal("Çınar", kalan.TakimAdi);
        Assert.Single(kalan.Oyuncular);
    }

    [Fact]
    public void OyuncuSilinince_MvpOyuSilinir()
    {
        var mac = TurnuvaOlustur().Maclar.First();
        int oyuncuId;
        using (var db = _veritabani.Context())
            oyuncuId = db.Oyuncular.First(o => o.TakimId == mac.Takim1Id).Id;
        Ekle(new TaraftarOyu { MacId = mac.Id, CihazKimligi = "telefon-1", Tur = OyTuru.Mvp, OyuncuId = oyuncuId });
        Ekle(Oy(mac, "telefon-1", OyTuru.Kazanan));

        new OyuncuServisi().Sil(oyuncuId);

        using var kontrol = _veritabani.Context();
        Assert.Equal(OyTuru.Kazanan, Assert.Single(kontrol.TaraftarOylari).Tur);
    }

    /// <summary>Turnuvaya her türden birer anahtar, bir oy, bir tepki ve bir başvuru ekler.</summary>
    private void SosyalKayitlarEkle(Turnuva turnuva)
    {
        var mac = turnuva.Maclar.First();
        var basvuru = YeniBasvuru(turnuva.Id, "Yeni Takım", new BasvuruOyuncusu { Nick = "kaptan" });
        Ekle(basvuru);
        Ekle(new ErisimAnahtari { Anahtar = "kayit", Tur = ErisimTuru.Kayit, TurnuvaId = turnuva.Id });
        Ekle(new ErisimAnahtari { Anahtar = "davet", Tur = ErisimTuru.TakimDaveti, BasvuruId = basvuru.Id });
        Ekle(new ErisimAnahtari { Anahtar = "hakem", Tur = ErisimTuru.Hakem, MacId = mac.Id });
        Ekle(Oy(mac, "telefon-1", OyTuru.Kazanan));
        Ekle(new TepkiSayaci { MacId = mac.Id, Emoji = "👏", Adet = 1 });
    }

    private static TaraftarOyu Oy(Mac mac, string cihaz, OyTuru tur) =>
        new() { MacId = mac.Id, CihazKimligi = cihaz, Tur = tur, TakimId = mac.Takim1Id };

    private static Basvuru YeniBasvuru(int turnuvaId, string takimAdi, params BasvuruOyuncusu[] oyuncular) =>
        new()
        {
            TurnuvaId = turnuvaId,
            TakimAdi = takimAdi,
            Kisaltma = "YNI",
            RozetRengi = "#112233",
            Oyuncular = oyuncular.ToList()
        };

    private void Ekle(object varlik)
    {
        using var db = _veritabani.Context();
        db.Add(varlik);
        db.SaveChanges();
    }

    /// <summary>Valorant'ın 4 örnek takımıyla, kura çekmeden lig turnuvası oluşturur.</summary>
    private Turnuva TurnuvaOlustur() =>
        new TurnuvaServisi().Olustur(new TurnuvaIstegi(
            "Sosyal Kupa",
            _ornek.ValorantId,
            TurnuvaFormati.Lig,
            new DateTime(2026, 1, 10),
            OdulHavuzu: 0,
            CiftDevreli: false,
            _ornek.ValorantTakimIdleri,
            KuraCek: false));
}
