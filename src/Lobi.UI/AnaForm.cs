using System.Runtime.InteropServices;
using DevExpress.LookAndFeel;
using DevExpress.Skins;
using DevExpress.Utils;
using DevExpress.XtraBars;
using DevExpress.XtraBars.FluentDesignSystem;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.UI.Formlar;
using Lobi.UI.Yardimcilar;
using Lobi.Web;

namespace Lobi.UI;

/// <summary>
/// Uygulamanın ana penceresi (Fluent kabuk): solda menü, sağda tek içerik alanı. Aynı anda bir ekran görünür;
/// açılan ekranlar saklanır, menüden ya da başlıktaki Geri düğmesinden kaldığı yerden sürer.
/// </summary>
public partial class AnaForm : FluentDesignForm
{
    /// <summary>Menüde yeri olmayan ekranlardan (fikstür, profil) en çok bu kadarı saklanır; fazlasının en eskisi kapanır.</summary>
    private const int EnCokAyrintiEkrani = 8;

    // Telefonlardan art arda gelen değişiklikler bu süre toplanır, ekran bir kez yenilenir. Canlı panel hemen,
    // bütün listeyi baştan yükleyen öteki ekranlar biraz daha seyrek yenilenir.
    private const int PanelBeklemeMs = 250;
    private const int EkranBeklemeMs = 1000;

    private readonly Dictionary<AccordionControlElement, (string Simge, Action Ac)> _menu;
    private readonly List<EkranKaydi> _ekranlar = new(); // en son gösterilen en sonda
    private readonly List<EkranKaydi> _gecmis = new(); // Geri düğmesinin sırası; bir ekran en çok bir kez
    private readonly LabelControl _lblBaslik = new() { AutoSizeMode = LabelAutoSizeMode.None, Dock = DockStyle.Top };
    private readonly System.Windows.Forms.Timer _webZamanlayici = new();
    private EkranKaydi? _etkin;
    private AccordionControlElement? _tiklananOge;
    private Bildirimler? _bildirimler;
    private SahneModuFormu? _sahne;
    private int _bekleyenBasvuru; // menüdeki Başvurular öğesinin rozeti
    private bool _webdenDegisti; // telefondan gelen, henüz ekrana yansımamış değişiklik var
    private bool _oyDegisti; // aynısı, yalnızca taraftar oyları için
    private bool _kapaniyor;

