using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lobi.Web;

/// <summary>Tünel açma sonucu; başarısızsa <see cref="Hata"/> kullanıcıya gösterilecek mesajdır.</summary>
public sealed record TunelSonucu(bool Basarili, string? Adres, string? Hata);

/// <summary>
/// Cloudflare geçici tüneli: cloudflared'i (yoksa ilk kullanımda indirip) çalıştırır, internete açık adresi
/// çıktısından okur. Tünel uygulamadan uzun yaşamaz: <see cref="Durdur"/> süreç ağacını kapatır, Lobi
/// çökerse ya da zorla kapatılırsa süreci Windows kapatır (<see cref="SurecGrubu"/>).
/// </summary>
public sealed partial class TunelYoneticisi : IDisposable
{
    private const string IndirmeAdresi =
        "https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-windows-amd64.exe";

    private static readonly TimeSpan IndirmeDuraklamaSiniri = TimeSpan.FromSeconds(60);

    private readonly string _exe;
    private readonly TimeSpan _adresBekleme;
    private readonly TimeSpan _baglantiBekleme;
    private readonly HttpMessageHandler? _indirme;
    private readonly Func<string, CancellationToken, Task<bool?>> _yayinda;
    private readonly TimeSpan _yayinAraligi;
    private readonly SemaphoreSlim _sira = new(1, 1);
    private readonly object _kilit = new();
    private CancellationTokenSource? _baslatma;
    private Tunel? _tunel;

    /// <param name="araclarKlasoru">cloudflared.exe'nin durduğu (yoksa indirileceği) klasör.</param>
    /// <param name="adresBekleme">Adres için beklenecek süre; verilmezse 30 sn (testler için).</param>
    /// <param name="indirme">İndirmenin HTTP işleyicisi; verilmezse gerçek ağ (testler için).</param>
    /// <param name="baglantiBekleme">Adres geldikten sonra bağlantı için beklenecek süre; verilmezse 25 sn.</param>
    /// <param name="yayinda">Adresin DNS'te yayınlanıp yayınlanmadığı; verilmezse gerçek sorgu (testler için).</param>
    /// <param name="yayinAraligi">İki DNS sorgusu arası; verilmezse 5 sn (testler için).</param>
    public TunelYoneticisi(
        string araclarKlasoru, TimeSpan? adresBekleme = null, HttpMessageHandler? indirme = null, TimeSpan? baglantiBekleme = null,
        Func<string, CancellationToken, Task<bool?>>? yayinda = null, TimeSpan? yayinAraligi = null)
    {
        _exe = Path.GetFullPath(Path.Combine(araclarKlasoru, "cloudflared.exe"));
        _adresBekleme = adresBekleme ?? TimeSpan.FromSeconds(30);
        _baglantiBekleme = baglantiBekleme ?? TimeSpan.FromSeconds(25);
        _indirme = indirme;
        _yayinda = yayinda ?? DnsSorAsync;
        _yayinAraligi = yayinAraligi ?? TimeSpan.FromSeconds(5);
    }

    /// <summary>Uygulamanın kullandığı klasör: %LOCALAPPDATA%\Lobi\araclar.</summary>
    public static string VarsayilanAraclarKlasoru => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lobi", "araclar");

    /// <summary>Açık tünelin adresi; tünel yoksa null.</summary>
    public string? Adres { get; private set; }

    /// <summary><see cref="Adres"/> değişince yeni değeriyle tetiklenir; arka plan iş parçacığından gelebilir.</summary>
    public event Action<string?>? AdresDegisti;

    /// <summary>
    /// cloudflared şu an Cloudflare'e bağlı mı. Adres tek başına bunu göstermez: ağ tünelin portunu engelliyorsa
    /// ya da Wi-Fi koptuysa süreç çalışır, adres durur ama hiçbir telefon giremez.
    /// </summary>
    public bool Bagli => _tunel?.Bagli ?? false;

    /// <summary>Açık tünel şimdiye kadar en az bir kez bağlandı mı.</summary>
    public bool Baglanmisti => _tunel?.IlkBaglanti.Task.IsCompleted ?? false;

    /// <summary><see cref="Adres"/> varken <see cref="Bagli"/> değişince tetiklenir; arka plan iş parçacığından gelir.</summary>
    public event Action? BaglantiDegisti;

