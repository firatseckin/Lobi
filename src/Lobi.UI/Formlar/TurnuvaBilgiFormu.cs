using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace Lobi.UI.Formlar;

/// <summary>Var olan turnuvanın adını, başlangıç tarihini ve ödülünü düzenleme penceresi.</summary>
public class TurnuvaBilgiFormu : DuzenlemeFormu
{
    private readonly TurnuvaServisi _servis = new();
    private readonly int _turnuvaId;
    private readonly TextEdit _txtAd = new();
    private readonly DateEdit _dtBaslangic = new();
    private readonly SpinEdit _spnOdul = new();

    public TurnuvaBilgiFormu(Turnuva turnuva)
    {
        _turnuvaId = turnuva.Id;
        Text = $"Turnuva bilgileri: {turnuva.Ad}";
        ClientSize = LogicalToDeviceUnits(new Size(500, 290));

        _txtAd.Properties.MaxLength = 80;
        _spnOdul.Properties.IsFloatValue = false;
        _spnOdul.Properties.MinValue = 0;
        _spnOdul.Properties.MaxValue = 100_000_000;
        _spnOdul.Properties.Increment = 1000;
        _spnOdul.Properties.DisplayFormat.FormatType = FormatType.Numeric;
        _spnOdul.Properties.DisplayFormat.FormatString = Metinler.ParaBicimi;

        AlanEkle("Turnuva adı", _txtAd, nameof(Turnuva.Ad));
        AlanEkle("Başlangıç tarihi", _dtBaslangic);
        AlanEkle("Ödül havuzu", _spnOdul, nameof(Turnuva.OdulHavuzu));

        var not = new LabelControl
        {
            Text = "Format ve takımlar fikstüre göre belirlendiği için değiştirilemez. " +
                   "Başlangıç tarihi değişirse oynanmamış maçların tarihleri de kayar."
        };
        not.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        not.AutoSizeMode = LabelAutoSizeMode.Vertical;
        Yerlesim.Root.AddItem(string.Empty, not).TextVisible = false;

        _txtAd.Text = turnuva.Ad;
        _dtBaslangic.DateTime = turnuva.BaslangicTarihi;
        _spnOdul.Value = turnuva.OdulHavuzu;
    }

    protected override void Kaydet() =>
        _servis.BilgileriGuncelle(_turnuvaId, _txtAd.Text, _dtBaslangic.DateTime, _spnOdul.Value);
}
