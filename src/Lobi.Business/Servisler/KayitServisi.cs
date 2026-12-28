using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>Kayıt bağlantısından gelen takım başvurusu.</summary>
public record BasvuruIstegi(string TakimAdi, string Kisaltma, string RozetRengi);

/// <summary>Kaydedilen başvuru ve oyuncuların kadroya katılacağı bağlantının anahtarı.</summary>
public record BasvuruSonucu(int BasvuruId, string TakimDavetAnahtari);

/// <summary>
/// Kayıt bağlantısının gösterdiği turnuva. <paramref name="Turnuva"/> oyunu ve katılımcılarıyla yüklüdür;
/// kayıt kapalıysa <paramref name="KapaliNedeni"/> doludur.
/// </summary>
public record KayitDurumu(Turnuva Turnuva, int Kontenjan, int TakimSayisi, int KadroSiniri, string? KapaliNedeni)
{
    public bool Acik => KapaliNedeni is null;

    public int KalanYer => Math.Max(0, Kontenjan - TakimSayisi);
}

/// <summary>Kadrodaki bir oyuncunun nicki ve rolü.</summary>
public record KadroKaydi(string Nick, string? Rol);

/// <summary>
/// Takım davet bağlantısının gösterdiği durum. <paramref name="Durum"/> null ise kayıtlı takıma gönderilen
/// davet henüz kabul edilmemiştir. <paramref name="Turnuva"/> oyunuyla yüklüdür.
/// </summary>
public record DavetDurumu(
    Turnuva Turnuva,
    string TakimAdi,
    string Kisaltma,
    string RozetRengi,
    bool Davetli,
    BasvuruDurumu? Durum,
    IReadOnlyList<KadroKaydi> Kadro,
    int KadroSiniri)
{
    /// <summary>Bağlantıyla hâlâ bir şey yapılabiliyor mu (davet kabulü ya da kadroya katılma).</summary>
    public bool Acik => Durum is null or BasvuruDurumu.Bekliyor;
}

/// <summary>Fikstürü henüz oluşturulmamış, takımlarını kayıtla toplayan turnuva.</summary>
/// <param name="Acik">Kayıt bağlantısı açılmış mı.</param>
/// <param name="Bekleyen">Onay bekleyen başvuru sayısı.</param>
public record KayitTurnuvasi(int Id, string Ad, int OyunId, string OyunAdi, bool Acik, int Bekleyen);

/// <summary>Onay bekleyen başvuru; davet edilen takımda <paramref name="Kadro"/> takımın mevcut oyuncularını da içerir.</summary>
public record BekleyenBasvuru(
    int BasvuruId, string TakimAdi, string Kisaltma, string RozetRengi, bool Davetli, IReadOnlyList<KadroKaydi> Kadro);

