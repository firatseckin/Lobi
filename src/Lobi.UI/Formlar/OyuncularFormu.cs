using DevExpress.Utils;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid.ViewInfo;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>
/// Oyuncular, takım takım: grup satırında takımın plakası, oyunu ve kadro sayısı; oyuncuda baş harf karosu ve rol
/// etiketi. Sekmelerle oyuna göre, kutuyla nick, takım ya da role göre süzülür.
/// </summary>
public class OyuncularFormu : ListeFormu
{
    private const int KaroBoyutu = 32;
    private const string KaroAlani = "Karo";
    private const string TakimAlani = "TakimSirasi";

    private readonly OyuncuServisi _servis = new();
    private readonly SuzmeSeridi _serit = new("Oyuncu, takım ya da rol ara");
    private List<Oyuncu> _oyuncular = new();
    private Dictionary<int, int> _kadroSayilari = new();

    public OyuncularFormu()
    {
        Text = "Oyuncular";
        ButonuAdlandir(BtnYeni, "Oyuncu ekle");
        ButonEkle("Profil", Simgeler.Profil, ProfilAc);
        _serit.Degisti += () => Guvenli(Suz);
        SeritEkle(_serit);

        Gorunum.OptionsFind.AlwaysVisible = false; // arama şeritte
        Gorunum.OptionsFind.AllowFindPanel = false;
        Gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        Gorunum.OptionsCustomization.AllowGroup = false;
        Gorunum.RowHeight = LogicalToDeviceUnits(46);
        Gorunum.GroupRowHeight = LogicalToDeviceUnits(46);

        var resim = new RepositoryItemPictureEdit { SizeMode = PictureSizeMode.Clip, ShowMenu = false };
        Izgara.RepositoryItems.Add(resim);

        var karo = Gorunum.Columns.AddVisible(KaroAlani, " ");
        karo.UnboundDataType = typeof(Image);
        karo.ColumnEdit = resim;
        karo.Width = LogicalToDeviceUnits(KaroBoyutu + 44); // gruplama girintisi ilk sütundan düşer
        karo.OptionsColumn.FixedWidth = true;
        karo.OptionsColumn.AllowSort = DefaultBoolean.False;
        karo.OptionsFilter.AllowFilter = false;

        var nick = Gorunum.Columns.AddVisible(nameof(Oyuncu.Nick), "Nick");
        nick.AppearanceCell.Font = new Font(EkranOgeleri.GovdeYazisi(), FontStyle.Bold);
        nick.Width = 300;
        Gorunum.Columns.AddVisible(nameof(Oyuncu.Rol), "Rol").Width = 220;
        var katilma = Gorunum.Columns.AddVisible(nameof(Oyuncu.TakimaKatilmaTarihi), "Takıma katıldı");
        katilma.DisplayFormat.FormatType = FormatType.DateTime;
        katilma.DisplayFormat.FormatString = "d MMMM yyyy";
        katilma.Width = 220;

        // Aynı adlı takım iki oyunda da olabilir; grup oyun, takım adı ve kimlikten oluşur.
        var takim = Gorunum.Columns.AddField(TakimAlani);
        takim.UnboundDataType = typeof(string);
        takim.GroupIndex = 0;

        Gorunum.CustomUnboundColumnData += (_, e) =>
        {
            if (!e.IsGetData || e.Row is not Oyuncu oyuncu)
                return;
            if (e.Column.FieldName == KaroAlani)
                e.Value = RozetCizici.OyuncuKarosu(ProfilBilesenleri.BasHarfler(oyuncu.Nick), oyuncu.Takim.RozetRengi, LogicalToDeviceUnits(KaroBoyutu));
            else if (e.Column.FieldName == TakimAlani)
                e.Value = $"{oyuncu.Takim.Oyun.Ad}\n{oyuncu.Takim.Ad}\n{oyuncu.TakimId}";
        };
        Gorunum.CustomDrawGroupRow += TakimSatiriniCiz;
        Gorunum.CustomDrawCell += RoluCiz;
        Gorunum.CustomDrawEmptyForeground += (_, e) =>
        {
            e.Appearance.ForeColor = TasarimRenkleri.Secili.Metin2;
            e.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            e.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            e.Appearance.DrawString(e.Cache, "Bu aramaya uyan oyuncu yok.", e.Bounds);
        };
    }

    protected override bool KayitYok => _oyuncular.Count == 0;

    private protected override BosBilgi BosBilgisi() => new BosBilgi("user", "Henüz oyuncu yok",
        "Oyuncular bir takımın kadrosuna eklenir. Takımın varsa buradan ekle; kaptanın davet bağlantısıyla telefondan da katılabilirler.",
        "Oyuncu ekle", YeniKayit);

    protected override void Yukle()
    {
        _oyuncular = _servis.Listele();
        _kadroSayilari = _oyuncular.GroupBy(o => o.TakimId).ToDictionary(g => g.Key, g => g.Count());
        Gorunum.Columns[nameof(Oyuncu.TakimaKatilmaTarihi)].Visible = _oyuncular.Any(o => o.TakimaKatilmaTarihi is not null);
        _serit.Visible = _oyuncular.Count > 0;
        _serit.Goster(_oyuncular.GroupBy(o => o.Takim.OyunId).Select(g => (g.First().Takim.Oyun, g.Count())).ToList());
        Suz();
    }

    private void Suz()
    {
        Izgara.DataSource = _oyuncular
            .Where(o => _serit.OyunId is not int oyun || o.Takim.OyunId == oyun)
            .Where(o => Arama.Uyar(_serit.Aranan, o.Nick, o.Rol, o.Takim.Ad, o.Takim.Kisaltma, o.Takim.Oyun.Ad))
            .ToList();
        Gorunum.ExpandAllGroups();
    }

