using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Lobi.Business.YapayZeka;
using Lobi.Entities;

namespace Lobi.Business.Servisler;

/// <summary>AI'ın maç tahmini: skor (Takım 1 - Takım 2) ve gerekçesi.</summary>
public record Tahmin(int Skor1, int Skor2, string Gerekce);

/// <summary>
/// Maç öncesi AI tahmini. Karşılaştırma verilerini (endeks, form, istatistik, aralarındaki maçlar,
/// puan durumu) isteme koyar, yapay zekâdan belirli bir biçimde yanıt ister, yanıtı ayrıştırıp maça kaydeder.
/// Maç oynandıktan sonra tahminin tutup tutmadığı maçın üzerinden görülür.
/// </summary>
public partial class AiTahminServisi
{
    public static string SistemTalimati(Brans brans) =>
        $"Sen Lobi adlı turnuva uygulamasında maç öncesi analiz yapan bir {brans.KucukAd} yorumcususun. " +
        "Verilen istatistiklere bakarak maçın sonucunu tahmin eder ve kısa bir gerekçe yazarsın. Kurallar: " +
        "Takımlar ve oyuncular bu uygulamaya özgü kurgusal isimlerdir; gerçek dünyadaki takımlar ya da oyuncular hakkında bilgi kullanma. " +
        "Yalnızca verilen verilere dayan; verilmeyen istatistik uydurma. Lobi endeksi tek başına sonucu belirlemez, formu ve aralarındaki maçları da tart. " +
        "Skoru turnuvada görülen skor biçimine uygun ver. Eleme maçında beraberlik tahmin etme. " +
        "Yanıtı tam olarak şu üç satır biçiminde ver, başka hiçbir şey yazma, markdown kullanma:\n" +
        "KAZANAN: <kazanan takımın kısaltması ya da BERABERE>\n" +
        "SKOR: <birinci takımın skoru>-<ikinci takımın skoru>\n" +
        "GEREKÇE: <45-80 kelimelik Türkçe gerekçe, tek paragraf>";

    public const int GerekceSiniri = 1000;

    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    private readonly IYapayZekaServisi _yapayZeka;
    private readonly KarsilastirmaServisi _karsilastirma = new();
    private readonly MacServisi _macServisi = new();

    public AiTahminServisi(IYapayZekaServisi yapayZeka)
    {
        _yapayZeka = yapayZeka;
    }

    public string SaglayiciAdi => _yapayZeka.SaglayiciAdi;

    /// <summary>Tahmini üretir, ayrıştırır ve maça kaydeder.</summary>
    public async Task<Tahmin> TahminYapAsync(int macId, CancellationToken iptal = default)
    {
        var k = _karsilastirma.MacIcin(macId);
        if (k.Mac!.Durum != MacDurumu.Planlandi)
            throw new DogrulamaHatasi("Bu maç başladı; tahmin yalnızca henüz başlamamış maçlar için yapılır.");

        string yanit = await _yapayZeka
            .MetinUretAsync(SistemTalimati(k.Mac.Turnuva.Oyun.Brans), IstemOlustur(k), iptal).ConfigureAwait(false);
        var tahmin = Ayristir(yanit, k.Takim1.Takim.Kisaltma, k.Takim2.Takim.Kisaltma);
        if (!k.BeraberlikOlabilir && tahmin.Skor1 == tahmin.Skor2)
            throw new YapayZekaHatasi("Yapay zekâ eleme maçı için beraberlik tahmin etti. Lütfen tekrar deneyin.");

        _macServisi.TahminKaydet(macId, tahmin.Skor1, tahmin.Skor2, tahmin.Gerekce);
        return tahmin;
    }

    public string IstemOlustur(int macId) => IstemOlustur(_karsilastirma.MacIcin(macId));

    /// <summary>Yapay zekâya gönderilecek istem; raporda ve testlerde de kullanılır.</summary>
    public static string IstemOlustur(Karsilastirma k)
    {
        var mac = k.Mac ?? throw new InvalidOperationException("Tahmin istemi bir maç için oluşturulur.");
        var turnuva = mac.Turnuva;
        var istem = new StringBuilder();

        istem.AppendLine($"Turnuva: {turnuva.Ad} ({turnuva.FormatAdi}, {turnuva.Oyun.Ad})");
        istem.AppendLine($"Maç: {k.TurAdi}{(mac.Tarih is DateTime t ? ", " + t.ToString("d MMMM yyyy HH:mm", Turkce) : string.Empty)}");
        istem.AppendLine($"Birinci takım: {k.Takim1.Takim.Ad} ({k.Takim1.Takim.Kisaltma})");
        istem.AppendLine($"İkinci takım: {k.Takim2.Takim.Ad} ({k.Takim2.Takim.Kisaltma})");
        istem.AppendLine(k.BeraberlikOlabilir
            ? "Kural: lig maçı, beraberlik olabilir."
            : "Kural: eleme maçı, beraberlik olamaz; kazanan bir üst tura çıkar.");
        istem.AppendLine(k.OrnekSkorlar.Count > 0
            ? $"Skor biçimi için örnekler (kazanan önce): {string.Join(", ", k.OrnekSkorlar)}"
            : turnuva.Oyun.Brans.HaritaKullanir ? "Skor biçimi: seri skoru, örneğin 2-1."
            : "Skor biçimi: atılan gol sayısı, örneğin 2-1.");
        istem.AppendLine();

        TakimYaz(istem, k.Takim1);
        TakimYaz(istem, k.Takim2);

        if (k.AralarindakiMaclar.Count == 0)
        {
            istem.AppendLine("Aralarındaki maçlar: daha önce karşılaşmadılar.");
        }
        else
        {
            istem.AppendLine($"Aralarındaki maçlar ({k.Takim1.Takim.Kisaltma} gözünden):");
            foreach (var m in k.AralarindakiMaclar)
                istem.AppendLine($"- {m.TurnuvaAdi}, {m.TurAdi}: {k.Takim1.Takim.Kisaltma} {m.Skor} - {m.RakipSkor} {k.Takim2.Takim.Kisaltma}");
        }

        istem.AppendLine();
        istem.AppendLine($"Lobi endeksine göre kazanma olasılığı: {k.Takim1.Takim.Kisaltma} %{Math.Round(k.Takim1Olasiligi * 100)}, " +
                         $"{k.Takim2.Takim.Kisaltma} %{Math.Round(k.Takim2Olasiligi * 100)}");
        return istem.ToString();
    }

