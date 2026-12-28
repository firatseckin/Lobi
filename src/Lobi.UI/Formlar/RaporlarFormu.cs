using System.Diagnostics;
using System.IO;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using DevExpress.XtraPrinting.Preview;
using DevExpress.XtraReports.UI;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Raporlar;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>
/// Raporlar ekranı: solda rapor seçimi, sağda canlı önizleme. Rapor PDF olarak kaydedilebilir ya da yazdırılabilir.
/// "Genel istatistikler" seçilince önizlemenin yerinde grafikler durur.
/// </summary>
public class RaporlarFormu : XtraForm, IYenilenebilir
{
    private readonly TurnuvaServisi _turnuvaServisi = new();
    private readonly TakimServisi _takimServisi = new();
    private readonly CheckEdit _chkTurnuvaRaporu = Secenek("Turnuva raporu", true);
    private readonly CheckEdit _chkKadroRaporu = Secenek("Takım kadroları (tüm oyunlar)", false);
    private readonly CheckEdit _chkGrafikler = Secenek("Genel istatistikler (grafikler)", false);
    private readonly GrafikPaneli _grafikler = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly LookUpEdit _lkpTurnuva = new();
    private readonly CheckEdit _chkOzetler = new() { Text = "AI Spiker maç özetlerini ekle", Checked = true };
    private readonly SimpleButton _btnPdf = new() { Text = "PDF olarak kaydet" };
    private readonly SimpleButton _btnYazdir = new() { Text = "Yazdır" };
    private readonly DocumentViewer _onizleme = new() { Dock = DockStyle.Fill };
    private XtraReport? _rapor;
    private int? _secilecekTurnuva;
    private bool _yukleniyor;

