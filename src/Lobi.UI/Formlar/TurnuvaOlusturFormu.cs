using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using DevExpress.XtraLayout.Utils;

namespace Lobi.UI.Formlar;

/// <summary>
/// Yeni turnuva penceresi: oyun, format, tarih, ödül ve katılacak takımlar seçilir.
/// Kaydedilince fikstür otomatik üretilir.
/// </summary>
public class TurnuvaOlusturFormu : DuzenlemeFormu
{
    private readonly TurnuvaServisi _servis = new();
    private readonly List<Takim> _tumTakimlar = new TakimServisi().Listele();
    private readonly TextEdit _txtAd = new();
    private readonly LookUpEdit _lkpOyun = new();
    private readonly RadioGroup _rgFormat = new();
    private readonly CheckEdit _chkCiftDevre = new() { Text = "Rövanşlı (çift devre)" };
    private readonly DateEdit _dtBaslangic = new();
    private readonly SpinEdit _spnOdul = new();
    private readonly CheckedListBoxControl _lstTakimlar = new();
    private readonly SimpleButton _btnYukari = new() { Text = "Yukarı taşı" };
    private readonly SimpleButton _btnAsagi = new() { Text = "Aşağı taşı" };
    private readonly CheckEdit _chkKura = new() { Text = "Eşleşmeleri kura ile belirle (sıra karıştırılır)" };
    private readonly LabelControl _lblIpucu = new();

