using System.ComponentModel;
using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;
using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Skor duvarı: iki takım renginde iki yarı, her birinde dev skor, altında takım plakası ve adı.
/// Üst ortada isteğe bağlı durum etiketi (CANLI, BİTTİ) durur.
/// </summary>
internal sealed class SkorDuvari : CizimKontrolu
{
    private Takim? _takim1;
    private Takim? _takim2;
    private int? _skor1;
    private int? _skor2;
    private string? _etiket;
    private bool _canli;
    private bool _bitti;
    private bool _kodlar;
    private bool _marka;
    private string? _altEtiket;

    /// <summary>Duvar bir kartın üst yarısıysa alt köşeleri düzdür.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool AltKoseDuz { get; init; }

    /// <param name="skor1">null ise skor yerine çizgi görünür (maç başlamadı).</param>
    /// <param name="etiket">Üst ortadaki yazı; null ise etiket yoktur.</param>
    /// <param name="canli">Etiket kırmızı ve noktalı çizilir.</param>
    /// <param name="bitti">Kaybeden takımın yarısı soluk çizilir.</param>
    /// <param name="altEtiket">Alt ortadaki yazı ("3. harita oynanıyor", "bugün 18:00"); null ise yoktur.</param>
    /// <param name="kodlar">Başlamamış maçta skor yerine takımların kısaltması dev yazıyla görünür.</param>
    public void Goster(Takim takim1, Takim takim2, int? skor1, int? skor2, string? etiket = null, bool canli = false, bool bitti = false,
        string? altEtiket = null, bool kodlar = false)
    {
        (_takim1, _takim2, _skor1, _skor2) = (takim1, takim2, skor1, skor2);
        (_etiket, _canli, _bitti, _altEtiket, _kodlar, _marka) = (etiket, canli, bitti, altEtiket, kodlar, false);
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = $"{etiket} {takim1.Ad} {skor1} - {skor2} {takim2.Ad} {altEtiket}".Trim();
        Invalidate();
    }

    /// <summary>Maç yokken duvarda Lobi'nin kendisi durur: LO ve BI.</summary>
    public void MarkayiGoster(string etiket)
    {
        (_marka, _etiket, _canli, _altEtiket) = (true, etiket, false, null);
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = $"Lobi. {etiket}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if ((!_marka && (_takim1 is null || _takim2 is null)) || Width < 4 || Height < 4)
            return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var yol = Yuvarlak(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f + (AltKoseDuz ? O(24) : 0)), O(12));
        g.SetClip(yol);
        int orta = Width / 2;
        Rectangle sol = new(0, 0, orta, Height), sag = new(orta, 0, Width - orta, Height);
        if (_marka)
        {
            MarkaYarisiCiz(g, sol, "LO", TasarimRenkleri.Secili.Mor);
            MarkaYarisiCiz(g, sag, "BI", TasarimRenkleri.Secili.MorZemin);
        }
        else
        {
            YariCiz(g, sol, _takim1!, _skor1, _bitti && _skor1 < _skor2);
            YariCiz(g, sag, _takim2!, _skor2, _bitti && _skor2 < _skor1);
        }

