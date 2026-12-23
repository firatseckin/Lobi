using Lobi.Entities;

namespace Lobi.DataAccess.Tohumlama;

/// <summary>
/// Veritabanı boşken eklenen örnek veri: 3 oyun, 24 takım, 120 oyuncu.
/// Takım ve oyuncu isimleri gerçek takımlara gönderme yapan kurgusal isimlerdir,
/// hiçbir kurumla bağlantısı yoktur.
/// </summary>
public static partial class OrnekVeri
{
    public static bool Ekle(LobiContext db)
    {
        if (db.Oyunlar.Any())
            return false;

        var lol = new Oyun { Ad = "League of Legends", Kisaltma = "LoL" };
        var val = new Oyun { Ad = "Valorant", Kisaltma = "VAL" };
        var cs2 = new Oyun { Ad = "Counter-Strike 2", Kisaltma = "CS2" };
        db.Oyunlar.AddRange(lol, val, cs2);

        void TakimEkle(Oyun oyun, string ad, string kisaltma, string renk, params (string Nick, string? Rol)[] kadro)
        {
            var takim = new Takim { Ad = ad, Kisaltma = kisaltma, RozetRengi = renk, Oyun = oyun };
            foreach (var (nick, rol) in kadro)
                takim.Oyuncular.Add(new Oyuncu { Nick = nick, Rol = rol });
            db.Takimlar.Add(takim);
        }

        // Gönderme yapılan gerçek takım her satırın sonunda yazıyor.
        TakimEkle(lol, "T2", "T2", "#E4002B", ("D0ran", "Üst"), ("Twoner", "Orman"), ("Realer", "Orta"), ("Payz", "Nişancı"), ("Kerria", "Destek")); // T1
        TakimEkle(lol, "Gen.H", "GNH", "#B8975A", ("Kiiin", "Üst"), ("Valley", "Orman"), ("Chewy", "Orta"), ("Emperor", "Nişancı"), ("Soft", "Destek")); // Gen.G
        TakimEkle(lol, "Hanwha Half-Life", "HHL", "#F47920", ("Hades", "Üst"), ("Canvas", "Orman"), ("Zeta", "Orta"), ("Gumayummy", "Nişancı"), ("Delete", "Destek")); // Hanwha Life Esports
        TakimEkle(lol, "SilliBilli Gaming", "SBG", "#00A1D6", ("Trash", "Üst"), ("SUN", "Orman"), ("Night", "Orta"), ("Cobra", "Nişancı"), ("OFF", "Destek")); // Bilibili Gaming
        TakimEkle(lol, "G3 Esports", "G3", "#374151", ("FixedBlade", "Üst"), ("SkewMonday", "Orman"), ("NoCap", "Orta"), ("hans solo", "Nişancı"), ("Labrador", "Destek")); // G2 Esports
        TakimEkle(lol, "Karma Corp", "KRM", "#1B3A8C", ("Kanna", "Üst"), ("Yikes", "Orman"), ("Kyeahaa", "Orta"), ("Callisto", "Nişancı"), ("Trainio", "Destek")); // Karmine Corp
        TakimEkle(lol, "Team Solid", "SLD", "#0A2240", ("Organ", "Üst"), ("Josedeodorant", "Orman"), ("Squid", "Orta"), ("Neon", "Nişancı"), ("CoreKK", "Destek")); // Team Liquid
        TakimEkle(lol, "Cloud10", "C10", "#2FA4E7", ("Thanos", "Üst"), ("Blabla", "Orman"), ("Thor", "Orta"), ("Practical", "Nişancı"), ("Volcano", "Destek")); // Cloud9
        TakimEkle(val, "BKL Esports (Big King Life)", "BKL", "#F2C200", ("Rouge", null), ("umu8", null), ("Loitaa", null), ("Lar1k", null), ("Crewmate", null)); // BBL Esports
        TakimEkle(val, "FIT Esports", "FIT", "#E63946", ("MrFlyiN", null), ("yetijey", null), ("CRYSTALY", null), ("xeuz", null), ("bahaha", null)); // FUT Esports
        TakimEkle(val, "ATLNTIC Esports", "ATL", "#00897B", ("SAMURAI", null), ("qpertz", null), ("eight", null), ("al0mante", null), ("cTed", null)); // PCIFIC Esports
        TakimEkle(val, "Frantic", "FRN", "#FF5900", ("Toaster", null), ("Alfajor", null), ("kayak", null), ("crashed", null), ("Vega", null)); // Fnatic
        TakimEkle(val, "Team Solid", "SLD", "#0A2240", ("nOts", null), ("camo", null), ("MaxiBoo", null), ("purp1", null), ("bruce", null)); // Team Liquid
        TakimEkle(val, "Natus Perdere", "NAPE", "#FFD100", ("Shaolin", null), ("hero", null), ("Rubik", null), ("Filet", null), ("antisociablEE", null)); // Natus Vincere
        TakimEkle(val, "Team Vitamin", "VTM", "#8BC34A", ("Jammy", null), ("Dorke", null), ("Konnichiwa", null), ("Diary", null), ("PROFIT", null)); // Team Vitality
        TakimEkle(val, "Team Hermetics", "HRM", "#6A1B9A", ("Yay", null), ("benjybirdy", null), ("RieNz", null), ("Wo1t", null), ("GoBack", null)); // Team Heretics
        TakimEkle(cs2, "Team Vitamin", "VTM", "#8BC34A", ("frostZ", null), ("jXL", null), ("messii", null), ("chainz", null), ("ZywTwo", null)); // Team Vitality
        TakimEkle(cs2, "Natus Perdere", "NAPE", "#FFD100", ("Aleksip", null), ("b2t", null), ("uM", null), ("makarena", null), ("aw0ful", null)); // Natus Vincere
        TakimEkle(cs2, "Pigeons Esports", "PGN", "#607D8B", ("karrigone", null), ("kyouske", null), ("m0NEY", null), ("NiKe", null), ("TeXeS", null)); // Falcons
        TakimEkle(cs2, "Team Sprite", "SPR", "#4DB6AC", ("dank", null), ("magic", null), ("kur0", null), ("tN2R", null), ("zont2x", null)); // Team Spirit
        TakimEkle(cs2, "CALMA Esports", "CLM", "#90CAF9", ("RiseN", null), ("KSCERATOPS", null), ("staryy", null), ("NOKINDAR", null), ("yuurah", null)); // FURIA
        TakimEkle(cs2, "KATZ", "KTZ", "#D32F2F", ("RP", null), ("Spinz", null), ("Torchi", null), ("xelax", null), ("xertioFF", null)); // MOUZ
        TakimEkle(cs2, "Dusk Esports", "DSK", "#5E35B1", ("Jimpphit", null), ("kyxsun", null), ("Wikipedia", null), ("toxic", null), ("ZANTARES", null)); // Aurora
        TakimEkle(cs2, "FIT Esports", "FIT", "#E63946", ("xfl0od", null), ("ang3l", null), ("Lobsteni", null), ("cmtrz", null), ("dziugs", null)); // FUT Esports

        db.SaveChanges();
        return true;
    }
}
