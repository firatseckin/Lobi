using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Testler;

/// <summary>Erişim anahtarları, bağlantıyla kayıt, takım daveti ve başvuru onayı.</summary>
public sealed class KayitTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;
    private readonly ErisimServisi _erisim = new();
    private readonly KayitServisi _kayit = new();
    private readonly TurnuvaServisi _turnuvalar = new();
    private readonly TakimServisi _takimlar = new();
    private int _turnuvaSayaci;

    public KayitTestleri() => _ornek = _veritabani.OrnekKur();

    public void Dispose() => _veritabani.Dispose();

    [Fact]
    public void KayitliTurnuva_FiksturuOlmadanOlusur()
    {
        var turnuva = KayitliTurnuva(kontenjan: 8, seriUzunlugu: 3);

        var kayitli = _turnuvalar.DetayGetir(turnuva.Id)!;
        Assert.Equal(TurnuvaDurumu.Hazirlaniyor, kayitli.Durum);
        Assert.Equal((3, 8), (kayitli.SeriUzunlugu!.Value, kayitli.Kontenjan!.Value));
        Assert.Empty(kayitli.Maclar);
        Assert.Empty(kayitli.Katilimcilar);
    }

    [Theory]
    [InlineData(TurnuvaFormati.Eleme, 5)]
    [InlineData(TurnuvaFormati.Eleme, 32)]
    [InlineData(TurnuvaFormati.Lig, 2)]
    public void KayitliTurnuva_FormataUymayanKontenjanReddedilir(TurnuvaFormati format, int kontenjan)
    {
        Assert.Throws<DogrulamaHatasi>(() => KayitliTurnuva(format, kontenjan));
        Assert.Empty(_turnuvalar.Listele());
    }

    [Fact]
    public void Olustur_SeriUzunlugunuKaydeder()
    {
        var turnuva = _turnuvalar.Olustur(Istek(TurnuvaFormati.Eleme, _ornek.LolTakimIdleri) with { SeriUzunlugu = 5 });

        Assert.Equal(5, _turnuvalar.DetayGetir(turnuva.Id)!.SeriUzunlugu);
    }

    [Fact]
    public void KayitKapaliyken_BasvuruReddedilir()
    {
        var turnuva = KayitliTurnuva();
        Assert.Throws<DogrulamaHatasi>(() => Basvur("uydurma-anahtar", "Yıldız", "YLD"));

        string kayit = _kayit.KayitlariAc(turnuva.Id);
        Assert.Equal(kayit, _kayit.KayitlariAc(turnuva.Id));
        _erisim.Iptal(kayit);

        Assert.Throws<DogrulamaHatasi>(() => Basvur(kayit, "Yıldız", "YLD"));
        Assert.Empty(_kayit.Basvurular(turnuva.Id));

        // Fikstürü üretilmiş turnuvada kayıt açılamaz.
        var baslamis = _turnuvalar.Olustur(Istek(TurnuvaFormati.Eleme, _ornek.LolTakimIdleri));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.KayitlariAc(baslamis.Id));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.KayitlariKapatVeFiksturuOlustur(baslamis.Id, kuraCek: false));
    }

    [Fact]
    public void Basvuru_OyuncularDavetleKatilir_KadroDolunca_Reddedilir()
    {
        var turnuva = KayitliTurnuva();
        var sonuc = Basvur(_kayit.KayitlariAc(turnuva.Id), "Yıldız", "yld");
        Assert.NotNull(_erisim.Coz(sonuc.TakimDavetAnahtari, ErisimTuru.TakimDaveti));

        for (int i = 1; i <= 7; i++)
            _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, $"oyuncu{i}", i == 1 ? "Orta" : "  ");

        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, "sekizinci", null));
        var basvuru = Assert.Single(_kayit.Basvurular(turnuva.Id));
        Assert.Equal((sonuc.BasvuruId, "Yıldız", "YLD", BasvuruDurumu.Bekliyor), (basvuru.Id, basvuru.TakimAdi, basvuru.Kisaltma, basvuru.Durum));
        Assert.Equal(7, basvuru.Oyuncular.Count);
        Assert.Equal("Orta", basvuru.Oyuncular.Single(o => o.Nick == "oyuncu1").Rol);
        Assert.Null(basvuru.Oyuncular.Single(o => o.Nick == "oyuncu2").Rol);
    }

    [Fact]
    public void Basvuru_AyniNickReddedilir()
    {
        var turnuva = KayitliTurnuva();
        var sonuc = Basvur(_kayit.KayitlariAc(turnuva.Id), "Yıldız", "YLD");
        _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, "Kartal", null);

        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, " kartal ", null));

        Assert.Single(Assert.Single(_kayit.Basvurular(turnuva.Id)).Oyuncular);
    }

    [Fact]
    public void Onay_TakimVeOyunculariOlusturur_TurnuvayaEkler()
    {
        var turnuva = KayitliTurnuva();
        var sonuc = Basvur(_kayit.KayitlariAc(turnuva.Id), "<b>Yıldız</b>", "YLD", "#112233");
        _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, "<script>x</script>", "Orman");
        _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, "Kartal", null);
        Assert.DoesNotContain(_takimlar.Listele(), t => t.Kisaltma == "YLD");

        _kayit.Onayla(sonuc.BasvuruId);

        var takim = Assert.Single(_takimlar.Listele(), t => t.Kisaltma == "YLD");
        Assert.Equal(("<b>Yıldız</b>", "#112233", _ornek.LolId), (takim.Ad, takim.RozetRengi, takim.OyunId));
        Assert.Equal(new[] { "<script>x</script>", "Kartal" }, takim.Oyuncular.OrderBy(o => o.Id).Select(o => o.Nick));
        var katilimci = Assert.Single(_turnuvalar.DetayGetir(turnuva.Id)!.Katilimcilar);
        Assert.Equal((takim.Id, 1), (katilimci.TakimId, katilimci.Sira));
        Assert.Equal(BasvuruDurumu.Onaylandi, Assert.Single(_kayit.Basvurular(turnuva.Id)).Durum);
        using (var db = _veritabani.Context())
        {
            var oyuncular = db.Oyuncular.Include(o => o.Transferler).Where(o => o.TakimId == takim.Id).ToList();
            Assert.All(oyuncular, o =>
            {
                Assert.NotNull(o.TakimaKatilmaTarihi);
                Assert.Equal(takim.Id, Assert.Single(o.Transferler).YeniTakimId);
            });
        }

        // Onaylanan başvurunun davet bağlantısı kapanır; başvuru ikinci kez sonuçlandırılamaz.
        Assert.Null(_erisim.Coz(sonuc.TakimDavetAnahtari, ErisimTuru.TakimDaveti));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, "Geç Kalan", null));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.Onayla(sonuc.BasvuruId));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.Reddet(sonuc.BasvuruId));
    }

    [Fact]
    public void Reddet_DavetBaglantisiKapanir_TakimOlusmaz()
    {
        var turnuva = KayitliTurnuva();
        var sonuc = Basvur(_kayit.KayitlariAc(turnuva.Id), "Yıldız", "YLD");

        _kayit.Reddet(sonuc.BasvuruId);

        Assert.Equal(BasvuruDurumu.Reddedildi, Assert.Single(_kayit.Basvurular(turnuva.Id)).Durum);
        Assert.Null(_erisim.Coz(sonuc.TakimDavetAnahtari, ErisimTuru.TakimDaveti));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, "Kartal", null));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.Onayla(sonuc.BasvuruId));
        Assert.DoesNotContain(_takimlar.Listele(), t => t.Kisaltma == "YLD");
    }

    [Fact]
    public void Onay_KontenjanAsilamaz()
    {
        var turnuva = KayitliTurnuva(kontenjan: 4);
        string kayit = _kayit.KayitlariAc(turnuva.Id);
        var basvurular = Enumerable.Range(1, 5).Select(i => Basvur(kayit, $"Takım {i}", $"T{i}").BasvuruId).ToList();
        basvurular.Take(4).ToList().ForEach(_kayit.Onayla);

        Assert.Throws<DogrulamaHatasi>(() => _kayit.Onayla(basvurular[4]));

        Assert.Equal(4, _turnuvalar.DetayGetir(turnuva.Id)!.Katilimcilar.Count);
        Assert.Equal(BasvuruDurumu.Bekliyor, _kayit.Basvurular(turnuva.Id).Single(b => b.Id == basvurular[4]).Durum);
        Assert.DoesNotContain(_takimlar.Listele(), t => t.Kisaltma == "T5");
    }

    [Fact]
    public void Onay_AyniAdliTakimVarsaReddedilir()
    {
        var turnuva = KayitliTurnuva();
        string kayit = _kayit.KayitlariAc(turnuva.Id);

        // Başvururken: oyunda bu ad ya da kısaltma zaten var.
        Assert.Throws<DogrulamaHatasi>(() => Basvur(kayit, "meteor", "XYZ"));
        Assert.Throws<DogrulamaHatasi>(() => Basvur(kayit, "Bambaşka", "mtr"));
        Assert.Empty(_kayit.Basvurular(turnuva.Id));

        // Onayda: başvurudan sonra aynı adla bir takım eklenmiş.
        var sonuc = Basvur(kayit, "Yıldız", "YLD");
        _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, "Kartal", null);
        _takimlar.Kaydet(new Takim { Ad = "Yıldız", Kisaltma = "YL2", OyunId = _ornek.LolId });
        int oyuncuSayisi = OyuncuSayisi();

        Assert.Throws<DogrulamaHatasi>(() => _kayit.Onayla(sonuc.BasvuruId));

        Assert.Equal(oyuncuSayisi, OyuncuSayisi());
        Assert.Empty(_turnuvalar.DetayGetir(turnuva.Id)!.Katilimcilar);
        Assert.Equal(BasvuruDurumu.Bekliyor, Assert.Single(_kayit.Basvurular(turnuva.Id)).Durum);
    }

    [Theory]
    [InlineData("Çınar")]
    [InlineData("çınar")]
    [InlineData("ÇINAR")]
    public void Basvuru_TurkceHarfliAyniTakimAdiReddedilir(string ad)
    {
        var turnuva = KayitliTurnuva();
        string kayit = _kayit.KayitlariAc(turnuva.Id);

        Assert.Throws<DogrulamaHatasi>(() => Basvur(kayit, ad, "XYZ"));

        Assert.Empty(_kayit.Basvurular(turnuva.Id));
    }

    [Theory]
    [InlineData("Çakal", "Çakal")]
    [InlineData("Çakal", "çakal")]
    [InlineData("ÇIĞ", "Çığ")]
    [InlineData("Liquid", "LIQUID")]
    public void Onay_AyniAdliIkinciBasvuruReddedilir(string birinciAd, string ikinciAd)
    {
        var turnuva = KayitliTurnuva();
        string kayit = _kayit.KayitlariAc(turnuva.Id);
        var birinci = Basvur(kayit, birinciAd, "AAA");
        var ikinci = Basvur(kayit, ikinciAd, "BBB");
        _kayit.Onayla(birinci.BasvuruId);

        Assert.Throws<DogrulamaHatasi>(() => _kayit.Onayla(ikinci.BasvuruId));

        Assert.Single(_turnuvalar.DetayGetir(turnuva.Id)!.Katilimcilar);
        Assert.Equal(5, _takimlar.Listele().Count(t => t.OyunId == _ornek.LolId));
        Assert.Equal(BasvuruDurumu.Bekliyor, _kayit.Basvurular(turnuva.Id).Single(b => b.Id == ikinci.BasvuruId).Durum);
    }

    [Theory]
    [InlineData("Çakal")]
    [InlineData("çakal")]
    public void Masaustu_TurkceHarfliAyniTakimAdiReddedilir(string ikinciAd)
    {
        YeniTakim("Çakal", "CKL");

        Assert.Throws<DogrulamaHatasi>(() => YeniTakim(ikinciAd, "CK2"));

        Assert.Equal(5, _takimlar.Listele().Count(t => t.OyunId == _ornek.LolId));
    }

    [Theory]
    [InlineData("Çınar1")]
    [InlineData("çınar1")]
    [InlineData("ÇINAR1")]
    public void TurkceHarfliAyniNickReddedilir(string nick)
    {
        // Masaüstü: takımda "Çınar1" var.
        Assert.Throws<DogrulamaHatasi>(() => new OyuncuServisi().Kaydet(new Oyuncu { Nick = nick, TakimId = Takim(0) }));

        // Telefon: davet edilen takımın kadrosu ve yeni başvurunun kadrosu.
        var turnuva = KayitliTurnuva();
        string davet = _kayit.TakimDavetEt(turnuva.Id, Takim(0));
        _kayit.DaveteKatil(davet);
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(davet, nick, null));

        string yeni = Basvur(_kayit.KayitlariAc(turnuva.Id), "Yıldız", "YLD").TakimDavetAnahtari;
        _kayit.OyuncuKatil(yeni, "Çınar1", null);
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(yeni, nick, null));

        Assert.Equal(5, _takimlar.Getir(Takim(0))!.Oyuncular.Count);
    }

    [Fact]
    public void Davet_KullanilmisAnahtarTekrarKullanilamaz()
    {
        var turnuva = KayitliTurnuva();
        string davet = _kayit.TakimDavetEt(turnuva.Id, Takim(0));
        Assert.Equal(davet, _kayit.TakimDavetEt(turnuva.Id, Takim(0)));
        // Kaptan kabul etmeden kadroya oyuncu eklenemez.
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(davet, "Kartal", null));

        _kayit.DaveteKatil(davet);

        Assert.Throws<DogrulamaHatasi>(() => _kayit.DaveteKatil(davet));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.TakimDavetEt(turnuva.Id, Takim(0)));
        Assert.Single(_kayit.Basvurular(turnuva.Id));
    }

    [Fact]
    public void Davet_IptalEdilenYaDaBaskaTurdenAnahtarReddedilir()
    {
        var turnuva = KayitliTurnuva();
        string kayit = _kayit.KayitlariAc(turnuva.Id);
        var sonuc = Basvur(kayit, "Yıldız", "YLD");
        string davet = _kayit.TakimDavetEt(turnuva.Id, Takim(0));
        _erisim.Iptal(davet);

        Assert.Throws<DogrulamaHatasi>(() => _kayit.DaveteKatil(davet));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.DaveteKatil(sonuc.TakimDavetAnahtari));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.DaveteKatil(kayit));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(kayit, "Kartal", null));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.BasvuruOlustur(sonuc.TakimDavetAnahtari, new BasvuruIstegi("Ay", "AY", "#000000")));
        Assert.Single(_kayit.Basvurular(turnuva.Id));
    }

    [Fact]
    public void Davet_KayitliTakim_KadrosuGuncellenip_OnaylaKatilir()
    {
        var turnuva = KayitliTurnuva();
        string davet = _kayit.TakimDavetEt(turnuva.Id, Takim(0));
        _kayit.DaveteKatil(davet);

        // Mevcut kadrodaki (5 kişi) nick tekrar eklenemez; 2 yedekten sonra kadro dolar.
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(davet, "çınar1", null));
        _kayit.OyuncuKatil(davet, "Yedek1", null);
        _kayit.OyuncuKatil(davet, "Yedek2", null);
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(davet, "Yedek3", null));
        Assert.Equal(5, _takimlar.Getir(Takim(0))!.Oyuncular.Count);

        var basvuru = Assert.Single(_kayit.Basvurular(turnuva.Id));
        Assert.Equal((Takim(0), "Çınar", "ÇNR"), (basvuru.MevcutTakimId!.Value, basvuru.TakimAdi, basvuru.Kisaltma));
        _kayit.Onayla(basvuru.Id);

        Assert.Equal(4, _takimlar.Listele().Count(t => t.OyunId == _ornek.LolId));
        Assert.Equal(7, _takimlar.Getir(Takim(0))!.Oyuncular.Count);
        Assert.Equal(Takim(0), Assert.Single(_turnuvalar.DetayGetir(turnuva.Id)!.Katilimcilar).TakimId);
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(davet, "Yedek4", null));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.TakimDavetEt(turnuva.Id, Takim(0)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Davet_TakimSilinirse_YeniTakimBasvurusunaDonusmez(bool silmedenOnceKabulEdildi)
    {
        var turnuva = KayitliTurnuva();
        string davet = _kayit.TakimDavetEt(turnuva.Id, Takim(0));
        if (silmedenOnceKabulEdildi)
            _kayit.DaveteKatil(davet);

        _takimlar.Sil(Takim(0));

        Assert.Throws<DogrulamaHatasi>(() => _kayit.DaveteKatil(davet));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(davet, "Kartal", null));
        if (silmedenOnceKabulEdildi)
        {
            var basvuru = Assert.Single(_kayit.Basvurular(turnuva.Id));
            Assert.Null(basvuru.MevcutTakimId);

            Assert.Throws<DogrulamaHatasi>(() => _kayit.Onayla(basvuru.Id));

            Assert.Equal(3, _takimlar.Listele().Count(t => t.OyunId == _ornek.LolId));
            Assert.Empty(_turnuvalar.DetayGetir(turnuva.Id)!.Katilimcilar);
            _kayit.Reddet(basvuru.Id);
        }
        else
        {
            Assert.Empty(_kayit.Basvurular(turnuva.Id));
        }
    }

    [Fact]
    public void Davet_TurnuvaKurallarinaUymayanTakimReddedilir()
    {
        var turnuva = KayitliTurnuva();
        Assert.Throws<DogrulamaHatasi>(() => _kayit.TakimDavetEt(turnuva.Id, _ornek.ValorantTakimIdleri[0]));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.TakimDavetEt(turnuva.Id, 9999));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.TakimDavetEt(9999, Takim(0)));

        var baslamis = _turnuvalar.Olustur(Istek(TurnuvaFormati.Eleme, _ornek.LolTakimIdleri));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.TakimDavetEt(baslamis.Id, Takim(0)));

        // Davetten sonra takımın oyunu değişirse kabul de onay da geçmez.
        string davet = _kayit.TakimDavetEt(turnuva.Id, YeniTakim("Gezgin", "GZG"));
        _kayit.DaveteKatil(davet);
        var basvuru = Assert.Single(_kayit.Basvurular(turnuva.Id));
        var takim = _takimlar.Getir(basvuru.MevcutTakimId!.Value)!;
        takim.OyunId = _ornek.ValorantId;
        _takimlar.Kaydet(takim);

        Assert.Throws<DogrulamaHatasi>(() => _kayit.Onayla(basvuru.Id));
        Assert.Empty(_turnuvalar.DetayGetir(turnuva.Id)!.Katilimcilar);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KayitKapat_FiksturUretir(bool kuraCek)
    {
        var turnuva = KayitliTurnuva(seriUzunlugu: 3);
        string kayit = _kayit.KayitlariAc(turnuva.Id);
        foreach (var takimId in _ornek.LolTakimIdleri.Take(2))
        {
            _kayit.DaveteKatil(_kayit.TakimDavetEt(turnuva.Id, takimId));
            _kayit.Onayla(_kayit.Basvurular(turnuva.Id).Single(b => b.MevcutTakimId == takimId).Id);
        }

        _kayit.Onayla(Basvur(kayit, "Yıldız", "YLD").BasvuruId);

        // 3 takımla eleme olmaz: kayıt açık kalır.
        Assert.Throws<DogrulamaHatasi>(() => _kayit.KayitlariKapatVeFiksturuOlustur(turnuva.Id, kuraCek));
        Assert.Equal(TurnuvaDurumu.Hazirlaniyor, _turnuvalar.DetayGetir(turnuva.Id)!.Durum);
        _kayit.Onayla(Basvur(kayit, "Ay", "AY").BasvuruId);
        var bekleyen = Basvur(kayit, "Geç Kalan", "GEC");
        string kullanilmayanDavet = _kayit.TakimDavetEt(turnuva.Id, Takim(2));

        _kayit.KayitlariKapatVeFiksturuOlustur(turnuva.Id, kuraCek);

        var kayitli = _turnuvalar.DetayGetir(turnuva.Id)!;
        Assert.Equal(TurnuvaDurumu.DevamEdiyor, kayitli.Durum);
        Assert.Equal(2, kayitli.Maclar.Count);
        Assert.Equal(new[] { 1, 2, 3, 4 }, kayitli.Katilimcilar.Select(k => k.Sira).Order());
        var oynayanlar = kayitli.Maclar.SelectMany(m => new[] { m.Takim1Id, m.Takim2Id }).Order();
        Assert.Equal(kayitli.Katilimcilar.Select(k => k.TakimId).Order(), oynayanlar);
        Assert.All(kayitli.Maclar, m => Assert.Equal(TurnuvaServisi.MacTarihi(kayitli, 1), m.Tarih));

        Assert.Throws<DogrulamaHatasi>(() => Basvur(kayit, "Kapıda", "KPD"));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.DaveteKatil(kullanilmayanDavet));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(bekleyen.TakimDavetAnahtari, "Kartal", null));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.Onayla(bekleyen.BasvuruId));
        Assert.Equal(BasvuruDurumu.Reddedildi, _kayit.Basvurular(turnuva.Id).Single(b => b.Id == bekleyen.BasvuruId).Durum);
        Assert.Throws<DogrulamaHatasi>(() => _kayit.KayitlariKapatVeFiksturuOlustur(turnuva.Id, kuraCek));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.KayitlariAc(turnuva.Id));
    }

    [Fact]
    public void Telefon_BosYaDaSiniriAsanMetinReddedilir()
    {
        var turnuva = KayitliTurnuva();
        string kayit = _kayit.KayitlariAc(turnuva.Id);

        var hatali = new[]
        {
            new BasvuruIstegi("   ", "YLD", "#000000"),
            new BasvuruIstegi(null!, "YLD", "#000000"),
            new BasvuruIstegi(new string('a', 51), "YLD", "#000000"),
            new BasvuruIstegi("Yıldız", "", "#000000"),
            new BasvuruIstegi("Yıldız", "UZUNKS", "#000000"),
            new BasvuruIstegi("Yıldız", "YLD", "kırmızı")
        };
        Assert.All(hatali, istek => Assert.Throws<DogrulamaHatasi>(() => _kayit.BasvuruOlustur(kayit, istek)));
        Assert.Empty(_kayit.Basvurular(turnuva.Id));

        string davet = Basvur(kayit, new string('a', 50), "YLD").TakimDavetAnahtari;
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(davet, "  ", null));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(davet, null!, null));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(davet, new string('n', 31), null));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(davet, "Kartal", new string('r', 21)));
        Assert.Empty(Assert.Single(_kayit.Basvurular(turnuva.Id)).Oyuncular);
    }

    [Fact]
    public void Coz_YanlisTurdeAnahtarNullDoner()
    {
        string takip = _erisim.TakipAnahtari();

        Assert.Null(_erisim.Coz(takip, ErisimTuru.Hakem));
        Assert.Equal(ErisimTuru.Takip, _erisim.Coz(takip, ErisimTuru.Takip)!.Tur);
        Assert.Null(_erisim.Coz(takip.ToUpperInvariant() + "x", ErisimTuru.Takip));
        Assert.Null(_erisim.Coz("", ErisimTuru.Takip));
        Assert.Null(_erisim.Coz(null!, ErisimTuru.Takip));
    }

    [Fact]
    public void TakipAnahtari_AyniKalir_YenilenenEskisiniKapatir()
    {
        string ilk = _erisim.TakipAnahtari();
        Assert.Matches("^[A-Za-z0-9_-]{22}$", ilk);
        Assert.Equal(ilk, _erisim.TakipAnahtari());

        string yeni = _erisim.TakipAnahtariniYenile();

        Assert.NotEqual(ilk, yeni);
        Assert.Null(_erisim.Coz(ilk, ErisimTuru.Takip));
        Assert.Equal(yeni, _erisim.TakipAnahtari());
    }

    [Fact]
    public void HakemAnahtari_MacaOzeldir_IptalEdilebilir()
    {
        var maclar = _turnuvalar.Olustur(Istek(TurnuvaFormati.Eleme, _ornek.LolTakimIdleri)).Maclar.ToList();

        string birinci = _erisim.HakemAnahtari(maclar[0].Id);
        Assert.Equal(birinci, _erisim.HakemAnahtari(maclar[0].Id));
        Assert.NotEqual(birinci, _erisim.HakemAnahtari(maclar[1].Id));
        Assert.Equal(maclar[0].Id, _erisim.Coz(birinci, ErisimTuru.Hakem)!.MacId);
        Assert.Throws<DogrulamaHatasi>(() => _erisim.HakemAnahtari(9999));

        _erisim.Iptal(birinci);

        Assert.Null(_erisim.Coz(birinci, ErisimTuru.Hakem));
        Assert.NotEqual(birinci, _erisim.HakemAnahtari(maclar[0].Id));
        Assert.Throws<DogrulamaHatasi>(() => _erisim.Iptal("uydurma-anahtar"));
    }

    [Fact]
    public void Yazmalar_TurunuBelirterekYayinlanir_HataliIstekYayinlanmaz()
    {
        var turnuva = KayitliTurnuva();
        string kayit = _kayit.KayitlariAc(turnuva.Id);
        var gelenler = new List<Degisiklik>();
        void Al(Degisiklik d) => gelenler.Add(d);
        DegisiklikYayini.Degisti += Al;
        BasvuruSonucu sonuc;
        try
        {
            sonuc = Basvur(kayit, "Yıldız", "YLD");
            _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, "Kartal", null);
            Assert.Throws<DogrulamaHatasi>(() => _kayit.OyuncuKatil(sonuc.TakimDavetAnahtari, "Kartal", null));
            Assert.Throws<DogrulamaHatasi>(() => Basvur(kayit, "", ""));
        }
        finally
        {
            DegisiklikYayini.Degisti -= Al;
        }

        int oyuncuId = Assert.Single(Assert.Single(_kayit.Basvurular(turnuva.Id)).Oyuncular).Id;
        Assert.Equal(
            new (DegisiklikTuru, int?)[] { (DegisiklikTuru.Basvuru, sonuc.BasvuruId), (DegisiklikTuru.OyuncuKatildi, oyuncuId) },
            gelenler.Select(d => (d.Tur, d.Id)));
    }

    private int Takim(int sira) => _ornek.LolTakimIdleri[sira];

    private TurnuvaIstegi Istek(TurnuvaFormati format, IReadOnlyList<int> takimlar) => new(
        $"Kayıt Kupası {++_turnuvaSayaci}",
        _ornek.LolId,
        format,
        new DateTime(2026, 1, 10),
        OdulHavuzu: 0,
        CiftDevreli: false,
        takimlar,
        KuraCek: false);

    private Turnuva KayitliTurnuva(TurnuvaFormati format = TurnuvaFormati.Eleme, int? kontenjan = null, int? seriUzunlugu = null) =>
        _turnuvalar.KayitliOlustur(Istek(format, Array.Empty<int>()) with { Kontenjan = kontenjan, SeriUzunlugu = seriUzunlugu });

    private BasvuruSonucu Basvur(string kayitAnahtari, string ad, string kisaltma, string renk = "#000000") =>
        _kayit.BasvuruOlustur(kayitAnahtari, new BasvuruIstegi(ad, kisaltma, renk));

    private int YeniTakim(string ad, string kisaltma)
    {
        var takim = new Takim { Ad = ad, Kisaltma = kisaltma, OyunId = _ornek.LolId };
        _takimlar.Kaydet(takim);
        return takim.Id;
    }

    private int OyuncuSayisi()
    {
        using var db = _veritabani.Context();
        return db.Oyuncular.Count();
    }
}
