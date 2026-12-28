using System.Buffers.Text;
using System.Security.Cryptography;
using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>
/// Telefon bağlantılarındaki gizli anahtarları üretir, çözer ve kapatır. Kayıt ve davet anahtarlarını
/// <see cref="KayitServisi"/> aynı yöntemle üretir.
/// </summary>
public class ErisimServisi
{
    /// <summary>Takip bağlantısının anahtarı; kurulum başına tektir, yoksa üretilir.</summary>
    public string TakipAnahtari() =>
        BulYaDaUret(db => db.ErisimAnahtarlari.Where(a => a.Tur == ErisimTuru.Takip), new ErisimAnahtari { Tur = ErisimTuru.Takip });

    /// <summary>Eski takip bağlantılarını kapatıp yeni bir anahtar üretir.</summary>
    public string TakipAnahtariniYenile()
    {
        var anahtar = Yazma.Yap(db =>
        {
            Kapat(db.ErisimAnahtarlari.Where(a => a.Tur == ErisimTuru.Takip));
            var yeni = Ekle(db, new ErisimAnahtari { Tur = ErisimTuru.Takip });
            db.SaveChanges();
            return yeni.Anahtar;
        });

        DegisiklikYayini.Bildir();
        return anahtar;
    }

    /// <summary>Maçın hakem anahtarı; yoksa (ya da iptal edildiyse) yenisi üretilir.</summary>
    public string HakemAnahtari(int macId) =>
        BulYaDaUret(
            db => db.ErisimAnahtarlari.Where(a => a.Tur == ErisimTuru.Hakem && a.MacId == macId),
            new ErisimAnahtari { Tur = ErisimTuru.Hakem, MacId = macId },
            db => MacOlmali(db, macId));

    /// <summary>Maçın hakem bağlantısını kapatıp yenisini üretir; eski kodu okutmuş telefon artık skor giremez.</summary>
    public string HakemAnahtariniYenile(int macId)
    {
        var anahtar = Yazma.Yap(db =>
        {
            MacOlmali(db, macId);
            Kapat(db.ErisimAnahtarlari.Where(a => a.Tur == ErisimTuru.Hakem && a.MacId == macId));
            var yeni = Ekle(db, new ErisimAnahtari { Tur = ErisimTuru.Hakem, MacId = macId });
            db.SaveChanges();
            return yeni.Anahtar;
        });

        DegisiklikYayini.Bildir();
        return anahtar;
    }

    private static void MacOlmali(LobiContext db, int macId)
    {
        if (!db.Maclar.Any(m => m.Id == macId))
            throw new DogrulamaHatasi("Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.");
    }

    /// <summary>
    /// Anahtar açıksa ve beklenen türdeyse kaydını döndürür; yoksa, kapatılmışsa ya da başka türdeyse null.
    /// </summary>
    public ErisimAnahtari? Coz(string anahtar, ErisimTuru beklenen)
    {
        using var db = new LobiContext();
        return db.ErisimAnahtarlari
            .AsNoTracking()
            .FirstOrDefault(a => a.Anahtar == anahtar && a.Tur == beklenen && a.Aktif);
    }

    /// <summary>
    /// Türü tutan anahtarı açık ya da kapalı döndürür; yoksa null. Kapalı bağlantıda "neden kapalı"
    /// diyebilmek isteyen ekranlar içindir; yetki için <see cref="Coz"/> kullanılır.
    /// </summary>
    public ErisimAnahtari? Bul(string anahtar, ErisimTuru beklenen)
    {
        using var db = new LobiContext();
        return db.ErisimAnahtarlari
            .AsNoTracking()
            .FirstOrDefault(a => a.Anahtar == anahtar && a.Tur == beklenen);
    }

    /// <summary>Kayıt bağlantısı açık olan turnuvaların kimlikleri (anahtarların kendisi dönmez).</summary>
    public HashSet<int> AcikKayitTurnuvalari()
    {
        using var db = new LobiContext();
        return db.ErisimAnahtarlari
            .Where(a => a.Tur == ErisimTuru.Kayit && a.Aktif && a.TurnuvaId != null)
            .Select(a => a.TurnuvaId!.Value)
            .ToHashSet();
    }

    /// <summary>Bağlantıyı kapatır.</summary>
    public void Iptal(string anahtar)
    {
        Yazma.Yap(db =>
        {
            var kayit = db.ErisimAnahtarlari.FirstOrDefault(a => a.Anahtar == anahtar)
                ?? throw new DogrulamaHatasi("Bağlantı bulunamadı; silinmiş olabilir.");
            kayit.Aktif = false;
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
    }

    /// <summary>Anahtar metnini doldurup bağlama ekler; kaydetmek çağırana aittir.</summary>
    internal static ErisimAnahtari Ekle(LobiContext db, ErisimAnahtari anahtar)
    {
        // 16 rastgele bayt: tahmin edilemez, bağlantıya olduğu gibi yazılabilen 22 karakter.
        anahtar.Anahtar = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));
        db.ErisimAnahtarlari.Add(anahtar);
        return anahtar;
    }

    internal static void Kapat(IQueryable<ErisimAnahtari> anahtarlar)
    {
        foreach (var anahtar in anahtarlar)
            anahtar.Aktif = false;
    }

    /// <summary>
    /// Sorgudaki açık anahtarı döndürür; yoksa <paramref name="denetle"/> geçince <paramref name="yeni"/>
    /// kaydedilir. Yalnızca yeni anahtar üretildiğinde değişiklik yayınlanır.
    /// Önce kilitsiz bakılır: ekranlar bunu arayüz iş parçacığında çağırır, anahtar varken telefonlardan
    /// gelen yazmaları beklememelidir.
    /// </summary>
    internal static string BulYaDaUret(
        Func<LobiContext, IQueryable<ErisimAnahtari>> sorgu,
        ErisimAnahtari yeni,
        Action<LobiContext>? denetle = null)
    {
        using (var okuma = new LobiContext())
        {
            denetle?.Invoke(okuma);
            if (sorgu(okuma).AsNoTracking().FirstOrDefault(a => a.Aktif) is { } hazir)
                return hazir.Anahtar;
        }

        var (anahtar, uretildi) = Yazma.Yap(db =>
        {
            denetle?.Invoke(db);
            var mevcut = sorgu(db).FirstOrDefault(a => a.Aktif);
            if (mevcut is not null)
                return (mevcut.Anahtar, false);

            Ekle(db, yeni);
            db.SaveChanges();
            return (yeni.Anahtar, true);
        });

        if (uretildi)
            DegisiklikYayini.Bildir();
        return anahtar;
    }
}
