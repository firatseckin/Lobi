using Lobi.DataAccess;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business;

/// <summary>Veritabanındaki kayıt sayılarının özeti.</summary>
public record VeritabaniOzeti(int OyunSayisi, int TakimSayisi, int OyuncuSayisi, int TurnuvaSayisi)
{
    /// <summary>Hiç kayıt yok; takım, oyuncu ve turnuva oyunsuz var olamaz.</summary>
    public bool Bos => OyunSayisi == 0;
}

public static class VeritabaniServisi
{
    /// <summary>
    /// Uygulama açılırken çağrılır: veritabanını en son şemaya getirir (migration) ve kayıt sayılarını döndürür.
    /// Örnek veri eklemez; veritabanı boşsa ne yapılacağını kullanıcı karşılama ekranında seçer
    /// (<see cref="Servisler.OrnekVeriServisi"/>). Şema yükseltilecekse önce veritabanının yedeği alınır.
    /// </summary>
    public static VeritabaniOzeti Hazirla()
    {
        VeritabaniYolu.EskiVeritabaniniTasi();
        using var db = new LobiContext();
        if (YukseltilecekMi(db))
            YedekAl(db);
        db.Database.Migrate();
        db.WalModunuAc();
        return OzetOlustur(db);
    }

    /// <summary>İçinde kayıt olabilecek, bir önceki sürümden kalma bir veritabanı mı.</summary>
    private static bool YukseltilecekMi(LobiContext db) =>
        File.Exists(VeritabaniYolu.Varsayilan)
        && db.Database.GetAppliedMigrations().Any()
        && db.Database.GetPendingMigrations().Any();

    /// <summary>
    /// Yedeği veritabanının yanına "lobi-yedek-tarih.db" olarak yazar. SQLite'ın kendi yedekleme işlevi
    /// kullanılır: henüz -wal dosyasında duran kayıtlar da yedeğe girer. Yedek alınamazsa hata yükselir ve şema
    /// değişmez.
    /// </summary>
    private static void YedekAl(LobiContext db)
    {
        string yol = Path.Combine(
            Path.GetDirectoryName(VeritabaniYolu.Varsayilan)!, $"lobi-yedek-{DateTime.Now:yyyyMMdd-HHmmss}.db");
        db.Database.OpenConnection();
        try
        {
            using var hedef = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = yol, Pooling = false }.ToString());
            hedef.Open();
            ((SqliteConnection)db.Database.GetDbConnection()).BackupDatabase(hedef);
        }
        finally
        {
            db.Database.CloseConnection();
        }
    }

    /// <summary>Güncel kayıt sayıları (ekranlarda değişiklik olunca durum çubuğu için).</summary>
    public static VeritabaniOzeti Ozet()
    {
        using var db = new LobiContext();
        return OzetOlustur(db);
    }

    private static VeritabaniOzeti OzetOlustur(LobiContext db) => new(
        db.Oyunlar.Count(),
        db.Takimlar.Count(),
        db.Oyuncular.Count(),
        db.Turnuvalar.Count());
}