    private static void TakimYaz(StringBuilder istem, TakimOzeti o)
    {
        var ist = o.Istatistik;
        istem.AppendLine($"{o.Takim.Ad} ({o.Takim.Kisaltma}):");
        istem.AppendLine($"- Lobi endeksi (Elo): {o.Endeks}, oyundaki {o.OyundakiTakimSayisi} takım arasında {o.EndeksSirasi}.");
        istem.AppendLine(ist.Mac == 0
            ? "- Lobi turnuvalarında henüz maçı yok."
            : $"- Lobi turnuvalarında {ist.Mac} maç: {ist.Galibiyet} galibiyet, {ist.Beraberlik} beraberlik, {ist.Maglubiyet} mağlubiyet; skor toplamı {ist.Alinan}-{ist.Verilen}.");
        if (o.SonBesMac.Count > 0)
            istem.AppendLine($"- Son maçları (eskiden yeniye): {string.Join(" ", o.SonBesMac.Select(Harf))}");
        if (o.Puan is { } p)
            istem.AppendLine($"- Bu ligde: {p.Sira}. sırada, {p.Oynanan} maçta {p.Puan} puan, averaj {p.Averaj}.");
        istem.AppendLine($"- Kazandığı kupa: {o.SampiyonlukSayisi}");
        istem.AppendLine($"- Kadro: {string.Join(", ", o.Takim.Oyuncular.OrderBy(x => x.Id).Select(x => x.Nick))}");
        if (o.MvpLideri is { } mvp)
            istem.AppendLine($"- En çok MVP seçilen oyuncusu: {mvp.Oyuncu.Nick} ({mvp.MvpSayisi} kez)");
        istem.AppendLine();
    }

    private static string Harf(MacSonucu s) => s switch
    {
        MacSonucu.Galibiyet => "G",
        MacSonucu.Maglubiyet => "M",
        _ => "B"
    };

    /// <summary>
    /// Yanıttan skoru ve gerekçeyi çıkarır. Skor esastır; KAZANAN satırı yalnızca skorun hangi sırayla
    /// yazıldığını anlamak için kullanılır. Biçim bozuksa <see cref="YapayZekaHatasi"/> fırlatır.
    /// </summary>
    public static Tahmin Ayristir(string yanit, string kisaltma1, string kisaltma2)
    {
        string metin = yanit.Replace("**", string.Empty).Replace("`", string.Empty).Trim();

        var skor = SkorDeseni().Match(metin);
        if (!skor.Success)
            throw new YapayZekaHatasi("Yapay zekânın yanıtında skor bulunamadı. Lütfen tekrar deneyin.");

        int s1 = int.Parse(skor.Groups[1].Value, CultureInfo.InvariantCulture);
        int s2 = int.Parse(skor.Groups[2].Value, CultureInfo.InvariantCulture);
        if (s1 > 99 || s2 > 99)
            throw new YapayZekaHatasi("Yapay zekâ geçersiz bir skor verdi. Lütfen tekrar deneyin.");

        // Bazı modeller skoru "kazanan önce" yazar: KAZANAN satırı ikinci takımı gösteriyor ama skor tersse çevir.
        var kazanan = KazananDeseni().Match(metin);
        if (kazanan.Success && s1 != s2)
        {
            string k = kazanan.Groups[1].Value.Trim();
            bool ikinci = k.Equals(kisaltma2, StringComparison.OrdinalIgnoreCase) && !k.Equals(kisaltma1, StringComparison.OrdinalIgnoreCase);
            bool birinci = k.Equals(kisaltma1, StringComparison.OrdinalIgnoreCase) && !ikinci;
            if ((ikinci && s1 > s2) || (birinci && s2 > s1))
                (s1, s2) = (s2, s1);
        }

        var gerekce = GerekceDeseni().Match(metin);
        string aciklama = gerekce.Success ? gerekce.Groups[1].Value.Trim() : string.Empty;
        if (aciklama.Length == 0)
            throw new YapayZekaHatasi("Yapay zekânın yanıtında gerekçe bulunamadı. Lütfen tekrar deneyin.");

        return new Tahmin(s1, s2, AiTanitimServisi.SinirdaKes(aciklama, GerekceSiniri));
    }

    [GeneratedRegex(@"SKOR\s*:\s*(\d{1,3})\s*[-–—:]\s*(\d{1,3})", RegexOptions.IgnoreCase)]
    private static partial Regex SkorDeseni();

    [GeneratedRegex(@"KAZANAN\s*:\s*([^\r\n]+)", RegexOptions.IgnoreCase)]
    private static partial Regex KazananDeseni();

    [GeneratedRegex(@"GEREK[ÇC]E\s*:\s*(.+)", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex GerekceDeseni();
}
