using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Lobi.Entities;
using Lobi.Web;

namespace Lobi.Testler;

/// <summary>
/// Sunucu ve tünelin ortak sahibi. Tünel yerine derlenen sahte program, yerel ağ yerine 127.0.0.2 kullanılır:
/// hiçbir test ağa ya da internete açılmaz.
/// </summary>
public sealed class WebYayiniTestleri(SahteCloudflared sahte) : IClassFixture<SahteCloudflared>, IDisposable
{
    private const string SahteAdres = "https://sahte-test-tuneli.trycloudflare.com";
    private static readonly IPAddress SahteAg = IPAddress.Parse("127.0.0.2");

    private readonly TestVeritabani _veritabani = new();
    private readonly string _klasor = Directory.CreateTempSubdirectory("lobi-yayin-").FullName;
    private WebYayini? _yayin;

    public void Dispose()
    {
        _yayin?.Kapat();
        SahteCloudflared.Sil(_klasor);
        _veritabani.Dispose();
    }

    [Fact]
    public async Task Hazirla_YalnizcaBuBilgisayardaAcilir()
    {
        var yayin = Yayin();
        Assert.Null(yayin.Baglanti(ErisimTuru.Takip, "abc"));

        await yayin.HazirlaAsync();

        Assert.True(yayin.SunucuCalisiyor);
        Assert.False(yayin.TelefonaAcik);
        Assert.Matches(@"^http://127\.0\.0\.1:\d+/\?k=abc#/kayit$", yayin.Baglanti(ErisimTuru.Kayit, "abc"));
        Assert.Null(yayin.TelefonBaglantisi(ErisimTuru.Kayit, "abc"));
        Assert.DoesNotContain(Dinlenenler(yayin), ip => !IPAddress.Loopback.Equals(ip));
    }

    [Fact]
    public async Task Internet_AcilincaBaglantilarTunelAdresineGecer_KapanincaDoner()
    {
        sahte.Kur(_klasor, "adres");
        var yayin = Yayin();
        int bildirim = 0;
        yayin.Degisti += () => Interlocked.Increment(ref bildirim);

        await yayin.InterneteAcAsync();

        Assert.Null(yayin.Hata);
        Assert.False(yayin.Aciliyor);
        Assert.Equal($"{SahteAdres}/?k=abc", yayin.TelefonBaglantisi(ErisimTuru.Takip, "abc"));
        Assert.True(bildirim > 0);

        await yayin.InternettenKapatAsync();

        Assert.False(yayin.TelefonaAcik);
        Assert.True(yayin.SunucuCalisiyor);
        Assert.Null(yayin.Hata); // kullanıcının kendi kapattığı tünel hata değildir
    }

    [Fact]
    public async Task Internet_VazgecilinceHataSayilmaz()
    {
        sahte.Kur(_klasor, "sessiz");
        var yayin = Yayin();

        var acma = yayin.InterneteAcAsync();
        await Bekle(() => yayin.Asama == "Tünel açılıyor...");
        Assert.True(yayin.Aciliyor);
        yayin.Vazgec();
        await acma;

        Assert.False(yayin.Aciliyor);
        Assert.Null(yayin.Hata);
        Assert.Null(yayin.Asama);
    }

    [Fact]
    public async Task Internet_AcilamazsaHataKalir_YenidenDenenebilir()
    {
        File.WriteAllBytes(Path.Combine(_klasor, "cloudflared.exe"), []);
        var yayin = Yayin();
        await yayin.InterneteAcAsync();
        Assert.NotNull(yayin.Hata);

        File.Delete(Path.Combine(_klasor, "cloudflared.exe"));
        sahte.Kur(_klasor, "adres");
        await yayin.InterneteAcAsync();

        Assert.Null(yayin.Hata);
        Assert.Equal(SahteAdres, yayin.InternetAdresi);
    }

    [Fact]
    public async Task YerelAg_AyniPortlaAcilirVeKapanir()
    {
        var yayin = Yayin();
        await yayin.HazirlaAsync();
        string yerel = yayin.Adres;

        await yayin.YerelAgAsync(true);

        Assert.Null(yayin.Hata);
        Assert.True(yayin.YerelAgAcik);
        Assert.Equal(yerel.Replace("127.0.0.1", "127.0.0.2"), yayin.Adres);
        Assert.StartsWith(yayin.Adres, yayin.TelefonBaglantisi(ErisimTuru.Takip, "abc"));
        using (var istemci = new HttpClient())
        {
            Assert.Equal(HttpStatusCode.OK, (await istemci.GetAsync(yayin.Adres)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await istemci.GetAsync(yerel)).StatusCode); // tünel buradan bağlanır
        }

        await yayin.YerelAgAsync(false);

        Assert.False(yayin.TelefonaAcik);
        Assert.Equal(yerel, yayin.Adres);
        Assert.DoesNotContain(Dinlenenler(yayin), ip => !IPAddress.Loopback.Equals(ip));
    }

