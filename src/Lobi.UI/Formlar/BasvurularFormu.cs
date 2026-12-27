using DevExpress.LookAndFeel;
using DevExpress.Utils.Menu;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using Lobi.Web;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Formlar;

/// <summary>
/// Kaydı süren turnuvanın ekranı: onaylanan takımlar, bekleyen başvurular ve kayıt bağlantısı. Telefondan gelen
/// başvurular kendiliğinden görünür; yenileme var olan kartların yerini değiştirmez.
/// </summary>
public class BasvurularFormu : XtraForm, IYenilenebilir, IKendiBasligi
{
    private readonly WebYayini _yayin = WebYayini.Ortak;
    private readonly KayitServisi _servis = new();
    private readonly LabelControl _lblBaslik = Baslik("Başvurular", 21f);
    private readonly LabelControl _lblAlt = Etiket();
    private readonly LookUpEdit _lkpTurnuva = new();
    private readonly SimpleButton _btnDuyuru;
    private readonly SimpleButton _btnKapat;

    private readonly LabelControl _lblOnaylanan = Baslik("Onaylanan takımlar");
    private readonly LabelControl _lblDurum = Etiket();
    private readonly List<TakimKarosu> _karolar = new();
    private readonly ToolTip _ipucu = new();
    private readonly LabelControl _lblBekleyen = Baslik("Bekleyenler");
    private readonly XtraScrollableControl _kartAlani = new();
    private readonly LabelControl _lblBekleyenYok = Paragraf();
    private readonly List<BasvuruKarti> _kartlar = new();

    private readonly LabelControl _lblKayit = Baslik("Kayıt bağlantısı");
    private readonly KartPaneli _kayitKarti = new();
    private readonly QrGorunumu _qr = new();
    private readonly LabelControl _lblKayitAciklama = Paragraf();
    private readonly YayinPaneli _panel;
    private readonly SimpleButton _btnKopyala;
    private readonly SimpleButton _btnWhatsApp;
    private readonly SimpleButton _btnKayitlariAc;

    private readonly LabelControl _lblBos = Paragraf(
        "Kaydı süren turnuva yok. Turnuva kurarken \"Kayıtla topla\"yı seçersen kaptanlar takımlarını telefondan kurar, başvurular buraya düşer.");
    private readonly SimpleButton _btnYeniTurnuva;

    private int? _turnuvaId;
    private KayitOzeti? _ozet;
    private bool _yukleniyor;