    /// <summary>cloudflared çıktısının bir satırındaki tünel adresi; yoksa null.</summary>
    public static string? AdresiBul(string satir) =>
        AdresDeseni().Match(satir) is { Success: true } bulunan ? bulunan.Value : null;

    /// <summary>
    /// cloudflared'in bağlantı satırı: hangi bağlantının (connIndex) kurulduğu ya da koptuğu; başka satırda null.
    /// Mesajlar 2026.12.2 sürümünün kaynağından alındı. Bir bağlantı kopunca birkaçı art arda yazılabilir,
    /// "Retrying connection" her kopuşta vardır.
    /// </summary>
    public static (int Sira, bool Kuruldu)? BaglantiSatiri(string satir) =>
        BaglantiDeseni().Match(satir) is { Success: true } bulunan && int.TryParse(bulunan.Groups["sira"].Value, out int sira)
            ? (sira, bulunan.Groups["kuruldu"].Success)
            : null;

    // Mesaj zaman ve düzeyden hemen sonra aranır: istek hatası satırlarının sonunda ziyaretçinin yazdığı adres
    // geçer. connIndex'in satırdaki sonuncusu alınır; hata metni araya girebilir.
    [GeneratedRegex(@"^\S+ (?:INF|WRN|ERR) (?:(?<kuruldu>Registered tunnel connection)|Unregistered tunnel connection|Lost connection with the edge|Retrying connection in up to|Connection terminated|Serve tunnel error)\b.*\bconnIndex=(?<sira>\d+)")]
    private static partial Regex BaglantiDeseni();

    // api.trycloudflare.com tünelin istendiği sunucudur; bağlantı hatası satırlarında geçer.
    [GeneratedRegex(@"https://(?!api\.)[a-z0-9-]+\.trycloudflare\.com")]
    private static partial Regex AdresDeseni();

