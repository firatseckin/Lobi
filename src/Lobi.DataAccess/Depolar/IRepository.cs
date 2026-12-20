using System.Linq.Expressions;

namespace Lobi.DataAccess.Depolar;

/// <summary>
/// Her varlık için aynı temel veritabanı işlemlerini sunan generic depo arayüzü.
/// </summary>
public interface IRepository<T> where T : class
{
    List<T> TumunuGetir(params Expression<Func<T, object>>[] dahilEt);

    List<T> Bul(Expression<Func<T, bool>> kosul, params Expression<Func<T, object>>[] dahilEt);

    T? IdIleGetir(params object[] anahtar);

    bool VarMi(Expression<Func<T, bool>> kosul);

    int Say(Expression<Func<T, bool>>? kosul = null);

    void Ekle(T varlik);

    void Guncelle(T varlik);

    void Sil(T varlik);
}
