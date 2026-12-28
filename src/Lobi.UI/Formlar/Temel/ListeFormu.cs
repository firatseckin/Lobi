using System.Collections;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraGrid.Views.Tile;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>
/// Kayıt listeleyen ekranların ortak atası: üstte Yeni / Düzenle / Sil / Yenile düğmeleri, altında arama
/// panelli DevExpress tablosu. Hiç kayıt yokken tablonun yerinde <see cref="BosBilgi"/> durur. Türeyen formlar
/// yalnızca sütunlarını ve Yukle / YeniKayit / SeciliyiDuzenle / SeciliyiSil metotlarını yazar.
/// </summary>
public class ListeFormu : XtraForm, IYenilenebilir
{
    private readonly PanelControl _ustPanel;
    private readonly BosDurum _bos = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly List<(SimpleButton Dugme, string Simge)> _dugmeler = new();
    private readonly List<SimpleButton> _kayitDugmeleri = new(); // liste boşken basılacak bir şey bulamayanlar

    public ListeFormu()
    {
        Size = new Size(1000, 640);

        Izgara = new GridControl { Dock = DockStyle.Fill };
        Gorunum = new GridView(Izgara);
        Izgara.MainView = Gorunum;

        Gorunum.OptionsBehavior.Editable = false;
        Gorunum.OptionsFind.AlwaysVisible = true;
        Gorunum.OptionsView.ShowGroupPanel = false;
        Gorunum.OptionsView.ShowIndicator = false;
        Gorunum.OptionsDetail.EnableMasterViewMode = false;
        Gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        Gorunum.FocusRectStyle = DrawFocusRectStyle.RowFocus;
        Gorunum.RowHeight = LogicalToDeviceUnits(36);
        Gorunum.Appearance.Row.Font = Gorunum.Appearance.HeaderPanel.Font = Gorunum.Appearance.GroupRow.Font = EkranOgeleri.GovdeYazisi();

        Gorunum.DoubleClick += (_, _) =>
        {
            var vurus = Gorunum.CalcHitInfo(Izgara.PointToClient(MousePosition));
            if (vurus.InRow && Gorunum.IsDataRow(vurus.RowHandle))
                Guvenli(SatiraCiftTiklandi);
        };
        Gorunum.KeyDown += (_, e) => TusaBasildi(e);

        _ustPanel = new PanelControl { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(52), BorderStyle = BorderStyles.NoBorder };
        BtnYeni = ButonEkle("Yeni", Simgeler.Ekle, YeniKayit, kayitGerekir: false);
        BtnDuzenle = ButonEkle("Düzenle", Simgeler.Duzenle, SeciliyiDuzenle);
        BtnSil = ButonEkle("Sil", Simgeler.Sil, SeciliyiSil);
        BtnYenile = ButonEkle("Yenile", Simgeler.Yenile, VerileriYenile, kayitGerekir: false);

        // Sıra önemli: önce Fill, sonra Top eklenir ki üst panel tablonun üstüne yerleşsin.
        Controls.Add(Izgara);
        Controls.Add(_bos);
        Controls.Add(_ustPanel);

        Load += (_, _) => Guvenli(VerileriYenile);
        EventHandler temaDegisti = (_, _) => TemayiUygula();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        FormClosed += (_, _) => UserLookAndFeel.Default.StyleChanged -= temaDegisti;
    }

    protected GridControl Izgara { get; }

    /// <summary>Varsayılan tablo görünümü; ekran <see cref="Izgara"/>'ya başka bir görünüm de verebilir.</summary>
    protected GridView Gorunum { get; }

    /// <summary>Ekranda görünen görünüm: tablo ya da kartlar.</summary>
    protected ColumnView Etkin => (ColumnView)Izgara.MainView;

    protected SimpleButton BtnYeni { get; }

    protected SimpleButton BtnDuzenle { get; }

    protected SimpleButton BtnSil { get; }

    protected SimpleButton BtnYenile { get; }

    /// <summary>Verileri yeniden yükler, seçili kaydı ve bakılan yeri korur.</summary>
    public void VerileriYenile()
    {
        int? seciliId = (OdaktakiKayit as BaseEntity)?.Id;
        int odak = Etkin.FocusedRowHandle, konum = Konum;
        bool grupta = Etkin == Gorunum && Gorunum.IsGroupRow(odak);

        Yukle();
        ListeyiGoster();
        Gorunum.ExpandAllGroups();

        if (seciliId is int id)
            KaydaOdaklan(id);
        else if (grupta && Etkin.IsValidRowHandle(odak))
            Etkin.FocusedRowHandle = odak; // odak grup başlığındaysa bir kayda kaymasın
        Konum = konum; // telefondan gelen değişiklik kullanıcının baktığı yeri kaydırmasın
    }

    /// <summary>
    /// Listeyi ya da görünecek kayıt yoksa yerine açıklamayı gösterir; kayıt gerektiren düğmeler de buna göre açılır.
    /// Ekran kendi süzgecini uygulayınca da çağrılır.
    /// </summary>
    protected void ListeyiGoster()
    {
        bool bos = Izgara.DataSource is not ICollection { Count: > 0 };
        if (bos)
            _bos.Goster(BosBilgisi());
        _bos.Visible = bos;
        Izgara.Visible = !bos;
        foreach (var dugme in _kayitDugmeleri)
            dugme.Enabled = !bos;
        TemayiUygula();
    }

    /// <summary>Kaydırma konumu.</summary>
    protected virtual int Konum
    {
        get => Gorunum.TopRowIndex;
        set => Gorunum.TopRowIndex = value;
    }

