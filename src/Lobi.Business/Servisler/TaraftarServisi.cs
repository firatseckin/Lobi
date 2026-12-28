using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>Bir maçın "kim kazanır" oyları: <paramref name="Oy1"/> birinci, <paramref name="Oy2"/> ikinci takıma verilenler.</summary>
public record TaraftarTahmini(int Oy1, int Oy2)
{
    public int Toplam => Oy1 + Oy2;

    /// <summary>Birinci takımı seçenlerin yüzdesi; henüz oy yoksa null.</summary>
    public int? Yuzde1 => Toplam == 0 ? null : (int)Math.Round(100.0 * Oy1 / Toplam);
}

/// <summary>Taraftarın MVP'si: en çok oyu alan oyuncu, aldığı oy ve maçtaki toplam MVP oyu.</summary>
public record TaraftarMvp(int OyuncuId, string Nick, int Oy, int Toplam);

/// <summary>
/// Oynanmış bir maçın kazananını Lobi endeksi, AI tahmini ve taraftar çoğunluğu bildi mi?
/// Kaynak yoksa (favori, tahmin ya da çoğunluk yoksa, maç oynanmadıysa) null.
/// </summary>
public record KimBildi(bool? Endeks, bool? Ai, bool? Taraftar);

/// <summary>
/// Her kaynağın maç öncesi seçimi: 1 birinci takım, -1 ikinci takım, 0 hiçbiri (endeks ya da oylar eşit,
/// AI berabere dedi ya da tahmin yok).
/// </summary>
public record TahminSecimleri(int Endeks, int Ai, int Taraftar);

/// <summary>Maç önü ekranının taraftar bölümü: oylar, kaynakların seçimleri ve maç bittiyse kimin bildiği.</summary>
public record MacTaraftarOzeti(MacDurumu Durum, TaraftarTahmini Tahmin, TahminSecimleri Secimler, KimBildi KimBildi);

/// <summary>
/// Telefondan takip eden taraftarın katılımı: kazanan ve MVP oyları, emoji tepkileri ve bunların özetleri.
/// Bir cihaz bir maçta her oy türünden tek oy kullanır; yeni oyu öncekinin yerine geçer.
/// </summary>
public class TaraftarServisi
{
    /// <summary>Gönderilebilecek tepkiler.</summary>
    public static IReadOnlyList<string> Emojiler { get; } = Array.AsReadOnly(new[] { "🔥", "😮", "😂", "👏" });

    /// <summary>"Kim kazanır?" oyu; yalnızca henüz başlamamış maçta verilir ya da değiştirilir.</summary>
    public void KazananOyu(int macId, string cihaz, int takimId) =>
        OyVer(macId, cihaz, OyTuru.Kazanan, (_, mac, oy) =>
        {
            if (mac.Durum != MacDurumu.Planlandi)
                throw new DogrulamaHatasi("Maç başladı; kazanan oylaması kapandı.", tur: HataTuru.Cakisma);
            if (takimId != mac.Takim1Id && takimId != mac.Takim2Id)
                throw new DogrulamaHatasi("Seçilen takım bu maçta oynamıyor.");

            oy.TakimId = takimId;
        });

    /// <summary>Maçın MVP'si oyu; yalnızca oynanmış maçta, iki takımın oyuncularından birine verilir.</summary>
    public void MvpOyu(int macId, string cihaz, int oyuncuId) =>
        OyVer(macId, cihaz, OyTuru.Mvp, (db, mac, oy) =>
        {
            if (mac.Durum != MacDurumu.Oynandi)
                throw new DogrulamaHatasi("MVP oylaması maç bitince açılır.", tur: HataTuru.Cakisma);

            var oyuncu = db.Oyuncular.Find(oyuncuId)
                ?? throw new DogrulamaHatasi("Seçilen oyuncu bulunamadı; silinmiş olabilir.");
            if (oyuncu.TakimId != mac.Takim1Id && oyuncu.TakimId != mac.Takim2Id)
                throw new DogrulamaHatasi($"{oyuncu.Nick} bu maçtaki takımlardan birinde oynamıyor.");

            oy.OyuncuId = oyuncuId;
        });

