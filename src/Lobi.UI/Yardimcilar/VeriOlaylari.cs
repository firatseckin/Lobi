using System.Globalization;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Herhangi bir ekranda veri değişince haber veren merkezi olay. Ana form bu olayı dinler;
/// açık diğer ekranları günceller. Böylece ekranlar birbirini tanımak zorunda kalmaz.
/// </summary>
internal static class VeriOlaylari
{
    public static event EventHandler? Degisti;

    public static void Bildir(object kaynak) => Degisti?.Invoke(kaynak, EventArgs.Empty);
}

/// <summary>Verisini yeniden yükleyebilen ekran.</summary>
public interface IYenilenebilir
{
    void VerileriYenile();
}

/// <summary>
/// Taraftar oylarını gösteren ekran. Oylar sık geldiği için ekranın tamamı değil yalnızca oy bölümü yenilenir.
/// </summary>
public interface IOylariGosteren : IYenilenebilir
{
    void OylariYenile();
}

/// <summary>Başlığını kendisi çizen ekran; kabuk üstüne ayrıca ekran adını yazmaz.</summary>
public interface IKendiBasligi
{
}

/// <summary>
/// Kapatılınca kaydedilmemiş metni ya da süren bir isteği kaybolabilecek ekran. Kabuk böyle bir ekranı
/// kendiliğinden kapatmaz; uygulama kapanırken önce onu gösterir.
/// </summary>
public interface IYarimIs
{
    bool YarimIsVar { get; }
}

/// <summary>Ekranlarda gösterilen ortak metinler.</summary>
internal static class Metinler
{
    public static string Durum(TurnuvaDurumu durum) => durum switch
    {
        TurnuvaDurumu.Hazirlaniyor => "Hazırlanıyor",
        TurnuvaDurumu.DevamEdiyor => "Devam ediyor",
        TurnuvaDurumu.Tamamlandi => "Tamamlandı",
        _ => durum.ToString()
    };

    public static string Durum(MacDurumu durum) => durum switch
    {
        MacDurumu.Planlandi => "Planlandı",
        MacDurumu.Oynandi => "Oynandı",
        MacDurumu.Canli => "Canlı",
        _ => durum.ToString()
    };

    /// <summary>Listelerdeki skor: oynanmış maçta sonuç, canlı maçta o anki skor (olaylar yüklü olmalı), yoksa "vs".</summary>
    public static string Skor(Mac mac) => mac.Durum switch
    {
        MacDurumu.Oynandi => $"{mac.Skor1} - {mac.Skor2}",
        MacDurumu.Canli => $"{mac.CanliSkor.Skor1} - {mac.CanliSkor.Skor2}",
        _ => "vs"
    };

    /// <summary>İstatistik değeri: tam sayı olduğu gibi, ortalama en çok iki ondalıkla, K/D hep iki ondalıkla ("1.20").</summary>
    public static string Deger(string alanKodu, decimal deger) =>
        deger.ToString(alanKodu == "KD" ? "0.00" : "0.##", CultureInfo.InvariantCulture);

    /// <summary>Lobi endeksinin oranı, takip sayfasındaki gibi: "1.30".</summary>
    public static string Oran(decimal oran) => oran.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>"10 gol, 4 asist" gibi, alanları verilen sırayla sayan metin.</summary>
    public static string Degerler(IEnumerable<IstatistikAlani> alanlar, IReadOnlyDictionary<string, decimal> degerler) =>
        string.Join(", ", alanlar
            .Where(a => degerler.ContainsKey(a.Kod))
            .Select(a => $"{Deger(a.Kod, degerler[a.Kod])} {KucukAd(a)}"));

    /// <summary>Cümle içinde kullanılan alan adı: "gol", "kill", "K/D".</summary>
    public static string KucukAd(IstatistikAlani alan) => alan.Kod == "KD" ? alan.Ad : alan.Ad.ToLowerInvariant();

    /// <summary>"bugün", "yarın", "dün", daha uzaksa "3 Oca"; tarih yoksa boş.</summary>
    public static string Gun(DateTime? tarih) => tarih is not DateTime t ? string.Empty : (t.Date - DateTime.Today).Days switch
    {
        0 => "bugün",
        1 => "yarın",
        -1 => "dün",
        _ => t.ToString("d MMM", ProfilBilesenleri.Turkce)
    };

    public const string ParaBicimi = "#,##0 ₺";
}
