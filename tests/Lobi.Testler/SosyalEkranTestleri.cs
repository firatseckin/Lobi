using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.Testler;

/// <summary>
/// Sosyal masaüstü ekranlarının kullandığı servisler: başvuru özeti, takımı turnuvadan çıkarma, web bildirimleri,
/// hazır mesajlar, duyuru önerileri, oyunun branşı ve canlı panelin beklenen olay sayısı.
/// </summary>
public sealed class SosyalEkranTestleri : IDisposable
{
    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;
    private readonly KayitServisi _kayit = new();
    private readonly TurnuvaServisi _turnuvalar = new();
    private readonly CanliMacServisi _canli = new();
    private int _sayac;

    public SosyalEkranTestleri() => _ornek = _veritabani.OrnekKur();

    public void Dispose() => _veritabani.Dispose();

    // Takımı turnuvadan çıkarma

    [Fact]
    public void TakimiCikar_YeriBosaltir_TakimiSilmez_SirayiKapatir()
    {
        var turnuva = KayitliTurnuva(kontenjan: 4);
        string kayit = _kayit.KayitlariAc(turnuva.Id);
        var basvurular = Enumerable.Range(1, 4).Select(i => Basvur(kayit, $"Takım {i}", $"T{i}")).ToList();
        basvurular.ForEach(_kayit.Onayla);
        int ikinci = Katilimcilar(turnuva.Id)[1].TakimId;

        _kayit.TakimiCikar(turnuva.Id, ikinci);

        var kalanlar = Katilimcilar(turnuva.Id);
        Assert.Equal([1, 2, 3], kalanlar.Select(k => k.Sira));
        Assert.DoesNotContain(kalanlar, k => k.TakimId == ikinci);
        Assert.NotNull(new TakimServisi().Getir(ikinci));
        Assert.Equal(BasvuruDurumu.Reddedildi, _kayit.Basvurular(turnuva.Id).Single(b => b.Id == basvurular[1]).Durum);

        // Boşalan yere başka takım onaylanabilir, çıkarılan takım yeniden davet edilebilir.
        _kayit.Onayla(Basvur(kayit, "Takım 5", "T5"));
        Assert.Equal(4, Katilimcilar(turnuva.Id).Count);
        Assert.NotEmpty(_kayit.TakimDavetEt(turnuva.Id, ikinci));
    }

    [Fact]
    public void TakimiCikar_BesTakimdaTakilanElemeyiKapatilabilirYapar()
    {
        var turnuva = KayitliTurnuva(kontenjan: 8);
        string kayit = _kayit.KayitlariAc(turnuva.Id);
        for (int i = 1; i <= 5; i++)
            _kayit.Onayla(Basvur(kayit, $"Takım {i}", $"T{i}"));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.KayitlariKapatVeFiksturuOlustur(turnuva.Id, kuraCek: false));

        _kayit.TakimiCikar(turnuva.Id, Katilimcilar(turnuva.Id)[4].TakimId);
        _kayit.KayitlariKapatVeFiksturuOlustur(turnuva.Id, kuraCek: false);

