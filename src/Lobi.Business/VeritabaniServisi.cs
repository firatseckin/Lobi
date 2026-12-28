using Lobi.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business;

/// <summary>Veritabanındaki kayıt sayılarının özeti.</summary>
public record VeritabaniOzeti(int OyunSayisi, int TakimSayisi, int OyuncuSayisi, int TurnuvaSayisi)
{
    /// <summary>Hiç kayıt yok; takım, oyuncu ve turnuva oyunsuz var olamaz.</summary>
    public bool Bos => OyunSayisi == 0;
}

public static class VeritabaniServisi
{
    /// <summary>
    /// Uygulama açılırken çağrılır: veritabanını en son şemaya getirir (migration) ve kayıt sayılarını döndürür.
    /// Örnek veri eklemez; veritabanı boşsa ne yapılacağını kullanıcı karşılama ekranında seçer
    /// (<see cref="Servisler.OrnekVeriServisi"/>).
    /// </summary>
    public static VeritabaniOzeti Hazirla()
    {
        VeritabaniYolu.EskiVeritabaniniTasi();
        using var db = new LobiContext();
        db.Database.Migrate();
        db.WalModunuAc();
        return OzetOlustur(db);
    }

    /// <summary>Güncel kayıt sayıları (ekranlarda değişiklik olunca durum çubuğu için).</summary>
    public static VeritabaniOzeti Ozet()
    {
        using var db = new LobiContext();
        return OzetOlustur(db);
    }

    private static VeritabaniOzeti OzetOlustur(LobiContext db) => new(
        db.Oyunlar.Count(),
        db.Takimlar.Count(),
        db.Oyuncular.Count(),
        db.Turnuvalar.Count());
}
