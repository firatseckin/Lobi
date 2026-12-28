using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Lobi.Business;
using Lobi.Entities;
using Lobi.Web.Modeller;
using Lobi.Web.Uclar;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Net.Http.Headers;

namespace Lobi.Web;

/// <summary>
/// Lobi sürecinin içindeki küçük web sunucusu: gömülü telefon sayfasını ve onun JSON uçlarını sunar.
/// Varsayılan olarak yalnızca 127.0.0.1'e bağlanır (güvenlik duvarı izni gerekmez; tünel buraya bağlanır).
/// İstek adresleri erişim anahtarı taşıdığı için hiçbir günlük sağlayıcısı kurulmaz.
/// </summary>
public sealed class LobiSunucusu : IAsyncDisposable
{
    public const int VarsayilanPort = 5080;

    /// <summary>Bir POST gövdesinin en fazla boyutu (bayt).</summary>
    public const int GovdeSiniri = 4096;

    // Kestrel'in kendi sınırı daha yüksektir: sınırı biraz aşan gövdenin kalanı okunup atılabilsin ki
    // telefon bağlantı hatası yerine Türkçe yanıtı alsın. Bunu da aşanın bağlantısı kesilir.
    private const int BaglantiKesmeSiniri = 64 * 1024;

    private const int PortDenemeSayisi = 20;

    private readonly SemaphoreSlim _sira = new(1, 1);
    private readonly HizSiniri _hizSiniri;
    private readonly BasvuruSiniri _basvuruSiniri;
    private readonly IPAddress? _agAdresi;
    private WebApplication? _uygulama;

    /// <param name="saat">Hız sınırının saati; verilmezse sistem saati (testler için).</param>
    /// <param name="agAdresi">
    /// Yerel ağa açılınca bütün arayüzler yerine 127.0.0.1 ile birlikte bağlanılacak adres (testler için).
    /// </param>
    public LobiSunucusu(TimeProvider? saat = null, IPAddress? agAdresi = null)
    {
        _hizSiniri = new HizSiniri(saat ?? TimeProvider.System);
        _basvuruSiniri = new BasvuruSiniri(saat ?? TimeProvider.System);
        _agAdresi = agAdresi;
    }

    /// <summary>Son başlatmada dinlenen port.</summary>
    public int Port { get; private set; }

    public string YerelAdres => $"http://127.0.0.1:{Port}";

    /// <summary>Aynı ağdaki telefonların kullanacağı adres; yerel ağa açılmadıysa ya da ağ yoksa null.</summary>
    public string? AgAdresi { get; private set; }

    public bool Calisiyor => _uygulama is not null;

    /// <summary>Bilgisayar telefonların erişebileceği bir ağa bağlı mı.</summary>
    public bool AgVar => (_agAdresi ?? AgIpAdresi()) is not null;

    /// <summary>
    /// Sunucuyu başlatır; çalışıyorsa yeni ayarlarla yeniden başlatır. <paramref name="tercihPort"/> doluysa
    /// sonraki boş port denenir, 0 ise işletim sistemi seçer. <paramref name="yerelAg"/> true ise tüm ağ
    /// arayüzlerine bağlanır (Windows güvenlik duvarı izin isteyebilir).
    /// </summary>
    public async Task BaslatAsync(int tercihPort = VarsayilanPort, bool yerelAg = false)
    {
        await _sira.WaitAsync().ConfigureAwait(false);
        try
        {
            await KapatAsync().ConfigureAwait(false);

            var dinlenenler = IPGlobalProperties.GetIPGlobalProperties()
                .GetActiveTcpListeners().Select(u => u.Port).ToHashSet();
            int sonPort = tercihPort == 0 ? 0 : Math.Min(tercihPort + PortDenemeSayisi - 1, IPEndPoint.MaxPort);
            for (int port = tercihPort; port <= sonPort; port++)
            {
                // Windows aynı porta farklı adreslerden bağlanmaya izin verebildiği için önce bakılır.
                if (port != 0 && dinlenenler.Contains(port))
                    continue;

                var uygulama = Olustur(port, yerelAg);
                try
                {
                    await uygulama.StartAsync().ConfigureAwait(false);
                }
                catch (Exception hata) when (hata is IOException or SocketException)
                {
                    // Arada başkası aldı ya da Windows bu portu ayırmış.
                    await uygulama.DisposeAsync().ConfigureAwait(false);
                    continue;
                }

                _uygulama = uygulama;
                Port = new Uri(uygulama.Urls.First()).Port;
                AgAdresi = yerelAg && (_agAdresi ?? AgIpAdresi()) is { } ip ? $"http://{ip}:{Port}" : null;
                return;
            }

            throw new IOException($"Web sunucusu başlatılamadı: {tercihPort}-{sonPort} arasında boş port yok.");
        }
        finally
        {
            _sira.Release();
        }
    }

