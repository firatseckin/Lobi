using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Lobi.Business.Servisler;
using Lobi.Business.YapayZeka;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using Lobi.Web;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Formlar;

/// <summary>
/// Duyuru ekranı: turnuva ve tür seçilir, metni yapay zekâ yazar ya da organizatör elle yazar, sonra kopyalar ya
/// da WhatsApp'ta paylaşır. Bağlantı metnin içinde değil altında durur: tünel yeniden açılınca adres değişse de
/// paylaşılan her zaman güncel olandır.
/// </summary>
public class DuyuruFormu : XtraForm, IYenilenebilir, IKendiBasligi, IYarimIs
{
    private const string ElleYaz = " Metni elle yazıp yine paylaşabilirsin.";

    private readonly WebYayini _yayin = WebYayini.Ortak;
    private readonly TurnuvaServisi _turnuvaServisi = new();
    private readonly LabelControl _lblBaslik = Baslik("Duyuru", 21f);
    private readonly LabelControl _lblAlt = Etiket("Metni oku, düzelt, sonra paylaş. Lobi senin yerine hiçbir şey göndermez.");

    private readonly KartPaneli _ayarKarti = new();
    private readonly LabelControl _lblTurnuva = Etiket("Turnuva");
    private readonly LookUpEdit _lkpTurnuva = new();
    private readonly LabelControl _lblTur = Etiket("Ne duyurulacak?");
    private readonly Dictionary<DuyuruTuru, SimpleButton> _turDugmeleri;
    private readonly LabelControl _lblGun = Etiket("Gün");
    private readonly DateEdit _dtGun = new();
    private readonly SimpleButton _btnYaz;
    private readonly SimpleButton _btnAyarlar;
    private readonly MarqueeProgressBarControl _ilerleme = new() { Visible = false };
    private readonly LabelControl _lblMesaj = Paragraf();

    private readonly KartPaneli _metinKarti = new();
    private readonly LabelControl _lblMetin = Baslik("Duyuru metni");
    private readonly LabelControl _lblSayac = Etiket();
    private readonly MemoEdit _memo = new();
    private readonly CheckEdit _chkBaglanti = new() { Text = "Bağlantıyı sona ekle", Checked = true };
    private readonly LabelControl _lblBaglanti = Paragraf();
    private readonly YayinPaneli _panel;
    private readonly SimpleButton _btnKopyala;
    private readonly SimpleButton _btnWhatsApp;

    private List<Turnuva> _turnuvalar = [];
    private int? _acilisTurnuvasi;
    private DuyuruTuru _tur = DuyuruTuru.KayitAcildi;
    private string? _baglantiAnahtari;
    private CancellationTokenSource? _iptal;
    private bool _yukleniyor;
    private bool _paylasilmadi;

