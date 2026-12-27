using System.Runtime.CompilerServices;
using Lobi.Business.Servisler;
using Lobi.Business.YapayZeka;
using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

// Veritabanı ve ayar dosyası yolu statik olarak geçersiz kılındığı için testler sırayla çalışır.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Lobi.Testler;

/// <summary>
/// Testler yüklenirken ayar dosyasını geçici klasöre yönlendirir; böylece <see cref="TestVeritabani"/>
/// kullanmayan bir test bile kullanıcının gerçek ayarlar.json dosyasını (API anahtarı) okuyamaz ve yazamaz.
/// </summary>
internal static class TestOrtami
{
    [ModuleInitializer]
    internal static void Hazirla() =>
        YapayZekaAyarlari.Gecici(Path.Combine(Path.GetTempPath(), $"lobi-test-{Guid.NewGuid():N}", "ayarlar.json"));
}

/// <summary><see cref="TestVeritabani.OrnekKur"/> ile eklenen kayıtların kimlikleri.</summary>
public record OrnekKayitlar(
    int ValorantId,
    int LolId,
    IReadOnlyList<int> ValorantTakimIdleri,
    IReadOnlyList<int> LolTakimIdleri);

/// <summary>
/// Her test için geçici klasörde yeni bir veritabanı. Nesne yaşadığı sürece servislerin kullandığı
/// <see cref="VeritabaniYolu.Varsayilan"/> ve ayar dosyası yolu bu klasörü gösterir.
/// </summary>
public sealed class TestVeritabani : IDisposable
{
    private readonly string _klasor;
    private readonly IDisposable _veritabaniKapsami;
    private readonly IDisposable _ayarKapsami;

    /// <param name="migrate">false ise şema oluşturulmaz (eski sürümden yükseltme testleri için).</param>
    public TestVeritabani(bool migrate = true)
    {
        _klasor = Directory.CreateTempSubdirectory("lobi-test-").FullName;
        Yol = Path.Combine(_klasor, "lobi.db");
        _veritabaniKapsami = VeritabaniYolu.Gecici(Yol);
        _ayarKapsami = YapayZekaAyarlari.Gecici(Path.Combine(_klasor, "ayarlar.json"));

        if (migrate)
        {
            using var db = Context();
            db.Database.Migrate();
        }
    }

    /// <summary>Geçici veritabanı dosyasının yolu.</summary>
    public string Yol { get; }

    /// <summary>Geçici veritabanına yeni bir bağlam açar; kapatmak çağıranın işidir.</summary>
    public LobiContext Context() => new(Yol);

    /// <summary>
    /// Her zaman aynı olan örnek veri: 2 oyun (5'er kişilik), her oyunda 4 takım, her takımda 5 oyuncu.
    /// Takım kimlikleri eklenme sırasıyla döner.
    /// </summary>
    public OrnekKayitlar OrnekKur()
    {
        var tarih = new DateTime(2026, 1, 1, 12, 0, 0);
        using var db = Context();

        var valorant = new Oyun { Ad = "Valorant", Kisaltma = "VAL", OlusturmaTarihi = tarih };
        var lol = new Oyun { Ad = "League of Legends", Kisaltma = "LoL", OlusturmaTarihi = tarih };

        Takim TakimEkle(Oyun oyun, string ad, string kisaltma, string renk)
        {
            var takim = new Takim { Ad = ad, Kisaltma = kisaltma, RozetRengi = renk, Oyun = oyun, OlusturmaTarihi = tarih };
            var roller = OyuncuServisi.RolOnerileri(oyun.Kisaltma);
            for (int i = 0; i < oyun.TakimBasinaOyuncu; i++)
                takim.Oyuncular.Add(new Oyuncu { Nick = $"{ad}{i + 1}", Rol = roller[i], OlusturmaTarihi = tarih });
            db.Takimlar.Add(takim);
            db.SaveChanges(); // Kimlikler ekleme sırasını izlesin diye tek tek kaydedilir.
            return takim;
        }

        var valorantTakimlari = new[]
        {
            TakimEkle(valorant, "Anka", "ANK", "#E63946"),
            TakimEkle(valorant, "Poyraz", "PYZ", "#2FA4E7"),
            TakimEkle(valorant, "Yakamoz", "YKM", "#00897B"),
            TakimEkle(valorant, "Şimşek", "ŞMŞ", "#F2C200")
        };
        var lolTakimlari = new[]
        {
            TakimEkle(lol, "Çınar", "ÇNR", "#8BC34A"),
            TakimEkle(lol, "Gölge", "GLG", "#374151"),
            TakimEkle(lol, "Kaplan", "KPL", "#FF5900"),
            TakimEkle(lol, "Meteor", "MTR", "#6A1B9A")
        };

        return new OrnekKayitlar(
            valorant.Id,
            lol.Id,
            valorantTakimlari.Select(t => t.Id).ToList(),
            lolTakimlari.Select(t => t.Id).ToList());
    }

    public void Dispose()
    {
        _ayarKapsami.Dispose();
        _veritabaniKapsami.Dispose();
        SqliteConnection.ClearAllPools(); // Havuzdaki bağlantılar dosyayı açık tutmasın.

        try
        {
            Directory.Delete(_klasor, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Dosya hâlâ kilitliyse geçici klasörde kalır; bu yüzden test başarısız sayılmaz.
        }
    }
}
