using Lobi.Entities;

namespace Lobi.DataAccess.Tohumlama;

/// <summary>
/// E-spor örneği: 3 oyun, 24 takım, 120 oyuncu; LoL'de bitmiş bir kupa, CS2'de yarısı oynanmış bir lig,
/// Valorant'ta kaydı süren bir eleme.
/// </summary>
public static class EsporPaketi
{
    public static OrnekPaketVerisi Olustur() => new("E-Spor Ligi", [Cs2(), Lol(), Valorant()]);

    // Gönderme yapılan gerçek takım her satırın sonunda yazıyor. Adı değiştirilen takımın kısaltması da değişmelidir:
    // eski veritabanında eski ad ve kısaltma durur, aynı kısaltmayla yeni takım (ve turnuvası) eklenemez.
    private static OrnekOyun Lol() => new("League of Legends", "LoL", BransTuru.Espor, 5)
    {
        Takimlar =
        [
            LolTakimi("T2", "T2", "#E4002B", 8, "D0ran", "Twoner", "Realer", "Payz", "Kerria"), // T1
            LolTakimi("Gen.H", "GNH", "#B8975A", 7, "Kiiin", "Valley", "Chewy", "Cetvel", "Softcuk"), // Gen.G
            LolTakimi("Hanwha Half-Life", "HHL", "#F47920", 6, "Hadesene", "Canvas", "Zekai", "Gumayummy", "Delete"), // Hanwha Life Esports
            LolTakimi("SilliBilli Gaming", "SBG", "#00A1D6", 6, "Trash", "Xunami", "Knightmare", "Engerek", "OFF"), // Bilibili Gaming
            LolTakimi("G3 Esports", "G3", "#374151", 5, "FixedBlade", "SkewMonday", "NoCap", "hans solo", "Labrador"), // G2 Esports
            LolTakimi("Karma Corp", "KRM", "#1B3A8C", 4, "Cannakkale", "Yikes", "Kyeahaa", "Callisto", "Trainio"), // Karmine Corp
            LolTakimi("Team Limonata", "LMN", "#0A2240", 3, "Organ", "Josedeodorant", "Squid", "Yeoman", "CoreKK"), // Team Liquid
            LolTakimi("Cloud10", "C10", "#2FA4E7", 3, "Thanatoz", "Blabla", "Lokum", "Practical", "Volcano") // Cloud9
        ],
        Kariyerler =
        [
            new("T2", "Realer",
                "T2'nin orta koridordaki değişmez ismi. Kariyerine T2'de başladı ve başka forma giymedi; sakin oyunu ve maçın son anlarında yaptığı hamlelerle Lobi liglerinin en tanınan oyuncusu.",
                new OrnekTransfer(null, "T2", new DateTime(2013, 2, 1))),
            new("Gen.H", "Chewy",
                "Hanwha Half-Life'ta geçen yılların ardından Gen.H'ye katılan orta koridor oyuncusu. Hatasız koridor evresi ve sabırlı oyun anlayışıyla tanınır.",
                new OrnekTransfer("Hanwha Half-Life", "Gen.H", new DateTime(2022, 11, 20))),
            new("G3 Esports", "NoCap",
                "Cloud10'dan G3 Esports'a geçen, risk almaktan çekinmeyen orta koridor oyuncusu. Takımının saldırgan oyun planının merkezinde yer alır.",
                new OrnekTransfer("Cloud10", "G3 Esports", new DateTime(2019, 11, 20)))
        ],
        Turnuvalar =
        [
            new("Sihirdar Kupası", Lig: false, SeriUzunlugu: 3, Odul: 15000, BaslangicGunu: -12, TurAraligi: 2, OynananTur: 3,
                ["T2", "Gen.H", "Hanwha Half-Life", "SilliBilli Gaming", "G3 Esports", "Karma Corp", "Team Limonata", "Cloud10"])
        ]
    };