    /// <summary>
    /// Bu bilgisayardaki <paramref name="port"/> için tünel açar; açık ya da açılmakta olan tünel önce
    /// kapatılır. Hata fırlatmaz, sonucu döndürür.
    /// </summary>
    public async Task<TunelSonucu> BaslatAsync(int port, IProgress<string>? ilerleme, CancellationToken iptal)
    {
        var kaynak = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        var vazgec = kaynak.Token;
        Degistir(kaynak);
        bool sirada = false;
        try
        {
            await _sira.WaitAsync(vazgec).ConfigureAwait(false);
            sirada = true;

            if (!File.Exists(_exe))
            {
                try
                {
                    await IndirAsync(ilerleme, vazgec).ConfigureAwait(false);
                }
                catch (Exception hata) when (!vazgec.IsCancellationRequested && hata is HttpRequestException
                    or IOException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
                {
                    return Basarisiz("cloudflared indirilemedi. İnternet bağlantınızı kontrol edip tekrar deneyin.");
                }
            }

            ilerleme?.Report("Tünel açılıyor...");
            return await AcAsync(port, ilerleme, vazgec).ConfigureAwait(false);
        }
        catch (Exception) when (vazgec.IsCancellationRequested)
        {
            return Basarisiz("Tünel açma iptal edildi.");
        }
        finally
        {
            if (sirada)
                _sira.Release();
            lock (_kilit)
            {
                if (_baslatma == kaynak)
                    _baslatma = null;
            }

            kaynak.Dispose();
        }
    }

    /// <summary>Açık ya da açılmakta olan tüneli kapatır; yoksa bir şey yapmaz.</summary>
    public void Durdur() => Degistir(null);

    public void Dispose() => Durdur();

    private static TunelSonucu Basarisiz(string mesaj) => new(false, null, mesaj);

    /// <summary>Süren başlatmadan vazgeçer, açık tüneli kapatır ve yeni başlatmayı kaydeder.</summary>
    private void Degistir(CancellationTokenSource? yeni)
    {
        Tunel? eski;
        bool adresSilindi;
        lock (_kilit)
        {
            // CancelAsync: bekleyen işlerin devamı kilit tutulurken çalışmasın.
            _ = _baslatma?.CancelAsync();
            _baslatma = yeni;
            (eski, _tunel) = (_tunel, null);
            adresSilindi = Adres is not null;
            Adres = null;
        }

        eski?.Kapat();
        if (adresSilindi)
            AdresDegisti?.Invoke(Adres);
    }

    /// <summary>Geçici dosyaya indirir, tamamlanınca adını değiştirir: yarım dosya hiç çalıştırılmaz.</summary>
    private async Task IndirAsync(IProgress<string>? ilerleme, CancellationToken vazgec)
    {
        const string mesaj = "cloudflared indiriliyor (yalnızca ilk kullanımda)...";
        Directory.CreateDirectory(Path.GetDirectoryName(_exe)!);
        var gecici = _exe + ".indiriliyor";
        ilerleme?.Report(mesaj);

        using var istemci = _indirme is null ? new HttpClient() : new HttpClient(_indirme, disposeHandler: false);
        // Toplam süre değil, veri gelmeyen süre sınırlanır: yavaş bağlantıda indirme sürebilsin.
        using var duraklama = CancellationTokenSource.CreateLinkedTokenSource(vazgec);
        duraklama.CancelAfter(IndirmeDuraklamaSiniri);
        try
        {
            using var yanit = await istemci
                .GetAsync(IndirmeAdresi, HttpCompletionOption.ResponseHeadersRead, duraklama.Token)
                .ConfigureAwait(false);
            yanit.EnsureSuccessStatusCode();
            long? boyut = yanit.Content.Headers.ContentLength;
            long alinan = 0;

            await using (var kaynak = await yanit.Content.ReadAsStreamAsync(duraklama.Token).ConfigureAwait(false))
            await using (var hedef = new FileStream(gecici, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var tampon = new byte[81920];
                long yuzde = 0;
                int okunan;
                while ((okunan = await kaynak.ReadAsync(tampon, duraklama.Token).ConfigureAwait(false)) > 0)
                {
                    duraklama.CancelAfter(IndirmeDuraklamaSiniri);
                    await hedef.WriteAsync(tampon.AsMemory(0, okunan), vazgec).ConfigureAwait(false);
                    alinan += okunan;
                    if (boyut > 0 && alinan * 100 / boyut.Value is var simdiki && simdiki != yuzde)
                    {
                        yuzde = simdiki;
                        ilerleme?.Report($"{mesaj} %{yuzde}");
                    }
                }
            }

            if ((boyut is not null && alinan != boyut) || !ProgramMi(gecici))
                throw new InvalidDataException("İndirilen dosya eksik ya da program değil.");
            File.Move(gecici, _exe, overwrite: true);
        }
        finally
        {
            try
            {
                File.Delete(gecici);
            }
            catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
            {
                // Sonraki indirme üzerine yazar; bu hata asıl hatanın yerine geçmesin.
            }
        }
    }

    /// <summary>Windows programı "MZ" ile başlar; ağ giriş sayfası gibi bir yanıt program sanılmasın.</summary>
    private static bool ProgramMi(string yol)
    {
        using var dosya = File.OpenRead(yol);
        return dosya.ReadByte() == 'M' && dosya.ReadByte() == 'Z';
    }

    private async Task<TunelSonucu> AcAsync(int port, IProgress<string>? ilerleme, CancellationToken vazgec)
    {
        var bulunan = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Tunel tunel;
        try
        {
            // Süreç başlatmak (virüs taraması yüzünden) sürebilir; arayüz iş parçacığı beklemesin.
            tunel = await Task.Run(() => SureciBaslat(port, bulunan, vazgec), vazgec).ConfigureAwait(false);
        }
        catch (Win32Exception)
        {
            return Basarisiz($"cloudflared çalıştırılamadı. \"{_exe}\" dosyasını silip yeniden deneyin.");
        }

        string? adres;
        try
        {
            adres = await bulunan.Task.WaitAsync(_adresBekleme, vazgec).ConfigureAwait(false);
        }
        catch (Exception hata) when (hata is TimeoutException or OperationCanceledException)
        {
            Birak(tunel);
            if (hata is OperationCanceledException)
                throw;
            return Basarisiz($"Tünel {_adresBekleme.TotalSeconds:0} saniye içinde açılamadı. " +
                "İnternet bağlantınızı kontrol edip tekrar deneyin.");
        }

        if (adres is not null)
        {
            ilerleme?.Report("Telefonlar için bağlantı kuruluyor...");
            try
            {
                await tunel.IlkBaglanti.Task.WaitAsync(_baglantiBekleme, vazgec).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // Adres yine de verilir (Bagli false kalır): cloudflared başka bir yoldan denemeyi sürdürür.
            }
            catch (OperationCanceledException)
            {
                Birak(tunel);
                throw;
            }

            // Bağlantı kurulamadıysa beklenmez: adres uyarıyla birlikte verilir, yerel ağ önerilir.
            if (tunel.Bagli)
            {
                try
                {
                    await YayiniBekleAsync(tunel, adres, ilerleme, vazgec).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    Birak(tunel);
                    throw;
                }
            }
        }

        lock (_kilit)
        {
            // Bu arada durdurulmuş ya da süreç kapanmış olabilir.
            if (_tunel == tunel)
                Adres = adres;
            else
                adres = null;
        }

        if (adres is null)
        {
            Birak(tunel);
            vazgec.ThrowIfCancellationRequested();
            return Basarisiz("Tünel açılamadı: cloudflared kapandı. İnternet bağlantınızı kontrol edip tekrar deneyin.");
        }

        AdresDegisti?.Invoke(Adres);
        ilerleme?.Report("Tünel hazır.");
        return new TunelSonucu(true, adres, null);
    }

    /// <summary>
    /// Adres DNS'te görünene kadar (ya da süreç kapanana kadar) bekler. Cloudflare, bağlantı kurulduktan sonra
    /// adresi dakikalarca yayınlamayabiliyor; o sırada karekodu okutan telefon "siteye ulaşılamıyor" görür.
    /// </summary>
    private async Task YayiniBekleAsync(Tunel tunel, string adres, IProgress<string>? ilerleme, CancellationToken vazgec)
    {
        var sure = Stopwatch.StartNew();
        int bilinmeyen = 0;
        while (!tunel.Kapandi.Task.IsCompleted)
        {
            bool? durum = await _yayinda(adres, vazgec).ConfigureAwait(false);
            // Üç kez üst üste sorulamadıysa (ağ sorguyu engelliyorsa) sonsuza dek beklenmez.
            bilinmeyen = durum is null ? bilinmeyen + 1 : 0;
            if (durum == true || bilinmeyen == 3)
                return;

            ilerleme?.Report($"Adres henüz yayında değil ({sure.Elapsed:m\\:ss}). 10 dakikayı bulabilir; " +
                "beklemek istemezsen Yerel ağdan aç.");
            await Task.WhenAny(tunel.Kapandi.Task, Task.Delay(_yayinAraligi, vazgec)).ConfigureAwait(false);
            vazgec.ThrowIfCancellationRequested();
        }
    }

    private static readonly HttpClient DnsIstemcisi = new() { Timeout = TimeSpan.FromSeconds(5) };

    /// <summary>Adresi Cloudflare'in HTTPS DNS'ine sorar: bilgisayarın DNS önbelleği sonucu yanıltmasın.</summary>
    private static async Task<bool?> DnsSorAsync(string adres, CancellationToken vazgec)
    {
        try
        {
            using var istek = new HttpRequestMessage(HttpMethod.Get,
                $"https://cloudflare-dns.com/dns-query?name={new Uri(adres).Host}&type=A");
            istek.Headers.Accept.ParseAdd("application/dns-json");
            using var yanit = await DnsIstemcisi.SendAsync(istek, vazgec).ConfigureAwait(false);
            return yanit.IsSuccessStatusCode
                ? YayinDurumu(await yanit.Content.ReadAsStringAsync(vazgec).ConfigureAwait(false))
                : null;
        }
        catch (Exception hata) when (!vazgec.IsCancellationRequested
            && hata is HttpRequestException or OperationCanceledException or IOException)
        {
            return null;
        }
    }

    /// <summary>DNS yanıtına göre: yayında (true), henüz değil (false), anlaşılamadı (null).</summary>
    public static bool? YayinDurumu(string dnsYaniti)
    {
        try
        {
            using var belge = JsonDocument.Parse(dnsYaniti);
            var kok = belge.RootElement;
            if (kok.ValueKind != JsonValueKind.Object || !kok.TryGetProperty("Status", out var durum)
                || durum.ValueKind != JsonValueKind.Number)
                return null;

            return durum.GetInt32() switch
            {
                0 => kok.TryGetProperty("Answer", out var cevap)
                    && cevap.ValueKind == JsonValueKind.Array && cevap.GetArrayLength() > 0,
                3 => false, // NXDOMAIN
                _ => (bool?)null
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private Tunel SureciBaslat(int port, TaskCompletionSource<string?> bulunan, CancellationToken vazgec)
    {
        var bilgi = new ProcessStartInfo(_exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        // Sunucu yalnızca 127.0.0.1'i dinler; "localhost" IPv6'ya çözülebilir.
        foreach (var arguman in new[] { "tunnel", "--url", $"http://127.0.0.1:{port}", "--no-autoupdate" })
            bilgi.ArgumentList.Add(arguman);

        lock (_kilit)
        {
            vazgec.ThrowIfCancellationRequested();

            var grup = new SurecGrubu();
            var surec = new Process { StartInfo = bilgi, EnableRaisingEvents = true };
            var tunel = new Tunel(surec, grup);

            // Çıktı yalnızca adres ve bağlantı durumu için okunur, hiçbir yere yazılmaz: cloudflared'in hata
            // satırları erişim anahtarlı istek adreslerini içerebilir.
            void Satir(object gonderen, DataReceivedEventArgs olay)
            {
                if (olay.Data is not { } satir)
                    return;
                if (AdresiBul(satir) is { } adres)
                    bulunan.TrySetResult(adres);
                if (BaglantiSatiri(satir) is var (sira, kuruldu))
                    BaglantiyiIsle(tunel, sira, kuruldu);
            }

            surec.OutputDataReceived += Satir;
            surec.ErrorDataReceived += Satir;
            surec.Exited += (_, _) => SurecKapandi(tunel, bulunan);
            try
            {
                surec.Start();
                grup.Ekle(surec);
                surec.BeginOutputReadLine();
                surec.BeginErrorReadLine();
            }
            catch
            {
                tunel.Kapat();
                throw;
            }

            return _tunel = tunel;
        }
    }

    private void BaglantiyiIsle(Tunel tunel, int sira, bool kuruldu)
    {
        bool degisti;
        lock (_kilit)
        {
            if (_tunel != tunel)
                return;
            degisti = tunel.BaglantiyiIsle(sira, kuruldu) && Adres is not null;
        }

        if (kuruldu)
            tunel.IlkBaglanti.TrySetResult();
        if (degisti)
            BaglantiDegisti?.Invoke();
    }

    private void SurecKapandi(Tunel tunel, TaskCompletionSource<string?> bulunan)
    {
        bulunan.TrySetResult(null);
        bool adresSilindi;
        lock (_kilit)
        {
            if (_tunel != tunel)
                return;
            _tunel = null;
            tunel.IlkBaglanti.TrySetResult(); // bağlantı bekleniyorsa süre dolmadan kapandığı anlaşılsın
            adresSilindi = Adres is not null;
            Adres = null;
        }

        tunel.Kapat();
        if (adresSilindi)
            AdresDegisti?.Invoke(Adres);
    }

    private void Birak(Tunel tunel)
    {
        lock (_kilit)
        {
            if (_tunel == tunel)
                _tunel = null;
        }

        tunel.Kapat();
    }

    /// <summary>Çalışan cloudflared ve onu uygulamaya bağlayan süreç grubu.</summary>
    private sealed class Tunel(Process surec, SurecGrubu grup)
    {
        private readonly HashSet<int> _baglantilar = new();
        private volatile bool _bagli;
        private int _kapatildi;

        public bool Bagli => _bagli;

        /// <summary>İlk bağlantı kurulunca (ya da süreç kapanınca) tamamlanır.</summary>
        public TaskCompletionSource IlkBaglanti { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Tünel bırakılınca (durdurma ya da sürecin kapanması) tamamlanır.</summary>
        public TaskCompletionSource Kapandi { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Bağlantıyı ekler ya da çıkarır; <see cref="Bagli"/> bununla değiştiyse true. Kilit altında çağrılır.</summary>
        public bool BaglantiyiIsle(int sira, bool kuruldu)
        {
            if (kuruldu)
                _baglantilar.Add(sira);
            else
                _baglantilar.Remove(sira);
            bool onceki = _bagli;
            _bagli = _baglantilar.Count > 0;
            return _bagli != onceki;
        }

        public void Kapat()
        {
            if (Interlocked.Exchange(ref _kapatildi, 1) != 0)
                return;

            Kapandi.TrySetResult();

            try
            {
                surec.Kill(entireProcessTree: true);
            }
            catch (Exception hata) when (hata is InvalidOperationException or Win32Exception or AggregateException)
            {
                // Zaten kapanmış (ya da hiç başlamamış).
            }

            // Ağaçtan geriye kalan olursa grup kapanırken Windows onu da kapatır.
            grup.Dispose();
            try
            {
                surec.WaitForExit(5000);
            }
            catch (InvalidOperationException)
            {
                // Hiç başlamamış.
            }

            surec.Dispose();
        }
    }
}