    [Fact]
    public async Task YerelAgVeInternetBirlikteyse_InternetAdresiKullanilir_TunelKopmaz()
    {
        sahte.Kur(_klasor, "adres");
        var yayin = Yayin();
        await yayin.InterneteAcAsync();

        await yayin.YerelAgAsync(true);

        Assert.True(yayin.YerelAgAcik);
        Assert.Equal(SahteAdres, yayin.Adres);
        await yayin.InternettenKapatAsync();
        Assert.StartsWith("http://127.0.0.2:", yayin.Adres);
    }

    [Fact]
    public async Task Internet_BaglantiKurulamazsaKarekodDururAmaUyarir()
    {
        sahte.Kur(_klasor, "bagsiz");
        var yayin = Yayin(TimeSpan.FromSeconds(1));

        await yayin.InterneteAcAsync();

        Assert.Null(yayin.Hata);
        Assert.False(yayin.InternetBagli);
        Assert.Equal($"{SahteAdres}/?k=abc", yayin.TelefonBaglantisi(ErisimTuru.Takip, "abc"));
        Assert.Contains("engelliyor olabilir", yayin.Uyari);
        Assert.Contains("mobil veri", yayin.Uyari);

        // Tünel çalışmıyorken yerel ağ açılırsa karekod çalışan adresi gösterir.
        await yayin.YerelAgAsync(true);
        Assert.StartsWith("http://127.0.0.2:", yayin.Adres);
        Assert.Null(yayin.Uyari);

        SahteCloudflared.Yazdir(_klasor, Kuruldu);
        await Bekle(() => yayin.InternetBagli);
        Assert.Equal(SahteAdres, yayin.Adres);
        Assert.Null(yayin.Uyari);
    }

    [Fact]
    public async Task Internet_KopuncaUyarirTuneliKapatmaz_DoninceUyariKalkar()
    {
        sahte.Kur(_klasor, "adres");
        var yayin = Yayin();
        await yayin.InterneteAcAsync();
        Assert.True(yayin.InternetBagli);
        Assert.Null(yayin.Uyari);
        int bildirim = 0;
        yayin.Degisti += () => Interlocked.Increment(ref bildirim);

        SahteCloudflared.Yazdir(_klasor, "2026-12-28T10:05:00Z INF Retrying connection in up to 1s connIndex=0 event=0 ip=198.41.192.7");
        await Bekle(() => yayin.Uyari is not null);

        Assert.Contains("koptu", yayin.Uyari);
        Assert.Equal(SahteAdres, yayin.InternetAdresi);
        await Bekle(() => bildirim == 1);

        SahteCloudflared.Yazdir(_klasor, Kuruldu);
        await Bekle(() => yayin.Uyari is null && bildirim == 2);
    }

    [Fact]
    public async Task KapananYayinYenidenBaslamaz()
    {
        var yayin = Yayin();
        await yayin.HazirlaAsync();
        yayin.Kapat();

        await yayin.HazirlaAsync();
        await yayin.YerelAgAsync(true);
        await yayin.InterneteAcAsync();

        Assert.False(yayin.SunucuCalisiyor);
        Assert.False(yayin.TelefonaAcik);
    }

    private const string Kuruldu =
        "2026-12-28T10:00:01Z INF Registered tunnel connection connIndex=0 connection=5c0f event=0 ip=198.41.192.7 location=ist01 protocol=quic";

    private WebYayini Yayin(TimeSpan? baglantiBekleme = null) => _yayin = new WebYayini(
        new TunelYoneticisi(_klasor, baglantiBekleme: baglantiBekleme, yayinda: (_, _) => Task.FromResult<bool?>(true)),
            new LobiSunucusu(agAdresi: SahteAg));

    private static List<IPAddress> Dinlenenler(WebYayini yayin) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()
            .Where(u => u.Port == new Uri(yayin.Adres).Port && u.AddressFamily == AddressFamily.InterNetwork)
            .Select(u => u.Address).ToList();

    private static async Task Bekle(Func<bool> kosul)
    {
        for (int i = 0; i < 100 && !kosul(); i++)
            await Task.Delay(50);
        Assert.True(kosul());
    }
}
