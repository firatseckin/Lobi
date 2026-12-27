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
/// Yeni turnuva penceresi: oyun, format, seri uzunluğu, tarih ve ödül seçilir. Takımlar ya listeden işaretlenir
/// (kaydedilince fikstür otomatik üretilir) ya da kayıt bağlantısıyla toplanır (fikstür kayıtlar kapanınca oluşur).
/// </summary>
public class TurnuvaOlusturFormu : DuzenlemeFormu
{
    private const int VarsayilanKontenjan = 8;
    private const int VarsayilanSeri = 3;

    private readonly TurnuvaServisi _servis = new();
    private readonly List<Takim> _tumTakimlar = new TakimServisi().Listele();
    private readonly List<Oyun> _oyunlar = new OyunServisi().Listele();
    private readonly TextEdit _txtAd = new();
    private readonly LookUpEdit _lkpOyun = new();
    private readonly RadioGroup _rgKatilim = new();
    private readonly RadioGroup _rgFormat = new();
    private readonly CheckEdit _chkCiftDevre = new() { Text = "Rövanşlı (çift devre)" };
    private readonly RadioGroup _rgSeri = new();
    private readonly ComboBoxEdit _cmbKontenjan = new();
    private readonly DateEdit _dtBaslangic = new();
    private readonly SpinEdit _spnOdul = new();
    private readonly CheckedListBoxControl _lstTakimlar = new();
    private readonly SimpleButton _btnYukari = new() { Text = "Yukarı taşı" };
    private readonly SimpleButton _btnAsagi = new() { Text = "Aşağı taşı" };
    private readonly CheckEdit _chkKura = new() { Text = "Eşleşmeleri kura ile belirle (sıra karıştırılır)" };
    private readonly LabelControl _lblIpucu = new();
    private readonly LayoutControlItem _seriOgesi;
    private readonly LayoutControlItem _ciftDevreOgesi;
    private readonly BaseLayoutItem[] _secimOgeleri; // yalnızca takımlar listeden seçilirken görünür
    private readonly BaseLayoutItem[] _kayitOgeleri; // yalnızca takımlar kayıtla toplanırken görünür

