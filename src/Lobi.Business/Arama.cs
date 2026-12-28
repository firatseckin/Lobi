using System.Globalization;

namespace Lobi.Business;

/// <summary>
/// Listelerdeki arama kutusunun eşleştirmesi. Büyük/küçük harf ve Türkçe işaretler ayrılmaz ("kose" yazınca
/// "Köşebaşı" bulunur); birden çok sözcük yazılırsa her biri alanlardan birinde geçmelidir.
/// </summary>
public static class Arama
{
    public static bool Uyar(string? aranan, params string?[] alanlar)
    {
        var sade = alanlar.OfType<string>().Select(Sadelestir).ToList();
        return Sadelestir(aranan ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(sozcuk => sade.Any(alan => alan.Contains(sozcuk, StringComparison.Ordinal)));
    }

    /// <summary>Harfleri işaretsiz ve küçük yazar; noktalı ve noktasız I aynı harf sayılır.</summary>
    private static string Sadelestir(string metin) => string.Concat(metin
        .Normalize(System.Text.NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
        .Select(c => c == 'ı' ? 'i' : char.ToLowerInvariant(c)));
}
