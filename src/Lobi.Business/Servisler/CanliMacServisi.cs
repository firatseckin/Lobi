using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>
/// Bir maçın o anki hali. Maç sürerken skor olaylardan, bitince kaydedilen sonuçtan gelir;
/// AnlikSkor1 ve AnlikSkor2 e-sporda o an oynanan haritanın (girildiyse) skorudur.
/// </summary>
public record CanliDurum(
    int MacId,
    MacDurumu Durum,
    int Skor1,
    int Skor2,
    IReadOnlyList<MacOlayi> Olaylar,
    int? AnlikSkor1,
    int? AnlikSkor2);

/// <summary>
/// Canlı maçı yöneten servis: başlatma, harita ve gol olayları, geri alma ve bitirme.
/// Masaüstü ve hakem telefonu aynı anda kullanabilir; her yazma sıraya girer.
/// </summary>
public class CanliMacServisi
{
    /// <summary>Planlanmış maçı canlıya alır; turnuva hâlâ hazırlanıyorsa "devam ediyor" olur.</summary>
    public void CanliBaslat(int macId) => Degistir(macId, (_, mac) =>
    {
        mac.CanliBaslat();
        if (mac.Turnuva.Durum == TurnuvaDurumu.Hazirlaniyor)
            mac.Turnuva.Durum = TurnuvaDurumu.DevamEdiyor;
        return mac;
    });

    /// <summary>Yanlışlıkla başlatılan, henüz olay girilmemiş maçı yeniden "planlandı" yapar.</summary>
    public void CanliIptal(int macId) => Degistir(macId, (_, mac) =>
    {
        mac.CanliIptal();
        return mac;
    });

    /// <param name="beklenenOlaySayisi">
    /// Ekranın gösterdiği olay sayısı. Verilirse ve bu arada başka bir cihazdan olay girildiyse (ya da geri
    /// alındıysa) kayıt reddedilir; aynı harita iki kez yazılmaz.
    /// </param>
    public MacOlayi HaritaEkle(int macId, string haritaAdi, int skor1, int skor2, int? beklenenOlaySayisi = null) =>
        Degistir(macId, (_, mac) =>
        {
            OlaySayisiAyniOlmali(mac, beklenenOlaySayisi);
            return mac.HaritaEkle(haritaAdi, skor1, skor2);
        });

    public MacOlayi GolEkle(int macId, int takimId, int? oyuncuId, int? asistOyuncuId, int? dakika) =>
        Degistir(macId, (db, mac) =>
            mac.GolEkle(takimId, OyuncuBul(db, oyuncuId), OyuncuBul(db, asistOyuncuId), dakika));

    /// <param name="beklenenOlayId">
    /// Ekranda son görünen olay. Verilirse ve son olay artık o değilse (bu arada yenisi girildi ya da o zaten
    /// geri alındı) hiçbir şey silinmez.
    /// </param>
    public void SonOlayiGeriAl(int macId, int? beklenenOlayId = null) => Degistir(macId, (_, mac) =>
    {
        var son = mac.SonOlayiGeriAl();
        if (beklenenOlayId is int id && son.Id != id)
        {
            throw new DogrulamaHatasi(
                "Bu arada son olay değişti. Listeye bakıp gerekiyorsa yeniden geri alın.", tur: HataTuru.Cakisma);
        }

        return son;
    });

    /// <summary>E-spor maçında o an oynanan haritanın skorunu yazar.</summary>
    /// <param name="beklenenOlaySayisi">
    /// Skorun ait olduğu haritadan önce biten harita sayısı. Verilirse ve harita bu arada bittiyse kayıt
    /// reddedilir; biten haritanın skoru sonraki haritanınki gibi görünmez.
    /// </param>
    public void AnlikHaritaSkoru(int macId, int skor1, int skor2, int? beklenenOlaySayisi = null) => Degistir(macId, (_, mac) =>
    {
        OlaySayisiAyniOlmali(mac, beklenenOlaySayisi);
        mac.AnlikHaritaSkoru(skor1, skor2);
        return mac;
    });

    private static void OlaySayisiAyniOlmali(Mac mac, int? beklenen)
    {
        if (beklenen is int sayi && mac.Olaylar.Count != sayi)
        {
            throw new DogrulamaHatasi(
                "Bu arada maça başka bir cihazdan giriş yapıldı. Güncel duruma bakıp gerekiyorsa yeniden girin.",
                tur: HataTuru.Cakisma);
        }
    }

