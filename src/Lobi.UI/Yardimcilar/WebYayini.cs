using System.Diagnostics;
using Lobi.Entities;
using Lobi.Web;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Uygulamanın telefon bağlantılarının tek sahibi: gömülü web sunucusu ve onu internete açan tünel.
/// Sunucu ilk bağlantı istendiğinde başlar ve yalnızca bu bilgisayarı dinler; tünel ancak kullanıcı isterse
/// açılır. İkisi de uygulama kapanırken <see cref="Kapat"/> ile durur.
/// </summary>
internal sealed class WebYayini
{
    private readonly LobiSunucusu _sunucu = new();
    private readonly TunelYoneticisi _tunel;
    private readonly SemaphoreSlim _sira = new(1, 1);
    private volatile bool _kapandi;

    /// <param name="tunel">Verilmezse gerçek cloudflared kullanılır.</param>
    public WebYayini(TunelYoneticisi? tunel = null)
    {
        _tunel = tunel ?? new TunelYoneticisi(TunelYoneticisi.VarsayilanAraclarKlasoru);
        _tunel.AdresDegisti += _ => Degisti?.Invoke();
    }

    /// <summary>Uygulamanın kullandığı tek nesne.</summary>
    public static WebYayini Ortak { get; } = new();

    /// <summary>
    /// Sunucu başlayınca ya da tünel açılıp kapanınca tetiklenir; arka plan iş parçacığından gelir. Dinleyen
    /// ekran kendi iş parçacığına geçip güncel durumu özelliklerden okur.
    /// </summary>
    public event Action? Degisti;

    public bool SunucuCalisiyor => _sunucu.Calisiyor;

    /// <summary>Telefonların her yerden açabileceği adres; tünel kapalıysa null.</summary>
    public string? InternetAdresi => _tunel.Adres;

    /// <summary>Bağlantıların başına yazılan adres: tünel açıksa internet, değilse yalnızca bu bilgisayarda açılan adres.</summary>
    public string Adres => InternetAdresi ?? _sunucu.YerelAdres;

    /// <summary>Verilen anahtarın bugünkü tam bağlantısı. Önce <see cref="HazirlaAsync"/> beklenmelidir.</summary>
    public string Baglanti(ErisimTuru tur, string anahtar) => $"{Adres}/?k={anahtar}" + tur switch
    {
        ErisimTuru.Kayit => "#/kayit",
        ErisimTuru.TakimDaveti => "#/takim",
        ErisimTuru.Hakem => "#/hakem",
        _ => string.Empty
    };

    /// <summary>Sunucu çalışmıyorsa başlatır. Arayüz iş parçacığını bekletmez.</summary>
    public Task HazirlaAsync() => Task.Run(async () =>
    {
        await _sira.WaitAsync();
        try
        {
            if (_kapandi || _sunucu.Calisiyor)
                return;
            await _sunucu.BaslatAsync();
        }
        finally
        {
            _sira.Release();
        }

        Degisti?.Invoke();
    });

    /// <summary>Gerekirse sunucuyu başlatır, sonra tüneli açar. Sonuçtaki hata kullanıcıya gösterilecek mesajdır.</summary>
    public async Task<TunelSonucu> InterneteAcAsync(IProgress<string>? ilerleme, CancellationToken iptal)
    {
        await HazirlaAsync().ConfigureAwait(false);
        return _kapandi
            ? new TunelSonucu(false, null, "Uygulama kapanıyor.")
            : await _tunel.BaslatAsync(_sunucu.Port, ilerleme, iptal).ConfigureAwait(false);
    }

    /// <summary>Tüneli kapatır (açılıyorsa vazgeçer); sunucu bu bilgisayarda çalışmayı sürdürür.</summary>
    public Task InternettenKapatAsync() => Task.Run(_tunel.Durdur);

    /// <summary>Uygulama kapanırken çağrılır: tüneli ve sunucuyu durdurur, en çok birkaç saniye bekler.</summary>
    public void Kapat()
    {
        _kapandi = true;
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
}