    /// <summary>Maça bir emoji tepkisi ekler; her çağrı sayacı bir artırır.</summary>
    public void Tepki(int macId, string emoji)
    {
        if (!Emojiler.Contains(emoji))
            throw new DogrulamaHatasi($"Tepki şunlardan biri olmalı: {string.Join(" ", Emojiler)}");

        // Sayaç kilit altında okunup artırılır; aynı anda gelen tepkiler birbirini ezmez.
        Yazma.Yap(db =>
        {
            MaciBul(db, macId);
            var sayac = db.TepkiSayaclari.Find(macId, emoji)
                ?? db.TepkiSayaclari.Add(new TepkiSayaci { MacId = macId, Emoji = emoji }).Entity;
            sayac.Adet++;
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.Oy, macId);
    }

    public TaraftarTahmini Tahmin(int macId)
    {
        using var db = new LobiContext();
        return KazananOylariniSay(db, MaciBul(db, macId));
    }

    /// <summary>En çok MVP oyu alan oyuncu (eşitlikte önce kaydedilen oyuncu); oy yoksa null.</summary>
    public TaraftarMvp? Mvp(int macId)
    {
        using var db = new LobiContext();
        var secilenler = db.TaraftarOylari
            .Where(o => o.MacId == macId && o.Tur == OyTuru.Mvp)
            .Join(db.Oyuncular, o => o.OyuncuId, p => p.Id, (_, p) => new { p.Id, p.Nick })
            .ToList();

        var lider = secilenler
            .GroupBy(s => s)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key.Id)
            .FirstOrDefault();

        return lider is null ? null : new TaraftarMvp(lider.Key.Id, lider.Key.Nick, lider.Count(), secilenler.Count);
    }

