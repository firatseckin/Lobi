using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.Utils.Menu;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Tile;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>
/// Takımlar, kart kart: üstte takım renginde dev kısaltma, altında ad, oyun, kadro sayısı ve Lobi endeksi. Kartlar
/// DevExpress'in HTML/CSS şablonuyla çizilir. Sekmelerle oyuna göre, kutuyla ada göre süzülür.
/// </summary>
public class TakimlarFormu : ListeFormu
{
    private const string BantAlani = "Bant";
    private const string OyunAlani = "OyunAdi";
    private const string KadroAlani = "Kadro";
    private const string EndeksAlani = "Endeks";

    // %100 ölçekteki kart ölçüleri
    private const int EnAzKart = 230;
    private const int KartYuksekligi = 190;
    private const int BantYuksekligi = 92;
    private const int KartAraligi = 16;
    private const int KartKosesi = 12;
    private const int Cerceve = 2;

    private readonly TakimServisi _servis = new();
    private readonly TileView _kartlar;
    private readonly SuzmeSeridi _serit = new("Takım ara");
    private readonly SimpleButton _btnDavet;
    private readonly HtmlTemplate _seciliKart = new();
    private readonly Dictionary<int, Image> _bantlar = new();
    private List<Takim> _takimlar = new();
    private IReadOnlyDictionary<int, int> _endeksler = new Dictionary<int, int>();

    public TakimlarFormu()
    {
        Text = "Takımlar";
        ButonuAdlandir(BtnYeni, "Takım ekle");
        ButonEkle("Profil", Simgeler.Profil, ProfilAc);
        _btnDavet = ButonEkle("Davet et", "qr-code", DavetEt);
        _serit.Degisti += () => Guvenli(Suz);
        SeritEkle(_serit);

        _kartlar = new TileView(Izgara);
        Izgara.MainView = _kartlar;
        KartlariKur();
    }

    protected override int Konum
    {
        get => _kartlar.Position;
        set => _kartlar.Position = value;
    }

    protected override bool KayitYok => _takimlar.Count == 0;

    private protected override BosBilgi BosBilgisi() => new BosBilgi("shield", "Henüz takım yok",
        "Takımı buradan ekle ya da turnuvayı \"Kayıtla topla\" ile kur, kaptanlar takımını telefondan oluştursun.", "Takım ekle", YeniKayit);

    protected override void Yukle()
    {
        _takimlar = _servis.Listele();
        _endeksler = _servis.Endeksler();
        _bantlar.Clear(); // renk, kısaltma ya da logo değişmiş olabilir
        _serit.Visible = _takimlar.Count > 0;
        _serit.Goster(_takimlar.GroupBy(t => t.OyunId).Select(g => (g.First().Oyun, g.Count())).ToList());
        Suz();
    }

    private void Suz() => Izgara.DataSource = _takimlar
        .Where(t => _serit.OyunId is not int oyun || t.OyunId == oyun)
        .Where(t => Arama.Uyar(_serit.Aranan, t.Ad, t.Kisaltma, t.Oyun.Ad))
        .ToList();

    private void KartlariKur()
    {
        _kartlar.OptionsBehavior.Editable = false;
        _kartlar.OptionsTiles.Orientation = Orientation.Vertical;
        _kartlar.OptionsTiles.HorizontalContentAlignment = HorzAlignment.Near;
        _kartlar.OptionsTiles.VerticalContentAlignment = VertAlignment.Top;
        _kartlar.OptionsTiles.IndentBetweenItems = LogicalToDeviceUnits(KartAraligi);
        _kartlar.OptionsTiles.Padding = new Padding(LogicalToDeviceUnits(5), LogicalToDeviceUnits(4), 0, LogicalToDeviceUnits(4));
        _kartlar.OptionsTiles.ItemPadding = Padding.Empty;
        _kartlar.OptionsTiles.ItemBorderVisibility = TileItemBorderVisibility.Never;
        _kartlar.OptionsTiles.AllowItemHover = true;
        _kartlar.OptionsTiles.ScrollMode = TileControlScrollMode.ScrollBar;
        _kartlar.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;

        Alan(BantAlani, typeof(Image));
        _kartlar.Columns.AddVisible(nameof(Takim.Ad));
        Alan(OyunAlani, typeof(string));
        Alan(KadroAlani, typeof(string));
        Alan(EndeksAlani, typeof(string));
        _kartlar.CustomUnboundColumnData += (_, e) =>
        {
            if (!e.IsGetData || e.Row is not Takim takim)
                return;
            e.Value = e.Column.FieldName switch
            {
                BantAlani => Bant(takim),
                OyunAlani => takim.Oyun.Ad,
                KadroAlani => $"{takim.Oyuncular.Count} / {OyuncuServisi.KadroSiniri(takim.Oyun)} oyuncu",
                EndeksAlani => _endeksler.TryGetValue(takim.Id, out int endeks) ? endeks.ToString() : "–",
                _ => e.Value
            };
        };
        // Seçili kart aynı şablonun mor çerçevelisiyle çizilir.
        _kartlar.CustomItemTemplate += (_, e) =>
        {
            if (e.RowHandle == _kartlar.FocusedRowHandle)
                e.HtmlTemplate = _seciliKart;
        };
        _kartlar.FocusedRowChanged += (_, e) =>
        {
            _kartlar.RefreshRow(e.PrevFocusedRowHandle);
            _kartlar.RefreshRow(e.FocusedRowHandle);
        };
        _kartlar.ItemDoubleClick += (_, _) => Guvenli(SatiraCiftTiklandi);
        _kartlar.KeyDown += (_, e) => TusaBasildi(e);
        _kartlar.CustomDrawEmptyForeground += (_, e) =>
        {
            e.Appearance.ForeColor = TasarimRenkleri.Secili.Metin2;
            e.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            e.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            e.Appearance.DrawString(e.Cache, "Bu aramaya uyan takım yok.", e.Bounds);
        };
        Izgara.Resize += (_, _) => KartlariBoyutla();
        KartlariBoyutla();
    }

