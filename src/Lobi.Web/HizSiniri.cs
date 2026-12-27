namespace Lobi.Web;

/// <summary>
/// POST istekleri için bir saniyelik kayan pencere. Aynı cihaz (X-Cihaz, yoksa adres) saniyede en fazla
/// <see cref="CihazSiniri"/> istek gönderebilir; cihaz kimliğini istemci seçtiği için aynı adresten de
/// toplamda en fazla <see cref="AdresSiniri"/> istek kabul edilir. Reddedilen istek sayılmaz.
/// Bir sınıftaki telefonlar tek dış adresi paylaşır: geçerli hakem anahtarıyla gelen istek adres tavanına
/// girmez, gol girişi taraftar tepkilerine takılmaz.
/// </summary>
public sealed class HizSiniri(TimeProvider saat)
{
    public const int CihazSiniri = 5;
    public const int AdresSiniri = 100;

    private const int SupurmeEsigi = 500;
    private const int KimlikSiniri = 64;
    private static readonly TimeSpan Pencere = TimeSpan.FromSeconds(1);

    private readonly Dictionary<string, Queue<long>> _istekler = new();
    private readonly object _kilit = new();

    /// <summary>
    /// İstek sınırın altındaysa sayar ve true döner. <paramref name="adresTavani"/> false ise yalnızca cihaz
    /// sınırı uygulanır ve istek adresin sayacına yazılmaz.
    /// </summary>
    public bool IzinVer(string? cihaz, string adres, bool adresTavani = true)
    {
        cihaz = cihaz?.Trim();
        var cihazAnahtari = string.IsNullOrEmpty(cihaz)
            ? "i:" + adres
            : "c:" + cihaz[..Math.Min(cihaz.Length, KimlikSiniri)];

        lock (_kilit)
        {
            if (_istekler.Count > SupurmeEsigi)
                Supur();

            // Adres tavanı önce: dolmuşsa uydurma cihaz kimlikleri bellekte yer açmaz.
            var adresinki = adresTavani ? Sayac("a:" + adres) : null;
            if (adresinki?.Count >= AdresSiniri)
                return false;
            var cihazinki = Sayac(cihazAnahtari);
            if (cihazinki.Count >= CihazSiniri)
                return false;

            long simdi = saat.GetTimestamp();
            adresinki?.Enqueue(simdi);
            cihazinki.Enqueue(simdi);
            return true;
        }
    }

    private Queue<long> Sayac(string anahtar)
    {
        if (!_istekler.TryGetValue(anahtar, out var zamanlar))
            _istekler[anahtar] = zamanlar = new Queue<long>();
        Eskit(zamanlar);
        return zamanlar;
    }

    private void Eskit(Queue<long> zamanlar)
    {
        while (zamanlar.TryPeek(out var an) && saat.GetElapsedTime(an) >= Pencere)
            zamanlar.Dequeue();
    }

    private void Supur()
    {
        foreach (var (anahtar, zamanlar) in _istekler)
        {
            Eskit(zamanlar);
            if (zamanlar.Count == 0)
                _istekler.Remove(anahtar);
        }
    }
}