    public TurnuvaOlusturFormu()
    {
        Text = "Yeni turnuva";
        ClientSize = new Size(600, 820);

        _txtAd.Properties.MaxLength = 80;
        _txtAd.Properties.NullValuePrompt = "örn. Arena Kış Kupası";

        _lkpOyun.Properties.DataSource = new OyunServisi().Listele();
        _lkpOyun.Properties.DisplayMember = nameof(Oyun.Ad);
        _lkpOyun.Properties.ValueMember = nameof(Oyun.Id);
        _lkpOyun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Oyun.Ad), "Oyun"));
        _lkpOyun.Properties.ShowHeader = false;
        _lkpOyun.Properties.NullText = "Oyun seçin";

        _rgFormat.Properties.Items.Add(new RadioGroupItem(TurnuvaFormati.Lig, "Lig (herkes herkesle)"));
        _rgFormat.Properties.Items.Add(new RadioGroupItem(TurnuvaFormati.Eleme, "Eleme (kaybeden elenir)"));
        _rgFormat.Properties.Columns = 2;
        _rgFormat.EditValue = TurnuvaFormati.Lig;

        _dtBaslangic.DateTime = DateTime.Today.AddDays(1);

        _spnOdul.Properties.IsFloatValue = false;
        _spnOdul.Properties.MinValue = 0;
        _spnOdul.Properties.MaxValue = 100_000_000;
        _spnOdul.Properties.Increment = 1000;
        _spnOdul.Properties.DisplayFormat.FormatType = FormatType.Numeric;
        _spnOdul.Properties.DisplayFormat.FormatString = Metinler.ParaBicimi;
        _spnOdul.Value = 10_000;

        _lstTakimlar.CheckOnClick = true;
        _lblIpucu.AllowHtmlString = true;
        // Uzun ipucu metni pencereyi genişletmesin, alt satıra kaysın.
        _lblIpucu.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _lblIpucu.Appearance.TextOptions.WordWrap = WordWrap.Wrap;

        AlanEkle("Turnuva adı", _txtAd, nameof(Turnuva.Ad));
        AlanEkle("Oyun", _lkpOyun, nameof(Turnuva.OyunId));
        AlanEkle("Format", _rgFormat);
        AlanEkle(" ", _chkCiftDevre).TextVisible = false;
        AlanEkle("Başlangıç tarihi", _dtBaslangic);
        AlanEkle("Ödül havuzu", _spnOdul, nameof(Turnuva.OdulHavuzu));

        var takimOgesi = Yerlesim.Root.AddItem("Takımlar", _lstTakimlar);
        takimOgesi.SizeConstraintsType = SizeConstraintsType.Custom;
        takimOgesi.MinSize = new Size(200, 150);
        takimOgesi.MaxSize = new Size(0, 0);
        var yukariOgesi = Yerlesim.Root.AddItem(string.Empty, _btnYukari);
        yukariOgesi.TextVisible = false;
        var asagiOgesi = Yerlesim.Root.AddItem(string.Empty, _btnAsagi);
        asagiOgesi.TextVisible = false;
        asagiOgesi.Move(yukariOgesi, InsertType.Right);
        Yerlesim.Root.AddItem(string.Empty, _lblIpucu).TextVisible = false;
        AlanEkle(" ", _chkKura).TextVisible = false;

        _lkpOyun.EditValueChanged += (_, _) => TakimlariDoldur();
        _rgFormat.EditValueChanged += (_, _) => FormatDegisti();
        _lstTakimlar.ItemCheck += (_, _) => IpucunuGuncelle();
        _btnYukari.Click += (_, _) => SeciliTakimiTasi(-1);
        _btnAsagi.Click += (_, _) => SeciliTakimiTasi(+1);
        _chkKura.CheckedChanged += (_, _) => IpucunuGuncelle();

        FormatDegisti();
        TakimlariDoldur();
    }

    /// <summary>Kaydedilen turnuvanın Id'si (pencere OK ile kapanınca dolu).</summary>
    public int OlusturulanId { get; private set; }

    private TurnuvaFormati SeciliFormat => _rgFormat.EditValue is TurnuvaFormati f ? f : TurnuvaFormati.Lig;

    protected override void Kaydet()
    {
        if (_lkpOyun.EditValue is not int oyunId)
            throw new DogrulamaHatasi("Turnuvanın oyununu seçin.", nameof(Turnuva.OyunId));

        var takimIdleri = new List<int>();
        foreach (CheckedListBoxItem oge in _lstTakimlar.Items)
        {
            if (oge.CheckState == CheckState.Checked && oge.Value is int id)
                takimIdleri.Add(id);
        }

        if (takimIdleri.Count == 0)
            throw new DogrulamaHatasi("Turnuvaya katılacak takımları işaretleyin.", "Takimlar");

        var istek = new TurnuvaIstegi(
            _txtAd.Text,
            oyunId,
            SeciliFormat,
            _dtBaslangic.DateTime,
            _spnOdul.Value,
            _chkCiftDevre.Checked,
            takimIdleri,
            _chkKura.Checked);

        OlusturulanId = _servis.Olustur(istek).Id;
    }

    private void TakimlariDoldur()
    {
        _lstTakimlar.Items.Clear();
        if (_lkpOyun.EditValue is int oyunId)
        {
            foreach (var takim in _tumTakimlar.Where(t => t.OyunId == oyunId).OrderBy(t => t.Ad))
                _lstTakimlar.Items.Add(new CheckedListBoxItem(takim.Id, $"{takim.Ad}  ({takim.Kisaltma})", CheckState.Checked));
        }

        IpucunuGuncelle();
    }

    /// <summary>Seçili takımı listede bir yukarı ya da aşağı taşır (tohum sırasını değiştirir).</summary>
    private void SeciliTakimiTasi(int yon)
    {
        int eski = _lstTakimlar.SelectedIndex;
        int yeni = eski + yon;
        if (eski < 0 || yeni < 0 || yeni >= _lstTakimlar.ItemCount)
            return;

        var oge = _lstTakimlar.Items[eski];
        _lstTakimlar.BeginUpdate();
        _lstTakimlar.Items.RemoveAt(eski);
        _lstTakimlar.Items.Insert(yeni, oge);
        _lstTakimlar.EndUpdate();
        _lstTakimlar.SelectedIndex = yeni;
    }

    private void FormatDegisti()
    {
        _chkCiftDevre.Enabled = SeciliFormat == TurnuvaFormati.Lig;
        if (!_chkCiftDevre.Enabled)
            _chkCiftDevre.Checked = false;
        IpucunuGuncelle();
    }

    private void IpucunuGuncelle()
    {
        int secili = 0;
        foreach (CheckedListBoxItem oge in _lstTakimlar.Items)
        {
            if (oge.CheckState == CheckState.Checked)
                secili++;
        }

        bool uygun = SeciliFormat == TurnuvaFormati.Lig ? secili is >= 3 and <= 20 : secili is 4 or 8 or 16;
        string kural = SeciliFormat == TurnuvaFormati.Lig ? "lig için 3-20 takım" : "eleme için 4, 8 veya 16 takım";
        string renk = uygun ? "green" : "red";
        string sira = _chkKura.Checked
            ? "Eşleşmeler kura ile belirlenecek."
            : "Listedeki sıra tohum sırasıdır (eleme: 1. ile 2. ancak finalde karşılaşır).";
        _lblIpucu.Text = $"<color={renk}><b>{secili} takım seçili</b></color> ({kural}). {sira}";
    }
}
