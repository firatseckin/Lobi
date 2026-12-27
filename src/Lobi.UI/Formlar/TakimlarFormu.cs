using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Menu;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraLayout;
using DevExpress.XtraLayout.Utils;

namespace Lobi.UI.Formlar;

/// <summary>Takımların oyuna göre gruplanıp rozetleriyle listelendiği ekran.</summary>
public class TakimlarFormu : ListeFormu
{
    private const int RozetBoyutu = 30;
    private const string RozetAlani = "Rozet";
    private const string OyuncuSayisiAlani = "OyuncuSayisi";
    private readonly TakimServisi _servis = new();
    private readonly SimpleButton _btnDavet;

    public TakimlarFormu()
    {
        Text = "Takımlar";
        Gorunum.RowHeight = 40;
        ButonEkle("Profil", Simgeler.Profil, ProfilAc);
        _btnDavet = ButonEkle("Davet et", Simgeler.Cizgi("qr-code", MarkaRenkleri.Mor), DavetEt);

        var resim = new RepositoryItemPictureEdit { SizeMode = PictureSizeMode.Squeeze, ShowMenu = false };
        Izgara.RepositoryItems.Add(resim);

        var rozet = Gorunum.Columns.AddVisible(RozetAlani, " ");
        rozet.UnboundDataType = typeof(Image);
        rozet.ColumnEdit = resim;
        rozet.Width = RozetCizici.Genislik(RozetBoyutu) + 14;
        rozet.OptionsColumn.FixedWidth = true;
        rozet.OptionsColumn.AllowSort = DefaultBoolean.False;
        rozet.OptionsFilter.AllowFilter = false;

        Gorunum.Columns.AddVisible(nameof(Takim.Ad), "Takım");
        Gorunum.Columns.AddVisible(nameof(Takim.Kisaltma), "Kısaltma");

        var oyun = Gorunum.Columns.AddVisible("Oyun.Ad", "Oyun");
        oyun.GroupIndex = 0;

        var oyuncuSayisi = Gorunum.Columns.AddVisible(OyuncuSayisiAlani, "Oyuncu sayısı");
        oyuncuSayisi.UnboundDataType = typeof(int);
        oyuncuSayisi.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;

        Gorunum.CustomUnboundColumnData += (_, e) =>
        {
            if (!e.IsGetData || e.Row is not Takim takim)
                return;
            if (e.Column.FieldName == RozetAlani)
                e.Value = RozetCizici.TakimLogosu(takim, RozetBoyutu);
            else if (e.Column.FieldName == OyuncuSayisiAlani)
                e.Value = takim.Oyuncular.Count;
        };
    }

    protected override void Yukle() => Izgara.DataSource = _servis.Listele();

    /// <summary>Seçili takımın profilini açar.</summary>
    private void ProfilAc()
    {
        if (SeciliKayit<Takim>() is { } secili)
            TakimProfiliFormu.Ac(ParentForm, secili.Id);
    }

    /// <summary>Seçili takımı, oyununda kaydı süren turnuvaya davet eder; birden çok turnuva varsa menüden seçtirir.</summary>
    private void DavetEt()
    {
        if (SeciliKayit<Takim>() is not { } secili)
            return;

        var turnuvalar = new KayitServisi().KayitTurnuvalari().Where(t => t.OyunId == secili.OyunId).ToList();
        if (turnuvalar.Count == 0)
        {
            throw new DogrulamaHatasi(
                $"{secili.Oyun.Ad} için kaydı süren turnuva yok. Turnuvalar ekranından Yeni'ye basıp \"Kayıtla topla\"yı seçin, sonra takımı davet edin.");
        }

        if (turnuvalar.Count == 1)
        {
            BaglantiFormu.Davet(this, secili, turnuvalar[0]);
            return;
        }

        var menu = new DXPopupMenu();
        foreach (var turnuva in turnuvalar)
            menu.Items.Add(new DXMenuItem(turnuva.Ad, (_, _) => Guvenli(() => BaglantiFormu.Davet(this, secili, turnuva))));
        MenuManagerHelper.ShowMenu(menu, UserLookAndFeel.Default, null, _btnDavet, new Point(0, _btnDavet.Height));
    }

    protected override void YeniKayit()
    {
        using var form = new TakimDuzenleFormu(null);
        if (form.ShowDialog(this) == DialogResult.OK)
            Degisti();
    }

    protected override void SeciliyiDuzenle()
    {
        if (SeciliKayit<Takim>() is not { } secili)
            return;

        using var form = new TakimDuzenleFormu(_servis.Getir(secili.Id));
        if (form.ShowDialog(this) == DialogResult.OK)
            Degisti();
    }

    protected override void SeciliyiSil()
    {
        if (SeciliKayit<Takim>() is not { } secili)
            return;

        int oyuncu = secili.Oyuncular.Count;
        string mesaj = oyuncu > 0
            ? $"{secili.Ad} takımı ve {oyuncu} oyuncusu silinecek. Emin misiniz?"
            : $"{secili.Ad} takımı silinsin mi?";
        if (!Onayla(mesaj))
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
