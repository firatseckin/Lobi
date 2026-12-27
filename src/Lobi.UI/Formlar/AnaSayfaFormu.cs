using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Lobi.Business.Servisler;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>
/// Uygulama açılınca gelen ana sayfa: özet kartları, üç grafik ve yaklaşan maçlar, son sonuçlar,
/// son şampiyonlar listeleri. Başka bir ekranda veri değişince kendini yeniler.
/// </summary>
public class AnaSayfaFormu : XtraForm, IYenilenebilir, IKendiBasligi
{
    private const int Kenar = 18;
    private const int Aralik = 14;
    private const int KartYuksekligi = 118;
    private const int GrafikYuksekligi = 320;
    private const int ListeYuksekligi = 300; // en az; pencere uzunsa alta kadar uzar
    private const int EnAzGenislik = 1000;
    private const int RozetBoyutu = 28;
    private const string Gri = "128,128,128";
    private const string KirmiziRenk = ProfilBilesenleri.KirmiziRenk;

    private readonly PanoServisi _servis = new();
    private readonly LabelControl _lblBaslik = new() { AllowHtmlString = true };
    private readonly LabelControl _lblAlt = new() { AllowHtmlString = true };
    private readonly SimpleButton[] _hizliButonlar;
    private readonly OzetKarti[] _kartlar;
    private readonly OzetKarti _kartTurnuva = new("Devam eden turnuva", () => MarkaRenkleri.Mor);
    private readonly OzetKarti _kartMac = new("Oynanan maç", () => MarkaRenkleri.Yesil);
    private readonly OzetKarti _kartTakim = new("Takım", () => MarkaRenkleri.Altin);
    private readonly OzetKarti _kartOyuncu = new("Oyuncu", () => MarkaRenkleri.Mavi);
    private readonly ChartControl _grafikOyunlar = Grafik("Henüz oyun yok");
    private readonly ChartControl _grafikKazananlar = Grafik("Henüz maç oynanmadı");
    private readonly ChartControl _grafikIlerleme = Grafik("Devam eden turnuva yok");
    private readonly GridControl _listeYaklasan;
    private readonly GridControl _listeSonuclar;
    private readonly GridControl _listeSampiyonlar;
    private readonly GroupControl[] _grafikGruplari;
    private readonly GroupControl[] _listeGruplari;
    private bool _yerlesiyor;

    public AnaSayfaFormu()
    {
        Text = "Ana Sayfa";
        AutoScroll = true;

        _lblBaslik.Appearance.Font = new Font("Segoe UI Semibold", 20f);
        _lblAlt.Appearance.Font = new Font("Segoe UI", 10.5f);

        _hizliButonlar = new[]
        {
            HizliButon("Yeni turnuva", Simgeler.Ekle, YeniTurnuva),
            HizliButon("Maçlar", Simgeler.Takvim, () => Ekran<MaclarFormu>()),
            HizliButon("AI Spiker", Simgeler.Mikrofon, () => Ekran<AiSpikerFormu>())
        };

        _kartlar = new[] { _kartTurnuva, _kartMac, _kartTakim, _kartOyuncu };
        _kartTurnuva.Click += (_, _) => Ekran<TurnuvalarFormu>();
        _kartMac.Click += (_, _) => Ekran<MaclarFormu>();
        _kartTakim.Click += (_, _) => Ekran<TakimlarFormu>();
        _kartOyuncu.Click += (_, _) => Ekran<OyuncularFormu>();

        GrafikleriHazirla();

        _listeYaklasan = Liste("Planlanmış maç yok");
        _listeSonuclar = Liste("Henüz sonuç girilmedi");
        _listeSampiyonlar = Liste("Henüz biten turnuva yok");

        _grafikGruplari = new[]
        {
            Grup("Oyunlara göre takımlar", _grafikOyunlar),
            Grup("En çok kazanan takımlar", _grafikKazananlar),
            Grup("Turnuva ilerlemesi", _grafikIlerleme)
        };
        _listeGruplari = new[]
        {
            Grup("Yaklaşan maçlar", _listeYaklasan),
            Grup("Son sonuçlar", _listeSonuclar),
            Grup("Son şampiyonlar", _listeSampiyonlar)
        };

        Controls.Add(_lblBaslik);
        Controls.Add(_lblAlt);
        Controls.AddRange(_hizliButonlar);
        Controls.AddRange(_kartlar);
        Controls.AddRange(_grafikGruplari);
        Controls.AddRange(_listeGruplari);

        Resize += (_, _) => Yerlestir();
        Load += (_, _) =>
        {
            Yerlestir();
            Islem.Guvenli(this, VerileriYenile);
        };

        // Tema değişince kartlar yeni renklerle çizilsin.
        EventHandler temaDegisti = (_, _) => { foreach (var kart in _kartlar) kart.Invalidate(); };
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        FormClosed += (_, _) => UserLookAndFeel.Default.StyleChanged -= temaDegisti;
    }