    public DuyuruFormu()
    {
        Text = "Duyuru";
        _turDugmeleri = new()
        {
            [DuyuruTuru.KayitAcildi] = Dugme(this, "Kayıtlar açıldı", () => TurSec(DuyuruTuru.KayitAcildi)),
            [DuyuruTuru.MacGunu] = Dugme(this, "Maç günü", () => TurSec(DuyuruTuru.MacGunu)),
            [DuyuruTuru.Sonuc] = Dugme(this, "Sonuçlar ve şampiyon", () => TurSec(DuyuruTuru.Sonuc))
        };
        _btnYaz = Dugme(this, "AI ile yaz", () => _ = YazdirAsync());
        _btnAyarlar = Dugme(this, "Gemini ayarları", AyarlariAc);
        _btnKopyala = Dugme(this, "Kopyala", () =>
        {
            Paylas.Kopyala(PaylasilacakMetin());
            _btnKopyala!.Text = "Kopyalandı";
            _paylasilmadi = false;
        });
        _btnWhatsApp = Dugme(this, "WhatsApp'ta paylaş", () =>
        {
            Paylas.WhatsApp(PaylasilacakMetin());
            _paylasilmadi = false;
        });
        _btnAyarlar.PaintStyle = PaintStyles.Light;

        _lkpTurnuva.Properties.ValueMember = nameof(Turnuva.Id);
        _lkpTurnuva.Properties.DisplayMember = nameof(Turnuva.Ad);
        _lkpTurnuva.Properties.Columns.Add(new LookUpColumnInfo(nameof(Turnuva.Ad), "Turnuva"));
        _lkpTurnuva.Properties.ShowHeader = _lkpTurnuva.Properties.ShowFooter = false;
        _lkpTurnuva.Properties.NullText = "Turnuva seç";
        _lkpTurnuva.EditValueChanged += (_, _) =>
        {
            if (!_yukleniyor)
                Islem.Guvenli(this, TurnuvaSecildi);
        };
        _dtGun.Properties.NullText = "Son sonuçların günü";
        _dtGun.Properties.AllowNullInput = DefaultBoolean.True;
        foreach (var alan in new BaseEdit[] { _lkpTurnuva, _dtGun })
            alan.Properties.AutoHeight = false;
        _lkpTurnuva.AccessibleName = "Turnuva";
        _dtGun.AccessibleName = "Gün";
        foreach (var etiket in new[] { _lblTurnuva, _lblTur, _lblGun })
            etiket.Appearance.FontStyleDelta = FontStyle.Bold;

        _memo.Properties.WordWrap = true;
        _memo.Properties.ScrollBars = ScrollBars.Vertical;
        _memo.Properties.Appearance.Font = new Font("Segoe UI", 11.5f);
        _memo.Properties.NullValuePrompt = "\"AI ile yaz\"a bas ya da metni buraya yaz.";
        _memo.Properties.NullValuePromptShowForEmptyValue = true;
        _memo.AccessibleName = "Duyuru metni";
        _memo.EditValueChanged += (_, _) =>
        {
            _paylasilmadi = !string.IsNullOrWhiteSpace(_memo.Text);
            _btnKopyala.Text = "Kopyala";
            DugmeleriGuncelle();
        };
        _chkBaglanti.CheckedChanged += (_, _) => BaglantiyiGoster();
        _lblSayac.Appearance.TextOptions.HAlignment = HorzAlignment.Far;

        _panel = new YayinPaneli(_yayin);
        _panel.DurumDegisti += BaglantiyiGoster;

        _ayarKarti.Controls.AddRange(new Control[] { _lblTurnuva, _lkpTurnuva, _lblTur, _lblGun, _dtGun, _btnYaz, _btnAyarlar, _ilerleme, _lblMesaj, _panel });
        _ayarKarti.Controls.AddRange(_turDugmeleri.Values.ToArray<Control>());
        _metinKarti.Controls.AddRange(new Control[] { _lblMetin, _lblSayac, _memo, _chkBaglanti, _lblBaglanti, _btnKopyala, _btnWhatsApp });
        Controls.AddRange(new Control[] { _lblBaslik, _lblAlt, _ayarKarti, _metinKarti });

        TemayiUygula();
        Resize += (_, _) => Yerlestir();
        Load += (_, _) =>
        {
            Yerlestir();
            Islem.Guvenli(this, VerileriYenile);
        };
        EventHandler temaDegisti = (_, _) => TemayiUygula();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        FormClosing += (_, e) => e.Cancel = !MetinSilinebilirMi("Bu ekran kapanınca");
        FormClosed += (_, _) =>
        {
            UserLookAndFeel.Default.StyleChanged -= temaDegisti;
            _iptal?.Cancel();
        };
    }

    /// <summary>Ayarlardan yapay zekâ servisini kurar; ekran denemelerinde sahte servis verilebilir.</summary>
    internal static Func<YapayZekaAyarlari, IYapayZekaServisi> ServisKur { get; set; } = ayarlar => ayarlar.ServisOlustur();

    /// <summary>Paylaşılmamış metin ya da süren istek varken kabuk ekranı kendiliğinden kapatmaz.</summary>
    public bool YarimIsVar => _paylasilmadi || _iptal is not null;

