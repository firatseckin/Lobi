using Lobi.DataAccess;
using Lobi.DataAccess.Depolar;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>
/// Listeleme, kaydetme ve silme akışını tek yerde tanımlayan soyut servis (şablon metot).
/// Her varlığın servisi yalnızca kendi sorgusunu ve kurallarını yazar;
/// kurala aykırı durumda <see cref="DogrulamaHatasi"/> fırlatır.
/// </summary>
public abstract class CrudServisi<T> where T : BaseEntity
{
    public List<T> Listele()
    {
        using var db = new LobiContext();
        return ListeSorgusu(db).AsNoTracking().ToList();
    }

    public T? Getir(int id)
    {
        using var db = new LobiContext();
        return ListeSorgusu(db).AsNoTracking().FirstOrDefault(x => x.Id == id);
    }

    /// <summary>Id'si 0 olan kaydı ekler, diğerini günceller.</summary>
    public void Kaydet(T varlik)
    {
        // Denetim ve kayıt aynı kilit altında: aynı anda gelen iki istek kuralı (örn. kadro sınırı) aşamaz.
        Yazma.Yap(db =>
        {
            var depo = new Repository<T>(db);

            // Güncellemede önce kaydın kendisine özel kurallar (örn. turnuvadaki takımın oyunu değişemez),
            // sonra ekleme ve güncellemede ortak kurallar (örn. aynı ad iki kez olamaz) denetlenir.
            T? mevcut = null;
            if (varlik.Id != 0)
            {
                mevcut = depo.IdIleGetir(varlik.Id)
                    ?? throw new DogrulamaHatasi("Kayıt bulunamadı; silinmiş olabilir. Listeyi yenileyin.");
                GuncellemedenOnceKontrol(db, mevcut, varlik);
            }

            KaydetmedenOnceKontrol(db, varlik);
            KayitOncesiHazirla(db, mevcut, varlik);

            if (mevcut is null)
            {
                depo.Ekle(varlik);
                return;
            }

            // Yalnızca kendi sütunlarını kopyala; ilişkili nesneler (Oyun, Takım...) olduğu gibi kalır.
            db.Entry(mevcut).CurrentValues.SetValues(varlik);
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
    }

    /// <summary>
    /// Çağıranın kendi işlemi (<c>Yazma.Yap</c>) içinde, yeni kaydın kurallarını denetler; hiçbir şey yazmaz.
    /// </summary>
    internal void EklemeKurallariniDenetle(LobiContext db, T varlik) => KaydetmedenOnceKontrol(db, varlik);

    /// <summary>
    /// Çağıranın kendi işlemi (<c>Yazma.Yap</c>) içinde, <see cref="Kaydet"/> ile aynı kurallarla yeni kayıt ekler.
    /// Değişiklik yayını çağırana aittir.
    /// </summary>
    internal void IslemIcindeEkle(LobiContext db, T varlik)
    {
        EklemeKurallariniDenetle(db, varlik);
        KayitOncesiHazirla(db, null, varlik);
        new Repository<T>(db).Ekle(varlik);
    }

    public void Sil(int id)
    {
        Yazma.Yap(db =>
        {
            var depo = new Repository<T>(db);
            var varlik = depo.IdIleGetir(id)
                ?? throw new DogrulamaHatasi("Kayıt bulunamadı; zaten silinmiş olabilir.");

            SilmedenOnceKontrol(db, varlik);
            depo.Sil(varlik);
        });

        DegisiklikYayini.Bildir();
    }

    /// <summary>Listede gösterilecek verinin sorgusu (gerekli Include'larla).</summary>
    protected abstract IQueryable<T> ListeSorgusu(LobiContext db);

    protected virtual void KaydetmedenOnceKontrol(LobiContext db, T varlik)
    {
    }

    protected virtual void GuncellemedenOnceKontrol(LobiContext db, T mevcut, T yeni)
    {
    }

    protected virtual void SilmedenOnceKontrol(LobiContext db, T varlik)
    {
    }

    /// <summary>
    /// Kurallar geçtikten sonra, kayıttan hemen önce çalışır; aynı işlemde kaydedilecek ek kayıtlar
    /// (örn. oyuncunun transfer geçmişi) burada eklenir. <paramref name="mevcut"/> eklemede null'dır.
    /// </summary>
    protected virtual void KayitOncesiHazirla(LobiContext db, T? mevcut, T varlik)
    {
    }
}