    public void VerileriYenile()
    {
        var v = _servis.Getir();

        string saat = DateTime.Now.Hour switch { < 12 => "Günaydın", < 18 => "İyi günler", _ => "İyi akşamlar" };
        _lblBaslik.Text = $"{saat}, Lobi'ye hoş geldin";
        _lblAlt.Text = $"<color={Gri}>{DateTime.Now:dd MMMM yyyy, dddd}  •  {v.AktifTurnuva} devam eden turnuva, " +
                       $"{v.BekleyenMac} oynanmayı bekleyen maç</color>";

        _kartTurnuva.Deger = v.AktifTurnuva.ToString();
        _kartTurnuva.AltYazi = $"{v.TamamlananTurnuva} turnuva tamamlandı";
        _kartMac.Deger = v.OynananMac.ToString();
        _kartMac.AltYazi = v.BekleyenMac == 0 ? "Bekleyen maç yok" : $"{v.BekleyenMac} maç bekliyor";
        _kartTakim.Deger = v.TakimSayisi.ToString();
        _kartTakim.AltYazi = $"{v.OyunSayisi} oyunda";
        _kartOyuncu.Deger = v.OyuncuSayisi.ToString();
        _kartOyuncu.AltYazi = v.TakimSayisi == 0 ? string.Empty : $"Takım başına {v.OyuncuSayisi / (double)v.TakimSayisi:0.#} oyuncu";

        _grafikOyunlar.Series[0].DataSource = v.OyunlaraGoreTakimlar;
        _grafikKazananlar.Series[0].DataSource = v.EnCokKazananlar;
        _grafikIlerleme.Series[0].DataSource = v.AktifTurnuvalar;
        _grafikIlerleme.Series[1].DataSource = v.AktifTurnuvalar;

        _listeYaklasan.DataSource = v.YaklasanMaclar.Select(m => new ListeSatiri(
            m.TurnuvaId,
            RozetCizici.TakimLogosu(m.Takim1, RozetBoyutu),
            RozetCizici.TakimLogosu(m.Takim2, RozetBoyutu),
            $"<b>{Html(m.Takim1.Ad)}</b>  " +
            (m.Canli ? $"<color={KirmiziRenk}><b>{m.Skor1} - {m.Skor2}</b></color>" : $"<color={Gri}>vs</color>") +
            $"  <b>{Html(m.Takim2.Ad)}</b><br><size=-1><color={Gri}>{Html(m.TurnuvaAdi)}  •  {m.TurAdi}  •  " +
            (m.Canli ? $"</color><color={KirmiziRenk}><b>CANLI</b>" : $"{m.Tarih:dd MMM ddd HH:mm}") +
            "</color></size>")).ToList();

        _listeSonuclar.DataSource = v.SonSonuclar.Select(m => new ListeSatiri(
            m.TurnuvaId,
            RozetCizici.TakimLogosu(m.Takim1, RozetBoyutu),
            RozetCizici.TakimLogosu(m.Takim2, RozetBoyutu),
            $"{Kalin(m.Takim1.Ad, m.Skor1 > m.Skor2)}  <color=255,193,7><b>{m.Skor1} - {m.Skor2}</b></color>  {Kalin(m.Takim2.Ad, m.Skor2 > m.Skor1)}<br>" +
            $"<size=-1><color={Gri}>{Html(m.TurnuvaAdi)}  •  {m.TurAdi}</color></size>")).ToList();

        _listeSampiyonlar.DataSource = v.SonSampiyonlar.Select(s => new ListeSatiri(
            s.TurnuvaId,
            RozetCizici.TakimLogosu(s.Takim, RozetBoyutu),
            null,
            $"<b>{Html(s.Takim.Ad)}</b>  <color=255,193,7>şampiyon</color><br>" +
            $"<size=-1><color={Gri}>{Html(s.TurnuvaAdi)}  •  {Html(s.OyunAdi)}</color></size>")).ToList();
    }

