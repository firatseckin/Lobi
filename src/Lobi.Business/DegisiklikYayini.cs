using System.Diagnostics;

namespace Lobi.Business;

/// <summary>Yayınlanan değişikliğin türü.</summary>
public enum DegisiklikTuru
{
    Genel,
    Basvuru,
    OyuncuKatildi,
    MacOlayi,
    Sonuc,
    Oy
}

/// <summary>
/// Veritabanında yapılan tek bir değişikliğin bildirimi. <paramref name="Id"/> türe göre ilgili kaydın
/// kimliğidir (maç olayı ve sonuçta maç kimliği); <paramref name="Webden"/> değişikliğin telefondan geldiğini söyler.
/// </summary>
public record Degisiklik(long Surum, DegisiklikTuru Tur, int? Id, bool Webden);

/// <summary>
/// Başarılı her yazmadan sonra sürüm numarasını artırıp dinleyenlere haber verir. Masaüstü ekranları
/// <see cref="Degisti"/> olayına abone olur, takip sayfası <see cref="Surum"/> numarasını yoklar.
/// </summary>
public static class DegisiklikYayini
{
    private static long _surum;
    private static readonly AsyncLocal<bool> _webden = new();

    /// <summary>Son değişikliğin sürüm numarası; uygulama açıldığında 0'dır.</summary>
    public static long Surum => Interlocked.Read(ref _surum);

    /// <summary>
    /// Dinleyiciler yazmayı yapan iş parçacığında çalışır: arayüz kendi iş parçacığına kendisi geçmelidir.
    /// Aynı anda gelen yazmalarda bildirimler sürüm sırasıyla ulaşmayabilir.
    /// </summary>
    public static event Action<Degisiklik>? Degisti;

    /// <summary>
    /// Değişikliği yayınlar; yalnızca yazma veritabanına işlendikten sonra çağrılır. Hata veren dinleyici
    /// günlüğe yazılır ve atlanır: kaydedilmiş bir değişiklik çağırana başarısız görünmemelidir.
    /// </summary>
    public static void Bildir(DegisiklikTuru tur = DegisiklikTuru.Genel, int? id = null)
    {
        var degisiklik = new Degisiklik(Interlocked.Increment(ref _surum), tur, id, _webden.Value);

        foreach (var dinleyici in Delegate.EnumerateInvocationList(Degisti))
        {
            try
            {
                dinleyici(degisiklik);
            }
            catch (Exception hata)
            {
                Trace.TraceError($"Değişiklik dinleyicisi hata verdi: {hata}");
            }
        }
    }

    /// <summary>
    /// Dönen nesne kapatılana kadar bu akışta (await ve Task.Run dahil) yapılan yazmalar
    /// <see cref="Degisiklik.Webden"/> = true ile yayınlanır. Web sunucusu her isteği bu kapsamda çalıştırır.
    /// </summary>
    public static IDisposable WebdenKapsami()
    {
        var onceki = _webden.Value;
        _webden.Value = true;
        return new Kapsam(onceki);
    }

    private sealed class Kapsam(bool onceki) : IDisposable
    {
        public void Dispose() => _webden.Value = onceki;
    }
}
