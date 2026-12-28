using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

public enum MacSonucu
{
    Oynanmadi,
    Galibiyet,
    Beraberlik,
    Maglubiyet
}

/// <summary>Bir takımın ya da oyuncunun maç sayıları.</summary>
public record Istatistik(int Mac, int Galibiyet, int Beraberlik, int Maglubiyet, int Alinan, int Verilen)
{
    public static readonly Istatistik Bos = new(0, 0, 0, 0, 0, 0);

    /// <summary>Galibiyet yüzdesi (0-100); hiç maç yoksa null.</summary>
    public int? GalibiyetYuzdesi => Mac == 0 ? null : (int)Math.Round(100.0 * Galibiyet / Mac);

    public static Istatistik Hesapla(IEnumerable<TakimMaci> maclar)
    {
        var oynanan = maclar.Where(m => m.Sonuc != MacSonucu.Oynanmadi).ToList();
        return new Istatistik(
            oynanan.Count,
            oynanan.Count(m => m.Sonuc == MacSonucu.Galibiyet),
            oynanan.Count(m => m.Sonuc == MacSonucu.Beraberlik),
            oynanan.Count(m => m.Sonuc == MacSonucu.Maglubiyet),
            oynanan.Sum(m => m.Skor ?? 0),
            oynanan.Sum(m => m.RakipSkor ?? 0));
    }
}

/// <summary>Bir maçın, takımlardan birinin gözünden görünüşü.</summary>
public record TakimMaci(
    int MacId,
    DateTime? Tarih,
    int TurnuvaId,
    string TurnuvaAdi,
    string TurAdi,
    Takim Takim,
    Takim Rakip,
    int? Skor,
    int? RakipSkor,
    MacSonucu Sonuc,
    int? MvpOyuncuId,
    string? MvpNick,
    bool Canli)
{
    public string SkorMetni => Sonuc == MacSonucu.Oynanmadi ? "-" : $"{Skor} - {RakipSkor}";
}

/// <summary>Takımın bir turnuvadaki yeri: "Şampiyon", "Finalist", "3. sırada" gibi.</summary>
public record TurnuvaKaydi(int TurnuvaId, string Ad, string OyunAdi, string FormatAdi, DateTime Baslangic, string Sonuc, bool Sampiyon, bool DevamEdiyor);

public record KadroSatiri(Oyuncu Oyuncu, int MvpSayisi);

/// <summary>Takıma gelen ya da takımdan giden oyuncu.</summary>
public record TransferSatiri(DateTime Tarih, int OyuncuId, string OyuncuNick, bool Gelen, string? DigerTakim);

public record TakimProfili(
    Takim Takim,
    Istatistik Istatistik,
    IReadOnlyList<MacSonucu> SonBesMac,
    IReadOnlyList<KadroSatiri> Kadro,
    IReadOnlyList<TurnuvaKaydi> Turnuvalar,
    IReadOnlyList<TakimMaci> Maclar,
    IReadOnlyList<TransferSatiri> Transferler)
{
    public int SampiyonlukSayisi => Turnuvalar.Count(t => t.Sampiyon);

    public TakimMaci? SiradakiMac => Maclar
        .Where(m => m.Sonuc == MacSonucu.Oynanmadi)
        .OrderBy(m => m.Tarih ?? DateTime.MaxValue)
        .FirstOrDefault();
}

/// <summary>
/// Oyuncunun bir takımda geçirdiği dönem. Takım silindiyse <see cref="Takim"/> null olur, adı kalır.
/// Başlangıç null ise oyuncu o takıma uygulamadaki kayıtlardan önce katılmıştır.
/// </summary>
public record KariyerDonemi(string TakimAdi, Takim? Takim, DateTime? Baslangic, DateTime? Bitis)
{
    public bool Guncel => Bitis is null;
}

public record OyuncuProfili(
    Oyuncu Oyuncu,
    IReadOnlyList<KariyerDonemi> Kariyer,
    Istatistik Istatistik,
    int MvpSayisi,
    IReadOnlyList<string> Kupalar,
    IReadOnlyList<TakimMaci> Maclar,
    OyuncuIstatistikOzeti IstatistikOzeti);