    private void Alan(string ad, Type tur) => _kartlar.Columns.AddVisible(ad).UnboundDataType = tur;

    private Image Bant(Takim takim)
    {
        if (!_bantlar.TryGetValue(takim.Id, out var bant))
        {
            bant = RozetCizici.KartBandi(takim, _kartlar.OptionsTiles.ItemSize.Width, LogicalToDeviceUnits(BantYuksekligi), LogicalToDeviceUnits(KartKosesi));
            _bantlar[takim.Id] = bant;
        }

        return bant;
    }

    /// <summary>Kartlar satırı boşluksuz doldurur; pencere genişledikçe sütun sayısı artar.</summary>
    private void KartlariBoyutla()
    {
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        int ara = O(KartAraligi), yer = Izgara.Width - O(5) - O(20); // sağda kaydırma çubuğu durur
        int sutun = Math.Max(1, (yer + ara) / (O(EnAzKart) + ara));
        var boyut = new Size(Math.Max(O(160), (yer - (sutun - 1) * ara) / sutun), O(KartYuksekligi));
        if (_kartlar.OptionsTiles.ItemSize == boyut)
            return;
        _kartlar.OptionsTiles.ColumnCount = sutun;
        _kartlar.OptionsTiles.ItemSize = boyut;
        _bantlar.Clear(); // bant resmi kart genişliğindedir
        SablonuKur();
        _kartlar.RefreshData();
    }

    protected override void TemayiUygula()
    {
        base.TemayiUygula();
        if (_kartlar is not null) // taban sınıf kurulurken de çağırır
            SablonuKur();
    }

    private void SablonuKur()
    {
        var renk = TasarimRenkleri.Secili;
        // DevExpress'in şablonunda çerçeve genişliğe eklenir; %100 yazılırsa sağ ve alt çerçeve kartın dışında kalır.
        int genislik = (int)(_kartlar.OptionsTiles.ItemSize.Width * 96f / DeviceDpi) - 2 * Cerceve;
        string Kod(Color c) => ColorTranslator.ToHtml(Color.FromArgb(c.R, c.G, c.B));
        _kartlar.Appearance.EmptySpace.BackColor = renk.Zemin;
        _kartlar.FocusBorderColor = Color.Transparent; // seçimi şablonun yuvarlak çerçevesi gösterir
        _kartlar.TileHtmlTemplate.Template = $$"""
            <div class="kart">
              <img class="bant" src="${{{BantAlani}}}" />
              <div class="govde">
                <div class="ad">${{{nameof(Takim.Ad)}}}</div>
                <div class="oyun">${{{OyunAlani}}}</div>
                <div class="alt">
                  <div class="kadro">${{{KadroAlani}}}</div>
                  <div class="etiket">Endeks</div>
                  <div class="endeks">${{{EndeksAlani}}}</div>
                </div>
              </div>
            </div>
            """;
        _kartlar.TileHtmlTemplate.Styles = Stil(renk.Yuzey, renk.Cizgi);
        _seciliKart.Set(_kartlar.TileHtmlTemplate.Template, Stil(renk.MorUstu, renk.MorUstu));

        string Stil(Color cerceve, Color uzerinde) => $$"""
            .kart { width: {{genislik}}px; height: {{KartYuksekligi - 2 * Cerceve}}px; display: flex; flex-direction: column; background-color: {{Kod(renk.Yuzey)}}; border: {{Cerceve}}px solid {{Kod(cerceve)}}; border-radius: {{KartKosesi}}px; }
            .kart:hover { border-color: {{Kod(uzerinde)}}; }
            .bant { width: 100%; height: {{BantYuksekligi}}px; }
            .govde { padding: 9px 12px 10px 12px; display: flex; flex-direction: column; flex-grow: 1; }
            .ad { font-size: 16px; font-weight: bold; color: {{Kod(renk.Metin)}}; text-overflow: ellipsis; white-space: nowrap; overflow: hidden; }
            .oyun { font-size: 14px; color: {{Kod(renk.Metin2)}}; }
            .alt { display: flex; flex-direction: row; margin-top: 7px; align-items: center; }
            .kadro { font-size: 14px; color: {{Kod(renk.Metin)}}; flex-grow: 1; }
            .etiket { font-size: 14px; color: {{Kod(renk.Metin2)}}; margin-right: 6px; }
            .endeks { font-size: 14px; font-weight: bold; color: {{Kod(renk.Metin)}}; }
            """;
    }

    /// <summary>Kart takımın kendisidir; çift tıklayınca düzenleme değil profil açılır.</summary>
    protected override void SatiraCiftTiklandi() => ProfilAc();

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
                $"{secili.Oyun.Ad} için kaydı süren turnuva yok. Turnuvalar ekranından Yeni turnuva'ya basıp \"Kayıtla topla\"yı seçin, sonra takımı davet edin.");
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
