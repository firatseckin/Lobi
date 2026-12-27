using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.Testler;

/// <summary>
/// Oyuncu istatistikleri, krallıklar ve MVP önerisi. Örnek veride Valorant saha sporuna çevrilir
/// (değerler gol olaylarından çıkar), LoL e-spor olarak kalır (değerler elle girilir).
/// </summary>
public sealed class IstatistikTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;
    private readonly IstatistikServisi _servis = new();
    private readonly CanliMacServisi _canli = new();
    private readonly MacServisi _maclar = new();
    private int _turnuvaSayaci;

    public IstatistikTestleri()
    {
        _ornek = _veritabani.OrnekKur();
        using var db = _veritabani.Context();
        db.Oyunlar.Find(_ornek.ValorantId)!.BransTuru = BransTuru.SahaSporu;
        db.SaveChanges();
    }

    public void Dispose() => _veritabani.Dispose();

    [Fact]
    public void IstatistikGir_YalnizcaEsporOynanmisMac()
    {
        var mac = Espor().Maclar.First();
        var oyuncu = Oyuncular(mac.Takim1Id)[0];
        IstatistikSatiri[] satirlar = [new(oyuncu, 5, 2, 7)];

        Assert.Throws<DogrulamaHatasi>(() => _servis.IstatistikGir(mac.Id, satirlar));
        _canli.CanliBaslat(mac.Id);
        Assert.Throws<DogrulamaHatasi>(() => _servis.IstatistikGir(mac.Id, satirlar));

        var saha = Saha().Maclar.First();
        _maclar.SonucGir(saha.Id, 1, 0);
        Assert.Throws<DogrulamaHatasi>(() =>
            _servis.IstatistikGir(saha.Id, [new(Oyuncular(saha.Takim1Id)[0], 1, 0, 0)]));
        Assert.Throws<DogrulamaHatasi>(() => _servis.IstatistikGir(9999, satirlar));
        Assert.Empty(KayitliSatirlar());

        _maclar.SonucGir(mac.Id, 2, 0);
        var surum = DegisiklikYayini.Surum;
        _servis.IstatistikGir(mac.Id, satirlar);

        Assert.True(DegisiklikYayini.Surum > surum);
        var kayit = Assert.Single(KayitliSatirlar());
        Assert.Equal((mac.Id, oyuncu, 5, 2, 7), (kayit.MacId, kayit.OyuncuId, kayit.Deger1, kayit.Deger2, kayit.Deger3));
    }

    [Fact]
    public void IstatistikGir_YeniGirisMacinSatirlariniDegistirir()
    {
        var mac = OynanmisEsporMaci();
        var oyuncular = Oyuncular(mac.Takim1Id);
        _servis.IstatistikGir(mac.Id, [new(oyuncular[0], 5, 2, 7), new(oyuncular[1], 1, 1, 1)]);

        _servis.IstatistikGir(mac.Id, [new(oyuncular[0], 9, 3, 4), new(oyuncular[2], 2, 2, 2)]);

        var kayitlar = KayitliSatirlar().OrderBy(i => i.OyuncuId).ToList();
        Assert.Equal(new[] { oyuncular[0], oyuncular[2] }, kayitlar.Select(i => i.OyuncuId));
        Assert.Equal(9, kayitlar[0].Deger1);
        _servis.IstatistikGir(mac.Id, []);
        Assert.Empty(KayitliSatirlar());
    }

    [Fact]
    public void IstatistikGir_MacDisiOyuncuReddedilir()
    {
        var mac = OynanmisEsporMaci();
        var macta = Oyuncular(mac.Takim1Id)[0];
        var disarida = Oyuncular(_ornek.LolTakimIdleri.First(id => id != mac.Takim1Id && id != mac.Takim2Id))[0];
        var digerOyun = Oyuncular(_ornek.ValorantTakimIdleri[0])[0];

        foreach (var yabanci in new[] { disarida, digerOyun, 9999 })
            Assert.Throws<DogrulamaHatasi>(() =>
                _servis.IstatistikGir(mac.Id, [new(macta, 1, 1, 1), new(yabanci, 1, 1, 1)]));
        Assert.Throws<DogrulamaHatasi>(() => _servis.IstatistikGir(mac.Id, [new(macta, 1, 1, 1), new(macta, 2, 2, 2)]));
        Assert.Throws<DogrulamaHatasi>(() => _servis.IstatistikGir(mac.Id, [new(macta, 1000, 0, 0)]));

        Assert.Empty(KayitliSatirlar());
    }

    [Fact]
    public void IstatistikGir_SonradanTransferOlanOyuncununSatiriDuzeltilebilir()
    {
        var mac = OynanmisEsporMaci();
        var oyuncu = Oyuncular(mac.Takim1Id)[0];
        _servis.IstatistikGir(mac.Id, [new(oyuncu, 5, 2, 7)]);
        using (var db = _veritabani.Context())
        {
            db.Oyuncular.Find(oyuncu)!.TakimId = _ornek.LolTakimIdleri.First(id => id != mac.Takim1Id && id != mac.Takim2Id);
            db.SaveChanges();
        }

        _servis.IstatistikGir(mac.Id, [new(oyuncu, 6, 2, 7)]);

        Assert.Equal(6, Assert.Single(KayitliSatirlar()).Deger1);
    }

    [Fact]
    public void GolKralligi_OlaylardanHesaplanir()
    {
        var turnuva = Saha();
        int takim = _ornek.ValorantTakimIdleri[0];
        var oyuncular = Oyuncular(takim);
        var maclar = TakiminMaclari(turnuva, takim);
        Oyna(maclar[0], (takim, oyuncular[0], oyuncular[1]), (takim, oyuncular[0], null));
        Oyna(maclar[1], (takim, oyuncular[0], null), (takim, oyuncular[1], null));
        Oyna(maclar[2], (takim, null, null));

        var gol = _servis.Krallik(_ornek.ValorantId, "G");

        Assert.Equal(2, gol.Count);
        Assert.Equal(new KrallikSatiri(1, oyuncular[0], "Anka1", "Anka", 3, 3), gol[0]);
        Assert.Equal(new KrallikSatiri(2, oyuncular[1], "Anka2", "Anka", 1, 3), gol[1]);
        var asist = Assert.Single(_servis.Krallik(_ornek.ValorantId, "A"));
        Assert.Equal((oyuncular[1], 1m), (asist.OyuncuId, asist.Deger));
    }

    [Fact]
    public void Krallik_EsitDegerAyniSirayiPaylasirVeIlkSiniriUygulanir()
    {
        var turnuva = Saha();
        var mac = turnuva.Maclar.First();
        var bir = Oyuncular(mac.Takim1Id);
        var iki = Oyuncular(mac.Takim2Id);
        Oyna(mac, (mac.Takim1Id, bir[0], null), (mac.Takim2Id, iki[0], null),
            (mac.Takim1Id, bir[1], null), (mac.Takim1Id, bir[1], null), (mac.Takim1Id, bir[2], null));

        var tablo = _servis.Krallik(_ornek.ValorantId, "G");

        Assert.Equal(new[] { 1, 2, 2, 2 }, tablo.Select(s => s.Sira));
        Assert.Equal(bir[1], tablo[0].OyuncuId);
        Assert.Equal(2, _servis.Krallik(_ornek.ValorantId, "G", ilk: 2).Count);
    }

    [Fact]
    public void Krallik_YalnizcaOynanmisVeSecilenTurnuvaninMaclariniSayar()
    {
        var ilk = Saha();
        var ikinci = Saha();
        var mac = ilk.Maclar.First();
        var oyuncu = Oyuncular(mac.Takim1Id)[0];
        Oyna(mac, (mac.Takim1Id, oyuncu, null));
        var digerMac = ikinci.Maclar.First(m => m.Takim1Id == mac.Takim1Id);
        Oyna(digerMac, (digerMac.Takim1Id, oyuncu, null), (digerMac.Takim1Id, oyuncu, null));
        var canli = ilk.Maclar.First(m => m.Id != mac.Id && m.Takim1Id == mac.Takim1Id);
        _canli.CanliBaslat(canli.Id);
        _canli.GolEkle(canli.Id, mac.Takim1Id, oyuncu, null, 4);

        Assert.Equal(3, Assert.Single(_servis.Krallik(_ornek.ValorantId, "G")).Deger);
        Assert.Equal(1, Assert.Single(_servis.Krallik(_ornek.ValorantId, "G", ilk.Id)).Deger);
        Assert.Equal(2, Assert.Single(_servis.Krallik(_ornek.ValorantId, "G", ikinci.Id)).Deger);
        Assert.Empty(_servis.Krallik(_ornek.LolId, "K"));
    }

    [Fact]
    public void KillKralligi_VerisizMaclariSaymaz()
    {
        var turnuva = Espor();
        int takim = _ornek.LolTakimIdleri[0];
        var oyuncular = Oyuncular(takim);
        var maclar = TakiminMaclari(turnuva, takim);
        foreach (var mac in maclar)
            _maclar.SonucGir(mac.Id, 2, 0);
        _servis.IstatistikGir(maclar[0].Id, [new(oyuncular[0], 10, 2, 3), new(oyuncular[1], 7, 0, 1)]);
        _servis.IstatistikGir(maclar[1].Id, [new(oyuncular[0], 4, 4, 2)]);

        var kill = _servis.Krallik(_ornek.LolId, "K");
        var kd = _servis.Krallik(_ornek.LolId, "KD");

        Assert.Equal(new KrallikSatiri(1, oyuncular[0], "Çınar1", "Çınar", 14, 2), kill[0]);
        Assert.Equal(new KrallikSatiri(2, oyuncular[1], "Çınar2", "Çınar", 7, 1), kill[1]);
        Assert.Equal((oyuncular[1], 7m), (kd[0].OyuncuId, kd[0].Deger)); // death 0 ise K/D = kill
        Assert.Equal((oyuncular[0], 2.33m), (kd[1].OyuncuId, kd[1].Deger));

        // Death'te az olan öndedir ve sıfır da listelenir.
        var death = _servis.Krallik(_ornek.LolId, "D");
        Assert.Equal(new[] { 0m, 6m }, death.Select(s => s.Deger));
    }

    [Fact]
    public void Krallik_BransaUymayanAlanReddedilir()
    {
        Assert.Throws<DogrulamaHatasi>(() => _servis.Krallik(_ornek.ValorantId, "K"));
        Assert.Throws<DogrulamaHatasi>(() => _servis.Krallik(_ornek.ValorantId, "KD"));
        Assert.Throws<DogrulamaHatasi>(() => _servis.Krallik(_ornek.LolId, "G"));
        Assert.Throws<DogrulamaHatasi>(() => _servis.Krallik(9999, "G"));
        Assert.Throws<DogrulamaHatasi>(() => _servis.Krallik(_ornek.LolId, "K", ilk: 0));
    }

    [Fact]
    public void MvpOnerisi_KazananTakimdanEnIyi()
    {
        var espor = Espor().Maclar.First();
        _maclar.SonucGir(espor.Id, 0, 2);
        var kaybeden = Oyuncular(espor.Takim1Id);
        var kazanan = Oyuncular(espor.Takim2Id);
        _servis.IstatistikGir(espor.Id,
        [
            new(kaybeden[0], 40, 1, 20),
            new(kazanan[0], 12, 6, 2),  // (12+2)/6 = 2,33
            new(kazanan[1], 6, 2, 8),   // (6+8)/2 = 7
            new(kazanan[2], 5, 0, 1)    // (5+1)/1 = 6
        ]);
        Assert.Equal(kazanan[1], _servis.MvpOnerisi(espor.Id));

        var saha = Saha().Maclar.First();
        var bir = Oyuncular(saha.Takim1Id);
        var iki = Oyuncular(saha.Takim2Id);
        // bir[0]: 1 gol (2 puan); bir[1]: 3 asist (3 puan); kaybeden iki[0]: 2 gol (4 puan).
        Oyna(saha,
            (saha.Takim1Id, bir[0], bir[1]), (saha.Takim1Id, bir[2], bir[1]), (saha.Takim1Id, null, bir[1]),
            (saha.Takim2Id, iki[0], null), (saha.Takim2Id, iki[0], null));
        Assert.Equal(bir[1], _servis.MvpOnerisi(saha.Id));
    }

    [Fact]
    public void MvpOnerisi_VeriYoksaNull()
    {
        var espor = Espor().Maclar.ToList();
        Assert.Null(_servis.MvpOnerisi(espor[0].Id)); // oynanmadı
        _maclar.SonucGir(espor[0].Id, 2, 0);
        Assert.Null(_servis.MvpOnerisi(espor[0].Id)); // istatistik girilmedi
        _servis.IstatistikGir(espor[0].Id, [new(Oyuncular(espor[0].Takim2Id)[0], 9, 1, 1)]);
        Assert.Null(_servis.MvpOnerisi(espor[0].Id)); // yalnızca kaybeden takımın verisi var

        var saha = Saha().Maclar.ToList();
        Oyna(saha[0], (saha[0].Takim1Id, Oyuncular(saha[0].Takim1Id)[0], null),
            (saha[0].Takim2Id, Oyuncular(saha[0].Takim2Id)[0], null));
        Assert.Null(_servis.MvpOnerisi(saha[0].Id)); // berabere
        _maclar.SonucGir(saha[1].Id, 3, 0);
        Assert.Null(_servis.MvpOnerisi(saha[1].Id)); // gol olayı yok
        Assert.Throws<DogrulamaHatasi>(() => _servis.MvpOnerisi(9999));
    }

    [Fact]
    public void MvpOnerisi_CanliMactaOndeOlanTakimdanSecer()
    {
        var mac = Saha().Maclar.First();
        var bir = Oyuncular(mac.Takim1Id);
        var iki = Oyuncular(mac.Takim2Id);
        _canli.CanliBaslat(mac.Id);
        Assert.Null(_servis.MvpOnerisi(mac.Id)); // 0-0

        _canli.GolEkle(mac.Id, mac.Takim1Id, bir[0], null, 3);
        Assert.Equal(bir[0], _servis.MvpOnerisi(mac.Id));
        _canli.GolEkle(mac.Id, mac.Takim2Id, iki[0], null, 5);
        Assert.Null(_servis.MvpOnerisi(mac.Id)); // 1-1
        _canli.GolEkle(mac.Id, mac.Takim2Id, iki[0], iki[1], 9);
        Assert.Equal(iki[0], _servis.MvpOnerisi(mac.Id));

        var isimsiz = Saha().Maclar.First();
        _canli.CanliBaslat(isimsiz.Id);
        _canli.GolEkle(isimsiz.Id, isimsiz.Takim1Id, null, null, 1);
        Assert.Null(_servis.MvpOnerisi(isimsiz.Id)); // önde ama golü atan bilinmiyor

        var espor = Espor().Maclar.First();
        _canli.CanliBaslat(espor.Id);
        _canli.HaritaEkle(espor.Id, "Harita 1", 13, 5);
        Assert.Null(_servis.MvpOnerisi(espor.Id)); // e-spor istatistiği maç bitince girilir
    }

    [Fact]
    public void SahaSporu_MacSayisiTakiminOynadigiMaclardir()
    {
        var ilk = Saha();
        var ikinci = Saha();
        int takim = _ornek.ValorantTakimIdleri[0];
        var oyuncular = Oyuncular(takim);
        var maclar = TakiminMaclari(ilk, takim);
        Oyna(maclar[0], (takim, oyuncular[0], null), (takim, oyuncular[0], null), (takim, oyuncular[0], null));
        Oyna(maclar[1]);
        _canli.CanliBaslat(maclar[2].Id); // canlı maç henüz sayılmaz
        Oyna(TakiminMaclari(ikinci, takim)[0], (takim, oyuncular[0], null));

        Assert.Equal(3, Assert.Single(_servis.Krallik(_ornek.ValorantId, "G")).MacSayisi);
        Assert.Equal(2, Assert.Single(_servis.Krallik(_ornek.ValorantId, "G", ilk.Id)).MacSayisi);

        var golcu = _servis.OyuncuOzeti(oyuncular[0]);
        Assert.Equal((3, 4m, 1.33m), (golcu.MacSayisi, golcu.Toplamlar["G"], golcu.MacBasina["G"]));

        var golsuz = new ProfilServisi().OyuncuProfili(oyuncular[1]).IstatistikOzeti;
        Assert.Equal((3, 0m, 0m), (golsuz.MacSayisi, golsuz.Toplamlar["G"], golsuz.MacBasina["G"]));
        Assert.Equal((0m, 0m), (golsuz.Toplamlar["A"], golsuz.MacBasina["A"]));
    }

    [Fact]
    public void SahaSporu_TransferOlanOyuncununGolAttigiMaclarSayilmayaDevamEder()
    {
        var turnuva = Saha();
        int takim = _ornek.ValorantTakimIdleri[0];
        var oyuncu = Oyuncular(takim)[0];
        var maclar = TakiminMaclari(turnuva, takim);
        Oyna(maclar[0], (takim, oyuncu, null));
        Oyna(maclar[1], (takim, oyuncu, null));
        using (var db = _veritabani.Context())
        {
            var yeni = new Takim { Ad = "Bora", Kisaltma = "BRA", OyunId = _ornek.ValorantId }; // hiç maçı yok
            db.Takimlar.Add(yeni);
            db.SaveChanges();
            db.Oyuncular.Find(oyuncu)!.TakimId = yeni.Id;
            db.SaveChanges();
        }

        Assert.Equal(2, Assert.Single(_servis.Krallik(_ornek.ValorantId, "G")).MacSayisi);
        Assert.Equal(2, _servis.OyuncuOzeti(oyuncu).MacSayisi);
    }

    [Fact]
    public void SonucuSil_IstatistikleriDeSiler()
    {
        var turnuva = Espor();
        var maclar = turnuva.Maclar.ToList();
        foreach (var mac in maclar.Take(2))
        {
            _maclar.SonucGir(mac.Id, 2, 0);
            _servis.IstatistikGir(mac.Id, [new(Oyuncular(mac.Takim1Id)[0], 5, 1, 1)]);
        }

        _maclar.SonucuSil(maclar[0].Id);

        Assert.Equal(maclar[1].Id, Assert.Single(KayitliSatirlar()).MacId);
    }

    [Fact]
    public void OyuncuOzeti_ToplamVeMacBasinaProfildeDeGorunur()
    {
        var turnuva = Espor();
        int takim = _ornek.LolTakimIdleri[0];
        var oyuncular = Oyuncular(takim);
        var maclar = TakiminMaclari(turnuva, takim);
        foreach (var mac in maclar)
            _maclar.SonucGir(mac.Id, 2, 0);
        _servis.IstatistikGir(maclar[0].Id, [new(oyuncular[0], 10, 2, 3)]);
        _servis.IstatistikGir(maclar[1].Id, [new(oyuncular[0], 5, 4, 2)]);

        var ozet = _servis.OyuncuOzeti(oyuncular[0]);

        Assert.Equal(2, ozet.MacSayisi);
        Assert.Equal((15m, 6m, 5m, 2.5m), (ozet.Toplamlar["K"], ozet.Toplamlar["D"], ozet.Toplamlar["A"], ozet.Toplamlar["KD"]));
        Assert.Equal((7.5m, 3m, 2.5m), (ozet.MacBasina["K"], ozet.MacBasina["D"], ozet.MacBasina["A"]));
        Assert.False(ozet.MacBasina.ContainsKey("KD")); // oran; maç başına ortalaması alınmaz

        var profilOzeti = new ProfilServisi().OyuncuProfili(oyuncular[0]).IstatistikOzeti;
        Assert.Equal(2, profilOzeti.MacSayisi);
        Assert.Equal(15m, profilOzeti.Toplamlar["K"]);

        var verisiz = _servis.OyuncuOzeti(oyuncular[1]);
        Assert.Equal(0, verisiz.MacSayisi);
        Assert.Empty(verisiz.Toplamlar);
        Assert.Empty(verisiz.MacBasina);
        Assert.Throws<DogrulamaHatasi>(() => _servis.OyuncuOzeti(9999));
    }

    private Turnuva Espor() => Lig(_ornek.LolId, _ornek.LolTakimIdleri);

    private Turnuva Saha() => Lig(_ornek.ValorantId, _ornek.ValorantTakimIdleri);

    private Turnuva Lig(int oyunId, IReadOnlyList<int> takimlar) =>
        new TurnuvaServisi().Olustur(new TurnuvaIstegi(
            $"Lig {++_turnuvaSayaci}", oyunId, TurnuvaFormati.Lig, new DateTime(2026, 2, 1), 0, false, takimlar, false));

    private Mac OynanmisEsporMaci()
    {
        var mac = Espor().Maclar.First();
        _maclar.SonucGir(mac.Id, 2, 0);
        return mac;
    }

    private static List<Mac> TakiminMaclari(Turnuva turnuva, int takimId) =>
        turnuva.Maclar.Where(m => m.Takim1Id == takimId || m.Takim2Id == takimId).OrderBy(m => m.Tur).ToList();

    /// <summary>Saha maçını canlı başlatır, golleri girer ve bitirir.</summary>
    private void Oyna(Mac mac, params (int TakimId, int? Atan, int? Asist)[] goller)
    {
        _canli.CanliBaslat(mac.Id);
        foreach (var (takimId, atan, asist) in goller)
            _canli.GolEkle(mac.Id, takimId, atan, asist, null);
        _canli.Bitir(mac.Id, null);
    }

    private List<int> Oyuncular(int takimId)
    {
        using var db = _veritabani.Context();
        return db.Oyuncular.Where(o => o.TakimId == takimId).OrderBy(o => o.Id).Select(o => o.Id).ToList();
    }

    private List<OyuncuMacIstatistigi> KayitliSatirlar()
    {
        using var db = _veritabani.Context();
        return db.OyuncuMacIstatistikleri.ToList();
    }
}
