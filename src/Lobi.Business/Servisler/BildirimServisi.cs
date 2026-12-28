using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>Bildirime tıklanınca açılacak ekran.</summary>
public enum BildirimHedefi
{
    /// <summary>Turnuvanın başvuruları; hedef kimliği turnuvanındır.</summary>
    Basvurular,

    /// <summary>Maçın canlı paneli; hedef kimliği maçındır.</summary>
    Mac
}

/// <summary>Organizatöre gösterilecek kısa bildirim. Adlar telefondan gelir, düz metin olarak gösterilmelidir.</summary>
public record Bildirim(string Baslik, string Metin, BildirimHedefi Hedef, int HedefId);

/// <summary>
/// Telefonlardan gelen değişiklikleri bildirime çevirir. Maç olaylarında hangi olayın yeni olduğunu bilmek için
/// son görülen olayı aklında tutar; bu yüzden uygulama boyunca tek nesne kullanılır ve masaüstünün kendi
/// değişiklikleri de verilir (onlar için bildirim dönmez). Tek iş parçacığından çağrılmalıdır.
/// </summary>
public class BildirimServisi
{
    private readonly int _acilistakiSonOlay;
    private readonly Dictionary<int, int> _sonOlaylar = new(); // maç kimliği → görülen son olayın kimliği

    public BildirimServisi()
    {
        using var db = new LobiContext();
        _acilistakiSonOlay = db.MacOlaylari.Max(o => (int?)o.Id) ?? 0;
    }

    /// <summary>Gösterilecek bildirim; değişiklik telefondan gelmediyse ya da haber değeri yoksa null.</summary>
    public Bildirim? Isle(Degisiklik degisiklik)
    {
        if (degisiklik.Id is not int id)
            return null;

        return degisiklik.Tur switch
        {
            DegisiklikTuru.Basvuru when degisiklik.Webden => Basvuru(id),
            DegisiklikTuru.OyuncuKatildi when degisiklik.Webden => OyuncuKatildi(id),
            DegisiklikTuru.MacOlayi => MacOlayi(id, degisiklik.Webden),
            _ => null
        };
    }

    private static Bildirim? Basvuru(int basvuruId)
    {
        using var db = new LobiContext();
        var basvuru = db.Basvurular.AsNoTracking()
            .FirstOrDefault(b => b.Id == basvuruId && b.Durum == BasvuruDurumu.Bekliyor);
        return basvuru is null
            ? null
            : BasvuruBildirimi(db, basvuru, basvuru.Davetli ? "Davet kabul edildi" : "Yeni başvuru");
    }

    private static Bildirim? OyuncuKatildi(int basvuruOyuncusuId)
    {
        using var db = new LobiContext();
        var basvuru = db.Basvurular
            .Include(b => b.Oyuncular)
            .AsNoTracking()
            .FirstOrDefault(b => b.Oyuncular.Any(o => o.Id == basvuruOyuncusuId));
        return basvuru is null
            ? null
            : BasvuruBildirimi(db, basvuru, "Kadroya yeni oyuncu katıldı");
    }

    /// <summary>
    /// Bildirim projeksiyondayken de çıkar: telefondan yazılan, henüz onaylanmamış takım adı ve nick yazılmaz.
    /// Davet edilen takımın adını organizatör girmiştir.
    /// </summary>
    private static Bildirim BasvuruBildirimi(LobiContext db, Basvuru basvuru, string baslik)
    {
        string turnuva = db.Turnuvalar.Where(t => t.Id == basvuru.TurnuvaId).Select(t => t.Ad).First();
        return new Bildirim(baslik, basvuru.Davetli ? $"{basvuru.TakimAdi}, {turnuva}" : turnuva,
            BildirimHedefi.Basvurular, basvuru.TurnuvaId);
    }

    /// <summary>
    /// Anlık skor, geri alma ve maçı başlatma da aynı türle yayınlanır; yalnızca maça yeni bir olay eklendiyse
    /// bildirim olur. Olay kimlikleri hep artar, geri alınan olayın kimliği yeniden kullanılmaz.
    /// </summary>
    private Bildirim? MacOlayi(int macId, bool webden)
    {
        using var db = new LobiContext();
        var mac = db.Maclar
            .Include(m => m.Takim1)
            .Include(m => m.Takim2)
            .Include(m => m.Olaylar)
            .AsNoTracking()
            .FirstOrDefault(m => m.Id == macId);
        var olay = mac?.Olaylar.MaxBy(o => o.Id);
        if (mac is null || olay is null || olay.Id <= _sonOlaylar.GetValueOrDefault(macId, _acilistakiSonOlay))
            return null;

        _sonOlaylar[macId] = olay.Id;
        if (!webden)
            return null;

        var (skor1, skor2) = mac.CanliSkor;
        string metin = $"{mac.Takim1.Ad} {skor1} - {skor2} {mac.Takim2.Ad}";
        if (olay.Tur == OlayTuru.Harita)
        {
            return new Bildirim("Harita bitti", $"{metin}, {olay.HaritaAdi} {olay.HaritaSkor1}-{olay.HaritaSkor2}",
                BildirimHedefi.Mac, macId);
        }

        string? atan = db.Oyuncular.Where(o => o.Id == olay.OyuncuId).Select(o => o.Nick).FirstOrDefault();
        string ayrinti = string.Join(" ", new[] { atan, olay.Dakika is int dakika ? $"({dakika}. dk)" : null }.OfType<string>());
        return new Bildirim("Gol!", ayrinti.Length == 0 ? metin : $"{metin}, {ayrinti}", BildirimHedefi.Mac, macId);
    }
}
