using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.DataAccess;

/// <summary>
/// Uygulamanın SQLite veritabanıyla konuşan EF Core bağlamı.
/// Tablo ayarları Yapilandirmalar klasöründeki sınıflardan (Fluent API) okunur.
/// </summary>
public class LobiContext : DbContext
{
    private readonly string _veritabaniYolu;

    public LobiContext() : this(VeritabaniYolu.Varsayilan)
    {
    }

    public LobiContext(string veritabaniYolu)
    {
        _veritabaniYolu = veritabaniYolu;
    }

    public DbSet<Oyun> Oyunlar => Set<Oyun>();

    public DbSet<Takim> Takimlar => Set<Takim>();

    public DbSet<Oyuncu> Oyuncular => Set<Oyuncu>();

    public DbSet<Turnuva> Turnuvalar => Set<Turnuva>();

    public DbSet<TurnuvaTakim> TurnuvaTakimlari => Set<TurnuvaTakim>();

    public DbSet<Mac> Maclar => Set<Mac>();

    public DbSet<MacOlayi> MacOlaylari => Set<MacOlayi>();

    public DbSet<OyuncuMacIstatistigi> OyuncuMacIstatistikleri => Set<OyuncuMacIstatistigi>();

    public DbSet<TransferKaydi> TransferKayitlari => Set<TransferKaydi>();

    public DbSet<ErisimAnahtari> ErisimAnahtarlari => Set<ErisimAnahtari>();

    public DbSet<TaraftarOyu> TaraftarOylari => Set<TaraftarOyu>();

    public DbSet<TepkiSayaci> TepkiSayaclari => Set<TepkiSayaci>();

    public DbSet<Basvuru> Basvurular => Set<Basvuru>();

    public DbSet<BasvuruOyuncusu> BasvuruOyunculari => Set<BasvuruOyuncusu>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
            optionsBuilder.UseSqlite($"Data Source={_veritabaniYolu}");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LobiContext).Assembly);
    }
}
