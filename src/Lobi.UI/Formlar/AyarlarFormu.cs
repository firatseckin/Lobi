using DevExpress.LookAndFeel;
using DevExpress.Skins;
using DevExpress.Utils;
using DevExpress.Utils.Svg;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Lobi.Business;
using Lobi.Business.YapayZeka;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>Ayarlar ekranı: tema, yapay zekâ anahtarı ve veritabanı özeti. Tema seçimi uygulama kapanana kadar geçerlidir.</summary>
public class AyarlarFormu : XtraForm, IYenilenebilir
{
    private readonly SimpleButton _btnKoyu;
    private readonly SimpleButton _btnAcik;
    private readonly ComboBoxEdit _cmbGorunum = new();
    private readonly ComboBoxEdit _cmbPalet = new();
    private readonly LabelControl _lblYapayZeka = new();
    private readonly LabelControl _lblVeritabani = new();
    private bool _yukleniyor;

    public AyarlarFormu()
    {
        Text = "Ayarlar";
        AutoScroll = true;

        const int x = 5; // kabuğun yazdığı ekran adıyla aynı hizada
        _btnKoyu = Dugme("Koyu", () => Tema.Uygula(koyu: true));
        _btnAcik = Dugme("Açık", () => Tema.Uygula(koyu: false));
        foreach (var kutu in new[] { _cmbGorunum, _cmbPalet })
        {
            kutu.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
            kutu.Properties.DropDownRows = 12;
        }
        _cmbGorunum.EditValueChanged += (_, _) => { if (!_yukleniyor) Islem.Guvenli(this, TemaSecildi); };
        _cmbPalet.EditValueChanged += (_, _) => { if (!_yukleniyor) Islem.Guvenli(this, TemaSecildi); };

        int y = 8;
        Bolum("Görünüm", ref y);
        Yerlestir(_btnKoyu, x, y, 120, 36);
        Yerlestir(_btnAcik, x + 128, y, 120, 36);
        y += 52;
        Yerlestir(new LabelControl { Text = "Bunların dışında bir DevExpress teması ve renk paleti de seçilebilir:" }, x, y, 620, 20);
        y += 26;
        Yerlestir(_cmbGorunum, x, y, 248, 30);
        Yerlestir(_cmbPalet, x + 256, y, 220, 30);
        y += 58;

        Bolum("Yapay zekâ", ref y);
        Yerlestir(_lblYapayZeka, x, y, 620, 20);
        y += 30;
        Yerlestir(Dugme("Gemini ayarları", YapayZekaAyarlariniAc), x, y, 150, 36);
        y += 64;

        Bolum("Veritabanı", ref y);
        Yerlestir(_lblVeritabani, x, y, 620, 20);

        Load += (_, _) => Islem.Guvenli(this, VerileriYenile);

        EventHandler temaDegisti = (_, _) => SecimiGoster();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        FormClosed += (_, _) => UserLookAndFeel.Default.StyleChanged -= temaDegisti;
    }

    public void VerileriYenile()
    {
        SecimiGoster();

        var ayarlar = YapayZekaAyarlari.Yukle();
        _lblYapayZeka.Text = ayarlar.AnahtarVar
            ? $"Google Gemini bağlı, model: {ayarlar.Model}"
            : "Gemini API anahtarı girilmemiş; maç özeti, tahmin ve tanıtım yazılamaz.";

        var ozet = VeritabaniServisi.Ozet();
        _lblVeritabani.Text = $"{ozet.OyunSayisi} oyun, {ozet.TakimSayisi} takım, {ozet.OyuncuSayisi} oyuncu, {ozet.TurnuvaSayisi} turnuva";
    }

    /// <summary>Seçili temayı düğmelerde ve listelerde gösterir.</summary>
    private void SecimiGoster()
    {
        var tema = UserLookAndFeel.Default;
        string palet = tema.ActiveSvgPaletteName;
        Secili(_btnKoyu, palet == Tema.KoyuPalet);
        Secili(_btnAcik, palet == Tema.AcikPalet);

        _yukleniyor = true;
        try
        {
            _cmbGorunum.Properties.Items.Clear();
            _cmbGorunum.Properties.Items.AddRange(SkinManager.Default.Skins.Cast<SkinContainer>().Select(s => s.SkinName).Order().ToArray());
            _cmbGorunum.EditValue = tema.ActiveSkinName;

            var paletler = CommonSkins.GetSkin(tema).CustomSvgPalettes.Keys.Select(k => k.Name).ToArray();
            _cmbPalet.Properties.Items.Clear();
            _cmbPalet.Properties.Items.AddRange(paletler);
            _cmbPalet.Enabled = paletler.Length > 0;
            _cmbPalet.EditValue = paletler.Contains(palet) ? palet : null;
            _cmbPalet.Properties.NullText = "Varsayılan palet";
        }
        finally
        {
            _yukleniyor = false;
        }
    }

    private void TemaSecildi()
    {
        string gorunum = (string)_cmbGorunum.EditValue;
        if (gorunum == UserLookAndFeel.Default.ActiveSkinName && _cmbPalet.EditValue is string palet)
            UserLookAndFeel.Default.SetSkinStyle(gorunum, palet);
        else
            UserLookAndFeel.Default.SetSkinStyle(gorunum);
    }

    private void YapayZekaAyarlariniAc()
    {
        using var form = new YapayZekaAyarFormu();
        if (form.ShowDialog(this) == DialogResult.OK)
            VerileriYenile();
    }

    private static void Secili(SimpleButton dugme, bool secili) =>
        dugme.Appearance.BackColor = secili ? DXSkinColors.FillColors.Primary : Color.Empty;

    private SimpleButton Dugme(string yazi, Action islem)
    {
        var dugme = new SimpleButton { Text = yazi };
        dugme.Click += (_, _) => Islem.Guvenli(this, islem);
        return dugme;
    }

    private void Bolum(string ad, ref int y)
    {
        var baslik = new LabelControl { Text = ad };
        baslik.Appearance.Font = Tema.BaslikYazisi(13.5f);
        Yerlestir(baslik, 5, y, 620, 24);
        y += 34;
    }

    /// <summary>Kontrolü %100 ölçekteki ölçülerle ekler; ekran ölçeğine göre büyütür.</summary>
    private void Yerlestir(Control kontrol, int x, int y, int genislik, int yukseklik)
    {
        if (kontrol is LabelControl etiket)
            etiket.AutoSizeMode = LabelAutoSizeMode.None;
        if (kontrol is ComboBoxEdit kutu)
            kutu.Properties.AutoHeight = false;
        kontrol.Bounds = new Rectangle(LogicalToDeviceUnits(x), LogicalToDeviceUnits(y), LogicalToDeviceUnits(genislik), LogicalToDeviceUnits(yukseklik));
        Controls.Add(kontrol);
    }
}
