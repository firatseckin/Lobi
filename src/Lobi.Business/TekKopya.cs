using System.Security.Cryptography;
using System.Text;
using Lobi.DataAccess;

namespace Lobi.Business;

/// <summary>
/// Aynı veritabanıyla ikinci bir Lobi açılmasını önler: iki pencere iki ayrı web sunucusu ve iki ayrı bağlantı
/// demektir. İşaret veritabanı yoluna bağlıdır; kendi klasöründe kendi veritabanı olan başka bir kopya çalışabilir.
/// Süreç çökse bile işareti Windows kaldırır.
/// </summary>
public sealed class TekKopya : IDisposable
{
    private readonly EventWaitHandle _isaret;
    private RegisteredWaitHandle? _bekleme;

    private TekKopya(EventWaitHandle isaret) => _isaret = isaret;

    /// <summary>Bu veritabanını kullanan ilk kopyaysa işaretini alır; değilse ilk kopyaya haber verip null döner.</summary>
    /// <param name="veritabaniYolu">Verilmezse uygulamanın kendi veritabanı.</param>
    public static TekKopya? Al(string? veritabaniYolu = null)
    {
        string yol = Path.GetFullPath(veritabaniYolu ?? VeritabaniYolu.Varsayilan).ToUpperInvariant();
        string ad = @"Local\Lobi-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(yol)), 0, 16);
        var isaret = new EventWaitHandle(false, EventResetMode.AutoReset, ad, out bool ilk);
        if (ilk)
            return new TekKopya(isaret);

        isaret.Set();
        isaret.Dispose();
        return null;
    }

    /// <summary>Lobi yeniden açılmak istendikçe çalışır; arka plan iş parçacığından gelir.</summary>
    public void CagrilincaYap(Action islem) =>
        _bekleme = ThreadPool.RegisterWaitForSingleObject(_isaret, (_, _) => islem(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _bekleme?.Unregister(null);
        _isaret.Dispose();
    }
}
