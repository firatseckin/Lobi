namespace Lobi.Web;

/// <summary>
/// POST istekleri için bir saniyelik kayan pencere. Aynı cihaz (X-Cihaz, yoksa adres) saniyede en fazla
/// <see cref="CihazSiniri"/> istek gönderebilir; cihaz kimliğini istemci seçtiği için aynı adresten de
/// toplamda en fazla <see cref="AdresSiniri"/> istek kabul edilir. Reddedilen istek sayılmaz.
/// Bir sınıftaki telefonlar tek dış adresi paylaşır: geçerli hakem anahtarıyla gelen istek adres tavanına
/// girmez, gol girişi taraftar tepkilerine takılmaz. Onun tavanı anahtarın kendisidir (<see cref="HakemSiniri"/>).
/// </summary>
public sealed class HizSiniri(TimeProvider saat)
{
    public const int CihazSiniri = 5;
    public const int AdresSiniri = 100;
    public const int HakemSiniri = 10;

    private readonly KayanSayac _sayac = new(saat, TimeSpan.FromSeconds(1));
    private readonly object _kilit = new();

    /// <summary>
    /// İstek sınırın altındaysa sayar ve true döner. <paramref name="hakemAnahtari"/> geçerli bir hakem
    /// anahtarıysa istek adresin değil o anahtarın sayacına yazılır.
    /// </summary>
    public bool IzinVer(string? cihaz, string adres, string? hakemAnahtari = null)
    {
        var (tavanAdi, tavan) = hakemAnahtari is null ? ("a:" + adres, AdresSiniri) : ("h:" + hakemAnahtari, HakemSiniri);
        cihaz = cihaz?.Trim();
        var cihazAdi = string.IsNullOrEmpty(cihaz) ? "i:" + adres : "c:" + KayanSayac.Kisalt(cihaz);

        lock (_kilit)
        {
            // Tavan önce: dolmuşsa uydurma cihaz kimlikleri bellekte yer açmaz.
            if (_sayac.Say(tavanAdi) >= tavan || _sayac.Say(cihazAdi) >= CihazSiniri)
                return false;

            _sayac.Ekle(tavanAdi);
            _sayac.Ekle(cihazAdi);
            return true;
        }
    }
}

/// <summary>
/// Bir telefonun dakikada gönderebileceği takım başvurusu. Yalnızca kabul edilen başvurular sayılır; adı
/// alınmış diye reddedilen kaptan hakkını kaybetmez. Aynı adresteki başka telefonlar etkilenmez.
/// </summary>
public sealed class BasvuruSiniri(TimeProvider saat)
{
    public const int DakikadaEnFazla = 3;

    private readonly KayanSayac _sayac = new(saat, TimeSpan.FromMinutes(1));
    private readonly object _kilit = new();

    /// <summary>Yer varsa ayırır; başvuru kaydedilemezse <see cref="GeriVer"/> çağrılmalıdır.</summary>
    public bool YerAyir(string cihaz)
    {
        cihaz = KayanSayac.Kisalt(cihaz.Trim());
        lock (_kilit)
        {
            if (_sayac.Say(cihaz) >= DakikadaEnFazla)
                return false;
            _sayac.Ekle(cihaz);
            return true;
        }
    }

    public void GeriVer(string cihaz)
    {
        lock (_kilit)
            _sayac.SonunuSil(KayanSayac.Kisalt(cihaz.Trim()));
    }
}

/// <summary>Ada göre, son <paramref name="pencere"/> içindeki olayları sayar. Kilitlemek çağırana aittir.</summary>
internal sealed class KayanSayac(TimeProvider saat, TimeSpan pencere)
{
    private const int SupurmeEsigi = 500;
    private const int KimlikSiniri = 64;

    private readonly Dictionary<string, List<long>> _olaylar = new();

    /// <summary>İstemcinin seçtiği kimlik bellekte bundan uzun yer tutmaz.</summary>
    public static string Kisalt(string kimlik) => kimlik[..Math.Min(kimlik.Length, KimlikSiniri)];

    public int Say(string ad)
    {
        if (!_olaylar.TryGetValue(ad, out var anlar))
            return 0;
        Eskit(anlar);
        return anlar.Count;
    }

    public void Ekle(string ad)
    {
        if (_olaylar.Count > SupurmeEsigi)
            Supur();
        if (!_olaylar.TryGetValue(ad, out var anlar))
            _olaylar[ad] = anlar = new List<long>();
        anlar.Add(saat.GetTimestamp());
    }

    public void SonunuSil(string ad)
    {
        if (_olaylar.TryGetValue(ad, out var anlar) && anlar.Count > 0)
            anlar.RemoveAt(anlar.Count - 1);
    }

    private void Eskit(List<long> anlar) => anlar.RemoveAll(an => saat.GetElapsedTime(an) >= pencere);

    private void Supur()
    {
        foreach (var (ad, anlar) in _olaylar)
        {
            Eskit(anlar);
            if (anlar.Count == 0)
                _olaylar.Remove(ad);
        }
    }
}