    public BasvurularFormu()
    {
        Text = "Başvurular";
        _btnDuyuru = Dugme(this, "Duyuru yaz", () => DuyuruFormu.Ac(ParentForm, _turnuvaId));
        _btnKapat = Dugme(this, "Kayıtları kapat ve fikstürü oluştur", KayitlariKapat);
        _btnKopyala = Dugme(this, "Kopyala", Kopyala);
        _btnWhatsApp = Dugme(this, "WhatsApp", WhatsAppTaPaylas);
        _btnKayitlariAc = Dugme(this, "Kayıtları aç", KayitlariAc);
        _btnYeniTurnuva = Dugme(this, "Yeni turnuva", YeniTurnuva);

        _lkpTurnuva.Properties.ValueMember = nameof(KayitTurnuvasi.Id);
        _lkpTurnuva.Properties.DisplayMember = nameof(KayitTurnuvasi.Ad);
        _lkpTurnuva.Properties.Columns.Add(new LookUpColumnInfo(nameof(KayitTurnuvasi.Ad), "Turnuva", 180));
        _lkpTurnuva.Properties.Columns.Add(new LookUpColumnInfo(nameof(KayitTurnuvasi.OyunAdi), "Oyun", 120));
        _lkpTurnuva.Properties.Columns.Add(new LookUpColumnInfo(nameof(KayitTurnuvasi.Bekleyen), "Bekleyen", 60));
        _lkpTurnuva.Properties.PopupWidth = LogicalToDeviceUnits(380);
        _lkpTurnuva.Properties.AutoHeight = false;
        _lkpTurnuva.Properties.ShowFooter = false;
        _lkpTurnuva.AccessibleName = "Turnuva";
        _lkpTurnuva.EditValueChanged += (_, _) =>
        {
            if (_yukleniyor || _lkpTurnuva.EditValue is not int id)
                return;
            _turnuvaId = id;
            Islem.Guvenli(this, VerileriYenile);
        };

        _panel = new YayinPaneli(_yayin);
        _panel.DurumDegisti += BaglantiyiGoster;
        _kayitKarti.Controls.AddRange(new Control[] { _qr, _lblKayitAciklama, _panel, _btnKopyala, _btnWhatsApp, _btnKayitlariAc });
        _kartAlani.Controls.Add(_lblBekleyenYok);
        Controls.AddRange(new Control[]
        {
            _lblBaslik, _lblAlt, _lkpTurnuva, _btnDuyuru, _btnKapat, _lblOnaylanan, _lblDurum, _lblBekleyen, _kartAlani,
            _lblKayit, _kayitKarti, _lblBos, _btnYeniTurnuva
        });

        TemayiUygula();
        Resize += (_, _) => Yerlestir();
        Load += (_, _) => Islem.Guvenli(this, VerileriYenile);
        EventHandler temaDegisti = (_, _) => TemayiUygula();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        FormClosed += (_, _) =>
        {
            UserLookAndFeel.Default.StyleChanged -= temaDegisti;
            _ipucu.Dispose();
        };
    }

    /// <summary>Başvurular ekranını açar; <paramref name="turnuvaId"/> verilirse o turnuvayı gösterir.</summary>
    public static void Ac(Form? anaForm, int turnuvaId)
    {
        if (anaForm is not AnaForm kabuk)
            return;
        if (new KayitServisi().Ozet(turnuvaId) is null)
            throw new DogrulamaHatasi("Bu turnuvanın kaydı yok: fikstürü oluşturulmuş ya da turnuva silinmiş.");

        var form = kabuk.EkranGoster(_ => true, () => new BasvurularFormu { _turnuvaId = turnuvaId }, out bool yeni);
        if (yeni)
            return;
        form._turnuvaId = turnuvaId;
        form.VerileriYenile();
    }

    public void VerileriYenile()
    {
        var turnuvalar = _servis.KayitTurnuvalari();
        if (turnuvalar.All(t => t.Id != _turnuvaId))
        {
            // Seçili turnuva yoksa önce bekleyen başvurusu olan gelir.
            _turnuvaId = (turnuvalar.FirstOrDefault(t => t.Bekleyen > 0) ?? turnuvalar.FirstOrDefault())?.Id;
        }

        _ozet = _turnuvaId is int id ? _servis.Ozet(id) : null;

        _yukleniyor = true;
        try
        {
            if (_lkpTurnuva.Properties.DataSource is not List<KayitTurnuvasi> mevcut || !mevcut.SequenceEqual(turnuvalar))
                _lkpTurnuva.Properties.DataSource = turnuvalar;
            _lkpTurnuva.Properties.DropDownRows = Math.Clamp(turnuvalar.Count, 1, 10);
            _lkpTurnuva.EditValue = _turnuvaId;
        }
        finally
        {
            _yukleniyor = false;
        }

        _lkpTurnuva.Visible = turnuvalar.Count > 1;
        Goster();
        BaglantiyiGoster();
        Yerlestir();
    }

