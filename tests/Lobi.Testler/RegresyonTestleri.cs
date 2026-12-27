using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.Testler;

/// <summary>Lobi 2.0 değişiklikleri başlamadan önceki davranışı koruyan testler.</summary>
public sealed class RegresyonTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;

    public RegresyonTestleri() => _ornek = _veritabani.OrnekKur();

    public void Dispose() => _veritabani.Dispose();

    [Fact]
    public void Lig_4Takim_6MacUretir()
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Lig);

        var kayitli = new TurnuvaServisi().DetayGetir(turnuva.Id)!;

        Assert.Equal(6, kayitli.Maclar.Count);
        Assert.Equal(new[] { 1, 2, 3 }, kayitli.Maclar.Select(m => m.Tur).Distinct().Order());
    }

    [Fact]
    public void Eleme_BerabereSonucReddedilir()
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Eleme);
        var macId = turnuva.Maclar.First().Id;

        Assert.Throws<DogrulamaHatasi>(() => new MacServisi().SonucGir(macId, 1, 1));
        Assert.Equal(MacDurumu.Planlandi, new MacServisi().Getir(macId)!.Durum);
    }

    [Fact]
    public void Eleme_TurBitinceSonrakiTurOlusur()
    {
        var turnuva = TurnuvaOlustur(TurnuvaFormati.Eleme);
        var yariFinaller = turnuva.Maclar.OrderBy(m => m.EslesmeNo).ToList();
        var servis = new MacServisi();

        Assert.False(servis.SonucGir(yariFinaller[0].Id, 2, 0).YeniTurOlustu);
        var ikinci = servis.SonucGir(yariFinaller[1].Id, 0, 2);

        Assert.Equal("Final", ikinci.YeniTurAdi);
        var final = Assert.Single(new TurnuvaServisi().DetayGetir(turnuva.Id)!.Maclar, m => m.Tur == 2);
        Assert.Equal(yariFinaller[0].Takim1Id, final.Takim1Id);
        Assert.Equal(yariFinaller[1].Takim2Id, final.Takim2Id);

        var sonuc = servis.SonucGir(final.Id, 2, 1);

        Assert.Equal(final.Takim1.Ad, sonuc.Sampiyon);
    }

    [Fact]
    public void LobiEndeksi_Simetrik()
    {
        const double guclu = 1184;
        const double zayif = 937;

        double toplam = LobiEndeksi.KazanmaOlasiligi(guclu, zayif) + LobiEndeksi.KazanmaOlasiligi(zayif, guclu);

        Assert.Equal(1.0, toplam, tolerance: 0.0001);
    }

    [Fact]
    public void KadroSiniri_Asilamaz()
    {
        var takimId = _ornek.ValorantTakimIdleri[0];
        var servis = new OyuncuServisi();
        servis.Kaydet(new Oyuncu { Nick = "Yedek1", TakimId = takimId });
        servis.Kaydet(new Oyuncu { Nick = "Yedek2", TakimId = takimId });

        Assert.Throws<DogrulamaHatasi>(() => servis.Kaydet(new Oyuncu { Nick = "Sekizinci", TakimId = takimId }));

        using var db = _veritabani.Context();
        Assert.Equal(7, db.Oyuncular.Count(o => o.TakimId == takimId));
    }

    /// <summary>Valorant'ın 4 örnek takımıyla, kura çekmeden turnuva oluşturur.</summary>
    private Turnuva TurnuvaOlustur(TurnuvaFormati format) =>
        new TurnuvaServisi().Olustur(new TurnuvaIstegi(
            "Deneme Kupası",
            _ornek.ValorantId,
            format,
            new DateTime(2026, 1, 10),
            OdulHavuzu: 0,
            CiftDevreli: false,
            _ornek.ValorantTakimIdleri,
            KuraCek: false));
}