    public AnaForm()
    {
        InitializeComponent();
        IconOptions.Icon = Gorseller.UygulamaSimgesi;

        _menu = new()
        {
            [ogeAnaSayfa] = ("house", EkranAc<AnaSayfaFormu>),
            [ogeOyunlar] = ("gamepad-2", EkranAc<OyunlarFormu>),
            [ogeTakimlar] = ("shield", EkranAc<TakimlarFormu>),
            [ogeOyuncular] = ("user", EkranAc<OyuncularFormu>),
            [ogeTurnuvalar] = ("trophy", EkranAc<TurnuvalarFormu>),
            [ogeMaclar] = ("calendar-days", EkranAc<MaclarFormu>),
            [ogePuanTablosu] = ("list-ordered", EkranAc<PuanTablosuFormu>),
            [ogeKralliklar] = ("crown", EkranAc<KrallikFormu>),
            [ogeKarsilastir] = ("scale", () => MacOnuFormu.Ac(this)),
            [ogeBasvurular] = ("inbox", EkranAc<BasvurularFormu>),
            [ogePaylasim] = ("qr-code", EkranAc<PaylasimFormu>),
            [ogeDuyuru] = ("megaphone", EkranAc<DuyuruFormu>),
            [ogeAiSpiker] = ("mic", EkranAc<AiSpikerFormu>),
            [ogeAiTahmin] = ("sparkles", () => MacOnuFormu.Ac(this)),
            [ogeRaporlar] = ("file-text", EkranAc<RaporlarFormu>),
            [ogeAyarlar] = ("settings", EkranAc<AyarlarFormu>)
        };

        // Küçük ya da çok büyütülmüş ekranda pencere ekrandan büyük olmaya zorlanmasın.
        var enAz = LogicalToDeviceUnits(new Size(1024, 640));
        var calismaAlani = Screen.PrimaryScreen?.WorkingArea.Size ?? enAz;
        MinimumSize = new Size(Math.Min(enAz.Width, calismaAlani.Width), Math.Min(enAz.Height, calismaAlani.Height));
        solPanel.Width = LogicalToDeviceUnits(216);
        altMenu.Height = LogicalToDeviceUnits(42); // 1366x768 ekranda üstteki menü kaydırmadan sığsın
        foreach (var oge in _menu.Keys)
            oge.ImageOptions.SvgImageSize = new Size(16, 16); // yalnızca satır yüksekliğini belirler; MenuCizici 18 piksel çizer
        // Bu aralık ve yazı da yükseklik içindir: varsayılanla menü 768 piksellik ekrana sığmaz. Grup adını MenuCizici çizer.
        menu.DistanceBetweenRootGroups = 0;
        menu.Appearance.Group.Normal.Font = menu.Appearance.Group.Hovered.Font = menu.Appearance.Group.Pressed.Font = new Font("Segoe UI", 6f);

        _lblBaslik.Height = LogicalToDeviceUnits(48);
        _lblBaslik.Padding = new Padding(8, 0, 0, 0); // ekranların ilk düğmesi de 8 pikselden başlar
        _lblBaslik.Appearance.Font = Tema.BaslikYazisi(21f);
        _lblBaslik.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        icerik.Controls.Add(_lblBaslik);
        icerik.Paint += IcerikCizgisi;

        TemayiUygula();
        EventHandler temaDegisti = (_, _) => TemayiUygula();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        VeriOlaylari.Degisti += VeriDegisti;
        DegisiklikYayini.Degisti += WebdenDegisti;
        WebYayini.Ortak.Degisti += YayinDegisti;
        _webZamanlayici.Tick += (_, _) => WebDegisikliginiYansit();
        Activated += (_, _) => BeginInvoke(ArkadaKalaniYansit); // sahne başka ekrana taşınmış olabilir
        FormClosed += (_, _) =>
        {
            WebYayini.Ortak.Degisti -= YayinDegisti;
            UykuEngeli.Kaldir();
            UserLookAndFeel.Default.StyleChanged -= temaDegisti;
            VeriOlaylari.Degisti -= VeriDegisti;
            DegisiklikYayini.Degisti -= WebdenDegisti;
            _webZamanlayici.Dispose();
            _bildirimler?.Dispose();
        };

        Load += (_, _) =>
        {
            // Bildirimler, bu andan önceki maç olaylarını yeni saymamak için uygulama açılırken kurulur.
            Islem.Guvenli(this, () => _bildirimler = new Bildirimler(this));
            BekleyenBasvurulariSay();
            EkranAc<AnaSayfaFormu>();
        };
    }

    /// <summary>Bir ekranı içerik alanında açar; zaten açıksa ona geçer.</summary>
    public void EkranAc<TForm>() where TForm : Form, new() => EkranGoster(_ => true, () => new TForm(), out _);

    /// <summary>
    /// Koşula uyan açık ekrana geçer, yoksa yenisini açar. Aynı türden birden çok ekran olabilen
    /// (her turnuvanın fikstürü, her takımın profili) ya da açılırken bilgi alan ekranlar bunu kullanır.
    /// </summary>
    /// <param name="yeni">Ekran bu çağrıda açıldıysa true.</param>
    public TForm EkranGoster<TForm>(Func<TForm, bool> kosul, Func<TForm> olustur, out bool yeni) where TForm : Form
    {
        var kayit = _ekranlar.FirstOrDefault(k => k.Form is TForm form && kosul(form));
        yeni = kayit is null;
        kayit ??= EkranEkle(olustur());

        // Menüden açıldıysa o öğe, menüde yeri olan ekransa kendi öğesi, ayrıntı ekranıysa geldiği yer seçili kalır.
        kayit.Oge = _tiklananOge ?? VarsayilanOge(kayit.Form) ?? _etkin?.Oge;
        if (_etkin is not null && _etkin != kayit)
        {
            _gecmis.Remove(_etkin);
            _gecmis.Add(_etkin);
        }

        Goster(kayit);
        FazlaEkranlariKapat();
        return (TForm)kayit.Form;
    }

