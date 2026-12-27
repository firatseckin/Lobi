namespace Lobi.UI.Yardimcilar;

/// <summary>Lobi logosundan gelen marka renkleri; açık ve koyu temada okunacak tonlar seçildi.</summary>
internal static class MarkaRenkleri
{
    public static readonly Color Mor = Color.FromArgb(124, 92, 255);
    public static readonly Color Mavi = Color.FromArgb(0, 184, 240);
    public static readonly Color Yesil = Color.FromArgb(34, 197, 94);
    public static readonly Color Altin = Color.FromArgb(255, 193, 61);
}

/// <summary>
/// Tasarım dilinin bütün renkleri (koyu ve açık takım). Ekranlar renk yazmak yerine buradan alır:
/// <c>TasarimRenkleri.Secili.Yuzey</c>. Aynı değerler <see cref="Tema"/> ile DevExpress paletine de verilir.
/// </summary>
internal sealed record TasarimRenkleri
{
    /// <summary>Pencere zemini.</summary>
    public required Color Zemin { get; init; }

    /// <summary>Kart ve maç satırı.</summary>
    public required Color Yuzey { get; init; }

    /// <summary>İkincil düğme, seçenek, üzerine gelinen satır.</summary>
    public required Color Yuzey2 { get; init; }

    /// <summary>Ayraç ve alan kenarı.</summary>
    public required Color Cizgi { get; init; }

    public required Color Metin { get; init; }

    /// <summary>İkincil metin.</summary>
    public required Color Metin2 { get; init; }

    /// <summary>Ana düğme ve seçili seçenek.</summary>
    public required Color Mor { get; init; }

    /// <summary>Odak, ilerleme çubuğu, seçili çerçeve.</summary>
    public Color MorUstu => MarkaRenkleri.Mor;

    /// <summary>Bağlantı ve seçili sekme yazısı.</summary>
    public required Color MorMetin { get; init; }

    /// <summary>Seçili menü öğesinin ve sekmenin zemini.</summary>
    public required Color MorZemin { get; init; }

    /// <summary>Mor zemin üstündeki yazı.</summary>
    public Color MorUzeri => Color.White;

    /// <summary>Yalnızca şampiyon ve krallık birincisi.</summary>
    public Color Altin => MarkaRenkleri.Altin;

    public Color AltinUzeri => Color.FromArgb(0x2A, 0x1C, 0x00);

    public required Color AltinMetin { get; init; }

    /// <summary>Yalnızca CANLI etiketi.</summary>
    public required Color Canli { get; init; }

    public Color CanliUzeri => Color.White;

    /// <summary>Hata metni.</summary>
    public required Color CanliMetin { get; init; }

    public required Color Olumlu { get; init; }

    public required Color OlumluZemin { get; init; }

    /// <summary>Takım plakasının içindeki 1 piksellik yarı saydam çizgi.</summary>
    public required Color KodCizgi { get; init; }

    /// <summary>Koyu takım (birincil).</summary>
    public static TasarimRenkleri Koyu { get; } = new()
    {
        Zemin = Hex(0x16131D),
        Yuzey = Hex(0x211D2B),
        Yuzey2 = Hex(0x2D2839),
        Cizgi = Hex(0x433C54),
        Metin = Hex(0xF5F2FA),
        Metin2 = Hex(0xB8AFC8),
        Mor = Hex(0x6C47F0),
        MorMetin = Hex(0xB9A8FF),
        MorZemin = Hex(0x2F2554),
        AltinMetin = Hex(0xFFC13D),
        Canli = Hex(0xDC2440),
        CanliMetin = Hex(0xFF7D8C),
        Olumlu = Hex(0x4FD18B),
        OlumluZemin = Hex(0x1B3A2B),
        KodCizgi = Color.FromArgb(46, Color.White)
    };

    public static TasarimRenkleri Acik { get; } = new()
    {
        Zemin = Hex(0xF2EFF8),
        Yuzey = Hex(0xFFFFFF),
        Yuzey2 = Hex(0xE6E0F1),
        Cizgi = Hex(0xCBC2DC),
        Metin = Hex(0x1C1628),
        Metin2 = Hex(0x5D5370),
        Mor = Hex(0x5A34DC),
        MorMetin = Hex(0x5028D0),
        MorZemin = Hex(0xE4DCFF),
        AltinMetin = Hex(0x7D5300),
        Canli = Hex(0xCF1B37),
        CanliMetin = Hex(0xB81430),
        Olumlu = Hex(0x12703F),
        OlumluZemin = Hex(0xD6F2E2),
        KodCizgi = Color.FromArgb(31, Color.Black)
    };

    /// <summary>Şu anki temaya uyan takım.</summary>
    public static TasarimRenkleri Secili => Tema.KoyuMu ? Koyu : Acik;

    private static Color Hex(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));
}

/// <summary>Takım renginin üstündeki yazı ve kaybeden takımın soluk rengi.</summary>
internal static class TakimRengi
{
    private static readonly Color KoyuYazi = Color.FromArgb(0x16, 0x13, 0x1D);

    /// <summary>Beyaz ile #16131D'den, verilen zeminde WCAG kontrastı daha yüksek olanı.</summary>
    public static Color UstundekiYazi(Color zemin) =>
        Kontrast(zemin, Color.White) >= Kontrast(zemin, KoyuYazi) ? Color.White : KoyuYazi;

    /// <summary>Kaybeden takımın zemini: rengin %45'i ile koyu zeminin %55'i; üstüne beyaz yazılır.</summary>
    public static Color Yenik(Color renk) => AgacRenkleri.Karistir(renk, KoyuYazi, 0.55f);

    /// <summary>WCAG 2.x kontrast oranı (1-21).</summary>
    public static double Kontrast(Color a, Color b)
    {
        double la = Parlaklik(a), lb = Parlaklik(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Parlaklik(Color renk)
    {
        static double Kanal(byte deger)
        {
            double s = deger / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Kanal(renk.R) + 0.7152 * Kanal(renk.G) + 0.0722 * Kanal(renk.B);
    }
}