        if (_etiket is not null)
            EtiketCiz(g, _etiket);
        if (_altEtiket is not null)
            AltEtiketCiz(g, _altEtiket);
        g.ResetClip();
    }

    private void MarkaYarisiCiz(Graphics g, Rectangle alan, string harfler, Color renk)
    {
        using (var firca = new SolidBrush(renk))
            g.FillRectangle(firca, alan);
        // Etiketin altında kalan boşlukta ortalanır.
        var harfAlani = new RectangleF(alan.X + O(12), O(22), alan.Width - O(24), Height - O(22));
        SkorYazisi.Ciz(g, harfler, harfAlani, Math.Min(O(220), Height * 0.86f), TakimRengi.UstundekiYazi(renk));
    }

    private void AltEtiketCiz(Graphics g, string metin)
    {
        var renk = TasarimRenkleri.Secili;
        using var font = new Font(Font.FontFamily, O(14), FontStyle.Bold, GraphicsUnit.Pixel);
        int genislik = TextRenderer.MeasureText(g, metin, font, Sinirsiz, TextFormatFlags.NoPadding).Width + O(32);
        var alan = new Rectangle((Width - genislik) / 2, Height - AltEtiketYuksekligi, genislik, AltEtiketYuksekligi);
        using (var yol = Yuvarlak(new RectangleF(alan.X, alan.Y, alan.Width, 2 * alan.Height), O(8)))
        using (var firca = new SolidBrush(renk.Zemin))
            g.FillPath(firca, yol);
        TextRenderer.DrawText(g, metin, font, alan, renk.Metin,
            TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }

    private int AltEtiketYuksekligi => O(32);

    private void YariCiz(Graphics g, Rectangle alan, Takim takim, int? skor, bool yenik)
    {
        var renk = Renk(takim.RozetRengi, TasarimRenkleri.Koyu.Yuzey2);
        if (yenik)
            renk = TakimRengi.Yenik(renk);
        var yazi = yenik ? Color.White : TakimRengi.UstundekiYazi(renk);
        using (var firca = new SolidBrush(renk))
        {
            // Yumuşatma iki yarının arasında açık bir çizgi bırakmasın.
            g.SmoothingMode = SmoothingMode.None;
            g.FillRectangle(firca, alan);
            g.SmoothingMode = SmoothingMode.AntiAlias;
        }

        // Tasarımdaki 264 piksellik duvarda skor 208, ad 20, plaka 30 pikseldir; duvar kısalınca skor küçülür.
        // Alt etiket varsa kısa duvarda takım adlarının üstüne binmesin.
        int yukseklik = Height - (_altEtiket is not null && Height < O(260) ? O(20) : 0);
        float skorBoyu = Math.Min(O(208), yukseklik * 0.74f);
        float skorYuksekligi = skorBoyu * 0.7f;
        int plaka = O(Height >= O(150) ? 30 : 22);
        float bosluk = Math.Min(O(18), Height * 0.07f);
        float ust = (yukseklik - skorYuksekligi - bosluk - plaka) / 2 + O(2);
        int pay = O(12);

        bool kodCiz = _kodlar && skor is null;
        if (kodCiz && takim.Kisaltma.AsSpan().ContainsAny('Ç', 'Ş'))
            skorBoyu *= 0.82f; // harfin kuyruğu altındaki ada değmesin
        SkorYazisi.Ciz(g, kodCiz ? takim.Kisaltma : skor?.ToString() ?? "–",
            new RectangleF(alan.X + (kodCiz ? O(24) : pay), ust, alan.Width - 2 * (kodCiz ? O(24) : pay), skorYuksekligi), skorBoyu, yazi);

        using var font = new Font(Font.FontFamily, Height >= O(150) ? O(19) : O(15), FontStyle.Bold, GraphicsUnit.Pixel);
        const TextFormatFlags bicim = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;
        int plakaGenisligi = RozetCizici.Genislik(plaka);
        if (kodCiz && takim.Logo is not { Length: > 0 })
        {
            // Plaka, üstündeki dev kısaltmanın aynısı olurdu; yalnızca ad yazılır.
            TextRenderer.DrawText(g, takim.Ad, font,
                new Rectangle(alan.X + pay, (int)(ust + skorYuksekligi + bosluk), alan.Width - 2 * pay, plaka), yazi,
                bicim | TextFormatFlags.HorizontalCenter);
            return;
        }

        int adGenisligi = Math.Min(
            TextRenderer.MeasureText(g, takim.Ad, font, Sinirsiz, bicim).Width + O(2),
            Math.Max(0, alan.Width - 2 * pay - plakaGenisligi - O(10)));
        int x = alan.X + (alan.Width - plakaGenisligi - O(10) - adGenisligi) / 2;
        int y = (int)(ust + skorYuksekligi + bosluk);
        RozetCizici.TakimCiz(g, takim, new RectangleF(x, y, plakaGenisligi, plaka));
        TextRenderer.DrawText(g, takim.Ad, font, new Rectangle(x + plakaGenisligi + O(10), y, adGenisligi, plaka), yazi, bicim);
    }

    private void EtiketCiz(Graphics g, string metin)
    {
        var renk = TasarimRenkleri.Secili;
        var zemin = _canli ? renk.Canli : renk.Zemin;
        var yazi = _canli ? renk.CanliUzeri : renk.Metin;
        using var font = new Font(Font.FontFamily, O(14), FontStyle.Bold, GraphicsUnit.Pixel);
        var olcu = TextRenderer.MeasureText(g, metin, font, Sinirsiz, TextFormatFlags.NoPadding);
        int nokta = _canli ? O(8) : 0;
        int genislik = olcu.Width + O(28) + (nokta > 0 ? nokta + O(6) : 0);
        int yukseklik = O(28);
        var alan = new Rectangle((Width - genislik) / 2, 0, genislik, yukseklik);

        // Üst köşeler duvarın kenarına dayanır, yalnızca altlar yuvarlaktır.
        using (var yol = Yuvarlak(new RectangleF(alan.X, -yukseklik, genislik, 2 * yukseklik), O(6)))
        using (var firca = new SolidBrush(zemin))
            g.FillPath(firca, yol);
        int x = alan.X + O(14);
        if (nokta > 0)
        {
            using var firca = new SolidBrush(yazi);
            g.FillEllipse(firca, x, (yukseklik - nokta) / 2f, nokta, nokta);
            x += nokta + O(6);
        }

        TextRenderer.DrawText(g, metin, font, new Rectangle(x, 0, olcu.Width + O(2), yukseklik), yazi,
            TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

/// <summary>
/// Eksi ve artı düğmeli sayaç; sayı skor yazısıyla görünür. Sayının üstündeyken rakam yazılabilir,
/// yukarı ve aşağı tuşları da çalışır. <see cref="DegerDegisti"/> yalnızca kullanıcı değiştirince tetiklenir.
/// </summary>
internal sealed class SkorSayaci : Control
{
    public const int EnCok = 99;

    private readonly SimpleButton _eksi = new();
    private readonly SimpleButton _arti = new();
    private readonly Rakam _rakam;
    private int _deger;

    public SkorSayaci()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        _rakam = new Rakam(this);
        _eksi.Click += (_, _) => KullaniciDegistirdi(_deger - 1);
        _arti.Click += (_, _) => KullaniciDegistirdi(_deger + 1);
        Controls.AddRange(new Control[] { _eksi, _rakam, _arti });
        Size = new Size(O(148), O(36));
        TemayiUygula();
    }

    public event EventHandler? DegerDegisti;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Deger
    {
        get => _deger;
        set
        {
            if (_deger == value)
                return;
            _deger = value;
            _rakam.Invalidate();
        }
    }

    /// <summary>Ekran okuyucunun söyleyeceği ad (takım adı).</summary>
    public void AdVer(string ad)
    {
        _eksi.AccessibleName = $"{ad} bir azalt";
        _arti.AccessibleName = $"{ad} bir artır";
        _rakam.AccessibleName = $"{ad} skoru";
    }

    public void TemayiUygula()
    {
        var renk = TasarimRenkleri.Secili.Metin;
        foreach (var (dugme, simge) in new[] { (_eksi, "minus"), (_arti, "plus") })
        {
            dugme.ImageOptions.SvgImage = Simgeler.Cizgi(simge, renk);
            dugme.ImageOptions.SvgImageSize = new Size(16, 16);
            dugme.ImageOptions.Location = ImageLocation.MiddleCenter;
        }

        _rakam.Invalidate();
    }

    private int O(int piksel) => LogicalToDeviceUnits(piksel);

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _eksi.Bounds = new Rectangle(0, 0, Height, Height);
        _arti.Bounds = new Rectangle(Width - Height, 0, Height, Height);
        _rakam.Bounds = new Rectangle(Height + O(4), 0, Math.Max(0, Width - 2 * Height - O(8)), Height);
    }

    private void KullaniciDegistirdi(int deger)
    {
        deger = Math.Clamp(deger, 0, EnCok);
        if (deger == _deger)
            return;
        Deger = deger;
        DegerDegisti?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Rakam : CizimKontrolu
    {
        private readonly SkorSayaci _sayac;
        private long _sonRakam;

        public Rakam(SkorSayaci sayac)
        {
            _sayac = sayac;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.IBeam;
            AccessibleRole = AccessibleRole.SpinButton;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var renk = TasarimRenkleri.Secili;
            SkorYazisi.Ciz(e.Graphics, $"{_sayac.Deger}", new RectangleF(0, 0, Width, Height), Height * 1.05f,
                Enabled ? renk.Metin : renk.Metin2);
            if (!Focused)
                return;
            using var kalem = new Pen(renk.MorUstu, O(2));
            e.Graphics.DrawLine(kalem, O(8), Height - O(1), Width - O(8), Height - O(1));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            _sonRakam = 0;
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override bool IsInputKey(Keys tus) => tus is Keys.Up or Keys.Down || base.IsInputKey(tus);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Up or Keys.Down)
                _sayac.KullaniciDegistirdi(_sayac._deger + (e.KeyCode == Keys.Up ? 1 : -1));
            else if (e.KeyCode is Keys.Back or Keys.Delete)
                _sayac.KullaniciDegistirdi(e.KeyCode == Keys.Back ? _sayac._deger / 10 : 0);
            base.OnKeyDown(e);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (char.IsAsciiDigit(e.KeyChar))
            {
                // Art arda yazılan iki rakam tek sayıdır (1, 3 → 13); aradan zaman geçtiyse yeniden başlanır.
                long simdi = Environment.TickCount64;
                int rakam = e.KeyChar - '0';
                int birlesik = _sayac._deger * 10 + rakam;
                _sayac.KullaniciDegistirdi(simdi - _sonRakam < 1500 && birlesik <= EnCok ? birlesik : rakam);
                _sonRakam = simdi;
                e.Handled = true;
            }

            base.OnKeyPress(e);
        }
    }
}

/// <summary>Kart yüzeyi: zeminden açık, köşeleri yuvarlak panel.</summary>
internal sealed class KartPaneli : Panel
{
    public KartPaneli()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TemayiUygula();
    }

    public void TemayiUygula() => BackColor = TasarimRenkleri.Secili.Yuzey;

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? TasarimRenkleri.Secili.Zemin);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var yol = CizimKontrolu.Yuvarlak(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), LogicalToDeviceUnits(12));
        using var firca = new SolidBrush(BackColor);
        e.Graphics.FillPath(firca, yol);
    }
}

