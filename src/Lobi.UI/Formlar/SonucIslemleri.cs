using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.XtraEditors;

namespace Lobi.UI.Formlar;

/// <summary>Sonuç girme ve silme akışı; fikstür ve maçlar ekranı aynı akışı kullanır.</summary>
internal static class SonucIslemleri
{
    /// <summary>Sonuç penceresini açar; kaydedilirse ekranı yeniler, diğer ekranlara haber verir ve özeti gösterir.</summary>
    public static void SonucGir(Form sahip, int macId, Action yenile)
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