    private void Goster()
    {
        bool var = _ozet is not null;
        foreach (var kontrol in new Control[] { _btnDuyuru, _btnKapat, _lblOnaylanan, _lblDurum, _lblBekleyen, _kartAlani, _lblKayit, _kayitKarti })
            kontrol.Visible = var;
        _lblBos.Visible = _btnYeniTurnuva.Visible = !var;
        if (_ozet is not { } ozet)
        {
            _lblBaslik.Text = "Başvurular";
            _lblAlt.Text = string.Empty;
            KarolariHazirla(0);
            KartlariEsle([], 0);
            return;
        }

        var t = ozet.Turnuva;
        _lblBaslik.Text = $"{t.Ad} başvuruları";
        _lblAlt.Text = $"{t.Oyun.Ad}, {t.FormatAdi.ToLower(new System.Globalization.CultureInfo("tr-TR"))}, {ozet.Kontenjan} takım";
        _lblDurum.Text = ozet.DurumMetni;
        _btnKapat.Enabled = ozet.Kapatilabilir;
        Boya(_btnKapat, null, ana: true);

        KarolariHazirla(Math.Max(ozet.Kontenjan, ozet.OnayliSayisi));
        var takimlar = t.Katilimcilar.OrderBy(k => k.Sira).Select(k => k.Takim).ToList();
        for (int i = 0; i < _karolar.Count; i++)
        {
            _karolar[i].Takim = i < takimlar.Count ? takimlar[i] : null;
            _ipucu.SetToolTip(_karolar[i], i < takimlar.Count ? $"{takimlar[i].Ad}: profil ya da turnuvadan çıkarma için tıkla" : null);
        }

        _lblBekleyen.Text = ozet.Bekleyenler.Count == 0 ? "Bekleyenler" : $"Bekleyenler ({ozet.Bekleyenler.Count})";
        KartlariEsle(ozet.Bekleyenler, ozet.KadroSiniri);
        _lblBekleyenYok.Visible = ozet.Bekleyenler.Count == 0;
        _lblBekleyenYok.Text = ozet.KayitAnahtari is null
            ? "Kayıtları açınca kaptanların başvuruları burada görünür."
            : "Bekleyen başvuru yok. Kaptanlar kayıt bağlantısından başvurunca burada görünür.";
    }

    private void KarolariHazirla(int sayi)
    {
        while (_karolar.Count > sayi)
        {
            var fazla = _karolar[^1];
            _karolar.RemoveAt(_karolar.Count - 1);
            fazla.Dispose();
        }

        while (_karolar.Count < sayi)
        {
            var karo = new TakimKarosu();
            karo.Click += (_, _) => TakimMenusu(karo);
            _karolar.Add(karo);
            Controls.Add(karo);
        }
    }

    /// <summary>Kartları başvurularla eşler: süren başvurunun kartı aynı nesne kalır, böylece odak ve tıklama kaybolmaz.</summary>
    private void KartlariEsle(IReadOnlyList<BekleyenBasvuru> basvurular, int kadroSiniri)
    {
        foreach (var kart in _kartlar.Where(k => basvurular.All(b => b.BasvuruId != k.BasvuruId)).ToList())
        {
            _kartlar.Remove(kart);
            // Onayla düğmesinin kendi tıklaması sürüyor olabilir; kart hemen gizlenir, sonra silinir.
            kart.Visible = false;
            _kartAlani.Controls.Remove(kart);
            BeginInvoke(kart.Dispose);
        }

        for (int i = 0; i < basvurular.Count; i++)
        {
            var kart = _kartlar.FirstOrDefault(k => k.BasvuruId == basvurular[i].BasvuruId);
            if (kart is not null)
            {
                kart.Goster(basvurular[i], kadroSiniri);
                continue;
            }

            kart = new BasvuruKarti(basvurular[i], kadroSiniri, Onayla, Reddet);
            _kartlar.Insert(Math.Min(i, _kartlar.Count), kart);
            _kartAlani.Controls.Add(kart);
        }
    }

