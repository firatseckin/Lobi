using System.Collections.Concurrent;

namespace Lobi.Web;

/// <summary>
/// Hazır JSON yanıtları, adrese ve sürüme göre. Bir sınıf dolusu telefon aynı anda sorduğunda yanıt bir kez
/// üretilir, ötekiler onu bekler. İstek geldiği andaki sürümden eski bir yanıt hiç verilmez.
/// </summary>
public sealed class YanitOnbellegi
{
    private readonly ConcurrentDictionary<string, Kayit> _kayitlar = new();

    /// <param name="ad">Yanıtı belirleyen her şey (adres, gerekiyorsa anahtar).</param>
    /// <param name="surum">Güncel sürüm; hiç azalmamalıdır. Veriden önce okunur.</param>
    /// <param name="uret">Verilen sürüm için yanıtı üretir; hata verirse hiçbir şey saklanmaz.</param>
    public async Task<byte[]> AlAsync(string ad, Func<long> surum, Func<long, byte[]> uret, CancellationToken iptal)
    {
        long istenen = surum();
        var kayit = _kayitlar.GetOrAdd(ad, _ => new Kayit());
        if (kayit.Yanit is { } hazir && hazir.Surum >= istenen)
            return hazir.Govde;

        await kayit.Sira.WaitAsync(iptal).ConfigureAwait(false);
        try
        {
            // Beklerken başka bir istek üretmiş olabilir.
            if (kayit.Yanit is { } yeni && yeni.Surum >= istenen)
                return yeni.Govde;

            long simdiki = surum();
            var govde = uret(simdiki);
            kayit.Yanit = new Yanit(simdiki, govde);
            return govde;
        }
        catch when (kayit.Yanit is null)
        {
            _kayitlar.TryRemove(ad, out _); // olmayan kayıtların adresleri bellekte birikmesin
            throw;
        }
        finally
        {
            kayit.Sira.Release();
        }
    }

    private sealed record Yanit(long Surum, byte[] Govde);

    private sealed class Kayit
    {
        private volatile Yanit? _yanit;

        public SemaphoreSlim Sira { get; } = new(1, 1);

        public Yanit? Yanit
        {
            get => _yanit;
            set => _yanit = value;
        }
    }
}