    /// <summary>
    /// Görünecek kayıt yokken tablonun yerinde duran açıklama. Kendi süzgeci olan ekran, hiç kayıt olmamasıyla
    /// aramanın sonuç vermemesini burada ayırır.
    /// </summary>
    private protected virtual BosBilgi BosBilgisi() => new("inbox", "Henüz kayıt yok", "Eklediğin kayıtlar burada listelenir.");

    protected virtual void Yukle()
    {
    }

    protected virtual void YeniKayit()
    {
    }

    protected virtual void SeciliyiDuzenle()
    {
    }

    protected virtual void SeciliyiSil()
    {
    }

    /// <summary>Satıra çift tıklanınca ya da Enter'a basılınca çalışır; varsayılanı düzenlemedir.</summary>
    protected virtual void SatiraCiftTiklandi() => SeciliyiDuzenle();

    protected void TusaBasildi(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete)
            Guvenli(SeciliyiSil);
        else if (e.KeyCode == Keys.Enter)
            Guvenli(SatiraCiftTiklandi);
    }

    /// <summary>
    /// Odaktaki kayıt; odak grup başlığındaysa null. GetFocusedRow tek başına yetmez: başlıkta grubun ilk kaydını döndürür.
    /// </summary>
    private object? OdaktakiKayit => Etkin.IsDataRow(Etkin.FocusedRowHandle) ? Etkin.GetFocusedRow() : null;

    /// <summary>Odaktaki satırın kaydı; grup başlığında ya da boş tabloda kullanıcıyı uyarıp null döner.</summary>
    protected T? SeciliKayit<T>() where T : class
    {
        if (OdaktakiKayit is T kayit)
            return kayit;

        XtraMessageBox.Show(this, "Önce listeden bir kayıt seçin.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        return null;
    }

    protected void KaydaOdaklan(int id)
    {
        for (int i = 0; i < Etkin.DataRowCount; i++)
        {
            if ((Etkin.GetRow(i) as BaseEntity)?.Id != id)
                continue;

            Etkin.FocusedRowHandle = i;
            if (Etkin == Gorunum)
                Gorunum.MakeRowVisible(i);
            return;
        }
    }

    /// <summary>Eklemeden önceki kimliklerde olmayan kaydı seçer ve görünür yere getirir.</summary>
    protected void YeniyeOdaklan(IReadOnlySet<int> oncekiler)
    {
        for (int i = 0; i < Etkin.DataRowCount; i++)
        {
            if (Etkin.GetRow(i) is not BaseEntity kayit || oncekiler.Contains(kayit.Id))
                continue;

            KaydaOdaklan(kayit.Id);
            (Etkin as TileView)?.MakeRowVisible(i);
            return;
        }
    }

    protected bool Onayla(string mesaj) =>
        XtraMessageBox.Show(this, mesaj, "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    /// <summary>Ana forma ve açık diğer ekranlara veri değiştiğini haber verir.</summary>
    protected void VeriDegistiBildir() => VeriOlaylari.Bildir(this);

    /// <summary>
    /// Bir işlemi çalıştırır; kural ihlallerini uyarı, beklenmeyen hataları hata mesajı olarak gösterir.
    /// </summary>
    protected void Guvenli(Action islem) => Islem.Guvenli(this, islem);

    /// <summary>Bu ekranda gerekmeyen bir düğmeyi kaldırır, kalanları sola kaydırır.</summary>
    protected void ButonuKaldir(SimpleButton buton)
    {
        _ustPanel.Controls.Remove(buton);
        _dugmeler.RemoveAll(d => d.Dugme == buton);
        _kayitDugmeleri.Remove(buton);
        DugmeleriDiz();
    }

    /// <summary>Düğmenin yazısını (ve verilirse simgesini) değiştirir.</summary>
    protected void ButonuAdlandir(SimpleButton buton, string yazi, string? simge = null)
    {
        buton.Text = yazi;
        int sira = _dugmeler.FindIndex(d => d.Dugme == buton);
        if (simge is not null)
            _dugmeler[sira] = (buton, simge);
        TemayiUygula();
        DugmeleriDiz();
    }

    /// <summary>Üst panele, öncekilerin sağına bir düğme ekler.</summary>
    /// <param name="simge">Çizgi simgenin adı.</param>
    /// <param name="kayitGerekir">Liste boşken düğme basılamaz görünür.</param>
    protected SimpleButton ButonEkle(string yazi, string simge, Action islem, bool kayitGerekir = true)
    {
        var buton = EkranOgeleri.Dugme(this, yazi, islem);
        buton.Appearance.Font = EkranOgeleri.GovdeYazisi();
        _ustPanel.Controls.Add(buton);
        _dugmeler.Add((buton, simge));
        if (kayitGerekir)
            _kayitDugmeleri.Add(buton);
        EkranOgeleri.Boya(buton, simge);
        DugmeleriDiz();
        return buton;
    }

    /// <summary>Düğmelerin altına, listenin üstüne boydan boya bir kontrol yerleştirir (sekmeler ve arama).</summary>
    protected void SeritEkle(Control serit)
    {
        serit.Dock = DockStyle.Top;
        Controls.Add(serit);
        Controls.SetChildIndex(serit, Controls.GetChildIndex(_ustPanel));
    }

    private void DugmeleriDiz()
    {
        int x = LogicalToDeviceUnits(5);
        foreach (var (dugme, _) in _dugmeler)
        {
            dugme.Bounds = new Rectangle(x, LogicalToDeviceUnits(8), EkranOgeleri.Genislik(dugme), LogicalToDeviceUnits(36));
            x = dugme.Right + LogicalToDeviceUnits(8);
        }
    }

    protected virtual void TemayiUygula()
    {
        foreach (var (dugme, simge) in _dugmeler)
            EkranOgeleri.Boya(dugme, simge, ana: dugme == BtnYeni);
        _bos.TemayiUygula();
    }
}
