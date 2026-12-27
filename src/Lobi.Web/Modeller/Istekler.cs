namespace Lobi.Web.Modeller;

// POST gövdeleri. Parametreleri varsayılan değersiz alanlar zorunludur; eksik ya da null gelirse 400 döner.

public record OyIstegi(int TakimId);

public record MvpOyIstegi(int OyuncuId);

public record TepkiIstegi(string Emoji);

public record KadroIstegi(string Nick, string? Rol = null);

public record HaritaIstegi(string HaritaAdi, int Skor1, int Skor2);

public record GolIstegi(int TakimId, int? OyuncuId = null, int? AsistOyuncuId = null, int? Dakika = null);

public record AnlikIstegi(int Skor1, int Skor2);
