using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>Kayıt bağlantısından gelen takım başvurusu.</summary>
public record BasvuruIstegi(string TakimAdi, string Kisaltma, string RozetRengi);

/// <summary>Kaydedilen başvuru ve oyuncuların kadroya katılacağı bağlantının anahtarı.</summary>
public record BasvuruSonucu(int BasvuruId, string TakimDavetAnahtari);

/// <summary>
/// Bağlantıyla kayıt: kaptan başvurur ya da daveti kabul eder, oyuncular kadroya katılır, organizatör
/// onaylar; kayıtlar kapatılınca fikstür üretilir. Kayıt, turnuva "hazırlanıyor" iken açıktır.
/// </summary>
/// <remarks>
/// <see cref="ErisimTuru.TakimDaveti"/> anahtarı iki biçimdedir: kayıtlı takıma davet (turnuva ve takım dolu,
/// başvuru boş) ve oyuncu katılımı (başvuru dolu). Davet kabul edilince anahtara başvurusu da yazılır; aynı
/// bağlantıyla davet yeniden kabul edilemez ama kadroya oyuncu eklenir.
/// </remarks>
public class KayitServisi
{
    private const string GecersizDavet = "Davet bağlantısı geçersiz.";

    /// <summary>Turnuvanın kayıt bağlantısının anahtarını döndürür; yoksa üretir.</summary>
    public string KayitlariAc(int turnuvaId) =>
        ErisimServisi.BulYaDaUret(
            db => db.ErisimAnahtarlari.Where(a => a.Tur == ErisimTuru.Kayit && a.TurnuvaId == turnuvaId),
            new ErisimAnahtari { Tur = ErisimTuru.Kayit, TurnuvaId = turnuvaId },
            db => KayittakiTurnuva(db, turnuvaId));

