using Lobi.DataAccess;
using Microsoft.Data.Sqlite;

namespace Lobi.Business;

/// <summary>Servislerin yazma işlemlerini tek bir veritabanı işlemi (transaction) içinde çalıştırır.</summary>
internal static class Yazma
{
    private const int SqliteMesgul = 5;

    private static readonly TimeSpan BeklemeSiniri = TimeSpan.FromSeconds(10);
    private static readonly object Sira = new();

    /// <summary>
    /// SQLite'ta işlem "BEGIN IMMEDIATE" ile açılır: yazma kilidi okumadan önce alınır, böylece masaüstü ve
    /// telefonlardan aynı anda gelen istekler sıraya girer ve her biri kuralları güncel veriyle denetler.
    /// <paramref name="islem"/> hata fırlatırsa hiçbir şey kaydedilmez. İçinden başka bir yazma servisi
    /// çağrılmamalıdır (ikinci bağlantı aynı kilidi bekler).
    /// </summary>
    /// <remarks>
    /// Uygulamanın kendi yazmaları SQLite'a gitmeden burada sıralanır. Kilidi dolu bulan SQLite bağlantısı
    /// 150 ms uyuyup yeniden dener; bir sınıf dolusu tepki sürerken gol girişi bu yüzden saniyelerce bekliyordu.
    /// </remarks>
    public static T Yap<T>(Func<LobiContext, T> islem)
    {
        if (!Monitor.TryEnter(Sira, BeklemeSiniri))
            throw new SqliteException("Yazma sırası dolu.", SqliteMesgul);

        try
        {
            using var db = new LobiContext();
            using var kilit = db.Database.BeginTransaction();
            var sonuc = islem(db);
            kilit.Commit();
            return sonuc;
        }
        finally
        {
            Monitor.Exit(Sira);
        }
    }

    public static void Yap(Action<LobiContext> islem) => Yap(db =>
    {
        islem(db);
        return true;
    });
}