    /// <summary>
    /// Sahne modunu ana pencerenin bulunduğu ekranda açar. Görünen ekran neyi gösteriyorsa sahne de onunla başlar:
    /// eleme fikstüründe ağaç, canlı panelde o maç, krallıklarda o tablo; ötekilerde canlı skor.
    /// </summary>
    public void SahneAc()
    {
        var istek = _etkin?.Form switch
        {
            CanliMacFormu panel => new SahneIstegi(SahneGorunumu.Skor, MacId: panel.MacId),
            FiksturFormu { AgacTurnuvaId: int turnuva } => new SahneIstegi(SahneGorunumu.Agac, TurnuvaId: turnuva),
            KrallikFormu { Gosterilen: var (oyun, kod) } => new SahneIstegi(SahneGorunumu.Krallik, OyunId: oyun, KrallikKodu: kod),
            _ => new SahneIstegi(SahneGorunumu.Skor)
        };
        if (_sahne is not null)
        {
            _sahne.Goster(istek);
            _sahne.Activate();
            return;
        }

        var sahne = new SahneModuFormu(istek) { Bounds = Screen.FromControl(this).Bounds };
        sahne.FormClosed += (_, _) => SahneKapandi();
        _sahne = sahne;
        if (_bildirimler is not null)
            _bildirimler.Sessiz = true;
        try
        {
            sahne.Show(this);
        }
        catch
        {
            // Sahne açılamadıysa kabuk "sahne açık" sanmasın: F11 yeniden denenebilir, bildirimler susmaz.
            SahneKapandi();
            sahne.Dispose();
            throw;
        }

        // Windows iletisi içinde oluşan hata buraya fırlatılmaz, sahne görünmeden kalır.
        if (_sahne == sahne && !sahne.Visible)
        {
            SahneKapandi();
            sahne.Dispose();
        }

        UykuyuAyarla();
    }

    /// <summary>Sahne modu açık mı.</summary>
    internal bool SahneAcik => _sahne is not null;

    private void SahneKapandi()
    {
        _sahne = null;
        if (_bildirimler is not null)
            _bildirimler.Sessiz = false;
        UykuyuAyarla();
        if (_kapaniyor)
            return;
        Activate();
        BeginInvoke(ArkadaKalaniYansit); // önce sahne kaybolsun, sonra ekran bir kez yenilensin
    }

    /// <summary>
    /// Sahne bu pencerenin üstünü kaplıyor mu. Öyleyse arkadaki ekranlar telefondan gelen her değişiklikte boşuna
    /// yenilenmez; ana pencere başka bir ekrana taşındıysa yenilenmeyi sürdürür.
    /// </summary>
    private bool SahneArkasinda => _sahne is { IsDisposed: false } sahne
        && Screen.FromControl(sahne).DeviceName == Screen.FromControl(this).DeviceName;

    /// <summary>Sahne açıkken biriken değişiklikleri görünen ekrana bir kez yansıtır.</summary>
    private void ArkadaKalaniYansit()
    {
        // Zamanlayıcı çalışıyorsa sıradaki yenilemeyi zaten o yapacaktır.
        if (!_kapaniyor && !SahneArkasinda && !_webZamanlayici.Enabled && (_webdenDegisti || _oyDegisti))
            WebDegisikliginiYansit();
    }

