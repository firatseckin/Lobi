namespace Lobi.Entities;

/// <summary>Lig puan tablosunun bir satırı. Veritabanında tutulmaz, maçlardan hesaplanır.</summary>
public class PuanSatiri
{
    public PuanSatiri(Takim takim)
    {
        Takim = takim;
    }

    public Takim Takim { get; }

    public string TakimAdi => Takim.Ad;

    public int Sira { get; set; }

    public int Oynanan { get; private set; }

    public int Galibiyet { get; private set; }

    public int Beraberlik { get; private set; }

    public int Maglubiyet { get; private set; }

    /// <summary>Takımın attığı (LoL/Valorant/CS2'de kazandığı harita veya raunt).</summary>
    public int Atilan { get; private set; }

    public int Yenilen { get; private set; }

    public int Averaj => Atilan - Yenilen;

    public int Puan { get; private set; }

    internal void MacEkle(int atilan, int yenilen)
    {
        Oynanan++;
        Atilan += atilan;
        Yenilen += yenilen;

        if (atilan > yenilen)
            Galibiyet++;
        else if (atilan == yenilen)
            Beraberlik++;
        else
            Maglubiyet++;
    }

    internal void PuanHesapla(int galibiyetPuani, int beraberlikPuani) =>
        Puan = Galibiyet * galibiyetPuani + Beraberlik * beraberlikPuani;
}
