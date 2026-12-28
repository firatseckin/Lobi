using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.DataAccess;
using Lobi.DataAccess.Tohumlama;
using Lobi.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Testler;

/// <summary>
/// Örnek paketler: kurallara uygunlukları, tekrar yüklenince aynı sonucu vermeleri ve kaldırılırken kullanıcının
/// kayıtlarına dokunulmaması.
/// </summary>
public sealed class OrnekPaketTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekVeriServisi _servis = new();

    public void Dispose() => _veritabani.Dispose();

    // ---- Karşılama ----

    [Fact]
    public void Hazirla_BosVeritabanindaOrnekEklemez()
    {
        var ozet = VeritabaniServisi.Hazirla();

        Assert.True(ozet.Bos);
        Assert.Equal(new VeritabaniOzeti(0, 0, 0, 0), ozet);
        Assert.True(_servis.VeritabaniBosMu());
        Assert.True(_servis.KarsilamaGerekliMi());
    }

    [Fact]
    public void BosBasla_KarsilamaBirDahaGelmez()
    {
        Assert.Empty(_servis.Yukle(OrnekPaket.Bos).Notlar);

        Assert.False(_servis.KarsilamaGerekliMi());
        Assert.True(VeritabaniServisi.Hazirla().Bos);
        Assert.False(_servis.KarsilamaGerekliMi()); // sonraki açılış
    }

    [Fact]
    public void KayitVarsa_KarsilamaGelmez()
    {
        new OyunServisi().Kaydet(new Oyun { Ad = "Satranç", Kisaltma = "SAT" });

        Assert.False(_servis.VeritabaniBosMu());
        Assert.False(_servis.KarsilamaGerekliMi());
    }

    // ---- E-spor paketi ----

    [Fact]
    public void Espor_PaketiKurallaraUygun()
    {
        var sonuc = _servis.Yukle(OrnekPaket.Espor);

        Assert.Empty(sonuc.Notlar);
        Assert.Equal((3, 24, 120), (sonuc.TurnuvaSayisi, sonuc.TakimSayisi, sonuc.OyuncuSayisi));
        Assert.Equal(new VeritabaniOzeti(3, 24, 120, 3), VeritabaniServisi.Ozet());

        Assert.All(new TakimServisi().Listele(), t =>
        {
            Assert.True(t.Ornek);
            Assert.InRange(t.Oyuncular.Count, t.Oyun.TakimBasinaOyuncu, OyuncuServisi.KadroSiniri(t.Oyun));
            Assert.All(t.Oyuncular, o => Assert.Contains(o.Rol, OyuncuServisi.RolOnerileri(t.Oyun.Kisaltma)));
            Assert.Equal(t.Oyuncular.Count, t.Oyuncular.Select(o => o.Rol).Distinct().Count());
        });

        var kupa = Assert.Single(Turnuvalar(), t => t.Durum == TurnuvaDurumu.Tamamlandi);
        Assert.IsType<ElemeTurnuvasi>(kupa);
        Assert.NotNull(MacServisi.Sampiyon(kupa));
        Assert.Equal(7, kupa.Maclar.Count);
        Assert.All(kupa.Maclar, m => Assert.True(m.Tarih < DateTime.Now));
    }

    [Fact]
    public void Espor_LiginYarisiOynanmisVeIstatistikleriTutarli()
    {
        _servis.Yukle(OrnekPaket.Espor);
        var lig = Assert.Single(Turnuvalar().OfType<LigTurnuvasi>());

        Assert.Equal((28, 16), (lig.Maclar.Count, lig.Maclar.Count(m => m.Durum == MacDurumu.Oynandi)));
        LigYarida(lig);

        using var db = _veritabani.Context();
        var satirlar = db.OyuncuMacIstatistikleri.ToList().ToLookup(i => i.MacId);
        var takimi = db.Oyuncular.ToDictionary(o => o.Id, o => o.TakimId);
        foreach (var mac in Turnuvalar().SelectMany(t => t.Maclar).Where(m => m.Durum == MacDurumu.Oynandi))
        {
            Assert.True(mac.Turnuva.SeriBittiMi(mac.Skor1!.Value, mac.Skor2!.Value));
            Assert.Equal((mac.Skor1, mac.Skor2), mac.CanliSkor);
            Assert.Equal(10, satirlar[mac.Id].Count());
            Assert.Contains(satirlar[mac.Id], s => s.OyuncuId == mac.MvpOyuncuId);

            // Bir takımın öldürmeleri ötekinin ölümleridir.
            int Topla(int takimId, Func<OyuncuMacIstatistigi, int> alan) =>
                satirlar[mac.Id].Where(s => takimi[s.OyuncuId] == takimId).Sum(alan);
            Assert.Equal(Topla(mac.Takim1Id, s => s.Deger1), Topla(mac.Takim2Id, s => s.Deger2));
            Assert.Equal(Topla(mac.Takim2Id, s => s.Deger1), Topla(mac.Takim1Id, s => s.Deger2));
        }

        OyuncuMacSayilariTutarli();
        var istatistik = new IstatistikServisi();
        foreach (string kod in new[] { "K", "A", "KD" })
            Assert.Equal(10, istatistik.Krallik(lig.OyunId, kod).Count);
        Assert.NotEmpty(istatistik.MvpKralligi(lig.OyunId));
        Assert.Equal(8, istatistik.HaritaSiralamasi(lig.OyunId).Count);
    }

    [Fact]
    public void Espor_KayitAsamasindakiElemeOnaylaninca_FiksturOlusur()
    {
        _servis.Yukle(OrnekPaket.Espor);
        var kayit = new KayitServisi();
        var turnuva = Assert.Single(kayit.KayitTurnuvalari());

        Assert.True(turnuva.Acik);
        Assert.Equal(2, turnuva.Bekleyen);
        var ozet = kayit.Ozet(turnuva.Id)!;
        Assert.Equal((6, 8), (ozet.OnayliSayisi, ozet.Kontenjan));
        Assert.Equal(new[] { false, true }, ozet.Bekleyenler.Select(b => b.Davetli));
        Assert.All(ozet.Bekleyenler, b => Assert.Equal(5, b.Kadro.Count));
        Assert.True(new KayitServisi().KayitBilgisi(ozet.KayitAnahtari!).Acik);

        foreach (var basvuru in ozet.Bekleyenler)
            kayit.Onayla(basvuru.BasvuruId);
        kayit.KayitlariKapatVeFiksturuOlustur(turnuva.Id, kuraCek: false);

        Assert.Equal(4, new TurnuvaServisi().DetayGetir(turnuva.Id)!.Maclar.Count);
    }

    // ---- Halı saha paketi ----

    [Fact]
    public void HaliSaha_GolKralligiDolu()
    {
        var sonuc = _servis.Yukle(OrnekPaket.HaliSaha);

        Assert.Empty(sonuc.Notlar);
        Assert.Equal(new VeritabaniOzeti(1, 8, 56, 2), VeritabaniServisi.Ozet());
        var oyun = Assert.Single(new OyunServisi().Listele());
        Assert.Equal((BransTuru.SahaSporu, 7), (oyun.BransTuru, oyun.TakimBasinaOyuncu));
        Assert.All(new TakimServisi().Listele(), t =>
        {
            Assert.Equal(7, t.Oyuncular.Count);
            Assert.All(t.Oyuncular, o => Assert.Contains(o.Rol, OyuncuServisi.RolOnerileri(oyun.Kisaltma)));
        });

        var lig = Assert.Single(Turnuvalar().OfType<LigTurnuvasi>());
        Assert.Equal((28, 16), (lig.Maclar.Count, lig.Maclar.Count(m => m.Durum == MacDurumu.Oynandi)));
        LigYarida(lig);
        Assert.NotNull(MacServisi.Sampiyon(Assert.Single(Turnuvalar().OfType<ElemeTurnuvasi>())));

        var oynananlar = Turnuvalar().SelectMany(t => t.Maclar).Where(m => m.Durum == MacDurumu.Oynandi).ToList();
        Assert.All(oynananlar, m =>
        {
            Assert.Equal((m.Skor1, m.Skor2), m.CanliSkor);
            Assert.All(m.Olaylar, o => Assert.True(o is { Tur: OlayTuru.Gol, OyuncuId: not null, Dakika: > 0 and <= 60 }));
            Assert.Equal(m.Olaylar.OrderBy(o => o.Id).Select(o => o.Dakika), m.Olaylar.Select(o => o.Dakika).Order());
        });

        var golKralligi = new IstatistikServisi().Krallik(oyun.Id, "G", ilk: 56);
        Assert.Equal(oynananlar.Sum(m => m.Skor1 + m.Skor2), (int)golKralligi.Sum(s => s.Deger));
        Assert.True(golKralligi[0].Deger >= 4);
        Assert.NotEmpty(new IstatistikServisi().Krallik(oyun.Id, "A"));
        Assert.NotEmpty(new IstatistikServisi().MvpKralligi(oyun.Id));
        OyuncuMacSayilariTutarli();
    }

    // ---- Ana sayfa ve oylar ----

    [Theory]
    [InlineData(OrnekPaket.Espor)]
    [InlineData(OrnekPaket.HaliSaha)]
    public void AnaSayfaCanliGorunur_VeTaraftarOylariDolu(OrnekPaket paket)
    {
        _servis.Yukle(paket);

        var pano = new PanoServisi().Getir();
        Assert.NotNull(pano.OneCikan);
        Assert.False(pano.OneCikan.Oynandi);
        Assert.Equal(DateTime.Today, pano.OneCikan.Tarih!.Value.Date);
        Assert.NotEmpty(pano.SonSonuclar);
        Assert.NotEmpty(pano.SonSampiyonlar);

        var taraftar = new TaraftarServisi();
        Assert.True(taraftar.Tahmin(pano.OneCikan.MacId).Toplam >= 10);
        var sonMac = pano.SonSonuclar[0];
        Assert.True(taraftar.Tahmin(sonMac.MacId).Toplam >= 10);
        Assert.NotNull(taraftar.Mvp(sonMac.MacId));
        Assert.Contains(taraftar.Tepkiler(sonMac.MacId).Values, adet => adet > 0);

        // Bugünkü maç gerçekten başlatılabilir.
        new CanliMacServisi().CanliBaslat(pano.OneCikan.MacId);
        Assert.True(new PanoServisi().Getir().OneCikan!.Canli);
    }

    // ---- Kaldırma ----

    [Fact]
    public void OrnekleriKaldir_YalnizOrnekVarsaVeritabaniBosalir()
    {
        _servis.Yukle(OrnekPaket.Espor);
        _servis.Yukle(OrnekPaket.HaliSaha);
        Assert.Equal(new OrnekVeriOzeti(5, 32, 176), _servis.Ozet());

        var sonuc = _servis.OrnekleriKaldir();

        Assert.Empty(sonuc.Notlar);
        Assert.Equal((5, 32, 176), (sonuc.TurnuvaSayisi, sonuc.TakimSayisi, sonuc.OyuncuSayisi));
        Assert.False(_servis.Ozet().Var);
        Assert.True(_servis.VeritabaniBosMu());
        using var db = _veritabani.Context();
        Assert.False(db.Maclar.Any() || db.MacOlaylari.Any() || db.OyuncuMacIstatistikleri.Any() || db.TaraftarOylari.Any()
            || db.TepkiSayaclari.Any() || db.Basvurular.Any() || db.TransferKayitlari.Any() || db.ErisimAnahtarlari.Any());
    }

    [Fact]
    public void OrnekleriKaldir_KullaniciVerisineDokunmaz()
    {
        _veritabani.OrnekKur(); // kullanıcının kendi Valorant ve LoL kayıtları
        var takimlar = new TakimServisi().Listele().Where(t => t.Oyun.Kisaltma == "VAL").Select(t => t.Id).ToList();
        var turnuva = LigKur("Benim Ligim", takimlar);
        new MacServisi().SonucGir(turnuva.Maclar.First().Id, 2, 1);
        string takip = new ErisimServisi().TakipAnahtari();
        string once = Dokum();

        var yuklenen = _servis.Yukle(OrnekPaket.Espor);
        _servis.Yukle(OrnekPaket.HaliSaha);
        Assert.Equal((3, 24), (yuklenen.TurnuvaSayisi, yuklenen.TakimSayisi));
        Assert.NotEqual(once, Dokum());
        _servis.OrnekleriKaldir();

        Assert.Equal(once, Dokum());
        Assert.Equal(takip, new ErisimServisi().TakipAnahtari());
    }

    [Fact]
    public void OrnekleriKaldir_KullanicininDayandigiOrneklerKalir()
    {
        _servis.Yukle(OrnekPaket.Espor);
        var takimlar = new TakimServisi().Listele();
        Takim Bul(string oyun, string ad) => takimlar.First(t => t.Oyun.Kisaltma == oyun && t.Ad == ad);

        // Örnek takıma eklenen oyuncu.
        new OyuncuServisi().Kaydet(new Oyuncu { Nick = "Benim Oyuncum", TakimId = Bul("LoL", "T2").Id });

        // Örnek takımlarla kurulan turnuva; sonucu ve istatistiği girilmiş.
        var kendiLigim = LigKur("Kendi Ligim", [Bul("CS2", "KATZ").Id, Bul("CS2", "Team Sprite").Id, Bul("CS2", "Dusk Esports").Id]);
        var mac = kendiLigim.Maclar.First();
        var oyuncu = Bul("CS2", mac.Takim1.Ad).Oyuncular.First();
        new MacServisi().SonucGir(mac.Id, 2, 0, oyuncu.Id);
        new IstatistikServisi().IstatistikGir(mac.Id, [new IstatistikSatiri(oyuncu.Id, 30, 10, 5)]);

        // Kullanıcının takımına transfer edilen örnek oyuncu ve bu takım sayesinde kalan oyun.
        new TakimServisi().Kaydet(new Takim { Ad = "Benim Takımım", Kisaltma = "BNM", OyunId = Bul("VAL", "Frantic").OyunId });
        var benimTakimim = new TakimServisi().Listele().First(t => t.Ad == "Benim Takımım");
        var toaster = new OyuncuServisi().Listele().First(o => o.Nick == "Toaster");
        toaster.TakimId = benimTakimim.Id;
        new OyuncuServisi().Kaydet(toaster);

        // Kullanıcının kaydı süren turnuvasına davet edilen örnek takım.
        var kayitli = new TurnuvaServisi().KayitliOlustur(new TurnuvaIstegi(
            "Davetli Kupa", benimTakimim.OyunId, TurnuvaFormati.Eleme, DateTime.Today, 0, false, [], false));
        string davet = new KayitServisi().TakimDavetEt(kayitli.Id, Bul("VAL", "Natus Perdere").Id);

        var sonuc = _servis.OrnekleriKaldir();

        Assert.NotEmpty(sonuc.Notlar);
        Assert.Equal(
            new[] { "Benim Takımım", "Dusk Esports", "Frantic", "KATZ", "Natus Perdere", "T2", "Team Sprite" },
            new TakimServisi().Listele().Select(t => t.Ad).Order(StringComparer.Ordinal));
        var kalanlar = new OyuncuServisi().Listele();
        Assert.Contains(kalanlar, o => o.Nick == "Benim Oyuncum");
        Assert.Equal(6, kalanlar.Count(o => o.Takim.Ad == "T2"));
        Assert.Equal("Benim Takımım", kalanlar.Single(o => o.Nick == "Toaster").Takim.Ad);
        Assert.Equal(new[] { "Davetli Kupa", "Kendi Ligim" }, Turnuvalar().Select(t => t.Ad).Order());

        var kalanMac = new MacServisi().Getir(mac.Id)!;
        Assert.Equal((2, 0, oyuncu.Id), (kalanMac.Skor1, kalanMac.Skor2, kalanMac.MvpOyuncuId));
        Assert.Equal(30, new IstatistikServisi().Krallik(kendiLigim.OyunId, "K").Single().Deger);
        Assert.Equal("Natus Perdere", new KayitServisi().DavetBilgisi(davet).TakimAdi);
        Assert.Equal("Frantic", new ProfilServisi().OyuncuProfili(toaster.Id).Kariyer[^1].Takim?.Ad);
    }

    /// <summary>Oyuncunun kullanıcı turnuvasında verisi varsa, sonradan başka bir örnek takıma geçse de silinmez.</summary>
    [Fact]
    public void OrnekleriKaldir_KullaniciTurnuvasindaVerisiOlanOyuncuKalir()
    {
        _servis.Yukle(OrnekPaket.HaliSaha);
        var takimlar = new TakimServisi().Listele().ToDictionary(t => t.Ad);
        var lig = LigKur("Kendi Ligim", [takimlar["Çaylaklar"].Id, takimlar["Beton Defans"].Id, takimlar["Halı Altı FK"].Id]);
        var mac = lig.Maclar.First(m => m.Takim1.Ad == "Çaylaklar" || m.Takim2.Ad == "Çaylaklar");
        var umut = takimlar["Çaylaklar"].Oyuncular.First(o => o.Nick == "Umut");
        var canli = new CanliMacServisi();
        canli.CanliBaslat(mac.Id);
        canli.GolEkle(mac.Id, umut.TakimId, umut.Id, null, 10);
        canli.Bitir(mac.Id, umut.Id);
        umut.TakimId = takimlar["Köşebaşı FK"].Id;
        new OyuncuServisi().Kaydet(umut);

        _servis.OrnekleriKaldir();

        Assert.Equal("Köşebaşı FK", new OyuncuServisi().Getir(umut.Id)?.Takim.Ad);
        Assert.Equal("Umut", new IstatistikServisi().Krallik(lig.OyunId, "G").Single().Nick);
        Assert.Equal(4, new TakimServisi().Listele().Count);
    }

    // ---- Demo hazırla ----

    [Fact]
    public void DemoHazirla_IkiKezAyniDurum()
    {
        Assert.Empty(_servis.DemoHazirla().Notlar);
        string ilk = DurumOzeti();

        Assert.Empty(_servis.DemoHazirla().Notlar);

        Assert.Equal(ilk, DurumOzeti());
        Assert.Equal(new VeritabaniOzeti(4, 32, 176, 5), VeritabaniServisi.Ozet());
    }

    [Fact]
    public void DemoHazirla_ProvadanSonraAyniDurumaDoner()
    {
        _servis.DemoHazirla();
        string ilk = DurumOzeti();

        // Prova: bugünkü maç oynanır, başvurular onaylanıp fikstür çekilir, kayıtlar elle değiştirilir.
        var kayit = new KayitServisi();
        var turnuva = kayit.KayitTurnuvalari().Single();
        foreach (var basvuru in kayit.Ozet(turnuva.Id)!.Bekleyenler)
            kayit.Onayla(basvuru.BasvuruId);
        kayit.KayitlariKapatVeFiksturuOlustur(turnuva.Id, kuraCek: true);
        new MacServisi().SonucGir(new PanoServisi().Getir().OneCikan!.MacId, 2, 0);
        var takim = new TakimServisi().Listele().First(t => t.Ad == "KATZ");
        takim.Ad = "KATZ Yeni";
        new TakimServisi().Kaydet(takim);
        new OyuncuServisi().Sil(takim.Oyuncular.First().Id);
        Assert.NotEqual(ilk, DurumOzeti());

        Assert.Empty(_servis.DemoHazirla().Notlar);

        Assert.Equal(ilk, DurumOzeti());
    }

    /// <summary>Provada örnek başvuruya telefondan katılan oyuncu kullanıcınındır; takımı kalır, demo yine iki başvuruyla açılır.</summary>
    [Fact]
    public void DemoHazirla_ProvadaKatilanOyuncuKalirVeBasvurularYenidenGelir()
    {
        _servis.DemoHazirla();
        var kayit = new KayitServisi();
        var turnuva = kayit.KayitTurnuvalari().Single();
        var ozet = kayit.Ozet(turnuva.Id)!;
        var gece = ozet.Bekleyenler.First(b => !b.Davetli);
        string davet;
        using (var db = _veritabani.Context())
            davet = db.ErisimAnahtarlari.First(a => a.BasvuruId == gece.BasvuruId).Anahtar;
        kayit.OyuncuKatil(davet, "Telefondan", null);
        kayit.Onayla(gece.BasvuruId);
        var yeni = kayit.BasvuruOlustur(ozet.KayitAnahtari!, new BasvuruIstegi("Sınıf Takımı", "SNF", "#112233"));
        kayit.Onayla(yeni.BasvuruId);

        var sonuc = _servis.DemoHazirla();

        Assert.NotEmpty(sonuc.Notlar);
        var takimlar = new TakimServisi().Listele();
        Assert.Contains(takimlar, t => t.Ad == "Sınıf Takımı");
        Assert.Contains(takimlar.Single(t => t.Ad == "Gece Vardiyası").Oyuncular, o => o.Nick == "Telefondan");
        var yeniTurnuva = Assert.Single(kayit.KayitTurnuvalari());
        Assert.Equal(2, yeniTurnuva.Bekleyen);
        Assert.Equal(6, kayit.Ozet(yeniTurnuva.Id)!.OnayliSayisi);
    }

    [Fact]
    public void DemoHazirla_YaridaHataOlursa_HicbirSeyDegismez()
    {
        _servis.Yukle(OrnekPaket.Espor);
        string once = Dokum();
        using (var db = _veritabani.Context())
            db.Database.ExecuteSqlRaw(
                "CREATE TRIGGER Engel BEFORE INSERT ON TaraftarOylari BEGIN SELECT RAISE(ABORT, 'deneme'); END;");

        Assert.ThrowsAny<Exception>(() => _servis.DemoHazirla());

        Assert.Equal(once, Dokum());
    }

    // ---- Kayıtlı veriyle karşılaşma ----

    [Fact]
    public void Yukle_IkinciKez_HicbirSeyEklemezVeSoyler()
    {
        _servis.Yukle(OrnekPaket.Espor);
        string once = Dokum();

        var sonuc = _servis.Yukle(OrnekPaket.Espor);

        Assert.Equal((0, 0, 0), (sonuc.TurnuvaSayisi, sonuc.TakimSayisi, sonuc.OyuncuSayisi));
        Assert.NotEmpty(sonuc.Notlar);
        Assert.Equal(once, Dokum());
    }

    [Fact]
    public void Yukle_AyniAdliOyunBaskaBranstaysa_OOyunuAtlar()
    {
        new OyunServisi().Kaydet(new Oyun { Ad = "HALI SAHA", Kisaltma = "HS", BransTuru = BransTuru.Espor });
        string once = Dokum();

        var sonuc = _servis.Yukle(OrnekPaket.HaliSaha);

        Assert.Contains("Halı Saha", Assert.Single(sonuc.Notlar));
        Assert.Equal(once, Dokum());
    }

    [Fact]
    public void Yukle_KisaltmaBaskaTakimdaysa_TakimiVeTurnuvasiniAtlar()
    {
        new OyunServisi().Kaydet(new Oyun { Ad = "Halı Saha", Kisaltma = "HS", BransTuru = BransTuru.SahaSporu, TakimBasinaOyuncu = 7 });
        int oyunId = new OyunServisi().Listele().Single().Id;
        new TakimServisi().Kaydet(new Takim { Ad = "Kabataş", Kisaltma = "KBŞ", OyunId = oyunId });

        var sonuc = _servis.Yukle(OrnekPaket.HaliSaha);

        Assert.Equal((0, 7), (sonuc.TurnuvaSayisi, sonuc.TakimSayisi));
        Assert.Contains(sonuc.Notlar, n => n.Contains("Köşebaşı FK"));
        Assert.Contains(sonuc.Notlar, n => n.Contains("Mahalle Ligi"));
    }

    /// <summary>Eski sürüm örnekleri kendisi ekliyordu; o kayıtlarda bayrak yoktur ve kullanıcının sayılır.</summary>
    [Fact]
    public void EskiVeritabani_BayraksizOrneklerleYuklenirVeBozulmaz()
    {
        using var eski = EskiVeritabani();

        Assert.False(VeritabaniServisi.Hazirla().Bos);
        Assert.False(_servis.KarsilamaGerekliMi());
        Assert.False(_servis.Ozet().Var);
        string once = Dokum(eski);
        Assert.Contains("Benim Eski Kupam", once);

        var sonuc = _servis.DemoHazirla();

        Assert.NotEmpty(sonuc.Notlar);
        var takimlar = new TakimServisi().Listele();
        Assert.Equal(takimlar.Count, takimlar.DistinctBy(t => (t.OyunId, t.Ad)).Count());
        // 24 eski, 8 halı saha ve adı sonradan değişen takımın iki oyundaki yenisi.
        Assert.Equal((4, 34), (VeritabaniServisi.Ozet().OyunSayisi, takimlar.Count));
        Assert.Equal(5, _servis.Ozet().TurnuvaSayisi); // turnuvalar kayıtlı takımlarla kurulur
        Assert.NotNull(new PanoServisi().Getir().SonSampiyonlar.FirstOrDefault());

        _servis.OrnekleriKaldir();
        Assert.Equal(once, Dokum(eski));
    }

    /// <summary>
    /// Pakette adı değişen takım eski kısaltmasını taşısaydı eski veritabanına eklenemez, kupası da kurulamazdı.
    /// </summary>
    [Fact]
    public void EskiVeritabani_AdiDegisenTakiminKupasiKaybolmaz()
    {
        using var eski = EskiVeritabani();
        VeritabaniServisi.Hazirla();

        var sonuc = _servis.Yukle(OrnekPaket.Espor);

        Assert.DoesNotContain(sonuc.Notlar, n => n.Contains("eklenmedi:"));
        Assert.Equal(3, sonuc.TurnuvaSayisi);
        var kupa = Assert.Single(Turnuvalar(), t => t.Ad == "Sihirdar Kupası");
        Assert.NotNull(MacServisi.Sampiyon(kupa));
    }

    [Fact]
    public void Espor_BilinenGercekAdlariIcermez()
    {
        string[] gercekler = ["Team Solid", "Yay", "Emperor", "Neon", "Hades", "Soft", "PROFIT"];
        var takimlar = EsporPaketi.Olustur().Oyunlar.SelectMany(o => o.Takimlar).ToList();
        var adlar = takimlar.Select(t => t.Ad).Concat(takimlar.SelectMany(t => t.Kadro).Select(o => o.Nick));

        Assert.Empty(adlar.Intersect(gercekler, StringComparer.OrdinalIgnoreCase));
    }

    // ---- Yardımcılar ----

    /// <summary>Bayraktan önceki şemada, eski sürümün örnekleriyle dolu veritabanı; henüz yükseltilmemiştir.</summary>
    private static TestVeritabani EskiVeritabani()
    {
        var eski = new TestVeritabani(migrate: false);
        using var db = eski.Context();
        db.Database.Migrate("KayitKontenjani");
        db.Database.ExecuteSqlRaw(EskiOrnekSql());
        return eski;
    }

    private static void LigYarida(LigTurnuvasi lig)
    {
        var tablo = new MacServisi().PuanDurumu(lig.Id);
        Assert.All(tablo, s => Assert.Equal(4, s.Oynanan));
        Assert.True(tablo[0].Puan > tablo[^1].Puan);

        Assert.All(lig.Maclar, m => Assert.Equal(m.Durum == MacDurumu.Oynandi, m.Tarih!.Value.Date < DateTime.Today));
        Assert.Contains(lig.Maclar, m => m.Tarih!.Value.Date == DateTime.Today);
    }

    /// <summary>Oyuncunun maç sayısı, kariyer dönemlerinden bağımsız olarak takımının oynadığı maç sayısıdır.</summary>
    private static void OyuncuMacSayilariTutarli()
    {
        var oynanan = Turnuvalar().SelectMany(t => t.Maclar).Where(m => m.Durum == MacDurumu.Oynandi)
            .SelectMany(m => new[] { m.Takim1Id, m.Takim2Id }).GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        var profil = new ProfilServisi();
        foreach (var oyuncu in new OyuncuServisi().Listele())
        {
            var p = profil.OyuncuProfili(oyuncu.Id);
            int beklenen = oynanan.GetValueOrDefault(oyuncu.TakimId);
            Assert.Equal((beklenen, beklenen), (p.Istatistik.Mac, p.IstatistikOzeti.MacSayisi));
        }
    }

    private static List<Turnuva> Turnuvalar()
    {
        var servis = new TurnuvaServisi();
        return servis.Listele().Select(t => servis.DetayGetir(t.Id)!).ToList();
    }

    private static Turnuva LigKur(string ad, IReadOnlyList<int> takimlar)
    {
        int oyunId = new TakimServisi().Getir(takimlar[0])!.OyunId;
        var turnuva = new TurnuvaServisi().Olustur(new TurnuvaIstegi(
            ad, oyunId, TurnuvaFormati.Lig, DateTime.Today, 0, CiftDevreli: false, takimlar, KuraCek: false));
        return new TurnuvaServisi().DetayGetir(turnuva.Id)!;
    }

    /// <summary>Kimliklerden ve anlık saatlerden bağımsız durum: turnuvalar, skorlar, istatistikler, oylar.</summary>
    private string DurumOzeti()
    {
        using var db = _veritabani.Context();
        var nick = db.Oyuncular.ToDictionary(o => o.Id, o => o.Nick);
        var satirlar = new List<string>
        {
            $"{db.Takimlar.Count()} takım, {db.Oyuncular.Count()} oyuncu, {db.TransferKayitlari.Count()} transfer",
            $"{db.TaraftarOylari.Count()} oy, {db.TepkiSayaclari.Sum(s => s.Adet)} tepki, {db.MacOlaylari.Count()} olay"
        };
        satirlar.AddRange(new TakimServisi().Listele().Select(t =>
            $"{t.Oyun.Ad} {t.Ad} {t.Kisaltma}: {string.Join(", ", t.Oyuncular.OrderBy(o => o.Id).Select(o => $"{o.Nick} {o.Rol}"))}"));
        var istatistikler = db.OyuncuMacIstatistikleri.ToList().ToLookup(i => i.MacId);
        foreach (var turnuva in Turnuvalar().OrderBy(t => t.Ad, StringComparer.Ordinal))
        {
            satirlar.Add($"{turnuva.Ad} {turnuva.Durum} {turnuva.BaslangicTarihi:d}, {turnuva.Katilimcilar.Count} katılımcı, "
                + $"{db.Basvurular.Count(b => b.TurnuvaId == turnuva.Id && b.Durum == BasvuruDurumu.Bekliyor)} bekleyen");
            satirlar.AddRange(turnuva.Maclar.OrderBy(m => m.Tur).ThenBy(m => m.EslesmeNo).Select(m =>
                $"  {m.Tarih:g} {m} {m.Durum} MVP {(m.MvpOyuncuId is int id ? nick[id] : "-")} "
                + $"[{string.Join(" ", m.Olaylar.OrderBy(o => o.Id).Select(o => $"{o.HaritaAdi}{o.HaritaSkor1}-{o.HaritaSkor2}/{o.Dakika}"))}] "
                + string.Join(" ", istatistikler[m.Id].OrderBy(i => i.OyuncuId).Select(i => $"{nick[i.OyuncuId]}:{i.Deger1}/{i.Deger2}/{i.Deger3}"))));
        }

        return string.Join("\n", satirlar);
    }

    /// <summary>Bütün tabloların bütün satırları, olduğu gibi: "hiçbir şey değişmedi" demek için.</summary>
    private string Dokum(TestVeritabani? veritabani = null)
    {
        using var baglanti = new SqliteConnection($"Data Source={(veritabani ?? _veritabani).Yol}");
        baglanti.Open();
        List<string> Oku(string sql)
        {
            using var komut = baglanti.CreateCommand();
            komut.CommandText = sql;
            using var okuyucu = komut.ExecuteReader();
            var satirlar = new List<string>();
            while (okuyucu.Read())
                satirlar.Add(string.Join("|", Enumerable.Range(0, okuyucu.FieldCount).Select(i => okuyucu.IsDBNull(i) ? "null" : okuyucu.GetValue(i).ToString())));
            return satirlar;
        }

        var tablolar = Oku("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name");
        return string.Join("\n", tablolar.SelectMany(t => Oku($"SELECT * FROM \"{t}\" ORDER BY 1, 2").Select(s => $"{t}: {s}")));
    }

    /// <summary>Önceki sürümün boş veritabanına eklediği 3 oyun, 24 takım, 120 oyuncu ve kullanıcının bir turnuvası.</summary>
    private static string EskiOrnekSql()
    {
        const string tarih = "'2026-12-20 12:00:00'";
        static string Yazi(string s) => $"'{s.Replace("'", "''")}'";
        var sql = new List<string>();
        int oyunId = 0, takimId = 0;
        foreach (var oyun in EsporPaketi.Olustur().Oyunlar)
        {
            oyunId++;
            sql.Add($"INSERT INTO Oyunlar (Id, Ad, Kisaltma, TakimBasinaOyuncu, OlusturmaTarihi) VALUES ({oyunId}, {Yazi(oyun.Ad)}, {Yazi(oyun.Kisaltma)}, 5, {tarih});");
            foreach (var takim in oyun.Takimlar)
            {
                takimId++;
                // Eski sürümde bu takımın adı da kısaltması da başkaydı.
                var (ad, kisaltma) = takim.Ad == "Team Limonata" ? ("Team Solid", "SLD") : (takim.Ad, takim.Kisaltma);
                sql.Add($"INSERT INTO Takimlar (Id, Ad, Kisaltma, RozetRengi, OyunId, OlusturmaTarihi) VALUES ({takimId}, {Yazi(ad)}, {Yazi(kisaltma)}, {Yazi(takim.Renk)}, {oyunId}, {tarih});");
                foreach (var oyuncu in takim.Kadro)
                    sql.Add($"INSERT INTO Oyuncular (Nick, TakimId, OlusturmaTarihi) VALUES ({Yazi(oyuncu.Nick)}, {takimId}, {tarih});");
            }
        }

        sql.Add($"""
            INSERT INTO Turnuvalar (Id, Ad, BaslangicTarihi, OdulHavuzu, Durum, OyunId, Format, CiftDevreli, GalibiyetPuani, BeraberlikPuani, OlusturmaTarihi)
            VALUES (1, 'Benim Eski Kupam', '2026-12-21 00:00:00', '0.0', 'DevamEdiyor', 1, 'Lig', 0, 3, 1, {tarih});
            INSERT INTO TurnuvaTakimlari (TurnuvaId, TakimId, Sira, KatilimTarihi) VALUES (1, 1, 1, {tarih}), (1, 2, 2, {tarih});
            INSERT INTO Maclar (Id, TurnuvaId, Takim1Id, Takim2Id, Tur, EslesmeNo, Tarih, Skor1, Skor2, Durum, OlusturmaTarihi)
            VALUES (1, 1, 1, 2, 1, 1, '2026-12-21 18:00:00', 2, 1, 'Oynandi', {tarih});
            """);
        return string.Join("\n", sql);
    }
}
