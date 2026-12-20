using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace Lobi.UI.Formlar;

/// <summary>Bir maçın skorunu girme / düzeltme penceresi.</summary>
public class SonucFormu : DuzenlemeFormu
{
    private readonly MacServisi _servis = new();
    private readonly int _macId;
    private readonly SpinEdit _spnSkor1 = new();
    private readonly SpinEdit _spnSkor2 = new();

    public SonucFormu(Mac mac)
    {
        _macId = mac.Id;
        Text = mac.Durum == MacDurumu.Oynandi ? "Sonucu düzelt" : "Sonuç gir";
        ClientSize = new Size(470, 280);

        var baslik = new LabelControl
        {
            AllowHtmlString = true,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Text = $"<b>{mac.Turnuva.Ad}</b>  •  {mac.Turnuva.TurAdi(mac.Tur)}"
        };
        baslik.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        Yerlesim.Root.AddItem(string.Empty, baslik).TextVisible = false;

        foreach (var skor in new[] { _spnSkor1, _spnSkor2 })
        {
            skor.Properties.IsFloatValue = false;
            skor.Properties.MinValue = 0;
            skor.Properties.MaxValue = 99;
        }

        AlanEkle(mac.Takim1.Ad, _spnSkor1);
        AlanEkle(mac.Takim2.Ad, _spnSkor2);

        if (mac.Durum == MacDurumu.Oynandi)
        {
            _spnSkor1.Value = mac.Skor1 ?? 0;
            _spnSkor2.Value = mac.Skor2 ?? 0;
        }

        string kural = mac.Turnuva switch
        {
            LigTurnuvasi lig => $"Galibiyet {lig.GalibiyetPuani}, beraberlik {lig.BeraberlikPuani} puan.",
            ElemeTurnuvasi => "Eleme maçında beraberlik olmaz; kazanan bir sonraki tura çıkar.",
            _ => string.Empty
        };
        var not = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Text = "Skor olarak seride kazanılan harita sayısını (örn. 2 - 1) ya da tek haritada raunt sayısını girin. " + kural
        };
        not.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        Yerlesim.Root.AddItem(string.Empty, not).TextVisible = false;

        Shown += (_, _) => _spnSkor1.SelectAll();
    }

    /// <summary>Kaydedince servisin döndürdüğü özet: yeni tur açıldı mı, turnuva bitti mi.</summary>
    public SonucOzeti? Ozet { get; private set; }

    protected override void Kaydet() =>
        Ozet = _servis.SonucGir(_macId, (int)_spnSkor1.Value, (int)_spnSkor2.Value);
}
