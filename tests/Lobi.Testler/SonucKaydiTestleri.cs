using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.Testler;

/// <summary>
/// Sonuç ekranının tek seferlik kaydı (skor, harita satırları, istatistikler, MVP) ve canlı panelin
/// kullandığı küçük servisler. Valorant saha sporuna çevrilir, LoL e-spor olarak kalır.
/// </summary>
public sealed class SonucKaydiTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;
    private readonly MacServisi _maclar = new();
    private readonly CanliMacServisi _canli = new();
    private readonly IstatistikServisi _istatistik = new();
    private int _turnuvaSayaci;

    public SonucKaydiTestleri()
    {
        _ornek = _veritabani.OrnekKur();
        using var db = _veritabani.Context();
        db.Oyunlar.Find(_ornek.ValorantId)!.BransTuru = BransTuru.SahaSporu;
        db.SaveChanges();
    }

    public void Dispose() => _veritabani.Dispose();

    [Theory]
    [InlineData(null, 0, 0, false, false)]
    [InlineData(1, 0, 0, false, true)]
    [InlineData(1, 1, 0, true, false)]
    [InlineData(3, 1, 1, false, true)]
    [InlineData(3, 2, 1, true, false)]
    [InlineData(5, 2, 2, false, true)]
    [InlineData(5, 0, 3, true, false)]
    public void SeriDurumu_SeriUzunlugunaGore(int? seri, int skor1, int skor2, bool bitti, bool suruyor)
    {
        var turnuva = new LigTurnuvasi { SeriUzunlugu = seri };

        Assert.Equal(bitti, turnuva.SeriBittiMi(skor1, skor2));
        Assert.Equal(suruyor, turnuva.SeriSuruyorMu(skor1, skor2));
    }

    [Fact]
    public void SonucKaydet_HaritaIstatistikVeMvpBirlikteYazilir()
    {
        var mac = Espor(seri: 5).Maclar.First();
        var oyuncu = Oyuncular(mac.Takim1Id)[0];
        var haritalar = new HaritaGirisi[]
        {
            new("Bir", 13, 5), new("İki", 7, 13), new("Üç", 13, 11), new("Dört", 4, 13), new("Beş", 16, 14)
        };
        long surum = DegisiklikYayini.Surum;

        _maclar.SonucKaydet(mac.Id, new SonucGirisi(3, 2, oyuncu)
        {
            Haritalar = haritalar,
            Istatistikler = [new(oyuncu, 20, 10, 4)]
        });

        Assert.Equal(surum + 1, DegisiklikYayini.Surum);
        var kayit = _maclar.Getir(mac.Id)!;
        Assert.Equal((MacDurumu.Oynandi, 3, 2, oyuncu), (kayit.Durum, kayit.Skor1, kayit.Skor2, kayit.MvpOyuncuId));
        Assert.Equal(haritalar, kayit.Olaylar.OrderBy(o => o.Id)
            .Select(o => new HaritaGirisi(o.HaritaAdi!, o.HaritaSkor1!.Value, o.HaritaSkor2!.Value)));
        Assert.Equal(20m, _istatistik.MacDegerleri(mac.Id, oyuncu)!["K"]);
    }

    [Fact]
    public void SonucKaydet_BirParcaHataliysa_HicbiriYazilmaz()
    {
        var mac = Espor(seri: 3).Maclar.First();
        int yabanci = Oyuncular(_ornek.LolTakimIdleri.First(id => id != mac.Takim1Id && id != mac.Takim2Id))[0];

        Assert.Throws<DogrulamaHatasi>(() => _maclar.SonucKaydet(mac.Id, new SonucGirisi(2, 0, null)
        {
            Haritalar = [new("Bir", 13, 5), new("İki", 13, 5)],
            Istatistikler = [new(yabanci, 1, 1, 1)]
        }));

        var kayit = _maclar.Getir(mac.Id)!;
        Assert.Equal(MacDurumu.Planlandi, kayit.Durum);
        Assert.Empty(kayit.Olaylar);
    }

    [Fact]
    public void SonucKaydet_HaritaKurallari()
    {
        var mac = Espor(seri: 3).Maclar.First();
        SonucGirisi Giris(params HaritaGirisi[] haritalar) => new(2, 0, null) { Haritalar = haritalar };

        Assert.Throws<DogrulamaHatasi>(() => _maclar.SonucKaydet(mac.Id, Giris(new HaritaGirisi("Bir", 13, 13))));
        Assert.Throws<DogrulamaHatasi>(() => _maclar.SonucKaydet(mac.Id, Giris(new HaritaGirisi(" ", 13, 5))));
        var seri = Assert.Throws<DogrulamaHatasi>(() => _maclar.SonucKaydet(mac.Id,
            Giris(new("Bir", 13, 5), new("İki", 13, 5), new("Üç", 13, 5))));
        Assert.StartsWith("Seri bitti", seri.Message);

        var saha = Saha().Maclar.First();
        Assert.Throws<DogrulamaHatasi>(() => _maclar.SonucKaydet(saha.Id, Giris(new HaritaGirisi("Bir", 13, 5))));
        Assert.Equal(MacDurumu.Planlandi, _maclar.Getir(saha.Id)!.Durum);
    }

    [Fact]
    public void SonucKaydet_VerilmeyenHaritaVeIstatistikKorunur_BosListeSiler()
    {
        var mac = Espor(seri: 1).Maclar.First();
        int oyuncu = Oyuncular(mac.Takim1Id)[0];
        _maclar.SonucKaydet(mac.Id, new SonucGirisi(1, 0, null)
        {
            Haritalar = [new("Bir", 13, 5)],
            Istatistikler = [new(oyuncu, 3, 2, 1)]
        });

        _maclar.SonucKaydet(mac.Id, new SonucGirisi(1, 0, oyuncu));
        Assert.Single(_maclar.Getir(mac.Id)!.Olaylar);
        Assert.NotNull(_istatistik.MacDegerleri(mac.Id, oyuncu));

        _maclar.SonucKaydet(mac.Id, new SonucGirisi(1, 0, oyuncu) { Haritalar = [], Istatistikler = [] });
        Assert.Empty(_maclar.Getir(mac.Id)!.Olaylar);
        Assert.Null(_istatistik.MacDegerleri(mac.Id, oyuncu));
    }

    [Fact]
    public void SonucKaydet_AyniHaritalarOlaylariYenilemez()
    {
        var mac = Espor(seri: 3).Maclar.First();
        _canli.CanliBaslat(mac.Id);
        var olay = _canli.HaritaEkle(mac.Id, "Bir", 13, 5);

        _maclar.SonucKaydet(mac.Id, new SonucGirisi(1, 0, null) { Haritalar = [new("Bir", 13, 5)] });

        Assert.Equal(olay.Id, Assert.Single(_maclar.Getir(mac.Id)!.Olaylar).Id);
    }

    [Fact]
    public void SonucKaydet_EkranAcikkenGelenOlay_Reddedilir()
    {
        var mac = Saha().Maclar.First();
        _canli.CanliBaslat(mac.Id);
        var ilk = _canli.GolEkle(mac.Id, mac.Takim1Id, null, null, 3);
        _canli.GolEkle(mac.Id, mac.Takim2Id, null, null, 5); // telefondan geldi, ekran görmedi

        var hata = Assert.Throws<DogrulamaHatasi>(() => _maclar.SonucKaydet(mac.Id,
            new SonucGirisi(1, 0, null) { GorulenOlaylar = [ilk.Id] }));

        Assert.Equal(HataTuru.Cakisma, hata.Tur);
        Assert.Equal(MacDurumu.Canli, _canli.Durum(mac.Id).Durum);
        var idler = _canli.Durum(mac.Id).Olaylar.Select(o => o.Id).ToList();
        _maclar.SonucKaydet(mac.Id, new SonucGirisi(1, 1, null) { GorulenOlaylar = idler });
        Assert.Equal(MacDurumu.Oynandi, _canli.Durum(mac.Id).Durum);
    }

    [Fact]
    public void SonucKaydet_PenaltiylaBitenElemeMaci_ElleSkorKabulEdilir()
    {
        var mac = Saha(TurnuvaFormati.Eleme).Maclar.First();
        _canli.CanliBaslat(mac.Id);
        _canli.GolEkle(mac.Id, mac.Takim1Id, null, null, 3);
        _canli.GolEkle(mac.Id, mac.Takim2Id, null, null, 5);

        Assert.Throws<DogrulamaHatasi>(() => _maclar.SonucKaydet(mac.Id, new SonucGirisi(1, 1, null)));
        _maclar.SonucKaydet(mac.Id, new SonucGirisi(2, 1, null));

        var kayit = _maclar.Getir(mac.Id)!;
        Assert.Equal((2, 1), (kayit.Skor1, kayit.Skor2));
        Assert.Equal(2, kayit.Olaylar.Count);
    }

    [Fact]
    public void MvpOnerisi_HenuzKaydedilmemisDegerlerleHesaplanir()
    {
        var mac = Espor(seri: 3).Maclar.First();
        var birinci = Oyuncular(mac.Takim1Id);
        var ikinci = Oyuncular(mac.Takim2Id);
        IstatistikSatiri[] satirlar = [new(birinci[0], 10, 10, 0), new(birinci[1], 20, 5, 5), new(ikinci[0], 30, 1, 9)];

        Assert.Equal(birinci[1], _istatistik.MvpOnerisi(mac.Id, 2, 0, satirlar));
        Assert.Equal(ikinci[0], _istatistik.MvpOnerisi(mac.Id, 0, 2, satirlar));
        Assert.Null(_istatistik.MvpOnerisi(mac.Id, 1, 1, satirlar));
        Assert.Null(_istatistik.MvpOnerisi(mac.Id, 2, 0, []));
    }

    [Fact]
    public void MvpOnerisi_SahaSporundaGollerdenGelir()
    {
        var mac = Saha().Maclar.First();
        int golcu = Oyuncular(mac.Takim2Id)[2];
        _canli.CanliBaslat(mac.Id);
        _canli.GolEkle(mac.Id, mac.Takim2Id, golcu, null, 12);

        Assert.Equal(golcu, _istatistik.MvpOnerisi(mac.Id, 0, 1, []));
    }

    [Fact]
    public void GirisListesi_KadrolarVeKadrodanAyrilmisKayitliOyuncu()
    {
        var mac = Espor(seri: 1).Maclar.First();
        var birinci = Oyuncular(mac.Takim1Id);
        _maclar.SonucKaydet(mac.Id, new SonucGirisi(1, 0, null) { Istatistikler = [new(birinci[0], 7, 6, 5)] });
        int baskaTakim = _ornek.LolTakimIdleri.First(id => id != mac.Takim1Id && id != mac.Takim2Id);
        using (var db = _veritabani.Context())
        {
            db.Oyuncular.Find(birinci[0])!.TakimId = baskaTakim;
            db.SaveChanges();
        }

        var liste = _istatistik.GirisListesi(mac.Id);

        Assert.Equal(10, liste.Count);
        Assert.Equal(birinci.Skip(1).Concat(Oyuncular(mac.Takim2Id)).Append(birinci[0]), liste.Select(s => s.OyuncuId));
        var ayrilan = liste[^1];
        Assert.Null(ayrilan.TakimId);
        Assert.Equal(new IstatistikSatiri(birinci[0], 7, 6, 5), ayrilan.Degerler);
        Assert.Null(liste[0].Degerler);
        Assert.Equal(mac.Takim1Id, liste[0].TakimId);
        // Liste olduğu gibi geri kaydedilebilir.
        _istatistik.IstatistikGir(mac.Id, liste.Where(s => s.Degerler is not null).Select(s => s.Degerler!).ToList());
    }

    [Fact]
    public void YayinBaglantisi_KaydedilirVeSilinir()
    {
        var mac = Espor(seri: 1).Maclar.First();
        long surum = DegisiklikYayini.Surum;

        _maclar.YayinBaglantisiKaydet(mac.Id, " https://ornek.com/yayin ");
        Assert.Equal("https://ornek.com/yayin", _maclar.Getir(mac.Id)!.YayinBaglantisi);
        Assert.Equal(surum + 1, DegisiklikYayini.Surum);

        Assert.Throws<DogrulamaHatasi>(() => _maclar.YayinBaglantisiKaydet(mac.Id, "ornek.com"));
        Assert.Throws<DogrulamaHatasi>(() => _maclar.YayinBaglantisiKaydet(9999, null));
        _maclar.YayinBaglantisiKaydet(mac.Id, "");
        Assert.Null(_maclar.Getir(mac.Id)!.YayinBaglantisi);
    }

    [Fact]
    public void HaritaAdlari_OyundaGirilmisAdlarBirerKez()
    {
        var turnuva = Espor(seri: 3);
        var maclar = turnuva.Maclar.Take(2).ToList();
        foreach (var mac in maclar)
        {
            _canli.CanliBaslat(mac.Id);
            _canli.HaritaEkle(mac.Id, "Nuke", 13, 5);
        }
        _canli.HaritaEkle(maclar[0].Id, "Inferno", 13, 5);

        Assert.Equal(new[] { "Inferno", "Nuke" }, _canli.HaritaAdlari(_ornek.LolId));
        Assert.Empty(_canli.HaritaAdlari(_ornek.ValorantId));
    }

    [Fact]
    public void Listeler_CanliMacinSkorunuTasir()
    {
        var turnuva = Saha();
        var mac = turnuva.Maclar.First();
        _canli.CanliBaslat(mac.Id);
        _canli.GolEkle(mac.Id, mac.Takim2Id, null, null, 5);

        Assert.Equal((0, 1), _maclar.Listele().Single(m => m.Id == mac.Id).CanliSkor);
        Assert.Equal((0, 1), new TurnuvaServisi().DetayGetir(turnuva.Id)!.Maclar.Single(m => m.Id == mac.Id).CanliSkor);
        var pano = new PanoServisi().Getir().YaklasanMaclar[0];
        Assert.Equal((mac.Id, true, 0, 1), (pano.MacId, pano.Canli, pano.Skor1, pano.Skor2));
        Assert.True(new ProfilServisi().TakimProfili(mac.Takim1Id).Maclar.Single(m => m.MacId == mac.Id).Canli);
    }

    private Turnuva Saha(TurnuvaFormati format = TurnuvaFormati.Lig) =>
        TurnuvaOlustur(format, _ornek.ValorantId, _ornek.ValorantTakimIdleri, null);

    private Turnuva Espor(int? seri) => TurnuvaOlustur(TurnuvaFormati.Lig, _ornek.LolId, _ornek.LolTakimIdleri, seri);

    private Turnuva TurnuvaOlustur(TurnuvaFormati format, int oyunId, IReadOnlyList<int> takimIdleri, int? seri) =>
        new TurnuvaServisi().Olustur(new TurnuvaIstegi(
            $"Sonuç Kupası {++_turnuvaSayaci}",
            oyunId,
            format,
            new DateTime(2026, 1, 10),
            OdulHavuzu: 0,
            CiftDevreli: false,
            takimIdleri,
            KuraCek: false,
            SeriUzunlugu: seri));

    private List<int> Oyuncular(int takimId)
    {
        using var db = _veritabani.Context();
        return db.Oyuncular.Where(o => o.TakimId == takimId).OrderBy(o => o.Id).Select(o => o.Id).ToList();
    }
}
