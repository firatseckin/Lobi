using System.Diagnostics;
using System.Net;
using Lobi.Web;

namespace Lobi.Testler;

/// <summary>
/// Cloudflare tüneli gerçek cloudflared olmadan sınanır: geçici klasöre derlenen sahte program onun yerine
/// geçer, indirme de bellekteki sahte yanıtlardan gelir. Hiçbir test ağa çıkmaz ve tünel açmaz.
/// </summary>
public sealed class TunelTestleri(SahteCloudflared sahte) : IClassFixture<SahteCloudflared>, IDisposable
{
    private const string SahteAdres = "https://sahte-test-tuneli.trycloudflare.com";

    private readonly string _klasor = Directory.CreateTempSubdirectory("lobi-tunel-").FullName;

    private string Exe => Path.Combine(_klasor, "cloudflared.exe");

    public void Dispose() => SahteCloudflared.Sil(_klasor);

    // ---- Adres ----

    [Theory]
    [InlineData("2026-12-27T18:00:00Z INF |  https://kirmizi-mavi-yesil-42.trycloudflare.com                     |", "https://kirmizi-mavi-yesil-42.trycloudflare.com")]
    [InlineData("INF +  Your quick Tunnel: https://a-b.trycloudflare.com", "https://a-b.trycloudflare.com")]
    public void AdresiBul_CloudflaredSatirindanAdresAlir(string satir, string beklenen) =>
        Assert.Equal(beklenen, TunelYoneticisi.AdresiBul(satir));

    [Theory]
    [InlineData("")]
    [InlineData("2026-12-27T18:00:00Z INF Requesting new quick Tunnel on trycloudflare.com...")]
    [InlineData("INF Thank you for trying Cloudflare Tunnel. https://developers.cloudflare.com/cloudflare-one/")]
    [InlineData("http://sifresiz.trycloudflare.com")]
    // Bağlantı kurulamayınca yazılan hata satırı: api.trycloudflare.com tünel adresi değildir.
    [InlineData("ERR failed to request quick Tunnel: Post \"https://api.trycloudflare.com/tunnel\": context deadline exceeded")]
    public void AdresiBul_IlgisizSatirdaNull(string satir) => Assert.Null(TunelYoneticisi.AdresiBul(satir));

    // ---- Süreç ----

    [Fact]
    public async Task Baslat_ExeCalismazsaHataDonerAsilmaz()
    {
        File.WriteAllBytes(Exe, []);
        using var tunel = Yonetici();
        var sure = Stopwatch.StartNew();

        var sonuc = await tunel.BaslatAsync(5080, null, default).WaitAsync(TimeSpan.FromSeconds(35));

        Assert.False(sonuc.Basarili);
        Assert.Null(sonuc.Adres);
        Assert.Contains("çalıştırılamadı", sonuc.Hata);
        Assert.Null(tunel.Adres);
        Assert.True(sure.Elapsed < TimeSpan.FromSeconds(35));
    }

    [Fact]
    public async Task Baslat_AdresiVerirVeDurdurSurecAgaciniKapatir()
    {
        sahte.Kur(_klasor, "adres");
        using var tunel = Yonetici();
        var bildirilen = new List<string?>();
        tunel.AdresDegisti += bildirilen.Add;

        var sonuc = await tunel.BaslatAsync(5123, null, default);

        Assert.Equal(new TunelSonucu(true, SahteAdres, null), sonuc);
        Assert.Equal(SahteAdres, tunel.Adres);
        // Sunucu yalnızca 127.0.0.1'i dinler; "localhost" IPv6'ya gidebilirdi.
        Assert.Equal("tunnel --url http://127.0.0.1:5123 --no-autoupdate",
            File.ReadAllText(Path.Combine(_klasor, "argumanlar.txt")));
        var (surec, cocuk) = Pidler();
        Assert.True(Calisiyor(surec) && Calisiyor(cocuk));

        tunel.Durdur();
        tunel.Durdur();

        Assert.Null(tunel.Adres);
        Assert.True(Kapandi(surec), "cloudflared açık kaldı");
        Assert.True(Kapandi(cocuk), "cloudflared'in alt süreci açık kaldı");
        Assert.Equal([SahteAdres, null], bildirilen);
    }

