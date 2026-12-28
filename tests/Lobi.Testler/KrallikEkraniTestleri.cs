using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.Testler;

/// <summary>
/// Krallıklar ekranının, profillerdeki istatistiklerin ve maç önünün taraftar bölümünün kullandığı servisler.
/// Örnek veride Valorant saha sporuna çevrilir (gol olayları), LoL e-spor olarak kalır.
/// </summary>
public sealed class KrallikEkraniTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;
    private readonly IstatistikServisi _servis = new();
    private readonly CanliMacServisi _canli = new();
    private readonly MacServisi _maclar = new();
    private readonly TaraftarServisi _taraftar = new();
    private int _turnuvaSayaci;

    public KrallikEkraniTestleri()
    {
        _ornek = _veritabani.OrnekKur();
        using var db = _veritabani.Context();
        db.Oyunlar.Find(_ornek.ValorantId)!.BransTuru = BransTuru.SahaSporu;
        db.SaveChanges();
    }

    public void Dispose() => _veritabani.Dispose();

    [Fact]
    public void Sans_FavoriYuzdeVeOran()
    {
        var sans = LobiEndeksi.Sans(1210, 1000);
        Assert.Equal((1, 77, 23, 1.30m, 4.35m), (sans.Favori, sans.Yuzde1, sans.Yuzde2, sans.Oran1, sans.Oran2));

        var ters = LobiEndeksi.Sans(1000, 1210);
        Assert.Equal((-1, 23, 77, 4.35m, 1.30m), (ters.Favori, ters.Yuzde1, ters.Yuzde2, ters.Oran1, ters.Oran2));

        var esit = LobiEndeksi.Sans(1000, 1000);
        Assert.Equal((0, 50, 50, 2.00m, 2.00m), (esit.Favori, esit.Yuzde1, esit.Yuzde2, esit.Oran1, esit.Oran2));
    }

    [Fact]
    public void Oran_OlasilikEnAzYuzdeBirSayilir()
    {
        Assert.Equal(100m, LobiEndeksi.Oran(0));
        Assert.Equal(100m, LobiEndeksi.Oran(0.01));
        Assert.Equal(1m, LobiEndeksi.Oran(1));
    }

    [Fact]
    public void Kralliklar_BransaGoreDegisirVeDeathTablosuYoktur()
    {
        Assert.Equal(new[] { "K", "A", "KD", "MVP", "H" }, Brans.Getir(BransTuru.Espor).Kralliklar.Select(k => k.Kod));
        Assert.Equal(new[] { "G", "A", "MVP" }, Brans.Getir(BransTuru.SahaSporu).Kralliklar.Select(k => k.Kod));
        foreach (var tur in Enum.GetValues<BransTuru>())
        {
            var brans = Brans.Getir(tur);
            // Oyuncu alanı olan her sekmenin tablosu gerçekten vardır.
            Assert.All(
                brans.Kralliklar.Where(k => k.Kod is not (KrallikTuru.MvpKodu or KrallikTuru.HaritaKodu)),
                k => Assert.Contains(brans.KrallikAlanlari, a => a.Kod == k.Kod && a.YuksekIyi));
        }
    }

    [Fact]
    public void KrallikAyrintilari_TakimiVeButunToplamlariVerir()
    {
        var mac = Saha().Maclar.First();
        var bir = Oyuncular(mac.Takim1Id);
        var iki = Oyuncular(mac.Takim2Id);
        Oyna(mac, (mac.Takim1Id, bir[0], bir[1]), (mac.Takim1Id, bir[0], null), (mac.Takim2Id, iki[0], null));

        var tablo = _servis.KrallikAyrintilari(_ornek.ValorantId, "G");

        Assert.Equal(new[] { bir[0], iki[0] }, tablo.Select(s => s.Satir.OyuncuId));
        Assert.Equal(new[] { mac.Takim1Id, mac.Takim2Id }, tablo.Select(s => s.Takim.Id));
        Assert.Equal((2m, 0m), (tablo[0].Toplamlar["G"], tablo[0].Toplamlar["A"]));
        Assert.Equal(1m, Assert.Single(_servis.KrallikAyrintilari(_ornek.ValorantId, "A")).Toplamlar["A"]);
        Assert.Single(_servis.KrallikAyrintilari(_ornek.ValorantId, "G", ilk: 1));
    }

    [Fact]
    public void KrallikAyrintilari_MvpIstatistikGirilmedenDeCalisir()
    {
        var mac = Espor().Maclar.First();
        var oyuncu = Oyuncular(mac.Takim1Id)[0];
        _maclar.SonucGir(mac.Id, 2, 0, oyuncu);

        var satir = Assert.Single(_servis.KrallikAyrintilari(_ornek.LolId, KrallikTuru.MvpKodu));

        Assert.Equal((oyuncu, 1m, 1), (satir.Satir.OyuncuId, satir.Satir.Deger, satir.Satir.MacSayisi));
        Assert.Empty(satir.Toplamlar);
        Assert.Empty(_servis.KrallikAyrintilari(_ornek.LolId, "K"));
    }

    [Fact]
    public void KrallikAyrintilari_ToplamlarSecilenTurnuvayaGoredir()
    {
        var ilk = Saha().Maclar.First();
        var ikinci = Saha().Maclar.First(m => m.Takim1Id == ilk.Takim1Id);
        var oyuncu = Oyuncular(ilk.Takim1Id)[0];
        Oyna(ilk, (ilk.Takim1Id, oyuncu, null));
        Oyna(ikinci, (ilk.Takim1Id, oyuncu, null), (ilk.Takim1Id, oyuncu, null));

        Assert.Equal(3m, Assert.Single(_servis.KrallikAyrintilari(_ornek.ValorantId, "G")).Toplamlar["G"]);
        Assert.Equal(1m, Assert.Single(_servis.KrallikAyrintilari(_ornek.ValorantId, "G", ilk.TurnuvaId)).Toplamlar["G"]);
    }

    [Fact]
    public void HaritaSiralamasi_OyununButunTurnuvalariniToplar()
    {
        var ilk = Espor().Maclar.First();
        var ikinci = Espor().Maclar.First(m => m.Takim1Id == ilk.Takim1Id && m.Takim2Id == ilk.Takim2Id);
        _maclar.SonucGir(ilk.Id, 2, 0);
        _maclar.SonucGir(ikinci.Id, 1, 2);

        var hepsi = _servis.HaritaSiralamasi(_ornek.LolId);
        Assert.Equal(
            new[] { (1, ilk.Takim1Id, 3, 5), (2, ilk.Takim2Id, 2, 5) },
            hepsi.Select(s => (s.Satir.Sira, s.Takim.Id, s.Satir.Kazanilan, s.Satir.Oynanan)));

        var tek = _servis.HaritaSiralamasi(_ornek.LolId, ilk.TurnuvaId);
        Assert.Equal(_servis.HaritaOranlari(ilk.TurnuvaId), tek.Select(s => s.Satir));
        Assert.Equal((ilk.Takim1Id, 2, 2), (tek[0].Takim.Id, tek[0].Satir.Kazanilan, tek[0].Satir.Oynanan));
        Assert.Empty(_servis.HaritaSiralamasi(_ornek.ValorantId));
        Assert.Throws<DogrulamaHatasi>(() => _servis.HaritaSiralamasi(9999));
    }

    [Fact]
    public void OyuncuOzeti_SonMaclarlaSinirlanabilir()
    {
        int takim = _ornek.LolTakimIdleri[0];
        var oyuncu = Oyuncular(takim)[0];
        var maclar = Espor().Maclar.Where(m => m.Takim1Id == takim || m.Takim2Id == takim).OrderBy(m => m.Tarih).ToList();
        foreach (var mac in maclar)
            _maclar.SonucGir(mac.Id, 2, 0);
        _servis.IstatistikGir(maclar[0].Id, [new(oyuncu, 20, 1, 0)]);
        _servis.IstatistikGir(maclar[1].Id, [new(oyuncu, 5, 4, 1)]);
        // Verisi girilmeyen son maç, "son 1 maç" hakkını harcamaz.

        var son = _servis.OyuncuOzeti(oyuncu, sonMac: 1);

        Assert.Equal((1, 5m, 1.25m), (son.MacSayisi, son.Toplamlar["K"], son.Toplamlar["KD"]));
        Assert.Equal(25m, _servis.OyuncuOzeti(oyuncu, sonMac: 5).Toplamlar["K"]);
        Assert.Equal(25m, _servis.OyuncuOzeti(oyuncu).Toplamlar["K"]);
    }

    [Fact]
    public void TakimIstatistikleri_KadroyuVeLiderleriVerir()
    {
        var mac = Saha().Maclar.First();
        var kadro = Oyuncular(mac.Takim1Id);
        var rakip = Oyuncular(mac.Takim2Id);
        Oyna(mac, (mac.Takim1Id, kadro[1], kadro[0]), (mac.Takim1Id, kadro[1], null), (mac.Takim1Id, kadro[0], null),
            (mac.Takim2Id, rakip[0], null), (mac.Takim2Id, rakip[0], null), (mac.Takim2Id, rakip[0], null));

        var ozet = _servis.TakimIstatistikleri(mac.Takim1Id);

        Assert.Equal(kadro, ozet.Oyuncular.Keys.Order());
        Assert.Equal((1, 2m), (ozet.Oyuncular[kadro[1]].MacSayisi, ozet.Oyuncular[kadro[1]].Toplamlar["G"]));
        Assert.Equal(0m, ozet.Oyuncular[kadro[2]].Toplamlar["G"]);
        Assert.Equal(
            new[] { ("G", kadro[1], 2m), ("A", kadro[0], 1m) },
            ozet.Liderler.Select(l => (l.Alan.Kod, l.OyuncuId, l.Deger)));
        Assert.Throws<DogrulamaHatasi>(() => _servis.TakimIstatistikleri(9999));
    }

    [Fact]
    public void TakimIstatistikleri_EsporVerisizTakimdaLiderYoktur()
    {
        var mac = Espor().Maclar.First();
        _maclar.SonucGir(mac.Id, 2, 0);
        Assert.Empty(_servis.TakimIstatistikleri(mac.Takim1Id).Liderler);

        var oyuncu = Oyuncular(mac.Takim1Id)[0];
        _servis.IstatistikGir(mac.Id, [new(oyuncu, 6, 3, 0)]);

        // Death'in lideri olmaz; sıfır asist de liderlik sayılmaz.
        Assert.Equal(
            new[] { ("K", 6m), ("KD", 2m) },
            _servis.TakimIstatistikleri(mac.Takim1Id).Liderler.Select(l => (l.Alan.Kod, l.Deger)));
    }

    [Fact]
    public void MacOzeti_OncesindeTahminleriSonrasindaKimBildiyiVerir()
    {
        var (a, b) = (_ornek.LolTakimIdleri[0], _ornek.LolTakimIdleri[1]);
        Kazandir(IkisininMaci(a, b, ay: 1), a);
        var mac = IkisininMaci(a, b, ay: 2);
        int aSirasi = mac.Takim1Id == a ? 1 : -1;
        _taraftar.KazananOyu(mac.Id, "1", b);
        _maclar.TahminKaydet(mac.Id, 1, 1, "Berabere");

        var once = _taraftar.MacOzeti(mac.Id);
        Assert.Equal(MacDurumu.Planlandi, once.Durum);
        Assert.Equal(1, once.Tahmin.Toplam);
        Assert.Equal(new KimBildi(null, null, null), once.KimBildi);
        Assert.Equal(new TahminSecimleri(aSirasi, 0, -aSirasi), once.Secimler);

        Kazandir(mac, b);

        var sonra = _taraftar.MacOzeti(mac.Id);
        Assert.Equal(new KimBildi(false, false, true), sonra.KimBildi);
        Assert.Equal(sonra.KimBildi, _taraftar.KimBildi(mac.Id));
        Assert.Equal(new TahminSecimleri(aSirasi, 0, -aSirasi), sonra.Secimler);
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.MacOzeti(9999));
    }

    /// <summary>Ekrandaki favori ile "endeks bildi mi" aynı hesaptan çıkmalı; sonraki maçlar favoriyi değiştirmemeli.</summary>
    [Fact]
    public void Karsilastirma_OynanmisMactaFavoriMacOncesindekidir()
    {
        var (a, b) = (_ornek.LolTakimIdleri[0], _ornek.LolTakimIdleri[1]);
        Kazandir(IkisininMaci(a, b, ay: 1), a);
        var mac = IkisininMaci(a, b, ay: 2);
        Kazandir(mac, a);
        Kazandir(IkisininMaci(a, b, ay: 3), b);
        Kazandir(IkisininMaci(a, b, ay: 4), b);
        Kazandir(IkisininMaci(a, b, ay: 5), b);

        var k = new KarsilastirmaServisi().MacIcin(mac.Id);

        var (puan1, puan2) = _taraftar.MacOncesiEndeks(mac.Id);
        Assert.Equal(LobiEndeksi.Sans(puan1, puan2), k.Sans);
        Assert.Equal(mac.Takim1Id == a ? 1 : -1, k.Sans.Favori);
        Assert.True(_taraftar.KimBildi(mac.Id).Endeks);
    }

    private Turnuva Espor() => Lig(_ornek.LolId, _ornek.LolTakimIdleri);

    private Turnuva Saha() => Lig(_ornek.ValorantId, _ornek.ValorantTakimIdleri);

    private Turnuva Lig(int oyunId, IReadOnlyList<int> takimlar, int ay = 2) =>
        new TurnuvaServisi().Olustur(new TurnuvaIstegi(
            $"Krallık Ligi {++_turnuvaSayaci}", oyunId, TurnuvaFormati.Lig, new DateTime(2026, ay, 1), 0, false, takimlar, false));

    private Mac IkisininMaci(int a, int b, int ay) =>
        Lig(_ornek.LolId, _ornek.LolTakimIdleri, ay).Maclar
            .Single(m => (m.Takim1Id == a && m.Takim2Id == b) || (m.Takim1Id == b && m.Takim2Id == a));

    private void Kazandir(Mac mac, int takimId) =>
        _maclar.SonucGir(mac.Id, takimId == mac.Takim1Id ? 2 : 0, takimId == mac.Takim2Id ? 2 : 0);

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
}
