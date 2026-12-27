using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.XtraEditors;

namespace Lobi.UI.Formlar;

/// <summary>Canlı başlatma, sonuç girme ve silme akışı; fikstür, maçlar ekranı ve canlı panel aynı akışı kullanır.</summary>
internal static class SonucIslemleri
{
    /// <summary>
    /// Maçın sonucunu girdirir. Canlı maçta boş bir form yerine canlı panel açılır: skor oradaki olaylardan gelir
    /// ve maç oradan bitirilir.
    /// </summary>
    public static void SonucGir(Form sahip, int macId, Action yenile)
    {
        if (new CanliMacServisi().Durum(macId).Durum == MacDurumu.Canli)
            CanliMacFormu.Ac(sahip.ParentForm, macId);
        else
            SonucPenceresi(sahip, macId, yenile);
    }

    /// <summary>Başlamamış maçı canlıya alıp panelini açar; başlamış maçın yalnızca panelini açar.</summary>
    public static void CanliAc(Form sahip, int macId, Action yenile)
    {
        var servis = new CanliMacServisi();
        if (servis.Durum(macId).Durum == MacDurumu.Planlandi)
        {
            servis.CanliBaslat(macId);
            yenile();
            VeriOlaylari.Bildir(sahip);
        }

        CanliMacFormu.Ac(sahip.ParentForm, macId);
    }

    /// <summary>
    /// Sonuç penceresini açar (canlı maçta o anki skorla dolu gelir); kaydedilirse ekranı yeniler, diğer
    /// ekranlara haber verir ve özeti gösterir.
    /// </summary>
    public static void SonucPenceresi(Form sahip, int macId, Action yenile)
    {
        var mac = new MacServisi().Getir(macId)
            ?? throw new DogrulamaHatasi("Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.");

        using var form = new SonucFormu(mac);
        if (form.ShowDialog(sahip) != DialogResult.OK)
            return;

        yenile();
        VeriOlaylari.Bildir(sahip);

        if (form.Ozet is { TurnuvaBitti: true } bitti)
        {
            XtraMessageBox.Show(sahip, $"{mac.Turnuva.Ad} tamamlandı.\n\nŞampiyon: {bitti.Sampiyon}", "Turnuva bitti",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else if (form.Ozet is { YeniTurOlustu: true } yeni)
        {
            XtraMessageBox.Show(sahip, $"Tur tamamlandı. {yeni.YeniTurAdi} eşleşmeleri fikstüre eklendi.", "Yeni tur",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    public static void SonucuSil(Form sahip, int macId, string macAdi, bool elemeMi, Action yenile)
    {
        string ek = elemeMi ? "\nSonraki turun eşleşmeleri de kaldırılır." : string.Empty;
        if (XtraMessageBox.Show(sahip, $"{macAdi} maçının sonucu silinecek.{ek}\n\nEmin misiniz?", "Onay",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        new MacServisi().SonucuSil(macId);
        yenile();
        VeriOlaylari.Bildir(sahip);
    }
}
