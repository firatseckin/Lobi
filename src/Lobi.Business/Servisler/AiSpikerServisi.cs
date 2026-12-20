using System.Globalization;
using System.Text;
using Lobi.Business.YapayZeka;
using Lobi.DataAccess;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>
/// AI Spiker: oynanmış bir maçın bilgilerinden (takımlar, kadrolar, skor, tur, turnuva durumu)
/// bir istem hazırlar, yapay zekâya Türkçe maç özeti yazdırır ve özeti maça kaydeder.
/// </summary>
public class AiSpikerServisi
{
    public const string SistemTalimati =
        "Sen Lobi adlı e-spor turnuva uygulamasının AI Spiker'ısın: Türkçe konuşan, enerjik ama abartısız bir e-spor spikeri. " +
        "Sana verilen maç bilgisinden 90-130 kelimelik bir maç özeti yazarsın. Kurallar: " +
        "Yalnızca verilen bilgileri kullan; verilmeyen istatistik, dakika, öldürme sayısı, harita ya da karakter adı uydurma. " +
        "Skoru ve takım adlarını aynen yaz, oyuncu takma adlarını değiştirme. " +
        "Başlık, madde işareti, emoji ve markdown kullanma; tek ya da iki düz paragraf yaz. " +
        "Son cümlede bu sonucun turnuvadaki anlamını (puan durumu, sonraki tur ya da şampiyonluk) söyle.";

    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    private readonly IYapayZekaServisi _yapayZeka;
    private readonly MacServisi _macServisi = new();

    public AiSpikerServisi(IYapayZekaServisi yapayZeka)
    {
        _yapayZeka = yapayZeka;
    }

    public string SaglayiciAdi => _yapayZeka.SaglayiciAdi;

    /// <summary>Maçın özetini üretir, maça kaydeder ve döndürür.</summary>
    public async Task<string> OzetUretAsync(int macId, CancellationToken iptal = default)
    {
        string istem = IstemOlustur(macId);
        string ozet = await _yapayZeka.MetinUretAsync(SistemTalimati, istem, iptal).ConfigureAwait(false);
        _macServisi.AiOzetiKaydet(macId, ozet);
        return ozet.Trim();
    }

    /// <summary>Yapay zekâya gönderilecek istemi maç bilgilerinden hazırlar (rapor ve testler için de kullanılır).</summary>
    public string IstemOlustur(int macId)
    {
        using var db = new LobiContext();
        int turnuvaId = db.Maclar.Where(m => m.Id == macId).Select(m => (int?)m.TurnuvaId).FirstOrDefault()
            ?? throw new DogrulamaHatasi("Maç bulunamadı; turnuvası silinmiş olabilir.");

        var turnuva = db.Turnuvalar
            .Include(t => t.Oyun)
            .Include(t => t.Katilimcilar).ThenInclude(k => k.Takim).ThenInclude(t => t.Oyuncular)
            .Include(t => t.Maclar)
            .AsSplitQuery()
            .AsNoTrackingWithIdentityResolution()
            .First(t => t.Id == turnuvaId);

        var mac = turnuva.Maclar.First(m => m.Id == macId);
        if (mac.Durum != MacDurumu.Oynandi)
            throw new DogrulamaHatasi("Özet yazdırmak için önce maçın sonucunu girin.");

        var takim1 = turnuva.Katilimcilar.First(k => k.TakimId == mac.Takim1Id).Takim;
        var takim2 = turnuva.Katilimcilar.First(k => k.TakimId == mac.Takim2Id).Takim;

        var istem = new StringBuilder();
        istem.AppendLine($"Oyun: {turnuva.Oyun.Ad}");
        string odul = turnuva.OdulHavuzu > 0 ? $", ödül havuzu {turnuva.OdulHavuzu.ToString("#,##0", Turkce)} TL" : string.Empty;
        istem.AppendLine($"Turnuva: {turnuva.Ad} ({turnuva.FormatAdi}, {turnuva.Katilimcilar.Count} takım{odul})");
        istem.AppendLine($"Tur: {turnuva.TurAdi(mac.Tur)}");
        istem.AppendLine($"Maç: {takim1.Ad} {mac.Skor1} - {mac.Skor2} {takim2.Ad}");
        istem.AppendLine(mac.Skor1 == mac.Skor2
            ? "Maç berabere bitti."
            : $"Kazanan: {(mac.Skor1 > mac.Skor2 ? takim1.Ad : takim2.Ad)}");
        istem.AppendLine("Skor, seride kazanılan harita sayısı ya da tek haritadaki raunt sayısıdır.");
        istem.AppendLine($"{takim1.Ad} kadrosu: {Kadro(takim1)}");
        istem.AppendLine($"{takim2.Ad} kadrosu: {Kadro(takim2)}");
        istem.AppendLine($"Turnuvadaki anlamı: {TurnuvadakiAnlami(turnuva, mac, takim1, takim2)}");
        return istem.ToString();
    }

    private static string Kadro(Takim takim) =>
        takim.Oyuncular.Count == 0
            ? "bilinmiyor"
            : string.Join(", ", takim.Oyuncular.OrderBy(o => o.Id).Select(o => o.Rol is null ? o.Nick : $"{o.Nick} ({o.Rol})"));

    private static string TurnuvadakiAnlami(Turnuva turnuva, Mac mac, Takim takim1, Takim takim2)
    {
        switch (turnuva)
        {
            case LigTurnuvasi lig:
            {
                var tablo = lig.PuanDurumuHesapla(lig.Katilimcilar.Select(k => k.Takim), lig.Maclar);
                int oynanan = lig.Maclar.Count(m => m.Durum == MacDurumu.Oynandi);
                var gosterilecek = tablo.Take(4)
                    .Concat(tablo.Where(s => s.Takim.Id == takim1.Id || s.Takim.Id == takim2.Id))
                    .DistinctBy(s => s.Takim.Id)
                    .OrderBy(s => s.Sira);
                string satirlar = string.Join("; ", gosterilecek.Select(s => $"{s.Sira}. {s.TakimAdi} {s.Puan} puan ({s.Oynanan} maç)"));
                string durum = oynanan == lig.Maclar.Count
                    ? $"Bu ligin son maçıydı; lig {tablo[0].TakimAdi} şampiyonluğuyla bitti."
                    : $"Ligde {lig.Maclar.Count} maçın {oynanan} tanesi oynandı.";
                return $"{durum} Bu maçtan sonra puan durumu: {satirlar}.";
            }

            case ElemeTurnuvasi eleme:
            {
                var kazanan = mac.Skor1 > mac.Skor2 ? takim1 : takim2;
                var kaybeden = kazanan == takim1 ? takim2 : takim1;
                bool final = ElemeTurnuvasi.TurAdiniBul(mac.Tur, eleme.Katilimcilar.Count) == "Final";
                return final
                    ? $"Bu maç finaldi; {kazanan.Ad} turnuvanın şampiyonu oldu, {kaybeden.Ad} ikinci oldu."
                    : $"Eleme usulü: {kazanan.Ad} {eleme.TurAdi(mac.Tur + 1)} turuna yükseldi, {kaybeden.Ad} turnuvaya veda etti.";
            }

            default:
                return "Turnuva devam ediyor.";
        }
    }
}
