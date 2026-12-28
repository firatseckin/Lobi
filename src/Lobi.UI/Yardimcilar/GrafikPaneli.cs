using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using Lobi.Business.Servisler;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Raporlar ekranındaki genel istatistikler: kayıt sayıları ve üç grafik (oyunlara göre takımlar, en çok kazananlar,
/// turnuva ilerlemesi).
/// </summary>
internal sealed class GrafikPaneli : XtraScrollableControl
{
    private const int EnAzYukseklik = 560; // %100 ölçekte; daha kısa pencerede kaydırılır

    private readonly OzetKarti _kartTurnuva = new("Süren turnuva", () => MarkaRenkleri.Mor);
    private readonly OzetKarti _kartMac = new("Oynanan maç", () => TasarimRenkleri.Secili.Olumlu);
    private readonly OzetKarti _kartTakim = new("Takım", () => MarkaRenkleri.Altin);
    private readonly OzetKarti _kartOyuncu = new("Oyuncu", () => MarkaRenkleri.Mavi);
    private readonly ChartControl _oyunlar = Grafik("Henüz takım yok");
    private readonly ChartControl _kazananlar = Grafik("Henüz maç oynanmadı");
    private readonly ChartControl _ilerleme = Grafik("Süren turnuva yok");
    private readonly Control[] _kartlar;
    private readonly GroupControl _grupOyunlar;
    private readonly GroupControl _grupKazananlar;
    private readonly GroupControl _grupIlerleme;

    public GrafikPaneli()
    {
        _kartlar = [_kartTurnuva, _kartMac, _kartTakim, _kartOyuncu];
        foreach (var kart in _kartlar)
            kart.Cursor = Cursors.Default; // burada yalnızca gösterirler
        SerileriKur();
        _grupOyunlar = ProfilBilesenleri.Grup("Oyunlara göre takımlar", _oyunlar);
        _grupKazananlar = ProfilBilesenleri.Grup("En çok kazanan takımlar", _kazananlar);
        _grupIlerleme = ProfilBilesenleri.Grup("Turnuva ilerlemesi", _ilerleme);
        Controls.AddRange(_kartlar);
        Controls.AddRange(new Control[] { _grupOyunlar, _grupKazananlar, _grupIlerleme });

        EventHandler temaDegisti = (_, _) => Invalidate(true);
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        Disposed += (_, _) => UserLookAndFeel.Default.StyleChanged -= temaDegisti;
    }

    public void Goster(PanoVerisi v)
    {
        _kartTurnuva.Deger = v.AktifTurnuva.ToString();
        _kartTurnuva.AltYazi = $"{v.TamamlananTurnuva} turnuva tamamlandı";
        _kartMac.Deger = v.OynananMac.ToString();
        _kartMac.AltYazi = v.BekleyenMac == 0 ? "Bekleyen maç yok" : $"{v.BekleyenMac} maç bekliyor";
        _kartTakim.Deger = v.TakimSayisi.ToString();
        _kartTakim.AltYazi = $"{v.OyunSayisi} oyunda";
        _kartOyuncu.Deger = v.OyuncuSayisi.ToString();
        _kartOyuncu.AltYazi = v.TakimSayisi == 0 ? "Henüz takım yok" : $"Takım başına {v.OyuncuSayisi / (double)v.TakimSayisi:0.#} oyuncu";

        Bagla(_oyunlar, v.OyunlaraGoreTakimlar.Where(o => o.Deger > 0).ToList());
        Bagla(_kazananlar, v.EnCokKazananlar);
        Bagla(_ilerleme, v.AktifTurnuvalar);
        _ilerleme.Legend.Visibility = v.AktifTurnuvalar.Count > 0 ? DefaultBoolean.True : DefaultBoolean.False;
    }

    /// <summary>Verisi olmayan grafikte seriler gizlenir; yoksa boş mesajı yerine boş eksenler çizilir.</summary>
    private static void Bagla<T>(ChartControl grafik, IReadOnlyList<T> veri)
    {
        foreach (Series seri in grafik.Series)
        {
            seri.DataSource = veri;
            seri.Visible = veri.Count > 0;
        }
    }

    protected override void OnResize(EventArgs e)
    {
        // Üç satır: kartlar, yan yana iki grafik, boydan boya ilerleme. Taban sınıf kurulurken kontroller daha yoktur.
        if (_grupIlerleme is not null)
            Yerlestir();
        base.OnResize(e);
    }

    private void Yerlestir()
    {
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        int yukseklik = Math.Max(Height, O(EnAzYukseklik)), ara = O(14), kaydir = AutoScrollPosition.Y;
        int cubuk = yukseklik > Height ? SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi) + O(4) : 0;
        int w = Math.Max(0, Width - cubuk), kart = O(98);
        int bir = (w - 3 * ara) / 4;
        for (int i = 0; i < _kartlar.Length; i++)
            _kartlar[i].Bounds = new Rectangle(i * (bir + ara), kaydir, bir, kart);

        int y = kart + ara, kalan = yukseklik - y - ara, ust = (int)(kalan * 0.58), yari = (w - ara) / 2;
        _grupOyunlar.Bounds = new Rectangle(0, kaydir + y, yari, ust);
        _grupKazananlar.Bounds = new Rectangle(yari + ara, kaydir + y, w - yari - ara, ust);
        _grupIlerleme.Bounds = new Rectangle(0, kaydir + y + ust + ara, w, kalan - ust);
        AutoScrollMinSize = new Size(0, yukseklik);
    }

    private void SerileriKur()
    {
        // Oyunlara göre takımlar: halka grafik.
        var oyunlar = new Series("Takımlar", ViewType.Doughnut) { ArgumentDataMember = nameof(EtiketDeger.Etiket) };
        oyunlar.ValueDataMembers.AddRange(nameof(EtiketDeger.Deger));
        oyunlar.Label.TextPattern = "{A}\n{V} takım";
        _oyunlar.Series.Add(oyunlar);

        // En çok kazananlar: yatay çubuk, her takım ayrı renk.
        var kazananlar = new Series("Galibiyet", ViewType.Bar)
        {
            ArgumentDataMember = nameof(TakimGalibiyeti.TakimAdi),
            LabelsVisibility = DefaultBoolean.True
        };
        kazananlar.ValueDataMembers.AddRange(nameof(TakimGalibiyeti.Galibiyet));
        ((BarSeriesView)kazananlar.View).ColorEach = true;
        kazananlar.Label.TextPattern = "{V} G";
        _kazananlar.Series.Add(kazananlar);
        YatayYap(_kazananlar);

        // Turnuva ilerlemesi: oynanan + kalan maç, yığılmış yatay çubuk.
        var oynanan = IlerlemeSerisi("Oynanan", nameof(TurnuvaIlerlemesi.Oynanan));
        var kalan = IlerlemeSerisi("Kalan", nameof(TurnuvaIlerlemesi.Kalan));
        oynanan.View.Color = MarkaRenkleri.Mor;
        kalan.View.Color = Color.FromArgb(110, 120, 130);
        _ilerleme.Series.AddRange(new[] { oynanan, kalan });
        _ilerleme.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.Center;
        _ilerleme.Legend.AlignmentVertical = LegendAlignmentVertical.BottomOutside;
        _ilerleme.Legend.Direction = LegendDirection.LeftToRight;
        YatayYap(_ilerleme);
    }

    private static void YatayYap(ChartControl grafik)
    {
        if (grafik.Diagram is not XYDiagram eksenler)
            return;
        eksenler.Rotated = true;
        eksenler.AxisX.Reverse = true; // listenin ilki en üstte
        eksenler.AxisY.Visibility = DefaultBoolean.False;
        eksenler.AxisY.GridLines.Visible = false;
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
}