/// <summary>Organizatörün başvurular ekranı. <paramref name="Turnuva"/> oyunu ve onaylanan takımlarıyla yüklüdür.</summary>
/// <param name="KayitAnahtari">Açık kayıt bağlantısının anahtarı; kayıtlar açılmadıysa null.</param>
public record KayitOzeti(
    Turnuva Turnuva, int Kontenjan, int KadroSiniri, string? KayitAnahtari, IReadOnlyList<BekleyenBasvuru> Bekleyenler)
{
    public int OnayliSayisi => Turnuva.Katilimcilar.Count;

    /// <summary>Onaylanan takım sayısı fikstür için uygun mu.</summary>
    public bool Kapatilabilir => Turnuva.TakimSayisiUygunMu(OnayliSayisi, out _);

    /// <summary>Kaç yerin dolu olduğu ve fikstür için ne eksik olduğu.</summary>
    public string DurumMetni
    {
        get
        {
            int onayli = OnayliSayisi;
            string doluluk = onayli >= Kontenjan ? $"Bütün yerler dolu ({onayli} takım)." : $"{onayli} / {Kontenjan} yer dolu.";
            if (Kapatilabilir)
                return $"{doluluk} Fikstür oluşturulabilir.";

            var uygun = Turnuva.UygunTakimSayilari();
            var yollar = new List<string>();
            if (uygun.Where(n => n > onayli && n <= Kontenjan).Select(n => (int?)n).FirstOrDefault() is int ust)
                yollar.Add($"{ust - onayli} takım daha onaylanınca");
            if (uygun.Where(n => n < onayli).Select(n => (int?)n).LastOrDefault() is int alt)
                yollar.Add($"{onayli - alt} takım çıkarılınca");
            return $"{doluluk} {string.Join(" ya da ", yollar)} fikstür oluşturulabilir.";
        }
    }
}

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
    private const string KayitKapandi = "Kayıtlar kapandı; bu bağlantıyla artık başvurulamıyor.";
    private const string DavetKapandi = "Bu davet bağlantısı kapandı; kadroyu artık yalnızca organizatör değiştirebilir.";
    private const string DavetIptal = "Bu davet iptal edilmiş ya da kayıtlar kapanmış.";

    /// <summary>Kayıt sayfasının bilgisi; kapalı bağlantıda da döner (neden kapalı olduğu söylenebilsin).</summary>
    public KayitDurumu KayitBilgisi(string kayitAnahtari)
    {
        using var db = new LobiContext();
        var kayit = AnahtarBul(db, kayitAnahtari, ErisimTuru.Kayit, "Kayıt bağlantısı geçersiz.");
        var turnuva = OyunuVeKatilimcilariyla(db, kayit.TurnuvaId);

        string? kapali = !kayit.Aktif ? KayitKapandi
            : turnuva.Durum != TurnuvaDurumu.Hazirlaniyor || db.Maclar.Any(m => m.TurnuvaId == turnuva.Id)
                ? "Kayıtlar kapalı: bu turnuvanın fikstürü oluşturulmuş."
                : null;
        return new KayitDurumu(
            turnuva,
            turnuva.Kontenjan ?? turnuva.EnFazlaTakim,
            turnuva.Katilimcilar.Count,
            KadroSiniri(turnuva),
            kapali);
    }

    /// <summary>
    /// Davet sayfasının bilgisi. Sonuçlanmış başvurunun bağlantısı kapalıdır ama sonucu ve kadroyu
    /// göstermeye devam eder; sonuçlanmadan kapatılan (iptal edilen) bağlantı hiçbir şey göstermez.
    /// </summary>
    public DavetDurumu DavetBilgisi(string davetAnahtari)
    {
        using var db = new LobiContext();
        var davet = AnahtarBul(db, davetAnahtari, ErisimTuru.TakimDaveti, GecersizDavet);
        var basvuru = davet.BasvuruId is int basvuruId
            ? db.Basvurular.Include(b => b.Oyuncular).AsNoTracking().First(b => b.Id == basvuruId)
            : null;

        if (!davet.Aktif && basvuru is null)
            throw new DogrulamaHatasi(DavetIptal, tur: HataTuru.Cakisma);
        if (!davet.Aktif && basvuru?.Durum == BasvuruDurumu.Bekliyor)
            throw new DogrulamaHatasi(DavetKapandi, tur: HataTuru.Cakisma);

        var turnuva = OyunuVeKatilimcilariyla(db, davet.TurnuvaId ?? basvuru?.TurnuvaId);
        int? takimId = basvuru is null ? davet.TakimId : basvuru.MevcutTakimId;
        var takim = takimId is null
            ? null
            : db.Takimlar.Include(t => t.Oyuncular).AsNoTracking().FirstOrDefault(t => t.Id == takimId);
        if (basvuru is null && takim is null)
            throw new DogrulamaHatasi("Davet edilen takım bulunamadı; silinmiş olabilir.", tur: HataTuru.Bulunamadi);

        // Onaylanan davette yeni oyuncular takımın kadrosuna girmiştir; beklerken ikisi ayrı durur.
        var kadro = new List<KadroKaydi>();
        bool takimKadrosu = basvuru is null || basvuru.Davetli && basvuru.Durum != BasvuruDurumu.Reddedildi;
        if (takimKadrosu && takim is not null)
            kadro.AddRange(takim.Oyuncular.OrderBy(o => o.Id).Select(o => new KadroKaydi(o.Nick, o.Rol)));
        if (basvuru is not null && !(basvuru.Davetli && basvuru.Durum == BasvuruDurumu.Onaylandi))
            kadro.AddRange(basvuru.Oyuncular.OrderBy(o => o.Id).Select(o => new KadroKaydi(o.Nick, o.Rol)));

        return new DavetDurumu(
            turnuva,
            basvuru?.TakimAdi ?? takim!.Ad,
            basvuru?.Kisaltma ?? takim!.Kisaltma,
            basvuru?.RozetRengi ?? takim!.RozetRengi,
            basvuru?.Davetli ?? true,
            basvuru?.Durum,
            kadro,
            KadroSiniri(turnuva));
    }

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
                throw new DogrulamaHatasi(KayitKapandi, tur: HataTuru.Cakisma);

            var turnuva = KayittakiTurnuva(db, turnuvaId);
            if (db.Basvurular.Count(b => b.TurnuvaId == turnuvaId && b.Durum == BasvuruDurumu.Bekliyor) >= BekleyenSiniri(turnuva))
            {
                throw new DogrulamaHatasi(
                    "Şu an çok fazla bekleyen başvuru var. Organizatör onlara bakınca yeniden dene.", tur: HataTuru.Cakisma);
            }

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
            var davet = AnahtarBul(db, takimDavetAnahtari, ErisimTuru.TakimDaveti, GecersizDavet);
            if (!davet.Aktif)
                throw new DogrulamaHatasi(DavetKapandi, tur: HataTuru.Cakisma);
            if (davet.BasvuruId is not int basvuruId)
                throw new DogrulamaHatasi("Kadroya oyuncu eklemeden önce kaptan daveti kabul etmeli.", tur: HataTuru.Cakisma);

            var basvuru = db.Basvurular.Include(b => b.Oyuncular).First(b => b.Id == basvuruId);
            if (basvuru.Durum != BasvuruDurumu.Bekliyor)
                throw new DogrulamaHatasi(DavetKapandi, tur: HataTuru.Cakisma);

            var turnuva = KayittakiTurnuva(db, basvuru.TurnuvaId);
            var oyuncu = new BasvuruOyuncusu { Nick = nick, Rol = rol };

            // Davet edilen takımın mevcut kadrosu da sayılır.
            var kadro = basvuru.Davetli
                ? DavetEdilebilirTakim(db, turnuva, basvuru.MevcutTakimId).Oyuncular.Select(o => o.Nick).ToList()
                : new List<string>();
            kadro.AddRange(basvuru.Oyuncular.Select(o => o.Nick));
            NickBenzersizOlmali(kadro, oyuncu.Nick);

            int sinir = KadroSiniri(turnuva);
            if (kadro.Count >= sinir)
                throw new DogrulamaHatasi(
                    $"Kadro dolu: {turnuva.Oyun.Ad} takımlarında en fazla {sinir} oyuncu olabilir " +
                    $"({turnuva.Oyun.TakimBasinaOyuncu} asıl + {OyuncuServisi.YedekSiniri} yedek).",
                    tur: HataTuru.Cakisma);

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
                throw new DogrulamaHatasi(
                    $"Kontenjan dolu ({kontenjan} takım); başvuru beklemede kalıyor.", tur: HataTuru.Cakisma);
            int sira = turnuva.Katilimcilar.Select(k => k.Sira).DefaultIfEmpty().Max() + 1;

            Takim takim;
            if (basvuru.Davetli)
            {
                takim = DavetEdilebilirTakim(db, turnuva, basvuru.MevcutTakimId);
            }
            else
            {
                takim = YeniTakim(basvuru, turnuva.OyunId);
                takim.Ornek = basvuru.Ornek;
                new TakimServisi().IslemIcindeEkle(db, takim);
                basvuru.MevcutTakimId = takim.Id;
            }

            var oyuncular = new OyuncuServisi();
            foreach (var aday in basvuru.Oyuncular.OrderBy(o => o.Id))
                oyuncular.IslemIcindeEkle(db, new Oyuncu { Nick = aday.Nick, Rol = aday.Rol, TakimId = takim.Id, Ornek = aday.Ornek });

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
    /// Onaylanmış takımı, fikstür oluşmadan önce turnuvadan çıkarır; yeri boşalır. Takım ve oyuncuları silinmez,
    /// takım yeniden davet edilebilir. Başvurusu reddedilmiş sayılır, kaptanın sayfası da bunu gösterir.
    /// </summary>
    public void TakimiCikar(int turnuvaId, int takimId)
    {
        Yazma.Yap(db =>
        {
            var turnuva = KayittakiTurnuva(db, turnuvaId);
            var katilimci = turnuva.Katilimcilar.FirstOrDefault(k => k.TakimId == takimId)
                ?? throw new DogrulamaHatasi("Bu takım turnuvaya katılmıyor; daha önce çıkarılmış olabilir.", tur: HataTuru.Bulunamadi);

            db.TurnuvaTakimlari.Remove(katilimci);
            int sira = 1;
            foreach (var kalan in turnuva.Katilimcilar.Where(k => k.TakimId != takimId).OrderBy(k => k.Sira).ToList())
                kalan.Sira = sira++;

            foreach (var basvuru in db.Basvurular.Where(b =>
                b.TurnuvaId == turnuvaId && b.MevcutTakimId == takimId && b.Durum == BasvuruDurumu.Onaylandi))
                basvuru.Durum = BasvuruDurumu.Reddedildi;
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir();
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
                throw new DogrulamaHatasi("Bu davet daha önce kullanılmış.", tur: HataTuru.Cakisma);
            if (!davet.Aktif)
                throw new DogrulamaHatasi(DavetIptal, tur: HataTuru.Cakisma);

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

    /// <summary>
    /// Kaydı süren (fikstürü üretilmemiş) turnuvalar; en son oluşturulan başta. Kayıt bağlantısı henüz
    /// açılmamış olanlar da listededir.
    /// </summary>
    public List<KayitTurnuvasi> KayitTurnuvalari()
    {
        using var db = new LobiContext();
        return db.Turnuvalar
            .Where(t => t.Durum == TurnuvaDurumu.Hazirlaniyor && !t.Maclar.Any())
            .OrderByDescending(t => t.Id)
            .Select(t => new KayitTurnuvasi(
                t.Id,
                t.Ad,
                t.OyunId,
                t.Oyun.Ad,
                db.ErisimAnahtarlari.Any(a => a.Tur == ErisimTuru.Kayit && a.TurnuvaId == t.Id && a.Aktif),
                db.Basvurular.Count(b => b.TurnuvaId == t.Id && b.Durum == BasvuruDurumu.Bekliyor)))
            .ToList();
    }

    /// <summary>Başvurular ekranının verisi; turnuva silindiyse ya da fikstürü oluşturulduysa null.</summary>
    public KayitOzeti? Ozet(int turnuvaId)
    {
        using var db = new LobiContext();
        var turnuva = db.Turnuvalar
            .Include(t => t.Oyun)
            .Include(t => t.Katilimcilar).ThenInclude(k => k.Takim)
            .AsNoTrackingWithIdentityResolution()
            .FirstOrDefault(t => t.Id == turnuvaId && t.Durum == TurnuvaDurumu.Hazirlaniyor && !t.Maclar.Any());
        if (turnuva is null)
            return null;

        var bekleyenler = db.Basvurular
            .Include(b => b.Oyuncular)
            .Where(b => b.TurnuvaId == turnuvaId && b.Durum == BasvuruDurumu.Bekliyor)
            .OrderBy(b => b.Tarih).ThenBy(b => b.Id)
            .AsNoTracking()
            .ToList();
        var davetliIdleri = bekleyenler.Where(b => b.Davetli).Select(b => b.MevcutTakimId).OfType<int>().ToList();
        var mevcutKadrolar = db.Oyuncular
            .Where(o => davetliIdleri.Contains(o.TakimId))
            .OrderBy(o => o.Id)
            .AsNoTracking()
            .ToLookup(o => o.TakimId, o => new KadroKaydi(o.Nick, o.Rol));

        return new KayitOzeti(
            turnuva,
            turnuva.Kontenjan ?? turnuva.EnFazlaTakim,
            KadroSiniri(turnuva),
            db.ErisimAnahtarlari
                .Where(a => a.Tur == ErisimTuru.Kayit && a.TurnuvaId == turnuvaId && a.Aktif)
                .Select(a => a.Anahtar)
                .FirstOrDefault(),
            bekleyenler.Select(b => new BekleyenBasvuru(
                b.Id, b.TakimAdi, b.Kisaltma, b.RozetRengi, b.Davetli,
                (b.Davetli && b.MevcutTakimId is int takimId ? mevcutKadrolar[takimId] : [])
                    .Concat(b.Oyuncular.OrderBy(o => o.Id).Select(o => new KadroKaydi(o.Nick, o.Rol)))
                    .ToList())).ToList());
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
            ?? throw new DogrulamaHatasi("Turnuva bulunamadı; silinmiş olabilir.", tur: HataTuru.Bulunamadi);

        if (turnuva.Durum != TurnuvaDurumu.Hazirlaniyor || turnuva.Maclar.Count > 0)
            throw new DogrulamaHatasi("Kayıtlar kapalı: bu turnuvanın fikstürü oluşturulmuş.", tur: HataTuru.Cakisma);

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
            throw new DogrulamaHatasi($"{takim.Ad} zaten bu turnuvaya katılıyor.", tur: HataTuru.Cakisma);

        return takim;
    }

    private static Turnuva OyunuVeKatilimcilariyla(LobiContext db, int? turnuvaId) =>
        db.Turnuvalar
            .Include(t => t.Oyun)
            .Include(t => t.Katilimcilar)
            .AsNoTracking()
            .FirstOrDefault(t => t.Id == turnuvaId)
        ?? throw new DogrulamaHatasi("Turnuva bulunamadı; silinmiş olabilir.", tur: HataTuru.Bulunamadi);

    /// <summary>
    /// Bağlantıdan gelen başvuru bu kadar bekleyen varken kabul edilmez: her başvuru organizatörün ekranında bir
    /// karttır. Davet edilen takımlar organizatörün kendi seçimidir, onlara uygulanmaz.
    /// </summary>
    private static int BekleyenSiniri(Turnuva turnuva) => Math.Max(2 * (turnuva.Kontenjan ?? turnuva.EnFazlaTakim), 20);

    private static int KadroSiniri(Turnuva turnuva) => OyuncuServisi.KadroSiniri(turnuva.Oyun);

    private static void BekleyenKabulOlmamali(LobiContext db, Turnuva turnuva, Takim takim)
    {
        if (db.Basvurular.Any(b => b.TurnuvaId == turnuva.Id && b.MevcutTakimId == takim.Id && b.Durum == BasvuruDurumu.Bekliyor))
        {
            throw new DogrulamaHatasi(
                $"{takim.Ad} daveti kabul etti; başvurusu onay bekliyor.", tur: HataTuru.Cakisma);
        }
    }

    private static Basvuru BekleyenBasvuru(LobiContext db, int basvuruId)
    {
        var basvuru = db.Basvurular.Include(b => b.Oyuncular).FirstOrDefault(b => b.Id == basvuruId)
            ?? throw new DogrulamaHatasi("Başvuru bulunamadı; turnuvası silinmiş olabilir.");

        if (basvuru.Durum != BasvuruDurumu.Bekliyor)
            throw new DogrulamaHatasi("Bu başvuru zaten sonuçlandırılmış.", tur: HataTuru.Cakisma);

        return basvuru;
    }

    /// <summary>Anahtarı açık ya da kapalı bulur; hangi durumda ne denileceğine çağıran karar verir.</summary>
    private static ErisimAnahtari AnahtarBul(LobiContext db, string anahtar, ErisimTuru tur, string gecersizMesaji) =>
        db.ErisimAnahtarlari.FirstOrDefault(a => a.Anahtar == anahtar && a.Tur == tur)
        ?? throw new DogrulamaHatasi(gecersizMesaji);

    private static void NickBenzersizOlmali(IEnumerable<string> kadro, string nick)
    {
        if (AdKarsilastirma.Iceriyor(kadro, nick))
        {
            throw new DogrulamaHatasi(
                $"Kadroda \"{nick}\" nickli bir oyuncu zaten var.", nameof(Oyuncu.Nick), HataTuru.Cakisma);
        }
    }

    private static Takim YeniTakim(Basvuru basvuru, int oyunId) => new()
    {
        Ad = basvuru.TakimAdi,
        Kisaltma = basvuru.Kisaltma,
        RozetRengi = basvuru.RozetRengi,
        OyunId = oyunId
    };
}