    /// <summary>Sahne açıkken ekran kararmaz, telefonlar bağlanabiliyorken bilgisayar uyumaz.</summary>
    private void UykuyuAyarla() =>
        UykuEngeli.Ayarla(ekran: SahneAcik && !_kapaniyor, sistem: WebYayini.Ortak.TelefonaAcik && !_kapaniyor);

    private void YayinDegisti()
    {
        try
        {
            BeginInvoke(UykuyuAyarla);
        }
        catch (InvalidOperationException)
        {
            // Pencere henüz açılmadı ya da kapandı.
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.F11)
            return base.ProcessCmdKey(ref msg, keyData);
        if (!SahneModuFormu.TusBasiliTutuluyor(msg))
            Islem.Guvenli(this, SahneAc);
        return true;
    }

    private AccordionControlElement? VarsayilanOge(Form form) => form switch
    {
        AnaSayfaFormu => ogeAnaSayfa,
        OyunlarFormu => ogeOyunlar,
        TakimlarFormu => ogeTakimlar,
        OyuncularFormu => ogeOyuncular,
        TurnuvalarFormu => ogeTurnuvalar,
        MaclarFormu => ogeMaclar,
        PuanTablosuFormu => ogePuanTablosu,
        KrallikFormu => ogeKralliklar,
        MacOnuFormu => ogeKarsilastir,
        BasvurularFormu => ogeBasvurular,
        PaylasimFormu => ogePaylasim,
        DuyuruFormu => ogeDuyuru,
        AiSpikerFormu => ogeAiSpiker,
        RaporlarFormu => ogeRaporlar,
        AyarlarFormu => ogeAyarlar,
        _ => null
    };

    private EkranKaydi EkranEkle(Form form)
    {
        var kayit = new EkranKaydi(form);
        form.TopLevel = false;
        form.FormBorderStyle = FormBorderStyle.None;
        form.Dock = DockStyle.Fill;
        form.FormClosed += (_, _) => EkranKapandi(kayit);
        form.TextChanged += (_, _) => BasligiYaz();
        _ekranlar.Add(kayit);
        icerik.Controls.Add(form);
        return kayit;
    }

    /// <summary>Ekranı öne getirir, öncekini gizler. Gizliyken veri değiştiyse önce yeniler.</summary>
    private void Goster(EkranKaydi kayit)
    {
        var onceki = _etkin;
        _etkin = kayit;
        _gecmis.Remove(kayit);
        _ekranlar.Remove(kayit);
        _ekranlar.Add(kayit);

        // Başlığını kendi çizen ekranların kenar boşluğu da kendindedir; ötekilere boşluğu kabuk verir.
        bool kendiBasligi = kayit.Form is IKendiBasligi;
        int yan = LogicalToDeviceUnits(kendiBasligi ? 2 : 16);
        icerik.Padding = new Padding(yan, LogicalToDeviceUnits(8), kendiBasligi ? 0 : yan, kendiBasligi ? 0 : LogicalToDeviceUnits(14));
        _lblBaslik.Visible = !kendiBasligi;
        BasligiYaz();

        // Kaydı silinmiş bir ekran yüklenirken kendini kapatır; Show bunun için hata verir ama o sırada önceki
        // ekran çoktan gösterilmiştir.
        try
        {
            kayit.Form.Show();
        }
        catch (ObjectDisposedException) when (kayit.Form.IsDisposed)
        {
        }

        if (kayit.Form.IsDisposed || _etkin != kayit)
            return;

        kayit.Form.BringToFront(); // Dock.Fill en önde olmalı ki üstteki başlığa yer kalsın
        KaydirmaCubugunuBoya(kayit.Form);
        if (onceki is not null && onceki != kayit)
            onceki.Form.Hide();

        menu.SelectedElement = kayit.Oge == ogeAyarlar ? null : kayit.Oge;
        altMenu.SelectedElement = kayit.Oge == ogeAyarlar ? ogeAyarlar : null;
        menu.Invalidate();
        altMenu.Invalidate();
        GeriDugmesiniGuncelle();
        kayit.Form.Select();

        if (kayit.Bayat)
            Yenile(kayit);
    }

