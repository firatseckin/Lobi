using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>Sonuç girildikten sonra ekrana söylenecekler: yeni tur açıldı mı, turnuva bitti mi.</summary>
public record SonucOzeti(string? YeniTurAdi, string? Sampiyon)
{
    public bool YeniTurOlustu => YeniTurAdi is not null;

    public bool TurnuvaBitti => Sampiyon is not null;
}

/// <summary>Sonuç ekranında bir seferde kaydedilen her şey.</summary>
public record SonucGirisi(int Skor1, int Skor2, int? MvpOyuncuId)
{
    /// <summary>Oynanan haritalar sırasıyla; null ise maçın haritalarına dokunulmaz, boş liste hepsini siler.</summary>
    public IReadOnlyList<HaritaGirisi>? Haritalar { get; init; }

    /// <summary>Maçın bütün istatistikleri; null ise kayıtlı olanlara dokunulmaz, boş liste hepsini siler.</summary>
    public IReadOnlyList<IstatistikSatiri>? Istatistikler { get; init; }

    /// <summary>
    /// Ekran açıldığında görünen olayların kimlikleri. Verilirse ve bu arada (telefondan) olay eklenmiş ya da
    /// geri alınmışsa kayıt reddedilir; eski skor yeni golün üstüne yazılmaz.
    /// </summary>
    public IReadOnlyList<int>? GorulenOlaylar { get; init; }
}

/// <summary>
/// Maç sonuçlarının girildiği ve silindiği servis. Sonuç girilince turnuvanın durumu güncellenir;
/// eleme turnuvasında bir tur tamamlanınca kazananlardan sonraki tur otomatik oluşturulur.
/// </summary>
public class MacServisi
{
    /// <summary>Tüm maçlar; turnuvası (oyunu ve katılımcılarıyla) ve iki takımı yüklü gelir.</summary>
    public List<Mac> Listele()
    {
        using var db = new LobiContext();
        return db.Maclar
            .Include(m => m.Turnuva).ThenInclude(t => t.Oyun)
            .Include(m => m.Turnuva).ThenInclude(t => t.Katilimcilar)
            .Include(m => m.Takim1)
            .Include(m => m.Takim2)
            .Include(m => m.Olaylar) // canlı maçın skoru olaylardadır
            .AsSplitQuery()
            .AsNoTrackingWithIdentityResolution()
            .OrderBy(m => m.Turnuva.Ad).ThenBy(m => m.Tur).ThenBy(m => m.EslesmeNo)
            .ToList();
    }

    /// <summary>Sonuç penceresi ve canlı panel için maçı turnuvası, oyunu, kadroları, olayları ve MVP'siyle getirir.</summary>
    public Mac? Getir(int macId)
    {
        using var db = new LobiContext();
        return db.Maclar
            .Include(m => m.Turnuva).ThenInclude(t => t.Katilimcilar)
            .Include(m => m.Turnuva).ThenInclude(t => t.Oyun)
            .Include(m => m.Olaylar)
            .Include(m => m.Takim1).ThenInclude(t => t.Oyuncular)
            .Include(m => m.Takim2).ThenInclude(t => t.Oyuncular)
            .Include(m => m.MvpOyuncu)
            .AsSplitQuery()
            .AsNoTrackingWithIdentityResolution()
            .FirstOrDefault(m => m.Id == macId);
    }

