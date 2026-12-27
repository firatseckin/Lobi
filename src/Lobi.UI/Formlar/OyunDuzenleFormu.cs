using System.Globalization;
using Lobi.Business.Servisler;
using Lobi.Entities;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Lobi.UI.Formlar;

/// <summary>Oyun ekleme / düzenleme penceresi.</summary>
public class OyunDuzenleFormu : DuzenlemeFormu
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    private readonly OyunServisi _servis = new();
    private readonly Oyun? _oyun;
    private readonly TextEdit _txtAd = new();
    private readonly TextEdit _txtKisaltma = new();
    private readonly SpinEdit _spnOyuncu = new();
    private readonly RadioGroup _rgBrans = new();

    public OyunDuzenleFormu(Oyun? oyun)
    {
        _oyun = oyun;
        Text = oyun is null ? "Yeni oyun" : $"Oyunu düzenle: {oyun.Ad}";
        ClientSize = LogicalToDeviceUnits(new Size(480, 232));

        _txtAd.Properties.MaxLength = 50;
        _txtKisaltma.Properties.MaxLength = 10;
        _spnOyuncu.Properties.IsFloatValue = false;
        _spnOyuncu.Properties.MinValue = 1;
        _spnOyuncu.Properties.MaxValue = 10;

        AlanEkle("Oyun adı", _txtAd, nameof(Oyun.Ad));
        AlanEkle("Kısaltma", _txtKisaltma, nameof(Oyun.Kisaltma));
        AlanEkle("Takım başına oyuncu", _spnOyuncu, nameof(Oyun.TakimBasinaOyuncu));

        // Branş skorun ne sayıldığını belirler: e-sporda harita, saha sporunda gol.
        foreach (var tur in Enum.GetValues<BransTuru>())
        {
            var brans = Brans.Getir(tur);
            _rgBrans.Properties.Items.Add(new RadioGroupItem(tur, $"{brans.Ad} ({brans.SkorBirimi.ToLower(Turkce)})"));
        }
        _rgBrans.Properties.Columns = 2;
        AlanEkle("Branş", _rgBrans, nameof(Oyun.BransTuru));
        _rgBrans.EditValue = oyun?.BransTuru ?? BransTuru.Espor;

        _txtAd.Text = oyun?.Ad ?? string.Empty;
        _txtKisaltma.Text = oyun?.Kisaltma ?? string.Empty;
        _spnOyuncu.Value = oyun?.TakimBasinaOyuncu ?? 5;
    }

    protected override void Kaydet()
    {
        var oyun = _oyun ?? new Oyun();
        oyun.Ad = _txtAd.Text;
        oyun.Kisaltma = _txtKisaltma.Text;
        oyun.TakimBasinaOyuncu = (int)_spnOyuncu.Value;
        oyun.BransTuru = (BransTuru)_rgBrans.EditValue;
        _servis.Kaydet(oyun);
    }
}
