using Lobi.Entities;
using DevExpress.Utils;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Puan tablosunu gösteren hazır DevExpress tablosu (GridControl'den türetildi).
/// Fikstür ekranında ve Puan Tablosu ekranında aynı görünümle kullanılır.
/// </summary>
public class PuanTablosuIzgarasi : GridControl
{
    private readonly GridView _gorunum;
    private readonly int _rozetBoyutu;

    public PuanTablosuIzgarasi(int rozetBoyutu = 24)
    {
        _rozetBoyutu = rozetBoyutu;
        _gorunum = new GridView(this);
        MainView = _gorunum;

        _gorunum.OptionsBehavior.Editable = false;
        _gorunum.OptionsView.ShowGroupPanel = false;
        _gorunum.OptionsView.ShowIndicator = false;
        _gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        _gorunum.OptionsCustomization.AllowSort = false;
        _gorunum.OptionsCustomization.AllowGroup = false;
        _gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        _gorunum.FocusRectStyle = DrawFocusRectStyle.RowFocus;
        _gorunum.RowHeight = rozetBoyutu + 8;

        var resim = new RepositoryItemPictureEdit { SizeMode = PictureSizeMode.Squeeze, ShowMenu = false };
        RepositoryItems.Add(resim);

        Sutun(nameof(Satir.Sira), "#", "Sıra", 36);
        var rozet = Sutun(nameof(Satir.Rozet), " ", null, RozetCizici.Genislik(rozetBoyutu) + 14);
        rozet.ColumnEdit = resim;
        var takim = _gorunum.Columns.AddVisible(nameof(Satir.Takim), "Takım");
        takim.MinWidth = 120;
        Sutun(nameof(Satir.O), "O", "Oynanan maç");
        Sutun(nameof(Satir.G), "G", "Galibiyet");
        Sutun(nameof(Satir.B), "B", "Beraberlik");
        Sutun(nameof(Satir.M), "M", "Mağlubiyet");
        Sutun(nameof(Satir.A), "A", "Aldığı harita / raunt");
        Sutun(nameof(Satir.Y), "Y", "Verdiği harita / raunt");
        Sutun(nameof(Satir.Av), "Av", "Averaj (A - Y)", 46);
        var puan = Sutun(nameof(Satir.P), "P", "Puan", 44);
        puan.AppearanceCell.Font = new Font("Segoe UI Semibold", 10f);

        _gorunum.DoubleClick += (_, _) =>
        {
            var vurus = _gorunum.CalcHitInfo(PointToClient(MousePosition));
            if (vurus.InRow && _gorunum.GetRow(vurus.RowHandle) is Satir satir)
                TakimCiftTiklandi?.Invoke(this, satir.TakimId);
        };

        // Lider kalın yazılır.
        _gorunum.RowCellStyle += (_, e) =>
        {
            if (_gorunum.GetRow(e.RowHandle) is Satir { Sira: 1, O: > 0 })
                e.Appearance.FontStyleDelta = FontStyle.Bold;
        };
    }

    /// <summary>Bir takımın satırına çift tıklanınca takımın kimliğiyle tetiklenir.</summary>
    public event EventHandler<int>? TakimCiftTiklandi;

    public void Goster(IEnumerable<PuanSatiri> satirlar) =>
        DataSource = satirlar
            .Select(s => new Satir(
                s.Sira,
                RozetCizici.TakimLogosu(s.Takim, _rozetBoyutu),
                s.TakimAdi,
                s.Oynanan, s.Galibiyet, s.Beraberlik, s.Maglubiyet,
                s.Atilan, s.Yenilen, s.Averaj, s.Puan,
                s.Takim.Id))
            .ToList();

    private DevExpress.XtraGrid.Columns.GridColumn Sutun(string alan, string baslik, string? ipucu, int genislik = 38)
    {
        var sutun = _gorunum.Columns.AddVisible(alan, baslik);
        sutun.Width = genislik;
        sutun.OptionsColumn.FixedWidth = true;
        sutun.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        sutun.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
        if (ipucu is not null)
            sutun.ToolTip = ipucu;
        return sutun;
    }

    public sealed record Satir(int Sira, Image Rozet, string Takim, int O, int G, int B, int M, int A, int Y, int Av, int P, int TakimId);
}