    private void TakimSatiriniCiz(object? sender, RowObjectCustomDrawEventArgs e)
    {
        if (e.Info is not GridGroupRowInfo satir
            || Gorunum.GetRow(Gorunum.GetDataRowHandleByGroupRowHandle(e.RowHandle)) is not Oyuncu { Takim: var takim })
            return;

        int O(int piksel) => LogicalToDeviceUnits(piksel);
        satir.GroupText = string.Empty;
        e.Painter.DrawObject(e.Info); // zemin ve aç/kapa düğmesi

        var renk = TasarimRenkleri.Secili;
        int plaka = O(28), x = satir.ButtonBounds.Right + O(10);
        e.Cache.DrawImage(RozetCizici.TakimLogosu(takim, plaka), new Point(x, e.Bounds.Y + (e.Bounds.Height - plaka) / 2));
        x += RozetCizici.Genislik(plaka) + O(12);

        using var bicim = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        using var ad = new Font(e.Appearance.Font.FontFamily, O(15), FontStyle.Bold, GraphicsUnit.Pixel);
        using var yazi = new Font(e.Appearance.Font.FontFamily, O(14), GraphicsUnit.Pixel);
        int adGenisligi = Math.Min((int)e.Cache.CalcTextSize(takim.Ad, ad).Width + O(8), Math.Max(0, e.Bounds.Right - x));
        e.Cache.DrawString(takim.Ad, ad, e.Cache.GetSolidBrush(renk.Metin), new Rectangle(x, e.Bounds.Y, adGenisligi, e.Bounds.Height), bicim);
        x += adGenisligi + O(6);
        string alt = $"{takim.Oyun.Ad}, {_kadroSayilari.GetValueOrDefault(takim.Id)} / {OyuncuServisi.KadroSiniri(takim.Oyun)} oyuncu";
        e.Cache.DrawString(alt, yazi, e.Cache.GetSolidBrush(renk.Metin2), new Rectangle(x, e.Bounds.Y, Math.Max(0, e.Bounds.Right - x), e.Bounds.Height), bicim);
        e.Handled = true;
    }

    /// <summary>Rolü yuvarlak köşeli etiket olarak yazar; rol yoksa soluk bir çizgi kalır.</summary>
    private void RoluCiz(object? sender, RowCellCustomDrawEventArgs e)
    {
        if (e.Column.FieldName != nameof(Oyuncu.Rol) || Gorunum.GetRow(e.RowHandle) is not Oyuncu oyuncu)
            return;

        int O(int piksel) => LogicalToDeviceUnits(piksel);
        var renk = TasarimRenkleri.Secili;
        e.Appearance.DrawBackground(e.Cache, e.Bounds);
        using var bicim = new StringFormat(StringFormatFlags.NoWrap) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        if (oyuncu.Rol is not { } rol)
        {
            using var soluk = new Font(e.Appearance.Font.FontFamily, O(13), GraphicsUnit.Pixel);
            e.Cache.DrawString("–", soluk, e.Cache.GetSolidBrush(renk.Metin2),
                new Rectangle(e.Bounds.X + O(8), e.Bounds.Y, e.Bounds.Width - O(8), e.Bounds.Height), bicim);
            e.Handled = true;
            return;
        }

        using var yazi = new Font(e.Appearance.Font.FontFamily, O(13), FontStyle.Bold, GraphicsUnit.Pixel);
        int genislik = Math.Min((int)e.Cache.CalcTextSize(rol, yazi).Width + O(20), Math.Max(0, e.Bounds.Width - O(16)));
        var etiket = new Rectangle(e.Bounds.X + O(8), e.Bounds.Y + (e.Bounds.Height - O(26)) / 2, genislik, O(26));
        var eski = e.Cache.Graphics.SmoothingMode;
        e.Cache.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var yol = CizimKontrolu.Yuvarlak(etiket, O(4)))
            e.Cache.FillPath(e.Cache.GetSolidBrush(renk.MorZemin), yol);
        e.Cache.Graphics.SmoothingMode = eski;
        bicim.Alignment = StringAlignment.Center;
        e.Cache.DrawString(rol, yazi, e.Cache.GetSolidBrush(renk.MorMetin), etiket, bicim);
        e.Handled = true;
    }

    /// <summary>Çift tıklayınca düzenleme değil profil açılır ("kim kimdir").</summary>
    protected override void SatiraCiftTiklandi() => ProfilAc();

    private void ProfilAc()
    {
        if (SeciliKayit<Oyuncu>() is { } secili)
            OyuncuProfiliFormu.Ac(ParentForm, secili.Id);
    }

    protected override void YeniKayit()
    {
        // Seçili satırın takımı yeni oyuncu için varsayılan takım olur.
        int? takimId = (Gorunum.GetFocusedRow() as Oyuncu)?.TakimId;

        using var form = new OyuncuDuzenleFormu(null, takimId);
        if (form.ShowDialog(this) == DialogResult.OK)
            Degisti();
    }

    protected override void SeciliyiDuzenle()
    {
        if (SeciliKayit<Oyuncu>() is not { } secili)
            return;

        using var form = new OyuncuDuzenleFormu(_servis.Getir(secili.Id), null);
        if (form.ShowDialog(this) == DialogResult.OK)
            Degisti();
    }

    protected override void SeciliyiSil()
    {
        if (SeciliKayit<Oyuncu>() is not { } secili || !Onayla($"{secili.Nick} ({secili.Takim.Ad}) silinsin mi?"))
            return;

        _servis.Sil(secili.Id);
        Degisti();
    }

    private void Degisti()
    {
        VerileriYenile();
        VeriDegistiBildir();
    }
}