    /// <summary>Taraftarın MVP oylarının dağılımı (oyuncu kimliği → oy sayısı); oy almayan oyuncu yer almaz.</summary>
    public IReadOnlyDictionary<int, int> MvpOylari(int macId)
    {
        using var db = new LobiContext();
        return db.TaraftarOylari
            .Where(o => o.MacId == macId && o.Tur == OyTuru.Mvp && o.OyuncuId != null)
            .Select(o => o.OyuncuId!.Value)
            .ToList()
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    /// <summary>
    /// İki takımın maça girerkenki Lobi endeksi. Oynanmış maçta yalnızca işlem sırasında (tarih, kimlik)
    /// bu maçtan önce gelen maçlar sayılır (sonradan oynananlar "maç öncesi"ni değiştirmez); henüz
    /// oynanmamış maçta oyundaki bütün sonuçlar sayılır.
    /// </summary>
    public (double Puan1, double Puan2) MacOncesiEndeks(int macId)
    {
        using var db = new LobiContext();
        return EndeksPuanlari(db, MaciBul(db, macId));
    }

    /// <summary>Her tepkinin kaç kez gönderildiği; hiç gönderilmeyen de 0 olarak yer alır.</summary>
    public IReadOnlyDictionary<string, int> Tepkiler(int macId)
    {
        using var db = new LobiContext();
        var sayaclar = db.TepkiSayaclari
            .Where(s => s.MacId == macId)
            .AsNoTracking()
            .ToDictionary(s => s.Emoji, s => s.Adet);

        return Emojiler.ToDictionary(e => e, e => sayaclar.GetValueOrDefault(e));
    }

    /// <summary>
    /// Kazananı kimlerin bildiği. Endeks favorisi yalnızca bu maçtan önceki maçlardan hesaplanır; berabere
    /// biten maçta bir takımı seçen bilememiş sayılır.
    /// </summary>
    public KimBildi KimBildi(int macId) => MacOzeti(macId).KimBildi;

    /// <summary>
    /// Maç önü ekranı için oylar, seçimler ve <see cref="KimBildi(int)"/> tek seferde; maç yoksa
    /// <see cref="DogrulamaHatasi"/>.
    /// </summary>
    public MacTaraftarOzeti MacOzeti(int macId)
    {
        using var db = new LobiContext();
        var mac = MaciBul(db, macId);
        var tahmin = KazananOylariniSay(db, mac);
        var secimler = new TahminSecimleri(
            EndeksFavorisi(db, mac),
            mac.TahminVar ? Math.Sign(mac.TahminSkor1!.Value - mac.TahminSkor2!.Value) : 0,
            Math.Sign(tahmin.Oy1 - tahmin.Oy2));
        if (mac.Durum != MacDurumu.Oynandi)
            return new MacTaraftarOzeti(mac.Durum, tahmin, secimler, new KimBildi(null, null, null));

        int sonuc = Math.Sign(mac.Skor1!.Value - mac.Skor2!.Value);
        bool? Bildi(int secim) => secim == 0 ? null : secim == sonuc;

        return new MacTaraftarOzeti(mac.Durum, tahmin, secimler,
            new KimBildi(Bildi(secimler.Endeks), mac.TahminKazananiBildi, Bildi(secimler.Taraftar)));
    }

    /// <summary>Cihazın bu maçtaki oyunu bulur ya da açar, <paramref name="sec"/> ile doldurup kaydeder.</summary>
    private static void OyVer(int macId, string cihaz, OyTuru tur, Action<LobiContext, Mac, TaraftarOyu> sec)
    {
        // Özellik ataması cihaz kimliğini doğrular ve kırpar; arama da kırpılmış değerle yapılır.
        var yeni = new TaraftarOyu { MacId = macId, CihazKimligi = cihaz, Tur = tur };

        Yazma.Yap(db =>
        {
            var mac = MaciBul(db, macId);
            var oy = db.TaraftarOylari.FirstOrDefault(o => o.MacId == macId && o.CihazKimligi == yeni.CihazKimligi && o.Tur == tur)
                ?? db.TaraftarOylari.Add(yeni).Entity;
            sec(db, mac, oy);
            oy.Tarih = DateTime.Now;
            db.SaveChanges();
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.Oy, macId);
    }

    private static Mac MaciBul(LobiContext db, int macId) =>
        db.Maclar.Include(m => m.Turnuva).AsNoTracking().FirstOrDefault(m => m.Id == macId)
        ?? throw new DogrulamaHatasi(
            "Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.", tur: HataTuru.Bulunamadi);

    private static TaraftarTahmini KazananOylariniSay(LobiContext db, Mac mac)
    {
        var secimler = db.TaraftarOylari
            .Where(o => o.MacId == mac.Id && o.Tur == OyTuru.Kazanan)
            .Select(o => o.TakimId)
            .ToList();

        return new TaraftarTahmini(secimler.Count(t => t == mac.Takim1Id), secimler.Count(t => t == mac.Takim2Id));
    }

    /// <summary>Maç öncesindeki Lobi endeksine göre favori: 1 birinci takım, -1 ikinci takım, 0 eşit.</summary>
    private static int EndeksFavorisi(LobiContext db, Mac mac)
    {
        var (puan1, puan2) = EndeksPuanlari(db, mac);
        return Math.Sign(puan1 - puan2);
    }

    /// <summary>Kuralı <see cref="MacOncesiEndeks"/> anlatır; maçın turnuvası yüklü olmalıdır.</summary>
    private static (double Puan1, double Puan2) EndeksPuanlari(LobiContext db, Mac mac)
    {
        var oynananlar = db.Maclar
            .Where(m => m.Turnuva.OyunId == mac.Turnuva.OyunId && m.Durum == MacDurumu.Oynandi)
            .AsNoTracking()
            .AsEnumerable();

        var puanlar = LobiEndeksi.Hesapla(LobiEndeksi.MacOncekiler(oynananlar, mac));
        return (
            puanlar.GetValueOrDefault(mac.Takim1Id, LobiEndeksi.BaslangicPuani),
            puanlar.GetValueOrDefault(mac.Takim2Id, LobiEndeksi.BaslangicPuani));
    }
}
