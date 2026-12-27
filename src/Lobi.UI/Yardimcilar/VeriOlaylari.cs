using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Herhangi bir ekranda veri değişince haber veren merkezi olay. Ana form bu olayı dinler;
/// durum çubuğunu ve açık diğer ekranları günceller. Böylece ekranlar birbirini tanımak zorunda kalmaz.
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

    public const string ParaBicimi = "#,##0 ₺";
}