    /// <param name="kayitla">Pencere "Kayıtla topla" seçili açılsın mı.</param>
    public TurnuvaOlusturFormu(bool kayitla = false)
    {
        Text = "Yeni turnuva";

        _txtAd.Properties.MaxLength = 80;
        _txtAd.Properties.NullValuePrompt = "örn. Arena Kış Kupası";

        _lkpOyun.Properties.DataSource = _oyunlar;
        _lkpOyun.Properties.DisplayMember = nameof(Oyun.Ad);
        _lkpOyun.Properties.ValueMember = nameof(Oyun.Id);
        _lkpOyun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Oyun.Ad), "Oyun"));
        _lkpOyun.Properties.ShowHeader = false;
        _lkpOyun.Properties.NullText = "Oyun seçin";

        _rgKatilim.Properties.Items.Add(new RadioGroupItem(false, "Takımları seç"));
        _rgKatilim.Properties.Items.Add(new RadioGroupItem(true, "Kayıtla topla (telefondan)"));
        _rgKatilim.Properties.Columns = 2;
        _rgKatilim.EditValue = kayitla;

        _rgFormat.Properties.Items.Add(new RadioGroupItem(TurnuvaFormati.Lig, "Lig (herkes herkesle)"));
        _rgFormat.Properties.Items.Add(new RadioGroupItem(TurnuvaFormati.Eleme, "Eleme (kaybeden elenir)"));
        _rgFormat.Properties.Columns = 2;
        _rgFormat.EditValue = kayitla ? TurnuvaFormati.Eleme : TurnuvaFormati.Lig;

        foreach (int seri in new[] { 1, 3, 5 })
            _rgSeri.Properties.Items.Add(new RadioGroupItem(seri, $"BO{seri}"));
        _rgSeri.Properties.Columns = 3;
        _rgSeri.EditValue = VarsayilanSeri;
        _cmbKontenjan.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;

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
        TekSatir(AlanEkle("Takımlar", _rgKatilim));
        TekSatir(AlanEkle("Format", _rgFormat));
        _ciftDevreOgesi = AlanEkle(" ", _chkCiftDevre);
        _ciftDevreOgesi.TextVisible = false;
        _seriOgesi = TekSatir(AlanEkle("Seri uzunluğu", _rgSeri, nameof(Turnuva.SeriUzunlugu)));
        var kontenjanOgesi = AlanEkle("Kontenjan (takım)", _cmbKontenjan, nameof(Turnuva.Kontenjan));
        AlanEkle("Başlangıç tarihi", _dtBaslangic);
        AlanEkle("Ödül havuzu", _spnOdul, nameof(Turnuva.OdulHavuzu));

        var takimOgesi = Yerlesim.Root.AddItem("Katılacaklar", _lstTakimlar);
        takimOgesi.SizeConstraintsType = SizeConstraintsType.Custom;
        takimOgesi.MinSize = new Size(200, 110);
        takimOgesi.MaxSize = new Size(0, 0);
        var yukariOgesi = Yerlesim.Root.AddItem(string.Empty, _btnYukari);
        yukariOgesi.TextVisible = false;
        var asagiOgesi = Yerlesim.Root.AddItem(string.Empty, _btnAsagi);
        asagiOgesi.TextVisible = false;
        asagiOgesi.Move(yukariOgesi, InsertType.Right);
        Yerlesim.Root.AddItem(string.Empty, _lblIpucu).TextVisible = false;
        var kuraOgesi = AlanEkle("  ", _chkKura);
        kuraOgesi.TextVisible = false;
        var bosluk = new EmptySpaceItem();
        Yerlesim.Root.AddItem(bosluk);
        _secimOgeleri = [takimOgesi, yukariOgesi, asagiOgesi, kuraOgesi];
        _kayitOgeleri = [kontenjanOgesi, bosluk];

        _lkpOyun.EditValueChanged += (_, _) =>
        {
            TakimlariDoldur();
            GorunurlukleriAyarla();
        };
        _rgKatilim.EditValueChanged += (_, _) => GorunurlukleriAyarla();
        _rgFormat.EditValueChanged += (_, _) => FormatDegisti();
        _lstTakimlar.ItemCheck += (_, _) => IpucunuGuncelle();
        _btnYukari.Click += (_, _) => SeciliTakimiTasi(-1);
        _btnAsagi.Click += (_, _) => SeciliTakimiTasi(+1);
        _chkKura.CheckedChanged += (_, _) => IpucunuGuncelle();
        _cmbKontenjan.EditValueChanged += (_, _) => IpucunuGuncelle();

        FormatDegisti();
        TakimlariDoldur();
    }

    /// <summary>Kaydedilen turnuvanın Id'si (pencere OK ile kapanınca dolu).</summary>
    public int OlusturulanId { get; private set; }

    /// <summary>Takımlar kayıt bağlantısıyla mı toplanacak.</summary>
    public bool Kayitla => _rgKatilim.EditValue is true;

    private TurnuvaFormati SeciliFormat => _rgFormat.EditValue is TurnuvaFormati f ? f : TurnuvaFormati.Lig;

    /// <summary>Seri uzunluğu yalnızca harita harita oynanan branşta anlamlıdır.</summary>
    private bool SeriSecilir => _oyunlar.FirstOrDefault(o => Equals(o.Id, _lkpOyun.EditValue))?.Brans.HaritaKullanir == true;

    protected override void Kaydet()
    {
        if (_lkpOyun.EditValue is not int oyunId)
            throw new DogrulamaHatasi("Turnuvanın oyununu seçin.", nameof(Turnuva.OyunId));

        var takimIdleri = new List<int>();
        if (!Kayitla)
        {
            foreach (CheckedListBoxItem oge in _lstTakimlar.Items)
            {
                if (oge.CheckState == CheckState.Checked && oge.Value is int id)
                    takimIdleri.Add(id);
            }

            if (takimIdleri.Count == 0)
                throw new DogrulamaHatasi("Turnuvaya katılacak takımları işaretleyin.", "Takimlar");
        }

        var istek = new TurnuvaIstegi(
            _txtAd.Text,
            oyunId,
            SeciliFormat,
            _dtBaslangic.DateTime,
            _spnOdul.Value,
            _chkCiftDevre.Checked,
            takimIdleri,
            _chkKura.Checked,
            SeriSecilir ? _rgSeri.EditValue as int? : null)
        {
            Kontenjan = Kayitla ? _cmbKontenjan.EditValue as int? : null
        };

        OlusturulanId = (Kayitla ? _servis.KayitliOlustur(istek) : _servis.Olustur(istek)).Id;
    }

    /// <summary>Seçenekleri tek satırda duran alan; LayoutControl RadioGroup'a gereğinden çok yer ayırır.</summary>
    private LayoutControlItem TekSatir(LayoutControlItem oge)
    {
        oge.SizeConstraintsType = SizeConstraintsType.Custom;
        oge.MinSize = new Size(200, 40); // LayoutControl ekran ölçeğini kendisi uygular
        oge.MaxSize = new Size(0, 40);
        return oge;
    }

    private void GorunurlukleriAyarla()
    {
        static void Goster(BaseLayoutItem oge, bool gorunur) =>
            oge.Visibility = gorunur ? LayoutVisibility.Always : LayoutVisibility.Never;

        // Takım listesi olmayınca pencere kısalır; uzun hali de 1366x768 ekrana sığar.
        ClientSize = LogicalToDeviceUnits(new Size(600, Kayitla ? 480 : 660));
        Yerlesim.BeginUpdate();
        try
        {
            foreach (var oge in _secimOgeleri)
                Goster(oge, !Kayitla);
            foreach (var oge in _kayitOgeleri)
                Goster(oge, Kayitla);
            Goster(_seriOgesi, SeriSecilir);
            Goster(_ciftDevreOgesi, SeciliFormat == TurnuvaFormati.Lig);
        }
        finally
        {
            Yerlesim.EndUpdate();
        }

        IpucunuGuncelle();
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
        if (SeciliFormat != TurnuvaFormati.Lig)
            _chkCiftDevre.Checked = false;

        // Kontenjan formatın oynanabildiği takım sayılarından seçilir (eleme 4, 8, 16; lig 3-20).
        var sayilar = TurnuvaServisi.UygunTakimSayilari(SeciliFormat);
        object onceki = _cmbKontenjan.EditValue;
        _cmbKontenjan.Properties.Items.Clear();
        _cmbKontenjan.Properties.Items.AddRange(sayilar.Cast<object>().ToArray());
        _cmbKontenjan.EditValue = onceki is int sayi && sayilar.Contains(sayi) ? sayi : VarsayilanKontenjan;

        GorunurlukleriAyarla();
    }

    private void IpucunuGuncelle()
    {
        if (Kayitla)
        {
            _lblIpucu.Text =
                "Kaydedince Başvurular ekranı açılır. Kayıtları açıp karekodu paylaşırsın; kaptanlar takımlarını telefondan kurar, " +
                $"sen onaylarsın. En fazla {_cmbKontenjan.EditValue} takım onaylanır; kayıtları kapatınca fikstür oluşur.";
            return;
        }

        int secili = 0;
        foreach (CheckedListBoxItem oge in _lstTakimlar.Items)
        {
            if (oge.CheckState == CheckState.Checked)
                secili++;
        }

        var sayilar = TurnuvaServisi.UygunTakimSayilari(SeciliFormat);
        string kural = SeciliFormat == TurnuvaFormati.Lig ? $"lig için {sayilar[0]}-{sayilar[^1]} takım" : "eleme için 4, 8 veya 16 takım";
        string renk = sayilar.Contains(secili) ? "green" : "red";
        string sira = _chkKura.Checked
            ? "Eşleşmeler kura ile belirlenecek."
            : "Listedeki sıra tohum sırasıdır (eleme: 1. ile 2. ancak finalde karşılaşır).";
        _lblIpucu.Text = $"<color={renk}><b>{secili} takım seçili</b></color> ({kural}). {sira}";
    }
}