    private void GrafikleriHazirla()
    {
        // Oyunlara göre takımlar: halka grafik.
        var oyunlar = new Series("Takımlar", ViewType.Doughnut)
        {
            ArgumentDataMember = nameof(EtiketDeger.Etiket)
        };
        oyunlar.ValueDataMembers.AddRange(nameof(EtiketDeger.Deger));
        oyunlar.Label.TextPattern = "{A}\n{V} takım";
        _grafikOyunlar.Series.Add(oyunlar);

        // En çok kazananlar: yatay çubuk, her takım ayrı renk.
        var kazananlar = new Series("Galibiyet", ViewType.Bar)
        {
            ArgumentDataMember = nameof(TakimGalibiyeti.TakimAdi),
            LabelsVisibility = DefaultBoolean.True
        };
        kazananlar.ValueDataMembers.AddRange(nameof(TakimGalibiyeti.Galibiyet));
        ((BarSeriesView)kazananlar.View).ColorEach = true;
        kazananlar.Label.TextPattern = "{V} G";
        _grafikKazananlar.Series.Add(kazananlar);
        if (_grafikKazananlar.Diagram is XYDiagram kazananEksenleri)
        {
            kazananEksenleri.Rotated = true;
            kazananEksenleri.AxisX.Reverse = true; // en çok kazanan en üstte
            kazananEksenleri.AxisY.Visibility = DefaultBoolean.False;
            kazananEksenleri.AxisY.GridLines.Visible = false;
        }

        // Turnuva ilerlemesi: oynanan + kalan maç, yığılmış yatay çubuk.
        var oynanan = IlerlemeSerisi("Oynanan", nameof(TurnuvaIlerlemesi.Oynanan));
        var kalan = IlerlemeSerisi("Kalan", nameof(TurnuvaIlerlemesi.Kalan));
        oynanan.View.Color = MarkaRenkleri.Yesil;
        kalan.View.Color = Color.FromArgb(110, 120, 130);
        _grafikIlerleme.Series.AddRange(new[] { oynanan, kalan });
        _grafikIlerleme.Legend.Visibility = DefaultBoolean.True;
        _grafikIlerleme.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.Center;
        _grafikIlerleme.Legend.AlignmentVertical = LegendAlignmentVertical.BottomOutside;
        _grafikIlerleme.Legend.Direction = LegendDirection.LeftToRight;
        if (_grafikIlerleme.Diagram is XYDiagram ilerlemeEksenleri)
        {
            ilerlemeEksenleri.Rotated = true;
            ilerlemeEksenleri.AxisX.Reverse = true;
            ilerlemeEksenleri.AxisY.Visibility = DefaultBoolean.False;
            ilerlemeEksenleri.AxisY.GridLines.Visible = false;
        }
    }

    private static Series IlerlemeSerisi(string ad, string alan)
    {
        var seri = new Series(ad, ViewType.StackedBar)
        {
            ArgumentDataMember = nameof(TurnuvaIlerlemesi.TurnuvaAdi),
            LabelsVisibility = DefaultBoolean.True
        };
        seri.ValueDataMembers.AddRange(alan);
        return seri;
    }

    private static ChartControl Grafik(string bosMesaj)
    {
        var grafik = new ChartControl { Dock = DockStyle.Fill };
        grafik.BorderOptions.Visibility = DefaultBoolean.False;
        grafik.Legend.Visibility = DefaultBoolean.False;
        grafik.EmptyChartText.Text = bosMesaj;
        grafik.SmallChartText.Text = "Grafiği görmek için pencereyi büyütün";
        return grafik;
    }

    private GridControl Liste(string bosMesaj)
    {
        var izgara = new GridControl { Dock = DockStyle.Fill };
        var gorunum = new GridView(izgara);
        izgara.MainView = gorunum;

        gorunum.OptionsBehavior.Editable = false;
        gorunum.OptionsView.ShowColumnHeaders = false;
        gorunum.OptionsView.ShowGroupPanel = false;
        gorunum.OptionsView.ShowIndicator = false;
        gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        gorunum.FocusRectStyle = DrawFocusRectStyle.None;
        gorunum.RowHeight = 50;

        var resim = new RepositoryItemPictureEdit { SizeMode = PictureSizeMode.Squeeze, ShowMenu = false };
        var metin = new RepositoryItemHypertextLabel();
        izgara.RepositoryItems.AddRange(new RepositoryItem[] { resim, metin });

        foreach (var alan in new[] { nameof(ListeSatiri.Rozet1), nameof(ListeSatiri.Rozet2) })
        {
            var sutun = gorunum.Columns.AddVisible(alan);
            sutun.ColumnEdit = resim;
            sutun.Width = RozetCizici.Genislik(RozetBoyutu) + 12;
            sutun.OptionsColumn.FixedWidth = true;
        }

        var yazi = gorunum.Columns.AddVisible(nameof(ListeSatiri.Metin));
        yazi.ColumnEdit = metin;

        gorunum.CustomDrawEmptyForeground += (_, e) =>
        {
            e.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            e.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            e.Appearance.ForeColor = Color.Gray;
            e.Appearance.DrawString(e.Cache, bosMesaj, e.Bounds);
        };
        gorunum.DoubleClick += (_, _) =>
        {
            if (gorunum.GetFocusedRow() is ListeSatiri satir)
                FiksturFormu.Ac(ParentForm, satir.TurnuvaId);
        };

        // Şampiyon listesinde ikinci rozet olmadığı için sütun genişliği boşa gitmesin.
        izgara.DataSourceChanged += (_, _) =>
            gorunum.Columns[nameof(ListeSatiri.Rozet2)].Visible =
                izgara.DataSource is IEnumerable<ListeSatiri> satirlar && satirlar.Any(s => s.Rozet2 is not null);

        return izgara;
    }