    private static OrnekOyun Cs2() => new("Counter-Strike 2", "CS2", BransTuru.Espor, 5)
    {
        Haritalar = ["Mirage", "Inferno", "Nuke", "Ancient", "Anubis", "Dust II", "Overpass"],
        Takimlar =
        [
            Takim("Team Vitamin", "VTM", "#8BC34A", 8,
                ("frostZ", "Giriş"), ("jXL", "Destek"), ("messii", "Lurker"), ("chainz", "Kaptan"), ("ZywTwo", "AWP")), // Team Vitality
            Takim("Natus Perdere", "NAPE", "#FFD100", 5,
                ("Aleksip", "Kaptan"), ("b2t", "Giriş"), ("uM", "Lurker"), ("makarena", "Destek"), ("aw0ful", "AWP")), // Natus Vincere
            Takim("Pigeons Esports", "PGN", "#607D8B", 7,
                ("karrigone", "Kaptan"), ("kyouske", "Destek"), ("m0NEY", "AWP"), ("NiKe", "Giriş"), ("TeXeS", "Lurker")), // Falcons
            Takim("Team Sprite", "SPR", "#4DB6AC", 7,
                ("dank", "Giriş"), ("magikarpuz", "Kaptan"), ("kur0", "AWP"), ("tN2R", "Destek"), ("zont2x", "Lurker")), // Team Spirit
            Takim("CALMA Esports", "CLM", "#90CAF9", 6,
                ("RiseN", "Kaptan"), ("KSCERATOPS", "Lurker"), ("staryy", "Destek"), ("NOKINDAR", "AWP"), ("yuurah", "Giriş")), // FURIA
            Takim("KATZ", "KTZ", "#D32F2F", 5,
                ("RP", "Kaptan"), ("Spinz", "Lurker"), ("Torchi", "AWP"), ("xelax", "Destek"), ("xertioFF", "Giriş")), // MOUZ
            Takim("Dusk Esports", "DSK", "#5E35B1", 4,
                ("Jimpphit", "Giriş"), ("kyxsun", "Kaptan"), ("Wikipedia", "Destek"), ("toksik", "AWP"), ("ZANTARES", "Lurker")), // Aurora
            Takim("FIT Esports", "FIT", "#E63946", 3,
                ("xfl0od", "Giriş"), ("ang3l", "Kaptan"), ("Lobsteni", "Destek"), ("cmtrz", "AWP"), ("dziugs", "Lurker")) // FUT Esports
        ],
        Kariyerler =
        [
            new("Pigeons Esports", "NiKe",
                "Sert tüfek oyunuyla bilinen deneyimli yıldız. KATZ ve Natus Perdere formalarının ardından Pigeons Esports'a katıldı; takımının en çok güvendiği isimlerden biri.",
                new OrnekTransfer("KATZ", "Natus Perdere", new DateTime(2023, 7, 1)),
                new OrnekTransfer("Natus Perdere", "Pigeons Esports", new DateTime(2025, 1, 10))),
            new("Team Sprite", "dank",
                "Team Sprite'ın altyapısından çıkan genç yetenek. Saldırgan giriş oyunuyla kısa sürede takımının vazgeçilmez ismi oldu.",
                new OrnekTransfer(null, "Team Sprite", new DateTime(2023, 2, 1))),
            // Transfer kaydı olmayan ama biyografisi olan yıldız: kayıtlardan önceden beri takımında.
            new("Team Vitamin", "ZywTwo",
                "Team Vitamin'in keskin nişancısı. Takımın oyun planı çoğu zaman onun etrafında kurulur; rakipler onu durdurulması gereken ilk isim olarak görür.")
        ],
        Turnuvalar =
        [
            new("Lobi CS2 Ligi", Lig: true, SeriUzunlugu: 3, Odul: 20000, BaslangicGunu: -4, TurAraligi: 1, OynananTur: 4,
                ["Team Vitamin", "Pigeons Esports", "Team Sprite", "CALMA Esports", "Natus Perdere", "KATZ", "Dusk Esports", "FIT Esports"])
        ]
    };

