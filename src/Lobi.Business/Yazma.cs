using Lobi.DataAccess;

namespace Lobi.Business;

/// <summary>Servislerin yazma işlemlerini tek bir veritabanı işlemi (transaction) içinde çalıştırır.</summary>
internal static class Yazma
{
    /// <summary>
    /// SQLite'ta işlem "BEGIN IMMEDIATE" ile açılır: yazma kilidi okumadan önce alınır, böylece masaüstü ve
    /// telefonlardan aynı anda gelen istekler sıraya girer ve her biri kuralları güncel veriyle denetler.
    /// <paramref name="islem"/> hata fırlatırsa hiçbir şey kaydedilmez. İçinden başka bir yazma servisi
    /// çağrılmamalıdır (ikinci bağlantı aynı kilidi bekler).
    /// </summary>
    public static T Yap<T>(Func<LobiContext, T> islem)
    {
        using var db = new LobiContext();
        using var kilit = db.Database.BeginTransaction();
        var sonuc = islem(db);
        kilit.Commit();
        return sonuc;
    }

    public static void Yap(Action<LobiContext> islem) => Yap(db =>
    {
        islem(db);
        return true;
    });
}