    /// <summary>Sunucuyu durdurur; çalışmıyorsa bir şey yapmaz.</summary>
    public async Task DurdurAsync()
    {
        await _sira.WaitAsync().ConfigureAwait(false);
        try
        {
            await KapatAsync().ConfigureAwait(false);
        }
        finally
        {
            _sira.Release();
        }
    }

    public async ValueTask DisposeAsync() => await DurdurAsync().ConfigureAwait(false);

    private async Task KapatAsync()
    {
        if (_uygulama is not { } uygulama)
            return;

        _uygulama = null;
        AgAdresi = null;
        await uygulama.StopAsync().ConfigureAwait(false);
        await uygulama.DisposeAsync().ConfigureAwait(false);
    }

    private WebApplication Olustur(int port, bool yerelAg)
    {
        // Boş kurucu: appsettings.json ya da ASPNETCORE_ değişkenleri bağlanılan adresi değiştiremez.
        var kurucu = WebApplication.CreateEmptyBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ContentRootPath = AppContext.BaseDirectory
        });
        kurucu.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = BaglantiKesmeSiniri;
            kestrel.Listen(yerelAg && _agAdresi is null ? IPAddress.Any : IPAddress.Loopback, port);
            if (yerelAg && _agAdresi is not null)
                kestrel.Listen(_agAdresi, port);
        });
        kurucu.Services.AddRoutingCore();
        // ASP.NET'in varsayılanı '<' gibi karakterleri olduğu gibi yazar; burada kaçışlı yazılır,
        // Türkçe harfler okunur kalır.
        kurucu.Services.ConfigureHttpJsonOptions(o =>
            o.SerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All));
        kurucu.Services.AddSingleton<YanitOnbellegi>();
        kurucu.Services.AddSingleton(_basvuruSiniri);
        kurucu.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(2));

        var uygulama = kurucu.Build();
        uygulama.Use(HatalariYakala);
        uygulama.Use(PostlariSinirla);
        uygulama.TakipUclariniEkle();
        uygulama.KayitUclariniEkle();
        uygulama.HakemUclariniEkle();
        SayfayiEkle(uygulama);
        return uygulama;
    }

    private static async Task HatalariYakala(HttpContext istek, RequestDelegate sonraki)
    {
        var basliklar = istek.Response.Headers;
        basliklar.CacheControl = "no-store";
        basliklar.XContentTypeOptions = "nosniff";
        // Sayfanın adresinde erişim anahtarı vardır; yayın bağlantısı gibi dış adreslere sızmasın.
        basliklar["Referrer-Policy"] = "no-referrer";

        try
        {
            using (DegisiklikYayini.WebdenKapsami())
                await sonraki(istek);
        }
        catch (Exception hata) when (!istek.Response.HasStarted && !istek.RequestAborted.IsCancellationRequested)
        {
            var (durum, mesaj) = Yanit(hata);
            istek.Response.StatusCode = durum;
            await istek.Response.WriteAsJsonAsync(new HataYaniti(mesaj));
        }
    }

    /// <summary>Hatanın durum kodu ve telefona gidecek mesajı. Beklenmeyen hatanın ayrıntısı gitmez.</summary>
    private static (int Durum, string Mesaj) Yanit(Exception hata)
    {
        switch (hata)
        {
            case DogrulamaHatasi dogrulama:
                int kod = dogrulama.Tur switch
                {
                    HataTuru.Cakisma => StatusCodes.Status409Conflict,
                    HataTuru.Bulunamadi => StatusCodes.Status404NotFound,
                    _ => StatusCodes.Status400BadRequest
                };
                return (kod, dogrulama.Message);
            case WebHatasi web:
                return (web.Durum, web.Message);
            case BadHttpRequestException bozuk:
                return (bozuk.StatusCode,
                    bozuk.StatusCode == StatusCodes.Status413PayloadTooLarge ? Ortak.CokBuyuk : Ortak.Okunamadi);
        }

        if (VeritabaniMesgul(hata))
            return (StatusCodes.Status503ServiceUnavailable, "Sunucu şu an meşgul. Birkaç saniye sonra tekrar deneyin.");

        Trace.TraceError($"Web isteği başarısız: {hata}");
        return (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu. Tekrar deneyin.");
    }

    /// <summary>Veritabanı bekleme süresi boyunca kilitli kaldı mı (SQLITE_BUSY ya da SQLITE_LOCKED).</summary>
    private static bool VeritabaniMesgul(Exception? hata)
    {
        for (; hata is not null; hata = hata.InnerException)
        {
            if (hata is SqliteException { SqliteErrorCode: 5 or 6 })
                return true;
        }

        return false;
    }

    private Task PostlariSinirla(HttpContext istek, RequestDelegate sonraki)
    {
        if (HttpMethods.IsPost(istek.Request.Method))
        {
            if (!_hizSiniri.IzinVer(istek.Request.Headers["X-Cihaz"], IstemciAdresi(istek), HakemAnahtari(istek)))
            {
                istek.Response.Headers.RetryAfter = "1";
                throw new WebHatasi(StatusCodes.Status429TooManyRequests,
                    "Çok hızlı istek gönderiyorsunuz. Bir saniye bekleyin.");
            }

            // Uzunluğu baştan bildirilmeyen gövde okunurken sınırlanır (Ortak.Govde).
            if (istek.Request.ContentLength > GovdeSiniri)
                throw new WebHatasi(StatusCodes.Status413PayloadTooLarge, Ortak.CokBuyuk);
        }

        return sonraki(istek);
    }

    /// <summary>Hakem ucuna gelen isteğin geçerli (açık) hakem anahtarı; öyle bir istek değilse null.</summary>
    private static string? HakemAnahtari(HttpContext istek) =>
        istek.Request.Path.StartsWithSegments("/api/hakem") ? Ortak.GecerliHakemAnahtari(istek) : null;

    /// <summary>
    /// Hız sınırında sayılacak adres. Tünelden gelen istek bu bilgisayardan bağlanır ve telefonun adresini
    /// CF-Connecting-IP başlığında taşır; ağdan doğrudan bağlanan bir istemcinin başlığına güvenilmez.
    /// </summary>
    private static string IstemciAdresi(HttpContext istek)
    {
        var uzak = istek.Connection.RemoteIpAddress;
        if (uzak is null || IPAddress.IsLoopback(uzak))
        {
            var tunel = istek.Request.Headers["CF-Connecting-IP"].ToString();
            if (tunel.Length > 0)
                return tunel[..Math.Min(tunel.Length, 64)];
        }

        return uzak?.ToString() ?? string.Empty;
    }

    /// <summary>Gömülü wwwroot dosyalarını sunar; eşleşen uç ya da dosya yoksa 404.</summary>
    private static void SayfayiEkle(WebApplication uygulama)
    {
        const string kok = "wwwroot/";
        var derleme = typeof(LobiSunucusu).Assembly;
        // Yalnızca gömülü adlar sunulur; istekteki yol dosya sistemine hiç gitmez.
        var dosyalar = derleme.GetManifestResourceNames()
            .Select(ad => (Ad: ad, Yol: ad.Replace('\\', '/')))
            .Where(x => x.Yol.StartsWith(kok, StringComparison.Ordinal))
            .ToDictionary(x => x.Yol[kok.Length..], x => (x.Ad, Etiket: Etiket(derleme, x.Ad)));
        var turler = new FileExtensionContentTypeProvider();

        uygulama.MapFallback("{**yol}", (HttpContext istek, string? yol) =>
        {
            yol = string.IsNullOrEmpty(yol) ? "index.html" : yol;
            if (!HttpMethods.IsGet(istek.Request.Method) || !dosyalar.TryGetValue(yol, out var dosya))
                throw new WebHatasi(StatusCodes.Status404NotFound, "Aradığınız sayfa bulunamadı.");

            // Yazı tipi, ikon ve logo telefonda bir gün saklanır. Sayfa ve kodu her açılışta sorulur ama
            // değişmediyse (ETag) yeniden indirilmez.
            istek.Response.Headers.CacheControl =
                yol.StartsWith("yazi/", StringComparison.Ordinal)
                || yol.StartsWith("ikonlar/", StringComparison.Ordinal)
                || yol.EndsWith(".png", StringComparison.Ordinal)
                    ? "public, max-age=86400"
                    : "no-cache";
            var tur = turler.TryGetContentType(yol, out var bulunan) ? bulunan : "application/octet-stream";
            if (tur.StartsWith("text/", StringComparison.Ordinal))
                tur += "; charset=utf-8";
            return Results.Stream(derleme.GetManifestResourceStream(dosya.Ad)!, tur, entityTag: dosya.Etiket);
        });
    }

    /// <summary>Gömülü dosyanın içeriğinden üretilen ETag.</summary>
    private static EntityTagHeaderValue Etiket(Assembly derleme, string ad)
    {
        using var akis = derleme.GetManifestResourceStream(ad)!;
        return new EntityTagHeaderValue($"\"{Convert.ToHexString(SHA256.HashData(akis), 0, 8)}\"");
    }

    /// <summary>Ağ geçidi olan ilk etkin arayüzün IPv4 adresi.</summary>
    private static IPAddress? AgIpAdresi() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(a => a.OperationalStatus == OperationalStatus.Up
                && a.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .Select(a => a.GetIPProperties())
            // Sanal bağdaştırıcıların (VM, WSL) ağ geçidi olmaz; telefon onlara erişemez.
            .OrderByDescending(o => o.GatewayAddresses.Any(g =>
                g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
            .SelectMany(o => o.UnicastAddresses)
            .Select(u => u.Address)
            .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip));
}
