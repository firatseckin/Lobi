namespace Lobi.Business;

/// <summary>Bağlantının yanında paylaşılan kısa hazır mesajlar; bağlantı sonlarına yeni satırda eklenir.</summary>
public static class HazirMesaj
{
    public static string Takip() => "Maçları, canlı skorları ve oylamaları buradan takip edin:";

    public static string Kayit(string turnuva) =>
        $"{turnuva} için takım kayıtları açık. Kaptan takımını buradan kursun, sonra oyuncularını çağırsın:";

    public static string Davet(string takim, string turnuva) =>
        $"{takim}, {turnuva} turnuvasına davetlisiniz. Kaptan buradan katılımı onaylasın:";
}
