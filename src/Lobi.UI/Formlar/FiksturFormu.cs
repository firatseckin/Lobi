using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Data;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace Lobi.UI.Formlar;

/// <summary>
/// Bir turnuvanın fikstür ekranı: üstte turnuva bilgileri, solda turlara göre gruplanmış maçlar,
/// sağda lig için puan durumu, eleme için tohum sırasıyla katılımcılar. Her turnuvanın kendi ekranı vardır.
/// </summary>
public class FiksturFormu : XtraForm, IYenilenebilir, IKendiBasligi
{
    private const int RozetBoyutu = 24;

    private readonly TurnuvaServisi _servis = new();
    private readonly int _turnuvaId;
    private readonly PanelControl _ust = new() { Dock = DockStyle.Top, BorderStyle = BorderStyles.NoBorder };
    private readonly LabelControl _lblBaslik = new();
    private readonly LabelControl _lblBilgi = new();
    private readonly GridControl _izgaraMaclar = new() { Dock = DockStyle.Fill };
    private readonly GridView _gvMaclar;
    private readonly GroupControl _sagGrup = new() { Dock = DockStyle.Fill };
    private readonly GridControl _izgaraTakimlar = new() { Dock = DockStyle.Fill };
    private readonly GridView _gvTakimlar;
    private readonly PuanTablosuIzgarasi _puanTablosu = new(RozetBoyutu) { Dock = DockStyle.Fill };
    private readonly XtraTabControl _sekmeler = new() { Dock = DockStyle.Fill };
    private readonly XtraTabPage _sekmeListe = new() { Text = "Maç listesi" };
    private readonly XtraTabPage _sekmeAgac = new() { Text = "Eleme ağacı" };
    private readonly ElemeAgaciPaneli _agac = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _btnCanli;
    private readonly SimpleButton _btnHakem;
    private readonly SimpleButton _btnBasvurular;
    private readonly SimpleButton[] _macDugmeleri;
    private readonly List<(SimpleButton Dugme, string Simge)> _dugmeler = new();
    private Turnuva? _turnuva;
    private bool _ilkYukleme = true;

    private FiksturFormu(int turnuvaId)
    {
        _turnuvaId = turnuvaId;
        Text = "Fikstür";
        Size = new Size(1100, 680);
        Padding = new Padding(6, 0, 18, 18);

        _gvMaclar = new GridView(_izgaraMaclar);
        _izgaraMaclar.MainView = _gvMaclar;
        _gvTakimlar = new GridView(_izgaraTakimlar);
        _izgaraTakimlar.MainView = _gvTakimlar;

        MacTablosunuHazirla();
        TakimTablosunuHazirla();

        _lblBaslik.Appearance.Font = new Font("Segoe UI Semibold", 15f);
        _lblBilgi.AllowHtmlString = true;
        _ust.Controls.Add(_lblBaslik);
        _ust.Controls.Add(_lblBilgi);
        BasligiYerlestir();

        // Düğmeler dar ekranda ikinci satıra geçer.
        var macButonlari = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(2, 3, 0, 3)
        };
        // Kaydı süren turnuvada maç yoktur: maç düğmeleri yerine Başvurular görünür.
        _btnBasvurular = Buton(macButonlari, "Başvurular", "inbox", () => BasvurularFormu.Ac(ParentForm, _turnuvaId));
        _btnCanli = Buton(macButonlari, "Canlı başlat", "monitor-play", MaciCanliAc);
        _btnHakem = Buton(macButonlari, "Hakem QR'ı", "qr-code", HakemQriniGoster);
        _macDugmeleri =
        [
            _btnCanli,
            _btnHakem,
            Buton(macButonlari, "Yayın bağlantısı", "link", YayinBaglantisiniDuzenle),
            Buton(macButonlari, "Sonuç gir", Simgeler.Onayla, SeciliMacaSonucGir),
            Buton(macButonlari, "Sonucu sil", Simgeler.Sil, SeciliMacinSonucunuSil),
            Buton(macButonlari, "AI Spiker", Simgeler.Mikrofon, SeciliMaciSpikerdaAc),
            Buton(macButonlari, "AI Tahmin", Simgeler.YapayZeka, () => { if (SeciliMac() is { } mac) MacOnuFormu.Ac(ParentForm, mac.Id); })
        ];
        Buton(macButonlari, "Duyuru yaz", "megaphone", () => DuyuruFormu.Ac(ParentForm, _turnuvaId));
        Buton(macButonlari, "PDF rapor", Simgeler.Pdf, () => RaporlarFormu.Ac(ParentForm, _turnuvaId));
        _gvMaclar.FocusedRowChanged += (_, _) => SecimiYansit();