    private void BaglantiyiGoster()
    {
        string? anahtar = _ozet?.KayitAnahtari;
        bool acik = anahtar is not null;
        foreach (var kontrol in new Control[] { _qr, _panel, _btnKopyala, _btnWhatsApp })
            kontrol.Visible = acik;
        _btnKayitlariAc.Visible = !acik;
        Boya(_btnKayitlariAc, "qr-code", ana: true);
        _lblKayitAciklama.Text = acik
            ? "Kaptan okutur, takımını kurar ve oyuncularını çağırır."
            : "Kayıtları açınca bir karekod ve bağlantı oluşur. Kaptan okutur, takımını kurar ve oyuncularını çağırır; başvuru onayına düşer.";

        string? telefon = anahtar is null ? null : _yayin.TelefonBaglantisi(ErisimTuru.Kayit, anahtar);
        _qr.Goster(telefon, _ozet is null ? string.Empty : $"{_ozet.Turnuva.Ad}: takımını kaydet");
        _btnKopyala.Enabled = acik && _yayin.SunucuCalisiyor;
        _btnKopyala.Text = "Kopyala";
        _btnWhatsApp.Enabled = telefon is not null;
        Boya(_btnKopyala, "copy");
        Boya(_btnWhatsApp, "message-circle");
    }

    private void KayitlariAc()
    {
        if (_turnuvaId is not int id)
            return;
        _servis.KayitlariAc(id);
        Degisti();
    }

    private void Kopyala()
    {
        if (_ozet?.KayitAnahtari is not { } anahtar || _yayin.Baglanti(ErisimTuru.Kayit, anahtar) is not { } baglanti)
            return;
        Paylas.Kopyala(baglanti);
        _btnKopyala.Text = "Kopyalandı";
    }

    private void WhatsAppTaPaylas()
    {
        if (_ozet is { KayitAnahtari: { } anahtar } ozet && _yayin.TelefonBaglantisi(ErisimTuru.Kayit, anahtar) is { } baglanti)
            Paylas.WhatsApp(AiDuyuruServisi.BaglantiEkle(HazirMesaj.Kayit(ozet.Turnuva.Ad), baglanti));
    }

    private void Onayla(BekleyenBasvuru basvuru)
    {
        try
        {
            _servis.Onayla(basvuru.BasvuruId);
        }
        finally
        {
            Degisti(); // onaylanamadıysa da ekran güncel hali göstersin (başvuru bu arada değişmiş olabilir)
        }
    }

    private void Reddet(BekleyenBasvuru basvuru)
    {
        if (!Sor($"{basvuru.TakimAdi} başvurusu reddedilsin mi? Takımın davet bağlantısı kapanır."))
            return;
        _servis.Reddet(basvuru.BasvuruId);
        Degisti();
    }

    private void TakimMenusu(TakimKarosu karo)
    {
        if (karo.Takim is not { } takim)
            return;
        var menu = new DXPopupMenu();
        menu.Items.Add(new DXMenuItem("Takım profili", (_, _) => Islem.Guvenli(this, () => TakimProfiliFormu.Ac(ParentForm, takim.Id))));
        menu.Items.Add(new DXMenuItem("Takımı turnuvadan çıkar", (_, _) => Islem.Guvenli(this, () => TakimiCikar(takim))));
        MenuManagerHelper.ShowMenu(menu, UserLookAndFeel.Default, null, karo, new Point(0, karo.Height));
    }

    private void TakimiCikar(Takim takim)
    {
        if (_turnuvaId is not int id
            || !Sor($"{takim.Ad} turnuvadan çıkarılsın mı? Takım ve oyuncuları silinmez; istersen Takımlar ekranından yeniden davet edebilirsin."))
            return;
        _servis.TakimiCikar(id, takim.Id);
        Degisti();
    }

