using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Business.YapayZeka;
using Lobi.Entities;
using Lobi.Web;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Testler;

/// <summary>
/// Gömülü web sunucusu: gerçek sunucu rastgele bir portta (yalnızca 127.0.0.1) açılır ve HttpClient ile
/// çağrılır. Valorant takımları saha sporu (gol), LoL takımları e-spor (harita) maçı oynar.
/// </summary>
public sealed class WebTestleri : IAsyncLifetime
{
    private const string SahteAnahtar = "AIzaSy-SAHTE-GEMINI-ANAHTARI-123456";

    private readonly TestVeritabani _veritabani = new();
    private readonly OrnekKayitlar _ornek;
    private readonly ErisimServisi _erisim = new();
    private readonly KayitServisi _kayit = new();
    private readonly TurnuvaServisi _turnuvalar = new();
    private readonly CanliMacServisi _canli = new();
    private readonly MacServisi _maclar = new();
    private readonly DurmusSaat _saat = new();
    private readonly LobiSunucusu _sunucu;
    private HttpClient _istemci = null!;
    private int _turnuvaSayaci;

    public WebTestleri()
    {
        _ornek = _veritabani.OrnekKur();
        using (var db = _veritabani.Context())
        {
            db.Oyunlar.Find(_ornek.ValorantId)!.BransTuru = BransTuru.SahaSporu;
            db.SaveChanges();
        }

        _sunucu = new LobiSunucusu(_saat);
    }

    public async Task InitializeAsync()
    {
        await _sunucu.BaslatAsync(tercihPort: 0);
        _istemci = new HttpClient { BaseAddress = new Uri(_sunucu.YerelAdres) };
    }

    public async Task DisposeAsync()
    {
        _istemci?.Dispose();
        await _sunucu.DurdurAsync();
        _veritabani.Dispose();
    }

    // ---- Anahtarlar ----

    [Fact]
    public async Task AnahtarsizIstek403()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();

        foreach (var yol in new[]
        {
            "/api/surum", "/api/ozet", $"/api/turnuva/{mac.TurnuvaId}", $"/api/mac/{mac.Id}",
            "/api/kayit", "/api/takim-davet", "/api/hakem", "/api/ozet?k=uydurma"
        })
        {
            Hata(await Al(yol), HttpStatusCode.Forbidden, "Bağlantı geçersiz");
        }

