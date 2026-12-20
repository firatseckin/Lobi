using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Lobi.DataAccess.Depolar;

/// <summary>
/// <see cref="IRepository{T}"/>'nin EF Core ile yazılmış genel uygulaması.
/// Her değişiklik işlemi hemen kaydedilir.
/// </summary>
public class Repository<T> : IRepository<T> where T : class
{
    public Repository(LobiContext context)
    {
        Context = context;
        Kume = context.Set<T>();
    }

    protected LobiContext Context { get; }

    protected DbSet<T> Kume { get; }

    public List<T> TumunuGetir(params Expression<Func<T, object>>[] dahilEt) =>
        Sorgu(dahilEt).ToList();

    public List<T> Bul(Expression<Func<T, bool>> kosul, params Expression<Func<T, object>>[] dahilEt) =>
        Sorgu(dahilEt).Where(kosul).ToList();

    public T? IdIleGetir(params object[] anahtar) => Kume.Find(anahtar);

    public bool VarMi(Expression<Func<T, bool>> kosul) => Kume.Any(kosul);

    public int Say(Expression<Func<T, bool>>? kosul = null) =>
        kosul is null ? Kume.Count() : Kume.Count(kosul);

    public void Ekle(T varlik)
    {
        Kume.Add(varlik);
        Context.SaveChanges();
    }

    public void Guncelle(T varlik)
    {
        Kume.Update(varlik);
        Context.SaveChanges();
    }

    public void Sil(T varlik)
    {
        Kume.Remove(varlik);
        Context.SaveChanges();
    }

    /// <summary>İstenen ilişkili verileri (Include) ekleyerek sorguyu hazırlar.</summary>
    protected IQueryable<T> Sorgu(Expression<Func<T, object>>[] dahilEt)
    {
        IQueryable<T> sorgu = Kume;
        foreach (var ifade in dahilEt)
            sorgu = sorgu.Include(ifade);
        return sorgu;
    }
}
