using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

public class OyuncuServisi : CrudServisi<Oyuncu>
{
    /// <summary>Bir takımda asıl kadronun üstüne en fazla kaç yedek olabileceği.</summary>
    public const int YedekSiniri = 2;

    /// <summary>Oyunun bir takımında yedeklerle birlikte en fazla kaç oyuncu olabileceği.</summary>
    public static int KadroSiniri(Oyun oyun) => oyun.TakimBasinaOyuncu + YedekSiniri;

    protected override IQueryable<Oyuncu> ListeSorgusu(LobiContext db) =>
        db.Oyuncular
            .Include(o => o.Takim)
            .ThenInclude(t => t.Oyun)
            .OrderBy(o => o.Takim.Oyun.Ad)
            .ThenBy(o => o.Takim.Ad)
            .ThenBy(o => o.Nick);

    protected override void KaydetmedenOnceKontrol(LobiContext db, Oyuncu oyuncu)
    {
        var takim = db.Takimlar
            .Include(t => t.Oyun)
            .FirstOrDefault(t => t.Id == oyuncu.TakimId)
            ?? throw new DogrulamaHatasi("Oyuncunun takımını seçin.", nameof(Oyuncu.TakimId));

        var digerNickler = db.Oyuncular.Where(o => o.Id != oyuncu.Id && o.TakimId == oyuncu.TakimId).Select(o => o.Nick);
        if (AdKarsilastirma.Iceriyor(digerNickler, oyuncu.Nick))
            throw new DogrulamaHatasi($"{takim.Ad} takımında \"{oyuncu.Nick}\" nickli bir oyuncu zaten var.", nameof(Oyuncu.Nick));

        int sinir = KadroSiniri(takim.Oyun);
        int mevcutSayi = db.Oyuncular.Count(o => o.TakimId == oyuncu.TakimId && o.Id != oyuncu.Id);
        if (mevcutSayi >= sinir)
            throw new DogrulamaHatasi(
                $"{takim.Ad} kadrosu dolu: {takim.Oyun.Ad} takımlarında en fazla {sinir} oyuncu olabilir " +
                $"({takim.Oyun.TakimBasinaOyuncu} asıl + {YedekSiniri} yedek).",
                nameof(Oyuncu.TakimId));
    }

    /// <summary>
    /// Oyuncu ilk kez eklenince ya da takımı değişince transfer kaydı düşer ve takıma katılma tarihi güncellenir.
    /// Kayıt oyuncuyla aynı işlemde (tek SaveChanges) yazılır.
    /// </summary>
    protected override void KayitOncesiHazirla(LobiContext db, Oyuncu? mevcut, Oyuncu oyuncu)
    {
        if (mevcut is not null && mevcut.TakimId == oyuncu.TakimId)
            return;

        var yeniTakim = db.Takimlar.Find(oyuncu.TakimId)!; // KaydetmedenOnceKontrol takımın var olduğunu denetledi
        var simdi = DateTime.Now;
        var kayit = new TransferKaydi { YeniTakimId = yeniTakim.Id, YeniTakimAdi = yeniTakim.Ad, Tarih = simdi };

        if (mevcut is null)
        {
            kayit.Oyuncu = oyuncu;
        }
        else
        {
            kayit.OyuncuId = mevcut.Id;
            kayit.EskiTakimId = mevcut.TakimId;
            kayit.EskiTakimAdi = db.Takimlar.Find(mevcut.TakimId)?.Ad;
        }

        oyuncu.TakimaKatilmaTarihi = simdi;
        db.TransferKayitlari.Add(kayit);
    }

    /// <summary>Profil ekranından biyografiyi kaydeder; boş metin biyografiyi siler.</summary>
    public void BiyografiKaydet(int oyuncuId, string? biyografi)
    {
        Yazma.Yap(db =>
        {
            var oyuncu = db.Oyuncular.Find(oyuncuId)
                ?? throw new DogrulamaHatasi("Oyuncu bulunamadı; silinmiş olabilir.");
            oyuncu.Biyografi = biyografi;
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
    }

    /// <summary>Oyuna göre önerilen roller; kullanıcı listede olmayan bir rol de yazabilir.</summary>
    public static IReadOnlyList<string> RolOnerileri(string? oyunKisaltma) => oyunKisaltma switch
    {
        "LoL" => new[] { "Üst", "Orman", "Orta", "Nişancı", "Destek" },
        "VAL" => new[] { "Düellocu", "Öncü", "Kontrol Uzmanı", "Gözcü", "Kaptan" },
        "CS2" => new[] { "Giriş", "AWP", "Destek", "Lurker", "Kaptan" },
        "HS" => new[] { "Kaleci", "Defans", "Orta Saha", "Forvet" },
        _ => new[] { "Kaptan", "Yedek" }
    };
}