        // Sol taraf: maç listesi ve (eleme turnuvasında) eleme ağacı sekmeleri. Düğmeler ikisinin de üstündedir ve
        // seçili maça uygulanır; seçim iki sekmede ortaktır.
        _sekmeListe.Controls.Add(_izgaraMaclar);
        var agacIpucu = new LabelControl
        {
            Text = "Maçı seçmek için kutusuna tıklayın, düğmeler seçili maça uygulanır. Çift tıklayınca sonuç penceresi, canlı maçta canlı panel açılır.",
            Dock = DockStyle.Top,
            Padding = new Padding(10, 8, 0, 4),
            AutoSizeMode = LabelAutoSizeMode.Vertical
        };
        agacIpucu.Appearance.ForeColor = Color.Gray;
        _sekmeAgac.Controls.Add(_agac);
        _sekmeAgac.Controls.Add(agacIpucu);
        _sekmeler.TabPages.AddRange(new[] { _sekmeListe, _sekmeAgac });
        _agac.MacSecildi += (_, macId) => MacaOdaklan(macId);
        _agac.MacCiftTiklandi += (_, macId) => Islem.Guvenli(this, () => SonucIslemleri.SonucGir(this, macId, VerileriYenile));

        _sagGrup.Controls.Add(_puanTablosu);
        _puanTablosu.TakimCiftTiklandi += (_, takimId) => TakimProfiliFormu.Ac(ParentForm, takimId);
        _gvTakimlar.DoubleClick += (_, _) =>
        {
            var vurus = _gvTakimlar.CalcHitInfo(_izgaraTakimlar.PointToClient(MousePosition));
            if (vurus.InRow && _gvTakimlar.GetRow(vurus.RowHandle) is KatilimciSatiri satir)
                TakimProfiliFormu.Ac(ParentForm, satir.TakimId);
        };
        _sagGrup.Controls.Add(_izgaraTakimlar);

        var bolme = new SplitContainerControl { Dock = DockStyle.Fill, FixedPanel = SplitFixedPanel.Panel2 };
        bolme.Panel1.Controls.Add(_sekmeler);
        bolme.Panel1.Controls.Add(macButonlari);
        bolme.Panel2.Controls.Add(_sagGrup);

        Controls.Add(bolme);
        Controls.Add(_ust);

        Load += (_, _) =>
        {
            bolme.SplitterPosition = 520;
            Islem.Guvenli(this, VerileriYenile);
        };