        foreach (var yol in new[]
        {
            $"/api/mac/{mac.Id}/oy", $"/api/mac/{mac.Id}/mvp-oy", $"/api/mac/{mac.Id}/tepki", "/api/kayit",
            "/api/takim-davet", "/api/davet/katil", "/api/hakem/baslat", "/api/hakem/harita", "/api/hakem/gol",
            "/api/hakem/geri-al", "/api/hakem/anlik"
        })
        {
            Hata(await Gonder(yol, new { }), HttpStatusCode.Forbidden, "Bağlantı geçersiz");
        }
    }

    [Fact]
    public async Task HakemAnahtariylaTakipOkunamaz403()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var hakem = _erisim.HakemAnahtari(mac.Id);
        var takip = _erisim.TakipAnahtari();

        foreach (var yol in new[] { "/api/surum", "/api/ozet", $"/api/turnuva/{mac.TurnuvaId}", $"/api/mac/{mac.Id}", "/api/kayit", "/api/takim-davet" })
            Hata(await Al($"{yol}?k={hakem}"), HttpStatusCode.Forbidden, "Bağlantı geçersiz");
        Hata(await Gonder($"/api/mac/{mac.Id}/oy?k={hakem}", new { takimId = mac.Takim1Id }), HttpStatusCode.Forbidden, "Bağlantı geçersiz");

        Hata(await Al($"/api/hakem?k={takip}"), HttpStatusCode.Forbidden, "Bağlantı geçersiz");
        Hata(await Gonder($"/api/hakem/baslat?k={takip}"), HttpStatusCode.Forbidden, "Bağlantı geçersiz");

        // Yenilenen takip bağlantısının eskisi artık okumaz.
        Assert.Equal(HttpStatusCode.OK, (await Al($"/api/ozet?k={takip}")).Durum);
        _erisim.TakipAnahtariniYenile();
        Hata(await Al($"/api/ozet?k={takip}"), HttpStatusCode.Forbidden, "Bağlantı geçersiz");
    }

    [Fact]
    public async Task HakemAnahtari_YalnizcaKendiMacinaYazar()
    {
        var maclar = Lig(_ornek.ValorantId, _ornek.ValorantTakimIdleri).Maclar.ToList();
        var hakem = _erisim.HakemAnahtari(maclar[0].Id);
        _canli.CanliBaslat(maclar[1].Id);

        // Gövdeye başka maç yazılsa da anahtarın maçı değişmez.
        var yanit = await Gonder($"/api/hakem/baslat?k={hakem}", new { macId = maclar[1].Id });

        Assert.Equal(HttpStatusCode.OK, yanit.Durum);
        Assert.Equal(maclar[0].Id, yanit.Json.GetProperty("mac").GetProperty("id").GetInt32());
        Hata(await Gonder($"/api/hakem/bitir?k={hakem}"), HttpStatusCode.NotFound, "bulunamadı");
    }

    // ---- Takip ----

    [Fact]
    public async Task Ozet_SurumAyniyken204()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var k = _erisim.TakipAnahtari();

        var ilk = await Al($"/api/ozet?k={k}");
        long surum = ilk.Json.GetProperty("surum").GetInt64();
        Assert.Equal(surum, (await Al($"/api/surum?k={k}")).Json.GetProperty("surum").GetInt64());

        foreach (var yol in new[] { "/api/ozet", $"/api/turnuva/{mac.TurnuvaId}", $"/api/mac/{mac.Id}" })
        {
            // Her adresin sürümü kendine aittir; telefon onu yalnızca aynı adrese geri gönderir.
            long eldeki = (await Al($"{yol}?k={k}")).Json.GetProperty("surum").GetInt64();
            var ayni = await Al($"{yol}?k={k}&v={eldeki}");
            Assert.Equal(HttpStatusCode.NoContent, ayni.Durum);
            Assert.Empty(ayni.Metin);
        }

        _canli.CanliBaslat(mac.Id);

        var sonra = await Al($"/api/ozet?k={k}&v={surum}");
        Assert.Equal(HttpStatusCode.OK, sonra.Durum);
        Assert.True(sonra.Json.GetProperty("surum").GetInt64() > surum);
    }

    [Fact]
    public async Task Ozet_TurnuvalarVeCanliSiradakiMaclar()
    {
        var turnuva = Lig(_ornek.LolId, _ornek.LolTakimIdleri, seri: 3);
        var mac = turnuva.Maclar.First();
        _canli.CanliBaslat(mac.Id);
        _canli.HaritaEkle(mac.Id, "Harita 1", 13, 8);
        var acik = KayitliTurnuva(_ornek.ValorantId);
        _kayit.KayitlariAc(acik.Id);
        var sampiyonlu = Sampiyonlu();

        var ozet = (await Al($"/api/ozet?k={_erisim.TakipAnahtari()}")).Json;

        var turnuvalar = ozet.GetProperty("turnuvalar").EnumerateArray().ToDictionary(t => t.GetProperty("id").GetInt32());
        var suren = turnuvalar[turnuva.Id];
        Assert.Equal("devamEdiyor", suren.GetProperty("durum").GetString());
        Assert.Equal("lig", suren.GetProperty("format").GetString());
        Assert.Equal("1. Hafta", suren.GetProperty("asama").GetString());
        Assert.Equal("espor", suren.GetProperty("oyun").GetProperty("brans").GetString());
        Assert.Equal(4, suren.GetProperty("takimIdleri").GetArrayLength());
        Assert.False(suren.GetProperty("kayitAcik").GetBoolean());
        var kayitta = turnuvalar[acik.Id];
        Assert.True(kayitta.GetProperty("kayitAcik").GetBoolean());
        Assert.Equal((0, 8), (kayitta.GetProperty("takimSayisi").GetInt32(), kayitta.GetProperty("kontenjan").GetInt32()));
        var biten = turnuvalar[sampiyonlu.Turnuva];
        Assert.Equal("tamamlandi", biten.GetProperty("durum").GetString());
        Assert.Equal(sampiyonlu.Sampiyon, biten.GetProperty("sampiyon").GetProperty("id").GetInt32());

        var canli = Assert.Single(ozet.GetProperty("canliMaclar").EnumerateArray());
        Assert.Equal("canli", canli.GetProperty("durum").GetString());
        Assert.Equal((1, 0), (canli.GetProperty("skor1").GetInt32(), canli.GetProperty("skor2").GetInt32()));
        Assert.All(ozet.GetProperty("siradakiMaclar").EnumerateArray(), m =>
        {
            Assert.Equal("planlandi", m.GetProperty("durum").GetString());
            Assert.Equal(JsonValueKind.Null, m.GetProperty("skor1").ValueKind);
        });
        Assert.NotEqual(0, ozet.GetProperty("siradakiMaclar").GetArrayLength());
    }

    [Fact]
    public async Task Oy_AkisiCalisir()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var k = _erisim.TakipAnahtari();

        var oy = await Gonder($"/api/mac/{mac.Id}/oy?k={k}", new { takimId = mac.Takim1Id });

        Assert.Equal(HttpStatusCode.OK, oy.Durum);
        var taraftar = (await Al($"/api/mac/{mac.Id}?k={k}")).Json.GetProperty("taraftar");
        Assert.Equal(1, taraftar.GetProperty("oy1").GetInt32());
        Assert.Equal(0, taraftar.GetProperty("oy2").GetInt32());
        Assert.Equal(100, taraftar.GetProperty("yuzde1").GetInt32());
        Assert.True(taraftar.GetProperty("acik").GetBoolean());

        // Cihaz kimliği olmadan oy verilemez.
        Hata(await Gonder($"/api/mac/{mac.Id}/oy?k={k}", new { takimId = mac.Takim1Id }, cihaz: null),
            HttpStatusCode.BadRequest, "X-Cihaz");
        Hata(await Gonder($"/api/mac/{mac.Id}/oy?k={k}", new { takimId = 999999 }),
            HttpStatusCode.BadRequest, "oynamıyor");
        Hata(await Gonder($"/api/mac/999999/oy?k={k}", new { takimId = mac.Takim1Id }), HttpStatusCode.NotFound, "Maç bulunamadı");
    }

    [Fact]
    public async Task Oy_KapanmisOylamada409TurkceMesaj()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var k = _erisim.TakipAnahtari();
        var oyuncu = Oyuncular(mac.Takim1Id)[0];
        Hata(await Gonder($"/api/mac/{mac.Id}/mvp-oy?k={k}", new { oyuncuId = oyuncu }), HttpStatusCode.Conflict, "maç bitince");

        _canli.CanliBaslat(mac.Id);

        Hata(await Gonder($"/api/mac/{mac.Id}/oy?k={k}", new { takimId = mac.Takim1Id }), HttpStatusCode.Conflict, "oylaması kapandı");
    }

    [Fact]
    public async Task Mac_OnceEndeksVeAiTahminiVerir()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        _maclar.TahminKaydet(mac.Id, 2, 1, "Karar haritasında önde.");

        var yanit = (await Al($"/api/mac/{mac.Id}?k={_erisim.TakipAnahtari()}")).Json;

        var endeks = yanit.GetProperty("endeks");
        Assert.Equal((1000, 1000), (endeks.GetProperty("puan1").GetInt32(), endeks.GetProperty("puan2").GetInt32()));
        Assert.Equal((50, 50), (endeks.GetProperty("yuzde1").GetInt32(), endeks.GetProperty("yuzde2").GetInt32()));
        Assert.Equal(2.0m, endeks.GetProperty("oran1").GetDecimal());
        Assert.Equal(JsonValueKind.Null, endeks.GetProperty("favoriTakimId").ValueKind);
        Assert.Equal("Karar haritasında önde.", yanit.GetProperty("aiTahmin").GetProperty("gerekce").GetString());
        Assert.Equal(5, yanit.GetProperty("kadro1").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, yanit.GetProperty("mvp").ValueKind);
        Assert.Equal(JsonValueKind.Null, yanit.GetProperty("kimBildi").ValueKind);
        Assert.False(yanit.GetProperty("mvpOylamasi").GetProperty("acik").GetBoolean());
        Hata(await Al($"/api/mac/999999?k={_erisim.TakipAnahtari()}"), HttpStatusCode.NotFound, "Maç bulunamadı");
    }

    [Fact]
    public async Task Mac_SonraMvpDagilimiVeKimBildi()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var k = _erisim.TakipAnahtari();
        var kadro1 = Oyuncular(mac.Takim1Id);
        var kadro2 = Oyuncular(mac.Takim2Id);
        _maclar.TahminKaydet(mac.Id, 1, 2, "Sürpriz olur.");
        await Gonder($"/api/mac/{mac.Id}/oy?k={k}", new { takimId = mac.Takim1Id });
        _canli.CanliBaslat(mac.Id);
        _canli.HaritaEkle(mac.Id, "Mirage", 13, 9);
        _canli.HaritaEkle(mac.Id, "Nuke", 13, 7);
        _canli.Bitir(mac.Id, kadro1[0]);
        new IstatistikServisi().IstatistikGir(mac.Id, [new IstatistikSatiri(kadro1[0], 20, 5, 7)]);

        await Gonder($"/api/mac/{mac.Id}/mvp-oy?k={k}", new { oyuncuId = kadro1[0] }, "a");
        await Gonder($"/api/mac/{mac.Id}/mvp-oy?k={k}", new { oyuncuId = kadro1[0] }, "b");
        await Gonder($"/api/mac/{mac.Id}/mvp-oy?k={k}", new { oyuncuId = kadro2[1] }, "c");
        var yanit = (await Al($"/api/mac/{mac.Id}?k={k}")).Json;

        var macBilgisi = yanit.GetProperty("mac");
        Assert.Equal("oynandi", macBilgisi.GetProperty("durum").GetString());
        Assert.Equal((2, 0), (macBilgisi.GetProperty("skor1").GetInt32(), macBilgisi.GetProperty("skor2").GetInt32()));
        var oylama = yanit.GetProperty("mvpOylamasi");
        Assert.True(oylama.GetProperty("acik").GetBoolean());
        Assert.Equal((3, kadro1[0]), (oylama.GetProperty("toplam").GetInt32(), oylama.GetProperty("liderOyuncuId").GetInt32()));
        Assert.Equal((2, 67), (yanit.GetProperty("kadro1")[0].GetProperty("mvpOy").GetInt32(), yanit.GetProperty("kadro1")[0].GetProperty("mvpYuzde").GetInt32()));
        Assert.Equal((1, 33), (yanit.GetProperty("kadro2")[1].GetProperty("mvpOy").GetInt32(), yanit.GetProperty("kadro2")[1].GetProperty("mvpYuzde").GetInt32()));

        var mvp = yanit.GetProperty("mvp");
        Assert.Equal(kadro1[0], mvp.GetProperty("oyuncuId").GetInt32());
        Assert.Equal(
            ["K:20", "D:5", "A:7"],
            mvp.GetProperty("istatistikler").EnumerateArray().Select(i => $"{i.GetProperty("kod").GetString()}:{i.GetProperty("deger").GetInt32()}"));

        var kimBildi = yanit.GetProperty("kimBildi");
        Assert.True(kimBildi.GetProperty("taraftar").GetProperty("bildi").GetBoolean());
        Assert.False(kimBildi.GetProperty("ai").GetProperty("bildi").GetBoolean());
        Assert.Equal(mac.Takim2Id, kimBildi.GetProperty("ai").GetProperty("takimId").GetInt32());
        Assert.Equal(JsonValueKind.Null, kimBildi.GetProperty("endeks").ValueKind);

        Assert.Equal(
            ["Mirage 13-9", "Nuke 13-7"],
            yanit.GetProperty("olaylar").EnumerateArray().Select(o =>
                $"{o.GetProperty("haritaAdi").GetString()} {o.GetProperty("skor1").GetInt32()}-{o.GetProperty("skor2").GetInt32()}"));
    }

    [Fact]
    public async Task Mac_SahaSporuGolleriOyunculariylaVerir()
    {
        var mac = Lig(_ornek.ValorantId, _ornek.ValorantTakimIdleri).Maclar.First();
        var kadro = Oyuncular(mac.Takim1Id);
        _canli.CanliBaslat(mac.Id);
        _canli.GolEkle(mac.Id, mac.Takim1Id, kadro[0], kadro[1], 8);
        _canli.GolEkle(mac.Id, mac.Takim2Id, null, null, 15);
        using (var db = _veritabani.Context())
        {
            db.Maclar.Find(mac.Id)!.YayinBaglantisi = "https://example.com/yayin";
            db.SaveChanges();
        }

        var yanit = (await Al($"/api/mac/{mac.Id}?k={_erisim.TakipAnahtari()}")).Json;

        Assert.Equal(15, yanit.GetProperty("mac").GetProperty("sonDakika").GetInt32());
        Assert.Equal("saha", yanit.GetProperty("mac").GetProperty("brans").GetString());
        var goller = yanit.GetProperty("olaylar").EnumerateArray().ToList();
        Assert.Equal("gol", goller[0].GetProperty("tur").GetString());
        Assert.Equal(kadro[0], goller[0].GetProperty("oyuncu").GetProperty("id").GetInt32());
        Assert.Equal((kadro[1], 8), (goller[0].GetProperty("asist").GetProperty("id").GetInt32(), goller[0].GetProperty("dakika").GetInt32()));
        Assert.Equal(JsonValueKind.Null, goller[1].GetProperty("oyuncu").ValueKind);
        Assert.Equal("https://example.com/yayin", yanit.GetProperty("yayinBaglantisi").GetString());
    }

    [Fact]
    public async Task Tepki_SayilirGecersizEmojiReddedilir()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var k = _erisim.TakipAnahtari();

        await Gonder($"/api/mac/{mac.Id}/tepki?k={k}", new { emoji = "🔥" });
        var yanit = await Gonder($"/api/mac/{mac.Id}/tepki?k={k}", new { emoji = "🔥" });

        Assert.Equal(2, yanit.Json.GetProperty("tepkiler").GetProperty("🔥").GetInt32());
        Assert.Equal(0, yanit.Json.GetProperty("tepkiler").GetProperty("👏").GetInt32());
        Hata(await Gonder($"/api/mac/{mac.Id}/tepki?k={k}", new { emoji = "💩" }), HttpStatusCode.BadRequest, "Tepki");
    }

    [Fact]
    public async Task Turnuva_LigPuanTablosuVeKralliklar()
    {
        var turnuva = Lig(_ornek.ValorantId, _ornek.ValorantTakimIdleri);
        var mac = turnuva.Maclar.First();
        var kadro = Oyuncular(mac.Takim1Id);
        _canli.CanliBaslat(mac.Id);
        _canli.GolEkle(mac.Id, mac.Takim1Id, kadro[0], kadro[1], 8);
        _canli.GolEkle(mac.Id, mac.Takim1Id, kadro[0], null, 12);
        _canli.Bitir(mac.Id, kadro[0]);

        var yanit = (await Al($"/api/turnuva/{turnuva.Id}?k={_erisim.TakipAnahtari()}")).Json;

        Assert.Equal(3, yanit.GetProperty("turlar").GetArrayLength());
        Assert.Equal("1. Hafta", yanit.GetProperty("turlar")[0].GetProperty("ad").GetString());
        Assert.Equal(2, yanit.GetProperty("turlar")[0].GetProperty("maclar").GetArrayLength());
        var lider = yanit.GetProperty("puanDurumu")[0];
        Assert.Equal(mac.Takim1Id, lider.GetProperty("takim").GetProperty("id").GetInt32());
        Assert.Equal((1, 3, 2), (lider.GetProperty("oynanan").GetInt32(), lider.GetProperty("puan").GetInt32(), lider.GetProperty("averaj").GetInt32()));

        var kralliklar = yanit.GetProperty("kralliklar").EnumerateArray().ToDictionary(t => t.GetProperty("kod").GetString()!);
        Assert.Equal(["G", "A", "MVP"], yanit.GetProperty("kralliklar").EnumerateArray().Select(t => t.GetProperty("kod").GetString()));
        var golcu = kralliklar["G"].GetProperty("satirlar")[0];
        Assert.Equal((kadro[0], 2), (golcu.GetProperty("oyuncuId").GetInt32(), golcu.GetProperty("deger").GetInt32()));
        Assert.Equal(mac.Takim1Id, golcu.GetProperty("takim").GetProperty("id").GetInt32());
        Assert.Equal(1, kralliklar["MVP"].GetProperty("satirlar")[0].GetProperty("deger").GetInt32());
        Assert.Equal(JsonValueKind.Null, yanit.GetProperty("haritaOranlari").ValueKind);
        Hata(await Al($"/api/turnuva/999999?k={_erisim.TakipAnahtari()}"), HttpStatusCode.NotFound, "Turnuva bulunamadı");
    }

    [Fact]
    public async Task Turnuva_ElemeAgaciBosTurlarVeHaritaOranlari()
    {
        var turnuva = Eleme(_ornek.LolId, _ornek.LolTakimIdleri);
        var mac = turnuva.Maclar.First();
        _canli.CanliBaslat(mac.Id);
        _canli.HaritaEkle(mac.Id, "Harita 1", 13, 8);
        _canli.HaritaEkle(mac.Id, "Harita 2", 7, 13);
        _canli.HaritaEkle(mac.Id, "Harita 3", 13, 11);
        _canli.Bitir(mac.Id, null);

        var yanit = (await Al($"/api/turnuva/{turnuva.Id}?k={_erisim.TakipAnahtari()}")).Json;

        var turlar = yanit.GetProperty("turlar").EnumerateArray().ToList();
        Assert.Equal(["Yarı Final", "Final"], turlar.Select(t => t.GetProperty("ad").GetString()));
        Assert.Equal((1, 0), (turlar[1].GetProperty("macSayisi").GetInt32(), turlar[1].GetProperty("maclar").GetArrayLength()));
        Assert.Equal(JsonValueKind.Null, yanit.GetProperty("puanDurumu").ValueKind);
        Assert.Equal(["K", "D", "A", "KD", "MVP"], yanit.GetProperty("kralliklar").EnumerateArray().Select(t => t.GetProperty("kod").GetString()));
        var oran = yanit.GetProperty("haritaOranlari")[0];
        Assert.Equal(mac.Takim1Id, oran.GetProperty("takim").GetProperty("id").GetInt32());
        Assert.Equal((2, 3, 67), (oran.GetProperty("kazanilan").GetInt32(), oran.GetProperty("oynanan").GetInt32(), oran.GetProperty("yuzde").GetInt32()));
    }

    // ---- Kayıt ve davet ----

    [Fact]
    public async Task Kayit_ScriptAdiDuzMetinDoner()
    {
        const string ad = "<script>alert(1)</script>";
        var k = _kayit.KayitlariAc(KayitliTurnuva(_ornek.LolId).Id);

        var basvuru = await Gonder($"/api/kayit?k={k}", new { takimAdi = ad, kisaltma = "<b>", rozetRengi = "#112233" });

        Assert.Equal(HttpStatusCode.OK, basvuru.Durum);
        var davet = basvuru.Json.GetProperty("davetAnahtari").GetString()!;
        await Gonder($"/api/takim-davet?k={davet}", new { nick = "<img src=x>", rol = "<i>" });
        var yanit = await Al($"/api/takim-davet?k={davet}");
        Assert.Equal(ad, yanit.Json.GetProperty("takim").GetProperty("ad").GetString());
        Assert.Equal("<img src=x>", yanit.Json.GetProperty("kadro")[0].GetProperty("nick").GetString());
        // Gövdede ham etiket yoktur: JSON içinde kaçışlı durur.
        Assert.DoesNotContain("<", yanit.Metin);
    }

    [Fact]
    public async Task Kayit_UzunAd400TurkceMesaj()
    {
        var turnuva = KayitliTurnuva(_ornek.LolId);
        var k = _kayit.KayitlariAc(turnuva.Id);

        var yanit = await Gonder($"/api/kayit?k={k}", new { takimAdi = new string('a', 51), kisaltma = "UZN", rozetRengi = "#112233" });

        Hata(yanit, HttpStatusCode.BadRequest, "en fazla 50 karakter");
        Assert.Empty(_kayit.Basvurular(turnuva.Id));
        Hata(await Gonder($"/api/kayit?k={k}", new { takimAdi = "Eksik" }), HttpStatusCode.BadRequest, "İstek okunamadı");
        Hata(await Gonder($"/api/kayit?k={k}", new { takimAdi = (string?)null, kisaltma = "AB", rozetRengi = "#112233" }),
            HttpStatusCode.BadRequest, "İstek okunamadı");
    }

    [Fact]
    public async Task Kayit_BasvuruKadroVeOnayAkisi()
    {
        var turnuva = KayitliTurnuva(_ornek.LolId);
        var k = _kayit.KayitlariAc(turnuva.Id);
        var bilgi = (await Al($"/api/kayit?k={k}")).Json;
        Assert.Equal((turnuva.Id, 8, 8, 7), (bilgi.GetProperty("turnuvaId").GetInt32(), bilgi.GetProperty("kontenjan").GetInt32(),
            bilgi.GetProperty("kalanYer").GetInt32(), bilgi.GetProperty("kadroSiniri").GetInt32()));
        Assert.True(bilgi.GetProperty("acik").GetBoolean());

        var basvuru = (await Gonder($"/api/kayit?k={k}", new { takimAdi = "Gece Vardiyası", kisaltma = "gcv", rozetRengi = "#112233" })).Json;
        var davet = basvuru.GetProperty("davetAnahtari").GetString()!;
        var kadroyla = await Gonder($"/api/takim-davet?k={davet}", new { nick = "uykusuz", rol = "Orta" });

        Assert.Equal(HttpStatusCode.OK, kadroyla.Durum);
        Assert.Equal("bekliyor", kadroyla.Json.GetProperty("durum").GetString());
        Assert.Equal("GCV", kadroyla.Json.GetProperty("takim").GetProperty("kisaltma").GetString());
        Assert.Equal((1, 6), (kadroyla.Json.GetProperty("kadro").GetArrayLength(), kadroyla.Json.GetProperty("bosYer").GetInt32()));
        Assert.Contains("Orman", kadroyla.Json.GetProperty("roller").EnumerateArray().Select(r => r.GetString()));
        Hata(await Gonder($"/api/takim-davet?k={davet}", new { nick = "UYKUSUZ" }), HttpStatusCode.Conflict, "zaten var");

        _kayit.Onayla(basvuru.GetProperty("basvuruId").GetInt32());

        var onayli = (await Al($"/api/takim-davet?k={davet}")).Json;
        Assert.Equal("onaylandi", onayli.GetProperty("durum").GetString());
        Assert.False(onayli.GetProperty("acik").GetBoolean());
        Assert.Equal(1, onayli.GetProperty("kadro").GetArrayLength());
        Hata(await Gonder($"/api/takim-davet?k={davet}", new { nick = "gecikti" }), HttpStatusCode.Conflict, "bağlantısı kapandı");
    }

    [Fact]
    public async Task Kayit_KapanmisKayittaTurkceHata()
    {
        var turnuva = KayitliTurnuva(_ornek.LolId);
        var k = _kayit.KayitlariAc(turnuva.Id);
        var davet = (await Gonder($"/api/kayit?k={k}", new { takimAdi = "Bekleyen", kisaltma = "BKL", rozetRengi = "#112233" }))
            .Json.GetProperty("davetAnahtari").GetString()!;
        _erisim.Iptal(k);

        Hata(await Gonder($"/api/kayit?k={k}", new { takimAdi = "Geç", kisaltma = "GÇ", rozetRengi = "#112233" }),
            HttpStatusCode.Conflict, "Kayıtlar kapandı");
        var bilgi = (await Al($"/api/kayit?k={k}")).Json;
        Assert.False(bilgi.GetProperty("acik").GetBoolean());
        Assert.Contains("Kayıtlar", bilgi.GetProperty("kapaliNedeni").GetString());

        // Organizatörün iptal ettiği davet bağlantısı kadroyu artık göstermez.
        _erisim.Iptal(davet);
        Hata(await Al($"/api/takim-davet?k={davet}"), HttpStatusCode.Conflict, "bağlantısı kapandı");
        Hata(await Gonder($"/api/takim-davet?k={davet}", new { nick = "x" }), HttpStatusCode.Conflict, "bağlantısı kapandı");
    }

    [Fact]
    public async Task Davet_KayitliTakimKatilirVeKullanilmisDavet409()
    {
        var turnuva = KayitliTurnuva(_ornek.LolId);
        var davet = _kayit.TakimDavetEt(turnuva.Id, _ornek.LolTakimIdleri[0]);
        var once = (await Al($"/api/takim-davet?k={davet}")).Json;
        Assert.Equal("davet", once.GetProperty("durum").GetString());
        Assert.True(once.GetProperty("davetli").GetBoolean());
        Assert.Equal(5, once.GetProperty("kadro").GetArrayLength());
        Hata(await Gonder($"/api/takim-davet?k={davet}", new { nick = "erken" }), HttpStatusCode.Conflict, "daveti kabul");

        var kabul = await Gonder($"/api/davet/katil?k={davet}");

        Assert.Equal(HttpStatusCode.OK, kabul.Durum);
        Assert.Equal("bekliyor", kabul.Json.GetProperty("durum").GetString());
        Hata(await Gonder($"/api/davet/katil?k={davet}"), HttpStatusCode.Conflict, "daha önce kullanılmış");
        var eklenen = await Gonder($"/api/takim-davet?k={davet}", new { nick = "yeni", rol = (string?)null });
        Assert.Equal(6, eklenen.Json.GetProperty("kadro").GetArrayLength());

        _kayit.Onayla(Assert.Single(_kayit.Basvurular(turnuva.Id)).Id);
        var sonra = (await Al($"/api/takim-davet?k={davet}")).Json;
        Assert.Equal(("onaylandi", 6), (sonra.GetProperty("durum").GetString(), sonra.GetProperty("kadro").GetArrayLength()));
    }

    // ---- Hakem ----

    [Fact]
    public async Task Hakem_SahaSporuAkisi()
    {
        var mac = Lig(_ornek.ValorantId, _ornek.ValorantTakimIdleri).Maclar.First();
        var kadro = Oyuncular(mac.Takim1Id);
        var k = _erisim.HakemAnahtari(mac.Id);
        var once = (await Al($"/api/hakem?k={k}")).Json;
        Assert.Equal("planlandi", once.GetProperty("mac").GetProperty("durum").GetString());
        Assert.Equal(5, once.GetProperty("kadro1").GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await Al($"/api/hakem?k={k}&v={once.GetProperty("surum").GetInt64()}")).Durum);

        await Gonder($"/api/hakem/baslat?k={k}");
        await Gonder($"/api/hakem/gol?k={k}", new { takimId = mac.Takim1Id, oyuncuId = kadro[0], asistOyuncuId = kadro[1], dakika = 44 });
        var iki = await Gonder($"/api/hakem/gol?k={k}", new { takimId = mac.Takim2Id });

        Assert.Equal((1, 1), (iki.Json.GetProperty("mac").GetProperty("skor1").GetInt32(), iki.Json.GetProperty("mac").GetProperty("skor2").GetInt32()));
        Hata(await Gonder($"/api/hakem/gol?k={k}", new { takimId = mac.Takim2Id, oyuncuId = kadro[0] }), HttpStatusCode.BadRequest, "takımda oynamıyor");
        Hata(await Gonder($"/api/hakem/harita?k={k}", new { haritaAdi = "x", skor1 = 1, skor2 = 0, olaySayisi = 2 }), HttpStatusCode.BadRequest, "harita girilmez");

        int SonOlay(Yanit y) => y.Json.GetProperty("olaylar").EnumerateArray().Last().GetProperty("id").GetInt32();
        var geri = await Gonder($"/api/hakem/geri-al?k={k}", new { olayId = SonOlay(iki) });
        Assert.Equal((1, 0), (geri.Json.GetProperty("mac").GetProperty("skor1").GetInt32(), geri.Json.GetProperty("mac").GetProperty("skor2").GetInt32()));
        Assert.Equal(1, geri.Json.GetProperty("olaylar").GetArrayLength());
        await Gonder($"/api/hakem/geri-al?k={k}", new { olayId = SonOlay(geri) });
        Hata(await Gonder($"/api/hakem/geri-al?k={k}", new { olayId = SonOlay(geri) }), HttpStatusCode.Conflict, "Geri alınacak olay yok");
        Hata(await Gonder($"/api/hakem/baslat?k={k}"), HttpStatusCode.Conflict, "henüz başlamamış");
    }

    [Fact]
    public async Task Hakem_EsporAnlikSkorVeSeriSonu()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri, seri: 3).Maclar.First();
        var k = _erisim.HakemAnahtari(mac.Id);
        var takip = _erisim.TakipAnahtari();
        await Gonder($"/api/hakem/baslat?k={k}");

        var anlik = await Gonder($"/api/hakem/anlik?k={k}", new { skor1 = 7, skor2 = 5, olaySayisi = 0 });

        Assert.Equal(HttpStatusCode.OK, anlik.Durum);
        var bilgi = (await Al($"/api/mac/{mac.Id}?k={takip}")).Json.GetProperty("mac");
        Assert.Equal((7, 5), (bilgi.GetProperty("anlikSkor1").GetInt32(), bilgi.GetProperty("anlikSkor2").GetInt32()));
        Assert.Equal(3, bilgi.GetProperty("seriUzunlugu").GetInt32());

        await Gonder($"/api/hakem/harita?k={k}", new { haritaAdi = "Mirage", skor1 = 13, skor2 = 9, olaySayisi = 0 });
        var seri = await Gonder($"/api/hakem/harita?k={k}", new { haritaAdi = "Nuke", skor1 = 13, skor2 = 7, olaySayisi = 1 });

        Assert.True(seri.Json.GetProperty("seriBitti").GetBoolean());
        Assert.Equal(JsonValueKind.Null, seri.Json.GetProperty("mac").GetProperty("anlikSkor1").ValueKind);
        Hata(await Gonder($"/api/hakem/anlik?k={k}", new { skor1 = 1, skor2 = 0, olaySayisi = 2 }), HttpStatusCode.Conflict, "Seri bitti");
        Hata(await Gonder($"/api/hakem/harita?k={k}", new { haritaAdi = "Inferno", skor1 = 13, skor2 = 7, olaySayisi = 2 }), HttpStatusCode.Conflict, "Seri bitti");
    }

    [Fact]
    public async Task Hakem_BitmisMacta409()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var k = _erisim.HakemAnahtari(mac.Id);
        _maclar.SonucGir(mac.Id, 2, 0);

        Hata(await Gonder($"/api/hakem/baslat?k={k}"), HttpStatusCode.Conflict, "henüz başlamamış");
        Hata(await Gonder($"/api/hakem/harita?k={k}", new { haritaAdi = "Nuke", skor1 = 13, skor2 = 7, olaySayisi = 0 }), HttpStatusCode.Conflict, "canlı olmalı");
        Hata(await Gonder($"/api/hakem/gol?k={k}", new { takimId = mac.Takim1Id }), HttpStatusCode.Conflict, "canlı olmalı");
        Hata(await Gonder($"/api/hakem/anlik?k={k}", new { skor1 = 1, skor2 = 0, olaySayisi = 0 }), HttpStatusCode.Conflict, "canlı olmalı");
        Hata(await Gonder($"/api/hakem/geri-al?k={k}", new { olayId = 1 }), HttpStatusCode.Conflict, "canlı olmalı");
    }

    [Fact]
    public async Task TelefondanYazilanDegisiklikWebdenIsaretlenir()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var k = _erisim.TakipAnahtari();
        var gelenler = new List<Degisiklik>();
        void Al(Degisiklik d) => gelenler.Add(d);

        DegisiklikYayini.Degisti += Al;
        try
        {
            await Gonder($"/api/mac/{mac.Id}/oy?k={k}", new { takimId = mac.Takim1Id });
        }
        finally
        {
            DegisiklikYayini.Degisti -= Al;
        }

        var degisiklik = Assert.Single(gelenler);
        Assert.Equal((DegisiklikTuru.Oy, true), (degisiklik.Tur, degisiklik.Webden));
    }

    // ---- Sınırlar ve hatalar ----

    [Fact]
    public async Task HizSiniri_6IstekteBiri429()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var yol = $"/api/mac/{mac.Id}/tepki?k={_erisim.TakipAnahtari()}";
        var yanitlar = new List<Yanit>();

        for (int i = 0; i < 6; i++)
            yanitlar.Add(await Gonder(yol, new { emoji = "👏" }, ilerlet: false));

        Assert.Equal(5, yanitlar.Count(y => y.Durum == HttpStatusCode.OK));
        Hata(yanitlar[5], HttpStatusCode.TooManyRequests, "Çok hızlı");
        // Başka cihaz etkilenmez; bir saniye sonra aynı cihaz da yeniden gönderebilir.
        Assert.Equal(HttpStatusCode.OK, (await Gonder(yol, new { emoji = "👏" }, "baska", ilerlet: false)).Durum);
        Assert.Equal(HttpStatusCode.OK, (await Gonder(yol, new { emoji = "👏" })).Durum);
        // Okumalar sınırlanmaz.
        for (int i = 0; i < 40; i++)
            Assert.Equal(HttpStatusCode.OK, (await Al($"/api/surum?k={_erisim.TakipAnahtari()}")).Durum);
    }

    [Fact]
    public async Task HizSiniri_AdresBasinaTavanCihazKimligiDegistirerekAsilamaz()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var yol = $"/api/mac/{mac.Id}/tepki?k={_erisim.TakipAnahtari()}";

        for (int i = 0; i < 100; i++)
            Assert.Equal(HttpStatusCode.OK, (await Gonder(yol, new { emoji = "👏" }, $"c{i}", ilerlet: false)).Durum);

        Hata(await Gonder(yol, new { emoji = "👏" }, "c100", ilerlet: false), HttpStatusCode.TooManyRequests, "Çok hızlı");
        // Tünelden gelen istekte gerçek adres CF-Connecting-IP başlığındadır.
        var tunelden = await Gonder(yol, new { emoji = "👏" }, "c101", ilerlet: false, tunelAdresi: "203.0.113.7");
        Assert.Equal(HttpStatusCode.OK, tunelden.Durum);
    }

    [Fact]
    public async Task HizSiniri_HakemIstekleriAdresTavaninaSayilmaz()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var takip = $"/api/mac/{mac.Id}/tepki?k={_erisim.TakipAnahtari()}";
        var hakem = _erisim.HakemAnahtari(mac.Id);
        var anlik = $"/api/hakem/anlik?k={hakem}";
        var skor = new { skor1 = 1, skor2 = 0, olaySayisi = 0 };
        await Gonder($"/api/hakem/baslat?k={hakem}");
        _saat.Ilerlet();

        // Hakemin istekleri sayaçta yer tutmaz: ardından aynı adresten yine 100 istek geçer.
        for (int i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.OK, (await Gonder(anlik, skor, $"h{i}", ilerlet: false)).Durum);
        for (int i = 0; i < 100; i++)
            Assert.Equal(HttpStatusCode.OK, (await Gonder(takip, new { emoji = "👏" }, $"c{i}", ilerlet: false)).Durum);
        Hata(await Gonder(takip, new { emoji = "👏" }, "c100", ilerlet: false), HttpStatusCode.TooManyRequests, "Çok hızlı");

        // Tavan doluyken de hakem gol girebilir; cihaz başına 5 sınırı onun için de geçerlidir. Hakem anahtarının
        // kendi sınırı dolduğu için saniye ilerler, tavan yeniden doldurulur.
        _saat.Ilerlet();
        for (int i = 0; i < 100; i++)
            await Gonder(takip, new { emoji = "👏" }, $"d{i}", ilerlet: false);
        for (int i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.OK, (await Gonder(anlik, skor, "hakem", ilerlet: false)).Durum);
        Hata(await Gonder(anlik, skor, "hakem", ilerlet: false), HttpStatusCode.TooManyRequests, "Çok hızlı");

        // Ayrıcalık geçerli hakem anahtarınındır: uydurma, takip ya da kapatılmış anahtar tavana takılır.
        _erisim.Iptal(hakem);
        foreach (var anahtar in new[] { "uydurma", _erisim.TakipAnahtari(), hakem })
        {
            Hata(await Gonder($"/api/hakem/anlik?k={anahtar}", skor, "baska", ilerlet: false),
                HttpStatusCode.TooManyRequests, "Çok hızlı");
        }
    }

    [Fact]
    public async Task BuyukVeBozukGovdeReddedilir()
    {
        var k = _kayit.KayitlariAc(KayitliTurnuva(_ornek.LolId).Id);

        Hata(await Gonder($"/api/kayit?k={k}", new { takimAdi = new string('a', 10_000), kisaltma = "AB", rozetRengi = "#112233" }),
            HttpStatusCode.RequestEntityTooLarge, "çok büyük");

        // Uzunluğu baştan bildirilmeyen (parçalı) gövde de sınırlanır.
        using var parcali = new HttpRequestMessage(HttpMethod.Post, $"/api/kayit?k={k}")
        {
            Content = new StringContent($"{{\"takimAdi\":\"{new string('a', 10_000)}\"}}", Encoding.UTF8, "application/json")
        };
        parcali.Headers.TransferEncodingChunked = true;
        _saat.Ilerlet();
        using var parcaliYanit = await _istemci.SendAsync(parcali);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, parcaliYanit.StatusCode);

        using var bozuk = new StringContent("{bozuk", Encoding.UTF8, "application/json");
        _saat.Ilerlet();
        using var yanit = await _istemci.PostAsync($"/api/kayit?k={k}", bozuk);
        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        Assert.Contains("hata", await yanit.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task VeritabaniKilitliKalirsaTekrarDeneyinDer()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var k = _erisim.TakipAnahtari();
        using var baglanti = new SqliteConnection($"Data Source={_veritabani.Yol};Pooling=False");
        baglanti.Open();
        using var kilit = baglanti.BeginTransaction(deferred: false);

        var yanit = await Gonder($"/api/mac/{mac.Id}/oy?k={k}", new { takimId = mac.Takim1Id });

        Hata(yanit, HttpStatusCode.ServiceUnavailable, "tekrar deneyin");
        Assert.DoesNotContain("SQLite", yanit.Metin, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BeklenmeyenHataAyrintiSizdirmaz()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var k = _erisim.TakipAnahtari();
        using (var db = _veritabani.Context())
            db.Database.ExecuteSqlRaw("DROP TABLE TepkiSayaclari");

        var yanit = await Al($"/api/mac/{mac.Id}?k={k}");

        Hata(yanit, HttpStatusCode.InternalServerError, "Beklenmeyen bir hata");
        foreach (var ayrinti in new[] { "SQLite", "TepkiSayaclari", "Exception", "   at " })
            Assert.DoesNotContain(ayrinti, yanit.Metin, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Yanit_GeminiAnahtariIcermez()
    {
        // Gerçek ayar dosyasına asla yazılmaz.
        Assert.StartsWith(Path.GetTempPath(), YapayZekaAyarlari.VarsayilanDosyaYolu);
        new YapayZekaAyarlari { ApiAnahtari = SahteAnahtar }.Kaydet();
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var takip = _erisim.TakipAnahtari();
        var hakem = _erisim.HakemAnahtari(mac.Id);
        var kayit = _kayit.KayitlariAc(KayitliTurnuva(_ornek.LolId).Id);
        var davet = _kayit.BasvuruOlustur(kayit, new BasvuruIstegi("Anahtar", "ANH", "#112233")).TakimDavetAnahtari;

        var yanitlar = new List<Yanit>
        {
            await Al("/"),
            await Al($"/api/surum?k={takip}"),
            await Al($"/api/ozet?k={takip}"),
            await Al($"/api/turnuva/{mac.TurnuvaId}?k={takip}"),
            await Al($"/api/mac/{mac.Id}?k={takip}"),
            await Al($"/api/kayit?k={kayit}"),
            await Al($"/api/takim-davet?k={davet}"),
            await Al($"/api/hakem?k={hakem}"),
            await Gonder($"/api/mac/{mac.Id}/tepki?k={takip}", new { emoji = "👏" }),
            await Gonder($"/api/hakem/baslat?k={hakem}")
        };

        Assert.All(yanitlar, y =>
        {
            Assert.Equal(HttpStatusCode.OK, y.Durum);
            Assert.DoesNotContain(SahteAnahtar, y.Metin);
        });
        // Takip yanıtları başka anahtarları da taşımaz.
        Assert.All(yanitlar.Take(5), y =>
        {
            Assert.DoesNotContain(hakem, y.Metin);
            Assert.DoesNotContain(kayit, y.Metin);
            Assert.DoesNotContain(davet, y.Metin);
        });
    }

    [Fact]
    public async Task Hakem_BilgisayardanBitenHaritayiIkinciKezBitiremez()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri, seri: 3).Maclar.First();
        var k = _erisim.HakemAnahtari(mac.Id);
        await Gonder($"/api/hakem/baslat?k={k}");
        // Hakemin ekranında henüz olay yokken organizatör aynı haritayı bitirir.
        _canli.HaritaEkle(mac.Id, "Mirage", 13, 9);

        Hata(await Gonder($"/api/hakem/harita?k={k}", new { haritaAdi = "Mirage", skor1 = 13, skor2 = 9, olaySayisi = 0 }),
            HttpStatusCode.Conflict, "başka bir cihazdan");
        // Geciken anlık skor da sonraki haritaya yazılmaz.
        Hata(await Gonder($"/api/hakem/anlik?k={k}", new { skor1 = 12, skor2 = 9, olaySayisi = 0 }),
            HttpStatusCode.Conflict, "başka bir cihazdan");

        var durum = _canli.Durum(mac.Id);
        Assert.Equal((1, 0, null), (durum.Skor1, durum.Skor2, durum.AnlikSkor1));
        Assert.Equal(HttpStatusCode.OK,
            (await Gonder($"/api/hakem/harita?k={k}", new { haritaAdi = "Nuke", skor1 = 13, skor2 = 7, olaySayisi = 1 })).Durum);
        // Sayıyı göndermeyen istek denetimi atlayamaz.
        Hata(await Gonder($"/api/hakem/harita?k={k}", new { haritaAdi = "Nuke", skor1 = 13, skor2 = 7 }), HttpStatusCode.BadRequest, "İstek okunamadı");
        Hata(await Gonder($"/api/hakem/anlik?k={k}", new { skor1 = 1, skor2 = 0 }), HttpStatusCode.BadRequest, "İstek okunamadı");
    }

    [Fact]
    public async Task Hakem_GeriAl_YalnizcaGorduguSonOlayiSiler()
    {
        var mac = Lig(_ornek.ValorantId, _ornek.ValorantTakimIdleri).Maclar.First();
        var k = _erisim.HakemAnahtari(mac.Id);
        await Gonder($"/api/hakem/baslat?k={k}");
        int gordugu = _canli.GolEkle(mac.Id, mac.Takim1Id, null, null, 5).Id;
        int sonraki = _canli.GolEkle(mac.Id, mac.Takim2Id, null, null, 6).Id;

        Hata(await Gonder($"/api/hakem/geri-al?k={k}", new { olayId = gordugu }), HttpStatusCode.Conflict, "son olay değişti");
        Assert.Equal(2, _canli.Durum(mac.Id).Olaylar.Count);

        Assert.Equal(HttpStatusCode.OK, (await Gonder($"/api/hakem/geri-al?k={k}", new { olayId = sonraki })).Durum);
        // Yanıtı kaybolup yeniden gönderilen aynı istek bir olay daha silmez.
        Hata(await Gonder($"/api/hakem/geri-al?k={k}", new { olayId = sonraki }), HttpStatusCode.Conflict, "son olay değişti");
        Assert.Equal(gordugu, Assert.Single(_canli.Durum(mac.Id).Olaylar).Id);
    }

    [Fact]
    public async Task HizSiniri_HakemAnahtariCihazKimligiDegistirerekAsilamaz()
    {
        var maclar = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.ToList();
        var k = _erisim.HakemAnahtari(maclar[0].Id);
        var skor = new { skor1 = 1, skor2 = 0, olaySayisi = 0 };
        await Gonder($"/api/hakem/baslat?k={k}");
        _saat.Ilerlet();

        for (int i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.OK, (await Gonder($"/api/hakem/anlik?k={k}", skor, $"h{i}", ilerlet: false)).Durum);
        Hata(await Gonder($"/api/hakem/anlik?k={k}", skor, "h10", ilerlet: false), HttpStatusCode.TooManyRequests, "Çok hızlı");

        // Başka maçın hakemi etkilenmez; bir saniye sonra bu bağlantı da yeniden yazabilir.
        Assert.Equal(HttpStatusCode.OK,
            (await Gonder($"/api/hakem/baslat?k={_erisim.HakemAnahtari(maclar[1].Id)}", cihaz: "h11", ilerlet: false)).Durum);
        Assert.Equal(HttpStatusCode.OK, (await Gonder($"/api/hakem/anlik?k={k}", skor, "h10")).Durum);
    }

    [Fact]
    public async Task Hakem_YenilenenBaglantininEskisiYazamaz()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var eski = _erisim.HakemAnahtari(mac.Id);
        var takip = _erisim.TakipAnahtari();

        var yeni = _erisim.HakemAnahtariniYenile(mac.Id);

        Assert.NotEqual(eski, yeni);
        Assert.Equal(yeni, _erisim.HakemAnahtari(mac.Id));
        Hata(await Gonder($"/api/hakem/baslat?k={eski}"), HttpStatusCode.Forbidden, "Bağlantı geçersiz");
        Hata(await Al($"/api/hakem?k={eski}"), HttpStatusCode.Forbidden, "Bağlantı geçersiz");
        Assert.Equal(HttpStatusCode.OK, (await Gonder($"/api/hakem/baslat?k={yeni}")).Durum);
        Assert.Equal(HttpStatusCode.OK, (await Al($"/api/ozet?k={takip}")).Durum);
        Assert.Throws<DogrulamaHatasi>(() => _erisim.HakemAnahtariniYenile(9999));
    }

    // ---- Oylar ve sürüm ----

    [Fact]
    public async Task OyVeTepki_YalnizcaKendiMacininSurumunuDegistirir()
    {
        var maclar = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.ToList();
        var k = _erisim.TakipAnahtari();
        string[] yollar =
        [
            "/api/ozet", $"/api/turnuva/{maclar[0].TurnuvaId}", $"/api/mac/{maclar[1].Id}", $"/api/mac/{maclar[0].Id}"
        ];
        var surumler = new List<long>();
        foreach (var yol in yollar)
            surumler.Add((await Al($"{yol}?k={k}")).Json.GetProperty("surum").GetInt64());

        await Gonder($"/api/mac/{maclar[0].Id}/oy?k={k}", new { takimId = maclar[0].Takim1Id });
        await Gonder($"/api/mac/{maclar[0].Id}/tepki?k={k}", new { emoji = "🔥" });

        for (int i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await Al($"{yollar[i]}?k={k}&v={surumler[i]}")).Durum);
        // Oylanan maçı açık tutan telefon yeni sayıları alır.
        var mac = await Al($"{yollar[3]}?k={k}&v={surumler[3]}");
        Assert.Equal(HttpStatusCode.OK, mac.Durum);
        Assert.Equal(1, mac.Json.GetProperty("taraftar").GetProperty("toplam").GetInt32());
        Assert.Equal(1, mac.Json.GetProperty("tepkiler").GetProperty("🔥").GetInt32());

        // Maçın kendisi değişince hepsi yenilenir.
        _canli.CanliBaslat(maclar[0].Id);
        for (int i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await Al($"{yollar[i]}?k={k}&v={surumler[i]}")).Durum);
    }

    [Fact]
    public async Task AyniAndaGelenTepkilerKaybolmazYanitKendiTepkisiniIcerir()
    {
        var mac = Lig(_ornek.LolId, _ornek.LolTakimIdleri).Maclar.First();
        var k = _erisim.TakipAnahtari();
        _saat.Ilerlet();

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, 40).Select(i =>
            Gonder($"/api/mac/{mac.Id}/tepki?k={k}", new { emoji = "👏" }, $"c{i}", ilerlet: false)));

        Assert.All(yanitlar, y => Assert.Equal(HttpStatusCode.OK, y.Durum));
        var sayilar = yanitlar.Select(y => y.Json.GetProperty("tepkiler").GetProperty("👏").GetInt32()).Order().ToList();
        // En geç i. sırada işlenen tepkinin yanıtı en az i tepki gösterir.
        Assert.All(sayilar.Select((sayi, i) => (sayi, i)), x => Assert.True(x.sayi >= x.i + 1));
        Assert.Equal(40, (await Al($"/api/mac/{mac.Id}?k={k}")).Json.GetProperty("tepkiler").GetProperty("👏").GetInt32());
    }

    [Fact]
    public async Task Onbellek_AyniSurumTekKezUretilir()
    {
        var onbellek = new YanitOnbellegi();
        long surum = 5;
        int uretim = 0;
        async Task<byte[]> Iste() => await onbellek.AlAsync("/x", () => Interlocked.Read(ref surum), s =>
        {
            Interlocked.Increment(ref uretim);
            Thread.Sleep(50);
            return BitConverter.GetBytes(s);
        }, default);

        var ilk = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => Task.Run(Iste)));

        Assert.Equal(1, uretim);
        Assert.All(ilk, y => Assert.Equal(5, BitConverter.ToInt64(y)));
        surum = 6;
        Assert.Equal(6, BitConverter.ToInt64(await Iste()));
        Assert.Equal(2, uretim);

        // Üretilemeyen yanıt saklanmaz, sonraki istek yeniden dener.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            onbellek.AlAsync("/y", () => 1, _ => throw new InvalidOperationException(), default));
        Assert.Equal([1], await onbellek.AlAsync("/y", () => 1, _ => [1], default));
    }

    // ---- Başvuru sınırları ----

    [Fact]
    public async Task Kayit_BirCihazDakikadaUcBasvuruYapar_BaskaTelefonlarEtkilenmez()
    {
        var turnuva = KayitliTurnuva(_ornek.LolId);
        var yol = $"/api/kayit?k={_kayit.KayitlariAc(turnuva.Id)}";
        object Takim(int i) => new { takimAdi = $"Takım {i}", kisaltma = $"T{i}", rozetRengi = "#112233" };

        for (int i = 1; i <= 3; i++)
        {
            // Reddedilen deneme (alınmış ad) hakkı tüketmez.
            Assert.Equal(HttpStatusCode.OK, (await Gonder(yol, Takim(i), "kaptan")).Durum);
            Hata(await Gonder(yol, new { takimAdi = "Çınar", kisaltma = "XX", rozetRengi = "#112233" }, "deneyen"), HttpStatusCode.BadRequest, "zaten var");
        }

        Hata(await Gonder(yol, Takim(4), "kaptan"), HttpStatusCode.TooManyRequests, "Bir dakika");
        // Aynı tünel adresinin arkasındaki sınıf arkadaşları başvurabilir.
        for (int i = 5; i <= 12; i++)
            Assert.Equal(HttpStatusCode.OK, (await Gonder(yol, Takim(i), $"telefon-{i}")).Durum);
        Assert.Equal(HttpStatusCode.OK, (await Gonder(yol, Takim(13), "deneyen")).Durum);

        for (int i = 0; i < 60; i++)
            _saat.Ilerlet();
        Assert.Equal(HttpStatusCode.OK, (await Gonder(yol, Takim(4), "kaptan")).Durum);
        Hata(await Gonder(yol, Takim(14), cihaz: null), HttpStatusCode.BadRequest, "Cihaz kimliği");
    }

    // ---- Sunucu ----

    [Fact]
    public async Task Sayfa_GomuluDosyalariVerir()
    {
        var sayfa = await _istemci.GetAsync("/?k=her-sey");

        Assert.Equal(HttpStatusCode.OK, sayfa.StatusCode);
        Assert.Equal("text/html", sayfa.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Lobi", await sayfa.Content.ReadAsStringAsync());
        Assert.Equal("no-referrer", sayfa.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal(HttpStatusCode.OK, (await _istemci.GetAsync("/index.html")).StatusCode);
        Hata(await Al("/yok.js"), HttpStatusCode.NotFound, "bulunamadı");
        Hata(await Al("/..%2f..%2fLobi.Web.dll"), HttpStatusCode.NotFound, "bulunamadı");
    }

    [Fact]
    public async Task Sayfa_DegismeyenDosyaYenidenIndirilmez()
    {
        using var yazi = await _istemci.GetAsync("/yazi/Archivo-degisken.woff2");
        using var ikon = await _istemci.GetAsync("/ikonlar/star.svg");
        using var sayfa = await _istemci.GetAsync("/");

        Assert.Equal("font/woff2", yazi.Content.Headers.ContentType?.MediaType);
        Assert.Equal("image/svg+xml", ikon.Content.Headers.ContentType?.MediaType);
        Assert.Equal(TimeSpan.FromDays(1), yazi.Headers.CacheControl?.MaxAge);
        Assert.Equal(TimeSpan.FromDays(1), ikon.Headers.CacheControl?.MaxAge);
        Assert.True(sayfa.Headers.CacheControl?.NoCache);
        Assert.NotEqual(yazi.Headers.ETag, ikon.Headers.ETag);

        // Sayfa her açılışta sorulur; elindeki güncelse gövdesiz 304 alır.
        using var tekrar = new HttpRequestMessage(HttpMethod.Get, "/");
        tekrar.Headers.IfNoneMatch.Add(sayfa.Headers.ETag!);
        using var yanit = await _istemci.SendAsync(tekrar);
        Assert.Equal(HttpStatusCode.NotModified, yanit.StatusCode);
        Assert.Empty(await yanit.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Davet_KarekoduYalnizcaDavetAnahtariylaVerilir()
    {
        var kayit = _kayit.KayitlariAc(KayitliTurnuva(_ornek.LolId).Id);
        var davet = _kayit.BasvuruOlustur(kayit, new BasvuruIstegi("Karekod", "KRK", "#112233")).TakimDavetAnahtari;

        using var qr = await _istemci.GetAsync($"/api/takim-davet/qr?k={davet}&adres=https://ornek.trycloudflare.com");
        Assert.Equal(HttpStatusCode.OK, qr.StatusCode);
        Assert.Equal("image/svg+xml", qr.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("<svg", await qr.Content.ReadAsStringAsync());

        Hata(await Al($"/api/takim-davet/qr?k={kayit}&adres=https://ornek.com"), HttpStatusCode.Forbidden, "Bağlantı geçersiz");
        foreach (var adres in new[] { "", "ornek", "javascript:alert(1)", "https://" + new string('a', 201) })
            Hata(await Al($"/api/takim-davet/qr?k={davet}&adres={adres}"), HttpStatusCode.BadRequest, "İstek okunamadı");
    }

    [Fact]
    public async Task Sunucu_YalnizcaYerelAdreseBaglanirDoluPortuAtlarVeDurur()
    {
        Assert.True(_sunucu.Calisiyor);
        Assert.Null(_sunucu.AgAdresi);
        var dinleyenler = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()
            .Where(u => u.Port == _sunucu.Port).Select(u => u.Address).ToList();
        Assert.Equal([IPAddress.Loopback], dinleyenler);

        using var dolu = new TcpListener(IPAddress.Loopback, 0);
        dolu.Start();
        int doluPort = ((IPEndPoint)dolu.LocalEndpoint).Port;
        await using var ikinci = new LobiSunucusu();
        await ikinci.BaslatAsync(doluPort);
        Assert.True(ikinci.Port > doluPort);
        Assert.Equal($"http://127.0.0.1:{ikinci.Port}", ikinci.YerelAdres);
        using var istemci = new HttpClient();
        Assert.Equal(HttpStatusCode.OK, (await istemci.GetAsync(ikinci.YerelAdres)).StatusCode);

        await ikinci.DurdurAsync();
        await ikinci.DurdurAsync();

        Assert.False(ikinci.Calisiyor);
        await Assert.ThrowsAsync<HttpRequestException>(() => istemci.GetAsync(ikinci.YerelAdres));
    }

    // ---- Yardımcılar ----

    private sealed record Yanit(HttpStatusCode Durum, string Metin)
    {
        public JsonElement Json => JsonDocument.Parse(Metin).RootElement;
    }

    private async Task<Yanit> Al(string yol)
    {
        using var yanit = await _istemci.GetAsync(yol);
        return new Yanit(yanit.StatusCode, await yanit.Content.ReadAsStringAsync());
    }

    /// <summary>POST gönderir; hız sınırı testleri dışında saat ilerletilir ki sınır araya girmesin.</summary>
    private async Task<Yanit> Gonder(
        string yol, object? govde = null, string? cihaz = "telefon-1", bool ilerlet = true, string? tunelAdresi = null)
    {
        if (ilerlet)
            _saat.Ilerlet();

        using var istek = new HttpRequestMessage(HttpMethod.Post, yol);
        if (govde is not null)
            istek.Content = new StringContent(JsonSerializer.Serialize(govde), Encoding.UTF8, "application/json");
        if (cihaz is not null)
            istek.Headers.Add("X-Cihaz", cihaz);
        if (tunelAdresi is not null)
            istek.Headers.Add("CF-Connecting-IP", tunelAdresi);

        using var yanit = await _istemci.SendAsync(istek);
        return new Yanit(yanit.StatusCode, await yanit.Content.ReadAsStringAsync());
    }

    private static void Hata(Yanit yanit, HttpStatusCode durum, string parca)
    {
        Assert.True(durum == yanit.Durum, $"{(int)durum} beklendi, gelen {(int)yanit.Durum}: {yanit.Metin}");
        Assert.Contains(parca, yanit.Json.GetProperty("hata").GetString());
    }

    private Turnuva Lig(int oyunId, IReadOnlyList<int> takimlar, int? seri = null) =>
        _turnuvalar.Olustur(Istek(TurnuvaFormati.Lig, oyunId, takimlar) with { SeriUzunlugu = seri });

    private Turnuva Eleme(int oyunId, IReadOnlyList<int> takimlar) =>
        _turnuvalar.Olustur(Istek(TurnuvaFormati.Eleme, oyunId, takimlar));

    private Turnuva KayitliTurnuva(int oyunId) =>
        _turnuvalar.KayitliOlustur(Istek(TurnuvaFormati.Eleme, oyunId, []) with { Kontenjan = 8 });

    private (int Turnuva, int Sampiyon) Sampiyonlu()
    {
        var turnuva = Lig(_ornek.LolId, _ornek.LolTakimIdleri);
        var idler = turnuva.Maclar.Select(m => (m.Id, m.Takim1Id, m.Takim2Id)).ToList();
        int sampiyon = _ornek.LolTakimIdleri[0];
        foreach (var (id, takim1, takim2) in idler)
            _maclar.SonucGir(id, takim2 == sampiyon ? 0 : 2, takim2 == sampiyon ? 2 : 0);
        return (turnuva.Id, sampiyon);
    }

    private TurnuvaIstegi Istek(TurnuvaFormati format, int oyunId, IReadOnlyList<int> takimlar) => new(
        $"Web Kupası {++_turnuvaSayaci}",
        oyunId,
        format,
        new DateTime(2026, 1, 10),
        OdulHavuzu: 0,
        CiftDevreli: false,
        takimlar,
        KuraCek: false);

    private List<int> Oyuncular(int takimId)
    {
        using var db = _veritabani.Context();
        return db.Oyuncular.Where(o => o.TakimId == takimId).OrderBy(o => o.Id).Select(o => o.Id).ToList();
    }

    /// <summary>Yalnızca elle ilerleyen saat: hız sınırı testleri makinenin hızına bağlı olmaz.</summary>
    private sealed class DurmusSaat : TimeProvider
    {
        private long _an;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Read(ref _an);

        public void Ilerlet() => Interlocked.Add(ref _an, TimeSpan.TicksPerSecond);
    }
}
