using System.Globalization;
using System.Text;
using Lobi.Business.YapayZeka;
using Lobi.Entities;

namespace Lobi.Business.Servisler;

/// <summary>
/// Oyuncu profilindeki "AI ile tanıtım yaz" düğmesi: oyuncunun uygulamadaki bilgilerinden
/// (takım, rol, kariyer dönemleri, maç sayıları, MVP, kupalar) kısa bir biyografi önerisi yazdırır.
/// Öneri kaydedilmez; kullanıcı okuyup düzelttikten sonra kendisi kaydeder.
/// </summary>
public class AiTanitimServisi
{
    public static string SistemTalimati(Brans brans) =>
        $"Sen Lobi adlı turnuva uygulamasında {brans.KucukAd} oyuncularının tanıtım yazılarını yazan bir editörsün. " +
        "Sana verilen oyuncu bilgilerinden 45-75 kelimelik, Türkçe, akıcı bir tanıtım yazısı yazarsın. Kurallar: " +
        "Oyuncular, takımlar ve turnuvalar bu uygulamaya özgü kurgusal isimlerdir; gerçek dünyadaki kişiler, takımlar ya da başarılar hakkında bilgi ekleme. " +
        "Yalnızca verilen bilgileri kullan; yaş, memleket, gerçek ad, verilmeyen istatistik ya da kupa uydurma. " +
        "Takma adları ve takım adlarını aynen yaz. Üçüncü tekil şahısla yaz. " +
        "Başlık, madde işareti, emoji ve markdown kullanma; tek düz paragraf yaz.";

    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    private readonly IYapayZekaServisi _yapayZeka;
    private readonly ProfilServisi _profilServisi = new();

    public AiTanitimServisi(IYapayZekaServisi yapayZeka)
    {
        _yapayZeka = yapayZeka;
    }

    public string SaglayiciAdi => _yapayZeka.SaglayiciAdi;

    /// <summary>Tanıtım önerisini üretir; biyografi sınırını aşarsa son tam cümlede keser.</summary>
    public async Task<string> TanitimYazAsync(int oyuncuId, CancellationToken iptal = default)
    {
        var profil = _profilServisi.OyuncuProfili(oyuncuId);
        string metin = await _yapayZeka
            .MetinUretAsync(SistemTalimati(profil.Oyuncu.Takim.Oyun.Brans), IstemOlustur(profil), iptal).ConfigureAwait(false);
        return SinirdaKes(metin.Trim(), Oyuncu.BiyografiSiniri);
    }

    /// <summary>Yapay zekâya gönderilecek istem (testlerde ve raporda da kullanılır).</summary>
    public string IstemOlustur(int oyuncuId) => IstemOlustur(_profilServisi.OyuncuProfili(oyuncuId));

    private static string IstemOlustur(OyuncuProfili profil)
    {
        var o = profil.Oyuncu;
        var istem = new StringBuilder();

        istem.AppendLine($"Oyuncu: {o.Nick}");
        istem.AppendLine($"Oyun: {o.Takim.Oyun.Ad}");
        if (o.Rol is not null)
            istem.AppendLine($"Rol: {o.Rol}");
        istem.AppendLine($"Şu anki takımı: {o.Takim.Ad}");

        if (profil.Kariyer.Count > 1)
        {
            var donemler = profil.Kariyer.Reverse().Select(d =>
                $"{d.TakimAdi} ({Tarih(d.Baslangic, "?")} - {(d.Guncel ? "bugün" : Tarih(d.Bitis, "?"))})");
            istem.AppendLine($"Kariyeri (eskiden yeniye): {string.Join(", ", donemler)}");
        }
        else
        {
            var donem = profil.Kariyer[0];
            istem.AppendLine(donem.Baslangic is null
                ? $"Kariyeri: kayıtlara göre hep {donem.TakimAdi} takımında oynadı."
                : $"Kariyeri: {Tarih(donem.Baslangic, "?")} tarihinde {donem.TakimAdi} takımına katıldı.");
        }

        var ist = profil.Istatistik;
        istem.AppendLine(ist.Mac == 0
            ? "Lobi turnuvalarında henüz maçı yok."
            : $"Lobi turnuvalarındaki maçları: {ist.Mac} maç, {ist.Galibiyet} galibiyet, {ist.Beraberlik} beraberlik, {ist.Maglubiyet} mağlubiyet.");
        istem.AppendLine($"Maçın oyuncusu (MVP) seçilme sayısı: {profil.MvpSayisi}");
        istem.AppendLine(profil.Kupalar.Count == 0
            ? "Kazandığı kupa yok."
            : $"Kazandığı kupalar: {string.Join(", ", profil.Kupalar)}");

        var takimArkadaslari = o.Takim.Oyuncular?.Where(x => x.Id != o.Id).Select(x => x.Nick).ToList();
        if (takimArkadaslari is { Count: > 0 })
            istem.AppendLine($"Takım arkadaşları: {string.Join(", ", takimArkadaslari)}");

        if (o.Biyografi is not null)
            istem.AppendLine($"Mevcut tanıtım yazısı (geliştirebilirsin): {o.Biyografi}");

        return istem.ToString();
    }

    private static string Tarih(DateTime? tarih, string bos) => tarih?.ToString("MMMM yyyy", Turkce) ?? bos;

    /// <summary>Metin sınırı aşıyorsa sınırdan önceki son cümle sonunda keser.</summary>
    public static string SinirdaKes(string metin, int sinir)
    {
        if (metin.Length <= sinir)
            return metin;

        int son = metin.LastIndexOfAny(new[] { '.', '!', '?' }, sinir - 1);
        return son > sinir / 2 ? metin[..(son + 1)] : metin[..(sinir - 1)].TrimEnd() + "…";
    }
}
