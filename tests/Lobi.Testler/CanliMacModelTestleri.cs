using Lobi.Business.Servisler;
using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Testler;

/// <summary>Canlı maç modeli: canlı durum, harita ve gol olayları, seri uzunluğu ve yayın bağlantısı.</summary>
public sealed class CanliMacModelTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;
    private readonly List<LobiContext> _baglamlar = new();

    public CanliMacModelTestleri() => _ornek = _veritabani.OrnekKur();

    public void Dispose()
    {
        foreach (var db in _baglamlar)
            db.Dispose();
        _veritabani.Dispose();
    }

    [Fact]
    public void CanliBaslat_YalnizcaPlanlanmisMacta()
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Lig);
        var maclar = turnuva.Maclar.ToList();
        new MacServisi().SonucGir(maclar[0].Id, 2, 0);

        Assert.Throws<DogrulamaHatasi>(() => MacYukle(maclar[0].Id).Mac.CanliBaslat());

        var (_, mac) = MacYukle(maclar[1].Id);
        mac.CanliBaslat();

        Assert.Equal(MacDurumu.Canli, mac.Durum);
        Assert.Throws<DogrulamaHatasi>(mac.CanliBaslat);
    }

    [Fact]
    public void Harita_BO3_IkiKazananSeriyiBitirir()
    {
        var (db, mac) = CanliMac(seriUzunlugu: 3);

        var ilk = mac.HaritaEkle("Ascent", 13, 9);
        mac.HaritaEkle("Bind", 9, 13);
        mac.HaritaEkle("Haven", 13, 7);
        db.SaveChanges();

        Assert.Equal((2, 1), mac.CanliSkor);
        Assert.Equal(OlayTuru.Harita, ilk.Tur);
        Assert.Equal(mac.Takim1Id, ilk.TakimId);

        var hata = Assert.Throws<DogrulamaHatasi>(() => mac.HaritaEkle("Lotus", 13, 5));
        Assert.StartsWith("Seri bitti", hata.Message);

        var kayitli = MacYukle(mac.Id).Mac;
        Assert.Equal((2, 1), kayitli.CanliSkor);
        var ikinci = kayitli.Olaylar.OrderBy(o => o.Id).ElementAt(1);
        Assert.Equal("Bind", ikinci.HaritaAdi);
        Assert.Equal(9, ikinci.HaritaSkor1);
        Assert.Equal(13, ikinci.HaritaSkor2);
        Assert.Equal(kayitli.Takim2Id, ikinci.TakimId);
    }

    [Fact]
    public void Harita_SeriUzunluguYoksaSayiSinirsiz()
    {
        var (_, mac) = CanliMac();

        for (int i = 1; i <= 7; i++)
            mac.HaritaEkle($"Harita {i}", 13, 0);

        Assert.Equal((7, 0), mac.CanliSkor);
    }

    [Theory]
    [InlineData("Ascent", -1, 13)]
    [InlineData("Ascent", 13, -1)]
    [InlineData("Ascent", 12, 12)]
    [InlineData("  ", 13, 9)]
    public void Harita_GecersizGirdiReddedilir(string haritaAdi, int skor1, int skor2)
    {
        var (_, mac) = CanliMac();

        Assert.Throws<DogrulamaHatasi>(() => mac.HaritaEkle(haritaAdi, skor1, skor2));
        Assert.Empty(mac.Olaylar);
    }

    [Fact]
    public void Harita_SahaSporundaReddedilir()
    {
        SahaSporunaCevir();
        var (_, mac) = CanliMac();

        Assert.Throws<DogrulamaHatasi>(() => mac.HaritaEkle("Saha 1", 3, 1));
        Assert.Empty(mac.Olaylar);
    }

    [Fact]
    public void Gol_EsporundaReddedilir()
    {
        var (_, mac) = CanliMac();

        Assert.Throws<DogrulamaHatasi>(() => mac.GolEkle(mac.Takim1Id, null, null, null));
        Assert.Empty(mac.Olaylar);
    }

    [Fact]
    public void Gol_SkoruArtirirVeKaydedilir()
    {
        SahaSporunaCevir();
        var (db, mac) = CanliMac();
        var (atan, asist) = IkiOyuncu(mac.Takim1);

        mac.GolEkle(mac.Takim1Id, atan, asist, 12);
        mac.GolEkle(mac.Takim2Id, null, null, null);
        mac.GolEkle(mac.Takim1Id, atan, null, 30);
        db.SaveChanges();

        var kayitli = MacYukle(mac.Id).Mac;
        Assert.Equal((2, 1), kayitli.CanliSkor);
        var ilk = kayitli.Olaylar.OrderBy(o => o.Id).First();
        Assert.Equal(OlayTuru.Gol, ilk.Tur);
        Assert.Equal(atan.Id, ilk.OyuncuId);
        Assert.Equal(asist.Id, ilk.AsistOyuncuId);
        Assert.Equal(12, ilk.Dakika);
    }

    [Fact]
    public void Gol_MacDisiOyuncuReddedilir()
    {
        SahaSporunaCevir();
        var (_, mac) = CanliMac();
        var yabanci = OyuncuYukle(TakimDisindaOlan(mac));
        var takim2Oyuncusu = mac.Takim2.Oyuncular.First();
        var takim1Oyuncusu = mac.Takim1.Oyuncular.First();

        Assert.Throws<DogrulamaHatasi>(() => mac.GolEkle(mac.Takim1Id, yabanci, null, null));
        Assert.Throws<DogrulamaHatasi>(() => mac.GolEkle(mac.Takim1Id, null, yabanci, null));
        // Golü yazılan takımda oynamayan oyuncu (rakip) da kabul edilmez.
        Assert.Throws<DogrulamaHatasi>(() => mac.GolEkle(mac.Takim1Id, takim2Oyuncusu, null, null));
        Assert.Throws<DogrulamaHatasi>(() => mac.GolEkle(mac.Takim1Id, takim1Oyuncusu, takim2Oyuncusu, null));
        // Maçta oynamayan takıma gol yazılamaz.
        Assert.Throws<DogrulamaHatasi>(() => mac.GolEkle(TakimDisindaOlan(mac), null, null, null));
        Assert.Empty(mac.Olaylar);
    }

    [Fact]
    public void Gol_AsistAtanlaAyniOlamaz()
    {
        SahaSporunaCevir();
        var (_, mac) = CanliMac();
        var oyuncu = mac.Takim1.Oyuncular.First();

        Assert.Throws<DogrulamaHatasi>(() => mac.GolEkle(mac.Takim1Id, oyuncu, oyuncu, null));
        Assert.Empty(mac.Olaylar);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(201)]
    public void Gol_GecersizDakikaReddedilir(int dakika)
    {
        SahaSporunaCevir();
        var (_, mac) = CanliMac();

        Assert.Throws<DogrulamaHatasi>(() => mac.GolEkle(mac.Takim1Id, null, null, dakika));
    }

    [Fact]
    public void GeriAl_OlayYokkenHata()
    {
        var (_, mac) = CanliMac();

        Assert.Throws<DogrulamaHatasi>(() => mac.SonOlayiGeriAl());
    }

    [Fact]
    public void GeriAl_SonOlayiSiler()
    {
        var (db, mac) = CanliMac();
        mac.HaritaEkle("Ascent", 13, 9);
        mac.HaritaEkle("Bind", 9, 13);
        db.SaveChanges();

        // Kaydedilmiş olaylar yeniden yüklendiğinde de en son eklenen silinir.
        var (yeniDb, yeni) = MacYukle(mac.Id);
        var silinen = yeni.SonOlayiGeriAl();
        yeniDb.SaveChanges();

        Assert.Equal("Bind", silinen.HaritaAdi);
        Assert.Equal((1, 0), yeni.CanliSkor);
        var kalan = Assert.Single(MacYukle(mac.Id).Mac.Olaylar);
        Assert.Equal("Ascent", kalan.HaritaAdi);
    }

    [Fact]
    public void Olay_CanliOlmayanMactaReddedilir()
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Lig);
        var macId = turnuva.Maclar.First().Id;

        var (_, planli) = MacYukle(macId);
        Assert.Throws<DogrulamaHatasi>(() => planli.HaritaEkle("Ascent", 13, 9));
        Assert.Throws<DogrulamaHatasi>(() => planli.SonOlayiGeriAl());

        new MacServisi().SonucGir(macId, 2, 0);
        var (_, oynanmis) = MacYukle(macId);
        Assert.Throws<DogrulamaHatasi>(() => oynanmis.HaritaEkle("Ascent", 13, 9));
        Assert.Throws<DogrulamaHatasi>(() => oynanmis.GolEkle(oynanmis.Takim1Id, null, null, null));
        Assert.Throws<DogrulamaHatasi>(() => oynanmis.SonOlayiGeriAl());
    }

    [Fact]
    public void SonucuSil_OlaylariDaTemizler()
    {
        var (db, mac) = CanliMac();
        mac.HaritaEkle("Ascent", 13, 9);
        db.SaveChanges();
        new MacServisi().SonucGir(mac.Id, 1, 0);

        new MacServisi().SonucuSil(mac.Id);

        using var kontrol = _veritabani.Context();
        Assert.Empty(kontrol.MacOlaylari);
        Assert.Equal(MacDurumu.Planlandi, kontrol.Maclar.Single(m => m.Id == mac.Id).Durum);
    }

    [Fact]
    public void CanliMac_SonucGirilebilirVeOlaylarKalir()
    {
        var (db, mac) = CanliMac();
        mac.HaritaEkle("Ascent", 13, 9);
        db.SaveChanges();

        new MacServisi().SonucGir(mac.Id, 1, 0);

        var sonra = MacYukle(mac.Id).Mac;
        Assert.Equal(MacDurumu.Oynandi, sonra.Durum);
        Assert.Single(sonra.Olaylar);
    }

    [Fact]
    public void CanliMac_TurnuvayiBitirmezVeYaklasanlardaKalir()
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Lig);
        var maclar = turnuva.Maclar.OrderBy(m => m.Tur).ThenBy(m => m.EslesmeNo).ToList();
        // Son turun son maçı canlıya alınır, ondan önceki bir maç planlı kalır, diğerleri oynanır.
        var canli = maclar[^1];
        CanliBaslat(canli.Id);
        foreach (var mac in maclar.Take(maclar.Count - 2))
            new MacServisi().SonucGir(mac.Id, 2, 0);

        var kayitli = new TurnuvaServisi().DetayGetir(turnuva.Id)!;
        var pano = new PanoServisi().Getir(listeUzunlugu: 1);

        Assert.Null(MacServisi.Sampiyon(kayitli));
        Assert.Equal(TurnuvaDurumu.DevamEdiyor, kayitli.Durum);
        Assert.Equal(2, pano.BekleyenMac);
        // Listede tek satırlık yer olsa da canlı maç, tarihi daha geç olmasına rağmen görünür.
        Assert.Equal(canli.Id, Assert.Single(pano.YaklasanMaclar).MacId);
    }

    [Fact]
    public void CanliMac_BaslangicTarihiKayincaOynanmamisSayilir()
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Lig);
        var mac = turnuva.Maclar.OrderBy(m => m.Tur).First();
        CanliBaslat(mac.Id);

        new TurnuvaServisi().BilgileriGuncelle(turnuva.Id, turnuva.Ad, turnuva.BaslangicTarihi.AddDays(3), 0);

        Assert.Equal(mac.Tarih!.Value.AddDays(3), MacYukle(mac.Id).Mac.Tarih);
    }

    [Fact]
    public void Eleme_SonrakiTurCanliykenOncekiSonucSilinemez()
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Eleme);
        var yariFinaller = turnuva.Maclar.OrderBy(m => m.EslesmeNo).ToList();
        var servis = new MacServisi();
        servis.SonucGir(yariFinaller[0].Id, 2, 0);
        servis.SonucGir(yariFinaller[1].Id, 2, 0);
        var final = new TurnuvaServisi().DetayGetir(turnuva.Id)!.Maclar.Single(m => m.Tur == 2);
        CanliBaslat(final.Id);

        Assert.Throws<DogrulamaHatasi>(() => servis.SonucuSil(yariFinaller[0].Id));
        Assert.Throws<DogrulamaHatasi>(() => servis.SonucGir(yariFinaller[0].Id, 0, 2));
        Assert.Equal(MacDurumu.Canli, MacYukle(final.Id).Mac.Durum);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void SeriUzunlugu_GecerliDegerKaydedilir(int? deger)
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Lig);
        using (var db = _veritabani.Context())
        {
            db.Turnuvalar.Single(t => t.Id == turnuva.Id).SeriUzunlugu = deger;
            db.SaveChanges();
        }

        Assert.Equal(deger, new TurnuvaServisi().DetayGetir(turnuva.Id)!.SeriUzunlugu);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(7)]
    public void SeriUzunlugu_GecersizDegerReddedilir(int deger)
    {
        var turnuva = new LigTurnuvasi();

        Assert.Throws<DogrulamaHatasi>(() => turnuva.SeriUzunlugu = deger);
    }

    [Fact]
    public void YayinBaglantisi_HttpAdresiOlmali()
    {
        var mac = new Mac();

        mac.YayinBaglantisi = "  https://twitch.tv/lobi  ";
        Assert.Equal("https://twitch.tv/lobi", mac.YayinBaglantisi);
        mac.YayinBaglantisi = "HTTP://ornek.com";
        Assert.Equal("HTTP://ornek.com", mac.YayinBaglantisi);
        mac.YayinBaglantisi = "   ";
        Assert.Null(mac.YayinBaglantisi);

        Assert.Throws<DogrulamaHatasi>(() => mac.YayinBaglantisi = "twitch.tv/lobi");
        Assert.Throws<DogrulamaHatasi>(() => mac.YayinBaglantisi = "javascript:alert(1)");
        Assert.Throws<DogrulamaHatasi>(() => mac.YayinBaglantisi = "https://" + new string('a', 293));
        mac.YayinBaglantisi = "https://" + new string('a', 292);
        Assert.Equal(300, mac.YayinBaglantisi!.Length);
    }

    [Fact]
    public void Istatistik_DegerleriSinirliVeKaydedilir()
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Lig);
        var (_, mac) = MacYukle(turnuva.Maclar.First().Id);
        int oyuncuId = mac.Takim1.Oyuncular.First().Id;

        Assert.Throws<DogrulamaHatasi>(() => new OyuncuMacIstatistigi { Deger1 = -1 });
        Assert.Throws<DogrulamaHatasi>(() => new OyuncuMacIstatistigi { Deger2 = 1000 });
        Assert.Throws<DogrulamaHatasi>(() => new OyuncuMacIstatistigi { Deger3 = 1000 });

        using (var db = _veritabani.Context())
        {
            db.OyuncuMacIstatistikleri.Add(new OyuncuMacIstatistigi { MacId = mac.Id, OyuncuId = oyuncuId, Deger1 = 999, Deger2 = 0, Deger3 = 5 });
            db.SaveChanges();
        }

        using var kontrol = _veritabani.Context();
        var satir = kontrol.OyuncuMacIstatistikleri.Single();
        Assert.Equal((mac.Id, oyuncuId, 999, 0, 5), (satir.MacId, satir.OyuncuId, satir.Deger1, satir.Deger2, satir.Deger3));
    }

    [Fact]
    public void OyuncuSilinince_GolOlayiKalir()
    {
        SahaSporunaCevir();
        var (db, mac) = CanliMac();
        var (atan, asist) = IkiOyuncu(mac.Takim1);
        mac.GolEkle(mac.Takim1Id, atan, asist, 5);
        db.SaveChanges();

        new OyuncuServisi().Sil(atan.Id);

        var olay = Assert.Single(MacYukle(mac.Id).Mac.Olaylar);
        Assert.Null(olay.OyuncuId);
        Assert.Equal(asist.Id, olay.AsistOyuncuId);
    }

    /// <summary>Valorant'ın 4 örnek takımıyla, kura çekmeden turnuva oluşturur.</summary>
    private Turnuva TurnuvaOlustur(TurnuvaFormati format) =>
        new TurnuvaServisi().Olustur(new TurnuvaIstegi(
            "Canlı Kupa",
            _ornek.ValorantId,
            format,
            new DateTime(2026, 1, 10),
            OdulHavuzu: 0,
            CiftDevreli: false,
            _ornek.ValorantTakimIdleri,
            KuraCek: false));

    private void SahaSporunaCevir()
    {
        using var db = _veritabani.Context();
        db.Oyunlar.Single(o => o.Id == _ornek.ValorantId).BransTuru = BransTuru.SahaSporu;
        db.SaveChanges();
    }

    /// <summary>Maçı oyunu, kadroları ve olaylarıyla değiştirilebilir halde yükler.</summary>
    private (LobiContext Db, Mac Mac) MacYukle(int macId)
    {
        var db = _veritabani.Context();
        _baglamlar.Add(db);
        var mac = db.Maclar
            .Include(m => m.Turnuva).ThenInclude(t => t.Oyun)
            .Include(m => m.Takim1).ThenInclude(t => t.Oyuncular)
            .Include(m => m.Takim2).ThenInclude(t => t.Oyuncular)
            .Include(m => m.Olaylar)
            .Single(m => m.Id == macId);
        return (db, mac);
    }

    private void CanliBaslat(int macId)
    {
        var (db, mac) = MacYukle(macId);
        mac.CanliBaslat();
        db.SaveChanges();
    }

    /// <summary>Lig turnuvasının ilk maçını canlı başlatıp yükler.</summary>
    private (LobiContext Db, Mac Mac) CanliMac(int? seriUzunlugu = null)
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Lig);
        var (db, mac) = MacYukle(turnuva.Maclar.First().Id);
        mac.Turnuva.SeriUzunlugu = seriUzunlugu;
        mac.CanliBaslat();
        db.SaveChanges();
        return (db, mac);
    }

    private static (Oyuncu Atan, Oyuncu Asist) IkiOyuncu(Takim takim)
    {
        var oyuncular = takim.Oyuncular.OrderBy(o => o.Id).ToList();
        return (oyuncular[0], oyuncular[1]);
    }

    private int TakimDisindaOlan(Mac mac) =>
        _ornek.ValorantTakimIdleri.First(id => id != mac.Takim1Id && id != mac.Takim2Id);

    private Oyuncu OyuncuYukle(int takimId)
    {
        using var db = _veritabani.Context();
        return db.Oyuncular.AsNoTracking().First(o => o.TakimId == takimId);
    }
}