/// <summary>Olay akışındaki bir satır: solda dakika ya da harita sırası, plaka, metin ve sağda skor.</summary>
internal sealed record OlaySatiri(string Sol, Takim Takim, string Metin, string? Ek, string Skor)
{
    /// <summary>Maçın olayları, en yenisi başta. Golde sağdaki skor o golden sonraki skordur.</summary>
    public static List<OlaySatiri> Listele(Mac mac, NickBulucu nickler)
    {
        var satirlar = new List<OlaySatiri>();
        int skor1 = 0, skor2 = 0, haritaNo = 0;
        foreach (var olay in mac.Olaylar.OrderBy(o => o.Id))
        {
            bool birinci = olay.TakimId == mac.Takim1Id;
            var takim = birinci ? mac.Takim1 : mac.Takim2;
            if (birinci)
                skor1++;
            else
                skor2++;

            satirlar.Add(olay.Tur == OlayTuru.Harita
                ? new OlaySatiri($"{++haritaNo}. harita", takim, olay.HaritaAdi ?? string.Empty, null, $"{olay.HaritaSkor1}–{olay.HaritaSkor2}")
                : new OlaySatiri(
                    olay.Dakika is int dakika ? $"{dakika}. dk" : "–",
                    takim,
                    olay.OyuncuId is int atan ? nickler.Bul(mac, atan) : "Gol",
                    olay.AsistOyuncuId is int asist ? $"asist {nickler.Bul(mac, asist)}" : null,
                    $"{skor1}–{skor2}"));
        }

        satirlar.Reverse();
        return satirlar;
    }
}

