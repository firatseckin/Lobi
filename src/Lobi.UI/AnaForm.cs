using Lobi.Business;
using Lobi.UI.Formlar;
using Lobi.UI.Yardimcilar;
using DevExpress.XtraBars;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraEditors;

namespace Lobi.UI;

/// <summary>
/// Uygulamanın ana penceresi. Ribbon menüsünden açılan ekranlar,
/// XtraTabbedMdiManager sayesinde sekmeler halinde gösterilir.
/// </summary>
public partial class AnaForm : RibbonForm
{
    public AnaForm()
    {
        InitializeComponent();
        bsiTarih.Caption = DateTime.Now.ToString("dd MMMM yyyy, dddd");
        SimgeleriYukle();
        IconOptions.Icon = Gorseller.UygulamaSimgesi;

        // Açılışta ana sayfa gelir; kapatılırsa Ribbon'daki "Ana Sayfa" ile yeniden açılır.
        Load += (_, _) => EkranAc<AnaSayfaFormu>();

        VeriOlaylari.Degisti += VeriDegisti;
        FormClosed += (_, _) => VeriOlaylari.Degisti -= VeriDegisti;
    }

    /// <summary>Durum çubuğunda veritabanındaki kayıt sayılarını gösterir.</summary>
    public void VeritabaniDurumunuGoster(VeritabaniOzeti ozet)
    {
        bsiDurum.Caption =
            $"Hazır  •  {ozet.OyunSayisi} oyun, {ozet.TakimSayisi} takım, " +
            $"{ozet.OyuncuSayisi} oyuncu, {ozet.TurnuvaSayisi} turnuva";

        if (ozet.OrnekVeriEklendi)
            bsiDurum.Caption += "  •  örnek veri eklendi";
    }

    /// <summary>
    /// Ribbon butonlarına DevExpress'in hazır SVG simgelerini atar.
    /// </summary>
    private void SimgeleriYukle()
    {
        SimgeAta(bbiAnaSayfa, "icon builder/actions_home.svg");
        SimgeAta(bbiOyunlar, "icon builder/electronics_desktopwindows.svg");
        SimgeAta(bbiTakimlar, "outlook inspired/customers.svg");
        SimgeAta(bbiOyuncular, "business objects/bo_employee.svg");
        SimgeAta(bbiTurnuvalar, "outlook inspired/employeequickaward.svg");
        SimgeAta(bbiMaclar, "icon builder/actions_calendar.svg");
        SimgeAta(bbiPuanTablosu, "outlook inspired/listnumbers.svg");
        SimgeAta(bbiAiSpiker, Simgeler.Mikrofon);
        SimgeAta(bbiAiTahmin, Simgeler.YapayZeka);
        SimgeAta(bbiKarsilastir, Simgeler.Karsilastir);
        SimgeAta(bbiRaporlar, Simgeler.Rapor);
    }

    private static void SimgeAta(BarItem item, string yol) => item.ImageOptions.SvgImage = Simgeler.Getir(yol);

    private void bbiAnaSayfa_ItemClick(object sender, ItemClickEventArgs e) => EkranAc<AnaSayfaFormu>();

    private void bbiOyunlar_ItemClick(object sender, ItemClickEventArgs e) => EkranAc<OyunlarFormu>();

    private void bbiTakimlar_ItemClick(object sender, ItemClickEventArgs e) => EkranAc<TakimlarFormu>();

    private void bbiOyuncular_ItemClick(object sender, ItemClickEventArgs e) => EkranAc<OyuncularFormu>();

    private void bbiTurnuvalar_ItemClick(object sender, ItemClickEventArgs e) => EkranAc<TurnuvalarFormu>();

    private void bbiMaclar_ItemClick(object sender, ItemClickEventArgs e) => EkranAc<MaclarFormu>();

    private void bbiPuanTablosu_ItemClick(object sender, ItemClickEventArgs e) => EkranAc<PuanTablosuFormu>();

    private void bbiAiSpiker_ItemClick(object sender, ItemClickEventArgs e) => EkranAc<AiSpikerFormu>();

    private void bbiRaporlar_ItemClick(object sender, ItemClickEventArgs e) => EkranAc<RaporlarFormu>();

    private void bbiAiTahmin_ItemClick(object sender, ItemClickEventArgs e) => MacOnuFormu.Ac(this);

    private void bbiKarsilastir_ItemClick(object sender, ItemClickEventArgs e) => MacOnuFormu.Ac(this);

    /// <summary>Bir ekranı sekme olarak açar; zaten açıksa ona geçer.</summary>
    public void EkranAc<TForm>() where TForm : Form, new()
    {
        var acik = MdiChildren.OfType<TForm>().FirstOrDefault();
        if (acik is not null)
        {
            acik.Activate();
            return;
        }

        new TForm { MdiParent = this }.Show();
    }

    /// <summary>
    /// Bir ekranda veri değişince durum çubuğunu ve açık diğer ekranları günceller
    /// (örn. takım silinince Oyuncular listesi, turnuva silinince onun fikstür sekmesi).
    /// </summary>
    private void VeriDegisti(object? gonderen, EventArgs e)
    {
        try
        {
            VeritabaniDurumunuGoster(VeritabaniServisi.Ozet());
            foreach (var ekran in MdiChildren.OfType<IYenilenebilir>().Where(f => f != gonderen).ToList())
                ekran.VerileriYenile();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, "Ekranlar yenilenemedi:\n\n" + ex.Message, "Hata",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