/// <summary>
/// Takım ve oyuncu profillerini hesaplar: istatistikler, form, turnuva sonuçları, kadro,
/// transferler ve oyuncunun kariyer dönemleri. Hepsi uygulamadaki kayıtlardan çıkarılır.
/// </summary>
public class ProfilServisi
{
    private const int SonMacSayisi = 12;

    public TakimProfili TakimProfili(int takimId)
    {
        using var db = new LobiContext();
        var takim = db.Takimlar
            .Include(t => t.Oyun)
            .Include(t => t.Oyuncular)
            .AsNoTracking()
            .FirstOrDefault(t => t.Id == takimId)
            ?? throw new DogrulamaHatasi("Takım bulunamadı; silinmiş olabilir.");

        var turnuvalar = TurnuvalariYukle(db, new[] { takimId });
        var maclar = turnuvalar
            .SelectMany(t => TakiminMaclari(t, takimId))
            .OrderByDescending(m => m.Tarih ?? DateTime.MinValue)
            .ThenByDescending(m => m.MacId)
            .ToList();

        var sonBes = maclar.Where(m => m.Sonuc != MacSonucu.Oynanmadi).Take(5).Select(m => m.Sonuc).Reverse().ToList();

        var kadroIdleri = takim.Oyuncular.Select(o => o.Id).ToList();
        var mvpSayilari = MvpSayilari(db, kadroIdleri);
        var kadro = takim.Oyuncular
            .OrderBy(o => o.Id)
            .Select(o => new KadroSatiri(o, mvpSayilari.GetValueOrDefault(o.Id)))
            .ToList();

        var turnuvaKayitlari = turnuvalar
            .OrderByDescending(t => t.BaslangicTarihi)
            .Select(t => TurnuvaKaydiOlustur(t, takimId))
            .ToList();

        var transferler = db.TransferKayitlari
            .Include(t => t.Oyuncu)
            .Where(t => (t.YeniTakimId == takimId || t.EskiTakimId == takimId))
            .OrderByDescending(t => t.Tarih)
            .AsNoTracking()
            .Take(15)
            .ToList()
            .Select(t => t.YeniTakimId == takimId
                ? new TransferSatiri(t.Tarih, t.OyuncuId, t.Oyuncu.Nick, true, t.EskiTakimAdi)
                : new TransferSatiri(t.Tarih, t.OyuncuId, t.Oyuncu.Nick, false, t.YeniTakimAdi))
            .ToList();

        return new TakimProfili(takim, Istatistik.Hesapla(maclar), sonBes, kadro, turnuvaKayitlari, maclar, transferler);
    }

    public OyuncuProfili OyuncuProfili(int oyuncuId)
    {
        using var db = new LobiContext();
        var oyuncu = db.Oyuncular
            .Include(o => o.Takim).ThenInclude(t => t.Oyun)
            .Include(o => o.Takim).ThenInclude(t => t.Oyuncular)
            .Include(o => o.Transferler)
            .AsSplitQuery()
            .AsNoTrackingWithIdentityResolution()
            .FirstOrDefault(o => o.Id == oyuncuId)
            ?? throw new DogrulamaHatasi("Oyuncu bulunamadı; silinmiş olabilir.");

        var takimIdleri = oyuncu.Transferler
            .SelectMany(t => new[] { t.EskiTakimId, t.YeniTakimId })
            .OfType<int>()
            .Append(oyuncu.TakimId)
            .Distinct()
            .ToList();
        var takimlar = db.Takimlar.AsNoTracking().Where(t => takimIdleri.Contains(t.Id)).ToDictionary(t => t.Id);

        var kariyer = KariyerOlustur(oyuncu, takimlar);

        // Oyuncunun maçları: her dönemde, o dönemin takımının oynadığı maçlar.
        var turnuvalar = TurnuvalariYukle(db, takimIdleri);
        var maclar = new List<TakimMaci>();
        var kupalar = new List<string>();
        foreach (var donem in kariyer.Where(d => d.Takim is not null))
        {
            int id = donem.Takim!.Id;
            maclar.AddRange(turnuvalar
                .SelectMany(t => TakiminMaclari(t, id))
                .Where(m => m.Sonuc != MacSonucu.Oynanmadi && DonemIcinde(m.Tarih, donem)));

            foreach (var turnuva in turnuvalar)
            {
                if (MacServisi.Sampiyon(turnuva) is { } sampiyon && sampiyon.Id == id
                    && DonemIcinde(turnuva.Maclar.Max(m => m.Tarih), donem))
                    kupalar.Add(turnuva.Ad);
            }
        }

        maclar = maclar
            .OrderByDescending(m => m.Tarih ?? DateTime.MinValue)
            .ThenByDescending(m => m.MacId)
            .ToList();

        int mvpSayisi = db.Maclar.Count(m => m.MvpOyuncuId == oyuncuId);
        return new OyuncuProfili(oyuncu, kariyer, Istatistik.Hesapla(maclar), mvpSayisi, kupalar, maclar.Take(SonMacSayisi).ToList(),
            IstatistikServisi.Ozet(db, oyuncuId));
    }