/// <summary>Maç olaylarındaki oyuncuların adları; bir kez bulunan ad saklanır.</summary>
internal sealed class NickBulucu
{
    private readonly Dictionary<int, string> _nickler = new();

    /// <param name="mac">Kadroları yüklü olmalıdır.</param>
    public string Bul(Mac mac, int oyuncuId)
    {
        var kadrodaki = mac.Takim1.Oyuncular.Concat(mac.Takim2.Oyuncular).FirstOrDefault(o => o.Id == oyuncuId);
        if (kadrodaki is not null)
            return kadrodaki.Nick;
        // Maçtan sonra takım değiştiren oyuncu iki kadroda da yoktur.
        if (!_nickler.TryGetValue(oyuncuId, out var nick))
            _nickler[oyuncuId] = nick = new OyuncuServisi().Getir(oyuncuId)?.Nick ?? "Silinmiş oyuncu";
        return nick;
    }
}

/// <summary>Canlı maçın olay akışı; en yeni olay en üsttedir, sığmazsa kaydırılır.</summary>
internal sealed class OlayListesi : XtraScrollableControl
{
    private const int SatirYuksekligi = 46;

    private readonly Tuval _tuval;
    private IReadOnlyList<OlaySatiri> _satirlar = [];
    private string _bosMesaj = string.Empty;