    /// <summary>AI tahminini maça kaydeder (tahmin de turnuvanın skor kuralına uymalıdır).</summary>
    public void TahminKaydet(int macId, int skor1, int skor2, string gerekce)
    {
        Yazma.Yap(db =>
        {
            var mac = db.Maclar.Include(m => m.Turnuva).FirstOrDefault(m => m.Id == macId)
                ?? throw new DogrulamaHatasi("Maç bulunamadı; silinmiş olabilir.");
            mac.TahminKaydet(skor1, skor2, gerekce);
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
    }

    public void TahminiSil(int macId)
    {
        Yazma.Yap(db =>
        {
            var mac = db.Maclar.Find(macId) ?? throw new DogrulamaHatasi("Maç bulunamadı; silinmiş olabilir.");
            mac.TahminiSil();
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
    }

    /// <summary>Tahmini yapılmış ve sonra oynanmış maçlarda AI'ın isabeti.</summary>
    public TahminBasarisi TahminBasarisi()
    {
        using var db = new LobiContext();
        var maclar = db.Maclar
            .Where(m => m.Durum == MacDurumu.Oynandi && m.TahminSkor1 != null && m.TahminSkor2 != null)
            .AsNoTracking()
            .ToList();
        return new TahminBasarisi(
            maclar.Count,
            maclar.Count(m => m.TahminKazananiBildi == true),
            maclar.Count(m => m.TahminSkoruBildi == true));
    }

    /// <summary>Sonucu girer; maçın MVP'si olduğu gibi kalır.</summary>
    public SonucOzeti SonucGir(int macId, int skor1, int skor2) => SonucuKaydet(macId, skor1, skor2, mvpDegisiyor: false, null);

    /// <summary>Sonucu ve maçın MVP'sini birlikte kaydeder; <paramref name="mvpOyuncuId"/> null ise MVP kaldırılır.</summary>
    public SonucOzeti SonucGir(int macId, int skor1, int skor2, int? mvpOyuncuId) => SonucuKaydet(macId, skor1, skor2, mvpDegisiyor: true, mvpOyuncuId);

    /// <summary>
    /// Sonuç ekranının kaydı: skor, MVP, haritalar ve istatistikler tek işlemde yazılır, biri kurala uymazsa
    /// hiçbiri yazılmaz. Skor haritalardan farklı olabilir (hükmen galibiyet, penaltılar); canlı maçı da bitirir.
    /// </summary>
    public SonucOzeti SonucKaydet(int macId, SonucGirisi giris)
    {
        var ozet = Yazma.Yap(db =>
        {
            if (giris.GorulenOlaylar is { } gorulen)
            {
                var simdiki = db.MacOlaylari.Where(o => o.MacId == macId).Select(o => o.Id).ToHashSet();
                if (!simdiki.SetEquals(gorulen))
                    throw new DogrulamaHatasi(
                        "Bu pencere açıkken maçın olayları değişti (telefondan giriş yapılmış olabilir). " +
                        "Pencereyi kapatıp güncel skorla yeniden açın.", tur: HataTuru.Cakisma);
            }

            var sonuc = SonucuUygula(db, macId, giris.Skor1, giris.Skor2, mvpDegisiyor: true, giris.MvpOyuncuId);

            if (giris.Haritalar is { } haritalar)
            {
                db.Maclar
                    .Include(m => m.Turnuva).ThenInclude(t => t.Oyun)
                    .Include(m => m.Olaylar)
                    .First(m => m.Id == macId)
                    .HaritalariYaz(haritalar);
                db.SaveChanges();
            }

            if (giris.Istatistikler is { } istatistikler)
                IstatistikServisi.Yaz(db, macId, istatistikler);
            return sonuc;
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.Sonuc, macId);
        return ozet;
    }

    /// <summary>Maçın yayın adresini kaydeder; boş metin adresi siler.</summary>
    public void YayinBaglantisiKaydet(int macId, string? adres)
    {
        Yazma.Yap(db =>
        {
            var mac = db.Maclar.Find(macId)
                ?? throw new DogrulamaHatasi("Maç bulunamadı; turnuvası silinmiş olabilir.");
            mac.YayinBaglantisi = adres;
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
    }

    private static SonucOzeti SonucuKaydet(int macId, int skor1, int skor2, bool mvpDegisiyor, int? mvpOyuncuId)
    {
        var ozet = Yazma.Yap(db => SonucuUygula(db, macId, skor1, skor2, mvpDegisiyor, mvpOyuncuId));
        DegisiklikYayini.Bildir(DegisiklikTuru.Sonuc, macId);
        return ozet;
    }

    /// <summary>
    /// Sonuç kaydının kendisi; işlemi (transaction) ve yayını çağıran yönetir. Canlı maç bitirilirken
    /// skor okunduğu kilit bırakılmadan kaydedilsin diye <see cref="CanliMacServisi"/> de kullanır.
    /// </summary>
    internal static SonucOzeti SonucuUygula(LobiContext db, int macId, int skor1, int skor2, bool mvpDegisiyor, int? mvpOyuncuId)
    {
        var turnuva = TurnuvayiYukle(db, macId);
        var mac = turnuva.Maclar.First(m => m.Id == macId);

        // Kural türe göre değişir (elemede beraberlik yok); sonraki turlara dokunmadan önce denetlenir.
        turnuva.SonucuDogrula(skor1, skor2);

        if (turnuva is ElemeTurnuvasi eleme)
        {
            bool kazananDegisiyor = mac.Durum != MacDurumu.Oynandi || (skor1 > skor2) != (mac.Skor1 > mac.Skor2);
            if (kazananDegisiyor)
                SonrakiTurlariTemizle(db, eleme, mac.Tur);
        }

        mac.SonucGir(skor1, skor2);

        // MVP değişmediyse yeniden denetlenmez: oyuncu sonradan takım değiştirmiş olabilir.
        if (mvpDegisiyor && mvpOyuncuId != mac.MvpOyuncuId)
        {
            var mvp = mvpOyuncuId is int oyuncuId
                ? db.Oyuncular.Find(oyuncuId) ?? throw new DogrulamaHatasi("Seçilen MVP oyuncusu bulunamadı; silinmiş olabilir.")
                : null;
            mac.MvpBelirle(mvp);
        }

        var ozet = DurumuGuncelle(db, turnuva, mac.Tur);
        db.SaveChanges();
        return ozet;
    }

    public void SonucuSil(int macId)
    {
        Yazma.Yap(db =>
        {
            var turnuva = TurnuvayiYukle(db, macId);
            var mac = turnuva.Maclar.First(m => m.Id == macId);

            if (mac.Durum != MacDurumu.Oynandi)
                throw new DogrulamaHatasi("Bu maçın sonucu henüz girilmemiş.");

            if (turnuva is ElemeTurnuvasi eleme)
                SonrakiTurlariTemizle(db, eleme, mac.Tur);

            // Olaylar yüklenmeden silinemez; sonuçla birlikte canlı akış da temizlenir.
            db.Entry(mac).Collection(m => m.Olaylar).Load();
            mac.SonucuSil();
            // Oyuncu istatistikleri silinen sonuca aittir.
            db.OyuncuMacIstatistikleri.RemoveRange(db.OyuncuMacIstatistikleri.Where(i => i.MacId == macId));
            turnuva.Durum = TurnuvaDurumu.DevamEdiyor;
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.Sonuc, macId);
    }

    /// <summary>AI Spiker'ın yazdığı (ya da kullanıcının düzelttiği) özeti maça kaydeder; boş metin özeti siler.</summary>
    /// <param name="yazilanSkor">Özetin anlattığı skor; verilirse ve maçın sonucu artık bu değilse kaydedilmez.</param>
    public void AiOzetiKaydet(int macId, string? ozet, (int Skor1, int Skor2)? yazilanSkor = null)
    {
        Yazma.Yap(db =>
        {
            var mac = db.Maclar.Find(macId)
                ?? throw new DogrulamaHatasi("Maç bulunamadı; turnuvası silinmiş olabilir.");
            if (yazilanSkor is { } skor && (mac.Skor1, mac.Skor2) != (skor.Skor1, skor.Skor2))
                throw new DogrulamaHatasi("Özet yazılırken maçın sonucu değişti; özet kaydedilmedi. Yeniden üretin.");
            mac.AiOzet = string.IsNullOrWhiteSpace(ozet) ? null : ozet.Trim();
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
    }

    /// <summary>Lig turnuvasının güncel puan tablosu.</summary>
    public List<PuanSatiri> PuanDurumu(int turnuvaId)
    {
        using var db = new LobiContext();
        var turnuva = db.Turnuvalar
            .Include(t => t.Katilimcilar).ThenInclude(k => k.Takim)
            .Include(t => t.Maclar)
            .AsSplitQuery()
            .AsNoTracking()
            .FirstOrDefault(t => t.Id == turnuvaId)
            ?? throw new DogrulamaHatasi("Turnuva bulunamadı; silinmiş olabilir.");

        if (turnuva is not LigTurnuvasi lig)
            throw new DogrulamaHatasi("Puan tablosu yalnızca lig turnuvalarında hesaplanır.");

        return lig.PuanDurumuHesapla(lig.Katilimcilar.Select(k => k.Takim), lig.Maclar);
    }

    /// <summary>Turnuvanın şampiyonu; turnuva bitmediyse null.</summary>
    public static Takim? Sampiyon(Turnuva turnuva, IReadOnlyList<PuanSatiri>? puanDurumu = null)
    {
        if (turnuva.Maclar.Count == 0 || turnuva.Maclar.Any(m => m.Durum != MacDurumu.Oynandi))
            return null;

        return turnuva switch
        {
            ElemeTurnuvasi when turnuva.Maclar.Count(m => m.Tur == turnuva.Maclar.Max(x => x.Tur)) == 1
                => turnuva.Maclar.OrderByDescending(m => m.Tur).First().Kazanan,
            LigTurnuvasi lig => (puanDurumu ?? lig.PuanDurumuHesapla(lig.Katilimcilar.Select(k => k.Takim), lig.Maclar))
                .FirstOrDefault()?.Takim,
            _ => null
        };
    }

    /// <summary>Maçın turnuvasını tüm maçları, iki takımı ve katılımcılarıyla değiştirilebilir halde yükler.</summary>
    private static Turnuva TurnuvayiYukle(LobiContext db, int macId)
    {
        int turnuvaId = db.Maclar.Where(m => m.Id == macId).Select(m => (int?)m.TurnuvaId).FirstOrDefault()
            ?? throw new DogrulamaHatasi("Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.");

        return db.Turnuvalar
            .Include(t => t.Katilimcilar).ThenInclude(k => k.Takim)
            .Include(t => t.Maclar).ThenInclude(m => m.Takim1)
            .Include(t => t.Maclar).ThenInclude(m => m.Takim2)
            .AsSplitQuery()
            .First(t => t.Id == turnuvaId);
    }

    /// <summary>
    /// Eleme turnuvasında verilen turdan sonraki turları siler; sonucu değişen maçın kazananı
    /// ileride oynamış olabileceği için oynanmış ya da canlı bir maç varsa değişikliğe izin vermez.
    /// </summary>
    private static void SonrakiTurlariTemizle(LobiContext db, ElemeTurnuvasi eleme, int tur)
    {
        var sonrakiler = eleme.Maclar.Where(m => m.Tur > tur).ToList();
        if (sonrakiler.Count == 0)
            return;

        if (sonrakiler.Any(m => m.Durum == MacDurumu.Oynandi))
        {
            throw new DogrulamaHatasi(
                $"Bu maçın kazananı {eleme.TurAdi(tur + 1)} turunda oynadı. Kazananı değiştirmek ya da sonucu " +
                "silmek için önce sonraki turların sonuçlarını silin.");
        }

        // Canlı maç henüz oynanmamış sayılır, ama silinirse ekrandan ve olaylarıyla birlikte kaybolur.
        if (sonrakiler.Any(m => m.Durum == MacDurumu.Canli))
        {
            throw new DogrulamaHatasi(
                $"Bu maçın kazananının yer aldığı {eleme.TurAdi(tur + 1)} turunda canlı bir maç var. Kazananı " +
                "değiştirmek ya da sonucu silmek için önce o maçı bitirip sonucunu silin.");
        }

        foreach (var mac in sonrakiler)
        {
            eleme.Maclar.Remove(mac);
            db.Maclar.Remove(mac);
        }
    }

    /// <summary>Turnuvanın durumunu günceller; eleme turu tamamlandıysa sonraki turu oluşturur.</summary>
    private static SonucOzeti DurumuGuncelle(LobiContext db, Turnuva turnuva, int tur)
    {
        string? yeniTur = null;

        if (turnuva is ElemeTurnuvasi eleme)
        {
            var buTur = eleme.Maclar.Where(m => m.Tur == tur).ToList();
            bool turBitti = buTur.All(m => m.Durum == MacDurumu.Oynandi);
            bool sonrakiTurVar = eleme.Maclar.Any(m => m.Tur > tur);

            if (turBitti && buTur.Count > 1 && !sonrakiTurVar)
            {
                foreach (var mac in eleme.SonrakiTuruOlustur(buTur))
                {
                    mac.Tarih = TurnuvaServisi.MacTarihi(eleme, mac.Tur);
                    eleme.Maclar.Add(mac);
                    db.Maclar.Add(mac);
                }

                yeniTur = eleme.TurAdi(tur + 1);
            }
        }

        var sampiyon = Sampiyon(turnuva);
        turnuva.Durum = sampiyon is null ? TurnuvaDurumu.DevamEdiyor : TurnuvaDurumu.Tamamlandi;
        return new SonucOzeti(yeniTur, sampiyon?.Ad);
    }
}

/// <summary>AI tahminlerinin isabeti: oynanmış ve tahmini olan maç sayısı, kazananı ve tam skoru bildikleri.</summary>
public record TahminBasarisi(int Toplam, int KazananiBildi, int SkoruBildi)
{
    public int? Yuzde => Toplam == 0 ? null : (int)Math.Round(100.0 * KazananiBildi / Toplam);
}