    private static GroupControl Grup(string baslik, Control icerik)
    {
        var grup = new GroupControl { Text = baslik };
        grup.AppearanceCaption.Font = new Font("Segoe UI Semibold", 10.5f);
        grup.Controls.Add(icerik);
        return grup;
    }

    private SimpleButton HizliButon(string yazi, string simge, Action islem)
    {
        var buton = new SimpleButton { Text = yazi, Size = new Size(140, 38) };
        buton.ImageOptions.SvgImage = Simgeler.Getir(simge);
        buton.ImageOptions.SvgImageSize = new Size(18, 18);
        buton.Click += (_, _) => Islem.Guvenli(this, islem);
        return buton;
    }

    /// <summary>Kontrolleri pencere genişliğine göre yerleştirir; dar pencerede kaydırma çubuğu çıkar.</summary>
    private void Yerlestir()
    {
        if (_yerlesiyor)
            return;
        _yerlesiyor = true;
        try
        {
            int x0 = Kenar + AutoScrollPosition.X;
            int y = Kenar + AutoScrollPosition.Y;
            int w = Math.Max(EnAzGenislik, ClientSize.Width) - 2 * Kenar;

            _lblBaslik.Location = new Point(x0, y);
            _lblAlt.Location = new Point(x0 + 2, _lblBaslik.Bottom + 4);

            int bx = x0 + w;
            foreach (var buton in Enumerable.Reverse(_hizliButonlar))
            {
                bx -= buton.Width;
                buton.Location = new Point(bx, y + 12);
                bx -= 10;
            }

            y = Math.Max(_lblAlt.Bottom, _hizliButonlar[0].Bottom) + 18;
            Sirala(_kartlar, x0, y, w, KartYuksekligi);
            y += KartYuksekligi + Aralik;
            Sirala(_grafikGruplari, x0, y, w, GrafikYuksekligi);
            y += GrafikYuksekligi + Aralik;
            int listeYuksekligi = Math.Max(ListeYuksekligi, ClientSize.Height - (y - AutoScrollPosition.Y) - Kenar);
            Sirala(_listeGruplari, x0, y, w, listeYuksekligi);
            y += listeYuksekligi + Kenar;

            AutoScrollMinSize = new Size(EnAzGenislik, y - AutoScrollPosition.Y);
        }
        finally
        {
            _yerlesiyor = false;
        }
    }

    private static void Sirala(IReadOnlyList<Control> kontroller, int x, int y, int genislik, int yukseklik)
    {
        int n = kontroller.Count;
        int bir = (genislik - (n - 1) * Aralik) / n;
        for (int i = 0; i < n; i++)
            kontroller[i].SetBounds(x + i * (bir + Aralik), y, bir, yukseklik);
    }

    private void YeniTurnuva()
    {
        using var form = new TurnuvaOlusturFormu();
        if (form.ShowDialog(this) != DialogResult.OK)
            return;

        VerileriYenile();
        VeriOlaylari.Bildir(this);
        FiksturFormu.Ac(ParentForm, form.OlusturulanId);
    }

    private void Ekran<TForm>() where TForm : Form, new() => (ParentForm as AnaForm)?.EkranAc<TForm>();

    private static string Html(string metin) => metin.Replace("<", "&lt;").Replace(">", "&gt;");

    private static string Kalin(string metin, bool kalin) => kalin ? $"<b>{Html(metin)}</b>" : Html(metin);

    public sealed record ListeSatiri(int TurnuvaId, Image Rozet1, Image? Rozet2, string Metin);
}