    public RaporlarFormu()
    {
        Text = "Raporlar";

        _lkpTurnuva.Properties.DisplayMember = "Ad";
        _lkpTurnuva.Properties.ValueMember = "Id";
        _lkpTurnuva.Properties.Columns.Add(new LookUpColumnInfo("Ad", "Turnuva"));
        _lkpTurnuva.Properties.Columns.Add(new LookUpColumnInfo("Oyun", "Oyun"));
        _lkpTurnuva.Properties.Columns.Add(new LookUpColumnInfo("Format", "Format"));
        _lkpTurnuva.Properties.NullText = "Turnuva seçin";

        _btnPdf.ImageOptions.SvgImage = Simgeler.Getir(Simgeler.Pdf);
        _btnYazdir.ImageOptions.SvgImage = Simgeler.Getir(Simgeler.Yazdir);
        foreach (var buton in new[] { _btnPdf, _btnYazdir })
        {
            buton.ImageOptions.SvgImageSize = new Size(16, 16);
            buton.MinimumSize = new Size(0, 36);
        }

        var yerlesim = new LayoutControl { Dock = DockStyle.Fill };
        yerlesim.Root.GroupBordersVisible = false;
        var baslik = new LabelControl { Text = "Rapor", AutoSizeMode = LabelAutoSizeMode.Vertical };
        baslik.Appearance.Font = new Font("Segoe UI Semibold", 13f);
        yerlesim.Root.AddItem(string.Empty, baslik).TextVisible = false;
        var turOgesi = yerlesim.Root.AddItem("Rapor türü", _chkTurnuvaRaporu);
        turOgesi.TextLocation = Locations.Top;
        yerlesim.Root.AddItem(string.Empty, _chkKadroRaporu).TextVisible = false;
        yerlesim.Root.AddItem(string.Empty, _chkGrafikler).TextVisible = false;
        var turnuvaOgesi = yerlesim.Root.AddItem("Turnuva", _lkpTurnuva);
        turnuvaOgesi.TextLocation = Locations.Top;
        yerlesim.Root.AddItem(string.Empty, _chkOzetler).TextVisible = false;
        yerlesim.Root.AddItem(string.Empty, _btnPdf).TextVisible = false;
        yerlesim.Root.AddItem(string.Empty, _btnYazdir).TextVisible = false;
        var not = new LabelControl
        {
            Text = "Turnuva raporunda bilgiler, katılımcılar, puan tablosu ya da eleme ağacı, fikstür ve şampiyon yer alır. " +
                   "Önizleme seçime göre kendiliğinden yenilenir; Ctrl + fare tekerleği ile yakınlaştırabilirsiniz.",
            AutoSizeMode = LabelAutoSizeMode.Vertical
        };
        not.Appearance.ForeColor = Color.Gray;
        not.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        yerlesim.Root.AddItem(string.Empty, not).TextVisible = false;
        yerlesim.Root.AddItem(new EmptySpaceItem());

        // Sol panel sabit genişlikte; önizleme kalan alanı doldurur.
        var sol = new PanelControl { Dock = DockStyle.Left, Width = 330, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        sol.Controls.Add(yerlesim);
        Controls.Add(_onizleme);
        Controls.Add(_grafikler);
        Controls.Add(sol);

        _chkTurnuvaRaporu.CheckedChanged += (_, _) => { if (_chkTurnuvaRaporu.Checked) Degisti(); };
        _chkKadroRaporu.CheckedChanged += (_, _) => { if (_chkKadroRaporu.Checked) Degisti(); };
        _chkGrafikler.CheckedChanged += (_, _) => { if (_chkGrafikler.Checked) Degisti(); };
        _lkpTurnuva.EditValueChanged += (_, _) => Degisti();
        _chkOzetler.CheckedChanged += (_, _) => Degisti();
        _btnPdf.Click += (_, _) => Islem.Guvenli(this, PdfKaydet);
        _btnYazdir.Click += (_, _) => Islem.Guvenli(this, Yazdir);

        Load += (_, _) => Islem.Guvenli(this, VerileriYenile);
    }

    /// <summary>Raporlar ekranını açar ve verilen turnuvanın raporunu gösterir.</summary>
    public static void Ac(Form? anaForm, int turnuvaId)
    {
        if (anaForm is not AnaForm kabuk)
            return;

        var form = kabuk.EkranGoster(_ => true, () => new RaporlarFormu { _secilecekTurnuva = turnuvaId }, out bool yeni);
        if (yeni)
            return;

        form._chkTurnuvaRaporu.Checked = true;
        form._lkpTurnuva.EditValue = turnuvaId;
    }

    public void VerileriYenile()
    {
        var turnuvalar = _turnuvaServisi.Listele()
            .Select(t => new { t.Id, t.Ad, Oyun = t.Oyun.Ad, Format = t.FormatAdi })
            .ToList();

        _yukleniyor = true;
        try
        {
            int? secili = _secilecekTurnuva ?? _lkpTurnuva.EditValue as int?;
            _secilecekTurnuva = null;
            _lkpTurnuva.Properties.DataSource = turnuvalar;
            _lkpTurnuva.EditValue = turnuvalar.Any(t => t.Id == secili) ? secili : turnuvalar.FirstOrDefault()?.Id;
        }
        finally
        {
            _yukleniyor = false;
        }

        Degisti();
    }

    private void Degisti()
    {
        if (_yukleniyor)
            return;

        bool turnuvaRaporu = _chkTurnuvaRaporu.Checked;
        _lkpTurnuva.Enabled = _chkOzetler.Enabled = turnuvaRaporu;
        Islem.Guvenli(this, RaporuOlustur);
    }

    private void RaporuOlustur()
    {
        _rapor?.Dispose();
        _rapor = null;

        bool grafikler = _chkGrafikler.Checked;
        _grafikler.Visible = grafikler;
        _onizleme.Visible = !grafikler;
        if (grafikler)
        {
            _grafikler.Goster(new PanoServisi().Getir()); // ekranda gösterilir, PDF'i yoktur
        }
        else if (_chkKadroRaporu.Checked)
        {
            _rapor = new KadroRaporu(_takimServisi.Listele());
        }
        else if (_lkpTurnuva.EditValue is int turnuvaId && _turnuvaServisi.DetayGetir(turnuvaId) is { } turnuva)
        {
            var kadrolar = _takimServisi.Listele()
                .ToDictionary(t => t.Id, t => (IReadOnlyList<Oyuncu>)t.Oyuncular.OrderBy(o => o.Id).ToList());
            _rapor = new TurnuvaRaporu(turnuva, kadrolar, _chkOzetler.Checked);
        }

        _btnPdf.Enabled = _btnYazdir.Enabled = _rapor is not null;
        _onizleme.DocumentSource = _rapor;
        _rapor?.CreateDocument(true);
    }

    private void PdfKaydet()
    {
        if (_rapor is null)
            return;

        using var pencere = new SaveFileDialog
        {
            Filter = "PDF dosyası (*.pdf)|*.pdf",
            FileName = DosyaAdi(_rapor.DisplayName) + ".pdf",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (pencere.ShowDialog(this) != DialogResult.OK)
            return;

        _rapor.ExportToPdf(pencere.FileName);
        if (XtraMessageBox.Show(this, $"PDF kaydedildi:\n{pencere.FileName}\n\nŞimdi açılsın mı?", "Raporlar",
                MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            Process.Start(new ProcessStartInfo(pencere.FileName) { UseShellExecute = true });
    }

    private void Yazdir()
    {
        if (_rapor is not null)
            new ReportPrintTool(_rapor).PrintDialog();
    }

    /// <summary>Aynı gruptaki seçeneklerden yalnızca biri işaretli olabilen yuvarlak seçim kutusu.</summary>
    private static CheckEdit Secenek(string metin, bool secili)
    {
        var secenek = new CheckEdit { Text = metin, Checked = secili };
        secenek.Properties.CheckBoxOptions.Style = CheckBoxStyle.Radio;
        secenek.Properties.RadioGroupIndex = 1;
        return secenek;
    }

    /// <summary>Dosya adında kullanılamayan karakterleri çıkarır.</summary>
    private static string DosyaAdi(string ad)
    {
        var gecersiz = Path.GetInvalidFileNameChars();
        return new string(ad.Where(c => !gecersiz.Contains(c)).ToArray()).Trim();
    }
}