    /// <summary>
    /// Transfer kayıtlarından kariyer dönemlerini çıkarır, en yeni dönem başta olmak üzere.
    /// Kayıt yoksa oyuncu şu anki takımında "kayıtlardan önceden beri" oynuyor sayılır.
    /// </summary>
    public static List<KariyerDonemi> KariyerOlustur(Oyuncu oyuncu, IReadOnlyDictionary<int, Takim> takimlar)
    {
        Takim? Bul(int? id) => id is int x && takimlar.TryGetValue(x, out var t) ? t : null;

        var donemler = new List<KariyerDonemi>();
        string? acikTakimAdi = null;
        Takim? acikTakim = null;
        DateTime? acikBaslangic = null;
        bool acik = false;

        foreach (var kayit in oyuncu.Transferler.OrderBy(t => t.Tarih).ThenBy(t => t.Id))
        {
            if (acik)
            {
                donemler.Add(new KariyerDonemi(acikTakimAdi!, acikTakim, acikBaslangic, kayit.Tarih));
            }
            else if (!kayit.IlkKayitMi)
            {
                // İlk kaydı bir transferse, eski takımdaki dönemin başlangıcı bilinmiyor.
                donemler.Add(new KariyerDonemi(kayit.EskiTakimAdi ?? "Bilinmeyen takım", Bul(kayit.EskiTakimId), null, kayit.Tarih));
            }

            acik = true;
            acikTakim = Bul(kayit.YeniTakimId);
            acikTakimAdi = acikTakim?.Ad ?? kayit.YeniTakimAdi;
            acikBaslangic = kayit.Tarih;
        }

        var guncelTakim = Bul(oyuncu.TakimId) ?? oyuncu.Takim;
        if (acik && acikTakim?.Id == oyuncu.TakimId)
        {
            donemler.Add(new KariyerDonemi(acikTakimAdi!, acikTakim, acikBaslangic, null));
        }
        else
        {
            // Kayıt yok ya da kayıtlar şu anki takımla bitmiyor (eski veri): eksik dönemi kapat, güncel takımı ekle.
            if (acik)
                donemler.Add(new KariyerDonemi(acikTakimAdi!, acikTakim, acikBaslangic, oyuncu.TakimaKatilmaTarihi));
            donemler.Add(new KariyerDonemi(guncelTakim?.Ad ?? "?", guncelTakim, oyuncu.TakimaKatilmaTarihi, null));
        }

        donemler.Reverse();
        return donemler;
    }

    /// <summary>Takımların yer aldığı turnuvalar; oyunu, katılımcıları ve maçları (MVP'leriyle) yüklü.</summary>
    private static List<Turnuva> TurnuvalariYukle(LobiContext db, IReadOnlyCollection<int> takimIdleri) =>
        db.Turnuvalar
            .Include(t => t.Oyun)
            .Include(t => t.Katilimcilar).ThenInclude(k => k.Takim)
            .Include(t => t.Maclar).ThenInclude(m => m.MvpOyuncu)
            .Where(t => t.Katilimcilar.Any(k => takimIdleri.Contains(k.TakimId)))
            .AsSplitQuery()
            .AsNoTrackingWithIdentityResolution()
            .ToList();