    /// <summary>Yeni takım başvurusu kaydeder. Takım ve oyuncular ancak onayla oluşur.</summary>
    public BasvuruSonucu BasvuruOlustur(string kayitAnahtari, BasvuruIstegi istek)
    {
        var sonuc = Yazma.Yap(db =>
        {
            var kayit = AnahtarBul(db, kayitAnahtari, ErisimTuru.Kayit, "Kayıt bağlantısı geçersiz.");
            if (!kayit.Aktif || kayit.TurnuvaId is not int turnuvaId)
                throw new DogrulamaHatasi("Kayıtlar kapandı; bu bağlantıyla artık başvurulamıyor.");

            var turnuva = KayittakiTurnuva(db, turnuvaId);
            var basvuru = new Basvuru
            {
                TurnuvaId = turnuvaId,
                TakimAdi = istek.TakimAdi,
                Kisaltma = istek.Kisaltma,
                RozetRengi = istek.RozetRengi
            };
            // Onayda takılacak bir ad ya da kısaltma kaptana şimdiden söylenir.
            new TakimServisi().EklemeKurallariniDenetle(db, YeniTakim(basvuru, turnuva.OyunId));

            db.Basvurular.Add(basvuru);
            db.SaveChanges();
            var davet = ErisimServisi.Ekle(db, new ErisimAnahtari
            {
                Tur = ErisimTuru.TakimDaveti,
                TurnuvaId = turnuvaId,
                BasvuruId = basvuru.Id
            });
            db.SaveChanges();
            return new BasvuruSonucu(basvuru.Id, davet.Anahtar);
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.Basvuru, sonuc.BasvuruId);
        return sonuc;
    }

    /// <summary>Oyuncuyu onay bekleyen başvurunun kadrosuna ekler.</summary>
    public void OyuncuKatil(string takimDavetAnahtari, string nick, string? rol)
    {
        int oyuncuId = Yazma.Yap(db =>
        {
            const string kapali = "Bu davet bağlantısı kapandı; kadroyu artık yalnızca organizatör değiştirebilir.";
            var davet = AnahtarBul(db, takimDavetAnahtari, ErisimTuru.TakimDaveti, GecersizDavet);
            if (!davet.Aktif)
                throw new DogrulamaHatasi(kapali);
            if (davet.BasvuruId is not int basvuruId)
                throw new DogrulamaHatasi("Kadroya oyuncu eklemeden önce kaptan daveti kabul etmeli.");

            var basvuru = db.Basvurular.Include(b => b.Oyuncular).First(b => b.Id == basvuruId);
            if (basvuru.Durum != BasvuruDurumu.Bekliyor)
                throw new DogrulamaHatasi(kapali);

            var turnuva = KayittakiTurnuva(db, basvuru.TurnuvaId);
            var oyuncu = new BasvuruOyuncusu { Nick = nick, Rol = rol };

            // Davet edilen takımın mevcut kadrosu da sayılır.
            var kadro = basvuru.Davetli
                ? DavetEdilebilirTakim(db, turnuva, basvuru.MevcutTakimId).Oyuncular.Select(o => o.Nick).ToList()
                : new List<string>();
            kadro.AddRange(basvuru.Oyuncular.Select(o => o.Nick));
            NickBenzersizOlmali(kadro, oyuncu.Nick);

            int sinir = turnuva.Oyun.TakimBasinaOyuncu + OyuncuServisi.YedekSiniri;
            if (kadro.Count >= sinir)
                throw new DogrulamaHatasi(
                    $"Kadro dolu: {turnuva.Oyun.Ad} takımlarında en fazla {sinir} oyuncu olabilir " +
                    $"({turnuva.Oyun.TakimBasinaOyuncu} asıl + {OyuncuServisi.YedekSiniri} yedek).");

            basvuru.Oyuncular.Add(oyuncu);
            db.SaveChanges();
            return oyuncu.Id;
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.OyuncuKatildi, oyuncuId);
    }

    /// <summary>
    /// Başvuruyu gerçek kayıtlara dönüştürür: yeni takımsa takım kurulur, oyuncular kadroya girer ve takım
    /// turnuvaya katılır. Kurallardan biri tutmazsa hiçbir şey kaydedilmez, başvuru bekler.
    /// </summary>
    public void Onayla(int basvuruId)
    {
        Yazma.Yap(db =>
        {
            var basvuru = BekleyenBasvuru(db, basvuruId);
            var turnuva = KayittakiTurnuva(db, basvuru.TurnuvaId);

            int kontenjan = turnuva.Kontenjan ?? turnuva.EnFazlaTakim;
            if (turnuva.Katilimcilar.Count >= kontenjan)
                throw new DogrulamaHatasi($"Kontenjan dolu ({kontenjan} takım); başvuru beklemede kalıyor.");
            int sira = turnuva.Katilimcilar.Select(k => k.Sira).DefaultIfEmpty().Max() + 1;

            Takim takim;
            if (basvuru.Davetli)
            {
                takim = DavetEdilebilirTakim(db, turnuva, basvuru.MevcutTakimId);
            }
            else
            {
                takim = YeniTakim(basvuru, turnuva.OyunId);
                new TakimServisi().IslemIcindeEkle(db, takim);
            }

            var kadro = takim.Oyuncular.Select(o => o.Nick).ToList();
            var oyuncular = new OyuncuServisi();
            foreach (var aday in basvuru.Oyuncular.OrderBy(o => o.Id))
            {
                // Servisin SQL karşılaştırması Türkçe harflerde büyük/küçük ayırdığı için burada da bakılır.
                NickBenzersizOlmali(kadro, aday.Nick);
                oyuncular.IslemIcindeEkle(db, new Oyuncu { Nick = aday.Nick, Rol = aday.Rol, TakimId = takim.Id });
                kadro.Add(aday.Nick);
            }

            db.TurnuvaTakimlari.Add(new TurnuvaTakim { TurnuvaId = turnuva.Id, TakimId = takim.Id, Sira = sira });
            basvuru.Durum = BasvuruDurumu.Onaylandi;
            ErisimServisi.Kapat(db.ErisimAnahtarlari.Where(a => a.BasvuruId == basvuruId));
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.Basvuru, basvuruId);
    }

    /// <summary>Başvuruyu reddeder ve davet bağlantısını kapatır.</summary>
    public void Reddet(int basvuruId)
    {
        Yazma.Yap(db =>
        {
            BekleyenBasvuru(db, basvuruId).Durum = BasvuruDurumu.Reddedildi;
            ErisimServisi.Kapat(db.ErisimAnahtarlari.Where(a => a.BasvuruId == basvuruId));
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.Basvuru, basvuruId);
    }

    /// <summary>
    /// Kayıtlı bir takıma özel davet anahtarı üretir (kabul edilmemiş açık davet varsa onu döndürür).
    /// </summary>
    public string TakimDavetEt(int turnuvaId, int takimId) =>
        ErisimServisi.BulYaDaUret(
            db => db.ErisimAnahtarlari.Where(a =>
                a.Tur == ErisimTuru.TakimDaveti && a.TurnuvaId == turnuvaId && a.TakimId == takimId && a.BasvuruId == null),
            new ErisimAnahtari { Tur = ErisimTuru.TakimDaveti, TurnuvaId = turnuvaId, TakimId = takimId },
            db =>
            {
                var turnuva = KayittakiTurnuva(db, turnuvaId);
                var takim = DavetEdilebilirTakim(db, turnuva, takimId);
                BekleyenKabulOlmamali(db, turnuva, takim);
            });

    /// <summary>Kaptanın "Katılıyoruz" yanıtı: davet edilen takım için onay bekleyen başvuru açar.</summary>
    public void DaveteKatil(string davetAnahtari)
    {
        int basvuruId = Yazma.Yap(db =>
        {
            var davet = AnahtarBul(db, davetAnahtari, ErisimTuru.TakimDaveti, GecersizDavet);
            if (davet.TakimId is not int takimId || davet.TurnuvaId is not int turnuvaId)
                throw new DogrulamaHatasi(GecersizDavet);
            if (davet.BasvuruId is not null)
                throw new DogrulamaHatasi("Bu davet daha önce kullanılmış.");
            if (!davet.Aktif)
                throw new DogrulamaHatasi("Bu davet iptal edilmiş ya da kayıtlar kapanmış.");

            var turnuva = KayittakiTurnuva(db, turnuvaId);
            var takim = DavetEdilebilirTakim(db, turnuva, takimId);
            BekleyenKabulOlmamali(db, turnuva, takim);

            var basvuru = new Basvuru
            {
                TurnuvaId = turnuvaId,
                MevcutTakimId = takim.Id,
                Davetli = true,
                TakimAdi = takim.Ad,
                Kisaltma = takim.Kisaltma,
                RozetRengi = takim.RozetRengi
            };
            db.Basvurular.Add(basvuru);
            db.SaveChanges();
            davet.BasvuruId = basvuru.Id;
            db.SaveChanges();
            return basvuru.Id;
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.Basvuru, basvuruId);
    }

    /// <summary>
    /// Onaylanan takımlarla fikstürü üretir, kayıt ve davet bağlantılarını kapatır. Onay bekleyen başvurular
    /// artık onaylanamayacağı için reddedilmiş olur.
    /// </summary>
    public void KayitlariKapatVeFiksturuOlustur(int turnuvaId, bool kuraCek)
    {
        Yazma.Yap(db =>
        {
            var turnuva = KayittakiTurnuva(db, turnuvaId);
            var takimlar = turnuva.Katilimcilar.OrderBy(k => k.Sira).Select(k => k.Takim).ToList();
            if (!turnuva.TakimSayisiUygunMu(takimlar.Count, out var neden))
                throw new DogrulamaHatasi($"{neden} Şu an {takimlar.Count} onaylı takım var.");

            TurnuvaServisi.FiksturuUret(db, turnuva, takimlar, kuraCek);

            ErisimServisi.Kapat(db.ErisimAnahtarlari.Where(a =>
                a.TurnuvaId == turnuvaId && (a.Tur == ErisimTuru.Kayit || a.Tur == ErisimTuru.TakimDaveti)));
            foreach (var basvuru in db.Basvurular.Where(b => b.TurnuvaId == turnuvaId && b.Durum == BasvuruDurumu.Bekliyor))
                basvuru.Durum = BasvuruDurumu.Reddedildi;

            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
    }

    /// <summary>Turnuvanın her durumdaki başvuruları, geliş sırasıyla ve oyuncularıyla.</summary>
    public List<Basvuru> Basvurular(int turnuvaId)
    {
        using var db = new LobiContext();
        return db.Basvurular
            .Include(b => b.Oyuncular)
            .Where(b => b.TurnuvaId == turnuvaId)
            .OrderBy(b => b.Tarih)
            .ThenBy(b => b.Id)
            .AsNoTracking()
            .ToList();
    }

    /// <summary>Kaydı hâlâ açık olabilecek (fikstürü üretilmemiş) turnuvayı oyunu ve katılımcılarıyla yükler.</summary>
    private static Turnuva KayittakiTurnuva(LobiContext db, int turnuvaId)
    {
        var turnuva = db.Turnuvalar
            .Include(t => t.Oyun)
            .Include(t => t.Katilimcilar).ThenInclude(k => k.Takim)
            .Include(t => t.Maclar)
            .AsSplitQuery()
            .FirstOrDefault(t => t.Id == turnuvaId)
            ?? throw new DogrulamaHatasi("Turnuva bulunamadı; silinmiş olabilir.");

        if (turnuva.Durum != TurnuvaDurumu.Hazirlaniyor || turnuva.Maclar.Count > 0)
            throw new DogrulamaHatasi("Kayıtlar kapalı: bu turnuvanın fikstürü oluşturulmuş.");

        return turnuva;
    }

    /// <summary>
    /// Davet edilen takımın katılımcı kurallarına (var olmalı, turnuvanın oyununda oynamalı, henüz katılmamış
    /// olmalı) uyduğunu denetler ve kadrosuyla döndürür.
    /// </summary>
    private static Takim DavetEdilebilirTakim(LobiContext db, Turnuva turnuva, int? takimId)
    {
        var takim = db.Takimlar.Include(t => t.Oyuncular).FirstOrDefault(t => t.Id == takimId)
            ?? throw new DogrulamaHatasi("Davet edilen takım bulunamadı; silinmiş olabilir.");

        if (takim.OyunId != turnuva.OyunId)
            throw new DogrulamaHatasi("Turnuvaya yalnızca turnuvanın oyunundaki takımlar katılabilir.");
        if (turnuva.Katilimcilar.Any(k => k.TakimId == takim.Id))
            throw new DogrulamaHatasi($"{takim.Ad} zaten bu turnuvaya katılıyor.");

        return takim;
    }

    private static void BekleyenKabulOlmamali(LobiContext db, Turnuva turnuva, Takim takim)
    {
        if (db.Basvurular.Any(b => b.TurnuvaId == turnuva.Id && b.MevcutTakimId == takim.Id && b.Durum == BasvuruDurumu.Bekliyor))
            throw new DogrulamaHatasi($"{takim.Ad} daveti kabul etti; başvurusu onay bekliyor.");
    }

    private static Basvuru BekleyenBasvuru(LobiContext db, int basvuruId)
    {
        var basvuru = db.Basvurular.Include(b => b.Oyuncular).FirstOrDefault(b => b.Id == basvuruId)
            ?? throw new DogrulamaHatasi("Başvuru bulunamadı; turnuvası silinmiş olabilir.");

        if (basvuru.Durum != BasvuruDurumu.Bekliyor)
            throw new DogrulamaHatasi("Bu başvuru zaten sonuçlandırılmış.");

        return basvuru;
    }

    /// <summary>Anahtarı açık ya da kapalı bulur; hangi durumda ne denileceğine çağıran karar verir.</summary>
    private static ErisimAnahtari AnahtarBul(LobiContext db, string anahtar, ErisimTuru tur, string gecersizMesaji) =>
        db.ErisimAnahtarlari.FirstOrDefault(a => a.Anahtar == anahtar && a.Tur == tur)
        ?? throw new DogrulamaHatasi(gecersizMesaji);

    private static void NickBenzersizOlmali(IEnumerable<string> kadro, string nick)
    {
        if (kadro.Contains(nick, StringComparer.OrdinalIgnoreCase))
            throw new DogrulamaHatasi($"Kadroda \"{nick}\" nickli bir oyuncu zaten var.", nameof(Oyuncu.Nick));
    }

    private static Takim YeniTakim(Basvuru basvuru, int oyunId) => new()
    {
        Ad = basvuru.TakimAdi,
        Kisaltma = basvuru.Kisaltma,
        RozetRengi = basvuru.RozetRengi,
        OyunId = oyunId
    };
}
