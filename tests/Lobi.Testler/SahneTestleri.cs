using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.Testler;

/// <summary>Sahne modunda neyin gösterileceğine karar veren servis: maç, eleme ağacı ve krallık seçimi.</summary>
public sealed class SahneTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly TurnuvaServisi _turnuvalar = new();
    private readonly CanliMacServisi _canli = new();
    private readonly MacServisi _maclar = new();
    private readonly SahneServisi _sahne = new();

    public void Dispose() => _veritabani.Dispose();

    // Canlı skor

    [Fact]
    public void Skor_MacYoksaBostur()
    {
        _veritabani.OrnekKur();

        var sahne = _sahne.Skor();

        Assert.Null(sahne.Mac);
        Assert.Empty(sahne.Secenekler);
        Assert.Equal(0, sahne.Oylar.Toplam);
        Assert.Null(_sahne.Skor(12345).Mac); // silinmiş bir maç istenmiş olabilir
    }

    [Fact]
    public void Skor_CanliYoksaSiradaki_OynanacakKalmadiysaSonMactir()
    {
        var maclar = Lig();
        Assert.Equal(maclar[0].Id, _sahne.Skor().Mac!.Id);

        _maclar.SonucGir(maclar[0].Id, 2, 0);
        var sirada = _sahne.Skor();
        Assert.Equal(maclar[1].Id, sirada.Mac!.Id);
        Assert.Equal([maclar[1].Id, maclar[0].Id], sirada.Secenekler); // son maça da geçilebilir

        foreach (var mac in maclar.Skip(1))
            _maclar.SonucGir(mac.Id, 2, 1);
        var son = _sahne.Skor();
        Assert.Equal(MacDurumu.Oynandi, son.Mac!.Durum);
        Assert.Single(son.Secenekler);
    }

    [Fact]
    public void Skor_CanliMacOneGecer_BirdenCokCanliArasindaSecimKorunur()
    {
        var maclar = Lig();
        _canli.CanliBaslat(maclar[4].Id);
        var tek = _sahne.Skor();
        Assert.Equal(maclar[4].Id, tek.Mac!.Id);
        Assert.Equal([maclar[4].Id], tek.Canlilar);
        // Sahnede başlamamış maç duruyordu, başka bir maç canlıya geçti.
        Assert.Equal(maclar[4].Id, _sahne.Skor(maclar[0].Id, bilinenCanlilar: []).Mac!.Id);

        _canli.CanliBaslat(maclar[5].Id);
        var ikili = _sahne.Skor(maclar[5].Id, bilinenCanlilar: [maclar[4].Id]);
        Assert.Equal(maclar[5].Id, ikili.Mac!.Id);
        Assert.Equal(new[] { maclar[4].Id, maclar[5].Id }, ikili.Secenekler.Order());
        // İzlenen canlı maç, yenisi başladı diye bırakılmaz.
        Assert.Equal(maclar[4].Id, _sahne.Skor(maclar[4].Id, bilinenCanlilar: [maclar[4].Id]).Mac!.Id);
    }

    [Fact]
    public void Skor_GosterilenMacBitinceSonucuDurur_YeniMacCanliyaGecinceOnaGecer()
    {
        var maclar = Lig();
        _canli.CanliBaslat(maclar[2].Id);
        _canli.CanliBaslat(maclar[3].Id);
        int[] bilinen = [maclar[2].Id, maclar[3].Id];
        _maclar.SonucGir(maclar[2].Id, 2, 1);

        // Öteki maç zaten canlıydı: salon önce sonucu görür, sunan kişi isterse ötekine geçer.
        var bitti = _sahne.Skor(maclar[2].Id, bilinen);
        Assert.Equal(maclar[2].Id, bitti.Mac!.Id);
        Assert.Equal([maclar[3].Id, maclar[2].Id], bitti.Secenekler);

        _canli.CanliBaslat(maclar[4].Id);
        Assert.Equal(maclar[4].Id, _sahne.Skor(maclar[2].Id, bilinen).Mac!.Id);
    }

    [Fact]
    public void Skor_AcikcaIstenenMacBaskaCanliVarkenDeGelir()
    {
        var maclar = Lig();
        _canli.CanliBaslat(maclar[1].Id);

        var sahne = _sahne.Skor(maclar[0].Id);

        Assert.Equal(maclar[0].Id, sahne.Mac!.Id);
        Assert.Equal([maclar[1].Id, maclar[0].Id], sahne.Secenekler);
    }

    [Fact]
    public void Skor_IstenenMacListedeYoksaBasaEklenir()
    {
        var maclar = Lig();

        var sahne = _sahne.Skor(maclar[3].Id);

        Assert.Equal(maclar[3].Id, sahne.Mac!.Id);
        Assert.Equal([maclar[3].Id, maclar[0].Id], sahne.Secenekler);
    }

    [Fact]
    public void Skor_OylariVeMvpninDegerleriniVerir()
    {
        var mac = Lig()[0];
        var taraftar = new TaraftarServisi();
        taraftar.KazananOyu(mac.Id, "telefon-0001", mac.Takim1Id);
        taraftar.KazananOyu(mac.Id, "telefon-0002", mac.Takim1Id);
        taraftar.KazananOyu(mac.Id, "telefon-0003", mac.Takim2Id);
        Assert.Equal(new TaraftarTahmini(2, 1), _sahne.Skor().Oylar);
        Assert.Null(_sahne.Skor().MvpDegerleri);

        int mvp = _maclar.Getir(mac.Id)!.Takim1.Oyuncular.First().Id;
        _maclar.SonucKaydet(mac.Id, new SonucGirisi(2, 0, mvp) { Istatistikler = [new IstatistikSatiri(mvp, 24, 10, 7)] });

        var sahne = _sahne.Skor(mac.Id);
        Assert.Equal(mvp, sahne.Mac!.MvpOyuncuId);
        Assert.Equal((24m, 10m, 7m), (sahne.MvpDegerleri!["K"], sahne.MvpDegerleri["D"], sahne.MvpDegerleri["A"]));
    }

    // Eleme ağacı

    [Fact]
    public void Agac_YalnizcaFiksturuOlanElemeTurnuvalari()
    {
        Assert.Null(_sahne.Agac().Turnuva);
        var ornek = _veritabani.OrnekKur();
        _turnuvalar.Olustur(Istek(ornek, "Bahar Ligi", TurnuvaFormati.Lig));
        var bos = _sahne.Agac();
        Assert.Null(bos.Turnuva);
        Assert.Null(bos.KayitSuren);
        Assert.Empty(bos.Secenekler);

        _turnuvalar.KayitliOlustur(Istek(ornek, "Yaz Kupası"));
        Assert.Null(_sahne.Agac().Turnuva);
        Assert.Equal("Yaz Kupası", _sahne.Agac().KayitSuren);

        var kupa = _turnuvalar.Olustur(Istek(ornek, "Kış Kupası"));
        var sahne = _sahne.Agac();
        Assert.Equal(kupa.Id, sahne.Turnuva!.Id);
        Assert.Equal(4, sahne.Turnuva.Katilimcilar.Count);
        Assert.All(sahne.Turnuva.Maclar, m => Assert.NotNull(m.Takim1));
        Assert.Equal([kupa.Id], sahne.Secenekler);
    }

    [Fact]
    public void Agac_CanliOlan_SonraSuren_SonraBitenGelir_SecimKorunur()
    {
        var ornek = _veritabani.OrnekKur();
        var biten = _turnuvalar.Olustur(Istek(ornek, "Biten") with { BaslangicTarihi = new DateTime(2026, 5, 1) });
        while (_turnuvalar.DetayGetir(biten.Id)!.Maclar.FirstOrDefault(m => m.Durum == MacDurumu.Planlandi) is { } mac)
            _maclar.SonucGir(mac.Id, 2, 0);
        var eski = _turnuvalar.Olustur(Istek(ornek, "Eski") with { BaslangicTarihi = new DateTime(2026, 2, 1) });
        var yeni = _turnuvalar.Olustur(Istek(ornek, "Yeni") with { BaslangicTarihi = new DateTime(2026, 3, 1) });

        Assert.Equal([yeni.Id, eski.Id, biten.Id], _sahne.Agac().Secenekler);
        Assert.Equal(yeni.Id, _sahne.Agac().Turnuva!.Id);
        Assert.Equal(biten.Id, _sahne.Agac(biten.Id).Turnuva!.Id);

        _canli.CanliBaslat(eski.Maclar.First().Id);
        Assert.Equal(eski.Id, _sahne.Agac().Turnuva!.Id);

        _turnuvalar.Sil(biten.Id);
        Assert.Equal(eski.Id, _sahne.Agac(biten.Id).Turnuva!.Id); // gösterilen turnuva silindi
    }

    // Krallıklar

    [Fact]
    public void Krallik_OynanmisMacYoksaBostur()
    {
        Lig();

        var sahne = _sahne.Krallik();

        Assert.Null(sahne.Tablo);
        Assert.Empty(sahne.Secenekler);
    }

    [Fact]
    public void Krallik_VerisiOlmayanTabloAtlanir_SecimKorunur()
    {
        var mac = Lig()[0];
        _maclar.SonucGir(mac.Id, 2, 0);
        // Yalnızca skor girildi: kill, asist, K/D ve MVP tabloları boş, harita oranı dolu.
        Assert.Equal([KrallikTuru.HaritaKodu], _sahne.Krallik().Secenekler.Select(t => t.Tur.Kod));

        int oyuncu = _maclar.Getir(mac.Id)!.Takim1.Oyuncular.First().Id;
        _maclar.SonucKaydet(mac.Id, new SonucGirisi(2, 0, oyuncu) { Istatistikler = [new IstatistikSatiri(oyuncu, 20, 10, 5)] });
        var dolu = _sahne.Krallik();
        Assert.Equal(new EsporBransi().Kralliklar.Select(k => k.Kod), dolu.Secenekler.Select(t => t.Tur.Kod));
        Assert.Equal(dolu.Secenekler[0], dolu.Tablo);

        int oyun = dolu.Tablo!.Oyun.Id;
        Assert.Equal(KrallikTuru.MvpKodu, _sahne.Krallik(oyun, KrallikTuru.MvpKodu).Tablo!.Tur.Kod);
        Assert.Equal(dolu.Tablo.Tur, _sahne.Krallik(oyun, "G").Tablo!.Tur); // o oyunda böyle bir tablo yok
        Assert.Equal(dolu.Tablo.Tur, _sahne.Krallik(oyun + 1000, "K").Tablo!.Tur); // oyun silinmiş
    }

    [Fact]
    public void Krallik_EnSonOynananOyunOneGecer()
    {
        var ornek = _veritabani.OrnekKur();
        var valorant = _turnuvalar.Olustur(Istek(ornek, "Valorant Ligi", TurnuvaFormati.Lig) with { BaslangicTarihi = new DateTime(2026, 3, 1) });
        var lol = _turnuvalar.Olustur(Istek(ornek, "LoL Ligi", TurnuvaFormati.Lig) with
        {
            OyunId = ornek.LolId,
            TakimIdleri = ornek.LolTakimIdleri,
            BaslangicTarihi = new DateTime(2026, 2, 1)
        });
        _maclar.SonucGir(lol.Maclar.First(m => m.Tur == 1).Id, 2, 0);
        _maclar.SonucGir(valorant.Maclar.First(m => m.Tur == 1).Id, 2, 0);

        var sahne = _sahne.Krallik();

        Assert.Equal([ornek.ValorantId, ornek.LolId], sahne.Secenekler.Select(t => t.Oyun.Id));
        Assert.Equal(ornek.LolId, _sahne.Krallik(ornek.LolId).Tablo!.Oyun.Id);
    }

    [Theory]
    [InlineData(3, 0, 1, 1)]
    [InlineData(3, 2, 1, 0)]
    [InlineData(3, 0, -1, 2)]
    [InlineData(1, 0, 1, 0)]
    [InlineData(3, -1, 1, 0)] // gösterilen kayıt listeden düşmüş
    [InlineData(0, -1, 1, -1)]
    public void Komsu_BasaVeSonaSarar(int adet, int sira, int yon, int beklenen) =>
        Assert.Equal(beklenen, SahneServisi.Komsu(adet, sira, yon));

    /// <summary>Dört takımlı BO3 lig; maçlar oynanma sırasıyla (tur, eşleşme) döner.</summary>
    private List<Mac> Lig() =>
        _turnuvalar.Olustur(Istek(_veritabani.OrnekKur(), "Kış Ligi", TurnuvaFormati.Lig))
            .Maclar.OrderBy(m => m.Tur).ThenBy(m => m.EslesmeNo).ToList();

    private static TurnuvaIstegi Istek(OrnekKayitlar ornek, string ad, TurnuvaFormati format = TurnuvaFormati.Eleme) => new(
        ad, ornek.ValorantId, format, new DateTime(2026, 1, 10), OdulHavuzu: 0, CiftDevreli: false,
        ornek.ValorantTakimIdleri, KuraCek: false, SeriUzunlugu: 3);
}