    private static IEnumerable<TakimMaci> TakiminMaclari(Turnuva turnuva, int takimId)
    {
        var takimlar = turnuva.Katilimcilar.ToDictionary(k => k.TakimId, k => k.Takim);
        foreach (var mac in turnuva.Maclar.Where(m => m.Takim1Id == takimId || m.Takim2Id == takimId))
        {
            bool birinci = mac.Takim1Id == takimId;
            int? skor = birinci ? mac.Skor1 : mac.Skor2;
            int? rakipSkor = birinci ? mac.Skor2 : mac.Skor1;
            var sonuc = mac.Durum != MacDurumu.Oynandi ? MacSonucu.Oynanmadi
                : skor > rakipSkor ? MacSonucu.Galibiyet
                : skor < rakipSkor ? MacSonucu.Maglubiyet
                : MacSonucu.Beraberlik;

            yield return new TakimMaci(
                mac.Id, mac.Tarih, turnuva.Id, turnuva.Ad, turnuva.TurAdi(mac.Tur),
                takimlar[takimId], takimlar[birinci ? mac.Takim2Id : mac.Takim1Id],
                skor, rakipSkor, sonuc, mac.MvpOyuncuId, mac.MvpOyuncu?.Nick,
                mac.Durum == MacDurumu.Canli);
        }
    }

    /// <summary>Takımın turnuvadaki sonucunu yazıya döker.</summary>
    public static TurnuvaKaydi TurnuvaKaydiOlustur(Turnuva turnuva, int takimId)
    {
        bool bitti = turnuva.Durum == TurnuvaDurumu.Tamamlandi;
        bool sampiyon = MacServisi.Sampiyon(turnuva)?.Id == takimId;
        string sonuc;

        switch (turnuva)
        {
            case { Maclar.Count: 0 }:
                sonuc = "Kayıtlar sürüyor"; // fikstür kayıtlar kapanınca oluşur; henüz sıra yok
                break;

            case LigTurnuvasi lig:
            {
                var tablo = lig.PuanDurumuHesapla(lig.Katilimcilar.Select(k => k.Takim), lig.Maclar);
                int sira = tablo.First(s => s.Takim.Id == takimId).Sira;
                sonuc = sampiyon ? "Şampiyon" : bitti ? $"{sira}. oldu" : $"{sira}. sırada";
                break;
            }

            case ElemeTurnuvasi eleme:
            {
                var sonMac = eleme.Maclar
                    .Where(m => m.Takim1Id == takimId || m.Takim2Id == takimId)
                    .OrderByDescending(m => m.Tur)
                    .FirstOrDefault();

                if (sampiyon)
                    sonuc = "Şampiyon";
                else if (sonMac is null || sonMac.Durum != MacDurumu.Oynandi || sonMac.Kazanan?.Id == takimId)
                    sonuc = "Devam ediyor"; // maçını bekliyor ya da kazandı, sonraki tur henüz oluşmadı
                else
                {
                    string tur = eleme.TurAdi(sonMac.Tur);
                    sonuc = tur == "Final" ? "Finalist" : $"{tur}{(char.IsDigit(tur[^1]) ? "'da" : "de")} elendi";
                }

                break;
            }

            default:
                sonuc = "-";
                break;
        }

        return new TurnuvaKaydi(turnuva.Id, turnuva.Ad, turnuva.Oyun?.Ad ?? string.Empty, turnuva.FormatAdi,
            turnuva.BaslangicTarihi, sonuc, sampiyon, !bitti);
    }

    private static Dictionary<int, int> MvpSayilari(LobiContext db, List<int> oyuncuIdleri) =>
        db.Maclar
            .Where(m => m.MvpOyuncuId != null && oyuncuIdleri.Contains(m.MvpOyuncuId.Value))
            .GroupBy(m => m.MvpOyuncuId!.Value)
            .Select(g => new { g.Key, Sayi = g.Count() })
            .ToDictionary(x => x.Key, x => x.Sayi);

    internal static bool DonemIcinde(DateTime? tarih, KariyerDonemi donem) =>
        tarih is DateTime t
        && (donem.Baslangic is null || t >= donem.Baslangic)
        && (donem.Bitis is null || t < donem.Bitis);
}