    private void BasligiYaz() => _lblBaslik.Text = _etkin?.Form.Text;

    private void EkranKapandi(EkranKaydi kayit)
    {
        _ekranlar.Remove(kayit);
        _gecmis.Remove(kayit);
        if (_kapaniyor)
            return;

        if (_etkin == kayit)
        {
            _etkin = null;
            if (_gecmis.LastOrDefault() is { } onceki)
                Goster(onceki);
            else
                EkranAc<AnaSayfaFormu>();
        }

        GeriDugmesiniGuncelle();
    }

    private void GeriDugmesiniGuncelle()
    {
        var renk = TasarimRenkleri.Secili;
        bbiGeri.Enabled = _gecmis.Count > 0;
        bbiGeri.ImageOptions.SvgImage = Simgeler.Cizgi("arrow-left", bbiGeri.Enabled ? renk.Metin : renk.Cizgi);
    }

    private void FazlaEkranlariKapat()
    {
        var ayrintilar = _ekranlar
            .Where(k => k != _etkin && VarsayilanOge(k.Form) is null && k.Form is not IYarimIs { YarimIsVar: true })
            .ToList();
        foreach (var kayit in ayrintilar.Take(ayrintilar.Count - EnCokAyrintiEkrani))
            kayit.Form.Close();
    }

    /// <summary>
    /// Bir ekranda veri değişince görünen ekranı hemen, gizli olanları yeniden açıldıklarında yeniler
    /// (örn. takım silinince Oyuncular listesi, turnuva silinince onun fikstürü).
    /// </summary>
    private void VeriDegisti(object? gonderen, EventArgs e)
    {
        if (SahneArkasinda)
        {
            _webdenDegisti = true; // sahne kapanınca hepsi birlikte yenilenir
            return;
        }

        foreach (var kayit in _ekranlar.Where(k => k.Form != gonderen).ToList())
        {
            if (kayit == _etkin)
                Yenile(kayit);
            else
                kayit.Bayat = true;
        }

        BekleyenBasvurulariSay();
    }

    /// <summary>Menüdeki Başvurular rozetini günceller; sayılamazsa eski sayı kalır.</summary>
    private void BekleyenBasvurulariSay()
    {
        try
        {
            _bekleyenBasvuru = new KayitServisi().KayitTurnuvalari().Sum(t => t.Bekleyen);
            menu.Invalidate();
        }
        catch (Exception hata)
        {
            System.Diagnostics.Trace.TraceError($"Bekleyen başvurular sayılamadı: {hata}");
        }
    }

    /// <summary>
    /// Telefondan gelen bir değişiklik kaydedilince web sunucusunun iş parçacığında çalışır; yalnızca arayüze
    /// haber bırakır. Masaüstünün kendi değişiklikleri <see cref="VeriOlaylari"/> ile zaten yansır; bildirimler
    /// yalnızca hangi maç olayının görüldüğünü bilmek için onları da alır.
    /// </summary>
    private void WebdenDegisti(Degisiklik degisiklik)
    {
        if (!degisiklik.Webden && degisiklik.Tur != DegisiklikTuru.MacOlayi)
            return;

        try
        {
            BeginInvoke(() =>
            {
                if (_kapaniyor)
                    return;
                _bildirimler?.Isle(degisiklik);
                if (degisiklik.Webden)
                    YansitmayiPlanla(oy: degisiklik.Tur == DegisiklikTuru.Oy);
            });
        }
        catch (InvalidOperationException)
        {
            // Pencere bu arada kapandı; gösterilecek ekran yok.
        }
    }

