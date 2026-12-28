using DevExpress.LookAndFeel;
using DevExpress.Skins;
using DevExpress.Utils;
using DevExpress.Utils.Svg;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Business.YapayZeka;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>Ayarlar ekranı: tema, yapay zekâ anahtarı, veritabanı özeti ve örnek veriler. Tema seçimi sonraki açılışta da hatırlanır.</summary>
public class AyarlarFormu : XtraForm, IYenilenebilir
{
    private readonly SimpleButton _btnKoyu;
    private readonly SimpleButton _btnAcik;
    private readonly ComboBoxEdit _cmbGorunum = new();
    private readonly ComboBoxEdit _cmbPalet = new();
    private readonly LabelControl _lblYapayZeka = new();
    private readonly LabelControl _lblVeritabani = new();
    private readonly OrnekVeriServisi _ornekServisi = new();
    private readonly LabelControl _lblOrnek = new();
    private readonly SimpleButton _btnDemo;
    private readonly SimpleButton _btnKaldir;
    private readonly SimpleButton _btnEspor;
    private readonly SimpleButton _btnHaliSaha;
    private bool _yukleniyor;
    private bool _ornekIslemi; // örnek yükleme ya da kaldırma arka planda sürüyor

    public AyarlarFormu()
    {
        Text = "Ayarlar";
        AutoScroll = true;

        const int x = 5; // kabuğun yazdığı ekran adıyla aynı hizada
        _btnKoyu = Dugme("Koyu", () => Tema.Sec(koyu: true));
        _btnAcik = Dugme("Açık", () => Tema.Sec(koyu: false));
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
        y += 48;

        Bolum("Örnek veriler", ref y);
        Yerlestir(_lblOrnek, x, y, 760, 20);
        y += 30;
        _btnDemo = Dugme("Demo hazırla", DemoHazirla);
        _btnKaldir = Dugme("Örnek verileri kaldır", OrnekleriKaldir);
        _btnEspor = Dugme("E-spor örneğini yükle", () => OrnekYukle(OrnekPaket.Espor));
        _btnHaliSaha = Dugme("Halı saha örneğini yükle", () => OrnekYukle(OrnekPaket.HaliSaha));
        Yerlestir(_btnDemo, x, y, 140, 36);
        Yerlestir(_btnKaldir, x + 148, y, 176, 36);
        Yerlestir(_btnEspor, x + 332, y, 184, 36);
        Yerlestir(_btnHaliSaha, x + 524, y, 200, 36);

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
        OrnekDurumunuGoster();
    }

    private void OrnekDurumunuGoster()
    {
        if (_ornekIslemi)
            return;

        var ornek = _ornekServisi.Ozet();
        _lblOrnek.Text = ornek.Var
            ? $"Örnek kayıtlar: {Sayilar(ornek.TurnuvaSayisi, ornek.TakimSayisi, ornek.OyuncuSayisi)}. Demo hazırla, sunum için başlangıç durumuna döndürür."
            : "Örnek kayıt yok. Demo hazırla iki örneği birden yükler.";
        _btnDemo.Enabled = _btnEspor.Enabled = _btnHaliSaha.Enabled = true;
        _btnKaldir.Enabled = ornek.Var;
    }

    private const string Sifirlanacaklar =
        "Sıfırlanacaklar:\n" +
        "•  örnek maçlara girilen sonuçlar, canlı skorlar, istatistikler ve taraftar oyları\n" +
        "•  örnek turnuvalara gelen başvurular ve örnek maçların hakem bağlantıları\n" +
        "•  örnek takım ve oyuncularda yaptığın değişiklikler\n\n" +
        "Senin eklediğin oyun, takım, oyuncu ve turnuvalar olduğu gibi kalır; onların kullandığı örnek takımlar da silinmez.";

    private void DemoHazirla()
    {
        if (!Onayla("Demo hazırlansın mı?\n\nÖrnek kayıtlar silinip E-Spor Ligi ve Halı Saha Ligi örnekleri baştan yüklenecek.\n\n" + Sifirlanacaklar))
            return;

        OrnekIslemi("Demo hazırlanıyor, birkaç saniye sürebilir...", _ornekServisi.DemoHazirla,
            s => $"Demo hazır: {Sayilar(s.TurnuvaSayisi, s.TakimSayisi, s.OyuncuSayisi)} yüklendi.");
    }

    private void OrnekleriKaldir()
    {
        if (!Onayla("Örnek veriler kaldırılsın mı?\n\nÖrnek turnuvalar, takımlar ve oyuncular silinecek.\n\n" + Sifirlanacaklar))
            return;

        OrnekIslemi("Örnek veriler kaldırılıyor...", _ornekServisi.OrnekleriKaldir,
            s => $"{Sayilar(s.TurnuvaSayisi, s.TakimSayisi, s.OyuncuSayisi)} kaldırıldı.");
    }

    private void OrnekYukle(OrnekPaket paket) =>
        OrnekIslemi("Örnek yükleniyor, birkaç saniye sürebilir...", () => _ornekServisi.Yukle(paket),
            s => s.TurnuvaSayisi + s.TakimSayisi == 0
                ? "Yeni bir kayıt eklenmedi."
                : $"{Sayilar(s.TurnuvaSayisi, s.TakimSayisi, s.OyuncuSayisi)} eklendi.");

    /// <summary>İşlemi arka planda yapar, bitince ekranları yeniler ve atlananlarla birlikte sonucu söyler.</summary>
    private async void OrnekIslemi(string surerken, Func<OrnekVeriSonucu> islem, Func<OrnekVeriSonucu, string> bitince)
    {
        _ornekIslemi = true;
        _btnDemo.Enabled = _btnKaldir.Enabled = _btnEspor.Enabled = _btnHaliSaha.Enabled = false;
        _lblOrnek.Text = surerken;
        OrnekVeriSonucu? sonuc = null;
        Exception? hata = null;
        try
        {
            sonuc = await Task.Run(islem);
        }
        catch (Exception ex)
        {
            hata = ex;
        }

        _ornekIslemi = false;
        if (IsDisposed)
            return;

        Islem.Guvenli(this, () =>
        {
            VerileriYenile();
            if (sonuc is null)
            {
                XtraMessageBox.Show(this, "İşlem tamamlanamadı, veritabanı değişmedi.\n\nAyrıntı: " + hata!.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            VeriOlaylari.Bildir(this);
            string notlar = string.Concat(sonuc.Notlar.Select(n => "\n\n•  " + n));
            XtraMessageBox.Show(this, bitince(sonuc) + notlar, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        });
    }

    private bool Onayla(string mesaj) =>
        XtraMessageBox.Show(this, mesaj, "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    private static string Sayilar(int turnuva, int takim, int oyuncu) => $"{turnuva} turnuva, {takim} takım, {oyuncu} oyuncu";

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
        // Palet listesi seçili görünümündür; görünüm değişince yenisinin varsayılan paleti gelir.
        Tema.Sec(gorunum, gorunum == UserLookAndFeel.Default.ActiveSkinName ? _cmbPalet.EditValue as string : null);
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