    /// <summary>Duyuru ekranını açar; turnuva verilirse onu seçer ve durumuna uyan türü önerir.</summary>
    public static void Ac(Form? anaForm, int? turnuvaId = null)
    {
        if (anaForm is not AnaForm kabuk)
            return;

        var form = kabuk.EkranGoster(_ => true, () => new DuyuruFormu { _acilisTurnuvasi = turnuvaId }, out bool yeni);
        if (yeni || turnuvaId is not int id || Equals(form._lkpTurnuva.EditValue, id) || form._iptal is not null)
            return;
        if (!form.MetinSilinebilirMi("Başka bir turnuvaya geçince"))
            return;

        form._memo.EditValue = null;
        form._acilisTurnuvasi = id;
        form.VerileriYenile();
    }

    public void VerileriYenile()
    {
        _turnuvalar = _turnuvaServisi.Listele();
        int? onceki = _lkpTurnuva.EditValue as int?;
        int? istenen = _acilisTurnuvasi ?? onceki;
        _acilisTurnuvasi = null;
        int? secili = _turnuvalar.Any(t => t.Id == istenen) ? istenen : _turnuvalar.FirstOrDefault()?.Id;

        _yukleniyor = true;
        try
        {
            _lkpTurnuva.Properties.DataSource = _turnuvalar;
            _lkpTurnuva.Properties.DropDownRows = Math.Clamp(_turnuvalar.Count, 1, 12);
            _lkpTurnuva.EditValue = secili;
        }
        finally
        {
            _yukleniyor = false;
        }

        // Kayıtlar bu arada kapandıysa kayıt duyurusu artık yazılamaz; duruma uyan tür seçilir.
        bool kayitBitti = _tur == DuyuruTuru.KayitAcildi && SeciliTurnuva() is { Maclar.Count: > 0 };
        if (secili != onceki || kayitBitti)
            TurnuvaSecildi();
        else
            BaglantiyiYukle();
    }

    private Turnuva? SeciliTurnuva() => _turnuvalar.FirstOrDefault(t => Equals(t.Id, _lkpTurnuva.EditValue));

    private void TurnuvaSecildi()
    {
        if (SeciliTurnuva() is { } turnuva)
            TurSec(AiDuyuruServisi.OnerilenTur(turnuva));
        else
            TurSec(_tur);
    }

    private void TurSec(DuyuruTuru tur)
    {
        _tur = tur;
        _dtGun.EditValue = tur == DuyuruTuru.MacGunu && SeciliTurnuva() is { } turnuva
            ? AiDuyuruServisi.SiradakiMacGunu(turnuva, DateTime.Today)
            : null;
        MesajGoster(string.Empty);
        TurDugmeleriniBoya();
        BaglantiyiYukle();
    }

    /// <summary>Kayıt duyurusuna kayıt bağlantısı, ötekilere takip bağlantısı eklenir.</summary>
    private void BaglantiyiYukle()
    {
        _baglantiAnahtari = _tur != DuyuruTuru.KayitAcildi
            ? new ErisimServisi().TakipAnahtari()
            : _lkpTurnuva.EditValue is int id ? new KayitServisi().Ozet(id)?.KayitAnahtari : null;
        BaglantiyiGoster();
    }

    private string? Baglanti() => !_chkBaglanti.Checked || _baglantiAnahtari is null
        ? null
        : _yayin.TelefonBaglantisi(_tur == DuyuruTuru.KayitAcildi ? ErisimTuru.Kayit : ErisimTuru.Takip, _baglantiAnahtari);

    private void BaglantiyiGoster()
    {
        var renk = TasarimRenkleri.Secili;
        string? baglanti = Baglanti();
        _lblBaglanti.Text = baglanti
            ?? (!_chkBaglanti.Checked ? "Metin bağlantısız paylaşılacak."
                : _baglantiAnahtari is null ? "Bu turnuvanın kayıtları açık değil. Başvurular ekranından Kayıtları aç'a basınca bağlantı eklenir."
                : "Telefonlar şu an bağlanamıyor. Soldan İnternete aç'a basınca bağlantı eklenir; şimdi paylaşırsan metin bağlantısız gider.");
        _lblBaglanti.Appearance.ForeColor = baglanti is null ? renk.Metin2 : renk.MorMetin;
        DugmeleriGuncelle();
    }

    private string PaylasilacakMetin() => AiDuyuruServisi.BaglantiEkle(_memo.Text, Baglanti());