    public OlayListesi()
    {
        _tuval = new Tuval(this);
        Controls.Add(_tuval);
    }

    /// <summary><see cref="CizimKontrolu.SahneOlcegi"/> ile aynı; satır yüksekliğini de belirler.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float? SahneOlcegi
    {
        get => _tuval.SahneOlcegi;
        set
        {
            _tuval.SahneOlcegi = value;
            TuvaliBoyutla();
        }
    }

    public void Goster(IReadOnlyList<OlaySatiri> satirlar, string bosMesaj)
    {
        bool yeniOlay = satirlar.Count > _satirlar.Count;
        (_satirlar, _bosMesaj) = (satirlar, bosMesaj);
        _tuval.AccessibleRole = AccessibleRole.List;
        _tuval.AccessibleName = satirlar.Count == 0
            ? bosMesaj
            : string.Join("; ", satirlar.Select(s => $"{s.Sol} {s.Takim.Ad} {s.Metin} {s.Ek} {s.Skor}"));
        TuvaliBoyutla();
        if (yeniOlay)
            AutoScrollPosition = Point.Empty;
        _tuval.Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        // Önce tuval daralır; yoksa pencere küçülürken gereksiz bir yatay kaydırma çubuğu belirir.
        if (_tuval is not null)
            TuvaliBoyutla();
        base.OnResize(e);
    }

    private void TuvaliBoyutla()
    {
        // Boş listede tuval mesaj için bütün alanı kaplar; kaydırma çubuğuna yer yalnızca satırlar sığmayınca ayrılır.
        int yukseklik = _satirlar.Count == 0 ? Height : _satirlar.Count * _tuval.Satir;
        int cubuk = yukseklik > Height ? SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi) + LogicalToDeviceUnits(4) : 0;
        _tuval.Size = new Size(Math.Max(0, Width - cubuk), yukseklik);
        AutoScrollMinSize = new Size(0, yukseklik);
    }

    public void TemayiUygula() => Appearance.BackColor = TasarimRenkleri.Secili.Yuzey;

    private sealed class Tuval(OlayListesi liste) : CizimKontrolu
    {
        public int Satir => O(SatirYuksekligi);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var renk = TasarimRenkleri.Secili;
            const TextFormatFlags bicim = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            using var font = new Font(Font.FontFamily, O(14), FontStyle.Regular, GraphicsUnit.Pixel);
            using var kalin = new Font(Font.FontFamily, O(14), FontStyle.Bold, GraphicsUnit.Pixel);

            if (liste._satirlar.Count == 0)
            {
                TextRenderer.DrawText(g, liste._bosMesaj, font, ClientRectangle, renk.Metin2,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                return;
            }

            int h = Satir;
            int skorGenisligi = O(72);
            int plaka = O(24);
            using var cizgi = new Pen(renk.Cizgi);
            for (int i = 0; i < liste._satirlar.Count; i++)
            {
                var satir = liste._satirlar[i];
                int y = i * h;
                if (i > 0)
                    g.DrawLine(cizgi, 0, y, Width, y);

                TextRenderer.DrawText(g, satir.Sol, font, new Rectangle(0, y, O(66), h), renk.Metin2, bicim);
                int x = O(72);
                RozetCizici.TakimCiz(g, satir.Takim, new RectangleF(x, y + (h - plaka) / 2f, RozetCizici.Genislik(plaka), plaka));
                x += RozetCizici.Genislik(plaka) + O(12);

                int sag = Width - skorGenisligi - O(4);
                int metin = Math.Min(TextRenderer.MeasureText(g, satir.Metin, kalin, Sinirsiz, bicim).Width + O(2), Math.Max(0, sag - x));
                TextRenderer.DrawText(g, satir.Metin, kalin, new Rectangle(x, y, metin, h), renk.Metin, bicim);
                if (satir.Ek is not null && x + metin + O(6) < sag)
                {
                    int ekX = x + metin + O(6);
                    TextRenderer.DrawText(g, satir.Ek, font, new Rectangle(ekX, y, sag - ekX, h), renk.Metin2, bicim);
                }

                SkorYazisi.Ciz(g, satir.Skor, new RectangleF(Width - skorGenisligi - O(2), y, skorGenisligi, h), O(23),
                    renk.Metin, StringAlignment.Far);
            }
        }
    }
}
