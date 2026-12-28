using System.Collections.Concurrent;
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
/// <see cref="Degisti"/> olayına abone olur, telefonlar <see cref="IcerikSurumu"/> ve (maç sayfasında)
/// <see cref="OySurumu"/> numaralarını yoklar.
/// </summary>
public static class DegisiklikYayini
{
    private static long _surum;
    private static long _icerikSurumu;
    private static readonly ConcurrentDictionary<int, long> _oySurumleri = new();
    private static readonly AsyncLocal<bool> _webden = new();

    /// <summary>Son değişikliğin sürüm numarası; uygulama açıldığında 0'dır.</summary>
    public static long Surum => Interlocked.Read(ref _surum);

    /// <summary>
    /// Taraftar oyu ve tepkisi dışındaki değişikliklerin sayısı. Bir sınıf dolusu tepki, oyları göstermeyen
    /// sayfaları yeniden okutmasın diye onlar <see cref="OySurumu"/> ile ayrı sayılır.
    /// </summary>
    public static long IcerikSurumu => Interlocked.Read(ref _icerikSurumu);

    /// <summary>Maça gelen oy ve tepkilerin sayısı.</summary>
    public static long OySurumu(int macId) => _oySurumleri.GetValueOrDefault(macId);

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
        if (tur == DegisiklikTuru.Oy && id is int macId)
            _oySurumleri.AddOrUpdate(macId, 1, (_, sayi) => sayi + 1);
        else
            Interlocked.Increment(ref _icerikSurumu);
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