    private void DugmeleriGuncelle()
    {
        var renk = TasarimRenkleri.Secili;
        bool yaziyor = _iptal is not null;
        int uzunluk = _memo.Text.ReplaceLineEndings("\n").Length;
        _lblSayac.Text = $"{uzunluk} / {AiDuyuruServisi.MetinSiniri}";
        _lblSayac.Appearance.ForeColor = uzunluk > AiDuyuruServisi.MetinSiniri ? renk.CanliMetin : renk.Metin2;
        _btnKopyala.Enabled = _btnWhatsApp.Enabled = !yaziyor && !string.IsNullOrWhiteSpace(_memo.Text);
        Boya(_btnKopyala, "copy");
        Boya(_btnWhatsApp, "message-circle", ana: true);

        _btnYaz.Text = yaziyor ? "Vazgeç" : "AI ile yaz";
        _btnYaz.Enabled = yaziyor || _lkpTurnuva.EditValue is int;
        Boya(_btnYaz, yaziyor ? "x" : "sparkles", ana: !yaziyor);
        _ilerleme.Visible = yaziyor;
        _memo.Properties.ReadOnly = yaziyor;
        _lkpTurnuva.Enabled = _dtGun.Enabled = _btnAyarlar.Enabled = !yaziyor;
        foreach (var dugme in _turDugmeleri.Values)
            dugme.Enabled = !yaziyor;
        bool gunVar = _tur != DuyuruTuru.KayitAcildi;
        _lblGun.Visible = _dtGun.Visible = gunVar;
    }

