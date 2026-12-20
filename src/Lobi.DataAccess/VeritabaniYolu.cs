using Microsoft.EntityFrameworkCore.Design;

namespace Lobi.DataAccess;

public static class VeritabaniYolu
{
    private const string DosyaAdi = "lobi.db";

    // Proje Aralık 2026'da ArenaHub adıyla başladı; o sürümün oluşturduğu veritabanı dosyası.
    private const string EskiDosyaAdi = "arenahub.db";

    /// <summary>Uygulamanın çalıştığı klasördeki lobi.db dosyası (repoya yüklenmez).</summary>
    public static string Varsayilan => Path.Combine(AppContext.BaseDirectory, DosyaAdi);

    /// <summary>
    /// Eski adla oluşturulmuş veritabanı varsa ve yenisi henüz yoksa dosyaları yeni adına taşır;
    /// böylece daha önce girilen kayıtlar kaybolmaz. SQLite'ın -wal ve -shm dosyaları da birlikte taşınır.
    /// </summary>
    public static void EskiVeritabaniniTasi(string? klasor = null)
    {
        klasor ??= AppContext.BaseDirectory;
        string yeni = Path.Combine(klasor, DosyaAdi);
        string eski = Path.Combine(klasor, EskiDosyaAdi);
        if (File.Exists(yeni) || !File.Exists(eski))
            return;

        foreach (var ek in new[] { "", "-wal", "-shm" })
        {
            if (File.Exists(eski + ek))
                File.Move(eski + ek, yeni + ek);
        }
    }
}

/// <summary>
/// "dotnet ef migrations" komutlarının bağlamı oluşturabilmesi için tasarım zamanı fabrikası.
/// </summary>
public class LobiContextFactory : IDesignTimeDbContextFactory<LobiContext>
{
    public LobiContext CreateDbContext(string[] args) =>
        new(Path.Combine(AppContext.BaseDirectory, "tasarim.db"));
}
