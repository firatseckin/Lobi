using Lobi.DataAccess;
using Lobi.DataAccess.Tohumlama;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business;

/// <summary>Veritabanındaki kayıt sayılarının özeti.</summary>
public record VeritabaniOzeti(int OyunSayisi, int TakimSayisi, int OyuncuSayisi, int TurnuvaSayisi, bool OrnekVeriEklendi);

public static class VeritabaniServisi
{
    /// <summary>
    /// Uygulama açılırken çağrılır: veritabanını en son şemaya getirir (migration),
    /// boşsa örnek veriyi, henüz yoksa örnek kariyer geçmişlerini ekler ve kayıt sayılarını döndürür.
    /// </summary>
    public static VeritabaniOzeti Hazirla()
    {
        VeritabaniYolu.EskiVeritabaniniTasi();
        using var db = new LobiContext();
        db.Database.Migrate();
        db.WalModunuAc();
        bool eklendi = OrnekVeri.Ekle(db);
        bool kariyerEklendi = OrnekVeri.KariyerleriEkle(db);
        if (eklendi || kariyerEklendi)
            DegisiklikYayini.Bildir();
        return OzetOlustur(db, eklendi);
    }

    /// <summary>Güncel kayıt sayıları (ekranlarda değişiklik olunca durum çubuğu için).</summary>
    public static VeritabaniOzeti Ozet()
    {
        using var db = new LobiContext();
        return OzetOlustur(db, false);
    }

    private static VeritabaniOzeti OzetOlustur(LobiContext db, bool ornekVeriEklendi) => new(
        db.Oyunlar.Count(),
        db.Takimlar.Count(),
        db.Oyuncular.Count(),
        db.Turnuvalar.Count(),
        ornekVeriEklendi);
}
