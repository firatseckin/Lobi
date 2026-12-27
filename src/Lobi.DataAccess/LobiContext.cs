using Lobi.Entities;
using Microsoft.Data.Sqlite;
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

    /// <summary>Veritabanı kilitliyken bir komutun hata vermeden önce bekleyeceği süre (saniye).</summary>
    private const int KilitBeklemeSuresi = 10;

    /// <summary>
    /// WAL günlük moduna geçer: yazma sürerken okumalar beklemez. Ayar veritabanı dosyasında kalıcıdır;
    /// uygulama açılışında bir kez çağrılır.
    /// </summary>
    public void WalModunuAc() => Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (optionsBuilder.IsConfigured)
            return;

        var baglanti = new SqliteConnectionStringBuilder
        {
            DataSource = _veritabaniYolu,
            DefaultTimeout = KilitBeklemeSuresi
        };
        optionsBuilder.UseSqlite(baglanti.ToString());
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LobiContext).Assembly);
    }
}
