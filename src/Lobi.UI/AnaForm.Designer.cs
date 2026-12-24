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
        components = new System.ComponentModel.Container();
        ribbon = new DevExpress.XtraBars.Ribbon.RibbonControl();
        bbiAnaSayfa = new DevExpress.XtraBars.BarButtonItem();
        bbiOyunlar = new DevExpress.XtraBars.BarButtonItem();
        bbiTakimlar = new DevExpress.XtraBars.BarButtonItem();
        bbiOyuncular = new DevExpress.XtraBars.BarButtonItem();
        bbiTurnuvalar = new DevExpress.XtraBars.BarButtonItem();
        bbiMaclar = new DevExpress.XtraBars.BarButtonItem();
        bbiPuanTablosu = new DevExpress.XtraBars.BarButtonItem();
        bbiAiSpiker = new DevExpress.XtraBars.BarButtonItem();
        bbiAiTahmin = new DevExpress.XtraBars.BarButtonItem();
        bbiKarsilastir = new DevExpress.XtraBars.BarButtonItem();
        bbiRaporlar = new DevExpress.XtraBars.BarButtonItem();
        skinDropDownButtonItem = new DevExpress.XtraBars.SkinDropDownButtonItem();
        skinPaletteDropDownButtonItem = new DevExpress.XtraBars.SkinPaletteDropDownButtonItem();
        bsiDurum = new DevExpress.XtraBars.BarStaticItem();
        bsiTarih = new DevExpress.XtraBars.BarStaticItem();
        rpYonetim = new DevExpress.XtraBars.Ribbon.RibbonPage();
        rpgGenel = new DevExpress.XtraBars.Ribbon.RibbonPageGroup();
        rpgKayitlar = new DevExpress.XtraBars.Ribbon.RibbonPageGroup();
        rpgTurnuva = new DevExpress.XtraBars.Ribbon.RibbonPageGroup();
        rpgYapayZeka = new DevExpress.XtraBars.Ribbon.RibbonPageGroup();
        rpgRaporlar = new DevExpress.XtraBars.Ribbon.RibbonPageGroup();
        rpGorunum = new DevExpress.XtraBars.Ribbon.RibbonPage();
        rpgTema = new DevExpress.XtraBars.Ribbon.RibbonPageGroup();
        ribbonStatusBar = new DevExpress.XtraBars.Ribbon.RibbonStatusBar();
        mdiManager = new DevExpress.XtraTabbedMdi.XtraTabbedMdiManager(components);
        ((System.ComponentModel.ISupportInitialize)ribbon).BeginInit();
        ((System.ComponentModel.ISupportInitialize)mdiManager).BeginInit();
        SuspendLayout();
        // 
        // ribbon
        // 
        ribbon.ExpandCollapseItem.Id = 0;
        ribbon.Items.AddRange(new DevExpress.XtraBars.BarItem[] { ribbon.ExpandCollapseItem, bbiAnaSayfa, bbiOyunlar, bbiTakimlar, bbiOyuncular, bbiTurnuvalar, bbiMaclar, bbiPuanTablosu, bbiAiSpiker, bbiAiTahmin, bbiKarsilastir, bbiRaporlar, skinDropDownButtonItem, skinPaletteDropDownButtonItem, bsiDurum, bsiTarih });
        ribbon.Location = new Point(0, 0);
        ribbon.MaxItemId = 16;
        ribbon.Name = "ribbon";
        ribbon.Pages.AddRange(new DevExpress.XtraBars.Ribbon.RibbonPage[] { rpYonetim, rpGorunum });
        ribbon.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonControlStyle.Office2019;
        ribbon.ShowApplicationButton = DevExpress.Utils.DefaultBoolean.False;
        ribbon.Size = new Size(1280, 158);
        ribbon.StatusBar = ribbonStatusBar;
        ribbon.ToolbarLocation = DevExpress.XtraBars.Ribbon.RibbonQuickAccessToolbarLocation.Hidden;
        // 
        // bbiAnaSayfa
        // 
        bbiAnaSayfa.Caption = "Ana Sayfa";
        bbiAnaSayfa.Id = 13;
        bbiAnaSayfa.Name = "bbiAnaSayfa";
        bbiAnaSayfa.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiAnaSayfa.ItemClick += bbiAnaSayfa_ItemClick;
        // 
        // bbiOyunlar
        // 
        bbiOyunlar.Caption = "Oyunlar";
        bbiOyunlar.Id = 1;
        bbiOyunlar.Name = "bbiOyunlar";
        bbiOyunlar.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiOyunlar.ItemClick += bbiOyunlar_ItemClick;
        // 
        // bbiTakimlar
        // 
        bbiTakimlar.Caption = "Takımlar";
        bbiTakimlar.Id = 2;
        bbiTakimlar.Name = "bbiTakimlar";
        bbiTakimlar.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiTakimlar.ItemClick += bbiTakimlar_ItemClick;
        // 
        // bbiOyuncular
        // 
        bbiOyuncular.Caption = "Oyuncular";
        bbiOyuncular.Id = 3;
        bbiOyuncular.Name = "bbiOyuncular";
        bbiOyuncular.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiOyuncular.ItemClick += bbiOyuncular_ItemClick;
        // 
        // bbiTurnuvalar
        // 
        bbiTurnuvalar.Caption = "Turnuvalar";
        bbiTurnuvalar.Id = 4;
        bbiTurnuvalar.Name = "bbiTurnuvalar";
        bbiTurnuvalar.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiTurnuvalar.ItemClick += bbiTurnuvalar_ItemClick;
        // 
        // bbiMaclar
        // 
        bbiMaclar.Caption = "Maçlar";
        bbiMaclar.Id = 5;
        bbiMaclar.Name = "bbiMaclar";
        bbiMaclar.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiMaclar.ItemClick += bbiMaclar_ItemClick;
        // 
        // bbiPuanTablosu
        // 
        bbiPuanTablosu.Caption = "Puan Tablosu";
        bbiPuanTablosu.Id = 6;
        bbiPuanTablosu.Name = "bbiPuanTablosu";
        bbiPuanTablosu.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiPuanTablosu.ItemClick += bbiPuanTablosu_ItemClick;
        // 
        // bbiAiSpiker
        // 
        bbiAiSpiker.Caption = "AI Spiker";
        bbiAiSpiker.Id = 7;
        bbiAiSpiker.Name = "bbiAiSpiker";
        bbiAiSpiker.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiAiSpiker.ItemClick += bbiAiSpiker_ItemClick;
        // 
        // bbiAiTahmin
        // 
        bbiAiTahmin.Caption = "AI Tahmin";
        bbiAiTahmin.Id = 14;
        bbiAiTahmin.Name = "bbiAiTahmin";
        bbiAiTahmin.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiAiTahmin.ItemClick += bbiAiTahmin_ItemClick;
        // 
        // bbiKarsilastir
        // 
        bbiKarsilastir.Caption = "Karşılaştır";
        bbiKarsilastir.Id = 15;
        bbiKarsilastir.Name = "bbiKarsilastir";
        bbiKarsilastir.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiKarsilastir.ItemClick += bbiKarsilastir_ItemClick;
        // 
        // bbiRaporlar
        // 
        bbiRaporlar.Caption = "Raporlar";
        bbiRaporlar.Id = 8;
        bbiRaporlar.Name = "bbiRaporlar";
        bbiRaporlar.RibbonStyle = DevExpress.XtraBars.Ribbon.RibbonItemStyles.Large;
        bbiRaporlar.ItemClick += bbiRaporlar_ItemClick;
        // 
        // skinDropDownButtonItem
        // 
        skinDropDownButtonItem.Id = 9;
        skinDropDownButtonItem.Name = "skinDropDownButtonItem";
        // 
        // skinPaletteDropDownButtonItem
        // 
        skinPaletteDropDownButtonItem.Id = 10;
        skinPaletteDropDownButtonItem.Name = "skinPaletteDropDownButtonItem";
        // 
        // bsiDurum
        // 
        bsiDurum.Caption = "Hazır";
        bsiDurum.Id = 11;
        bsiDurum.Name = "bsiDurum";
        // 
        // bsiTarih
        // 
        bsiTarih.Alignment = DevExpress.XtraBars.BarItemLinkAlignment.Right;
        bsiTarih.Id = 12;
        bsiTarih.Name = "bsiTarih";
        // 
        // rpYonetim
        // 
        rpYonetim.Groups.AddRange(new DevExpress.XtraBars.Ribbon.RibbonPageGroup[] { rpgGenel, rpgKayitlar, rpgTurnuva, rpgYapayZeka, rpgRaporlar });
        rpYonetim.Name = "rpYonetim";
        rpYonetim.Text = "Yönetim";
        // 
        // rpgGenel
        // 
        rpgGenel.ItemLinks.Add(bbiAnaSayfa);
        rpgGenel.Name = "rpgGenel";
        rpgGenel.Text = "Genel";
        // 
        // rpgKayitlar
        // 
        rpgKayitlar.ItemLinks.Add(bbiOyunlar);
        rpgKayitlar.ItemLinks.Add(bbiTakimlar);
        rpgKayitlar.ItemLinks.Add(bbiOyuncular);
        rpgKayitlar.Name = "rpgKayitlar";
        rpgKayitlar.Text = "Kayıtlar";
        // 
        // rpgTurnuva
        // 
        rpgTurnuva.ItemLinks.Add(bbiTurnuvalar);
        rpgTurnuva.ItemLinks.Add(bbiMaclar);
        rpgTurnuva.ItemLinks.Add(bbiPuanTablosu);
        rpgTurnuva.ItemLinks.Add(bbiKarsilastir);
        rpgTurnuva.Name = "rpgTurnuva";
        rpgTurnuva.Text = "Turnuva";
        // 
        // rpgYapayZeka
        // 
        rpgYapayZeka.ItemLinks.Add(bbiAiSpiker);
        rpgYapayZeka.ItemLinks.Add(bbiAiTahmin);
        rpgYapayZeka.Name = "rpgYapayZeka";
        rpgYapayZeka.Text = "Yapay Zekâ";
        // 
        // rpgRaporlar
        // 
        rpgRaporlar.ItemLinks.Add(bbiRaporlar);
        rpgRaporlar.Name = "rpgRaporlar";
        rpgRaporlar.Text = "Raporlar";
        // 
        // rpGorunum
        // 
        rpGorunum.Groups.AddRange(new DevExpress.XtraBars.Ribbon.RibbonPageGroup[] { rpgTema });
        rpGorunum.Name = "rpGorunum";
        rpGorunum.Text = "Görünüm";
        // 
        // rpgTema
        // 
        rpgTema.ItemLinks.Add(skinDropDownButtonItem);
        rpgTema.ItemLinks.Add(skinPaletteDropDownButtonItem);
        rpgTema.Name = "rpgTema";
        rpgTema.Text = "Tema";
        // 
        // ribbonStatusBar
        // 
        ribbonStatusBar.ItemLinks.Add(bsiDurum);
        ribbonStatusBar.ItemLinks.Add(bsiTarih);
        ribbonStatusBar.Location = new Point(0, 736);
        ribbonStatusBar.Name = "ribbonStatusBar";
        ribbonStatusBar.Ribbon = ribbon;
        ribbonStatusBar.Size = new Size(1280, 24);
        // 
        // mdiManager
        // 
        mdiManager.MdiParent = this;
        // 
        // AnaForm
        // 
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1280, 760);
        Controls.Add(ribbonStatusBar);
        Controls.Add(ribbon);
        IsMdiContainer = true;
        Name = "AnaForm";
        Ribbon = ribbon;
        StartPosition = FormStartPosition.CenterScreen;
        StatusBar = ribbonStatusBar;
        Text = "Lobi - E-Spor Turnuva Yönetim Sistemi";
        WindowState = FormWindowState.Maximized;
        ((System.ComponentModel.ISupportInitialize)ribbon).EndInit();
        ((System.ComponentModel.ISupportInitialize)mdiManager).EndInit();
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private DevExpress.XtraBars.Ribbon.RibbonControl ribbon;
    private DevExpress.XtraBars.Ribbon.RibbonStatusBar ribbonStatusBar;
    private DevExpress.XtraBars.Ribbon.RibbonPage rpYonetim;
    private DevExpress.XtraBars.Ribbon.RibbonPageGroup rpgGenel;
    private DevExpress.XtraBars.Ribbon.RibbonPageGroup rpgKayitlar;
    private DevExpress.XtraBars.Ribbon.RibbonPageGroup rpgTurnuva;
    private DevExpress.XtraBars.Ribbon.RibbonPageGroup rpgYapayZeka;
    private DevExpress.XtraBars.Ribbon.RibbonPageGroup rpgRaporlar;
    private DevExpress.XtraBars.Ribbon.RibbonPage rpGorunum;
    private DevExpress.XtraBars.Ribbon.RibbonPageGroup rpgTema;
    private DevExpress.XtraBars.BarButtonItem bbiAnaSayfa;
    private DevExpress.XtraBars.BarButtonItem bbiOyunlar;
    private DevExpress.XtraBars.BarButtonItem bbiTakimlar;
    private DevExpress.XtraBars.BarButtonItem bbiOyuncular;
    private DevExpress.XtraBars.BarButtonItem bbiTurnuvalar;
    private DevExpress.XtraBars.BarButtonItem bbiMaclar;
    private DevExpress.XtraBars.BarButtonItem bbiPuanTablosu;
    private DevExpress.XtraBars.BarButtonItem bbiAiSpiker;
    private DevExpress.XtraBars.BarButtonItem bbiAiTahmin;
    private DevExpress.XtraBars.BarButtonItem bbiKarsilastir;
    private DevExpress.XtraBars.BarButtonItem bbiRaporlar;
    private DevExpress.XtraBars.SkinDropDownButtonItem skinDropDownButtonItem;
    private DevExpress.XtraBars.SkinPaletteDropDownButtonItem skinPaletteDropDownButtonItem;
    private DevExpress.XtraBars.BarStaticItem bsiDurum;
    private DevExpress.XtraBars.BarStaticItem bsiTarih;
    private DevExpress.XtraTabbedMdi.XtraTabbedMdiManager mdiManager;
}
