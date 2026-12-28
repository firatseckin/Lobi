namespace Lobi.UI;

partial class AnaForm
{
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    ///  Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        icerik = new DevExpress.XtraBars.FluentDesignSystem.FluentDesignFormContainer();
        solPanel = new Panel();
        altMenu = new DevExpress.XtraBars.Navigation.AccordionControl();
        menu = new DevExpress.XtraBars.Navigation.AccordionControl();
        ogeAnaSayfa = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        grpKayitlar = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeOyunlar = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeTakimlar = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeOyuncular = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        grpTurnuva = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeTurnuvalar = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeMaclar = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogePuanTablosu = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeKralliklar = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeKarsilastir = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        grpSosyal = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeBasvurular = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogePaylasim = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeDuyuru = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        grpYapayZeka = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeAiSpiker = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeAiTahmin = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        grpRaporlar = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeRaporlar = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        ogeAyarlar = new DevExpress.XtraBars.Navigation.AccordionControlElement();
        baslikCubugu = new DevExpress.XtraBars.FluentDesignSystem.FluentDesignFormControl();
        bbiGeri = new DevExpress.XtraBars.BarButtonItem();
        bsiAd = new DevExpress.XtraBars.BarStaticItem();
        bsiAltBaslik = new DevExpress.XtraBars.BarStaticItem();
        solPanel.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)altMenu).BeginInit();
        ((System.ComponentModel.ISupportInitialize)menu).BeginInit();
        ((System.ComponentModel.ISupportInitialize)baslikCubugu).BeginInit();
        SuspendLayout();
        // 
        // icerik
        // 
        icerik.Dock = DockStyle.Fill;
        icerik.Location = new Point(216, 36);
        icerik.Name = "icerik";
        icerik.Size = new Size(1064, 724);
        icerik.TabIndex = 0;
        // 
        // solPanel
        // 
        solPanel.Controls.Add(menu);
        solPanel.Controls.Add(altMenu);
        solPanel.Dock = DockStyle.Left;
        solPanel.Location = new Point(0, 36);
        solPanel.Name = "solPanel";
        solPanel.Size = new Size(216, 724);
        solPanel.TabIndex = 1;
        // 
        // altMenu
        // 
        altMenu.AllowItemSelection = true;
        altMenu.Dock = DockStyle.Bottom;
        altMenu.Elements.AddRange(new DevExpress.XtraBars.Navigation.AccordionControlElement[] { ogeAyarlar });
        altMenu.Location = new Point(0, 680);
        altMenu.Name = "altMenu";
        altMenu.OptionsMinimizing.AllowMinimizeMode = DevExpress.Utils.DefaultBoolean.False;
        altMenu.ScrollBarMode = DevExpress.XtraBars.Navigation.ScrollBarMode.Hidden;
        altMenu.ShowFilterControl = DevExpress.XtraBars.Navigation.ShowFilterControl.Never;
        altMenu.Size = new Size(216, 44);
        altMenu.TabIndex = 1;
        altMenu.ViewType = DevExpress.XtraBars.Navigation.AccordionControlViewType.HamburgerMenu;
        altMenu.CustomDrawElement += menu_CustomDrawElement;
        altMenu.ElementClick += menu_ElementClick;
        // 
        // menu
        // 
        menu.AllowItemSelection = true;
        menu.Dock = DockStyle.Fill;
        menu.Elements.AddRange(new DevExpress.XtraBars.Navigation.AccordionControlElement[] { ogeAnaSayfa, grpKayitlar, grpTurnuva, grpSosyal, grpYapayZeka, grpRaporlar });
        menu.ExpandElementMode = DevExpress.XtraBars.Navigation.ExpandElementMode.Multiple;
        menu.ExpandGroupOnHeaderClick = false;
        menu.Location = new Point(0, 0);
        menu.Name = "menu";
        menu.OptionsMinimizing.AllowMinimizeMode = DevExpress.Utils.DefaultBoolean.False;
        menu.ScrollBarMode = DevExpress.XtraBars.Navigation.ScrollBarMode.Touch;
        menu.ShowFilterControl = DevExpress.XtraBars.Navigation.ShowFilterControl.Never;
        menu.ShowGroupExpandButtons = false;
        menu.Size = new Size(216, 680);
        menu.TabIndex = 0;
        menu.ViewType = DevExpress.XtraBars.Navigation.AccordionControlViewType.HamburgerMenu;
        menu.CustomDrawElement += menu_CustomDrawElement;
        menu.ElementClick += menu_ElementClick;
        // 
        // ogeAnaSayfa
        // 
        ogeAnaSayfa.Name = "ogeAnaSayfa";
        ogeAnaSayfa.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeAnaSayfa.Text = "Ana Sayfa";
        // 
        // grpKayitlar
        // 
        grpKayitlar.Elements.AddRange(new DevExpress.XtraBars.Navigation.AccordionControlElement[] { ogeOyunlar, ogeTakimlar, ogeOyuncular });
        grpKayitlar.Expanded = true;
        grpKayitlar.Name = "grpKayitlar";
        grpKayitlar.Text = "Kayıtlar";
        // 
        // ogeOyunlar
        // 
        ogeOyunlar.Name = "ogeOyunlar";
        ogeOyunlar.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeOyunlar.Text = "Oyunlar";
        // 
        // ogeTakimlar
        // 
        ogeTakimlar.Name = "ogeTakimlar";
        ogeTakimlar.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeTakimlar.Text = "Takımlar";
        // 
        // ogeOyuncular
        // 
        ogeOyuncular.Name = "ogeOyuncular";
        ogeOyuncular.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeOyuncular.Text = "Oyuncular";
        // 
        // grpTurnuva
        // 
        grpTurnuva.Elements.AddRange(new DevExpress.XtraBars.Navigation.AccordionControlElement[] { ogeTurnuvalar, ogeMaclar, ogePuanTablosu, ogeKralliklar, ogeKarsilastir });
        grpTurnuva.Expanded = true;
        grpTurnuva.Name = "grpTurnuva";
        grpTurnuva.Text = "Turnuva";
        // 
        // ogeTurnuvalar
        // 
        ogeTurnuvalar.Name = "ogeTurnuvalar";
        ogeTurnuvalar.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeTurnuvalar.Text = "Turnuvalar";
        // 
        // ogeMaclar
        // 
        ogeMaclar.Name = "ogeMaclar";
        ogeMaclar.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeMaclar.Text = "Maçlar";
        // 
        // ogePuanTablosu
        // 
        ogePuanTablosu.Name = "ogePuanTablosu";
        ogePuanTablosu.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogePuanTablosu.Text = "Puan Tablosu";
        // 
        // ogeKralliklar
        // 
        ogeKralliklar.Name = "ogeKralliklar";
        ogeKralliklar.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeKralliklar.Text = "Krallıklar";
        // 
        // ogeKarsilastir
        // 
        ogeKarsilastir.Name = "ogeKarsilastir";
        ogeKarsilastir.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeKarsilastir.Text = "Karşılaştır";
        // 
        // grpSosyal
        // 
        grpSosyal.Elements.AddRange(new DevExpress.XtraBars.Navigation.AccordionControlElement[] { ogeBasvurular, ogePaylasim, ogeDuyuru });
        grpSosyal.Expanded = true;
        grpSosyal.Name = "grpSosyal";
        grpSosyal.Text = "Sosyal";
        // 
        // ogeBasvurular
        // 
        ogeBasvurular.Name = "ogeBasvurular";
        ogeBasvurular.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeBasvurular.Text = "Başvurular";
        // 
        // ogePaylasim
        // 
        ogePaylasim.Name = "ogePaylasim";
        ogePaylasim.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogePaylasim.Text = "Paylaşım";
        // 
        // ogeDuyuru
        // 
        ogeDuyuru.Name = "ogeDuyuru";
        ogeDuyuru.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeDuyuru.Text = "Duyuru";
        // 
        // grpYapayZeka
        // 
        grpYapayZeka.Elements.AddRange(new DevExpress.XtraBars.Navigation.AccordionControlElement[] { ogeAiSpiker, ogeAiTahmin });
        grpYapayZeka.Expanded = true;
        grpYapayZeka.Name = "grpYapayZeka";
        grpYapayZeka.Text = "Yapay Zekâ";
        // 
        // ogeAiSpiker
        // 
        ogeAiSpiker.Name = "ogeAiSpiker";
        ogeAiSpiker.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeAiSpiker.Text = "AI Spiker";
        // 
        // ogeAiTahmin
        // 
        ogeAiTahmin.Name = "ogeAiTahmin";
        ogeAiTahmin.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeAiTahmin.Text = "AI Tahmin";
        // 
        // grpRaporlar
        // 
        grpRaporlar.Elements.AddRange(new DevExpress.XtraBars.Navigation.AccordionControlElement[] { ogeRaporlar });
        grpRaporlar.Expanded = true;
        grpRaporlar.Name = "grpRaporlar";
        grpRaporlar.Text = "Raporlar";
        // 
        // ogeRaporlar
        // 
        ogeRaporlar.Name = "ogeRaporlar";
        ogeRaporlar.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeRaporlar.Text = "Raporlar";
        // 
        // ogeAyarlar
        // 
        ogeAyarlar.Name = "ogeAyarlar";
        ogeAyarlar.Style = DevExpress.XtraBars.Navigation.ElementStyle.Item;
        ogeAyarlar.Text = "Ayarlar";
        // 
        // baslikCubugu
        // 
        baslikCubugu.FluentDesignForm = this;
        baslikCubugu.Items.AddRange(new DevExpress.XtraBars.BarItem[] { bbiGeri, bsiAd, bsiAltBaslik });
        baslikCubugu.Location = new Point(0, 0);
        baslikCubugu.Name = "baslikCubugu";
        baslikCubugu.Size = new Size(1280, 36);
        baslikCubugu.TabIndex = 2;
        baslikCubugu.TabStop = false;
        baslikCubugu.TitleItemLinks.Add(bbiGeri);
        baslikCubugu.TitleItemLinks.Add(bsiAd);
        baslikCubugu.TitleItemLinks.Add(bsiAltBaslik);
        // 
        // bsiAd
        // 
        bsiAd.Caption = "Lobi";
        bsiAd.Name = "bsiAd";
        // 
        // bsiAltBaslik
        // 
        bsiAltBaslik.Caption = "Turnuva Yönetim Sistemi";
        bsiAltBaslik.Name = "bsiAltBaslik";
        // 
        // bbiGeri
        // 
        bbiGeri.Caption = "Geri";
        bbiGeri.Enabled = false;
        bbiGeri.Hint = "Önceki ekrana dön";
        bbiGeri.Name = "bbiGeri";
        bbiGeri.ItemClick += bbiGeri_ItemClick;
        // 
        // AnaForm
        // 
        ClientSize = new Size(1280, 760);
        ControlContainer = icerik;
        Controls.Add(icerik);
        Controls.Add(solPanel);
        Controls.Add(baslikCubugu);
        FluentDesignFormControl = baslikCubugu;
        Name = "AnaForm";
        ShowText = false;
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Lobi - Turnuva Yönetim Sistemi";
        WindowState = FormWindowState.Maximized;
        solPanel.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)altMenu).EndInit();
        ((System.ComponentModel.ISupportInitialize)menu).EndInit();
        ((System.ComponentModel.ISupportInitialize)baslikCubugu).EndInit();
        ResumeLayout(false);
    }

    #endregion

    private DevExpress.XtraBars.FluentDesignSystem.FluentDesignFormContainer icerik;
    private DevExpress.XtraBars.FluentDesignSystem.FluentDesignFormControl baslikCubugu;
    private DevExpress.XtraBars.BarButtonItem bbiGeri;
    private DevExpress.XtraBars.BarStaticItem bsiAd;
    private DevExpress.XtraBars.BarStaticItem bsiAltBaslik;
    private Panel solPanel;
    private DevExpress.XtraBars.Navigation.AccordionControl altMenu;
    private DevExpress.XtraBars.Navigation.AccordionControl menu;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeAnaSayfa;
    private DevExpress.XtraBars.Navigation.AccordionControlElement grpKayitlar;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeOyunlar;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeTakimlar;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeOyuncular;
    private DevExpress.XtraBars.Navigation.AccordionControlElement grpTurnuva;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeTurnuvalar;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeMaclar;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogePuanTablosu;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeKralliklar;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeKarsilastir;
    private DevExpress.XtraBars.Navigation.AccordionControlElement grpSosyal;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeBasvurular;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogePaylasim;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeDuyuru;
    private DevExpress.XtraBars.Navigation.AccordionControlElement grpYapayZeka;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeAiSpiker;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeAiTahmin;
    private DevExpress.XtraBars.Navigation.AccordionControlElement grpRaporlar;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeRaporlar;
    private DevExpress.XtraBars.Navigation.AccordionControlElement ogeAyarlar;
}
