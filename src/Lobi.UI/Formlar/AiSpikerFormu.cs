using Lobi.Business.Servisler;
using Lobi.Business.YapayZeka;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Data;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace Lobi.UI.Formlar;

/// <summary>
/// AI Spiker ekranı: solda oynanmış maçlar, sağda seçilen maçın yapay zekâ özeti.
/// Özet Gemini'ye arka planda yazdırılır; bu sırada arayüz donmaz.
/// </summary>
public class AiSpikerFormu : XtraForm, IYenilenebilir, IYarimIs
{
    private const string TurAlani = "TurAdi";
    private const string MacAlani = "MacAdi";
    private const string OzetAlani = "OzetVar";

    private readonly MacServisi _macServisi = new();
    private readonly GridControl _izgara = new() { Dock = DockStyle.Fill };
    private readonly GridView _gorunum;
    private readonly LabelControl _lblMac = new() { AllowHtmlString = true, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly MemoEdit _memo = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _btnUret = new() { Text = "Özet üret", Size = new Size(130, 34) };
    private readonly SimpleButton _btnKaydet = new() { Text = "Kaydet", Size = new Size(100, 34) };
    private readonly SimpleButton _btnKopyala = new() { Text = "Kopyala", Size = new Size(100, 34) };
    private readonly SimpleButton _btnAyarlar = new() { Text = "Ayarlar", Size = new Size(100, 34) };
    private readonly MarqueeProgressBarControl _ilerleme = new() { Size = new Size(160, 18), Visible = false };
    private readonly LabelControl _lblSaglayici = new() { AllowHtmlString = true };

    private CancellationTokenSource? _iptal;
    private bool _yukleniyor;
    private bool _degisti;
    private int? _gosterilenMacId;
    private int? _secilecekMacId;

    public AiSpikerFormu()
    {
        Text = "AI Spiker";
        Size = new Size(1100, 680);

        _gorunum = new GridView(_izgara);
        _izgara.MainView = _gorunum;
        TabloyuHazirla();

        // Sağ taraf: maç başlığı, özet metni, altta butonlar.
        _lblMac.Padding = new Padding(4, 4, 4, 10);
        _lblMac.Appearance.Font = new Font("Segoe UI", 11f);
        _lblMac.Appearance.TextOptions.WordWrap = WordWrap.Wrap;

        _memo.Properties.WordWrap = true;
        _memo.Properties.ScrollBars = ScrollBars.Vertical;
        _memo.Properties.Appearance.Font = new Font("Segoe UI", 11.5f);
        _memo.Properties.NullValuePrompt = "Bu maç için henüz özet yok. \"Özet üret\" düğmesine basın.";
        _memo.Properties.NullValuePromptShowForEmptyValue = true;
        _memo.EditValueChanged += (_, _) =>
        {
            if (!_yukleniyor)
                _degisti = true;
        };

        _btnUret.ImageOptions.SvgImage = Simgeler.Getir(Simgeler.Mikrofon);
        _btnKaydet.ImageOptions.SvgImage = Simgeler.Getir(Simgeler.Onayla);
        foreach (var buton in new[] { _btnUret, _btnKaydet, _btnKopyala, _btnAyarlar })
            buton.ImageOptions.SvgImageSize = new Size(16, 16);

        _btnUret.Click += async (_, _) => await OzetUretAsync();
        _btnKaydet.Click += (_, _) => Islem.Guvenli(this, OzetiKaydet);
        _btnKopyala.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_memo.Text))
                Clipboard.SetText(_memo.Text);
        };
        _btnAyarlar.Click += (_, _) => Islem.Guvenli(this, AyarlariAc);

        var altPanel = new PanelControl { Dock = DockStyle.Bottom, Height = 84, BorderStyle = BorderStyles.NoBorder };
        int x = 0;
        foreach (var buton in new[] { _btnUret, _btnKaydet, _btnKopyala, _btnAyarlar })
        {
            buton.Location = new Point(x, 10);
            altPanel.Controls.Add(buton);
            x += buton.Width + 8;
        }

        _ilerleme.Location = new Point(x + 8, 18);
        _lblSaglayici.Location = new Point(2, 56);
        altPanel.Controls.Add(_ilerleme);
        altPanel.Controls.Add(_lblSaglayici);

        var ozetGrubu = new GroupControl { Text = "Maç özeti", Dock = DockStyle.Fill, Padding = new Padding(8) };
        ozetGrubu.Controls.Add(_memo);
        ozetGrubu.Controls.Add(_lblMac);
        ozetGrubu.Controls.Add(altPanel);

        var maclarGrubu = new GroupControl { Text = "Oynanmış maçlar", Dock = DockStyle.Fill };
        maclarGrubu.Controls.Add(_izgara);

        var bolme = new SplitContainerControl { Dock = DockStyle.Fill };
        bolme.Panel1.Controls.Add(maclarGrubu);
        bolme.Panel2.Controls.Add(ozetGrubu);
        Controls.Add(bolme);

        Load += (_, _) =>
        {
            bolme.SplitterPosition = 560;
            Islem.Guvenli(this, VerileriYenile);
        };
        FormClosing += (_, e) =>
        {
            if (!DegisiklikleriKorumaSor())
                e.Cancel = true;
            else
                _iptal?.Cancel();
        };
    }

    /// <summary>AI Spiker ekranını açar (açıksa ona geçer) ve verilen maçı seçer.</summary>
    public static void Ac(Form? anaForm, int macId)
    {
        if (anaForm is not AnaForm kabuk)
            return;

        var form = kabuk.EkranGoster(_ => true, () => new AiSpikerFormu { _secilecekMacId = macId }, out bool yeni);
        if (!yeni)
            form.MaciSec(macId);
    }

    public bool YarimIsVar => _degisti || _iptal is not null;

    public void VerileriYenile()
    {
        int? secili = _secilecekMacId ?? _gosterilenMacId;
        _secilecekMacId = null;

        _yukleniyor = true;
        try
        {
            _izgara.DataSource = _macServisi.Listele().Where(m => m.Durum == MacDurumu.Oynandi).ToList();
            _gorunum.ExpandAllGroups();
            if (secili is int id)
                Odaklan(id);
        }
        finally
        {
            _yukleniyor = false;
        }

        // Kullanıcının kaydetmediği bir düzenleme varsa üzerine yazılmaz.
        if (!_degisti || SeciliMac()?.Id != _gosterilenMacId)
            SeciliMaciGoster();
        SaglayiciyiGoster();
    }

    private void MaciSec(int macId)
    {
        if (!DegisiklikleriKorumaSor())
            return;

        _yukleniyor = true;
        try
        {
            Odaklan(macId);
        }
        finally
        {
            _yukleniyor = false;
        }

        SeciliMaciGoster();
    }

    private void TabloyuHazirla()
    {
        _gorunum.OptionsBehavior.Editable = false;
        _gorunum.OptionsView.ShowGroupPanel = false;
        _gorunum.OptionsView.ShowIndicator = false;
        _gorunum.OptionsFind.AlwaysVisible = true;
        _gorunum.OptionsFind.FindNullPrompt = "Ara...";
        _gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        _gorunum.FocusRectStyle = DrawFocusRectStyle.RowFocus;

        var turnuva = _gorunum.Columns.AddField("Turnuva.Ad");
        turnuva.Caption = "Turnuva";
        turnuva.GroupIndex = 0;
        _gorunum.GroupFormat = "{1}";

        var turNo = _gorunum.Columns.AddField(nameof(Mac.Tur));
        turNo.SortOrder = ColumnSortOrder.Ascending;
        turNo.SortIndex = 0;
        var eslesme = _gorunum.Columns.AddField(nameof(Mac.EslesmeNo));
        eslesme.SortOrder = ColumnSortOrder.Ascending;
        eslesme.SortIndex = 1;

        var tur = _gorunum.Columns.AddVisible(TurAlani, "Tur");
        tur.UnboundDataType = typeof(string);
        tur.Width = 90;

        var mac = _gorunum.Columns.AddVisible(MacAlani, "Maç");
        mac.UnboundDataType = typeof(string);
        mac.Width = 260;

        var onay = new RepositoryItemCheckEdit();
        _izgara.RepositoryItems.Add(onay);
        var ozet = _gorunum.Columns.AddVisible(OzetAlani, "Özet");
        ozet.UnboundDataType = typeof(bool);
        ozet.ColumnEdit = onay;
        ozet.Width = 50;

        _gorunum.CustomUnboundColumnData += (_, e) =>
        {
            if (!e.IsGetData || e.Row is not Mac m)
                return;
            e.Value = e.Column.FieldName switch
            {
                TurAlani => m.Turnuva.TurAdi(m.Tur),
                MacAlani => $"{m.Takim1.Ad} {m.Skor1} - {m.Skor2} {m.Takim2.Ad}",
                OzetAlani => m.AiOzet is not null,
                _ => e.Value
            };
        };

        _gorunum.FocusedRowChanged += (_, _) =>
        {
            if (_yukleniyor)
                return;
            if (SeciliMac()?.Id == _gosterilenMacId)
                return;
            if (DegisiklikleriKorumaSor())
                SeciliMaciGoster();
            else if (_gosterilenMacId is int geri)
                OdaklanSessizce(geri);
        };
    }

    private Mac? SeciliMac() => _gorunum.GetFocusedRow() as Mac;

    private void SeciliMaciGoster()
    {
        var mac = SeciliMac();
        _yukleniyor = true;
        try
        {
            if (mac is null)
            {
                _gosterilenMacId = null;
                _lblMac.Text = "Soldan oynanmış bir maç seçin. Sonucu girilmemiş maçlar listede yer almaz.";
                _memo.EditValue = null;
            }
            else
            {
                _gosterilenMacId = mac.Id;
                _lblMac.Text = $"<b>{ProfilBilesenleri.Html(mac.Takim1.Ad)}  {mac.Skor1} - {mac.Skor2}  {ProfilBilesenleri.Html(mac.Takim2.Ad)}</b>\n" +
                               $"{mac.Turnuva.Ad}  •  {mac.Turnuva.TurAdi(mac.Tur)}  •  {mac.Turnuva.Oyun.Ad}";
                _memo.EditValue = mac.AiOzet;
            }
        }
        finally
        {
            _yukleniyor = false;
        }

        _degisti = false;
        bool secili = mac is not null;
        _btnUret.Enabled = _btnKaydet.Enabled = _btnKopyala.Enabled = _memo.Enabled = secili;
        _btnUret.Text = mac?.AiOzet is null ? "Özet üret" : "Yeniden üret";
    }

    private void SaglayiciyiGoster()
    {
        var ayarlar = YapayZekaAyarlari.Yukle();
        _lblSaglayici.Text = ayarlar.AnahtarVar
            ? $"Yapay zekâ: Google Gemini ({ayarlar.Model})"
            : "<color=255,152,0>Gemini API anahtarı ayarlı değil. Ayarlar'dan ekleyin.</color>";
    }

    private async Task OzetUretAsync()
    {
        if (_gosterilenMacId is not int macId || _iptal is not null)
            return;

        try
        {
            var ayarlar = YapayZekaAyarlari.Yukle();
            if (!ayarlar.AnahtarVar)
            {
                AyarlariAc();
                ayarlar = YapayZekaAyarlari.Yukle();
                if (!ayarlar.AnahtarVar)
                    return;
            }

            if (!string.IsNullOrWhiteSpace(_memo.Text) &&
                XtraMessageBox.Show(this, "Mevcut özetin yerine yenisi yazılacak. Devam edilsin mi?", "AI Spiker",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            var spiker = new AiSpikerServisi(ayarlar.ServisOlustur());
            Mesgul(true);
            _iptal = new CancellationTokenSource();
            await spiker.OzetUretAsync(macId, _iptal.Token);

            if (IsDisposed)
                return;
            _degisti = false;
            VerileriYenile();
            VeriOlaylari.Bildir(this);
        }
        catch (OperationCanceledException)
        {
            // Ekran kapatıldı; yapacak bir şey yok.
        }
        catch (YapayZekaHatasi ex)
        {
            if (!IsDisposed)
                XtraMessageBox.Show(this, ex.Message, "AI Spiker", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (DogrulamaHatasi ex)
        {
            if (!IsDisposed)
                XtraMessageBox.Show(this, ex.Message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                XtraMessageBox.Show(this, "Özet üretilemedi:\n\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _iptal?.Dispose();
            _iptal = null;
            if (!IsDisposed)
                Mesgul(false);
        }
    }

    private void OzetiKaydet()
    {
        if (_gosterilenMacId is not int macId)
            return;

        _macServisi.AiOzetiKaydet(macId, _memo.Text);
        _degisti = false;
        VerileriYenile();
        VeriOlaylari.Bildir(this);
    }

    private void AyarlariAc()
    {
        using var form = new YapayZekaAyarFormu();
        form.ShowDialog(this);
        SaglayiciyiGoster();
    }

    private void Mesgul(bool mesgul)
    {
        _ilerleme.Visible = mesgul;
        _btnUret.Enabled = _btnKaydet.Enabled = _btnAyarlar.Enabled = !mesgul;
        _memo.Properties.ReadOnly = mesgul;
        _izgara.Enabled = !mesgul;
        if (mesgul)
            _lblSaglayici.Text = "AI Spiker yazıyor...";
        else
            SaglayiciyiGoster();
    }

    /// <summary>Kaydedilmemiş düzenleme varsa sorar. Devam edilebilirse true döner.</summary>
    private bool DegisiklikleriKorumaSor()
    {
        if (!_degisti || _gosterilenMacId is null)
            return true;

        var cevap = XtraMessageBox.Show(this, "Özette kaydedilmemiş değişiklik var. Kaydedilsin mi?", "AI Spiker",
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (cevap == DialogResult.Cancel)
            return false;
        if (cevap == DialogResult.Yes)
            _macServisi.AiOzetiKaydet(_gosterilenMacId.Value, _memo.Text);

        _degisti = false;
        return true;
    }

    private void Odaklan(int macId)
    {
        for (int i = 0; i < _gorunum.DataRowCount; i++)
        {
            if ((_gorunum.GetRow(i) as Mac)?.Id == macId)
            {
                _gorunum.FocusedRowHandle = i;
                _gorunum.MakeRowVisible(i);
                return;
            }
        }
    }

    private void OdaklanSessizce(int macId)
    {
        _yukleniyor = true;
        try
        {
            Odaklan(macId);
        }
        finally
        {
            _yukleniyor = false;
        }
    }
}
