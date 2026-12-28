using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Business.YapayZeka;
using Lobi.Entities;

namespace Lobi.Testler;

/// <summary>Ana sayfanın ve yenilenen listelerin kullandığı servisler: pano, takım endeksleri, arama ve tema ayarı.</summary>
public sealed class AnaSayfaTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly TurnuvaServisi _turnuvalar = new();
    private readonly CanliMacServisi _canli = new();
    private readonly PanoServisi _pano = new();

    public void Dispose() => _veritabani.Dispose();

    // Pano: sıradaki adım

    [Fact]
    public void BosVeritabani_IlkAdimOyunEklemektir()
    {
        var pano = _pano.Getir();

        Assert.Equal(PanoAdimi.OyunEkle, pano.Adim);
        Assert.Null(pano.OneCikan);
        Assert.Empty(pano.DigerMaclar(6));
        Assert.Empty(pano.Turnuvalar);
        Assert.Empty(pano.SonSampiyonlar);
    }

    [Fact]
    public void OyunVarsa_AdimTurnuvaKurmaktir_KayitSuruyorsaKayitlardir()
    {
        var ornek = _veritabani.OrnekKur();
        Assert.Equal(PanoAdimi.TurnuvaKur, _pano.Getir().Adim);

        var turnuva = _turnuvalar.KayitliOlustur(Istek(ornek, "Bahar Kupası") with { Kontenjan = 8 });
        var kapali = Assert.Single(_pano.Getir().Turnuvalar);
        Assert.True(kapali.Kayitta);
        Assert.False(kapali.KayitAcik);

        var kayit = new KayitServisi();
        var basvuru = kayit.BasvuruOlustur(kayit.KayitlariAc(turnuva.Id), new BasvuruIstegi("Yıldız", "YLD", "#112233"));
        kayit.Onayla(basvuru.BasvuruId);

        var pano = _pano.Getir();
        Assert.Equal(PanoAdimi.KayitlariTopla, pano.Adim);
        var satir = Assert.Single(pano.Turnuvalar);
        Assert.True(satir.KayitAcik);
        Assert.Equal((1, 8), (satir.Dolu, satir.Toplam));
        Assert.Equal(0.125, satir.Oran);
    }

    [Fact]
    public void KontenjansizKayitta_ToplamFormatinSiniridir()
    {
        var ornek = _veritabani.OrnekKur();
        _turnuvalar.KayitliOlustur(Istek(ornek, "Kupa"));

        Assert.Equal(new ElemeTurnuvasi().EnFazlaTakim, Assert.Single(_pano.Getir().Turnuvalar).Toplam);
    }

    // Pano: öne çıkan maç ve maç listesi

    [Fact]
    public void OneCikan_CanliVarsaOdur_HaritaSirasiniVerir()
    {
        var ornek = _veritabani.OrnekKur();
        var turnuva = _turnuvalar.Olustur(Istek(ornek, "Kış Kupası", TurnuvaFormati.Lig));
        var maclar = turnuva.Maclar.OrderBy(m => m.Tur).ThenBy(m => m.EslesmeNo).ToList();

        var sirada = _pano.Getir().OneCikan!;
        Assert.False(sirada.Canli || sirada.Oynandi);
        Assert.Null(sirada.CanliHarita);
        Assert.Equal(3, sirada.SeriUzunlugu);

        int son = maclar[^1].Id;
        _canli.CanliBaslat(son);
        Assert.Equal((son, 1), (_pano.Getir().OneCikan!.MacId, _pano.Getir().OneCikan!.CanliHarita));

        _canli.HaritaEkle(son, "Ascent", 13, 5);
        Assert.Equal(2, _pano.Getir().OneCikan!.CanliHarita);

        // Seri belli olunca oynanan harita yoktur; maç bitirilmeyi bekler.
        _canli.HaritaEkle(son, "Bind", 13, 7);
        var bitti = _pano.Getir().OneCikan!;
        Assert.True(bitti.Canli);
        Assert.True(bitti.SeriBitti);
        Assert.Null(bitti.CanliHarita);
    }

    [Fact]
    public void OneCikan_SahaSporundaHaritaYoktur()
    {
        var ornek = _veritabani.OrnekKur();
        using (var db = _veritabani.Context())
        {
            db.Oyunlar.Single(o => o.Id == ornek.ValorantId).BransTuru = BransTuru.SahaSporu;
            db.SaveChanges();
        }

        var turnuva = _turnuvalar.Olustur(Istek(ornek, "Mahalle Ligi", TurnuvaFormati.Lig) with { SeriUzunlugu = null });
        _canli.CanliBaslat(turnuva.Maclar.First().Id);

        var mac = _pano.Getir().OneCikan!;
        Assert.True(mac.Canli);
        Assert.Null(mac.CanliHarita);
        Assert.False(mac.SeriBitti);
    }

    [Fact]
    public void OneCikan_OynanacakMacKalmayincaSonSonuctur()
    {
        var ornek = _veritabani.OrnekKur();
        var turnuva = _turnuvalar.Olustur(Istek(ornek, "Kış Kupası", TurnuvaFormati.Lig));
        foreach (var mac in turnuva.Maclar)
            new MacServisi().SonucGir(mac.Id, 2, 0);

        var pano = _pano.Getir();
        Assert.True(pano.OneCikan!.Oynandi);
        Assert.Empty(pano.Turnuvalar); // tamamlanan turnuva ilerleme listesinde durmaz
        Assert.Equal("Kış Kupası", Assert.Single(pano.SonSampiyonlar).TurnuvaAdi);
        Assert.DoesNotContain(pano.DigerMaclar(6), m => m.MacId == pano.OneCikan.MacId);
    }

    [Fact]
    public void DigerMaclar_OneCikaniYinelemez_SonuclaraYerBirakir()
    {
        var ornek = _veritabani.OrnekKur();
        var turnuva = _turnuvalar.Olustur(Istek(ornek, "Kış Kupası", TurnuvaFormati.Lig)); // 6 maç
        var maclar = turnuva.Maclar.OrderBy(m => m.Tur).ThenBy(m => m.EslesmeNo).ToList();
        new MacServisi().SonucGir(maclar[0].Id, 2, 0);

        var pano = _pano.Getir();
        var uc = pano.DigerMaclar(3);
        Assert.Equal([false, false, true], uc.Select(m => m.Oynandi));
        Assert.DoesNotContain(uc, m => m.MacId == pano.OneCikan!.MacId);
        Assert.Equal(5, pano.DigerMaclar(10).Count); // öne çıkan dışındaki bütün maçlar, tekrarsız
        Assert.Equal(5, pano.DigerMaclar(10).Select(m => m.MacId).Distinct().Count());
        Assert.False(Assert.Single(pano.DigerMaclar(1)).Oynandi);
        Assert.Empty(pano.DigerMaclar(0));
    }

    // Takım kartları

    [Fact]
    public void Endeksler_HerTakimIcinVardir_KazananiYukseltir()
    {
        var ornek = _veritabani.OrnekKur();
        var turnuva = _turnuvalar.Olustur(Istek(ornek, "Kış Kupası"));
        var mac = turnuva.Maclar.First();
        new MacServisi().SonucGir(mac.Id, 2, 0);

        var endeksler = new TakimServisi().Endeksler();

        Assert.Equal(8, endeksler.Count);
        Assert.Equal(1016, endeksler[mac.Takim1Id]);
        Assert.Equal(984, endeksler[mac.Takim2Id]);
        Assert.Equal(1000, endeksler[ornek.LolTakimIdleri[0]]);
        // Karşılaştırma ekranıyla aynı sayı görünür.
        var karsilastirma = new KarsilastirmaServisi().Takimlar(mac.Takim1Id, mac.Takim2Id);
        Assert.Equal(endeksler[mac.Takim1Id], karsilastirma.Takim1.Endeks);
    }

    [Fact]
    public void KadroSiniri_AsilArtiYedektir() =>
        Assert.Equal(9, OyuncuServisi.KadroSiniri(new Oyun { TakimBasinaOyuncu = 7 }));

    // Arama

    [Theory]
    [InlineData("", true)]
    [InlineData("  ", true)]
    [InlineData("köşe", true)]
    [InlineData("KÖŞE", true)]
    [InlineData("kose", true)]
    [InlineData("isik", true)]
    [InlineData("IŞIK", true)]
    [InlineData("kbş halı", true)]
    [InlineData("köşe valorant", false)]
    public void Arama_TurkceHarfVeBuyukKucukAyirmaz(string aranan, bool bulunur) =>
        Assert.Equal(bulunur, Arama.Uyar(aranan, "Köşebaşı Işık FK", "KBŞ", "Halı saha", null));

    // Tema ayarı: anahtarla aynı dosyada, birbirini ezmeden

    [Fact]
    public void TemaKaydi_AnahtariVeBilinmeyenAlanlariKorur()
    {
        string yol = AyarYolu("""{ "ApiAnahtari": "gizli", "Model": "m1", "Baska": 5 }""");

        Assert.Null(GorunumAyari.Yukle());
        Assert.True(new GorunumAyari("WXI", "Lobi Açık").Kaydet());

        Assert.Equal(new GorunumAyari("WXI", "Lobi Açık"), GorunumAyari.Yukle());
        var ayarlar = YapayZekaAyarlari.Yukle();
        Assert.Equal(("gizli", "m1"), (ayarlar.ApiAnahtari, ayarlar.Model));
        Assert.Contains("\"Baska\": 5", File.ReadAllText(yol));
    }

    [Fact]
    public void AnahtarKaydi_TemayiKorur()
    {
        var once = YapayZekaAyarlari.Yukle(); // ayar penceresi açık
        Assert.True(new GorunumAyari("Office 2019 Black", null).Kaydet());

        once.ApiAnahtari = "yeni";
        once.Kaydet();

        Assert.Equal(new GorunumAyari("Office 2019 Black", null), GorunumAyari.Yukle());
        Assert.Equal("yeni", YapayZekaAyarlari.Yukle().ApiAnahtari);
    }

    [Theory]
    [InlineData("{ \"ApiAnahtari\": \"gizli\", bozuk")]
    [InlineData("[1, 2]")]
    public void TemaKaydi_OkunamayanDosyayaDokunmaz(string icerik)
    {
        string yol = AyarYolu(icerik);

        Assert.Null(GorunumAyari.Yukle());
        Assert.False(new GorunumAyari("WXI", null).Kaydet());

        Assert.Equal(icerik, File.ReadAllText(yol));
    }

    [Theory]
    [InlineData("""{ "Tema": "koyu" }""")]
    [InlineData("""{ "Tema": { "Gorunum": 3 } }""")]
    [InlineData("""{ "Tema": { "Palet": "Lobi Koyu" } }""")]
    public void TemaKaydi_BeklenmeyenBicimdeYokSayilir(string icerik)
    {
        AyarYolu(icerik);

        Assert.Null(GorunumAyari.Yukle());
        Assert.True(new GorunumAyari("WXI", "Lobi Koyu").Kaydet());
        Assert.Equal("Lobi Koyu", GorunumAyari.Yukle()!.Palet);
    }

    private static string AyarYolu(string icerik)
    {
        string yol = YapayZekaAyarlari.VarsayilanDosyaYolu;
        Assert.StartsWith(Path.GetTempPath(), yol);
        File.WriteAllText(yol, icerik);
        return yol;
    }

    private static TurnuvaIstegi Istek(OrnekKayitlar ornek, string ad, TurnuvaFormati format = TurnuvaFormati.Eleme) => new(
        ad, ornek.ValorantId, format, new DateTime(2026, 1, 10), OdulHavuzu: 0, CiftDevreli: false,
        ornek.ValorantTakimIdleri, KuraCek: false, SeriUzunlugu: 3);
}
