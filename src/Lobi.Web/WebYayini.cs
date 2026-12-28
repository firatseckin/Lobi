using System.Diagnostics;
using Lobi.Entities;

namespace Lobi.Web;

/// <summary>
/// Uygulamanın telefon bağlantılarının tek sahibi: gömülü web sunucusu ve onu internete açan tünel.
/// Sunucu ilk bağlantı istendiğinde başlar ve yalnızca bu bilgisayarı dinler; tünel ve yerel ağ ancak
/// kullanıcı isterse açılır. Hepsi uygulama kapanırken <see cref="Kapat"/> ile durur.
/// Açma işlemleri hata fırlatmaz: süren aşama ve son hata özelliklerdedir, böylece aynı anda açık olan
/// bütün ekranlar aynı durumu gösterir.
/// </summary>
public sealed class WebYayini
{
    private readonly LobiSunucusu _sunucu;
    private readonly TunelYoneticisi _tunel;
    private readonly SemaphoreSlim _sira = new(1, 1); // sunucuyu başlatma ve durdurma
    private readonly object _kilit = new();
    private CancellationTokenSource? _acma;
    private volatile bool _kapandi;
    private volatile bool _kapatiliyor;

    /// <param name="tunel">Verilmezse gerçek cloudflared kullanılır.</param>
    /// <param name="sunucu">Verilmezse varsayılan sunucu (testler için).</param>
    public WebYayini(TunelYoneticisi? tunel = null, LobiSunucusu? sunucu = null)
    {
        _sunucu = sunucu ?? new LobiSunucusu();
        _tunel = tunel ?? new TunelYoneticisi(TunelYoneticisi.VarsayilanAraclarKlasoru);
        _tunel.AdresDegisti += adres =>
        {
            if (adres is null && !_kapatiliyor && !_kapandi)
                Hata = "İnternet bağlantısı koptu. Yeniden açınca adres değişir; telefonlar QR'ı yeniden okutmalı.";
            Bildir();
        };
        _tunel.BaglantiDegisti += Bildir;
    }

    /// <summary>Uygulamanın kullandığı tek nesne.</summary>
    public static WebYayini Ortak { get; } = new();

    /// <summary>
    /// Bu nesnenin herhangi bir özelliği değişince tetiklenir; arka plan iş parçacığından gelebilir. Dinleyen
    /// ekran kendi iş parçacığına geçip güncel durumu özelliklerden okur.
    /// </summary>
    public event Action? Degisti;

    public bool SunucuCalisiyor => _sunucu.Calisiyor;

    /// <summary>Telefonların her yerden açabileceği adres; tünel kapalıysa null.</summary>
    public string? InternetAdresi => _tunel.Adres;

    /// <summary>Tünel açık ve telefonlar gerçekten oradan girebiliyor mu.</summary>
    public bool InternetBagli => InternetAdresi is not null && _tunel.Bagli;

    /// <summary>
    /// Tünel açık olduğu halde telefonlar giremiyorsa kullanıcıya gösterilecek uyarı; yoksa null. Bağlantı
    /// gelince kendiliğinden kalkar. Yerel ağ açıksa telefonlar oradan girer, uyarı gerekmez.
    /// </summary>
    public string? Uyari => InternetAdresi is null || _tunel.Bagli || YerelAgAcik ? null
        : _tunel.Baglanmisti
            ? "İnternet bağlantısı koptu, telefonlar güncellenmiyor. Geri gelince kendiliğinden düzelir, adres değişmez. " +
              "Beklemek istemezsen Yerel ağdan aç."
            : "Bu ağ tüneli engelliyor olabilir; kodu okutan telefon sayfayı açamayabilir. " +
              "Bilgisayarı telefonunun mobil verisine bağla ya da Yerel ağdan aç.";

    /// <summary>Sunucu aynı ağdaki telefonlara açık mı.</summary>
    public bool YerelAgAcik => _sunucu.AgAdresi is not null;

    /// <summary>Telefonlar bağlanabiliyor mu (internetten ya da aynı ağdan).</summary>
    public bool TelefonaAcik => InternetAdresi is not null || YerelAgAcik;

    /// <summary>İnternete açma sürüyor mu.</summary>
    public bool Aciliyor => _acma is not null;

    /// <summary>İnternete açılırken gösterilecek aşama; açılmıyorsa null.</summary>
    public string? Asama { get; private set; }

    /// <summary>Son denemenin kullanıcıya gösterilecek hatası; yeni denemede silinir.</summary>
    public string? Hata { get; private set; }

    /// <summary>
    /// Bağlantıların başına yazılan adres: önce çalışan internet, sonra yerel ağ, sonra bağlantısı kopuk
    /// internet; hepsi kapalıysa yalnızca bu bilgisayarda açılan adres.
    /// </summary>
    public string Adres
    {
        get
        {
            string? internet = InternetAdresi;
            return (_tunel.Bagli ? internet : null) ?? _sunucu.AgAdresi ?? internet ?? _sunucu.YerelAdres;
        }
    }

    /// <summary>Verilen anahtarın bugünkü tam bağlantısı; sunucu çalışmıyorsa null.</summary>
    public string? Baglanti(ErisimTuru tur, string anahtar) => !SunucuCalisiyor ? null : $"{Adres}/?k={anahtar}" + tur switch
    {
        ErisimTuru.Kayit => "#/kayit",
        ErisimTuru.TakimDaveti => "#/takim",
        ErisimTuru.Hakem => "#/hakem",
        _ => string.Empty
    };