        EventHandler temaDegisti = (_, _) => DugmeleriBoya();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        FormClosed += (_, _) => UserLookAndFeel.Default.StyleChanged -= temaDegisti;
    }

    public int TurnuvaId => _turnuvaId;

    /// <summary>Ekranda eleme ağacı varsa turnuvanın kimliği; ligde ve fikstür oluşmadan null.</summary>
    public int? AgacTurnuvaId => _turnuva is ElemeTurnuvasi { Maclar.Count: > 0 } ? _turnuvaId : null;

    /// <summary>Turnuvanın fikstür ekranını açar; zaten açıksa ona geçer.</summary>
    public static void Ac(Form? anaForm, int turnuvaId)
    {
        (anaForm as AnaForm)?.EkranGoster(f => f.TurnuvaId == turnuvaId, () => new FiksturFormu(turnuvaId), out _);
    }

    public void VerileriYenile()
    {
        int? seciliMac = OdaktakiMac?.Id;
        int odak = _gvMaclar.FocusedRowHandle, ustSatir = _gvMaclar.TopRowIndex;
        bool grupta = _gvMaclar.IsGroupRow(odak);

        _turnuva = _servis.DetayGetir(_turnuvaId);
        if (_turnuva is null)
        {
            // Turnuva başka bir ekrandan silindiyse bu ekran kapanır.
            Close();
            return;
        }

        var t = _turnuva;
        var puanDurumu = t is LigTurnuvasi lig
            ? lig.PuanDurumuHesapla(lig.Katilimcilar.Select(k => k.Takim), lig.Maclar)
            : null;
        var sampiyon = MacServisi.Sampiyon(t, puanDurumu);

        Text = $"Fikstür: {t.Ad}";
        _lblBaslik.Text = t.Ad;
        bool fiksturVar = t.Maclar.Count > 0;
        int oynanan = t.Maclar.Count(m => m.Durum == MacDurumu.Oynandi);
        _lblBilgi.Text =
            $"<b>{t.Oyun.Ad}</b>  •  {t.FormatAdi}  •  {t.Katilimcilar.Count} takım  •  " +
            $"{t.BaslangicTarihi:dd MMMM yyyy}  •  Ödül: {t.OdulHavuzu.ToString(Metinler.ParaBicimi)}  •  " +
            (fiksturVar ? $"{Metinler.Durum(t.Durum)}  •  Oynanan maç: {oynanan} / {t.Maclar.Count}" : "Kayıtlar sürüyor, fikstür kayıtlar kapanınca oluşur") +
            (sampiyon is null ? string.Empty : $"  •  <color=255,193,7><b>Şampiyon: {ProfilBilesenleri.Html(sampiyon.Ad)}</b></color>");
        BasligiYerlestir();
        _btnBasvurular.Visible = !fiksturVar;
        foreach (var dugme in _macDugmeleri)
            dugme.Visible = fiksturVar;

        _izgaraMaclar.DataSource = t.Maclar
            .OrderBy(m => m.Tur).ThenBy(m => m.EslesmeNo)
            .Select(m => new MacSatiri(
                m.Id,
                m.Tur,
                m.EslesmeNo,
                m.Tarih,
                RozetCizici.TakimLogosu(m.Takim1, RozetBoyutu),
                m.Takim1.Ad,
                Metinler.Skor(m),
                m.Takim2.Ad,
                RozetCizici.TakimLogosu(m.Takim2, RozetBoyutu),
                Metinler.Durum(m.Durum),
                m.Kazanan is null ? 0 : m.Kazanan.Id == m.Takim1Id ? 1 : 2,
                m.Durum))
            .ToList();
        _gvMaclar.ExpandAllGroups();
        // İlk açılışta canlı, yoksa sıradaki maç seçili gelir: "Canlı başlat" hemen doğru maçta durur.
        if (_ilkYukleme)
            seciliMac = SiradakiMac(t)?.Id;
        if (seciliMac is int id)
            MacaOdaklan(id);
        else if (grupta && _gvMaclar.IsValidRowHandle(odak))
            _gvMaclar.FocusedRowHandle = odak; // odak tur başlığındaysa bir maça kaymasın
        if (!_ilkYukleme)
            _gvMaclar.TopRowIndex = ustSatir; // telefondan gelen gol kullanıcının baktığı yeri kaydırmasın
        SecimiYansit();

        // Lig için puan durumu, eleme için tohum sırasıyla katılımcılar.
        bool ligMi = puanDurumu is not null;

        // Eleme ağacı sekmesi yalnızca eleme turnuvasında görünür; ilk açılışta o sekme seçili gelir.
        if (t is ElemeTurnuvasi eleme)
        {
            _agac.Goster(eleme);
            // Fikstür yokken ağaç boştur; Başvurular düğmesinin durduğu liste sekmesi görünür.
            _sekmeAgac.PageVisible = fiksturVar;
            _sekmeler.ShowTabHeader = fiksturVar ? DefaultBoolean.True : DefaultBoolean.False;
            if (_ilkYukleme && fiksturVar)
                _sekmeler.SelectedTabPage = _sekmeAgac;
        }
        else
        {
            _sekmeAgac.PageVisible = false;
            _sekmeler.ShowTabHeader = DefaultBoolean.False;
        }
        _ilkYukleme = !fiksturVar; // fikstür oluşunca ağaç bir kez kendiliğinden öne gelsin

        _puanTablosu.Visible = ligMi;
        _izgaraTakimlar.Visible = !ligMi;
        _sagGrup.Text = ligMi ? "Puan durumu" : "Katılımcılar (tohum sırası)";
        if (puanDurumu is not null)
        {
            _puanTablosu.Goster(puanDurumu);
        }
        else
        {
            _izgaraTakimlar.DataSource = t.Katilimcilar
                .OrderBy(k => k.Sira)
                .Select(k => new KatilimciSatiri(k.Sira, RozetCizici.TakimLogosu(k.Takim, RozetBoyutu), k.Takim.Ad, k.Takim.Kisaltma, k.TakimId))
                .ToList();
        }
    }

    /// <summary>
    /// Seçili maçı ağaçta çerçeveler ve düğmeleri durumuna göre ayarlar: "Canlı başlat" ya da "Canlı panel" yazar,
    /// maç seçili değilken ve oynanmış maçta ikisi de kapalıdır.
    /// </summary>
    private void SecimiYansit()
    {
        var mac = OdaktakiMac;
        _agac.SeciliMac = mac?.Id;
        _btnCanli.Text = mac?.DurumKodu == MacDurumu.Canli ? "Canlı panel" : "Canlı başlat";
        _btnCanli.Enabled = _btnHakem.Enabled = mac is not null && mac.DurumKodu != MacDurumu.Oynandi;
        DugmeleriBoya();
    }

    /// <summary>
    /// İki sekmenin ortak seçimi; odak tur başlığındaysa null. GetFocusedRow tek başına yetmez: başlıkta turun ilk maçını döndürür.
    /// </summary>
    private MacSatiri? OdaktakiMac =>
        _gvMaclar.IsDataRow(_gvMaclar.FocusedRowHandle) ? _gvMaclar.GetFocusedRow() as MacSatiri : null;

    private void DugmeleriBoya()
    {
        foreach (var (dugme, simge) in _dugmeler)
            EkranOgeleri.Boya(dugme, simge, ana: dugme == _btnCanli || dugme == _btnBasvurular);
    }

    private static Mac? SiradakiMac(Turnuva turnuva) => turnuva.Maclar
        .Where(m => m.Durum != MacDurumu.Oynandi)
        .OrderByDescending(m => m.Durum == MacDurumu.Canli).ThenBy(m => m.Tur).ThenBy(m => m.EslesmeNo)
        .FirstOrDefault();

    private void MaciCanliAc()
    {
        if (SeciliMac() is { } mac)
            SonucIslemleri.CanliAc(this, mac.Id, VerileriYenile);
    }

    private void HakemQriniGoster()
    {
        if (SeciliMac() is { } mac)
            BaglantiFormu.Hakem(this, mac.Id);
    }

    private void YayinBaglantisiniDuzenle()
    {
        if (SeciliMac() is { } mac)
            YayinBaglantisiFormu.Goster(this, mac.Id, VerileriYenile);
    }

    private void SeciliMacaSonucGir()
    {
        if (SeciliMac() is { } mac)
            SonucIslemleri.SonucGir(this, mac.Id, VerileriYenile);
    }

    private void SeciliMacinSonucunuSil()
    {
        if (SeciliMac() is { } mac)
            SonucIslemleri.SonucuSil(this, mac.Id, $"{mac.Takim1} - {mac.Takim2}", _turnuva is ElemeTurnuvasi, VerileriYenile);
    }

    private void SeciliMaciSpikerdaAc()
    {
        if (SeciliMac() is not { } mac)
            return;
        if (mac.DurumKodu != MacDurumu.Oynandi)
            throw new DogrulamaHatasi("AI Spiker özeti için önce bu maçın sonucunu girin.");

        AiSpikerFormu.Ac(ParentForm, mac.Id);
    }

    private MacSatiri? SeciliMac()
    {
        if (OdaktakiMac is { } mac)
            return mac;

        XtraMessageBox.Show(this, "Önce listeden bir maç seçin.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        return null;
    }

    /// <summary>Maçı iki sekmede birden seçer; bulunamazsa eski maç seçili kalmasın diye seçimi kaldırır.</summary>
    private void MacaOdaklan(int macId)
    {
        for (int i = 0; i < _gvMaclar.DataRowCount; i++)
        {
            if ((_gvMaclar.GetRow(i) as MacSatiri)?.Id == macId)
            {
                _gvMaclar.FocusedRowHandle = i;
                return;
            }
        }

        _gvMaclar.FocusedRowHandle = -1; // ilk tur başlığı: maç seçili değil (ızgara geçersiz satırı kabul etmez)
    }

    /// <summary>Başlık ve bilgi satırını alt alta dizer; yazı tipi ve ekran ölçeği ne olursa olsun çakışmazlar.</summary>
    private void BasligiYerlestir()
    {
        _lblBaslik.Location = new Point(14, 8);
        _lblBilgi.Location = new Point(16, _lblBaslik.Bottom + 6);
        _ust.Height = _lblBilgi.Bottom + 12;
    }

    private void MacTablosunuHazirla()
    {
        TabloAyarlari(_gvMaclar);
        // Ağaçta tıklanan her maç bu listede de bulunmalı; süzgeç onu gizlerse seçim eski maçta kalırdı.
        _gvMaclar.OptionsCustomization.AllowFilter = false;
        _gvMaclar.OptionsFilter.AllowFilterEditor = false;
        _gvMaclar.OptionsFind.AllowFindPanel = false;
        var resim = ResimEditoru(_izgaraMaclar);

        var tur = _gvMaclar.Columns.AddField(nameof(MacSatiri.Tur));
        tur.GroupIndex = 0;
        _gvMaclar.GroupFormat = "{1}";

        var eslesme = _gvMaclar.Columns.AddField(nameof(MacSatiri.EslesmeNo));
        eslesme.SortOrder = ColumnSortOrder.Ascending;

        // Gün grup satırında yazdığı için burada yalnızca saat gösterilir.
        var tarih = _gvMaclar.Columns.AddVisible(nameof(MacSatiri.Tarih), "Saat");
        tarih.DisplayFormat.FormatType = FormatType.DateTime;
        tarih.DisplayFormat.FormatString = "HH:mm";
        tarih.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        tarih.Width = 70;
        tarih.OptionsColumn.FixedWidth = true;

        var takim1 = _gvMaclar.Columns.AddVisible(nameof(MacSatiri.Takim1), "Takım 1");
        takim1.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
        takim1.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
        ResimSutunu(_gvMaclar, nameof(MacSatiri.Rozet1), resim);

        var skor = _gvMaclar.Columns.AddVisible(nameof(MacSatiri.Skor), "Skor");
        skor.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        skor.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
        skor.AppearanceCell.Font = new Font("Segoe UI Semibold", 10f);
        skor.Width = 70;

        ResimSutunu(_gvMaclar, nameof(MacSatiri.Rozet2), resim);
        _gvMaclar.Columns.AddVisible(nameof(MacSatiri.Takim2), "Takım 2");

        var durum = _gvMaclar.Columns.AddVisible(nameof(MacSatiri.Durum), "Durum");
        durum.Width = 90;

        // Grup satırında tur numarası yerine turun adı ve günü yazar: "3. Hafta • 18 Aralık Cuma".
        _gvMaclar.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName != nameof(MacSatiri.Tur) || e.Value is not int no || _turnuva is null)
                return;

            var gun = _turnuva.Maclar.FirstOrDefault(m => m.Tur == no)?.Tarih;
            e.DisplayText = gun is null ? _turnuva.TurAdi(no) : $"{_turnuva.TurAdi(no)}  •  {gun:dd MMMM dddd}";
        };

        // Canlı maçın skoru ve durumu kırmızı, kazanan takımın adı kalın yazılır.
        _gvMaclar.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName is nameof(MacSatiri.Skor) or nameof(MacSatiri.Durum)
                && _gvMaclar.GetRow(e.RowHandle) is MacSatiri { DurumKodu: MacDurumu.Canli })
            {
                e.Appearance.ForeColor = TasarimRenkleri.Secili.CanliMetin;
                e.Appearance.FontStyleDelta = FontStyle.Bold;
                return;
            }

            if (_gvMaclar.GetRow(e.RowHandle) is not MacSatiri { Kazanan: > 0 } mac)
                return;
            if ((e.Column.FieldName == nameof(MacSatiri.Takim1) && mac.Kazanan == 1) ||
                (e.Column.FieldName == nameof(MacSatiri.Takim2) && mac.Kazanan == 2))
                e.Appearance.FontStyleDelta = FontStyle.Bold;
        };

        _gvMaclar.DoubleClick += (_, _) =>
        {
            var vurus = _gvMaclar.CalcHitInfo(_izgaraMaclar.PointToClient(MousePosition));
            if (vurus.InRow && _gvMaclar.IsDataRow(vurus.RowHandle))
                Islem.Guvenli(this, SeciliMacaSonucGir);
        };
        _gvMaclar.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                Islem.Guvenli(this, SeciliMacaSonucGir);
            else if (e.KeyCode == Keys.Delete)
                Islem.Guvenli(this, SeciliMacinSonucunuSil);
        };
    }

    private void TakimTablosunuHazirla()
    {
        TabloAyarlari(_gvTakimlar);
        var resim = ResimEditoru(_izgaraTakimlar);

        var sira = _gvTakimlar.Columns.AddVisible(nameof(KatilimciSatiri.Sira), "#");
        sira.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        sira.Width = 36;
        ResimSutunu(_gvTakimlar, nameof(KatilimciSatiri.Rozet), resim);
        _gvTakimlar.Columns.AddVisible(nameof(KatilimciSatiri.Takim), "Takım");
        var kisaltma = _gvTakimlar.Columns.AddVisible(nameof(KatilimciSatiri.Kisaltma), "Kısa");
        kisaltma.Width = 60;
    }

    private SimpleButton Buton(Control panel, string yazi, string simge, Action islem)
    {
        var buton = EkranOgeleri.Dugme(this, yazi, islem);
        buton.Margin = new Padding(4, 3, 4, 3);
        EkranOgeleri.Boya(buton, simge);
        buton.Size = new Size(EkranOgeleri.Genislik(buton), LogicalToDeviceUnits(34));
        _dugmeler.Add((buton, simge));
        panel.Controls.Add(buton);
        return buton;
    }

    private static void TabloAyarlari(GridView gorunum)
    {
        gorunum.OptionsBehavior.Editable = false;
        gorunum.OptionsView.ShowGroupPanel = false;
        gorunum.OptionsView.ShowIndicator = false;
        gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        gorunum.OptionsCustomization.AllowGroup = false;
        gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        gorunum.FocusRectStyle = DrawFocusRectStyle.RowFocus;
        gorunum.RowHeight = RozetBoyutu + 8;
    }

    private static RepositoryItemPictureEdit ResimEditoru(GridControl izgara)
    {
        var resim = new RepositoryItemPictureEdit { SizeMode = PictureSizeMode.Squeeze, ShowMenu = false };
        izgara.RepositoryItems.Add(resim);
        return resim;
    }

    private static void ResimSutunu(GridView gorunum, string alan, RepositoryItemPictureEdit resim)
    {
        GridColumn sutun = gorunum.Columns.AddVisible(alan, " ");
        sutun.ColumnEdit = resim;
        sutun.Width = RozetCizici.Genislik(RozetBoyutu) + 14;
        sutun.OptionsColumn.FixedWidth = true;
        sutun.OptionsColumn.AllowSort = DefaultBoolean.False;
        sutun.OptionsFilter.AllowFilter = false;
    }

    /// <summary>Kazanan: 0 = yok / oynanmadı, 1 = Takım 1, 2 = Takım 2.</summary>
    public sealed record MacSatiri(
        int Id, int Tur, int EslesmeNo, DateTime? Tarih,
        Image Rozet1, string Takim1, string Skor, string Takim2, Image Rozet2, string Durum, int Kazanan,
        MacDurumu DurumKodu);

    public sealed record KatilimciSatiri(int Sira, Image Rozet, string Takim, string Kisaltma, int TakimId);
}
