using System.Collections.Concurrent;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Business.YapayZeka;
using Lobi.Entities;

namespace Lobi.Testler;

/// <summary>Taraftar oyları, taraftarın MVP'si, tepkiler ve "kim bildi" karşılaştırması.</summary>
public sealed class TaraftarTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;
    private readonly MacServisi _maclar = new();
    private readonly CanliMacServisi _canli = new();
    private readonly TaraftarServisi _taraftar = new();
    private int _turnuvaSayaci;

    public TaraftarTestleri() => _ornek = _veritabani.OrnekKur();

    public void Dispose() => _veritabani.Dispose();

    [Fact]
    public void AiTahmini_CanliVeOynanmisMactaDegistirilemez()
    {
        var mac = Mac(Takim(0), Takim(1));
        _maclar.TahminKaydet(mac.Id, 2, 1, "Maç öncesi");
        _canli.CanliBaslat(mac.Id);

        Assert.Throws<DogrulamaHatasi>(() => _maclar.TahminKaydet(mac.Id, 1, 2, "Canlıda"));
        Assert.Throws<DogrulamaHatasi>(() => _maclar.TahminiSil(mac.Id));
        _maclar.SonucGir(mac.Id, 0, 2);
        Assert.Throws<DogrulamaHatasi>(() => _maclar.TahminKaydet(mac.Id, 0, 2, "Sonradan"));
        Assert.Throws<DogrulamaHatasi>(() => _maclar.TahminiSil(mac.Id));

        var kayitli = _maclar.Getir(mac.Id)!;
        Assert.Equal((2, 1, "Maç öncesi"), (kayitli.TahminSkor1!.Value, kayitli.TahminSkor2!.Value, kayitli.AiTahmin));
    }

    [Fact]
    public async Task AiTahmini_CanliMactaYapayZekayaSorulmaz()
    {
        var mac = Mac(Takim(0), Takim(1));
        _canli.CanliBaslat(mac.Id);
        var yapayZeka = new SahteYapayZeka();

        await Assert.ThrowsAsync<DogrulamaHatasi>(() => new AiTahminServisi(yapayZeka).TahminYapAsync(mac.Id));

        Assert.Equal(0, yapayZeka.CagriSayisi);
        Assert.False(_maclar.Getir(mac.Id)!.TahminVar);
    }

    [Fact]
    public async Task AiTahmini_YanitBeklerkenBaslayanMacaKaydedilmez()
    {
        var mac = Mac(Takim(0), Takim(1));
        var yapayZeka = new SahteYapayZeka { Cagrilinca = () => _canli.CanliBaslat(mac.Id) };

        await Assert.ThrowsAsync<DogrulamaHatasi>(() => new AiTahminServisi(yapayZeka).TahminYapAsync(mac.Id));

        Assert.Equal(1, yapayZeka.CagriSayisi);
        Assert.False(_maclar.Getir(mac.Id)!.TahminVar);
    }

    [Fact]
    public void KazananOyu_CanliMactaReddedilir()
    {
        var mac = Mac(Takim(0), Takim(1));
        _canli.CanliBaslat(mac.Id);

        Assert.Throws<DogrulamaHatasi>(() => _taraftar.KazananOyu(mac.Id, "telefon", mac.Takim1Id));
        _maclar.SonucGir(mac.Id, 2, 0);
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.KazananOyu(mac.Id, "telefon", mac.Takim1Id));

        Assert.Equal(new TaraftarTahmini(0, 0), _taraftar.Tahmin(mac.Id));
    }

    [Fact]
    public void KazananOyu_AyniCihazDegistirir()
    {
        var mac = Mac(Takim(0), Takim(1));

        _taraftar.KazananOyu(mac.Id, "telefon", mac.Takim1Id);
        _taraftar.KazananOyu(mac.Id, " telefon ", mac.Takim2Id);

        var tahmin = _taraftar.Tahmin(mac.Id);
        Assert.Equal((0, 1, 1, 0), (tahmin.Oy1, tahmin.Oy2, tahmin.Toplam, tahmin.Yuzde1));
    }

    [Fact]
    public void KazananOyu_YuzdeBirinciTakiminPayidir()
    {
        var mac = Mac(Takim(0), Takim(1));
        Assert.Null(_taraftar.Tahmin(mac.Id).Yuzde1);

        _taraftar.KazananOyu(mac.Id, "a", mac.Takim1Id);
        _taraftar.KazananOyu(mac.Id, "b", mac.Takim1Id);
        _taraftar.KazananOyu(mac.Id, "c", mac.Takim2Id);

        Assert.Equal(67, _taraftar.Tahmin(mac.Id).Yuzde1);
    }

    [Fact]
    public void Oy_MactaOlmayanTakimVeGecersizCihazReddedilir()
    {
        var mac = Mac(Takim(0), Takim(1));

        Assert.Throws<DogrulamaHatasi>(() => _taraftar.KazananOyu(mac.Id, "telefon", Takim(2)));
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.KazananOyu(mac.Id, "  ", mac.Takim1Id));
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.KazananOyu(mac.Id, null!, mac.Takim1Id));
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.KazananOyu(mac.Id, new string('x', 65), mac.Takim1Id));
        _taraftar.KazananOyu(mac.Id, new string('x', 64), mac.Takim1Id);

        Assert.Equal(1, _taraftar.Tahmin(mac.Id).Toplam);
    }

    [Fact]
    public void MvpOyu_OynanmamisMactaReddedilir()
    {
        var mac = Mac(Takim(0), Takim(1));
        int oyuncu = Oyuncular(mac.Takim1Id)[0];

        Assert.Throws<DogrulamaHatasi>(() => _taraftar.MvpOyu(mac.Id, "telefon", oyuncu));
        _canli.CanliBaslat(mac.Id);
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.MvpOyu(mac.Id, "telefon", oyuncu));

        Assert.Null(_taraftar.Mvp(mac.Id));
    }

    [Fact]
    public void MvpOyu_EnCokOyAlanSecilirVeOyDegisir()
    {
        var mac = Mac(Takim(0), Takim(1));
        _taraftar.KazananOyu(mac.Id, "a", mac.Takim1Id);
        _maclar.SonucGir(mac.Id, 2, 0);
        int birinci = Oyuncular(mac.Takim1Id)[0];
        int ikinci = Oyuncular(mac.Takim2Id)[1];

        _taraftar.MvpOyu(mac.Id, "a", birinci);
        _taraftar.MvpOyu(mac.Id, "b", birinci);
        _taraftar.MvpOyu(mac.Id, "c", ikinci);
        _taraftar.MvpOyu(mac.Id, "a", ikinci);

        using var db = _veritabani.Context();
        Assert.Equal(new TaraftarMvp(ikinci, db.Oyuncular.Find(ikinci)!.Nick, 2, 3), _taraftar.Mvp(mac.Id));
        // MVP oyu kazanan oyunun yerine geçmez: aynı cihazın iki türde birer oyu olur.
        Assert.Equal(1, _taraftar.Tahmin(mac.Id).Toplam);
    }

    [Fact]
    public void MvpOyu_MactaOynamayanOyuncuReddedilir()
    {
        var mac = Mac(Takim(0), Takim(1));
        _maclar.SonucGir(mac.Id, 2, 0);

        Assert.Throws<DogrulamaHatasi>(() => _taraftar.MvpOyu(mac.Id, "telefon", Oyuncular(Takim(2))[0]));
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.MvpOyu(mac.Id, "telefon", 9999));

        Assert.Null(_taraftar.Mvp(mac.Id));
    }

    [Fact]
    public void Tepki_ListeDisiEmojiReddedilir()
    {
        var mac = Mac(Takim(0), Takim(1));

        foreach (var emoji in new[] { "💩", "a", "", "🔥🔥", null! })
            Assert.Throws<DogrulamaHatasi>(() => _taraftar.Tepki(mac.Id, emoji));

        Assert.All(_taraftar.Tepkiler(mac.Id).Values, adet => Assert.Equal(0, adet));
        using var db = _veritabani.Context();
        Assert.Empty(db.TepkiSayaclari);
    }

    [Fact]
    public void Tepki_DortEmojiSayilir()
    {
        var mac = Mac(Takim(0), Takim(1));

        _taraftar.Tepki(mac.Id, "🔥");
        _taraftar.Tepki(mac.Id, "🔥");
        _taraftar.Tepki(mac.Id, "👏");

        var tepkiler = _taraftar.Tepkiler(mac.Id);
        Assert.Equal(new[] { "🔥", "😮", "😂", "👏" }, TaraftarServisi.Emojiler);
        Assert.Equal(new[] { 2, 0, 0, 1 }, TaraftarServisi.Emojiler.Select(e => tepkiler[e]));
    }

    [Fact]
    public void Tepki_EsZamanliArtislarKaybolmaz()
    {
        var mac = Mac(Takim(0), Takim(1));

        var hatalar = AyniAndaCalistir(40, i => _taraftar.Tepki(mac.Id, i % 2 == 0 ? "🔥" : "😂"));

        Assert.Empty(hatalar);
        var tepkiler = _taraftar.Tepkiler(mac.Id);
        Assert.Equal((20, 20), (tepkiler["🔥"], tepkiler["😂"]));
    }

    [Fact]
    public void KazananOyu_EsZamanliAyniCihazTekOyBirakir()
    {
        var mac = Mac(Takim(0), Takim(1));

        var hatalar = AyniAndaCalistir(20, i => _taraftar.KazananOyu(mac.Id, "telefon", i % 2 == 0 ? mac.Takim1Id : mac.Takim2Id));

        Assert.Empty(hatalar);
        Assert.Equal(1, _taraftar.Tahmin(mac.Id).Toplam);
    }

    [Fact]
    public void OyVeTepki_OyDegisikligiYayinlar_HataliIstekYayinlamaz()
    {
        var mac = Mac(Takim(0), Takim(1));
        var gelenler = new List<Degisiklik>();
        void Al(Degisiklik d) => gelenler.Add(d);
        DegisiklikYayini.Degisti += Al;
        try
        {
            _taraftar.KazananOyu(mac.Id, "telefon", mac.Takim1Id);
            _taraftar.Tepki(mac.Id, "😮");
            Assert.Throws<DogrulamaHatasi>(() => _taraftar.MvpOyu(mac.Id, "telefon", 9999));
            Assert.Throws<DogrulamaHatasi>(() => _taraftar.Tepki(mac.Id, "x"));
            _maclar.SonucGir(mac.Id, 2, 0);
            _taraftar.MvpOyu(mac.Id, "telefon", Oyuncular(mac.Takim1Id)[0]);
        }
        finally
        {
            DegisiklikYayini.Degisti -= Al;
        }

        Assert.Equal(
            new (DegisiklikTuru, int?)[] { (DegisiklikTuru.Oy, mac.Id), (DegisiklikTuru.Oy, mac.Id), (DegisiklikTuru.Sonuc, mac.Id), (DegisiklikTuru.Oy, mac.Id) },
            gelenler.Select(d => (d.Tur, d.Id)));
    }

    [Fact]
    public void KimBildi_UcKaynagiKarsilastirir()
    {
        var (a, b) = (Takim(0), Takim(1));
        Kazandir(Mac(a, b), a); // Endeks favorisi artık A.
        var mac = Mac(a, b, ay: 2);
        TahminEt(mac, b);
        _taraftar.KazananOyu(mac.Id, "1", b);
        _taraftar.KazananOyu(mac.Id, "2", b);
        _taraftar.KazananOyu(mac.Id, "3", a);
        Assert.Equal(new KimBildi(null, null, null), _taraftar.KimBildi(mac.Id));

        Kazandir(mac, b);

        Assert.Equal(new KimBildi(false, true, true), _taraftar.KimBildi(mac.Id));
    }

    [Fact]
    public void KimBildi_KaynakYoksaNull()
    {
        var mac = Mac(Takim(0), Takim(1));
        _taraftar.KazananOyu(mac.Id, "1", mac.Takim1Id);
        _taraftar.KazananOyu(mac.Id, "2", mac.Takim2Id); // Eşit oy: taraftarın çoğunluğu yok.
        Kazandir(mac, mac.Takim1Id);

        Assert.Equal(new KimBildi(null, null, null), _taraftar.KimBildi(mac.Id));
    }

    [Fact]
    public void KimBildi_EndeksYalnizcaOncekiMaclardanHesaplanir()
    {
        var (a, b) = (Takim(0), Takim(1));
        var ilk = Mac(a, b);
        var sonraki = Mac(a, b, ay: 2);
        Kazandir(ilk, a);
        Kazandir(sonraki, a);

        Assert.Null(_taraftar.KimBildi(ilk.Id).Endeks);
        Assert.True(_taraftar.KimBildi(sonraki.Id).Endeks);
    }

    [Fact]
    public void KimBildi_BeraberlikteBirTakimiSecenBilemez()
    {
        var (a, b) = (Takim(0), Takim(1));
        Kazandir(Mac(a, b), a);
        var mac = Mac(a, b, ay: 2);
        _maclar.TahminKaydet(mac.Id, 1, 1, "Berabere");
        _taraftar.KazananOyu(mac.Id, "1", a);

        _maclar.SonucGir(mac.Id, 1, 1);

        Assert.Equal(new KimBildi(false, true, false), _taraftar.KimBildi(mac.Id));
    }

    [Fact]
    public void OlmayanMac_DogrulamaHatasi()
    {
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.KazananOyu(9999, "telefon", Takim(0)));
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.MvpOyu(9999, "telefon", 1));
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.Tepki(9999, "🔥"));
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.Tahmin(9999));
        Assert.Throws<DogrulamaHatasi>(() => _taraftar.KimBildi(9999));
    }

    private int Takim(int sira) => _ornek.LolTakimIdleri[sira];

    private void Kazandir(Mac mac, int takimId) =>
        _maclar.SonucGir(mac.Id, takimId == mac.Takim1Id ? 2 : 0, takimId == mac.Takim2Id ? 2 : 0);

    private void TahminEt(Mac mac, int kazananTakimId) =>
        _maclar.TahminKaydet(mac.Id, kazananTakimId == mac.Takim1Id ? 2 : 0, kazananTakimId == mac.Takim2Id ? 2 : 0, "Gerekçe");

    private List<int> Oyuncular(int takimId)
    {
        using var db = _veritabani.Context();
        return db.Oyuncular.Where(o => o.TakimId == takimId).OrderBy(o => o.Id).Select(o => o.Id).ToList();
    }

    /// <summary>İşi ayrı iş parçacıklarında aynı anda başlatır ve fırlatılan hataları döndürür.</summary>
    private static List<Exception> AyniAndaCalistir(int adet, Action<int> isi)
    {
        var hatalar = new ConcurrentQueue<Exception>();
        using var baslangic = new Barrier(adet);
        var parcaciklar = Enumerable.Range(0, adet).Select(i => new Thread(() =>
        {
            baslangic.SignalAndWait();
            try
            {
                isi(i);
            }
            catch (Exception hata)
            {
                hatalar.Enqueue(hata);
            }
        })).ToList();

        parcaciklar.ForEach(p => p.Start());
        parcaciklar.ForEach(p => p.Join());
        return hatalar.ToList();
    }

    /// <summary>
    /// Verilen iki takımın da katıldığı üç takımlık yeni bir lig kurar ve ikisinin arasındaki maçı döndürür.
    /// Hangi takımın <see cref="Lobi.Entities.Mac.Takim1Id"/> olacağını fikstür belirler.
    /// </summary>
    private Mac Mac(int takimA, int takimB, int ay = 1)
    {
        int ucuncu = _ornek.LolTakimIdleri.First(id => id != takimA && id != takimB);
        var turnuva = new TurnuvaServisi().Olustur(new TurnuvaIstegi(
            $"Taraftar Kupası {++_turnuvaSayaci}",
            _ornek.LolId,
            TurnuvaFormati.Lig,
            new DateTime(2026, ay, 10),
            OdulHavuzu: 0,
            CiftDevreli: false,
            new[] { takimA, takimB, ucuncu },
            KuraCek: false));

        return turnuva.Maclar.Single(m => m.Takim1Id != ucuncu && m.Takim2Id != ucuncu);
    }

    private sealed class SahteYapayZeka : IYapayZekaServisi
    {
        public int CagriSayisi { get; private set; }

        public Action? Cagrilinca { get; init; }

        public string SaglayiciAdi => "Sahte";

        public Task<string> MetinUretAsync(string sistemTalimati, string istem, CancellationToken iptal = default)
        {
            CagriSayisi++;
            Cagrilinca?.Invoke();
            return Task.FromResult("KAZANAN: ÇNR\nSKOR: 2-1\nGEREKÇE: Daha formda.");
        }
    }
}