    /// <summary>
    /// Yenilemeyi zamanlayıcıya bırakır. Taraftar oyları ve tepkiler sık gelir; yalnızca oyları gösteren ekranı ilgilendirir.
    /// </summary>
    private void YansitmayiPlanla(bool oy)
    {
        if (oy)
        {
            GizliOyEkranlariniIsaretle();
            if (_etkin?.Form is not IOylariGosteren)
                return;
            _oyDegisti = true;
        }
        else
        {
            _webdenDegisti = true;
        }

        if (_webZamanlayici.Enabled || SahneArkasinda)
            return;
        _webZamanlayici.Interval = oy || _etkin?.Form is CanliMacFormu or BasvurularFormu ? PanelBeklemeMs : EkranBeklemeMs;
        _webZamanlayici.Start();
    }

    private void GizliOyEkranlariniIsaretle()
    {
        foreach (var kayit in _ekranlar.Where(k => k != _etkin && k.Form is IOylariGosteren))
            kayit.Bayat = true;
    }

    /// <summary>Yalnızca oylar değiştiyse ekranın tamamı değil oy bölümü yenilenir; açık listelere ve odağa dokunmaz.</summary>
    private void OylariYansit()
    {
        _oyDegisti = false;
        GizliOyEkranlariniIsaretle(); // oy gelirken görünen ekran bu arada gizlenmiş olabilir
        if (_etkin?.Form is not IOylariGosteren ekran)
            return;
        try
        {
            ekran.OylariYenile();
        }
        catch (Exception hata)
        {
            _etkin.Bayat = true;
            System.Diagnostics.Trace.TraceError($"Taraftar oyları yenilenemedi: {hata}");
        }
    }

    /// <summary>
    /// Görünen ekranı odağa ve yazılana dokunmadan yeniler, gizlileri yeniden açılınca yenilenecek diye işaretler.
    /// Ekranda yarım iş ya da açık bir liste varsa bekler, bitince yeniler. Bildirimlerin sırası önemli değildir:
    /// ekranlar her zaman veritabanındaki son hali okur.
    /// </summary>
    private void WebDegisikliginiYansit()
    {
        _webZamanlayici.Stop();
        if (SahneArkasinda)
            return; // işaretler durur; sahne kapanınca ArkadaKalaniYansit bir kez yeniler
        if (_oyDegisti)
            OylariYansit();
        if (!_webdenDegisti)
            return;

        _webdenDegisti = false;
        BekleyenBasvurulariSay();
        foreach (var kayit in _ekranlar)
            kayit.Bayat = true;
        // Rapor önizlemesi her golde baştan üretilip ilk sayfaya dönmesin; yeniden açılınca yenilenir.
        if (_etkin is not { } etkin || etkin.Form is RaporlarFormu)
            return;

        // Canlı panel hiç beklemez: yenilenirken giriş alanlarına ve açık listelerine dokunmaz.
        bool bekle = etkin.Form is not CanliMacFormu
            && (etkin.Form is IYarimIs { YarimIsVar: true } || AcikListeVar(etkin.Form));
        if (bekle || !Yenile(etkin, sessiz: true))
        {
            _webdenDegisti = true;
            _webZamanlayici.Interval = EkranBeklemeMs;
            _webZamanlayici.Start();
        }
    }

    /// <summary>Kullanıcı bir seçim listesini açmışsa yenileme listeyi elinden kapatır.</summary>
    private static bool AcikListeVar(Control kontrol) =>
        kontrol is PopupBaseEdit { IsPopupOpen: true } || kontrol.Controls.Cast<Control>().Any(AcikListeVar);

