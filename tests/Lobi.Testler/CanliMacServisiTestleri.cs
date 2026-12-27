using System.Collections.Concurrent;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Testler;

/// <summary>
/// Canlı maç servisi, değişiklik yayını ve eşzamanlı yazma. Örnek veride Valorant saha sporuna çevrilir
/// (gol girilir), LoL e-spor olarak kalır (harita girilir).
/// </summary>
public sealed class CanliMacServisiTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;
    private readonly CanliMacServisi _servis = new();
    private int _turnuvaSayaci;

    public CanliMacServisiTestleri()
    {
        _ornek = _veritabani.OrnekKur();
        using var db = _veritabani.Context();
        db.Oyunlar.Find(_ornek.ValorantId)!.BransTuru = BransTuru.SahaSporu;
        db.SaveChanges();
    }

    public void Dispose() => _veritabani.Dispose();

    [Fact]
    public void CanliBaslat_MaciVeTurnuvayiDevamEttirir()
    {
        var turnuva = Saha(TurnuvaFormati.Lig);
        using (var db = _veritabani.Context())
        {
            db.Turnuvalar.Find(turnuva.Id)!.Durum = TurnuvaDurumu.Hazirlaniyor;
            db.SaveChanges();
        }

        var macId = turnuva.Maclar.First().Id;
        _servis.CanliBaslat(macId);

        Assert.Equal(MacDurumu.Canli, _servis.Durum(macId).Durum);
        Assert.Equal(TurnuvaDurumu.DevamEdiyor, new TurnuvaServisi().DetayGetir(turnuva.Id)!.Durum);
        Assert.Throws<DogrulamaHatasi>(() => _servis.CanliBaslat(macId));
    }

    [Fact]
    public void OlmayanMac_DogrulamaHatasi()
    {
        Assert.Throws<DogrulamaHatasi>(() => _servis.Durum(9999));
        Assert.Throws<DogrulamaHatasi>(() => _servis.CanliBaslat(9999));
        Assert.Throws<DogrulamaHatasi>(() => _servis.Bitir(9999, null));
    }

    [Fact]
    public void Harita_SeriSiniriServisUzerindenUygulanir()
    {
        var mac = CanliEsporMaci(seriUzunlugu: 3);

        _servis.HaritaEkle(mac.Id, "Harita 1", 13, 5);
        _servis.HaritaEkle(mac.Id, "Harita 2", 13, 5);
        var hata = Assert.Throws<DogrulamaHatasi>(() => _servis.HaritaEkle(mac.Id, "Harita 3", 13, 5));

        Assert.StartsWith("Seri bitti", hata.Message);
        var durum = _servis.Durum(mac.Id);
        Assert.Equal((2, 0), (durum.Skor1, durum.Skor2));
        Assert.Equal(new[] { "Harita 1", "Harita 2" }, durum.Olaylar.Select(o => o.HaritaAdi));
    }

    [Fact]
    public void Gol_OyuncuVeAsistleKaydedilir()
    {
        var mac = CanliSahaMaci();
        var oyuncular = Oyuncular(mac.Takim2Id);

        var olay = _servis.GolEkle(mac.Id, mac.Takim2Id, oyuncular[0], oyuncular[1], 17);

        Assert.NotEqual(0, olay.Id);
        var durum = _servis.Durum(mac.Id);
        Assert.Equal((0, 1), (durum.Skor1, durum.Skor2));
        var kayitli = Assert.Single(durum.Olaylar);
        Assert.Equal(oyuncular[0], kayitli.OyuncuId);
        Assert.Equal(oyuncular[1], kayitli.AsistOyuncuId);
        Assert.Equal(17, kayitli.Dakika);
        Assert.Throws<DogrulamaHatasi>(() => _servis.GolEkle(mac.Id, mac.Takim2Id, 9999, null, null));
        Assert.Throws<DogrulamaHatasi>(() => _servis.GolEkle(mac.Id, mac.Takim2Id, null, 9999, null));
    }

    [Fact]
    public void SonOlayiGeriAl_YalnizcaSonOlayiSiler()
    {
        var mac = CanliSahaMaci();
        var ilk = _servis.GolEkle(mac.Id, mac.Takim1Id, null, null, 3);
        _servis.GolEkle(mac.Id, mac.Takim2Id, null, null, 8);

        _servis.SonOlayiGeriAl(mac.Id);

        Assert.Equal(ilk.Id, Assert.Single(_servis.Durum(mac.Id).Olaylar).Id);
        _servis.SonOlayiGeriAl(mac.Id);
        Assert.Throws<DogrulamaHatasi>(() => _servis.SonOlayiGeriAl(mac.Id));
        using var db = _veritabani.Context();
        Assert.Empty(db.MacOlaylari);
    }

    [Fact]
    public void CanliIptal_OlayYoksaPlanlandiyaDondurur()
    {
        var mac = CanliSahaMaci();

        _servis.CanliIptal(mac.Id);

        Assert.Equal(MacDurumu.Planlandi, _servis.Durum(mac.Id).Durum);
        Assert.Throws<DogrulamaHatasi>(() => _servis.CanliIptal(mac.Id));
    }

    [Fact]
    public void CanliIptal_OlayVarsaReddedilir()
    {
        var mac = CanliSahaMaci();
        _servis.GolEkle(mac.Id, mac.Takim1Id, null, null, null);

        Assert.Throws<DogrulamaHatasi>(() => _servis.CanliIptal(mac.Id));

        Assert.Equal(MacDurumu.Canli, _servis.Durum(mac.Id).Durum);
    }

    [Fact]
    public void AnlikSkor_KaydedilirVeHaritaEklenince_Temizlenir()
    {
        var mac = CanliEsporMaci();

        _servis.AnlikHaritaSkoru(mac.Id, 7, 4);
        var durum = _servis.Durum(mac.Id);
        Assert.Equal((7, 4), (durum.AnlikSkor1, durum.AnlikSkor2));
        Assert.Equal((0, 0), (durum.Skor1, durum.Skor2));

        _servis.HaritaEkle(mac.Id, "Harita 1", 13, 8);
        durum = _servis.Durum(mac.Id);
        Assert.Null(durum.AnlikSkor1);
        Assert.Null(durum.AnlikSkor2);
    }

    [Fact]
    public void AnlikSkor_Bitir_Iptal_SonucGir_VeSonucSilinceTemizlenir()
    {
        var mac = CanliEsporMaci();
        _servis.AnlikHaritaSkoru(mac.Id, 1, 2);
        _servis.CanliIptal(mac.Id);
        Assert.Null(_servis.Durum(mac.Id).AnlikSkor1);

        _servis.CanliBaslat(mac.Id);
        _servis.HaritaEkle(mac.Id, "Harita 1", 13, 8);
        _servis.AnlikHaritaSkoru(mac.Id, 3, 2);
        _servis.Bitir(mac.Id, null);
        Assert.Null(_servis.Durum(mac.Id).AnlikSkor1);
        Assert.Null(_servis.Durum(mac.Id).AnlikSkor2);

        using (var db = _veritabani.Context())
            db.Database.ExecuteSqlRaw("UPDATE Maclar SET AnlikSkor1 = 5, AnlikSkor2 = 5 WHERE Id = {0}", mac.Id);
        new MacServisi().SonucuSil(mac.Id);
        Assert.Null(_servis.Durum(mac.Id).AnlikSkor1);

        // Canlı maçın sonucu masaüstünden elle girilirse de anlık skor kalmaz.
        _servis.CanliBaslat(mac.Id);
        _servis.AnlikHaritaSkoru(mac.Id, 6, 6);
        new MacServisi().SonucGir(mac.Id, 2, 1);
        Assert.Null(_servis.Durum(mac.Id).AnlikSkor1);
        Assert.Null(_servis.Durum(mac.Id).AnlikSkor2);
    }

    [Fact]
    public void AnlikSkor_GecersizDurumlarReddedilir()
    {
        var espor = CanliEsporMaci();
        Assert.Throws<DogrulamaHatasi>(() => _servis.AnlikHaritaSkoru(espor.Id, -1, 0));
        Assert.Throws<DogrulamaHatasi>(() => _servis.AnlikHaritaSkoru(espor.Id, 0, -1));
        _servis.CanliIptal(espor.Id);
        Assert.Throws<DogrulamaHatasi>(() => _servis.AnlikHaritaSkoru(espor.Id, 1, 0));

        var saha = CanliSahaMaci();
        Assert.Throws<DogrulamaHatasi>(() => _servis.AnlikHaritaSkoru(saha.Id, 1, 0));
    }

    [Fact]
    public void AnlikSkor_SeriBittiktenSonraReddedilir()
    {
        var mac = CanliEsporMaci(seriUzunlugu: 3);
        _servis.HaritaEkle(mac.Id, "Harita 1", 13, 8);
        _servis.AnlikHaritaSkoru(mac.Id, 1, 0); // Seri 1-0'da sürüyor.
        _servis.HaritaEkle(mac.Id, "Harita 2", 13, 9);

        var hata = Assert.Throws<DogrulamaHatasi>(() => _servis.AnlikHaritaSkoru(mac.Id, 1, 0));

        Assert.Contains("Seri bitti", hata.Message);
        Assert.Null(_servis.Durum(mac.Id).AnlikSkor1);
    }

    [Fact]
    public void Durum_ElleGirilenSonucuGosterir()
    {
        var macId = Saha(TurnuvaFormati.Lig).Maclar.First().Id;

        new MacServisi().SonucGir(macId, 4, 2);

        var durum = _servis.Durum(macId);
        Assert.Equal(MacDurumu.Oynandi, durum.Durum);
        Assert.Equal((4, 2), (durum.Skor1, durum.Skor2));
        Assert.Empty(durum.Olaylar);
    }

    [Fact]
    public void Bitir_ElemedeBerabereReddedilir()
    {
        var mac = CanliSahaMaci(TurnuvaFormati.Eleme);
        _servis.GolEkle(mac.Id, mac.Takim1Id, null, null, null);
        _servis.GolEkle(mac.Id, mac.Takim2Id, null, null, null);
        var surum = DegisiklikYayini.Surum;

        Assert.Throws<DogrulamaHatasi>(() => _servis.Bitir(mac.Id, null));

        Assert.Equal(surum, DegisiklikYayini.Surum);
        var durum = _servis.Durum(mac.Id);
        Assert.Equal(MacDurumu.Canli, durum.Durum);
        Assert.Equal(2, durum.Olaylar.Count);
    }

    [Fact]
    public void Bitir_OlaysizSahaMaci_SifirSifirKaydeder()
    {
        var lig = CanliSahaMaci();
        _servis.Bitir(lig.Id, null);

        var durum = _servis.Durum(lig.Id);
        Assert.Equal(MacDurumu.Oynandi, durum.Durum);
        Assert.Equal((0, 0), (durum.Skor1, durum.Skor2));

        var eleme = CanliSahaMaci(TurnuvaFormati.Eleme);
        Assert.Throws<DogrulamaHatasi>(() => _servis.Bitir(eleme.Id, null));
        Assert.Equal(MacDurumu.Canli, _servis.Durum(eleme.Id).Durum);
    }

    [Fact]
    public void Bitir_OlaysizEsporMaci_Reddedilir()
    {
        var mac = CanliEsporMaci();

        var hata = Assert.Throws<DogrulamaHatasi>(() => _servis.Bitir(mac.Id, null));

        Assert.Contains("harita", hata.Message);
        Assert.Equal(MacDurumu.Canli, _servis.Durum(mac.Id).Durum);
    }

    [Fact]
    public void Bitir_CanliOlmayanMacReddedilir()
    {
        var macId = Saha(TurnuvaFormati.Lig).Maclar.First().Id;
        Assert.Throws<DogrulamaHatasi>(() => _servis.Bitir(macId, null));

        new MacServisi().SonucGir(macId, 2, 1);
        Assert.Throws<DogrulamaHatasi>(() => _servis.Bitir(macId, null));
        Assert.Equal((2, 1), (_servis.Durum(macId).Skor1, _servis.Durum(macId).Skor2));
    }

    [Fact]
    public void Bitir_MvpKaydeder()
    {
        var mac = CanliSahaMaci();
        var mvp = Oyuncular(mac.Takim1Id)[2];
        _servis.GolEkle(mac.Id, mac.Takim1Id, null, null, null);

        _servis.Bitir(mac.Id, mvp);

        Assert.Equal(mvp, new MacServisi().Getir(mac.Id)!.MvpOyuncuId);
    }

    [Fact]
    public void Bitir_SonrakiTuruOlusturur()
    {
        var turnuva = Espor(TurnuvaFormati.Eleme);
        var yariFinaller = turnuva.Maclar.OrderBy(m => m.EslesmeNo).ToList();

        SonucOzeti Oynat(int macId)
        {
            _servis.CanliBaslat(macId);
            _servis.HaritaEkle(macId, "Harita 1", 13, 9);
            return _servis.Bitir(macId, null);
        }

        Assert.False(Oynat(yariFinaller[0].Id).YeniTurOlustu);
        Assert.Equal("Final", Oynat(yariFinaller[1].Id).YeniTurAdi);

        var final = Assert.Single(new TurnuvaServisi().DetayGetir(turnuva.Id)!.Maclar, m => m.Tur == 2);
        Assert.Equal(final.Takim1.Ad, Oynat(final.Id).Sampiyon);
        Assert.Equal(TurnuvaDurumu.Tamamlandi, new TurnuvaServisi().DetayGetir(turnuva.Id)!.Durum);
    }

    [Fact]
    public void HerYazma_SurumuArtirir()
    {
        using var dinleyici = new Dinleyici();

        void Artirmali(Action yaz, DegisiklikTuru tur = DegisiklikTuru.Genel, int? id = null)
        {
            dinleyici.Gelenler.Clear();
            var onceki = DegisiklikYayini.Surum;
            yaz();
            var degisiklik = Assert.Single(dinleyici.Gelenler);
            Assert.True(degisiklik.Surum > onceki);
            Assert.Equal(degisiklik.Surum, DegisiklikYayini.Surum);
            Assert.Equal((tur, id, false), (degisiklik.Tur, degisiklik.Id, degisiklik.Webden));
        }

        var takimlar = new TakimServisi();
        var yeni = new Takim { Ad = "Deneme", Kisaltma = "DNM", RozetRengi = "#123456", OyunId = _ornek.LolId };
        Artirmali(() => takimlar.Kaydet(yeni));
        yeni.Ad = "Deneme 2";
        Artirmali(() => takimlar.Kaydet(yeni));
        Artirmali(() => takimlar.Sil(yeni.Id));
        Artirmali(() => new OyuncuServisi().BiyografiKaydet(Oyuncular(_ornek.LolTakimIdleri[0])[0], "Merhaba"));

        Turnuva saha = null!;
        Artirmali(() => saha = Saha(TurnuvaFormati.Lig));
        var turnuvalar = new TurnuvaServisi();
        Artirmali(() => turnuvalar.BilgileriGuncelle(saha.Id, "Yeni Ad", new DateTime(2026, 2, 1), 100));

        var macId = saha.Maclar.First().Id;
        var takim1 = saha.Maclar.First().Takim1Id;
        var maclar = new MacServisi();
        Artirmali(() => maclar.TahminKaydet(macId, 1, 0, "Gerekçe"), id: null);
        Artirmali(() => maclar.TahminiSil(macId));
        Artirmali(() => _servis.CanliBaslat(macId), DegisiklikTuru.MacOlayi, macId);
        Artirmali(() => _servis.CanliIptal(macId), DegisiklikTuru.MacOlayi, macId);
        _servis.CanliBaslat(macId);
        Artirmali(() => _servis.GolEkle(macId, takim1, null, null, null), DegisiklikTuru.MacOlayi, macId);
        Artirmali(() => _servis.SonOlayiGeriAl(macId), DegisiklikTuru.MacOlayi, macId);
        Artirmali(() => _servis.Bitir(macId, null), DegisiklikTuru.Sonuc, macId);
        Artirmali(() => maclar.SonucGir(macId, 2, 1), DegisiklikTuru.Sonuc, macId);
        Artirmali(() => maclar.SonucGir(macId, 3, 1, null), DegisiklikTuru.Sonuc, macId);
        Artirmali(() => maclar.AiOzetiKaydet(macId, "Özet"));
        Artirmali(() => maclar.SonucuSil(macId), DegisiklikTuru.Sonuc, macId);

        var espor = CanliEsporMaci();
        Artirmali(() => _servis.AnlikHaritaSkoru(espor.Id, 1, 0), DegisiklikTuru.MacOlayi, espor.Id);
        Artirmali(() => _servis.HaritaEkle(espor.Id, "Harita 1", 13, 1), DegisiklikTuru.MacOlayi, espor.Id);

        Artirmali(() => turnuvalar.Sil(saha.Id));
    }

    [Fact]
    public void BasarisizYazma_BildirimYapmaz()
    {
        var mac = Saha(TurnuvaFormati.Eleme).Maclar.First();
        var takim = new TakimServisi().Getir(_ornek.LolTakimIdleri[0])!;
        takim.Ad = "Gölge";
        using var dinleyici = new Dinleyici();
        var surum = DegisiklikYayini.Surum;

        Assert.Throws<DogrulamaHatasi>(() => _servis.GolEkle(mac.Id, mac.Takim1Id, null, null, null));
        Assert.Throws<DogrulamaHatasi>(() => new MacServisi().SonucGir(mac.Id, 1, 1));
        Assert.Throws<DogrulamaHatasi>(() => new MacServisi().SonucuSil(mac.Id));
        Assert.Throws<DogrulamaHatasi>(() => new TakimServisi().Kaydet(takim));
        Assert.Throws<DogrulamaHatasi>(() => new TurnuvaServisi().Sil(9999));
        _ = _servis.Durum(mac.Id);

        Assert.Empty(dinleyici.Gelenler);
        Assert.Equal(surum, DegisiklikYayini.Surum);
    }

    [Fact]
    public void HataliDinleyici_YazmayiBozmaz()
    {
        var mac = CanliSahaMaci();
        Action<Degisiklik> hatali = _ => throw new InvalidOperationException("dinleyici hatası");
        DegisiklikYayini.Degisti += hatali;
        try
        {
            using var sonraki = new Dinleyici();

            _servis.GolEkle(mac.Id, mac.Takim1Id, null, null, null);

            Assert.Single(sonraki.Gelenler);
            Assert.Single(_servis.Durum(mac.Id).Olaylar);
        }
        finally
        {
            DegisiklikYayini.Degisti -= hatali;
        }
    }

    [Fact]
    public async Task WebdenKapsami_YalnizcaKapsamdakiYazmalariIsaretler()
    {
        using var dinleyici = new Dinleyici();

        using (DegisiklikYayini.WebdenKapsami())
        {
            using (DegisiklikYayini.WebdenKapsami())
            {
            }

            await Task.Yield();
            await Task.Run(() => DegisiklikYayini.Bildir(DegisiklikTuru.Oy, 7));
        }

        DegisiklikYayini.Bildir();

        Assert.Equal(new[] { true, false }, dinleyici.Gelenler.Select(d => d.Webden));
        Assert.Equal((DegisiklikTuru.Oy, 7), (dinleyici.Gelenler[0].Tur, dinleyici.Gelenler[0].Id));
    }

    [Fact]
    public void Baglanti_10SaniyeBekler()
    {
        using var db = _veritabani.Context();

        Assert.Equal(10, ((SqliteConnection)db.Database.GetDbConnection()).DefaultTimeout);
    }

    [Fact]
    public void Hazirla_WalModunuAcar()
    {
        SqliteConnection.ClearAllPools();
        Assert.Equal("delete", GunlukModu("PRAGMA journal_mode = DELETE;"));

        VeritabaniServisi.Hazirla();

        Assert.Equal("wal", GunlukModu("PRAGMA journal_mode;"));
    }

    [Fact]
    public async Task KilitliVeritabani_YazmaBekleyipTamamlanir()
    {
        var mac = CanliSahaMaci();
        using var baglanti = new SqliteConnection($"Data Source={_veritabani.Yol}");
        baglanti.Open();
        var kilit = baglanti.BeginTransaction(); // BEGIN IMMEDIATE: yazma kilidi hemen alınır.

        var yazan = Task.Run(() => _servis.GolEkle(mac.Id, mac.Takim1Id, null, null, null));
        await Task.Delay(1000);
        Assert.False(yazan.IsCompleted);
        kilit.Commit();

        await yazan.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void EsZamanliYazma_KilitHatasiYok()
    {
        var mac = CanliSahaMaci();
        var takim = new TakimServisi().Getir(_ornek.LolTakimIdleri[0])!;
        takim.Ad = "Çınar Spor";

        var isler = new List<Action> { () => new TakimServisi().Kaydet(takim) };
        for (int i = 0; i < 20; i++)
        {
            int sira = i;
            isler.Add(() => _servis.GolEkle(mac.Id, mac.Takim1Id, null, null, sira));
            isler.Add(() =>
            {
                using var db = _veritabani.Context();
                db.TaraftarOylari.Add(new TaraftarOyu
                {
                    MacId = mac.Id,
                    CihazKimligi = $"telefon-{sira}",
                    Tur = OyTuru.Kazanan,
                    TakimId = mac.Takim1Id
                });
                db.SaveChanges();
            });
        }

        Assert.Empty(AyniAndaCalistir(isler));

        var durum = _servis.Durum(mac.Id);
        Assert.Equal(20, durum.Olaylar.Count);
        Assert.Equal(20, durum.Skor1);
        using var kontrol = _veritabani.Context();
        Assert.Equal(20, kontrol.TaraftarOylari.Count());
        Assert.Equal("Çınar Spor", kontrol.Takimlar.Find(takim.Id)!.Ad);
    }

    [Fact]
    public void EsZamanliHarita_SeriSiniriAsilmaz()
    {
        var mac = CanliEsporMaci(seriUzunlugu: 3);
        var isler = Enumerable.Range(1, 12)
            .Select(i => (Action)(() => _servis.HaritaEkle(mac.Id, $"Harita {i}", 13, 5)))
            .ToList();

        var hatalar = AyniAndaCalistir(isler);

        Assert.Equal(10, hatalar.Count);
        Assert.All(hatalar, h => Assert.StartsWith("Seri bitti", Assert.IsType<DogrulamaHatasi>(h).Message));
        Assert.Equal(2, _servis.Durum(mac.Id).Olaylar.Count);
    }

    [Fact]
    public void EsZamanliOyuncuKaydi_KadroSiniriAsilmaz()
    {
        var takimId = _ornek.LolTakimIdleri[0];
        var isler = Enumerable.Range(1, 10)
            .Select(i => (Action)(() => new OyuncuServisi().Kaydet(new Oyuncu { Nick = $"Yedek{i}", TakimId = takimId })))
            .ToList();

        var hatalar = AyniAndaCalistir(isler);

        Assert.Equal(8, hatalar.Count);
        Assert.All(hatalar, h => Assert.IsType<DogrulamaHatasi>(h));
        Assert.Equal(7, Oyuncular(takimId).Count);
    }

    [Fact]
    public void EsZamanliSonuc_SonrakiTurBirKezOlusur()
    {
        for (int tekrar = 0; tekrar < 5; tekrar++)
        {
            var turnuva = Espor(TurnuvaFormati.Eleme);
            var isler = turnuva.Maclar
                .Select(m => (Action)(() => new MacServisi().SonucGir(m.Id, 2, 0)))
                .ToList();

            Assert.Empty(AyniAndaCalistir(isler));

            Assert.Single(new TurnuvaServisi().DetayGetir(turnuva.Id)!.Maclar, m => m.Tur == 2);
        }
    }

    /// <summary>İşleri ayrı iş parçacıklarında aynı anda başlatır ve fırlatılan hataları döndürür.</summary>
    private static List<Exception> AyniAndaCalistir(IReadOnlyList<Action> isler)
    {
        var hatalar = new ConcurrentQueue<Exception>();
        using var baslangic = new Barrier(isler.Count);
        var parcaciklar = isler.Select(isi => new Thread(() =>
        {
            baslangic.SignalAndWait();
            try
            {
                isi();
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

    private string GunlukModu(string komutMetni)
    {
        using var baglanti = new SqliteConnection($"Data Source={_veritabani.Yol};Pooling=False");
        baglanti.Open();
        using var komut = baglanti.CreateCommand();
        komut.CommandText = komutMetni;
        return (string)komut.ExecuteScalar()!;
    }

    private Mac CanliSahaMaci(TurnuvaFormati format = TurnuvaFormati.Lig)
    {
        var mac = Saha(format).Maclar.First();
        _servis.CanliBaslat(mac.Id);
        return mac;
    }

    private Mac CanliEsporMaci(int? seriUzunlugu = null)
    {
        var turnuva = Espor(TurnuvaFormati.Lig);
        using (var db = _veritabani.Context())
        {
            db.Turnuvalar.Find(turnuva.Id)!.SeriUzunlugu = seriUzunlugu;
            db.SaveChanges();
        }

        var mac = turnuva.Maclar.First();
        _servis.CanliBaslat(mac.Id);
        return mac;
    }

    private Turnuva Saha(TurnuvaFormati format) =>
        TurnuvaOlustur(format, _ornek.ValorantId, _ornek.ValorantTakimIdleri);

    private Turnuva Espor(TurnuvaFormati format) =>
        TurnuvaOlustur(format, _ornek.LolId, _ornek.LolTakimIdleri);

    private Turnuva TurnuvaOlustur(TurnuvaFormati format, int oyunId, IReadOnlyList<int> takimIdleri) =>
        new TurnuvaServisi().Olustur(new TurnuvaIstegi(
            $"Deneme Kupası {++_turnuvaSayaci}",
            oyunId,
            format,
            new DateTime(2026, 1, 10),
            OdulHavuzu: 0,
            CiftDevreli: false,
            takimIdleri,
            KuraCek: false));

    private List<int> Oyuncular(int takimId)
    {
        using var db = _veritabani.Context();
        return db.Oyuncular.Where(o => o.TakimId == takimId).OrderBy(o => o.Id).Select(o => o.Id).ToList();
    }

    /// <summary>Test boyunca yayınlanan değişiklikleri toplar.</summary>
    private sealed class Dinleyici : IDisposable
    {
        public Dinleyici() => DegisiklikYayini.Degisti += Al;

        public List<Degisiklik> Gelenler { get; } = new();

        public void Dispose() => DegisiklikYayini.Degisti -= Al;

        private void Al(Degisiklik degisiklik)
        {
            lock (Gelenler)
                Gelenler.Add(degisiklik);
        }
    }
}
