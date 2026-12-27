using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;

namespace Lobi.UI.Formlar;

/// <summary>Oyuncuların oyun ve takıma göre gruplanıp listelendiği ekran.</summary>
public class OyuncularFormu : ListeFormu
{
    private const int RozetBoyutu = 22;
    private const string RozetAlani = "Rozet";
    private readonly OyuncuServisi _servis = new();

    public OyuncularFormu()
    {
        Text = "Oyuncular";
        Gorunum.RowHeight = 30;
        ButonEkle("Profil", Simgeler.Profil, ProfilAc);

        var resim = new RepositoryItemPictureEdit { SizeMode = PictureSizeMode.Squeeze, ShowMenu = false };
        Izgara.RepositoryItems.Add(resim);

        var rozet = Gorunum.Columns.AddVisible(RozetAlani, " ");
        rozet.UnboundDataType = typeof(Image);
        rozet.ColumnEdit = resim;
        rozet.Width = RozetCizici.Genislik(RozetBoyutu) + 14 + 44; // iki gruplama düzeyinin girintisi ilk sütundan düşer
        rozet.OptionsColumn.FixedWidth = true;
        rozet.OptionsColumn.AllowSort = DefaultBoolean.False;
        rozet.OptionsFilter.AllowFilter = false;

        Gorunum.Columns.AddVisible(nameof(Oyuncu.Nick), "Nick");
        Gorunum.Columns.AddVisible(nameof(Oyuncu.Rol), "Rol");

        var oyun = Gorunum.Columns.AddVisible("Takim.Oyun.Ad", "Oyun");
        oyun.GroupIndex = 0;
        var takim = Gorunum.Columns.AddVisible("Takim.Ad", "Takım");
        takim.GroupIndex = 1;

        Gorunum.CustomUnboundColumnData += (_, e) =>
        {
            if (e.IsGetData && e.Column.FieldName == RozetAlani && e.Row is Oyuncu oyuncu)
                e.Value = RozetCizici.TakimLogosu(oyuncu.Takim, RozetBoyutu);
        };
    }

    protected override void Yukle() => Izgara.DataSource = _servis.Listele();

    /// <summary>Seçili oyuncunun profilini açar ("kim kimdir").</summary>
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