    /// <summary>Paylaşılabilecek bağlantı; telefonlar şu an bağlanamıyorsa null.</summary>
    public string? TelefonBaglantisi(ErisimTuru tur, string anahtar) => TelefonaAcik ? Baglanti(tur, anahtar) : null;

    /// <summary>Sunucu çalışmıyorsa başlatır. Arayüz iş parçacığını bekletmez.</summary>
    public Task HazirlaAsync() => SunucudaAsync("Bağlantı hazırlanamadı", async () =>
    {
        if (_sunucu.Calisiyor)
            return;
        Hata = null;
        await _sunucu.BaslatAsync().ConfigureAwait(false);
    });

    /// <summary>
    /// Sunucuyu aynı ağdaki telefonlara açar ya da yeniden yalnızca bu bilgisayara kapatır. Açarken Windows
    /// güvenlik duvarı izin isteyebilir. Port aynı kaldığı için açık tünel kopmaz.
    /// </summary>
    public Task YerelAgAsync(bool ac) => SunucudaAsync("Yerel ağa açılamadı", async () =>
    {
        if (ac == YerelAgAcik)
            return;

        Hata = null;
        if (ac && !_sunucu.AgVar)
        {
            Hata = "Bu bilgisayar bir ağa bağlı değil. Telefonlarla aynı Wi-Fi'ye bağlanıp yeniden dene.";
            return;
        }

        int eskiPort = _sunucu.Port;
        await _sunucu.BaslatAsync(eskiPort > 0 ? eskiPort : LobiSunucusu.VarsayilanPort, ac).ConfigureAwait(false);
        if ((InternetAdresi is not null || Aciliyor) && _sunucu.Port != eskiPort)
            _tunel.Durdur(); // tünel artık dinlenmeyen porta bağlı; kopma mesajı görünür
    });

    /// <summary>
    /// Gerekirse sunucuyu başlatır, sonra tüneli açar. Başarısız olursa nedeni <see cref="Hata"/>'dadır;
    /// zaten açıksa ya da açılıyorsa bir şey yapmaz.
    /// </summary>
    public async Task InterneteAcAsync()
    {
        CancellationTokenSource iptal;
        lock (_kilit)
        {
            if (_kapandi || _acma is not null || InternetAdresi is not null)
                return;
            iptal = _acma = new CancellationTokenSource();
            Hata = null;
            Asama = "İnternete açılıyor...";
        }

        Bildir();
        string? hata = null;
        try
        {
            await HazirlaAsync().ConfigureAwait(false);
            if (SunucuCalisiyor && !_kapandi)
            {
                var sonuc = await _tunel.BaslatAsync(_sunucu.Port, new AsamaBildirimi(this), iptal.Token).ConfigureAwait(false);
                if (!sonuc.Basarili && !iptal.IsCancellationRequested)
                    hata = sonuc.Hata;
            }
        }
        catch (Exception beklenmeyen)
        {
            Trace.TraceError($"Tünel açılamadı: {beklenmeyen}");
            hata = "İnternete açılamadı: " + beklenmeyen.Message;
        }
        finally
        {
            lock (_kilit)
            {
                _acma = null;
                Asama = null;
                Hata = hata ?? Hata;
            }

            iptal.Dispose();
        }

        Bildir();
    }

    /// <summary>Süren internete açma işleminden vazgeçer.</summary>
    public void Vazgec()
    {
        lock (_kilit)
            _ = _acma?.CancelAsync();
    }

    /// <summary>Tüneli kapatır; sunucu bu bilgisayarda (ve açıksa yerel ağda) çalışmayı sürdürür.</summary>
    public Task InternettenKapatAsync() => Task.Run(() =>
    {
        _kapatiliyor = true;
        try
        {
            _tunel.Durdur();
        }
        finally
        {
            _kapatiliyor = false;
        }
    });

    /// <summary>Uygulama kapanırken çağrılır: tüneli ve sunucuyu durdurur, en çok birkaç saniye bekler.</summary>
    public void Kapat()
    {
        _kapandi = true;
        Vazgec();
        _tunel.Durdur();
        try
        {
            Task.Run(async () =>
            {
                await _sira.WaitAsync();
                try
                {
                    await _sunucu.DurdurAsync();
                }
                finally
                {
                    _sira.Release();
                }
            }).Wait(TimeSpan.FromSeconds(5));
        }
        catch (AggregateException hata)
        {
            Trace.TraceError($"Web sunucusu durdurulamadı: {hata.InnerException}");
        }
    }

    /// <summary>Sunucuyla ilgili işi arka planda ve sırayla yapar, hatasını <see cref="Hata"/>'ya yazar, sonra haber verir.</summary>
    private Task SunucudaAsync(string hataBasligi, Func<Task> islem) => Task.Run(async () =>
    {
        await _sira.WaitAsync();
        try
        {
            if (_kapandi)
                return;
            await islem();
        }
        catch (Exception hata)
        {
            Trace.TraceError($"{hataBasligi}: {hata}");
            Hata = $"{hataBasligi}: {hata.Message}";
        }
        finally
        {
            _sira.Release();
        }

        Bildir();
    });

    private void Bildir() => Degisti?.Invoke();

    private sealed class AsamaBildirimi(WebYayini yayin) : IProgress<string>
    {
        public void Report(string asama)
        {
            lock (yayin._kilit)
            {
                if (yayin._acma is null)
                    return;
                yayin.Asama = asama;
            }

            yayin.Bildir();
        }
    }
}