    /// <summary>
    /// Canlı maçı olaylardan çıkan skorla bitirir ve sonucu <see cref="MacServisi.SonucGir(int, int, int, int?)"/>
    /// kurallarıyla kaydeder (eleme kuralı, sonraki tur, şampiyon). Olaysız saha maçı 0-0 biter;
    /// olaysız e-spor maçı bitirilemez.
    /// </summary>
    public SonucOzeti Bitir(int macId, int? mvpOyuncuId)
    {
        var ozet = Yazma.Yap(db =>
        {
            var mac = MaciYukle(db, macId);
            if (mac.Durum != MacDurumu.Canli)
                throw new DogrulamaHatasi("Yalnızca canlı bir maç bitirilebilir.");
            if (mac.Olaylar.Count == 0 && mac.Turnuva.Oyun.Brans.HaritaKullanir)
                throw new DogrulamaHatasi("Maçı bitirmeden önce oynanan haritaları girin.");

            var (skor1, skor2) = mac.CanliSkor;
            return MacServisi.SonucuUygula(db, macId, skor1, skor2, mvpDegisiyor: true, mvpOyuncuId);
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.Sonuc, macId);
        return ozet;
    }

    /// <summary>Oyunda bugüne kadar girilmiş harita adları, alfabetik (yazarken öneri olarak gösterilir).</summary>
    public List<string> HaritaAdlari(int oyunId)
    {
        using var db = new LobiContext();
        return db.Maclar
            .Where(m => m.Turnuva.OyunId == oyunId)
            .SelectMany(m => m.Olaylar)
            .Where(o => o.HaritaAdi != null)
            .Select(o => o.HaritaAdi!)
            .Distinct()
            .AsEnumerable()
            .OrderBy(ad => ad, StringComparer.CurrentCulture)
            .ToList();
    }

    public CanliDurum Durum(int macId)
    {
        using var db = new LobiContext();

        // Tek sorgu: maç satırı ve olaylar aynı ana aittir.
        var mac = db.Maclar
            .Include(m => m.Olaylar)
            .AsNoTracking()
            .FirstOrDefault(m => m.Id == macId)
            ?? throw MacBulunamadi();

        var (skor1, skor2) = mac.Durum == MacDurumu.Oynandi ? (mac.Skor1!.Value, mac.Skor2!.Value) : mac.CanliSkor;
        return new CanliDurum(
            mac.Id,
            mac.Durum,
            skor1,
            skor2,
            mac.Olaylar.OrderBy(o => o.Id).ToList(),
            mac.AnlikSkor1,
            mac.AnlikSkor2);
    }

    /// <summary>Maçı yükleyip değişikliği kilit altında kaydeder, sonra yayınlar.</summary>
    private static T Degistir<T>(int macId, Func<LobiContext, Mac, T> degisiklik)
    {
        var sonuc = Yazma.Yap(db =>
        {
            var deger = degisiklik(db, MaciYukle(db, macId));
            db.SaveChanges();
            return deger;
        });

        DegisiklikYayini.Bildir(DegisiklikTuru.MacOlayi, macId);
        return sonuc;
    }

    /// <summary>
    /// Maçı, kuralların okuduğu her şeyle (turnuva, oyun ve olaylar) yükler; olaylar eksik gelirse
    /// seri sınırı ve canlı skor yanlış hesaplanır.
    /// </summary>
    private static Mac MaciYukle(LobiContext db, int macId) =>
        db.Maclar
            .Include(m => m.Turnuva).ThenInclude(t => t.Oyun)
            .Include(m => m.Olaylar)
            .FirstOrDefault(m => m.Id == macId)
        ?? throw MacBulunamadi();

    private static DogrulamaHatasi MacBulunamadi() =>
        new("Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.", tur: HataTuru.Bulunamadi);

    private static Oyuncu? OyuncuBul(LobiContext db, int? oyuncuId) =>
        oyuncuId is int id
            ? db.Oyuncular.Find(id) ?? throw new DogrulamaHatasi("Seçilen oyuncu bulunamadı; silinmiş olabilir.")
            : null;
}
