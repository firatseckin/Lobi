namespace Lobi.Web.Modeller;

// POST gövdeleri. Parametreleri varsayılan değersiz alanlar zorunludur; eksik ya da null gelirse 400 döner.

public record OyIstegi(int TakimId);

public record MvpOyIstegi(int OyuncuId);

public record TepkiIstegi(string Emoji);

public record KadroIstegi(string Nick, string? Rol = null);

/// <param name="OlaySayisi">Hakemin ekranındaki olay sayısı; harita bu arada bittiyse istek reddedilir.</param>
public record HaritaIstegi(string HaritaAdi, int Skor1, int Skor2, int OlaySayisi);

public record GolIstegi(int TakimId, int? OyuncuId = null, int? AsistOyuncuId = null, int? Dakika = null);

/// <param name="OlaySayisi">Skorun ait olduğu haritadan önce biten harita sayısı.</param>
public record AnlikIstegi(int Skor1, int Skor2, int OlaySayisi);

/// <param name="OlayId">Hakemin geri almak istediği, ekranındaki son olay.</param>
public record GeriAlIstegi(int OlayId);
