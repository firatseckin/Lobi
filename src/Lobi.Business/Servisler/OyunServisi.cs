using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

public class OyunServisi : CrudServisi<Oyun>
{
    protected override IQueryable<Oyun> ListeSorgusu(LobiContext db) =>
        db.Oyunlar
            .Include(o => o.Takimlar)
            .Include(o => o.Turnuvalar)
            .OrderBy(o => o.Ad);

    protected override void KaydetmedenOnceKontrol(LobiContext db, Oyun oyun)
    {
        var ad = oyun.Ad.ToLowerInvariant(); // Türkçe "I" sorunu olmasın diye kültürden bağımsız
        if (db.Oyunlar.Any(o => o.Id != oyun.Id && o.Ad.ToLower() == ad))
            throw new DogrulamaHatasi($"\"{oyun.Ad}\" adında bir oyun zaten var.", nameof(Oyun.Ad));
    }

    protected override void SilmedenOnceKontrol(LobiContext db, Oyun oyun)
    {
        int takimSayisi = db.Takimlar.Count(t => t.OyunId == oyun.Id);
        if (takimSayisi > 0)
            throw new DogrulamaHatasi($"{oyun.Ad} oyununda {takimSayisi} takım var. Önce takımları silin.");

        int turnuvaSayisi = db.Turnuvalar.Count(t => t.OyunId == oyun.Id);
        if (turnuvaSayisi > 0)
            throw new DogrulamaHatasi($"{oyun.Ad} oyununda {turnuvaSayisi} turnuva var. Önce turnuvaları silin.");
    }
}
