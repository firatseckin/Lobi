using System.Diagnostics;
using Lobi.Business.YapayZeka;
using Lobi.Entities;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Lobi.UI.Formlar;

/// <summary>Gemini API anahtarı ve model seçimi penceresi.</summary>
public class YapayZekaAyarFormu : DuzenlemeFormu
{
    private const string AnahtarAdresi = "https://aistudio.google.com/apikey";

    private readonly YapayZekaAyarlari _ayarlar = YapayZekaAyarlari.Yukle();
    private readonly TextEdit _txtAnahtar = new();
    private readonly ComboBoxEdit _cmbModel = new();
    private readonly CheckEdit _chkGoster = new() { Text = "Anahtarı göster" };

    public YapayZekaAyarFormu()
    {
        Text = "AI Spiker ayarları";
        ClientSize = LogicalToDeviceUnits(new Size(540, 330));

        _txtAnahtar.Properties.UseSystemPasswordChar = true;
        _txtAnahtar.Properties.NullValuePrompt = "Google AI Studio'dan aldığınız anahtar";
        _txtAnahtar.Text = _ayarlar.ApiAnahtari ?? string.Empty;
        _chkGoster.CheckedChanged += (_, _) => _txtAnahtar.Properties.UseSystemPasswordChar = !_chkGoster.Checked;

        _cmbModel.Properties.Items.AddRange(YapayZekaAyarlari.OnerilenModeller.ToArray());
        _cmbModel.Properties.TextEditStyle = TextEditStyles.Standard; // listede olmayan bir model adı da yazılabilir
        _cmbModel.Text = _ayarlar.Model;

        AlanEkle("Gemini API anahtarı", _txtAnahtar, nameof(YapayZekaAyarlari.ApiAnahtari));
        AlanEkle(" ", _chkGoster).TextVisible = false;
        AlanEkle("Model", _cmbModel, nameof(YapayZekaAyarlari.Model));

        var baglanti = new HyperlinkLabelControl
        {
            Text = $"Ücretsiz anahtar almak için: <href={AnahtarAdresi}>aistudio.google.com/apikey</href>"
        };
        baglanti.HyperlinkClick += (_, e) =>
            Process.Start(new ProcessStartInfo(e.Link) { UseShellExecute = true });
        Yerlesim.Root.AddItem(string.Empty, baglanti).TextVisible = false;

        var not = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Text = "Anahtar yalnızca bu bilgisayarda, kullanıcı klasörünüzde saklanır " +
                   $"({YapayZekaAyarlari.VarsayilanDosyaYolu}). Proje klasörüne ve GitHub'a girmez. " +
                   "Bir model kota hatası verirse listeden başka bir model seçebilirsiniz."
        };
        not.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        Yerlesim.Root.AddItem(string.Empty, not).TextVisible = false;
    }

    protected override void Kaydet()
    {
        if (string.IsNullOrWhiteSpace(_txtAnahtar.Text))
            throw new DogrulamaHatasi("API anahtarını girin.", nameof(YapayZekaAyarlari.ApiAnahtari));
        if (string.IsNullOrWhiteSpace(_cmbModel.Text))
            throw new DogrulamaHatasi("Bir model seçin.", nameof(YapayZekaAyarlari.Model));

        _ayarlar.ApiAnahtari = _txtAnahtar.Text;
        _ayarlar.Model = _cmbModel.Text;
        _ayarlar.Kaydet();
    }
}
