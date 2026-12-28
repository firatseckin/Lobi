using Lobi.Entities;

namespace Lobi.DataAccess.Tohumlama;

/// <summary>
/// Halı saha örneği: 8 mahalle takımı, 56 oyuncu; haftada bir oynanan, yarısı bitmiş bir lig ve daha önce bitmiş
/// küçük bir kupa. İsimler uydurmadır.
/// </summary>
public static class HaliSahaPaketi
{
    public static OrnekPaketVerisi Olustur() => new("Halı Saha Ligi",
    [
        new OrnekOyun("Halı Saha", "HS", BransTuru.SahaSporu, 7) // 6 saha oyuncusu + kaleci
        {
            Takimlar =
            [
                Takim("Köşebaşı FK", "KBŞ", "#1E88E5", 7, "Emre", "Hakan", "Yusuf", "Burak", "Cem", "Serkan", "Onur"),
                Takim("Geç Kalanlar", "GEÇ", "#8E24AA", 7, "Barış", "Orhan", "Sinan", "Murat", "Kaan", "Yiğit", "Tolga"),
                Takim("Direkten Döndü", "DRK", "#F4511E", 6, "Metin", "Okan", "Tuncay", "Erdem", "Levent", "Ozan", "Volkan"),
                Takim("Yan Sanayi SK", "YAN", "#FDD835", 6, "Rıza", "Cengiz", "Ferhat", "Halil", "İlker", "Selim", "Kerem"),
                Takim("Son Dakika SK", "SON", "#C2185B", 5, "Taner", "Koray", "Bülent", "Engin", "Alper", "Doruk", "Mert"),
                Takim("Beton Defans", "BTN", "#78909C", 4, "Nihat", "Yavuz", "Zafer", "Kadir", "Suat", "Gökhan", "Berk"),
                Takim("Halı Altı FK", "HAL", "#2E7D32", 4, "Şenol", "Adem", "Cihan", "Polat", "Efe", "Rüzgar", "Deniz"),
                Takim("Çaylaklar", "ÇYL", "#26C6DA", 2, "Batu", "Eren", "Mustafa", "Atlas", "Poyraz", "Kuzey", "Umut")
            ],
            Turnuvalar =
            [
                new("Mahalle Ligi", Lig: true, SeriUzunlugu: null, Odul: 5000, BaslangicGunu: -28, TurAraligi: 7, OynananTur: 4,
                    ["Köşebaşı FK", "Geç Kalanlar", "Direkten Döndü", "Yan Sanayi SK", "Son Dakika SK", "Beton Defans", "Halı Altı FK", "Çaylaklar"])
                {
                    IlkSaat = 19,
                    SaatSaat = true
                },
                new("Muhtarlık Kupası", Lig: false, SeriUzunlugu: null, Odul: 2000, BaslangicGunu: -38, TurAraligi: 1, OynananTur: 2,
                    ["Köşebaşı FK", "Geç Kalanlar", "Direkten Döndü", "Yan Sanayi SK"])
                {
                    IlkSaat = 19,
                    SaatSaat = true
                }
            ]
        }
    ]);

    private static OrnekTakim Takim(string ad, string kisaltma, string renk, int guc,
        string kaleci, string defans1, string defans2, string orta1, string orta2, string forvet1, string forvet2) =>
        new(ad, kisaltma, renk, guc,
        [
            new(kaleci, "Kaleci"), new(defans1, "Defans"), new(defans2, "Defans"),
            new(orta1, "Orta Saha"), new(orta2, "Orta Saha"), new(forvet1, "Forvet"), new(forvet2, "Forvet")
        ]);
}
