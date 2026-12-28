using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Lobi.Entities;

/// <summary>
/// Varlıkların property'lerinde tekrar eden doğrulama kuralları.
/// Kurala uymayan değerde <see cref="DogrulamaHatasi"/> fırlatır.
/// </summary>
internal static partial class Dogrula
{
    public static string BosOlamaz(string? deger, string alan, int enFazla)
    {
        if (string.IsNullOrWhiteSpace(deger))
            throw new DogrulamaHatasi($"{alan} boş olamaz.", alan);

        var temiz = deger.Trim();
        if (temiz.Length > enFazla)
            throw new DogrulamaHatasi($"{alan} en fazla {enFazla} karakter olabilir.", alan);
        if (temiz.Any(c => char.IsControl(c) || c is '\u2028' or '\u2029'))
            throw new DogrulamaHatasi($"{alan} tek satır olmalı; satır sonu içeremez.", alan);
        if (!temiz.EnumerateRunes().Any(Gorunur))
            throw new DogrulamaHatasi($"{alan} en az bir görünen karakter içermeli.", alan);

        return temiz;
    }

    /// <summary>
    /// Tek başına ekranda iz bırakan karakter mi. Emojilerin parçası olan birleştirme işaretleri başka bir
    /// karakterle birlikte serbesttir; Hangul dolgusu ve boş Braille harf ya da simge sayılsa da boş görünür.
    /// </summary>
    private static bool Gorunur(Rune karakter) =>
        karakter.Value is not (0x115F or 0x1160 or 0x3164 or 0xFFA0 or 0x2800)
        && Rune.GetUnicodeCategory(karakter) is not (UnicodeCategory.Format or UnicodeCategory.NonSpacingMark
            or UnicodeCategory.EnclosingMark or UnicodeCategory.SpaceSeparator);

    /// <summary>Takım rozetindeki kısaltma: 2 ile <paramref name="enFazla"/> karakter arası, büyük harfle.</summary>
    public static string Kisaltma(string? deger, string alan, int enFazla)
    {
        var kisaltma = BosOlamaz(deger, "Kısaltma", enFazla).ToUpperInvariant();
        if (kisaltma.Length < 2)
            throw new DogrulamaHatasi("Kısaltma en az 2 karakter olmalı.", alan);

        return kisaltma;
    }

    public static string RenkKodu(string? deger, string alan)
    {
        if (deger is null || !RenkDeseni().IsMatch(deger))
            throw new DogrulamaHatasi($"{alan} #RRGGBB biçiminde olmalı (örn. #F2C200).", alan);

        return deger.ToUpperInvariant();
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex RenkDeseni();
}