    private async Task YazdirAsync()
    {
        if (_iptal is not null)
        {
            _iptal.Cancel();
            return;
        }

        if (_lkpTurnuva.EditValue is not int turnuvaId)
            return;

        var ayarlar = YapayZekaAyarlari.Yukle();
        if (!ayarlar.AnahtarVar)
        {
            MesajGoster("Gemini anahtarı girilmemiş; Gemini ayarları düğmesinden ekleyebilirsin." + ElleYaz, hata: true);
            return;
        }

        if (!string.IsNullOrWhiteSpace(_memo.Text) &&
            XtraMessageBox.Show(this, "Şimdiki metnin yerine yenisi yazılacak. Devam edilsin mi?", "Duyuru",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        using var iptal = _iptal = new CancellationTokenSource();
        string mesaj = string.Empty;
        try
        {
            var (tur, gun) = (_tur, _dtGun.EditValue as DateTime?);
            MesajGoster("Metin yazılıyor...");
            DugmeleriGuncelle();
            string metin = await Task.Run(
                () => new AiDuyuruServisi(ServisKur(ayarlar)).YazAsync(tur, turnuvaId, gun, null, iptal.Token), iptal.Token);
            if (!IsDisposed)
                _memo.Text = metin.ReplaceLineEndings(Environment.NewLine); // çok satırlı alan yalnızca \r\n tanır
        }
        catch (OperationCanceledException)
        {
            // Kullanıcı vazgeçti ya da ekran kapandı.
        }
        catch (Exception hata) when (hata is YapayZekaHatasi or DogrulamaHatasi)
        {
            mesaj = hata.Message + ElleYaz;
        }
        catch (Exception hata)
        {
            System.Diagnostics.Trace.TraceError($"Duyuru yazılamadı: {hata}");
            mesaj = "Metin yazılamadı: " + hata.Message + ElleYaz;
        }
        finally
        {
            _iptal = null;
        }

        if (IsDisposed)
            return;
        MesajGoster(mesaj, hata: mesaj.Length > 0);
        DugmeleriGuncelle();
    }

    private void MesajGoster(string mesaj, bool hata = false)
    {
        _lblMesaj.Text = mesaj;
        _lblMesaj.Appearance.ForeColor = hata ? TasarimRenkleri.Secili.CanliMetin : TasarimRenkleri.Secili.Metin2;
    }

    private void AyarlariAc()
    {
        using var form = new YapayZekaAyarFormu();
        if (form.ShowDialog(this) == DialogResult.OK)
            MesajGoster(string.Empty);
    }

    /// <summary>Paylaşılmamış metin varsa silinmesini onaylatır.</summary>
    private bool MetinSilinebilirMi(string neOlunca) =>
        !_paylasilmadi || XtraMessageBox.Show(this,
            $"{neOlunca} paylaşmadığın duyuru metni silinecek. Devam edilsin mi?", "Duyuru",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    private void TurDugmeleriniBoya()
    {
        foreach (var (tur, dugme) in _turDugmeleri)
        {
            Boya(dugme, null, ana: tur == _tur);
            dugme.AccessibleDescription = tur == _tur ? "Seçili tür" : string.Empty;
        }
    }

    private void TemayiUygula()
    {
        _lblAlt.Appearance.ForeColor = TasarimRenkleri.Secili.Metin2;
        _ayarKarti.TemayiUygula();
        _metinKarti.TemayiUygula();
        TurDugmeleriniBoya();
        BaglantiyiGoster();
        Boya(_btnAyarlar, "settings");
    }

    private void Yerlestir()
    {
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        if (ClientSize.Width < O(300) || ClientSize.Height < O(300))
            return;

        int sol = O(22), sag = ClientSize.Width - O(24), p = O(16);
        _lblBaslik.Bounds = new Rectangle(sol, O(4), sag - sol, O(34));
        _lblAlt.Bounds = new Rectangle(sol, O(38), sag - sol, O(20));
        int ust = O(74), yukseklik = ClientSize.Height - ust - O(18);

        int ayar = O(372), ic = ayar - 2 * p;
        _ayarKarti.Bounds = new Rectangle(sol, ust, ayar, yukseklik);
        int y = O(12);
        _lblTurnuva.Bounds = new Rectangle(p, y, ic, O(20));
        _lkpTurnuva.Bounds = new Rectangle(p, y += O(22), ic, O(34));
        _lblTur.Bounds = new Rectangle(p, y += O(42), ic, O(20));
        int yarim = (ic - O(8)) / 2;
        _turDugmeleri[DuyuruTuru.KayitAcildi].Bounds = new Rectangle(p, y += O(22), yarim, O(34));
        _turDugmeleri[DuyuruTuru.MacGunu].Bounds = new Rectangle(p + yarim + O(8), y, yarim, O(34));
        _turDugmeleri[DuyuruTuru.Sonuc].Bounds = new Rectangle(p, y += O(40), ic, O(34));
        _lblGun.Bounds = new Rectangle(p, y += O(44), O(48), O(34));
        _dtGun.Bounds = new Rectangle(p + O(52), y, ic - O(52), O(34));
        _btnYaz.Bounds = new Rectangle(p, y += O(46), yarim, O(36));
        _btnAyarlar.Bounds = new Rectangle(p + yarim + O(8), y, yarim, O(36));
        _ilerleme.Bounds = new Rectangle(p, y + O(39), ic, O(4));
        y += O(48);
        int panelY = yukseklik - p - O(YayinPaneli.Yukseklik) + O(8);
        _panel.Bounds = new Rectangle(p, panelY, ic, O(YayinPaneli.Yukseklik));
        _lblMesaj.Bounds = new Rectangle(p, y, ic, Math.Max(O(20), panelY - y - O(6)));

        int metinX = sol + ayar + O(20), metin = sag - metinX, metinIc = metin - 2 * p;
        _metinKarti.Bounds = new Rectangle(metinX, ust, metin, yukseklik);
        _lblMetin.Bounds = new Rectangle(p, p, metinIc - O(120), O(26));
        _lblSayac.Bounds = new Rectangle(metin - p - O(110), p, O(110), O(26));
        int altY = yukseklik - p - O(36);
        int paylas = Genislik(_btnWhatsApp), kopyala = O(130);
        _btnWhatsApp.Bounds = new Rectangle(metin - p - paylas, altY, paylas, O(36));
        _btnKopyala.Bounds = new Rectangle(_btnWhatsApp.Left - O(8) - kopyala, altY, kopyala, O(36));
        _lblBaglanti.Bounds = new Rectangle(p, altY - O(54), metinIc, O(46));
        _chkBaglanti.Bounds = new Rectangle(p, altY - O(82), O(240), O(24));
        _memo.Bounds = new Rectangle(p, p + O(34), metinIc, altY - O(92) - p - O(34));
    }
}
