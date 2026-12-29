using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraLayout;
using DevExpress.XtraLayout.Utils;

namespace Lobi.UI.Formlar;

/// <summary>Takım ekleme / düzenleme penceresi: rozet önizlemesi ve isteğe bağlı logo yükleme.</summary>
public class TakimDuzenleFormu : DuzenlemeFormu
{
    private readonly TakimServisi _servis = new();
    private readonly Takim? _takim;
    private readonly LookUpEdit _lkpOyun = new();
    private readonly TextEdit _txtAd = new();
    private readonly TextEdit _txtKisaltma = new();
    private readonly ColorPickEdit _clrRenk = new();
    private readonly PictureEdit _picRozet = new();
    private readonly PictureEdit _picLogo = new();

    public TakimDuzenleFormu(Takim? takim)
    {
        _takim = takim;
        Text = takim is null ? "Yeni takım" : $"Takımı düzenle: {takim.Ad}";
        ClientSize = LogicalToDeviceUnits(new Size(520, 400));

        _lkpOyun.Properties.DataSource = new OyunServisi().Listele();
        _lkpOyun.Properties.DisplayMember = nameof(Oyun.Ad);
        _lkpOyun.Properties.ValueMember = nameof(Oyun.Id);
        _lkpOyun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Oyun.Ad), "Oyun"));
        _lkpOyun.Properties.ShowHeader = false;
        _lkpOyun.Properties.NullText = "Oyun seçin";

        _txtAd.Properties.MaxLength = 50;
        _txtKisaltma.Properties.MaxLength = 5;
        _txtKisaltma.Properties.CharacterCasing = CharacterCasing.Upper;

        _picRozet.Properties.ReadOnly = true;
        _picRozet.Properties.ShowMenu = false;
        _picRozet.Properties.SizeMode = PictureSizeMode.Zoom;

        _picLogo.Properties.SizeMode = PictureSizeMode.Zoom;
        _picLogo.Properties.NullText = "Logo yüklemek için sağ tıklayın";

        AlanEkle("Oyun", _lkpOyun, nameof(Takim.OyunId));
        AlanEkle("Takım adı", _txtAd, nameof(Takim.Ad));
        AlanEkle("Kısaltma", _txtKisaltma, nameof(Takim.Kisaltma));
        AlanEkle("Rozet rengi", _clrRenk, nameof(Takim.RozetRengi));

        var rozetOgesi = AlanEkle("Rozet", _picRozet);
        var logoOgesi = AlanEkle("Logo (isteğe bağlı)", _picLogo);
        foreach (var oge in new[] { rozetOgesi, logoOgesi })
        {
            oge.TextLocation = Locations.Top;
            oge.SizeConstraintsType = SizeConstraintsType.Custom;
            oge.MinSize = new Size(120, 140);
            oge.MaxSize = new Size(0, 140);
        }
        logoOgesi.Move(rozetOgesi, InsertType.Right);

        _lkpOyun.EditValue = takim?.OyunId;
        _txtAd.Text = takim?.Ad ?? string.Empty;
        _txtKisaltma.Text = takim?.Kisaltma ?? string.Empty;
        _clrRenk.Color = ColorTranslator.FromHtml(takim?.RozetRengi ?? "#607D8B");
        _picLogo.Image = ResimYardimcisi.ResimOlarak(takim?.Logo);

        _txtKisaltma.EditValueChanged += (_, _) => RozetiGuncelle();
        _clrRenk.EditValueChanged += (_, _) => RozetiGuncelle();
        RozetiGuncelle();
    }

    protected override void Kaydet()
    {
        if (_lkpOyun.EditValue is not int oyunId)
            throw new DogrulamaHatasi("Takımın oynadığı oyunu seçin.", nameof(Takim.OyunId));

        var takim = _takim ?? new Takim();
        takim.OyunId = oyunId;
        takim.Ad = _txtAd.Text;
        takim.Kisaltma = _txtKisaltma.Text;
        takim.RozetRengi = ResimYardimcisi.RenkKodu(_clrRenk.Color);
        takim.Logo = _picLogo.Image is null ? null : ResimYardimcisi.PngOlarak(_picLogo.Image);
        _servis.Kaydet(takim);
    }

    private void RozetiGuncelle()
    {
        var kisaltma = _txtKisaltma.Text.Trim();
        _picRozet.Image = kisaltma.Length == 0
            ? null
            : RozetCizici.Plaka(kisaltma.ToUpperInvariant(), ResimYardimcisi.RenkKodu(_clrRenk.Color), 96);
    }
}
