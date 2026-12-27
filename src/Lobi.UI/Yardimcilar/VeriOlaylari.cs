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

    public const string ParaBicimi = "#,##0 ₺";
}
