using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

public class TakimServisi : CrudServisi<Takim>
{
    protected override IQueryable<Takim> ListeSorgusu(LobiContext db) =>
        db.Takimlar
            .Include(t => t.Oyun)
            .Include(t => t.Oyuncular)
            .OrderBy(t => t.Oyun.Ad)
            .ThenBy(t => t.Ad);

    /// <summary>Bir takımın kaç turnuvada yer aldığını verir (silme onayında kullanılır).</summary>
    public int TurnuvaSayisi(int takimId)
    {
        using var db = new LobiContext();
        return db.TurnuvaTakimlari.Count(tt => tt.TakimId == takimId);
    }

    protected override void KaydetmedenOnceKontrol(LobiContext db, Takim takim)
    {
        if (!db.Oyunlar.Any(o => o.Id == takim.OyunId))
            throw new DogrulamaHatasi("Takımın oynadığı oyunu seçin.", nameof(Takim.OyunId));

        var ad = takim.Ad.ToLowerInvariant(); // Türkçe "I" sorunu olmasın diye kültürden bağımsız
        if (db.Takimlar.Any(t => t.Id != takim.Id && t.OyunId == takim.OyunId && t.Ad.ToLower() == ad))
            throw new DogrulamaHatasi($"Bu oyunda \"{takim.Ad}\" adında bir takım zaten var.", nameof(Takim.Ad));

        if (db.Takimlar.Any(t => t.Id != takim.Id && t.OyunId == takim.OyunId && t.Kisaltma == takim.Kisaltma))
            throw new DogrulamaHatasi($"Bu oyunda \"{takim.Kisaltma}\" kısaltmasını kullanan bir takım zaten var.", nameof(Takim.Kisaltma));
    }

    protected override void GuncellemedenOnceKontrol(LobiContext db, Takim mevcut, Takim yeni)
    {
        if (mevcut.OyunId != yeni.OyunId && db.TurnuvaTakimlari.Any(tt => tt.TakimId == mevcut.Id))
            throw new DogrulamaHatasi("Turnuvada yer alan bir takımın oyunu değiştirilemez.", nameof(Takim.OyunId));
    }

    protected override void SilmedenOnceKontrol(LobiContext db, Takim takim)
    {
        int turnuvaSayisi = db.TurnuvaTakimlari.Count(tt => tt.TakimId == takim.Id);
        if (turnuvaSayisi > 0)
            throw new DogrulamaHatasi($"{takim.Ad} {turnuvaSayisi} turnuvada yer alıyor, silinemez. Önce o turnuvaları silin.");
    }
}