    [Fact]
    public async Task Baslat_AdresGelmezseSureciKapatirHataDoner()
    {
        sahte.Kur(_klasor, "sessiz");
        using var tunel = Yonetici(TimeSpan.FromSeconds(5));

        var sonuc = await tunel.BaslatAsync(5080, null, default).WaitAsync(TimeSpan.FromSeconds(35));

        Assert.False(sonuc.Basarili);
        Assert.Contains("5 saniye içinde açılamadı", sonuc.Hata);
        Assert.Null(tunel.Adres);
        Assert.True(Kapandi(Pidler().Surec), "cloudflared açık kaldı");
    }

    [Fact]
    public async Task Baslat_SurecKapanirsaSureDolmadanHataDoner()
    {
        sahte.Kur(_klasor, "kapan");
        using var tunel = Yonetici();

        var sonuc = await tunel.BaslatAsync(5080, null, default).WaitAsync(TimeSpan.FromSeconds(20));

        Assert.False(sonuc.Basarili);
        Assert.Contains("kapandı", sonuc.Hata);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Baslat_SurerkenDurdurVeyaIptalSureciKapatir(bool durdurIle)
    {
        sahte.Kur(_klasor, "sessiz");
        using var tunel = Yonetici();
        using var iptal = new CancellationTokenSource();

        var baslatma = tunel.BaslatAsync(5080, null, iptal.Token);
        await Bekle(() => File.Exists(Path.Combine(_klasor, "pidler.txt")));
        var surec = Pidler().Surec;
        if (durdurIle)
            tunel.Durdur();
        else
            iptal.Cancel();
        var sonuc = await baslatma.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.False(sonuc.Basarili);
        Assert.Contains("iptal", sonuc.Hata);
        Assert.True(Kapandi(surec), "cloudflared açık kaldı");
    }

    [Fact]
    public async Task Baslat_YenidenCagrilirsaEskiSureciKapatir()
    {
        sahte.Kur(_klasor, "adres");
        using var tunel = Yonetici();
        await tunel.BaslatAsync(5080, null, default);
        var ilk = Pidler().Surec;

        var sonuc = await tunel.BaslatAsync(5081, null, default);

        Assert.True(sonuc.Basarili, sonuc.Hata);
        Assert.True(Kapandi(ilk), "eski cloudflared açık kaldı");
        Assert.True(Calisiyor(Pidler().Surec));
        tunel.Dispose();
        Assert.True(Kapandi(Pidler().Surec), "cloudflared açık kaldı");
    }

    [Fact]
    public async Task SurecKendiKapanirsaAdresSilinir()
    {
        sahte.Kur(_klasor, "adres");
        using var tunel = Yonetici();
        var silindi = new TaskCompletionSource();
        tunel.AdresDegisti += adres =>
        {
            if (adres is null)
                silindi.TrySetResult();
        };
        await tunel.BaslatAsync(5080, null, default);
        var (surec, cocuk) = Pidler();

        using (var disaridan = Process.GetProcessById(surec))
            disaridan.Kill();
        await silindi.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Null(tunel.Adres);
        Assert.True(Kapandi(cocuk), "cloudflared'in alt süreci açık kaldı");
    }

    // ---- İndirme ----

    [Fact]
    public async Task Indirme_ResmiAdrestenIndirilipCalistirilir()
    {
        var program = sahte.Baytlar();
        File.WriteAllText(Path.Combine(_klasor, "davranis.txt"), "adres");
        var indirme = new SahteIndirme(() => new HttpResponseMessage { Content = new ByteArrayContent(program) });
        using var tunel = Yonetici(indirme: indirme);
        var ilerleme = new Ilerleme();

        var sonuc = await tunel.BaslatAsync(5080, ilerleme, default);

        Assert.True(sonuc.Basarili, sonuc.Hata);
        Assert.Equal(
            "https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-windows-amd64.exe",
            Assert.Single(indirme.Istenenler).AbsoluteUri);
        Assert.Equal(program, File.ReadAllBytes(Exe));
        Assert.Empty(Directory.GetFiles(_klasor, "*.indiriliyor"));
        Assert.Contains(ilerleme.Mesajlar, m => m.Contains("indiriliyor") && m.Contains("%100"));
    }

    [Theory]
    [InlineData("eksik")]
    [InlineData("koptu")]
    [InlineData("program değil")]
    [InlineData("sunucu hatası")]
    public async Task Indirme_YarimYaDaBozuksaDosyaBirakilmaz(string durum)
    {
        using var tunel = Yonetici(indirme: new SahteIndirme(() => BozukYanit(durum)));

        var sonuc = await tunel.BaslatAsync(5080, null, default);

        Assert.False(sonuc.Basarili);
        Assert.Contains("indirilemedi", sonuc.Hata);
        Assert.Empty(Directory.GetFiles(_klasor));
    }

    // ---- Yardımcılar ----

    private static HttpResponseMessage BozukYanit(string durum)
    {
        byte[] yarim = [(byte)'M', (byte)'Z', 0, 0];
        switch (durum)
        {
            case "eksik":
                var eksik = new ByteArrayContent(yarim);
                eksik.Headers.ContentLength = 1000;
                return new HttpResponseMessage { Content = eksik };
            case "koptu":
                return new HttpResponseMessage { Content = new StreamContent(new KopanAkis(yarim)) };
            case "program değil":
                return new HttpResponseMessage { Content = new StringContent("<html>Giriş yapın</html>") };
            default:
                return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    /// <summary>Verilmezse indirme yapılmaz: bir test yanlışlıkla indirmeye kalkarsa hata alır.</summary>
    private TunelYoneticisi Yonetici(TimeSpan? adresBekleme = null, SahteIndirme? indirme = null) =>
        new(_klasor, adresBekleme, indirme ?? new SahteIndirme());

    private (int Surec, int Cocuk) Pidler()
    {
        var parcalar = File.ReadAllText(Path.Combine(_klasor, "pidler.txt")).Split(' ');
        return (int.Parse(parcalar[0]), int.Parse(parcalar[1]));
    }

    private static async Task Bekle(Func<bool> kosul)
    {
        var sure = Stopwatch.StartNew();
        while (!kosul())
        {
            Assert.True(sure.Elapsed < TimeSpan.FromSeconds(20), "Beklenen durum oluşmadı.");
            await Task.Delay(50);
        }
    }

    private static bool Calisiyor(int pid)
    {
        try
        {
            using var surec = Process.GetProcessById(pid);
            return !surec.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool Kapandi(int pid)
    {
        try
        {
            using var surec = Process.GetProcessById(pid);
            return surec.WaitForExit(5000);
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    private sealed class SahteIndirme(Func<HttpResponseMessage>? yanit = null) : HttpMessageHandler
    {
        public List<Uri> Istenenler { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken iptal)
        {
            Istenenler.Add(istek.RequestUri!);
            return Task.FromResult(yanit?.Invoke() ?? throw new InvalidOperationException("Test indirme yapmamalıydı."));
        }
    }

    private sealed class KopanAkis(byte[] bas) : MemoryStream(bas)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> tampon, CancellationToken iptal = default) =>
            Position < Length ? base.ReadAsync(tampon, iptal) : throw new IOException("Bağlantı koptu.");
    }

    private sealed class Ilerleme : IProgress<string>
    {
        public List<string> Mesajlar { get; } = [];

        public void Report(string value) => Mesajlar.Add(value);
    }
}

/// <summary>
/// cloudflared yerine geçen küçük program; Windows ile gelen C# derleyicisiyle bir kez derlenir. Yanındaki
/// davranis.txt ne yapacağını söyler; unutulsa bile iki dakika sonra kendiliğinden kapanır.
/// </summary>
public sealed class SahteCloudflared : IDisposable
{
    private const string Kaynak = """
        using System;
        using System.Diagnostics;
        using System.IO;
        using System.Threading;

        class SahteCloudflared
        {
            static void Main(string[] args)
            {
                if (args.Length == 1 && args[0] == "cocuk")
                {
                    Thread.Sleep(120000);
                    return;
                }

                string klasor = AppDomain.CurrentDomain.BaseDirectory;
                string davranis = File.ReadAllText(Path.Combine(klasor, "davranis.txt")).Trim();
                File.WriteAllText(Path.Combine(klasor, "argumanlar.txt"), string.Join(" ", args));

                int cocuk = 0;
                if (davranis == "adres")
                {
                    ProcessStartInfo bilgi = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "cocuk");
                    bilgi.UseShellExecute = false;
                    cocuk = Process.Start(bilgi).Id;
                }

                string gecici = Path.Combine(klasor, "pidler.gecici");
                string pidler = Path.Combine(klasor, "pidler.txt");
                File.WriteAllText(gecici, Process.GetCurrentProcess().Id + " " + cocuk);
                File.Delete(pidler);
                File.Move(gecici, pidler);

                Console.Error.WriteLine("INF Requesting new quick Tunnel on trycloudflare.com...");
                if (davranis == "adres")
                    Console.Error.WriteLine("INF |  https://sahte-test-tuneli.trycloudflare.com  |");
                else
                    Console.Error.WriteLine("ERR Post \"https://api.trycloudflare.com/tunnel\": no such host");

                if (davranis != "kapan")
                    Thread.Sleep(120000);
            }
        }
        """;

    private readonly string _klasor = Directory.CreateTempSubdirectory("lobi-sahte-").FullName;
    private readonly Lazy<string> _program;

    public SahteCloudflared() => _program = new Lazy<string>(Derle);

    public byte[] Baytlar() => File.ReadAllBytes(_program.Value);

    /// <summary>Sahte programı klasöre cloudflared.exe olarak koyar.</summary>
    public void Kur(string klasor, string davranis)
    {
        File.Copy(_program.Value, Path.Combine(klasor, "cloudflared.exe"));
        File.WriteAllText(Path.Combine(klasor, "davranis.txt"), davranis);
    }

    public void Dispose() => Sil(_klasor);

    /// <summary>Kapanan programın dosyası kısa süre kilitli kalabilir; birkaç kez denenir.</summary>
    public static void Sil(string klasor)
    {
        for (int deneme = 0; deneme < 20; deneme++)
        {
            try
            {
                Directory.Delete(klasor, recursive: true);
                return;
            }
            catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100);
            }
        }
    }

    private string Derle()
    {
        var derleyici = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "Microsoft.NET", "Framework64", "v4.0.30319", "csc.exe");
        var kaynak = Path.Combine(_klasor, "sahte.cs");
        var program = Path.Combine(_klasor, "sahte.exe");
        File.WriteAllText(kaynak, Kaynak);

        var bilgi = new ProcessStartInfo(derleyici) { RedirectStandardOutput = true, CreateNoWindow = true };
        foreach (var arguman in new[] { "/nologo", $"/out:{program}", kaynak })
            bilgi.ArgumentList.Add(arguman);
        using var surec = Process.Start(bilgi)!;
        var cikti = surec.StandardOutput.ReadToEnd();
        surec.WaitForExit();

        return surec.ExitCode == 0 ? program : throw new InvalidOperationException($"Sahte program derlenemedi: {cikti}");
    }
}