    private void KayitlariKapat()
    {
        if (_ozet is not { } ozet)
            return;

        string bekleyen = ozet.Bekleyenler.Count == 0 ? string.Empty : $"\n\nBekleyen {ozet.Bekleyenler.Count} başvuru reddedilmiş olacak.";
        var cevap = XtraMessageBox.Show(this,
            $"Kayıtlar kapanacak ve {ozet.OnayliSayisi} takımla fikstür oluşturulacak.{bekleyen}\n\n" +
            "Eşleşmeler kura ile belirlensin mi?\nHayır dersen takımların onay sırası kullanılır.",
            "Kayıtları kapat", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (cevap == DialogResult.Cancel)
            return;

        int id = ozet.Turnuva.Id;
        _servis.KayitlariKapatVeFiksturuOlustur(id, kuraCek: cevap == DialogResult.Yes);
        Degisti();
        FiksturFormu.Ac(ParentForm, id);
    }

    private void YeniTurnuva()
    {
        using var form = new TurnuvaOlusturFormu(kayitla: true);
        if (form.ShowDialog(this) == DialogResult.OK)
            TurnuvalarFormu.OlusturulaniAc(ParentForm, this, form);
    }

    private bool Sor(string soru) =>
        XtraMessageBox.Show(this, soru, "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    private void Degisti()
    {
        VerileriYenile();
        VeriOlaylari.Bildir(this);
    }

    private void TemayiUygula()
    {
        var renk = TasarimRenkleri.Secili;
        foreach (var etiket in new[] { _lblAlt, _lblDurum, _lblKayitAciklama, _lblBekleyenYok, _lblBos })
            etiket.Appearance.ForeColor = renk.Metin2;
        _kayitKarti.TemayiUygula();
        Boya(_btnDuyuru, "megaphone");
        Boya(_btnKapat, null, ana: true);
        Boya(_btnYeniTurnuva, "plus", ana: true);
        foreach (var kart in _kartlar)
            kart.TemayiUygula();
        BaglantiyiGoster();
        Invalidate(true);
    }

    private void Yerlestir()
    {
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        if (ClientSize.Width < O(300) || ClientSize.Height < O(300))
            return;

        int sol = O(22), sag = ClientSize.Width - O(24), genislik = sag - sol;
        int x = sag;
        foreach (var dugme in new[] { _btnKapat, _btnDuyuru })
        {
            int w = Genislik(dugme);
            x -= w;
            dugme.Bounds = new Rectangle(x, O(10), w, O(36));
            x -= O(8);
        }

        if (_lkpTurnuva.Visible)
        {
            x -= O(200);
            _lkpTurnuva.Bounds = new Rectangle(x, O(10), O(200), O(36));
            x -= O(8);
        }

        _lblBaslik.Bounds = new Rectangle(sol, O(4), Math.Max(O(80), x - sol), O(34));
        _lblAlt.Bounds = new Rectangle(sol, O(38), Math.Max(O(80), x - sol), O(20));
        int y = O(70);
        _lblBos.Bounds = new Rectangle(sol, y + O(8), Math.Min(genislik, O(560)), O(64));
        _btnYeniTurnuva.Bounds = new Rectangle(sol, y + O(80), Genislik(_btnYeniTurnuva), O(36));

        // Onaylanan takımlar: 8 takıma kadar tek sıra büyük karo, daha fazlasında iki alçak sıra.
        _lblOnaylanan.Bounds = new Rectangle(sol, y, O(200), O(26));
        _lblDurum.Bounds = new Rectangle(sol + O(208), y, genislik - O(208), O(26));
        _lblDurum.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Far;
        y += O(34);
        int sutun = _karolar.Count <= 10 ? Math.Max(1, _karolar.Count) : (_karolar.Count + 1) / 2;
        int karoYuksekligi = O(_karolar.Count <= 10 ? 74 : 42);
        float karoGenisligi = (genislik - O(8) * (sutun - 1)) / (float)sutun;
        for (int i = 0; i < _karolar.Count; i++)
        {
            int kx = sol + (int)((karoGenisligi + O(8)) * (i % sutun));
            _karolar[i].Bounds = new Rectangle(kx, y + i / sutun * (karoYuksekligi + O(8)), (int)karoGenisligi, karoYuksekligi);
        }

        y += (_karolar.Count > sutun ? 2 : 1) * (karoYuksekligi + O(8)) + O(8);

        const int sagKart = 312;
        int sagX = sag - O(sagKart), solGenislik = sagX - O(20) - sol;
        _lblBekleyen.Bounds = new Rectangle(sol, y, solGenislik, O(26));
        _lblKayit.Bounds = new Rectangle(sagX, y, O(sagKart), O(26));
        y += O(34);
        int kalan = Math.Max(O(120), ClientSize.Height - y - O(18));
        _kayitKarti.Bounds = new Rectangle(sagX, y, O(sagKart), kalan);
        KayitKartiniYerlestir(O(sagKart), kalan);
        _kartAlani.Bounds = new Rectangle(sol, y, solGenislik + O(12), ClientSize.Height - y);
        KartlariYerlestir(solGenislik, kalan);
    }

    private void KartlariYerlestir(int genislik, int kalan)
    {
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        _lblBekleyenYok.Bounds = new Rectangle(0, 0, Math.Min(genislik, O(480)), O(48));
        if (_kartlar.Count == 0)
        {
            _kartAlani.AutoScrollMinSize = Size.Empty;
            return;
        }

        int sutun = genislik >= O(560) ? 2 : 1;
        int kart = _kartlar.Max(k => k.IstenenYukseklik);
        int satirSayisi = (_kartlar.Count + sutun - 1) / sutun;
        // Tek sıra kart az farkla sığmıyorsa kaydırma yerine kart kısalır; son boş yer satırları çizilmez.
        if (satirSayisi == 1 && kart > kalan && kart - kalan < O(70))
            kart = kalan;
        int toplam = satirSayisi * (kart + O(16)) + O(2);
        _kartAlani.AutoScrollMinSize = new Size(0, satirSayisi == 1 && kart <= kalan ? 0 : toplam);
        int kullanilan = genislik - (toplam > _kartAlani.Height ? O(12) : 0);
        int kartGenisligi = (kullanilan - O(20) * (sutun - 1)) / sutun;
        var kaydirma = _kartAlani.AutoScrollPosition;
        for (int i = 0; i < _kartlar.Count; i++)
        {
            _kartlar[i].Bounds = new Rectangle(
                kaydirma.X + i % sutun * (kartGenisligi + O(20)), kaydirma.Y + i / sutun * (kart + O(16)), kartGenisligi, kart);
            _kartlar[i].TabIndex = i;
        }
    }

    private void KayitKartiniYerlestir(int genislik, int yukseklik)
    {
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        int p = O(16), ic = genislik - 2 * p;
        if (_ozet?.KayitAnahtari is null)
        {
            _lblKayitAciklama.Visible = true;
            _lblKayitAciklama.Bounds = new Rectangle(p, p, ic, O(90));
            _btnKayitlariAc.Bounds = new Rectangle(p, p + O(98), ic, O(36));
            return;
        }

        int alt = yukseklik - p - O(36), dugme = (ic - O(8)) / 2;
        _btnKopyala.Bounds = new Rectangle(p, alt, dugme, O(36));
        _btnWhatsApp.Bounds = new Rectangle(p + dugme + O(8), alt, dugme, O(36));
        int panelY = alt - O(4) - O(YayinPaneli.Yukseklik);
        _panel.Bounds = new Rectangle(p, panelY, ic, O(YayinPaneli.Yukseklik));
        // Pencere kısaysa açıklama gizlenir, yeri karekoda kalır.
        bool aciklamaVar = panelY - O(62) >= O(120);
        _lblKayitAciklama.Visible = aciklamaVar;
        _lblKayitAciklama.Bounds = new Rectangle(p, panelY - O(42), ic, O(38));
        int qr = Math.Clamp(panelY - O(aciklamaVar ? 62 : 24), O(80), O(220));
        _qr.Bounds = new Rectangle((genislik - qr) / 2, O(12), qr, qr);
    }
}
