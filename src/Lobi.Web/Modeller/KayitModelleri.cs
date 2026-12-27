namespace Lobi.Web.Modeller;

public record KayitYaniti(
    long Surum,
    int TurnuvaId,
    string TurnuvaAdi,
    string Format,
    string FormatAdi,
    OyunBilgisi Oyun,
    DateTime BaslangicTarihi,
    int Kontenjan,
    int TakimSayisi,
    int KalanYer,
    int KadroSiniri,
    bool Acik,
    string? KapaliNedeni);

/// <summary>Kaptana dönen: oyuncuları çağıracağı (ve kadroyu izleyeceği) bağlantının anahtarı.</summary>
public record BasvuruYaniti(int BasvuruId, string DavetAnahtari);

public record DavetTakimi(string Ad, string Kisaltma, string RozetRengi);

/// <summary>
/// <paramref name="Durum"/>: "davet" (kayıtlı takım henüz "Katılıyoruz" demedi), "bekliyor", "onaylandi",
/// "reddedildi".
/// </summary>
public record DavetYaniti(
    long Surum,
    int TurnuvaId,
    string TurnuvaAdi,
    string FormatAdi,
    OyunBilgisi Oyun,
    DavetTakimi Takim,
    bool Davetli,
    string Durum,
    bool Acik,
    IReadOnlyList<Lobi.Business.Servisler.KadroKaydi> Kadro,
    int KadroSiniri,
    int BosYer,
    IReadOnlyList<string> Roller);
