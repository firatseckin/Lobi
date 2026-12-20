using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;

namespace Lobi.UI.Formlar;

/// <summary>Oyuncu ekleme / düzenleme penceresi. Rol önerileri seçilen takımın oyununa göre değişir.</summary>
public class OyuncuDuzenleFormu : DuzenlemeFormu
{
    private readonly OyuncuServisi _servis = new();
    private readonly Oyuncu? _oyuncu;
    private readonly LookUpEdit _lkpTakim = new();
    private readonly TextEdit _txtNick = new();
    private readonly ComboBoxEdit _cmbRol = new();
    private readonly Dictionary<int, string> _takiminOyunu;

    public OyuncuDuzenleFormu(Oyuncu? oyuncu, int? varsayilanTakimId)
    {
        _oyuncu = oyuncu;
        Text = oyuncu is null ? "Yeni oyuncu" : $"Oyuncuyu düzenle: {oyuncu.Nick}";

        var takimlar = new TakimServisi().Listele();
        _takiminOyunu = takimlar.ToDictionary(t => t.Id, t => t.Oyun.Kisaltma);

        _lkpTakim.Properties.DataSource = takimlar
            .Select(t => new { t.Id, t.Ad, Oyun = t.Oyun.Ad })
            .ToList();
        _lkpTakim.Properties.DisplayMember = "Ad";
        _lkpTakim.Properties.ValueMember = "Id";
        _lkpTakim.Properties.Columns.Add(new LookUpColumnInfo("Ad", "Takım"));
        _lkpTakim.Properties.Columns.Add(new LookUpColumnInfo("Oyun", "Oyun"));
        _lkpTakim.Properties.NullText = "Takım seçin";
        _lkpTakim.Properties.DropDownRows = 12;

        _txtNick.Properties.MaxLength = 30;
        _cmbRol.Properties.TextEditStyle = TextEditStyles.Standard;
        _cmbRol.Properties.NullValuePrompt = "İsteğe bağlı";

        AlanEkle("Takım", _lkpTakim, nameof(Oyuncu.TakimId));
        AlanEkle("Nick", _txtNick, nameof(Oyuncu.Nick));
        AlanEkle("Rol", _cmbRol, nameof(Oyuncu.Rol));

        _lkpTakim.EditValueChanged += (_, _) => RolleriGuncelle();

        _lkpTakim.EditValue = oyuncu?.TakimId ?? varsayilanTakimId;
        _txtNick.Text = oyuncu?.Nick ?? string.Empty;
        RolleriGuncelle();
        _cmbRol.Text = oyuncu?.Rol ?? string.Empty;
    }

    protected override void Kaydet()
    {
        if (_lkpTakim.EditValue is not int takimId)
            throw new DogrulamaHatasi("Oyuncunun takımını seçin.", nameof(Oyuncu.TakimId));

        var oyuncu = _oyuncu ?? new Oyuncu();
        oyuncu.TakimId = takimId;
        oyuncu.Nick = _txtNick.Text;
        oyuncu.Rol = _cmbRol.Text;
        _servis.Kaydet(oyuncu);
    }

    private void RolleriGuncelle()
    {
        string? oyun = _lkpTakim.EditValue is int id && _takiminOyunu.TryGetValue(id, out var k) ? k : null;
        _cmbRol.Properties.Items.Clear();
        _cmbRol.Properties.Items.AddRange(OyuncuServisi.RolOnerileri(oyun).ToArray());
    }
}
