using System.Globalization;

namespace Lobi.Business;

/// <summary>
/// "Bu ad zaten var mı" karşılaştırması (takım adı, nick). Bellekte yapılır: SQLite'ın lower() işlevi
/// yalnızca ASCII harfleri küçültür ("Ç" olduğu gibi kalır), bu yüzden sorgu içinde karşılaştırılamaz.
/// </summary>
internal static class AdKarsilastirma
{
    private static readonly CompareInfo Turkce = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    /// <summary>
    /// Büyük/küçük harf ayrımı olmadan aynı ad mı. İki kurala da bakılır: "Liquid" ile "LIQUID" yalnızca
    /// kültürden bağımsız karşılaştırmada, "ÇINAR" ile "Çınar" yalnızca Türkçe karşılaştırmada eşittir.
    /// </summary>
    public static bool Ayni(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
        || Turkce.Compare(a, b, CompareOptions.IgnoreCase) == 0;

    public static bool Iceriyor(IEnumerable<string> adlar, string ad) => adlar.Any(diger => Ayni(diger, ad));
}
