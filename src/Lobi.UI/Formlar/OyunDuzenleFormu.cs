using Lobi.Business.Servisler;
using Lobi.Entities;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace Lobi.UI.Formlar;

/// <summary>Oyun ekleme / düzenleme penceresi.</summary>
public class OyunDuzenleFormu : DuzenlemeFormu
{
    private readonly OyunServisi _servis = new();
    private readonly Oyun? _oyun;
    private readonly TextEdit _txtAd = new();
    private readonly TextEdit _txtKisaltma = new();
    private readonly SpinEdit _spnOyuncu = new();

    public OyunDuzenleFormu(Oyun? oyun)
    {
        _oyun = oyun;
        Text = oyun is null ? "Yeni oyun" : $"Oyunu düzenle: {oyun.Ad}";

        _txtAd.Properties.MaxLength = 50;
        _txtKisaltma.Properties.MaxLength = 10;
        _spnOyuncu.Properties.IsFloatValue = false;
        _spnOyuncu.Properties.MinValue = 1;
        _spnOyuncu.Properties.MaxValue = 10;

        AlanEkle("Oyun adı", _txtAd, nameof(Oyun.Ad));
        AlanEkle("Kısaltma", _txtKisaltma, nameof(Oyun.Kisaltma));
        AlanEkle("Takım başına oyuncu", _spnOyuncu, nameof(Oyun.TakimBasinaOyuncu));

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
        _servis.Kaydet(oyun);
    }
}
