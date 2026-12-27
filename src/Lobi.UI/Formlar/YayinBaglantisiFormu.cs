using DevExpress.Utils;
using DevExpress.XtraEditors;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>Maçın yayın adresini (YouTube, Twitch...) girme penceresi; takip sayfasında "Yayını izle" olarak görünür.</summary>
public class YayinBaglantisiFormu : DuzenlemeFormu
{
    private readonly MacServisi _servis = new();
    private readonly int _macId;
    private readonly TextEdit _txtAdres = new();

    private YayinBaglantisiFormu(Mac mac)
    {
        _macId = mac.Id;
        Text = "Yayın bağlantısı";
        ClientSize = LogicalToDeviceUnits(new Size(520, 200));

        _txtAdres.Properties.NullValuePrompt = "https://";
        _txtAdres.Properties.MaxLength = Mac.YayinBaglantisiSiniri;
        _txtAdres.Text = mac.YayinBaglantisi ?? string.Empty;
        AlanEkle("Yayın adresi", _txtAdres, nameof(Mac.YayinBaglantisi));

        var not = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Text = $"{mac.Takim1.Ad} - {mac.Takim2.Ad} maçını telefondan izleyenler bu adresi \"Yayını izle\" düğmesiyle açar. Kaldırmak için alanı boş bırak."
        };
        not.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        Yerlesim.Root.AddItem(string.Empty, not).TextVisible = false;
    }

    /// <summary>Pencereyi açar; kaydedilirse çağıran ekranı yeniler, ötekilere haber verir.</summary>
    public static void Goster(Form sahip, int macId, Action yenile)
    {
        var mac = new MacServisi().Getir(macId)
            ?? throw new DogrulamaHatasi("Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.");
        using var form = new YayinBaglantisiFormu(mac);
        if (form.ShowDialog(sahip) != DialogResult.OK)
            return;

        yenile();
        VeriOlaylari.Bildir(sahip);
    }

    protected override void Kaydet() => _servis.YayinBaglantisiKaydet(_macId, _txtAdres.Text);
}