    /// <summary>Ekranı yeniler; başarısızsa ekran bayat kalır ve false döner.</summary>
    /// <param name="sessiz">Hata penceresi açılmaz: kullanıcının başlatmadığı bir yenileme işini bölmemelidir.</param>
    private bool Yenile(EkranKaydi kayit, bool sessiz = false)
    {
        try
        {
            (kayit.Form as IYenilenebilir)?.VerileriYenile();
            kayit.Bayat = false;
            return true;
        }
        catch (Exception ex)
        {
            kayit.Bayat = true;
            if (sessiz)
            {
                System.Diagnostics.Trace.TraceError($"Ekran yenilenemedi: {ex}");
                return false;
            }

            XtraMessageBox.Show(this, "Ekran yenilenemedi:\n\n" + ex.Message, "Hata",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    /// <summary>
    /// Ekranlar artık MDI penceresi olmadığı için kapanış soruları (kaydedilmemiş özet, biyografi) burada sorulur.
    /// Kullanıcı vazgeçerse ilgili ekran görünür kalır ve uygulama kapanmaz.
    /// </summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        foreach (var kayit in _ekranlar.Where(k => k.Form is IYarimIs { YarimIsVar: true }).ToList())
        {
            Goster(kayit);
            kayit.Form.Close();
            if (kayit.Form.IsDisposed)
                continue;
            e.Cancel = true;
            return;
        }

        base.OnFormClosing(e);
        if (e.Cancel)
            return;

        _kapaniyor = true;
        foreach (var kayit in _ekranlar.ToList())
            kayit.Form.Close();
    }

    private void menu_ElementClick(object sender, ElementClickEventArgs e)
    {
        if (!_menu.TryGetValue(e.Element, out var oge))
            return;

        _tiklananOge = e.Element;
        try
        {
            Islem.Guvenli(this, oge.Ac);
        }
        finally
        {
            _tiklananOge = null;
        }
    }

    private void bbiGeri_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (_gecmis.LastOrDefault() is { } onceki)
            Goster(onceki);
    }

    private void menu_CustomDrawElement(object sender, CustomDrawElementEventArgs e) =>
        MenuCizici.Ciz(e, _etkin?.Oge == e.Element, DeviceDpi / 96f, e.Element == ogeBasvurular ? _bekleyenBasvuru : 0);

    private void TemayiUygula()
    {
        var renk = TasarimRenkleri.Secili;
        foreach (var (oge, (simge, _)) in _menu)
            oge.ImageOptions.SvgImage = Simgeler.Cizgi(simge, renk.Metin2);
        GeriDugmesiniGuncelle();
        bsiAltBaslik.ItemAppearance.Normal.ForeColor = renk.Metin2;
        var zemin = CommonSkins.GetSkin(UserLookAndFeel.Default).Colors.GetColor(CommonColors.Control);
        solPanel.BackColor = menu.BackColor = altMenu.BackColor = zemin;
        if (_etkin is not null)
            KaydirmaCubugunuBoya(_etkin.Form);
        menu.Invalidate();
        altMenu.Invalidate();
        icerik.Invalidate();
    }

    /// <summary>İçerik alanının sol ve üst kenarındaki ince çizgi, sol üst köşesi yuvarlak.</summary>
    private void IcerikCizgisi(object? sender, PaintEventArgs e)
    {
        int kose = LogicalToDeviceUnits(12);
        var alan = new RectangleF(0.5f, 0.5f, icerik.Width + 2 * kose, icerik.Height + 2 * kose);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var yol = CizimKontrolu.Yuvarlak(alan, kose);
        using var kalem = new Pen(TasarimRenkleri.Secili.Cizgi);
        e.Graphics.DrawPath(kalem, yol);
    }

    /// <summary>
    /// Kendi kayan ekranlar (ana sayfa, profiller) Windows'un kaydırma çubuğunu kullanır; koyu temada o da koyu olsun.
    /// </summary>
    private static void KaydirmaCubugunuBoya(Form form) =>
        _ = SetWindowTheme(form.Handle, Tema.KoyuMu ? "DarkMode_Explorer" : "Explorer", null);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr pencere, string uygulama, string? kimlikler);

    /// <summary>Açık bir ekran, menüde ona ait seçili öğe ve gizliyken verisinin eskiyip eskimediği.</summary>
    private sealed class EkranKaydi(Form form)
    {
        public Form Form { get; } = form;

        public AccordionControlElement? Oge { get; set; }

        public bool Bayat { get; set; }
    }
}