        Assert.Equal(2, _turnuvalar.DetayGetir(turnuva.Id)!.Maclar.Count);
    }

    [Fact]
    public void TakimiCikar_KatilmayanTakimVeBaslamisTurnuvaReddedilir()
    {
        var turnuva = KayitliTurnuva();
        Assert.Throws<DogrulamaHatasi>(() => _kayit.TakimiCikar(turnuva.Id, _ornek.LolTakimIdleri[0]));

        var baslamis = _turnuvalar.Olustur(Istek(TurnuvaFormati.Eleme, _ornek.LolTakimIdleri));
        Assert.Throws<DogrulamaHatasi>(() => _kayit.TakimiCikar(baslamis.Id, _ornek.LolTakimIdleri[0]));
        Assert.Equal(4, Katilimcilar(baslamis.Id).Count);
    }

    // Başvurular ekranının özeti

    [Fact]
    public void Ozet_BekleyenleriVeDavetliTakiminKadrosunuVerir()
    {
        var turnuva = KayitliTurnuva(kontenjan: 8);
        Assert.Null(_kayit.Ozet(turnuva.Id)!.KayitAnahtari);
        string kayit = _kayit.KayitlariAc(turnuva.Id);

        var yeni = _kayit.BasvuruOlustur(kayit, new BasvuruIstegi("Yıldız", "YLD", "#112233"));
        _kayit.OyuncuKatil(yeni.TakimDavetAnahtari, "Kartal", "Orman");
        string davet = _kayit.TakimDavetEt(turnuva.Id, _ornek.LolTakimIdleri[0]);
        _kayit.DaveteKatil(davet);
        _kayit.OyuncuKatil(davet, "Yedek", null);
        _kayit.Reddet(Basvur(kayit, "Düşen", "DSN"));

        var ozet = _kayit.Ozet(turnuva.Id)!;

        Assert.Equal((kayit, 8, 7), (ozet.KayitAnahtari, ozet.Kontenjan, ozet.KadroSiniri));
        Assert.Equal(["Yıldız", "Çınar"], ozet.Bekleyenler.Select(b => b.TakimAdi));
        Assert.Equal([new KadroKaydi("Kartal", "Orman")], ozet.Bekleyenler[0].Kadro);
        Assert.False(ozet.Bekleyenler[0].Davetli);
        Assert.True(ozet.Bekleyenler[1].Davetli);
        Assert.Equal(6, ozet.Bekleyenler[1].Kadro.Count);
        Assert.Equal("Yedek", ozet.Bekleyenler[1].Kadro[^1].Nick);
    }

    [Theory]
    [InlineData(0, false, "0 / 8 yer dolu. 4 takım daha onaylanınca fikstür oluşturulabilir.")]
    [InlineData(4, true, "4 / 8 yer dolu. Fikstür oluşturulabilir.")]
    [InlineData(6, false, "6 / 8 yer dolu. 2 takım daha onaylanınca ya da 2 takım çıkarılınca fikstür oluşturulabilir.")]
    [InlineData(8, true, "Bütün yerler dolu (8 takım). Fikstür oluşturulabilir.")]
    public void Ozet_FiksturIcinNeEksikSoyler(int onayli, bool kapatilabilir, string metin)
    {
        var turnuva = KayitliTurnuva(kontenjan: 8);
        string kayit = _kayit.KayitlariAc(turnuva.Id);
        for (int i = 1; i <= onayli; i++)
            _kayit.Onayla(Basvur(kayit, $"Takım {i}", $"T{i}"));

        var ozet = _kayit.Ozet(turnuva.Id)!;

        Assert.Equal(kapatilabilir, ozet.Kapatilabilir);
        Assert.Equal(metin, ozet.DurumMetni);
    }

    [Fact]
    public void Ozet_FiksturOlusuncaYaDaTurnuvaSilinince_Null()
    {
        var baslamis = _turnuvalar.Olustur(Istek(TurnuvaFormati.Eleme, _ornek.LolTakimIdleri));

        Assert.Null(_kayit.Ozet(baslamis.Id));
        Assert.Null(_kayit.Ozet(9999));
    }

    [Fact]
    public void KayitTurnuvalari_YalnizcaFiksturuOlmayanlariBekleyenSayisiylaVerir()
    {
        _turnuvalar.Olustur(Istek(TurnuvaFormati.Eleme, _ornek.LolTakimIdleri));
        var kapali = KayitliTurnuva();
        var acik = KayitliTurnuva();
        string kayit = _kayit.KayitlariAc(acik.Id);
        Basvur(kayit, "Bekleyen", "BKL");
        _kayit.Reddet(Basvur(kayit, "Düşen", "DSN"));

        var liste = _kayit.KayitTurnuvalari();

        Assert.Equal([acik.Id, kapali.Id], liste.Select(t => t.Id));
        Assert.Equal((true, 1, _ornek.LolId), (liste[0].Acik, liste[0].Bekleyen, liste[0].OyunId));
        Assert.Equal((false, 0), (liste[1].Acik, liste[1].Bekleyen));
    }

    [Fact]
    public void UygunTakimSayilari_FormatinKuralindanGelir()
    {
        Assert.Equal([4, 8, 16], TurnuvaServisi.UygunTakimSayilari(TurnuvaFormati.Eleme));
        Assert.Equal(Enumerable.Range(3, 18), TurnuvaServisi.UygunTakimSayilari(TurnuvaFormati.Lig));
    }

    [Theory]
    [InlineData(TurnuvaFormati.Lig)]
    [InlineData(TurnuvaFormati.Eleme)]
    public void TakimProfili_KayittakiTurnuvadaSiraGostermez(TurnuvaFormati format)
    {
        var turnuva = KayitliTurnuva(format);
        _kayit.Onayla(Basvur(_kayit.KayitlariAc(turnuva.Id), "Yıldız", "YLD"));

        var profil = new ProfilServisi().TakimProfili(Katilimcilar(turnuva.Id)[0].TakimId);

        Assert.Equal("Kayıtlar sürüyor", Assert.Single(profil.Turnuvalar).Sonuc);
    }

    // Web bildirimleri

    [Fact]
    public void Bildirim_BasvuruVeOyuncuYalnizcaWebdenGelince()
    {
        var turnuva = KayitliTurnuva();
        string kayit = _kayit.KayitlariAc(turnuva.Id);
        var bildirimler = new BildirimServisi();

        var masaustu = Yakala(() => _kayit.BasvuruOlustur(kayit, new BasvuruIstegi("Elle", "ELL", "#000000")), webden: false);
        Assert.Null(bildirimler.Isle(masaustu));

        BasvuruSonucu? sonuc = null;
        var basvuru = Yakala(() => sonuc = _kayit.BasvuruOlustur(kayit, new BasvuruIstegi("<b>Yıldız</b>", "YLD", "#000000")));
        Assert.Equal(
            new Bildirim("Yeni başvuru", turnuva.Ad, BildirimHedefi.Basvurular, turnuva.Id), // onaysız ad yazılmaz
            bildirimler.Isle(basvuru));

        var oyuncu = Yakala(() => _kayit.OyuncuKatil(sonuc!.TakimDavetAnahtari, "Kartal", null));
        Assert.Equal(
            new Bildirim("Kadroya yeni oyuncu katıldı", turnuva.Ad, BildirimHedefi.Basvurular, turnuva.Id),
            bildirimler.Isle(oyuncu));

        string davet = _kayit.TakimDavetEt(turnuva.Id, _ornek.LolTakimIdleri[0]);
        var kabul = Yakala(() => _kayit.DaveteKatil(davet));
        Assert.Equal(
            new Bildirim("Davet kabul edildi", $"Çınar, {turnuva.Ad}", BildirimHedefi.Basvurular, turnuva.Id),
            bildirimler.Isle(kabul));

        // Bildirim işlenene kadar sonuçlandırılmış başvuru "yeni" değildir.
        _kayit.Onayla(sonuc!.BasvuruId);
        Assert.Null(bildirimler.Isle(basvuru));
    }

    [Fact]
    public void Bildirim_KayitSilindiyseYaDaIlgisizseYok()
    {
        var bildirimler = new BildirimServisi();

        Assert.Null(bildirimler.Isle(new Degisiklik(1, DegisiklikTuru.Basvuru, 9999, true)));
        Assert.Null(bildirimler.Isle(new Degisiklik(2, DegisiklikTuru.OyuncuKatildi, 9999, true)));
        Assert.Null(bildirimler.Isle(new Degisiklik(3, DegisiklikTuru.MacOlayi, 9999, true)));
        Assert.Null(bildirimler.Isle(new Degisiklik(4, DegisiklikTuru.Oy, 1, true)));
        Assert.Null(bildirimler.Isle(new Degisiklik(5, DegisiklikTuru.Genel, null, true)));
    }

    [Fact]
    public void Bildirim_HaritaYalnizcaYeniOlayda()
    {
        int mac = CanliMac(_ornek.LolId, _ornek.LolTakimIdleri, seri: 5);
        _canli.HaritaEkle(mac, "Eski", 1, 0);
        var bildirimler = new BildirimServisi();

        // Açılıştan önceki olay, anlık skor ve geri alma bildirim değildir.
        Assert.Null(bildirimler.Isle(Yakala(() => _canli.AnlikHaritaSkoru(mac, 5, 3))));
        var bildirim = bildirimler.Isle(Yakala(() => _canli.HaritaEkle(mac, "Inferno", 8, 13)));
        Assert.Equal(new Bildirim("Harita bitti", "Çınar 1 - 1 Meteor, Inferno 8-13", BildirimHedefi.Mac, mac), bildirim);
        Assert.Null(bildirimler.Isle(Yakala(() => _canli.SonOlayiGeriAl(mac))));
        Assert.Null(bildirimler.Isle(Yakala(() => _canli.AnlikHaritaSkoru(mac, 1, 0))));

        // Masaüstünden girilen olay da görülmüş sayılır; ardından gelen anlık skor onu yeni sanmaz.
        Assert.Null(bildirimler.Isle(Yakala(() => _canli.HaritaEkle(mac, "Mirage", 13, 2), webden: false)));
        Assert.Null(bildirimler.Isle(Yakala(() => _canli.AnlikHaritaSkoru(mac, 2, 0))));
    }

    [Fact]
    public void Bildirim_GolAtaniVeDakikayiYazar()
    {
        using (var db = _veritabani.Context())
        {
            db.Oyunlar.Find(_ornek.ValorantId)!.BransTuru = BransTuru.SahaSporu;
            db.SaveChanges();
        }

        int mac = CanliMac(_ornek.ValorantId, _ornek.ValorantTakimIdleri, seri: null);
        var m = new MacServisi().Getir(mac)!;
        var bildirimler = new BildirimServisi();

        var gol = Yakala(() => _canli.GolEkle(mac, m.Takim2Id, m.Takim2.Oyuncular.First().Id, null, 34));
        Assert.Equal(
            new Bildirim("Gol!", $"{m.Takim1.Ad} 0 - 1 {m.Takim2.Ad}, {m.Takim2.Oyuncular.First().Nick} (34. dk)", BildirimHedefi.Mac, mac),
            bildirimler.Isle(gol));

        var bilinmeyen = Yakala(() => _canli.GolEkle(mac, m.Takim1Id, null, null, null));
        Assert.Equal($"{m.Takim1.Ad} 1 - 1 {m.Takim2.Ad}", bildirimler.Isle(bilinmeyen)!.Metin);
    }

    // Canlı panel: beklenen olay sayısı

    [Fact]
    public void HaritaEkle_ArayaGirenHaritaVarsaIkinciKezYazmaz()
    {
        int mac = CanliMac(_ornek.LolId, _ornek.LolTakimIdleri, seri: 5);

        _canli.HaritaEkle(mac, "Inferno", 13, 8, beklenenOlaySayisi: 0);
        var hata = Assert.Throws<DogrulamaHatasi>(() => _canli.HaritaEkle(mac, "Inferno", 13, 8, beklenenOlaySayisi: 0));

        Assert.Equal(HataTuru.Cakisma, hata.Tur);
        Assert.Single(_canli.Durum(mac).Olaylar);
        _canli.HaritaEkle(mac, "Mirage", 5, 13, beklenenOlaySayisi: 1);
        _canli.HaritaEkle(mac, "Nuke", 13, 1); // hakem telefonu sayı göndermez
        Assert.Equal(3, _canli.Durum(mac).Olaylar.Count);
    }

    [Fact]
    public void AnlikSkor_OncekiHaritaninSkorunuSonrakineYazmaz()
    {
        int mac = CanliMac(_ornek.LolId, _ornek.LolTakimIdleri, seri: 5);
        _canli.HaritaEkle(mac, "Inferno", 13, 8);

        var hata = Assert.Throws<DogrulamaHatasi>(() => _canli.AnlikHaritaSkoru(mac, 12, 8, beklenenOlaySayisi: 0));

        Assert.Equal(HataTuru.Cakisma, hata.Tur);
        Assert.Null(_canli.Durum(mac).AnlikSkor1);
        _canli.AnlikHaritaSkoru(mac, 2, 1, beklenenOlaySayisi: 1);
        Assert.Equal((2, 1), (_canli.Durum(mac).AnlikSkor1, _canli.Durum(mac).AnlikSkor2));
    }

    // Oyunun branşı

    [Fact]
    public void OyununBransi_MacVerisiGirilenOyundaDegismez()
    {
        var oyunlar = new OyunServisi();
        var lol = oyunlar.Getir(_ornek.LolId)!;
        lol.BransTuru = BransTuru.SahaSporu;
        oyunlar.Kaydet(lol);
        Assert.Equal(BransTuru.SahaSporu, oyunlar.Getir(_ornek.LolId)!.BransTuru);
        lol.BransTuru = BransTuru.Espor;
        oyunlar.Kaydet(lol);

        int mac = CanliMac(_ornek.LolId, _ornek.LolTakimIdleri, seri: 3);
        lol.BransTuru = BransTuru.SahaSporu;
        var hata = Assert.Throws<DogrulamaHatasi>(() => oyunlar.Kaydet(lol));
        Assert.Equal(nameof(Oyun.BransTuru), hata.Alan);

        _canli.HaritaEkle(mac, "Inferno", 13, 8);
        Assert.Throws<DogrulamaHatasi>(() => oyunlar.Kaydet(lol));
        Assert.Equal(BransTuru.Espor, oyunlar.Getir(_ornek.LolId)!.BransTuru);

        // Branş aynı kalınca öteki bilgiler düzenlenebilir.
        lol.BransTuru = BransTuru.Espor;
        lol.Ad = "LoL";
        oyunlar.Kaydet(lol);
        Assert.Equal("LoL", oyunlar.Getir(_ornek.LolId)!.Ad);
    }

    // Duyuru ve hazır mesajlar

    [Fact]
    public void Duyuru_TurnuvaninDurumunaGoreTurVeGunOnerir()
    {
        var kayitta = KayitliTurnuva();
        Assert.Equal(DuyuruTuru.KayitAcildi, AiDuyuruServisi.OnerilenTur(_turnuvalar.DetayGetir(kayitta.Id)!));

        var eleme = _turnuvalar.Olustur(Istek(TurnuvaFormati.Eleme, _ornek.LolTakimIdleri)); // ilk maçlar 10 Ocak
        var t = _turnuvalar.DetayGetir(eleme.Id)!;
        Assert.Equal(DuyuruTuru.MacGunu, AiDuyuruServisi.OnerilenTur(t));
        Assert.Equal(new DateTime(2026, 1, 10), AiDuyuruServisi.SiradakiMacGunu(t, new DateTime(2026, 1, 5, 14, 0, 0)));
        Assert.Equal(new DateTime(2026, 1, 10), AiDuyuruServisi.SiradakiMacGunu(t, new DateTime(2026, 2, 1))); // gecikmiş maç
        Assert.Equal(new DateTime(2026, 2, 1), AiDuyuruServisi.SiradakiMacGunu(_turnuvalar.DetayGetir(kayitta.Id)!, new DateTime(2026, 2, 1)));

        var maclar = new MacServisi();
        foreach (var mac in t.Maclar)
            maclar.SonucGir(mac.Id, 2, 0);
        var final = _turnuvalar.DetayGetir(eleme.Id)!.Maclar.Single(m => m.Tur == 2);
        maclar.SonucGir(final.Id, 2, 1);
        Assert.Equal(DuyuruTuru.Sonuc, AiDuyuruServisi.OnerilenTur(_turnuvalar.DetayGetir(eleme.Id)!));
    }

    [Fact]
    public void BaglantiEkle_ElleYazilanMetniKesmedenBaglantiyiSonaKoyar()
    {
        string uzun = new('a', AiDuyuruServisi.MetinSiniri + 50);

        Assert.Equal("Merhaba\nBeyler\nhttps://ornek.test/?k=1#/kayit",
            AiDuyuruServisi.BaglantiEkle("Merhaba\r\nBeyler\r\n", " https://ornek.test/?k=1#/kayit "));
        Assert.Equal("Merhaba", AiDuyuruServisi.BaglantiEkle("Merhaba ", null));
        Assert.Equal(uzun, AiDuyuruServisi.BaglantiEkle(uzun, null));
        Assert.Equal("https://a.test", AiDuyuruServisi.BaglantiEkle("  ", "https://a.test"));
    }

    [Fact]
    public void WhatsAppBaglantisi_OzelKarakterleriKacirir()
    {
        string metin = HazirMesaj.Davet("A&B #1", "Kış Kupası") + "\nhttps://ornek.test/?k=1#/takim";

        string adres = AiDuyuruServisi.WhatsAppBaglantisi(metin);

        Assert.StartsWith("https://wa.me/?text=", adres);
        string deger = adres["https://wa.me/?text=".Length..];
        Assert.DoesNotContain(deger, c => c is '&' or '#' or '?' or ' ' or '\n');
        Assert.Equal(metin, Uri.UnescapeDataString(deger));
        Assert.Contains("A&B #1", HazirMesaj.Davet("A&B #1", "Kış Kupası"));
        Assert.Contains("Kış Kupası", HazirMesaj.Kayit("Kış Kupası"));
    }

    private Degisiklik Yakala(Action islem, bool webden = true)
    {
        var gelenler = new List<Degisiklik>();
        void Al(Degisiklik d) => gelenler.Add(d);
        DegisiklikYayini.Degisti += Al;
        try
        {
            using (webden ? DegisiklikYayini.WebdenKapsami() : null)
                islem();
        }
        finally
        {
            DegisiklikYayini.Degisti -= Al;
        }

        return Assert.Single(gelenler);
    }

    private int CanliMac(int oyunId, IReadOnlyList<int> takimlar, int? seri)
    {
        var turnuva = _turnuvalar.Olustur(Istek(TurnuvaFormati.Eleme, takimlar) with { OyunId = oyunId, SeriUzunlugu = seri });
        int mac = turnuva.Maclar.OrderBy(m => m.EslesmeNo).First().Id;
        _canli.CanliBaslat(mac);
        return mac;
    }

    private List<TurnuvaTakim> Katilimcilar(int turnuvaId) =>
        _turnuvalar.DetayGetir(turnuvaId)!.Katilimcilar.OrderBy(k => k.Sira).ToList();

    private int Basvur(string kayit, string ad, string kisaltma) =>
        _kayit.BasvuruOlustur(kayit, new BasvuruIstegi(ad, kisaltma, "#000000")).BasvuruId;

    private Turnuva KayitliTurnuva(TurnuvaFormati format = TurnuvaFormati.Eleme, int? kontenjan = null) =>
        _turnuvalar.KayitliOlustur(Istek(format, []) with { Kontenjan = kontenjan });

    private TurnuvaIstegi Istek(TurnuvaFormati format, IReadOnlyList<int> takimlar) => new(
        $"Sosyal Kupa {++_sayac}", _ornek.LolId, format, new DateTime(2026, 1, 10),
        OdulHavuzu: 0, CiftDevreli: false, takimlar, KuraCek: false);
}
