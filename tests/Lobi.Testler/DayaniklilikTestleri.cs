using System.Text;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Business.YapayZeka;
using Lobi.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Testler;

/// <summary>
/// Sunumda başa gelebilecek durumlar: başvuru yağmuru, kilitli veritabanı, sürüm yükseltme, yinelenen ya da
/// görünmeyen adlar ve özet yazılırken değişen sonuç.
/// </summary>
public sealed class DayaniklilikTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;
    private readonly KayitServisi _kayit = new();
    private readonly TurnuvaServisi _turnuvalar = new();

    public DayaniklilikTestleri() => _ornek = _veritabani.OrnekKur();

    public void Dispose() => _veritabani.Dispose();

    // ---- Başvuru sınırı ----

    [Theory]
    [InlineData(4, 20)]
    [InlineData(16, 32)]
    public void Basvuru_BekleyenSiniriDolunca_Reddedilir_SonuclaninceYerAcilir(int kontenjan, int sinir)
    {
        var turnuva = KayitliTurnuva(kontenjan);
        string kayit = _kayit.KayitlariAc(turnuva.Id);
        int ilk = Basvur(kayit, 1);
        for (int i = 2; i <= sinir; i++)
            Basvur(kayit, i);

        var hata = Assert.Throws<DogrulamaHatasi>(() => Basvur(kayit, sinir + 1));

        Assert.Equal(HataTuru.Cakisma, hata.Tur);
        Assert.Contains("bekleyen başvuru", hata.Message);
        Assert.Equal(sinir, _kayit.Basvurular(turnuva.Id).Count);
        // Organizatörün davet ettiği takım bu sınıra takılmaz, başka turnuva da etkilenmez.
        _kayit.DaveteKatil(_kayit.TakimDavetEt(turnuva.Id, _ornek.LolTakimIdleri[0]));
        Basvur(_kayit.KayitlariAc(KayitliTurnuva(4).Id), 1);

        _kayit.Reddet(ilk);
        _kayit.Reddet(_kayit.Basvurular(turnuva.Id).First(b => b.Durum == BasvuruDurumu.Bekliyor).Id);
        Basvur(kayit, sinir + 1);
    }

    // ---- Kilitli veritabanı ----

    [Fact]
    public async Task MevcutAnahtarOkunurkenYazmaKilidiBeklenmez()
    {
        var erisim = new ErisimServisi();
        var mac = Lig().Maclar.First();
        string takip = erisim.TakipAnahtari(), hakem = erisim.HakemAnahtari(mac.Id);
        int turnuva = KayitliTurnuva(8).Id;
        string kayit = _kayit.KayitlariAc(turnuva);
        VeritabaniServisi.Hazirla(); // WAL: yazma sürerken okumalar beklemez
        using var baglanti = new SqliteConnection($"Data Source={_veritabani.Yol};Pooling=False");
        baglanti.Open();
        using var kilit = baglanti.BeginTransaction(deferred: false);

        var okunan = await Task.Run(() => (erisim.TakipAnahtari(), erisim.HakemAnahtari(mac.Id), _kayit.KayitlariAc(turnuva)))
            .WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal((takip, hakem, kayit), okunan);
    }

    // ---- Yükseltme yedeği ----

    [Fact]
    public void Hazirla_YukseltmedenOnceYedekAlir_WaldakiKayitlarDahil()
    {
        using var eski = new TestVeritabani(migrate: false);
        string klasor = Path.GetDirectoryName(eski.Yol)!;
        using (var db = eski.Context())
        {
            db.Database.Migrate("MacTahminleri");
            db.WalModunuAc();
        }

        // Açık kalan ikinci bağlantı kaydın -wal dosyasından ana dosyaya geçmesini engeller.
        using var acik = new SqliteConnection($"Data Source={eski.Yol};Pooling=False");
        acik.Open();
        Calistir(acik, "PRAGMA wal_autocheckpoint = 0;");
        Calistir(acik, "INSERT INTO Oyunlar (Ad, Kisaltma, TakimBasinaOyuncu, OlusturmaTarihi) VALUES ('Eski Oyun', 'ESK', 5, '2026-01-01 12:00:00');");

        VeritabaniServisi.Hazirla();

        string yedek = Assert.Single(Directory.GetFiles(klasor, "lobi-yedek-*.db"));
        using (var baglanti = new SqliteConnection($"Data Source={yedek};Pooling=False;Mode=ReadOnly"))
        {
            baglanti.Open();
            Assert.Equal("Eski Oyun", Oku(baglanti, "SELECT Ad FROM Oyunlar"));
            // Yedek yükseltilmeden önceki şemadadır.
            Assert.Equal(0L, Oku(baglanti, "SELECT COUNT(*) FROM pragma_table_info('Oyunlar') WHERE name = 'BransTuru'"));
        }

        using (var db = eski.Context())
            Assert.Equal("Eski Oyun", Assert.Single(db.Oyunlar.ToList()).Ad);
        // Güncel veritabanında yeniden yedek alınmaz.
        VeritabaniServisi.Hazirla();
        Assert.Single(Directory.GetFiles(klasor, "lobi-yedek-*.db"));
    }

    [Fact]
    public void Hazirla_YeniKurulumdaYedekAlmaz()
    {
        using var yeni = new TestVeritabani(migrate: false);

        VeritabaniServisi.Hazirla();

        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(yeni.Yol)!, "lobi-yedek-*"));
    }

    // ---- Yinelenen adlar ----

    [Theory]
    [InlineData("Şampiyonlar Ligi", "ŞAMPİYONLAR LİGİ")]
    [InlineData("Üniversite Çekişmesi", "üniversite çekişmesi")]
    [InlineData("Bahar Cup", "BAHAR CUP")]
    public void Ad_TurkceHarfliBuyukKucukYinelenemez(string ad, string ayni)
    {
        var turnuva = KayitliTurnuva(8, ad);
        Assert.Contains("zaten var", Assert.Throws<DogrulamaHatasi>(() => KayitliTurnuva(8, ayni)).Message);
        // Kendi adını başka biçimde yazmak yineleme değildir.
        _turnuvalar.BilgileriGuncelle(turnuva.Id, ayni, turnuva.BaslangicTarihi, 0);

        var oyunlar = new OyunServisi();
        var oyun = new Oyun { Ad = ad, Kisaltma = "AAA" };
        oyunlar.Kaydet(oyun);
        Assert.Contains("zaten var", Assert.Throws<DogrulamaHatasi>(() => oyunlar.Kaydet(new Oyun { Ad = ayni, Kisaltma = "BBB" })).Message);
        oyun.Ad = ayni;
        oyunlar.Kaydet(oyun);
    }

    // ---- Görünmeyen adlar ----

    [Theory]
    [InlineData("\u200B\u200B")] // sıfır genişlikli boşluk
    [InlineData("\u3164")] // Hangul dolgu harfi
    [InlineData("\u2800")] // boş Braille
    [InlineData("\u00AD\u2060\uFEFF")]
    [InlineData("\uFE0F")]
    public void Ad_YalnizcaGorunmeyenKarakterlerdenOlusamaz(string ad)
    {
        Assert.Contains("görünen", Assert.Throws<DogrulamaHatasi>(() => new Takim { Ad = ad }).Message);
        Assert.Throws<DogrulamaHatasi>(() => new Oyuncu { Nick = ad });
        Assert.Throws<DogrulamaHatasi>(() => new Basvuru { TakimAdi = ad });
        Assert.Throws<DogrulamaHatasi>(() => new BasvuruOyuncusu { Nick = ad });
    }

    [Theory]
    [InlineData("Yıldız\nOnaylandı")]
    [InlineData("Yıldız\r\nSpor")]
    [InlineData("Yıldız\u2028Spor")]
    [InlineData("Yıldız\u0085Spor")]
    public void Ad_SatirSonuIceremez(string ad)
    {
        Assert.Contains("satır", Assert.Throws<DogrulamaHatasi>(() => new Basvuru { TakimAdi = ad }).Message);
        Assert.Throws<DogrulamaHatasi>(() => new BasvuruOyuncusu { Nick = ad });
    }

    [Theory]
    [InlineData("👨‍👩‍👧 Ailesi")]
    [InlineData("❤️")]
    [InlineData("Şimşek_42")]
    [InlineData("東京")]
    public void Ad_EmojiVeBaskaAlfabelerKabulEdilir(string ad)
    {
        Assert.Equal(ad, new Takim { Ad = ad }.Ad);
        Assert.Equal(ad, new Oyuncu { Nick = $" {ad}\n" }.Nick); // baştaki ve sondaki boşluk kırpılır
    }

    // ---- AI özeti ve yazım dili ----

    [Fact]
    public async Task Spiker_OzetYazilirkenSonucDegisirseKaydetmez()
    {
        var mac = Lig().Maclar.First();
        var maclar = new MacServisi();
        maclar.SonucGir(mac.Id, 2, 0);
        var ai = new SahteAi(() => maclar.SonucGir(mac.Id, 0, 2));

        var hata = await Assert.ThrowsAsync<DogrulamaHatasi>(() => new AiSpikerServisi(ai).OzetUretAsync(mac.Id));

        Assert.Contains("sonucu değişti", hata.Message);
        Assert.Null(maclar.Getir(mac.Id)!.AiOzet);

        Assert.Equal("Özet.", await new AiSpikerServisi(new SahteAi()).OzetUretAsync(mac.Id));
        Assert.Equal("Özet.", maclar.Getir(mac.Id)!.AiOzet);
    }

    [Fact]
    public async Task AiTalimatlari_SahaSporundaEsporDemez()
    {
        using (var db = _veritabani.Context())
        {
            db.Oyunlar.Find(_ornek.ValorantId)!.BransTuru = BransTuru.SahaSporu;
            db.SaveChanges();
        }

        async Task<string[]> Talimatlar(int oyunId, IReadOnlyList<int> takimlar)
        {
            var maclar = _turnuvalar.Olustur(Istek($"Lig {oyunId}", TurnuvaFormati.Lig, oyunId, takimlar)).Maclar.ToList();
            new MacServisi().SonucGir(maclar[0].Id, 2, 0);
            var ai = new SahteAi();
            await new AiSpikerServisi(ai).OzetUretAsync(maclar[0].Id);
            string spiker = ai.Talimat!;
            ai.Yanit = "KAZANAN: BERABERE\nSKOR: 1-1\nGEREKÇE: Denk takımlar.";
            await new AiTahminServisi(ai).TahminYapAsync(maclar[1].Id);
            string tahmin = ai.Talimat!;
            await new AiTanitimServisi(ai).TanitimYazAsync(new TakimServisi().Getir(takimlar[0])!.Oyuncular.First().Id);
            string tanitim = ai.Talimat!;
            await new AiDuyuruServisi(ai).YazAsync(DuyuruTuru.Sonuc, maclar[0].TurnuvaId, null, null);
            return [spiker, tahmin, tanitim, ai.Talimat! + ai.Istem];
        }

        var saha = await Talimatlar(_ornek.ValorantId, _ornek.ValorantTakimIdleri);
        var espor = await Talimatlar(_ornek.LolId, _ornek.LolTakimIdleri);

        Assert.All(saha, t => Assert.DoesNotContain("e-spor", t, StringComparison.OrdinalIgnoreCase));
        Assert.All(saha, t => Assert.Contains("saha sporu", t, StringComparison.OrdinalIgnoreCase));
        Assert.All(saha, t => Assert.DoesNotContain("öldürme", t));
        Assert.All(espor, t => Assert.Contains("e-spor", t, StringComparison.OrdinalIgnoreCase));
    }

    // ---- Tek kopya ----

    [Fact]
    public void TekKopya_AyniVeritabanindaIkincisiAcilmaz_IlkineHaberVerir()
    {
        string yol = Path.Combine(Path.GetTempPath(), $"lobi-tek-{Guid.NewGuid():N}", "lobi.db");
        using var haber = new ManualResetEventSlim();
        using (var ilk = TekKopya.Al(yol))
        {
            Assert.NotNull(ilk);
            ilk.CagrilincaYap(haber.Set);

            Assert.Null(TekKopya.Al(yol.ToUpperInvariant())); // Windows'ta aynı dosyadır
            Assert.True(haber.Wait(TimeSpan.FromSeconds(5)), "İlk kopyaya haber gitmedi.");

            // Kendi veritabanı olan başka bir kopya (deneme klasörü) engellenmez.
            using var baska = TekKopya.Al(yol + ".baska");
            Assert.NotNull(baska);
        }

        using var sonra = TekKopya.Al(yol);
        Assert.NotNull(sonra);
    }

    // ---- Hata günlüğü ----

    [Fact]
    public void HataGunlugu_AyarlarinYaninaEkler_BuyuyunceKenaraAlir_YazamayincaHataVermez()
    {
        string yol = HataGunlugu.DosyaYolu;
        Assert.StartsWith(Path.GetTempPath(), yol); // gerçek klasöre asla yazılmaz

        Assert.True(HataGunlugu.Yaz("Arayüz", new InvalidOperationException("ilk hata")));
        Assert.True(HataGunlugu.Yaz("Arka plan", "ikinci hata"));
        string icerik = File.ReadAllText(yol);
        Assert.Contains("[Arayüz] System.InvalidOperationException: ilk hata", icerik);
        Assert.Contains("[Arka plan] ikinci hata", icerik);

        File.WriteAllText(yol, new string('x', 600_000));
        HataGunlugu.Yaz("Arayüz", "yeni dosya");
        Assert.True(new FileInfo(yol).Length < 1000);
        Assert.True(File.Exists(yol + ".eski"));

        using (File.Open(yol, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.False(HataGunlugu.Yaz("Arayüz", "kilitli"));
    }

    // ---- Yardımcılar ----

    private int Basvur(string kayit, int i) =>
        _kayit.BasvuruOlustur(kayit, new BasvuruIstegi($"Takım {i}", $"T{i}", "#112233")).BasvuruId;

    private Turnuva KayitliTurnuva(int kontenjan, string? ad = null) =>
        _turnuvalar.KayitliOlustur(Istek(ad ?? $"Kayıt {Guid.NewGuid():N}", TurnuvaFormati.Eleme, _ornek.LolId, []) with { Kontenjan = kontenjan });

    private Turnuva Lig() => _turnuvalar.Olustur(Istek("Lig", TurnuvaFormati.Lig, _ornek.LolId, _ornek.LolTakimIdleri));

    private static TurnuvaIstegi Istek(string ad, TurnuvaFormati format, int oyunId, IReadOnlyList<int> takimlar) =>
        new(ad, oyunId, format, new DateTime(2026, 1, 10), OdulHavuzu: 0, CiftDevreli: false, takimlar, KuraCek: false);

    private static void Calistir(SqliteConnection baglanti, string sql)
    {
        using var komut = baglanti.CreateCommand();
        komut.CommandText = sql;
        komut.ExecuteNonQuery();
    }

    private static object? Oku(SqliteConnection baglanti, string sql)
    {
        using var komut = baglanti.CreateCommand();
        komut.CommandText = sql;
        return komut.ExecuteScalar();
    }

    private sealed class SahteAi(Action? yazarken = null) : IYapayZekaServisi
    {
        public string SaglayiciAdi => "Sahte";

        public string Yanit { get; set; } = "Özet.";

        public string? Talimat { get; private set; }

        public string? Istem { get; private set; }

        public Task<string> MetinUretAsync(string sistemTalimati, string istem, CancellationToken iptal = default)
        {
            (Talimat, Istem) = (sistemTalimati, istem);
            yazarken?.Invoke();
            return Task.FromResult(Yanit);
        }
    }
}