    private static OrnekOyun Valorant() => new("Valorant", "VAL", BransTuru.Espor, 5)
    {
        Haritalar = ["Ascent", "Bind", "Haven", "Lotus", "Split", "Icebox", "Sunset"],
        Takimlar =
        [
            Takim("BKL Esports (Big King Life)", "BKL", "#F2C200", 6,
                ("Rouge", "Düellocu"), ("umu8", "Öncü"), ("Loitaa", "Gözcü"), ("Lar1k", "Kontrol Uzmanı"), ("Crewmate", "Kaptan")), // BBL Esports
            Takim("FIT Esports", "FIT", "#E63946", 6,
                ("MrFlyiN", "Kaptan"), ("yetijey", "Düellocu"), ("CRYSTALY", "Öncü"), ("xeuz", "Gözcü"), ("bahaha", "Kontrol Uzmanı")), // FUT Esports
            Takim("ATLNTIC Esports", "ATL", "#00897B", 4,
                ("SAMURAYCI", "Öncü"), ("qpertz", "Düellocu"), ("eight", "Kaptan"), ("al0mante", "Kontrol Uzmanı"), ("cTed", "Gözcü")), // PCIFIC Esports
            Takim("Frantic", "FRN", "#FF5900", 8,
                ("Toaster", "Kaptan"), ("Alfajor", "Gözcü"), ("kayak", "Düellocu"), ("crashed", "Öncü"), ("Vegabond", "Kontrol Uzmanı")), // Fnatic
            Takim("Team Limonata", "LMN", "#0A2240", 6,
                ("nOts", "Gözcü"), ("camo", "Kaptan"), ("MaxiBoo", "Düellocu"), ("purp1", "Kontrol Uzmanı"), ("bruce", "Öncü")), // Team Liquid
            Takim("Natus Perdere", "NAPE", "#FFD100", 5,
                ("Shaolin", "Öncü"), ("hiyeroglif", "Düellocu"), ("Rubik", "Kontrol Uzmanı"), ("Filet", "Gözcü"), ("antisociablEE", "Kaptan")), // Natus Vincere
            Takim("Team Vitamin", "VTM", "#8BC34A", 7,
                ("Jammy", "Kaptan"), ("Dorke", "Düellocu"), ("Konnichiwa", "Öncü"), ("Diary", "Kontrol Uzmanı"), ("PROFiterol", "Gözcü")), // Team Vitality
            Takim("Team Hermetics", "HRM", "#6A1B9A", 7,
                ("Booyah", "Kaptan"), ("benjybirdy", "Gözcü"), ("RieNz", "Kontrol Uzmanı"), ("Wo1t", "Düellocu"), ("GoBack", "Öncü")) // Team Heretics
        ],
        Kariyerler =
        [
            new("BKL Esports (Big King Life)", "Rouge",
                "Frantic'teki döneminin ardından BKL Esports'a katılan enerjik oyuncu. Kısa sürede takımın Valorant kadrosunun yüzü oldu.",
                new OrnekTransfer("Frantic", "BKL Esports (Big King Life)", new DateTime(2024, 11, 15)))
        ],
        Turnuvalar =
        [
            // İki başvuru onaylanınca 8 takım tamamlanır; sunumda fikstür tek tuşla oluşturulabilir.
            new("Yılbaşı Kupası", Lig: false, SeriUzunlugu: 3, Odul: 10000, BaslangicGunu: 5, TurAraligi: 1, OynananTur: 0,
                ["Frantic", "Team Vitamin", "BKL Esports (Big King Life)", "FIT Esports", "Natus Perdere", "ATLNTIC Esports"])
            {
                Kontenjan = 8,
                Basvurular =
                [
                    new("Gece Vardiyası", "GCV", "#FF8A65",
                        [new("uykusuz", "Düellocu"), new("kahveci", "Kontrol Uzmanı"), new("nöbetçi", "Öncü"), new("sonseans", "Gözcü"), new("alarm", "Kaptan")]),
                    new("Team Hermetics", "HRM", "#6A1B9A", [])
                ]
            }
        ]
    };

    private static OrnekTakim LolTakimi(string ad, string kisaltma, string renk, int guc,
        string ust, string orman, string orta, string nisanci, string destek) =>
        Takim(ad, kisaltma, renk, guc, (ust, "Üst"), (orman, "Orman"), (orta, "Orta"), (nisanci, "Nişancı"), (destek, "Destek"));

    private static OrnekTakim Takim(string ad, string kisaltma, string renk, int guc, params (string Nick, string Rol)[] kadro) =>
        new(ad, kisaltma, renk, guc, kadro.Select(o => new OrnekOyuncu(o.Nick, o.Rol)).ToList());
}
